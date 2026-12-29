using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    // The doors people run to: which of them open, who waits before one, and what becomes of somebody who finds one locked.
    public sealed partial class StreetTraffic
    {
        /// <summary>How long somebody tries the handle of a door that is locked before they run on.</summary>
        public const float TrySeconds = .9f;

        /// <summary>How long somebody who comes out of a house needs until they are on its doorstep.</summary>
        public const float OutSeconds = 1.6f;

        /// <summary>Those behind them turn round when somebody this near finds a door locked.</summary>
        private const float SeenTrying = 15f;

        /// <summary>Whether a street door lets people in: as it stands where its building is made, else as it would be found.</summary>
        public bool Opens(StreetMap.Door door) => !door.Real || (_host?.LetsIn(door.Key) ??
            !(FrontDoors.AsLeft(_world.Settings, _timeline, door.Shop, door.House, _world.Clock.ElapsedSeconds) && FrontDoors.Locked(_world.Seed, door.Key, door.Shop)));

        /// <summary>The door somebody at a point stands before, went in at or comes out of.</summary>
        public bool DoorAt(Vec3 at, out StreetMap.Door door)
        {
            door = default;
            return _map != null && _map.DoorAt(at, out door);
        }

        private bool BoardedUp(StreetMap.Door door) => door.Real && PlankRules.Boarded(_world.StructureAtKey(door.Key));

        /// <summary>Whether somebody who went in at a door cannot come out of it: it has been boarded up behind them.</summary>
        public bool ShutIn(Vec3 at) => DoorAt(at, out StreetMap.Door door) && BoardedUp(door);

        private static bool Tried(StreetMap.Door door, List<Vec3> shut)
        {
            foreach (Vec3 other in shut)
                if (Vec3.DistanceXZ(other, door.Middle) < .3f) return true;
            return false;
        }

        /// <summary>Where somebody's way ends, or where they stand.</summary>
        private static Vec3 Goal(StreetPerson p) => p.Path.Count > 0 ? p.Path[p.Path.Count - 1] : p.At;

        /// <summary>
        /// The first place before a door that belongs to nobody else: neither to a walker or driver but <paramref name="walker"/>, nor
        /// to somebody with a name but the one with this id. Those who went in come out at theirs again; when there is no other left
        /// one of those is taken, and only when all of them are taken by people on their way do two share the last.
        /// </summary>
        private Vec3 FreePlace(StreetMap.Door door, StreetPerson walker, long who)
        {
            if (!door.Real) return door.Step;
            for (int round = 0; round < 2; round++)
                for (int i = 0; i < StreetMap.Door.Places; i++)
                    if (!Taken(door.Place(i), walker, who, round == 0)) return door.Place(i);
            return door.Place(StreetMap.Door.Places - 1);
        }

        private bool Taken(Vec3 place, StreetPerson walker, long who, bool inside)
        {
            foreach (StreetPerson other in _fall.People)
                if (other != walker && other.ToDoor && (inside || other.Path.Count > 0) && Vec3.DistanceXZ(Goal(other), place) < .2f) return true;
            foreach (KeyValuePair<long, double> kv in _fall.Scared)
                if (kv.Key != who && _world.Colonists.TryGetValue(new EntityId(kv.Key), out ColonistState c) && (c.HasMoveTarget || (inside && _fall.Hidden.Contains(kv.Key))) &&
                    Vec3.DistanceXZ(c.MoveTarget, place) < .2f) return true;
            return false;
        }

        /// <summary>
        /// Somebody has come to a door. If it is locked they try it for a moment and will run on, and whoever was running to the same
        /// door turns to another at once. False when it lets them in, or they were not going to a door at all.
        /// </summary>
        private bool FindsShut(StreetPerson p)
        {
            if (!p.ToDoor || !_map.DoorAt(p.At, out StreetMap.Door door) || Opens(door)) return false;
            p.Shut.Add(door.Middle);
            foreach (StreetPerson other in _fall.People)
            {
                if (other == p || other.Mood != StreetMood.Flee || !other.ToDoor || Tried(door, other.Shut) || Vec3.DistanceXZ(other.At, p.At) > SeenTrying ||
                    !_map.DoorAt(Goal(other), out StreetMap.Door theirs) || !theirs.Same(door)) continue;
                other.Shut.Add(door.Middle);
                Bolt(other);
            }
            if (p.Mood != StreetMood.Flee) return true;
            p.Mood = StreetMood.Alert;
            p.Timer = TrySeconds;
            p.Yaw = Heading(door.Middle - p.At);
            return true;
        }

        /// <summary>
        /// Somebody is running past: whatever they run from, it is coming this way. It makes no difference whether that is a walker, a
        /// driver or one of the people with a name; <paramref name="who"/> is the one who asks, by id, if they have one.
        /// </summary>
        private bool Contagion(Vec3 at, out Vec3 from, long who)
        {
            from = default;
            foreach (StreetPerson p in _fall.People)
            {
                if (p.Mood != StreetMood.Flee || Vec3.DistanceXZ(p.At, at) > ContagionRadius) continue;
                from = p.Threat;
                return true;
            }
            foreach (KeyValuePair<long, double> kv in _fall.Scared)
            {
                if (kv.Key == who || !_world.Colonists.TryGetValue(new EntityId(kv.Key), out ColonistState c) || !c.HasMoveTarget || c.Activity != ColonistActivity.Moving ||
                    _fall.Hidden.Contains(kv.Key) || Vec3.DistanceXZ(c.Position, at) > ContagionRadius) continue;
                // They run from what is behind them.
                Vec3 way = c.MoveTarget - c.Position;
                way.Y = 0f;
                from = c.Position - way.Normalized * NoticeRadius;
                return true;
            }
            return false;
        }
    }
}
