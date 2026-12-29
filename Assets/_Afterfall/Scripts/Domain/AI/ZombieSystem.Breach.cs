using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// Which barrier an infected batters and from where: it goes up to what it batters, comes back when a blow threw it off,
    /// looks for the door when it has run against a wall, and leaves the barrier alone once its prey is on its own side.
    /// </summary>
    public sealed partial class ZombieSystem
    {
        /// <summary>How near the face of a barrier the arms still reach it (m). Bodies stop up to a metre and a half short of a wall.</summary>
        public const float StrikeReach = 1.7f;

        /// <summary>How far off a closed door may be for one stuck at a wall to go to it, and how much farther than straight on the way through it may be (m).</summary>
        public const float DoorSearch = 8f, DoorDetour = 6f;

        /// <summary>
        /// To a door on another floor the way leads off to the stairs first: how far it may go without getting nearer (m, and s
        /// at least), and how much a metre of height counts against a metre on the ground.
        /// </summary>
        private const float StairDetour = 21f, StairSeconds = 15f, StairWeight = 10f;

        /// <summary>Metres one may go without getting nearer to a door on its own floor before it takes it for blocked: a corner, or the end of a landing.</summary>
        private const float DoorCorner = 3.5f;

        /// <summary>What the blows at a barrier are on the noise board.</summary>
        private const string BreachSource = "breach";

        /// <summary>A door this much above or below its feet is on another floor and not in reach of its arms (m).</summary>
        private const float StoreyApart = 1.6f;

        /// <summary>Seen this far from where it was when the battering began, its prey has moved (m).</summary>
        private const float PreyMoved = 2f;

        /// <summary>Where an infected on the hunt is trying to get to.</summary>
        private static Vec3 GoalOf(ZombieState z) => z.Mode == ZombieMode.Investigate ? z.MoveTarget : z.LastKnownTarget;

        /// <summary>How many doors one stuck at a wall tries the way to, and how far before a door it would stand (m).</summary>
        private const int DoorsTried = 4;
        private const float BeforeDoor = 0.9f;

        private readonly List<(float Way, bool Within, Structure Barrier)> _barriers = new List<(float, bool, Structure)>();

        /// <summary>
        /// What it has to break to get on: of the barriers within reach and the closed doors of its floor farther along the wall, the
        /// one over which the way to its goal is shortest. A door it cannot walk up to, such as one inside the house it stands before,
        /// is none, unless it has it right in front of it. Nor is one that others batter already, as many as fit before it.
        /// </summary>
        private Structure BarrierTowards(ZombieState z, Vec3 goal)
        {
            Vec3 from = z.Position;
            Structure above = DoorOnFloorOf(z, goal);
            if (above != null) return above;
            float most = Vec3.DistanceXZ(from, goal) + DoorDetour;
            _barriers.Clear();
            foreach (Structure s in _world.StructuresNear(from, BreachReach + 16f))
            {
                if (!s.IsComplete || !HoldsUp(s, from) || Full(s)) continue;
                float to = Vec3.DistanceXZ(from, s.Position), way = to + Vec3.DistanceXZ(s.Position, goal);
                bool within = to - FootprintRadius(s) <= BreachReach;
                if (within || (IsDoor(s) && to <= DoorSearch && way < most)) _barriers.Add((way, within, s));
            }
            _barriers.Sort((p, q) => p.Way != q.Way ? p.Way.CompareTo(q.Way) : p.Barrier.Id.CompareTo(q.Barrier.Id));
            int tried = 0;
            foreach ((float _, bool _, Structure s) in _barriers)
            {
                if (!IsDoor(s)) return FirstBefore(s, from);
                if (tried++ < DoorsTried && WalksUpTo(z, s)) return s;
            }
            foreach ((float _, bool within, Structure s) in _barriers)
                if (within && Adapter.HasLineOfSight(z, s.Position + ToItsSide(s, z.Position) * 0.4f)) return s;
            return null;
        }

        /// <summary>
        /// What stands before a wall or barricade, or that itself: an outer row of wire holds them up before the wall behind it does.
        /// Null when that is taken already by as many as fit.
        /// </summary>
        private Structure FirstBefore(Structure chosen, Vec3 from)
        {
            Structure first = chosen;
            float nearest = EdgeDistance(chosen, from);
            foreach (Structure s in _world.StructuresNear(from, BreachReach + 16f))
            {
                if (s == chosen || !s.IsComplete || !HoldsUp(s, from)) continue;
                float off = EdgeDistance(s, from);
                if (off >= nearest || !Crosses(s, from, chosen.Position)) continue;
                first = s;
                nearest = off;
            }
            return Full(first) ? null : first;
        }

        /// <summary>
        /// Its goal is on another floor and the stairs are free: the closed door nearest to the goal up there that it can walk up
        /// to. Otherwise null.
        /// </summary>
        private Structure DoorOnFloorOf(ZombieState z, Vec3 goal)
        {
            if (Math.Abs(goal.Y - z.Position.Y) <= DoorRules.FloorReach || !(Adapter is IWayAdapter)) return null;
            _barriers.Clear();
            foreach (Structure s in _world.StructuresNear(goal, DoorSearch))
            {
                float to = Vec3.DistanceXZ(s.Position, goal);
                if (s.IsComplete && to <= DoorSearch && IsDoor(s) && HoldsUp(s, goal) && !Full(s)) _barriers.Add((to, false, s));
            }
            _barriers.Sort((p, q) => p.Way != q.Way ? p.Way.CompareTo(q.Way) : p.Barrier.Id.CompareTo(q.Barrier.Id));
            for (int i = 0; i < _barriers.Count && i < DoorsTried; i++)
                if (WalksUpTo(z, _barriers[i].Barrier)) return _barriers[i].Barrier;
            return null;
        }

        private bool Full(Structure s) => _batterers.TryGetValue(s.Id, out int n) && n >= MostBatterers;

        private bool IsDoor(Structure s) => _content.Building(s.DefId)?.IsDoor ?? false;

        /// <summary>Searches for a way in one tick: a siege of a house full of closed doors would ask for hundreds a second.</summary>
        private const int SearchesPerTick = 16;

        private int _searches;
        private float _longestWait, _nextLongest;

        private void GiveSearches()
        {
            _searches = SearchesPerTick;
            _longestWait = _nextLongest;
            _nextLongest = 0f;
        }

        /// <summary>Whether it may look for something to break in this tick. Those who have been held up longest come first.</summary>
        private bool MaySearch(ZombieState z)
        {
            if (!(Adapter is IWayAdapter) || (_searches > 0 && z.StallTime >= _longestWait - 0.05f)) return true;
            _nextLongest = Math.Max(_nextLongest, z.StallTime);
            return false;
        }

        /// <summary>Whether it gets to one side of a door on foot: the doors inside a house are of no use to one that stands before it.</summary>
        private bool WalksUpTo(ZombieState z, Structure door)
        {
            if (!(Adapter is IWayAdapter ways)) return true;
            _searches -= 2;
            Vec3 across = ToItsSide(door, z.Position) * BeforeDoor;
            return ways.WayTo(z, door.Position + across) != WayToGoal.Short || ways.WayTo(z, door.Position - across) != WayToGoal.Short;
        }

        /// <summary>The direction out of a door on the side on which a point lies.</summary>
        private static Vec3 ToItsSide(Structure door, Vec3 p)
        {
            double r = door.Yaw * Math.PI / 180.0;
            var across = new Vec3((float)Math.Sin(r), 0f, (float)Math.Cos(r));
            return (p.X - door.Position.X) * across.X + (p.Z - door.Position.Z) * across.Z < 0f ? across * -1f : across;
        }

        /// <summary>
        /// Whether there is a way in by now that needs no breaking: somebody opened the door beside it, or others got through
        /// elsewhere. Asked before every blow, so the rest of them pour through the first gap.
        /// </summary>
        private bool WayRound(ZombieState z) => Adapter is IWayAdapter ways && ways.WayTo(z, GoalOf(z)) == WayToGoal.Whole;

        /// <summary>It thinks for itself again for a while, and may lose interest, before it tries another barrier.</summary>
        private static void GiveUpBarrier(ZombieState z)
        {
            z.BreachTarget = EntityId.None;
            z.StallTime = 0f;
            z.LastGoalDistance = -1f;
        }

        /// <summary>A door that was opened or broken in the meantime holds nobody up any more.</summary>
        private bool StillInTheWay(Structure barrier)
        {
            BuildingDefinition def = _content.Building(barrier.DefId);
            return def == null || !def.IsDoor || !DoorRules.IsPassable(barrier, def);
        }

        /// <summary>
        /// Takes an infected up to the barrier it means to batter. True while it is on its way; false when it can strike from
        /// where it stands, or when it cannot get there (then <see cref="ZombieState.BreachTarget"/> is cleared unless its arms reach).
        /// </summary>
        private bool GoesUpTo(Structure target, ZombieState z, ZombieArchetype a, float dt)
        {
            bool door = IsDoor(target), level = !door || Math.Abs(target.Position.Y - z.Position.Y) <= StoreyApart;
            // Round a corner a door may be a step away on the map with a wall before it.
            bool seen = !door || (level && Adapter.HasLineOfSight(z, target.Position + ToItsSide(target, z.Position) * 0.4f));
            if (level && seen && EdgeDistance(target, z.Position) <= StrikeReach)
            {
                if (door) return TakesItsPlace(target, z, a, dt);
                z.StallTime = 0f;
                return false;
            }
            float speed = z.Mode == ZombieMode.Chase ? a.ChaseSpeed : a.InvestigateSpeed;
            float patience = level ? Math.Max(StallSeconds, DoorCorner / Math.Max(speed, 0.1f)) : Math.Max(StairSeconds, StairDetour / Math.Max(speed, 0.1f));
            if (z.StallTime >= patience)
            {
                // Others stand in the way: from close by it strikes over them, from farther off it gives up.
                if (!level || Vec3.DistanceXZ(target.Position, z.Position) > BreachReach + FootprintRadius(target)) GiveUpBarrier(z);
                return false;
            }
            z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
            var d = new ZombieDecision { Move = true, Destination = target.Position, Speed = speed };
            Adapter.Apply(z, a, d, dt);
            // Every step up the stairs counts, and one that comes to rest right under the door does not stand there for good.
            TrackProgress(z, d, seen ? WayToGoal.Unknown : WayToGoal.Short, dt, door ? Math.Abs(target.Position.Y - z.Position.Y) * StairWeight : 0f);
            return true;
        }

        /// <summary>
        /// How far from the face of a door's frame one stands that strikes the leaf in it: farther off the arms of the shortest do
        /// not reach the wood, nearer they are folded up before it (m).
        /// </summary>
        public const float ArmsRoom = 0.77f;

        /// <summary>How far from the side of a door's leaf it keeps, so that both hands land on the leaf and not on the wall beside it (m).</summary>
        public const float LeafSide = 0.4f;

        /// <summary>How near its place before a door is near enough, how fast it shuffles there (m/s), and the seconds after which it strikes from where it got to.</summary>
        private const float InPlaceWithin = 0.03f, ShufflePace = 1.1f, ShuffleSeconds = 1.6f;

        /// <summary>The room two of them need side by side before a door, and what a body needs from its middle to the leaf (m).</summary>
        private const float Elbows = 0.55f, BodyRoom = 0.4f;

        /// <summary>
        /// Brings one that batters a door straight before the leaf, at arm's length: from right up against it half a step back,
        /// from beside the opening half a step over. True while it is getting there. Where others or the walls leave it no room
        /// it strikes from where it stands.
        /// </summary>
        private bool TakesItsPlace(Structure door, ZombieState z, ZombieArchetype a, float dt)
        {
            Vec3 way = PlaceBefore(door, z.Position) - z.Position;
            way.Y = 0f;
            float left = way.Magnitude;
            // Thrown back from here, its way to the door begins anew.
            z.LastGoalDistance = -1f;
            if (left <= InPlaceWithin)
            {
                z.StallTime = 0f;
                return false;
            }
            if (z.StallTime < ShuffleSeconds) z.StallTime += dt;
            // What a blow still throws it comes first.
            if (z.PushX == 0f && z.PushZ == 0f)
            {
                // Off a leaf it leans on at once: a body is never moved to a place inside a barrier.
                float pace = Math.Max(ShufflePace * dt, BodyRoom - EdgeDistance(door, z.Position));
                Vec3 step = left <= pace ? way : way * (pace / left);
                if (!SomeoneAt(z, z.Position + step))
                {
                    z.PushX = step.X;
                    z.PushZ = step.Z;
                }
            }
            if (z.StallTime >= ShuffleSeconds) return false;
            z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
            Adapter.Apply(z, a, new ZombieDecision { FaceTarget = true, FacePosition = Before(door, z.Position) }, dt);
            return true;
        }

        /// <summary>Where one stands to strike a door, on the side of it on which it is.</summary>
        private Vec3 PlaceBefore(Structure door, Vec3 p)
        {
            Vec3 place = Before(door, p) + ToItsSide(door, p) * ((_content.Building(door.DefId)?.SizeZ ?? 0f) * 0.5f + ArmsRoom);
            place.Y = p.Y;
            return place;
        }

        /// <summary>The point of a barrier an infected strikes at: straight before it on a door's leaf, the middle of anything else.</summary>
        private Vec3 Before(Structure barrier, Vec3 p)
        {
            if (!IsDoor(barrier)) return barrier.Position;
            Local(barrier, p, out float x, out _);
            float most = Math.Max(0f, _content.Building(barrier.DefId).SizeX * 0.5f - LeafSide);
            x = Math.Max(-most, Math.Min(most, x));
            double r = barrier.Yaw * Math.PI / 180.0;
            return barrier.Position + new Vec3((float)Math.Cos(r) * x, 0f, -(float)Math.Sin(r) * x);
        }

        /// <summary>Whether another one is in the way of a step: nearer to where it leads than this one is now.</summary>
        private bool SomeoneAt(ZombieState z, Vec3 place)
        {
            foreach (ZombieState other in _world.Zombies.Values)
            {
                if (other.Id == z.Id || other.IsDead || Math.Abs(other.Position.Y - place.Y) > StoreyApart) continue;
                float then = Vec3.DistanceXZ(other.Position, place);
                if (then < Elbows && then < Vec3.DistanceXZ(other.Position, z.Position)) return true;
            }
            return false;
        }

        /// <summary>Its prey is in plain sight somewhere else than when the battering began, and no barrier is between them.</summary>
        private bool PreyIsOut(ZombieState z, ZombiePerception p, Structure barrier) =>
            p.TargetVisible && p.TargetAlive && Vec3.DistanceXZ(p.TargetPosition, z.LastKnownTarget) > PreyMoved &&
            !Crosses(barrier, z.Position, p.TargetPosition) && !Barred(z.Position, p.TargetPosition) && CanReach(z, p.TargetPosition);

        /// <summary>Whether a closed door or one of the player's barriers, seen over or not, stands on the straight way between two points.</summary>
        private bool Barred(Vec3 from, Vec3 to)
        {
            foreach (Structure s in _world.StructuresNear(from, Math.Min(Vec3.DistanceXZ(from, to), 24f) + 2f))
                if (s.IsComplete && HoldsUp(s, from) && Crosses(s, from, to)) return true;
            return false;
        }

        /// <summary>Whether a structure is one the infected have to break: a closed door on their floor, or a barrier the player built (not a crate or a machine).</summary>
        private bool HoldsUp(Structure s, Vec3 from)
        {
            BuildingDefinition def = _content.Building(s.DefId);
            if (def == null) return false;
            // Doors on other floors of a building are not in reach, whatever the map distance.
            if (def.IsDoor) return !DoorRules.IsPassable(s, def) && Math.Abs(s.Position.Y - from.Y) <= DoorRules.FloorReach;
            return s.PlayerBuilt && def.BlocksMovement && def.IsDefensive;
        }

        /// <summary>Metres on the ground from a point to the nearest side of a structure's footprint (0 inside it).</summary>
        private float EdgeDistance(Structure s, Vec3 p)
        {
            BuildingDefinition def = _content.Building(s.DefId);
            if (def == null) return Vec3.DistanceXZ(s.Position, p);
            Local(s, p, out float x, out float z);
            float dx = Math.Max(0f, Math.Abs(x) - def.SizeX * 0.5f), dz = Math.Max(0f, Math.Abs(z) - def.SizeZ * 0.5f);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Whether the straight line between two points passes over a structure's footprint.</summary>
        private bool Crosses(Structure s, Vec3 from, Vec3 to)
        {
            BuildingDefinition def = _content.Building(s.DefId);
            if (def == null) return false;
            Local(s, from, out float x0, out float z0);
            Local(s, to, out float x1, out float z1);
            float enter = 0f, leave = 1f;
            return Clip(x0, x1 - x0, def.SizeX * 0.5f, ref enter, ref leave) && Clip(z0, z1 - z0, def.SizeZ * 0.5f, ref enter, ref leave);
        }

        private static bool Clip(float start, float along, float half, ref float enter, ref float leave)
        {
            if (Math.Abs(along) < 1e-5f) return Math.Abs(start) <= half;
            float a = (-half - start) / along, b = (half - start) / along;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
            return enter <= leave;
        }

        /// <summary>A point of the world in a structure's own axes.</summary>
        private static void Local(Structure s, Vec3 p, out float x, out float z)
        {
            double r = -s.Yaw * Math.PI / 180.0;
            float dx = p.X - s.Position.X, dz = p.Z - s.Position.Z;
            x = (float)(dx * Math.Cos(r) + dz * Math.Sin(r));
            z = (float)(-dx * Math.Sin(r) + dz * Math.Cos(r));
        }
    }
}
