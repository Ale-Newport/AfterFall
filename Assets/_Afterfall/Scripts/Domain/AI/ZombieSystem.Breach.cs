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
        /// is none, unless it has it right in front of it.
        /// </summary>
        private Structure BarrierTowards(ZombieState z, Vec3 goal)
        {
            Vec3 from = z.Position;
            float most = Vec3.DistanceXZ(from, goal) + DoorDetour;
            _barriers.Clear();
            foreach (Structure s in _world.StructuresNear(from, BreachReach + 16f))
            {
                if (!s.IsComplete || !HoldsUp(s, from)) continue;
                float to = Vec3.DistanceXZ(from, s.Position), way = to + Vec3.DistanceXZ(s.Position, goal);
                bool within = to - FootprintRadius(s) <= BreachReach;
                if (within || (IsDoor(s) && to <= DoorSearch && way < most)) _barriers.Add((way, within, s));
            }
            _barriers.Sort((p, q) => p.Way != q.Way ? p.Way.CompareTo(q.Way) : p.Barrier.Id.CompareTo(q.Barrier.Id));
            int tried = 0;
            foreach ((float _, bool _, Structure s) in _barriers)
                if (!IsDoor(s) || (tried++ < DoorsTried && WalksUpTo(z, s))) return s;
            foreach ((float _, bool within, Structure s) in _barriers)
                if (within && Adapter.HasLineOfSight(z, s.Position + ToItsSide(s, z.Position) * 0.4f)) return s;
            return null;
        }

        private bool IsDoor(Structure s) => _content.Building(s.DefId)?.IsDoor ?? false;

        /// <summary>Whether it gets to one side of a door on foot: the doors inside a house are of no use to one that stands before it.</summary>
        private bool WalksUpTo(ZombieState z, Structure door)
        {
            if (!(Adapter is IWayAdapter ways)) return true;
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
            if (EdgeDistance(target, z.Position) <= StrikeReach)
            {
                z.StallTime = 0f;
                return false;
            }
            if (z.StallTime >= StallSeconds)
            {
                // Others stand in the way: from close by it strikes over them, from farther off it gives up.
                if (Vec3.DistanceXZ(target.Position, z.Position) > BreachReach + FootprintRadius(target)) GiveUpBarrier(z);
                return false;
            }
            z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
            var d = new ZombieDecision { Move = true, Destination = target.Position, Speed = z.Mode == ZombieMode.Chase ? a.ChaseSpeed : a.InvestigateSpeed };
            Adapter.Apply(z, a, d, dt);
            TrackProgress(z, d, dt);
            return true;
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
