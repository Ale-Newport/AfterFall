using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Which sides of a building the rooms of a storey look out of, through a window or an outer door. From the other sides
    /// nothing in such a room can be seen from outside, and no sun reaches it. Rooms joined by an opening without a door
    /// count as one; what lies behind a door counts only while the door is shut (<see cref="Doors"/>). Everything is in the
    /// building's own frame: X to the right, Z towards the front.
    /// </summary>
    public sealed class RoomSight
    {
        /// <summary>The sides of a building, and what only somebody inside sees.</summary>
        public const int Front = 1, Back = 2, Right = 4, Left = 8, Inside = 16, All = 31;

        private const float Step = 0.5f, Edge = 0.15f, Margin = 1f;

        private readonly List<PlanRoom> _rooms = new List<PlanRoom>();
        private readonly int[] _sides;
        private readonly float _halfWidth, _halfDepth;

        // How far in the windows of each side lie at most (a storey may step back from its plan's edge).
        private readonly float _front = float.MaxValue, _back = float.MinValue, _right = float.MaxValue, _left = float.MinValue;

        /// <summary>The keys of the doors between two rooms of the storey. The rest holds only while all of them are there and shut.</summary>
        public HashSet<string> Doors { get; } = new HashSet<string>(StringComparer.Ordinal);

        public RoomSight(BuildingPlan plan, int floor)
        {
            _halfWidth = plan.Width * 0.5f;
            _halfDepth = plan.Depth * 0.5f;
            foreach (PlanRoom r in plan.Rooms)
                if (r.Floor == floor) _rooms.Add(r);
            _sides = new int[_rooms.Count];
            for (int i = 0; i < _sides.Length; i++) _sides[i] = Inside;
            var doors = new List<PlanFixture>();
            foreach (PlanFixture f in plan.Fixtures)
                if (f.Floor == floor && f.DefId.StartsWith("door", StringComparison.Ordinal)) doors.Add(f);

            var joined = new List<(int A, int B)>();
            foreach (PlanWall w in plan.Walls)
            {
                if (w.Floor != floor) continue;
                foreach (PlanOpening o in w.Openings)
                {
                    bool along = w.AlongX;
                    float x = along ? w.X0 + Math.Sign(w.X1 - w.X0) * o.Center : w.X0, z = along ? w.Z0 : w.Z0 + Math.Sign(w.Z1 - w.Z0) * o.Center;
                    int above = RoomAt(along ? x : x + Step, along ? z + Step : z), below = RoomAt(along ? x : x - Step, along ? z - Step : z);
                    if (w.Exterior)
                    {
                        if (below >= 0)
                        {
                            _sides[below] |= along ? Front : Right;
                            if (along) _front = Math.Min(_front, z);
                            else _right = Math.Min(_right, x);
                        }
                        if (above >= 0)
                        {
                            _sides[above] |= along ? Back : Left;
                            if (along) _back = Math.Max(_back, z);
                            else _left = Math.Max(_left, x);
                        }
                        continue;
                    }
                    if (above < 0 || below < 0 || above == below) continue;
                    PlanFixture door = null;
                    float nearest = 0.8f;
                    foreach (PlanFixture d in doors)
                    {
                        float away = Math.Max(Math.Abs(d.X - x), Math.Abs(d.Z - z));
                        if (away >= nearest) continue;
                        nearest = away;
                        door = d;
                    }
                    if (door != null) Doors.Add(door.Key);
                    else joined.Add((above, below));
                }
            }
            // Two parts of a hall with no wall between them, or one in the other, are one room.
            for (int i = 0; i < _rooms.Count; i++)
                for (int k = i + 1; k < _rooms.Count; k++)
                    if (Open(plan, floor, _rooms[i], _rooms[k])) joined.Add((i, k));
            for (bool more = true; more;)
            {
                more = false;
                foreach ((int a, int b) in joined)
                {
                    int both = _sides[a] | _sides[b];
                    more |= both != _sides[a] || both != _sides[b];
                    _sides[a] = _sides[b] = both;
                }
            }
        }

        /// <summary>The sides from which something at a place on the storey can be seen; all of them where there is no room (a balcony).</summary>
        public int At(float x, float z)
        {
            int sides = 0;
            for (int i = 0; i < _rooms.Count; i++)
                if (Within(_rooms[i], x, z, Edge)) sides |= _sides[i];
            return sides == 0 ? All : sides;
        }

        /// <summary>The sides whose windows somebody at a place can look into, a step early; all of them for somebody in the building or right at it.</summary>
        public int From(float x, float z)
        {
            if (Math.Abs(x) < _halfWidth + Edge && Math.Abs(z) < _halfDepth + Edge) return All;
            return (z > _front - Margin ? Front : 0) | (z < _back + Margin ? Back : 0) | (x > _right - Margin ? Right : 0) | (x < _left + Margin ? Left : 0);
        }

        /// <summary>The sides that light from a direction (pointing towards the sun) falls on.</summary>
        public static int Lit(float x, float z) => (z > 0f ? Front : 0) | (z < 0f ? Back : 0) | (x > 0f ? Right : 0) | (x < 0f ? Left : 0);

        private int RoomAt(float x, float z)
        {
            for (int i = 0; i < _rooms.Count; i++)
                if (Within(_rooms[i], x, z, 0.02f)) return i;
            return -1;
        }

        private static bool Within(PlanRoom r, float x, float z, float edge) =>
            x >= Math.Min(r.X0, r.X1) - edge && x <= Math.Max(r.X0, r.X1) + edge && z >= Math.Min(r.Z0, r.Z1) - edge && z <= Math.Max(r.Z0, r.Z1) + edge;

        // Whether two rooms touch where no wall stands.
        private static bool Open(BuildingPlan plan, int floor, PlanRoom a, PlanRoom b)
        {
            float x0 = Math.Max(Math.Min(a.X0, a.X1), Math.Min(b.X0, b.X1)), x1 = Math.Min(Math.Max(a.X0, a.X1), Math.Max(b.X0, b.X1));
            float z0 = Math.Max(Math.Min(a.Z0, a.Z1), Math.Min(b.Z0, b.Z1)), z1 = Math.Min(Math.Max(a.Z0, a.Z1), Math.Max(b.Z0, b.Z1));
            const float Touch = -0.25f;
            if (x1 - x0 < Touch || z1 - z0 < Touch || x1 - x0 < 0.3f && z1 - z0 < 0.3f) return false;
            if (x1 - x0 > 0.3f && z1 - z0 > 0.3f) return true;
            // Along the line between them, clear of its ends, where other walls meet it.
            bool alongX = x1 - x0 > z1 - z0;
            float from = alongX ? x0 : z0, to = alongX ? x1 : z1, at = alongX ? (z0 + z1) * 0.5f : (x0 + x1) * 0.5f;
            for (float p = from + 0.12f; p <= to - 0.12f; p += 0.2f)
            {
                bool wall = false;
                foreach (PlanWall w in plan.Walls)
                {
                    if (w.Floor != floor || w.AlongX != alongX || Math.Abs((alongX ? w.Z0 : w.X0) - at) > 0.3f) continue;
                    float start = alongX ? w.X0 : w.Z0, end = alongX ? w.X1 : w.Z1;
                    wall |= p >= Math.Min(start, end) - 0.05f && p <= Math.Max(start, end) + 0.05f;
                }
                if (!wall) return true;
            }
            return false;
        }
    }
}
