using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// A building's rooms as a graph: which rooms open into which, through a doorway, an open-plan gap in
    /// the walls, a flight of stairs, or the front door to the outside (<see cref="Outside"/>).
    /// </summary>
    public sealed class RoomGraph
    {
        /// <summary>The node for the street (index <c>Rooms.Count</c> in <see cref="Links"/>).</summary>
        public int Outside => Rooms.Count;

        public readonly List<PlanRoom> Rooms = new List<PlanRoom>();

        /// <summary>For each room (and the outside, last), the rooms it opens into and how.</summary>
        public readonly List<List<(int To, string Via)>> Links = new List<List<(int, string)>>();

        public int IndexOf(PlanRoom r) => Rooms.IndexOf(r);

        public void Link(int a, int b, string via)
        {
            if (a == b || a < 0 || b < 0) return;
            foreach (var l in Links[a])
                if (l.To == b) return;
            Links[a].Add((b, via));
            Links[b].Add((a, via));
        }

        /// <summary>Rooms reachable from <paramref name="start"/> (by index; the outside counts as a node).</summary>
        public HashSet<int> Reachable(int start)
        {
            var seen = new HashSet<int> { start };
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int n = queue.Dequeue();
                foreach (var l in Links[n])
                    if (seen.Add(l.To)) queue.Enqueue(l.To);
            }
            return seen;
        }

        /// <summary>How many doorways or gaps a room has (stairs included).</summary>
        public int Degree(int room) => Links[room].Count;
    }

    /// <summary>
    /// Architectural checks on a <see cref="BuildingPlan"/>, so generated interiors stay buildings people
    /// could live in: every room reachable from the street through doors, gaps and stairs; doors in
    /// doorways and wide enough for agents; nothing standing in a doorway's swing or on a stair; furniture
    /// inside rooms; rooms that do not overlap and are big enough for what they are; bedrooms with a bed,
    /// bathrooms with a toilet, kitchens with somewhere to cook or keep food; stairs under their holes and
    /// gentle enough to climb. <see cref="Check"/> returns every problem found (empty when the plan is sound).
    /// </summary>
    public static class BuildingPlanValidator
    {
        /// <summary>Narrowest doorway the NavMesh agents (and the survivor with a pack) pass through.</summary>
        public const float MinDoorWidth = 1.6f;

        /// <summary>Clear space kept in front of and behind a door, where it swings and where people stand.</summary>
        public const float DoorClearance = 0.85f;

        public static RoomGraph Graph(BuildingPlan p)
        {
            var g = new RoomGraph();
            g.Rooms.AddRange(p.Rooms);
            for (int i = 0; i <= g.Rooms.Count; i++) g.Links.Add(new List<(int, string)>());

            // Doorways: the rooms (or the street) on either side of each door opening.
            foreach (PlanWall w in p.Walls)
            {
                foreach (PlanOpening o in w.Openings)
                {
                    if (o.Kind != PlanOpeningKind.Door) continue;
                    OpeningCentre(w, o, out float x, out float z);
                    float reach = w.Thickness * 0.5f + 0.35f;
                    float nx = w.AlongX ? 0f : 1f, nz = w.AlongX ? 1f : 0f;
                    int a = RoomIndex(g, p, w.Floor, x + nx * reach, z + nz * reach);
                    int b = RoomIndex(g, p, w.Floor, x - nx * reach, z - nz * reach);
                    if (w.Exterior && w.Floor == 0)
                    {
                        if (a < 0) a = g.Outside;
                        if (b < 0) b = g.Outside;
                    }
                    g.Link(a, b, "door");
                }
            }

            // Stairs: the room at the foot of each flight to the room where it arrives.
            foreach (PlanStair s in p.Stairs)
            {
                float dir = Math.Sign(s.ZEnd - s.ZStart);
                float x = (s.X0 + s.X1) * 0.5f;
                int foot = RoomIndex(g, p, s.FromFloor, x, s.ZStart - dir * 0.4f);
                if (foot < 0) foot = RoomIndex(g, p, s.FromFloor, x, s.ZStart + dir * 0.2f);
                int head = RoomIndex(g, p, s.FromFloor + 1, x, s.ZEnd + dir * 0.4f);
                if (head < 0) head = RoomIndex(g, p, s.FromFloor + 1, x, s.ZEnd - dir * 0.2f);
                g.Link(foot, head, "stairs");
            }

            // Open plan: rooms that touch along a stretch no wall closes.
            for (int i = 0; i < g.Rooms.Count; i++)
            {
                for (int j = i + 1; j < g.Rooms.Count; j++)
                {
                    PlanRoom a = g.Rooms[i], b = g.Rooms[j];
                    if (a.Floor != b.Floor) continue;
                    if (OpenBetween(p, a, b)) g.Link(i, j, "open");
                }
            }
            return g;
        }

        private static int RoomIndex(RoomGraph g, BuildingPlan p, int floor, float x, float z)
        {
            PlanRoom r = p.RoomAt(floor, x, z);
            return r == null ? -1 : g.IndexOf(r);
        }

        /// <summary>The centre of an opening in plan coordinates (on the wall's centre line).</summary>
        public static void OpeningCentre(PlanWall w, PlanOpening o, out float x, out float z)
        {
            if (w.AlongX)
            {
                x = Math.Min(w.X0, w.X1) + o.Center;
                z = w.Z0;
            }
            else
            {
                x = w.X0;
                z = Math.Min(w.Z0, w.Z1) + o.Center;
            }
        }

        /// <summary>Whether a point on a floor lies on a wall's solid part (not in one of its door openings).</summary>
        private static bool OnSolidWall(BuildingPlan p, int floor, float x, float z)
        {
            foreach (PlanWall w in p.Walls)
            {
                if (w.Floor != floor) continue;
                float half = w.Thickness * 0.5f + 0.08f;
                float u;
                if (w.AlongX)
                {
                    if (Math.Abs(z - w.Z0) > half) continue;
                    u = x - Math.Min(w.X0, w.X1);
                }
                else
                {
                    if (Math.Abs(x - w.X0) > half) continue;
                    u = z - Math.Min(w.Z0, w.Z1);
                }
                if (u < -0.05f || u > w.Length + 0.05f) continue;
                bool inDoor = false;
                foreach (PlanOpening o in w.Openings)
                    if (o.Kind == PlanOpeningKind.Door && Math.Abs(u - o.Center) < o.Width * 0.5f) inDoor = true;
                if (!inDoor) return true;
            }
            return false;
        }

        /// <summary>Two rooms on a floor share a boundary with at least 0.9 m of it open (no wall).</summary>
        private static bool OpenBetween(BuildingPlan p, PlanRoom a, PlanRoom b)
        {
            Rect(a, out float ax0, out float az0, out float ax1, out float az1);
            Rect(b, out float bx0, out float bz0, out float bx1, out float bz1);
            const float eps = 0.35f;
            // A shared vertical edge (constant x) or horizontal edge (constant z), allowing for wall thickness.
            float lo, hi, at;
            bool alongZ;
            if (Math.Abs(ax1 - bx0) < eps || Math.Abs(bx1 - ax0) < eps)
            {
                at = Math.Abs(ax1 - bx0) < eps ? (ax1 + bx0) * 0.5f : (bx1 + ax0) * 0.5f;
                lo = Math.Max(az0, bz0);
                hi = Math.Min(az1, bz1);
                alongZ = true;
            }
            else if (Math.Abs(az1 - bz0) < eps || Math.Abs(bz1 - az0) < eps)
            {
                at = Math.Abs(az1 - bz0) < eps ? (az1 + bz0) * 0.5f : (bz1 + az0) * 0.5f;
                lo = Math.Max(ax0, bx0);
                hi = Math.Min(ax1, bx1);
                alongZ = false;
            }
            else return false;
            if (hi - lo < 0.9f) return false;
            int run = 0;
            for (float t = lo + 0.1f; t < hi - 0.1f; t += 0.15f)
            {
                bool solid = alongZ ? OnSolidWall(p, a.Floor, at, t) : OnSolidWall(p, a.Floor, t, at);
                run = solid ? 0 : run + 1;
                if (run * 0.15f >= 0.9f) return true;
            }
            return false;
        }

        private static void Rect(PlanRoom r, out float x0, out float z0, out float x1, out float z1)
        {
            x0 = Math.Min(r.X0, r.X1);
            x1 = Math.Max(r.X0, r.X1);
            z0 = Math.Min(r.Z0, r.Z1);
            z1 = Math.Max(r.Z0, r.Z1);
        }

        private static bool IsDoor(PlanFixture f) => f.DefId.StartsWith("door", StringComparison.Ordinal);

        /// <summary>Decor that lies flat or hangs on a wall: it may share a doorway's floor or touch a wall.</summary>
        private static bool Flat(string kind) => kind == PlanDecor.Nothing || kind == "rug" || kind == "picture" || kind == "whiteboard" || kind == "lift";

        /// <summary>Every problem with the plan, as readable sentences (empty when it is sound).</summary>
        public static List<string> Check(BuildingPlan p)
        {
            var problems = new List<string>();
            string name = string.IsNullOrEmpty(p.Name) ? p.Id : p.Name;
            void Fail(string msg) => problems.Add($"{name}: {msg}");

            // Rooms: sensible sizes, no overlaps.
            for (int i = 0; i < p.Rooms.Count; i++)
            {
                PlanRoom r = p.Rooms[i];
                Rect(r, out float x0, out float z0, out float x1, out float z1);
                float w = x1 - x0, d = z1 - z0;
                if (Math.Min(w, d) < 1.2f) Fail($"{r.Name} on floor {r.Floor} is only {Math.Min(w, d):0.0} m across");
                if (w * d < 2.5f) Fail($"{r.Name} on floor {r.Floor} is only {w * d:0.0} m²");
                for (int j = i + 1; j < p.Rooms.Count; j++)
                {
                    PlanRoom o = p.Rooms[j];
                    if (o.Floor != r.Floor) continue;
                    Rect(o, out float ox0, out float oz0, out float ox1, out float oz1);
                    float ix = Math.Min(x1, ox1) - Math.Max(x0, ox0), iz = Math.Min(z1, oz1) - Math.Max(z0, oz0);
                    if (ix > 0.2f && iz > 0.2f) Fail($"{r.Name} and {o.Name} overlap on floor {r.Floor}");
                }
            }

            // Every room reachable from the street.
            RoomGraph g = Graph(p);
            HashSet<int> reach = g.Reachable(g.Outside);
            if (g.Degree(g.Outside) == 0) Fail("no way in from the street");
            for (int i = 0; i < g.Rooms.Count; i++)
                if (!reach.Contains(i)) Fail($"{g.Rooms[i].Name} on floor {g.Rooms[i].Floor} cannot be reached from the street");

            // Doorways.
            foreach (PlanWall w in p.Walls)
            {
                for (int i = 0; i < w.Openings.Count; i++)
                {
                    PlanOpening o = w.Openings[i];
                    if (o.Center - o.Width * 0.5f < -0.05f || o.Center + o.Width * 0.5f > w.Length + 0.05f)
                        Fail($"an opening on floor {w.Floor} runs past the end of its wall");
                    if (o.Kind == PlanOpeningKind.Door && o.Width < MinDoorWidth - 1e-3f)
                        Fail($"a doorway on floor {w.Floor} is {o.Width:0.00} m wide (at least {MinDoorWidth} m)");
                    if (o.Kind == PlanOpeningKind.Window && !w.Exterior)
                        Fail($"a window in an inner wall on floor {w.Floor}");
                    for (int j = i + 1; j < w.Openings.Count; j++)
                    {
                        PlanOpening q = w.Openings[j];
                        if (Math.Abs(o.Center - q.Center) < (o.Width + q.Width) * 0.5f - 0.01f)
                            Fail($"two openings overlap in a wall on floor {w.Floor}");
                    }
                }
            }
            foreach (PlanFixture door in p.Fixtures)
            {
                if (!IsDoor(door)) continue;
                bool hung = false;
                foreach (PlanWall w in p.Walls)
                {
                    if (w.Floor != door.Floor) continue;
                    foreach (PlanOpening o in w.Openings)
                    {
                        if (o.Kind != PlanOpeningKind.Door) continue;
                        OpeningCentre(w, o, out float x, out float z);
                        if (Math.Abs(x - door.X) < 0.25f && Math.Abs(z - door.Z) < 0.25f) hung = true;
                    }
                }
                if (!hung) Fail($"door {door.Key} is not in a doorway");
            }

            // Furniture: inside a room, clear of doorways (both sides) and of stair flights.
            foreach (PlanFixture f in p.Fixtures)
            {
                if (IsDoor(f)) continue;
                if (p.RoomAt(f.Floor, f.X, f.Z) == null) Fail($"{f.Key} on floor {f.Floor} is not in a room");
                CheckClear(p, f.Floor, f.X, f.Z, f.Key, Fail);
            }
            foreach (PlanDecor d in p.Decor)
            {
                if (d.Kind == "picture")
                {
                    PlanWall w = BuildingPlans.WallBehind(p, d, out float along, out float gap);
                    if (w == null || gap > BuildingPlans.PictureBack + 0.01f) Fail($"a picture on floor {d.Floor} at ({d.X:0.0}, {d.Z:0.0}) hangs on no wall");
                    else if (BuildingPlans.OverOpening(w, along, BuildingPlans.PictureWidth)) Fail($"a picture on floor {d.Floor} at ({d.X:0.0}, {d.Z:0.0}) hangs in an opening");
                }
                if (Flat(d.Kind)) continue;
                if (p.RoomAt(d.Floor, d.X, d.Z) == null) Fail($"a {d.Kind} on floor {d.Floor} at ({d.X:0.0}, {d.Z:0.0}) is not in a room");
                CheckClear(p, d.Floor, d.X, d.Z, "a " + d.Kind, Fail);
            }

            // What each kind of room needs.
            foreach (PlanRoom r in p.Rooms)
            {
                string n = r.Name.ToLowerInvariant();
                if (r.Function.Length != 0)
                    foreach (string issue in RoomInspection.Check(p, r)) Fail($"{r.Name} on floor {r.Floor} {issue}");
                if (n.Contains("bedroom") && !Has(p, r, "bed")) Fail($"{r.Name} on floor {r.Floor} has no bed");
                if (n.Contains("bathroom") && !Has(p, r, "toilet")) Fail($"{r.Name} on floor {r.Floor} has no toilet");
                if (n.Contains("kitchen") && !Has(p, r, "stove") && !Has(p, r, "kitchen") && !Has(p, r, "fridge") && !Has(p, r, "counter"))
                    Fail($"{r.Name} on floor {r.Floor} has nowhere to cook or keep food");
            }

            // Stairs: up through a hole, walkable, wide enough, inside the building.
            foreach (PlanStair s in p.Stairs)
            {
                if (s.FromFloor < 0 || s.FromFloor + 1 >= p.Floors) Fail($"a flight from floor {s.FromFloor} leads out of the building");
                float sx0 = Math.Min(s.X0, s.X1), sx1 = Math.Max(s.X0, s.X1), sz0 = Math.Min(s.ZStart, s.ZEnd), sz1 = Math.Max(s.ZStart, s.ZEnd);
                bool hole = false;
                foreach (PlanHole h in p.Holes)
                    if (h.Floor == s.FromFloor + 1 && Math.Min(h.X0, h.X1) <= sx0 + 0.05f && Math.Max(h.X0, h.X1) >= sx1 - 0.05f &&
                        Math.Min(h.Z0, h.Z1) <= sz1 - 1.5f && Math.Max(h.Z0, h.Z1) >= sz0 + 1.5f) hole = true;
                if (!hole) Fail($"the flight from floor {s.FromFloor} has no hole to rise through");
                double slope = Math.Atan2(p.FloorHeight, sz1 - sz0) * 180.0 / Math.PI;
                if (slope >= 35.0) Fail($"the flight from floor {s.FromFloor} is {slope:0}° steep");
                if (sx1 - sx0 < 1.4f - 1e-3f) Fail($"the flight from floor {s.FromFloor} is {sx1 - sx0:0.00} m wide");
                if (Math.Abs(sx0) > p.Width * 0.5f + 0.01f || Math.Abs(sx1) > p.Width * 0.5f + 0.01f ||
                    Math.Abs(sz0) > p.Depth * 0.5f + 0.01f || Math.Abs(sz1) > p.Depth * 0.5f + 0.01f)
                    Fail($"the flight from floor {s.FromFloor} sticks out of the building");
            }
            return problems;
        }

        /// <summary>A room holds a fixture or decor whose id contains <paramref name="what"/>.</summary>
        private static bool Has(BuildingPlan p, PlanRoom r, string what)
        {
            foreach (PlanFixture f in p.Fixtures)
                if (f.Floor == r.Floor && f.DefId.Contains(what) && p.RoomAt(f.Floor, f.X, f.Z) == r) return true;
            foreach (PlanDecor d in p.Decor)
                if (d.Floor == r.Floor && d.Kind.Contains(what) && p.RoomAt(d.Floor, d.X, d.Z) == r) return true;
            return false;
        }

        private static void CheckClear(BuildingPlan p, int floor, float x, float z, string what, Action<string> fail)
        {
            foreach (PlanWall w in p.Walls)
            {
                if (w.Floor != floor) continue;
                foreach (PlanOpening o in w.Openings)
                {
                    if (o.Kind != PlanOpeningKind.Door) continue;
                    OpeningCentre(w, o, out float dx, out float dz);
                    // The doorway itself and a square of clear floor either side of it.
                    float across = w.AlongX ? Math.Abs(x - dx) : Math.Abs(z - dz);
                    float depth = w.AlongX ? Math.Abs(z - dz) : Math.Abs(x - dx);
                    if (across < o.Width * 0.5f + 0.1f && depth < DoorClearance) fail($"{what} on floor {floor} blocks a doorway");
                }
            }
            foreach (PlanStair s in p.Stairs)
            {
                if (floor != s.FromFloor && floor != s.FromFloor + 1) continue;
                float sx0 = Math.Min(s.X0, s.X1), sx1 = Math.Max(s.X0, s.X1), sz0 = Math.Min(s.ZStart, s.ZEnd), sz1 = Math.Max(s.ZStart, s.ZEnd);
                if (x > sx0 && x < sx1 && z > sz0 && z < sz1) fail($"{what} on floor {floor} stands on a stair flight");
            }
        }
    }
}
