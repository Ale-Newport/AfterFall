using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// Follows the timeline once a second: announces each district's new stage, keeps what the survivor has seen and
    /// heard, and brings the first infected near where they woke up. The stages themselves need no ticking.
    /// </summary>
    internal sealed partial class OutbreakSystem : ISimulationSystem
    {
        /// <summary>The survivor is in a place within this distance of its middle; farther out is open country.</summary>
        public const float TownReach = 700f;

        /// <summary>Hours of the outbreak (first days only) between which the first infected come near the survivor.</summary>
        public const float IncidentFrom = 5f, IncidentTo = 8f, IncidentGiveUp = 14f;

        public const float ScreamNoise = 26f;
        public const string ScreamSource = "scream";

        private readonly GameSession _s;
        private readonly StreetHost _streets;
        private readonly float _incidentHour;

        public OutbreakSystem(GameSession session, StreetHost streets)
        {
            _s = session;
            _streets = streets;
            _burntSince = session.World.Outbreak.StartedAt;
            _incidentHour = DeterministicRandom.Derive(session.World.Seed, "outbreak:incident").Range(IncidentFrom, IncidentTo);
        }

        public string Name => "Outbreak";

        private WorldState World => _s.World;
        private OutbreakState State => _s.World.Outbreak;
        private OutbreakTimeline Timeline => _s.Outbreak;

        public void Tick(double dt)
        {
            Announce();
            Listen();
            FirstInfected();
            MeetTheirFate();
            BurnCars();
        }

        /// <summary>The place the survivor is in, or null in open country.</summary>
        internal OutbreakTimeline.Place Here()
        {
            PlayerState p = World.Player;
            if (p == null) return null;
            OutbreakTimeline.Place place = Timeline.PlaceAt(p.Position.X, p.Position.Z);
            return place != null && Vec3.DistanceXZ(place.Center, p.Position) <= TownReach ? place : null;
        }

        /// <summary>Takes the stages as they are, telling nobody: the outbreak has just begun, or a place is new to it.</summary>
        internal void Settle()
        {
            double now = _s.Now;
            foreach (OutbreakTimeline.Place place in Timeline.Places)
                if (!State.Announced.ContainsKey(place.Id)) State.Announced[place.Id] = Timeline.StageOf(place, now);
        }

        internal void Announce()
        {
            double now = _s.Now;
            bool alive = World.Player != null && !World.Player.Vitals.IsDead;
            OutbreakTimeline.Place here = alive ? Here() : null;
            foreach (OutbreakTimeline.Place place in Timeline.Places)
            {
                DistrictStage stage = Timeline.StageOf(place, now);
                if (!State.Announced.TryGetValue(place.Id, out DistrictStage before)) before = stage;
                State.Announced[place.Id] = stage;
                if (stage == before) continue;
                _s.Events.Publish(new DistrictStageChanged(place.Id, place.Name, before, stage));
                // The survivor learns it by being there or by radio. Everyone else has to find out.
                if (place == here)
                {
                    State.Known[place.Id] = stage;
                    Say(OutbreakWords.Seen(stage, place.Name), stage);
                }
                else if (stage >= DistrictStage.Evacuation && _s.HearsBroadcast())
                {
                    State.Known[place.Id] = stage;
                    Say(OutbreakWords.Heard(stage, place.Name), stage);
                }
            }
            if (here == null) return;
            DistrictStage around = Timeline.StageOf(here, now);
            bool known = State.Known.TryGetValue(here.Id, out DistrictStage last);
            if (known && last == around) return;
            State.Known[here.Id] = around;
            if (known || around > DistrictStage.Calm) Say(OutbreakWords.Entered(around, here.Name), around);
        }

        private void Say(string text, DistrictStage stage) => _s.Events.Publish(new Notification(text,
            stage >= DistrictStage.Falling ? Severity.Danger : stage == DistrictStage.Evacuation ? Severity.Warning : Severity.Info));

        /// <summary>
        /// The first morning's proof that the fever is real: a scream some way off and two infected there, wherever the
        /// survivor is by then. Never in view, near a base or close by, so it warns before it threatens.
        /// </summary>
        private void FirstInfected()
        {
            if (State.IncidentDone || World.Settings.Outbreak != OutbreakMode.FirstDays) return;
            double hour = Timeline.Hours(_s.Now);
            if (hour < _incidentHour) return;
            if (hour > IncidentGiveUp)
            {
                State.IncidentDone = true;
                return;
            }
            if (!_s.Threats.SpawningEnabled || World.Player == null || World.Player.Vitals.IsDead || World.Player.InVehicle) return;
            if (!HiddenSpot(55f, 110f, "outbreak:incident:spot", out Vec3 at)) return;
            State.IncidentDone = true;
            var rng = DeterministicRandom.Derive(World.Seed, "outbreak:incident:infected");
            for (int i = 0; i < 2; i++)
            {
                Vec3 p = at + new Vec3(rng.Range(-1.6f, 1.6f), 0, rng.Range(-1.6f, 1.6f));
                _s.Zombies.Spawn(World.Layout.Ground(p.X, p.Z), "wanderer", rng);
            }
            _s.EmitNoise(at, ScreamNoise, ScreamSource);
            _s.Events.Publish(new StreetSound(StreetSound.Scream, at));
            string warning = $"Someone is screaming to the {ThreatDirector.Compass(at - World.Player.Position)}. Then it stops.";
            _s.Events.Publish(new ThreatWarningIssued(warning));
            _s.Events.Publish(new Notification(warning, Severity.Danger));
        }

        private readonly List<StreetMap.Door> _doors = new List<StreetMap.Door>();

        /// <summary>A fair spot out of the survivor's sight: on a pavement where there is one, otherwise on open ground.</summary>
        private bool HiddenSpot(float from, float to, string salt, out Vec3 spot)
        {
            spot = default;
            Vec3 me = World.Player.Position;
            var rng = DeterministicRandom.Derive(World.Seed, salt);
            _doors.Clear();
            _s.Streets.DoorsNear(me, to, _doors);
            int first = _doors.Count > 0 ? rng.Range(0, _doors.Count) : 0;
            for (int i = 0; i < _doors.Count; i++)
                if (Fair(_doors[(first + i) % _doors.Count].Kerb, from, out spot)) return true;
            double turn = rng.NextFloat() * Math.PI * 2;
            for (int i = 0; i < 16; i++)
            {
                double a = turn + i * Math.PI / 8;
                float r = from + (to - from) * (i % 4 + .5f) / 4;
                var p = new Vec3(me.X + (float)Math.Sin(a) * r, 0, me.Z + (float)Math.Cos(a) * r);
                if (World.Layout.IsInsideMap(p.X, p.Z, 8f) && World.Layout.Height.SlopeDegrees(p.X, p.Z) < 22f &&
                    Fair(SurvivorSeeds.ClearSpot(World.Layout, p, Props(p), 8f), from, out spot)) return true;
            }
            return false;
        }

        private List<PropPlacement> Props(Vec3 p) =>
            World.Layout.GetChunk(WorldLayout.ChunkOf(p.X), WorldLayout.ChunkOf(p.Z))?.Props ?? World.Layout.Props;

        private bool Fair(Vec3 p, float from, out Vec3 spot)
        {
            spot = World.Layout.Ground(p.X, p.Z);
            return _s.Threats.IsValidSpawn(spot, from) && !_s.Streets.Inside(spot, .6f) && _s.PlaceInView?.Invoke(spot + new Vec3(0, 1, 0)) != true;
        }
    }
}
