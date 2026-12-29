using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The service buses near the camera: drawn where the traffic sees them, with their lamps on, and bodies before them.
    public sealed partial class TransitFleet
    {
        private static readonly Collider[] _beforeBus = new Collider[32];
        private StreetTraffic.Bus[] _buses;
        private BusLights[] _busLights;
        private Vec3[] _busWas;

        /// <summary>The bus of a line, or null (the tour).</summary>
        internal StreetTraffic.Bus BusOf(int line) => _buses[line];

        /// <summary>What the bus of a line shows, or null while it has no body.</summary>
        internal BusLights LightsOf(int line) => _busLights[line];

        private void MeetBuses()
        {
            int n = Vehicles.Length;
            _buses = new StreetTraffic.Bus[n];
            _busLights = new BusLights[n];
            _busWas = new Vec3[n];
            foreach (StreetTraffic.Bus bus in _game.Session.Traffic.Buses)
                for (int i = 0; i < n; i++)
                    if (_coast.Lines[i] == bus.Line) _buses[i] = bus;
        }

        /// <summary>Where the traffic has it while it is near, with the room it makes; elsewhere the timetable says enough.</summary>
        private static Vec3 LocateBus(StreetTraffic.Bus bus, double at, VehicleState v)
        {
            if (!bus.Near) return bus.Line.Locate(at, v);
            v.Position = bus.Vehicle.Position;
            v.Yaw = bus.Vehicle.Yaw;
            return bus.Nose;
        }

        private void ShowBus(int i, StreetTraffic.Bus bus, double at, double now)
        {
            BusPose pose = bus.Near ? bus.Pose : bus.Line.Pose(at);
            Vec3 here = Vehicles[i].Position;
            float rolled = Vec3.DistanceXZ(here, _busWas[i]) * (pose.Speed < 0f ? -1f : 1f);
            _busWas[i] = here;
            _busLights[i].Show(at >= now, pose.Braking, bus.Line.Heads(at).Name, rolled);
        }

        // Its body goes where the timetable says and stops for nobody, so whoever is before it is pushed out of its way.
        private void BusBodies()
        {
            GameSession session = _game.Session;
            PlayerCharacter player = _game.Player;
            float dt = Time.deltaTime;
            if (dt <= 0f || session.Paused) return;
            if (!player.Flight.Active && !session.Player.InVehicle && !session.Player.Vitals.IsDead &&
                session.Traffic.BusAgainst(player.transform.position.ToSim(), .34f, out StreetTraffic.Bus by, out Vec3 aside, out float closing))
            {
                Vec3 side = SideOf(by, player.transform.position.ToSim());
                player.Shove(new Vector3(aside.X, 0f, aside.Z) + new Vector3(side.X, 0f, side.Z) * (closing > 0f ? 2.4f * dt : 0f));
                if (session.StruckByBus(by, closing))
                {
                    Vector3 way = WayOf(by) + new Vector3(side.X, 0f, side.Z) * 2.5f;
                    player.Knock(way * .8f);
                    _game.CameraRig.Shake(.35f);
                    _game.Audio?.PlayAt("impact_metal", player.transform.position + Vector3.up, .6f);
                }
            }
            foreach (GameSession.BusBlow blow in session.BusBlows) Fling(blow);
            if (session.BusRam > 0f)
            {
                Vector3 at = session.BusRamAt.ToUnity(), eye = _game.CameraRig.Camera.transform.position;
                WorldEffects.Impact(at, eye, session.BusRam / 20f);
                WorldEffects.Sparks(at, eye);
                _game.CameraRig.Shake(Mathf.Clamp01(session.BusRam / 14f));
                _game.Audio?.Crash(at, session.BusRam);
            }
            for (int i = 0; i < _buses.Length; i++)
                if (_buses[i] != null && _buses[i].Near && _body[i] != null && _body[i].gameObject.activeSelf && Mathf.Abs(_buses[i].Pose.Speed) > .05f &&
                    (_body[i].position - player.transform.position).sqrMagnitude < 90f * 90f) PushBodies(_buses[i], _body[i], dt);
        }

        private static Vec3 SideOf(StreetTraffic.Bus bus, Vec3 body)
        {
            Vec3 ahead = bus.Pose.Ahead, right = new Vec3(ahead.Z, 0f, -ahead.X), delta = body - bus.Vehicle.Position;
            return right * (delta.X * right.X + delta.Z * right.Z >= 0f ? 1f : -1f);
        }

        private static Vector3 WayOf(StreetTraffic.Bus bus)
        {
            Vec3 ahead = bus.Pose.Ahead * bus.Pose.Speed;
            return new Vector3(ahead.X, 0f, ahead.Z);
        }

        private void PushBodies(StreetTraffic.Bus bus, Transform body, float dt)
        {
            int n = Physics.OverlapBoxNonAlloc(body.position + Vector3.up * .8f, new Vector3(1.2f, .7f, 3.75f), _beforeBus, body.rotation,
                Layers.Mask(Layers.Zombie, Layers.Character), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                var z = _beforeBus[i].GetComponentInParent<ZombieView>();
                _beforeBus[i].TryGetComponent(out ColonistView c);
                if (z == null && c == null || z != null && z.Thrown) continue;
                Vec3 at = (z != null ? z.transform.position : c.transform.position).ToSim();
                if (!_game.Session.Traffic.BusAgainst(at, .3f, out StreetTraffic.Bus by, out Vec3 way, out float closing) || by != bus) continue;
                // Those it has struck hard are lying or flying already.
                if (z != null && _game.Session.World.Zombies.TryGetValue(z.Id, out ZombieState state) && (state.IsDown || state.IsDead)) continue;
                Vec3 side = SideOf(bus, at) * (closing > 0f ? 2.4f * dt : 0f);
                var offset = new Vector3(way.X + side.X, 0f, way.Z + side.Z);
                if (z != null) z.Budge(offset);
                else c.Budge(offset);
            }
        }

        private void Fling(in GameSession.BusBlow blow)
        {
            var way = new Vector3(blow.Way.X, 0f, blow.Way.Z);
            float fast = way.magnitude;
            ImpactRules.Throw(fast, out float along, out float up);
            Vector3 launch = way.normalized * along + Vector3.up * up;
            if (blow.Person)
            {
                if (!_game.Sync.Colonists.TryGetValue(blow.Who, out ColonistView c) || c == null) return;
                bool killed = _game.Session.World.Colonists.TryGetValue(blow.Who, out var state) && state.Activity == Domain.Colony.ColonistActivity.Down;
                c.Struck(killed ? launch : way, killed);
                Thud(c.transform.position, way, fast);
            }
            else
            {
                if (!_game.Sync.Zombies.TryGetValue(blow.Who, out ZombieView z) || z == null || z.Thrown) return;
                if (ImpactRules.BlowAt(fast) == BodyBlow.Throw) z.Throw(launch);
                Thud(z.transform.position, way, fast);
            }
        }

        private void Thud(Vector3 body, Vector3 way, float fast)
        {
            float hard = Mathf.Clamp01(fast / 16f);
            Vector3 at = body + Vector3.up * .9f;
            _game.Blood?.Hit(at, way, .35f + .75f * hard);
            _game.Audio?.PlayAt("hit_flesh", at, .6f + .4f * hard);
            _game.Audio?.PlayAt("impact_metal", at, .25f + .55f * hard);
        }
    }
}
