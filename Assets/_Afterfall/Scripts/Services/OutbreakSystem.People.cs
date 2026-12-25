using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // The radio, and what becomes of the named people the survivor did not take home.
    internal sealed partial class OutbreakSystem
    {
        /// <summary>The part of the named people who leave with the evacuation, and of the rest the part alive after the fall.</summary>
        public const float LeaveShare = .4f, SurviveShare = .25f, TurnShare = .35f;

        /// <summary>People come and go only this far from the survivor, and out of sight.</summary>
        public const float FateDistance = 150f;

        /// <summary>One who turned appears between these distances: fair to meet, and near enough not to be forgotten again.</summary>
        private const float TurnedNear = 70f, TurnedReach = 165f;

        /// <summary>A television set plays this far.</summary>
        public const float SetReach = 12f;

        private readonly List<ColonistState> _fated = new List<ColonistState>();
        private readonly Dictionary<EntityId, (bool Leaves, bool Survives, bool Turns)> _fates = new Dictionary<EntityId, (bool, bool, bool)>();

        // ------------------------------------------------------------------ the radio

        private void Listen()
        {
            bool ham = RadioRules.On(World.Player?.Inventory, _s.Content.Items, RadioRules.Ham) >= 0;
            if (!_s.HearsBroadcast()) return;
            double now = _s.Now;
            long due = Bulletins.Latest(Timeline, now, ham);
            if (due < 0 || due <= State.LastBulletin) return;
            // Switched on late, they hear what is on the air now, not what was read an hour ago.
            long slot = Bulletins.SlotAt(Timeline, now);
            State.LastBulletin = slot;
            Bulletin b = Bulletins.Read(Timeline, World.Seed, slot, ham);
            foreach (string id in b.About)
            {
                OutbreakTimeline.Place place = Timeline.Find(id);
                if (place != null) State.Known[id] = Timeline.StageOf(place, now);
            }
            State.Radio.Add(new HeardBulletin { At = now, Text = b.Text });
            while (State.Radio.Count > OutbreakState.LogSize) State.Radio.RemoveAt(0);
            _s.Events.Publish(new BulletinHeard(b));
        }

        /// <summary>A television set the survivor put up plays the news while the settlement has power.</summary>
        internal bool SetPlaysNear(Vec3 at) => SetNear(at) != null;

        internal Structure SetNear(Vec3 at)
        {
            foreach (Structure s in World.StructuresNear(at, SetReach))
            {
                if (!s.PlayerBuilt || !s.IsComplete || Math.Abs(s.Position.Y - at.Y) > 3f) continue;
                if (FurnitureRules.StatsOf(_s.Content, s)?.Kind == FurnitureRules.Screen) return _s.SettlementPowered() ? s : null;
            }
            return null;
        }

        // ------------------------------------------------------------------ the people left behind

        private (bool Leaves, bool Survives, bool Turns) FateOf(ColonistState c)
        {
            if (_fates.TryGetValue(c.Id, out var fate)) return fate;
            var rng = DeterministicRandom.Derive(World.Seed, "outbreak:fate:" + c.SeedKey);
            fate = (rng.Chance(LeaveShare), rng.Chance(SurviveShare), rng.Chance(TurnShare));
            _fates[c.Id] = fate;
            return fate;
        }

        /// <summary>
        /// Two in five leave with the evacuation. Of those who stay, one in four is still alive once the district has
        /// fallen; some of the others walk its streets. It happens out of sight, and never to anyone recruited.
        /// </summary>
        private void MeetTheirFate()
        {
            PlayerState player = World.Player;
            if (player == null) return;
            double now = _s.Now;
            _fated.Clear();
            foreach (ColonistState c in World.Colonists.Values)
            {
                if (c.Recruited || c.SeedKey.Length == 0 || c.Activity == ColonistActivity.Down) continue;
                // Whoever lived at the settlement and left it is not one of the people of the street any more.
                if (ColonySystem.LeftSettlement(c) || Vec3.DistanceXZ(c.Position, player.Position) < FateDistance) continue;
                DistrictStage stage = Timeline.StageAt(c.Anchored ? c.Anchor : c.Position, now);
                if (stage < DistrictStage.Evacuation) continue;
                var fate = FateOf(c);
                if (!fate.Leaves && (stage < DistrictStage.Fallen || fate.Survives)) continue;
                if (_streets.Seen(c.Position)) continue;
                _fated.Add(c);
            }
            foreach (ColonistState c in _fated)
            {
                World.Colonists.Remove(c.Id);
                State.Gone.Add(c.SeedKey);
                State.Scared.Remove(c.Id.Value);
                State.Hidden.Remove(c.Id.Value);
                State.Inside.Remove(c.Id.Value);
                var fate = FateOf(c);
                _fates.Remove(c.Id);
                if (!fate.Leaves && fate.Turns && World.Settings.Infection != InfectionMode.Off) State.Restless[CorpseRules.LookOf(c)] = c.Position;
            }
            if (_fated.Count > 0) World.MarkChanged();
            WakeRestless(player.Position);
        }

        /// <summary>Those who turned are on their feet by the time the survivor comes back to where they lived, one at a time.</summary>
        private void WakeRestless(Vec3 eye)
        {
            if (State.Restless.Count == 0 || !_s.Threats.SpawningEnabled) return;
            foreach (KeyValuePair<string, Vec3> kv in State.Restless)
            {
                float d = Vec3.DistanceXZ(kv.Value, eye);
                if (d < TurnedNear || d > TurnedReach || _streets.Seen(kv.Value) || !_streets.CanRise(kv.Value)) continue;
                int about = 0;
                foreach (ZombieState z in World.Zombies.Values)
                    if (!z.IsDead && z.Look.Length > 0) about++;
                if (about >= StreetTraffic.MaxTurned) return;
                _streets.Rise(new StreetPerson { Look = kv.Key, At = kv.Value });
                State.Restless.Remove(kv.Key);
                return;
            }
        }
    }
}
