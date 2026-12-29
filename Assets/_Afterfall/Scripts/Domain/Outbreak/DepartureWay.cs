using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>
    /// A free stretch of street down which the evacuation bus is seen to leave: it stands at the kerb, pulls out into the right-hand
    /// lane and drives on. It is looked for once, when a run ends well, and read from what is loaded already; nothing of it is saved.
    /// </summary>
    public sealed class DepartureWay
    {
        /// <summary>Half of the bus (m).</summary>
        public const float HalfWidth = 1.2f, HalfLength = 3.75f;

        /// <summary>What it must be able to drive at least, and the most that is looked at (m).</summary>
        public const float Shortest = 16f, Longest = 60f;

        /// <summary>No further than this has it come when the picture ends (m).</summary>
        public const float SeenWay = 30f;

        /// <summary>How far from the post a street may be (m).</summary>
        public const float Reach = 130f;

        // From the middle of the bus to its axles, and over how many metres it pulls out.
        private const float Axle = 2.4f, PullsOut = 13f;

        /// <summary>Room it keeps to what stands beside its way (m).</summary>
        private const float Room = .3f;

        /// <summary>So far from one another are half of the ways that are proposed (m).</summary>
        public const float Apart = 35f;

        private const float NarrowestStreet = 5.5f, KerbStreet = 7f;

        /// <summary>A street that bends by more than this at a junction (about 35 degrees) is another street.</summary>
        private const float StraightOn = .82f;

        // A point every metre: the middle of the street, the way it runs there, and how far to the right of it the bus drives.
        private readonly List<Vec3> _middle;
        private readonly float[] _aside;
        private readonly int _start;
        private readonly WorldLayout _layout;

        private DepartureWay(WorldLayout layout, List<Vec3> middle, float[] aside, int start, float length, float width)
        {
            _layout = layout;
            _middle = middle;
            _aside = aside;
            _start = start;
            Length = length;
            StreetWidth = width;
        }

        /// <summary>Metres from where it stands to where its way ends.</summary>
        public float Length { get; private set; }

        /// <summary>Between the kerbs, where it stands (m).</summary>
        public float StreetWidth { get; }

        /// <summary>Something else was found on it that far on.</summary>
        public void Shorten(float length) => Length = Math.Min(Length, Math.Max(0f, length));

        /// <summary>The bus <paramref name="metres"/> on: the ground under its middle, which way it points and how steep the street is (rise over run).</summary>
        public Vec3 At(float metres, out float yaw, out float slope)
        {
            float m = _start + Math.Clamp(metres, 0f, Length);
            Vec3 front = Lane(m + Axle), back = Lane(m - Axle), along = front - back;
            float high = _layout.CoarseHeightAt(front.X, front.Z), low = _layout.CoarseHeightAt(back.X, back.Z);
            yaw = (float)(Math.Atan2(along.X, along.Z) * 180 / Math.PI);
            slope = (high - low) / Math.Max(.1f, Vec3.DistanceXZ(front, back));
            return new Vec3((front.X + back.X) * .5f, (high + low) * .5f + .045f, (front.Z + back.Z) * .5f);
        }

        /// <summary>A place on the ground beside the street, <paramref name="aside"/> metres to the right of its middle.</summary>
        public Vec3 Beside(float metres, float aside)
        {
            float m = Math.Clamp(_start + metres, 0f, _middle.Count - 1);
            Vec3 at = Sample(_middle, m), right = Right(_middle, (int)Math.Round(m));
            return _layout.Ground(at.X + right.X * aside, at.Z + right.Z * aside);
        }

        private Vec3 Lane(float m)
        {
            m = Math.Clamp(m, 0f, _middle.Count - 1);
            int i = Math.Min((int)m, _middle.Count - 2);
            return Vec3.Lerp(_middle[i] + Right(_middle, i) * _aside[i], _middle[i + 1] + Right(_middle, i + 1) * _aside[i + 1], m - i);
        }

        private static Vec3 Sample(List<Vec3> line, float m)
        {
            int i = Math.Min((int)m, line.Count - 2);
            return Vec3.Lerp(line[i], line[i + 1], m - i);
        }

        private static Vec3 Right(List<Vec3> line, int i)
        {
            Vec3 way = line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)];
            way.Y = 0f;
            way = way.Normalized;
            return new Vec3(way.Z, 0f, -way.X);
        }

        // ------------------------------------------------------------------ what moves

        /// <summary>Metres to the nearest thing that moves before the bus, counted from its front; as far as it is looked for otherwise.</summary>
        public float Gap(float metres, StreetThings moving, float look = 18f)
        {
            float m = Math.Clamp(metres, 0f, Length);
            for (float on = 0f; on <= look; on += .75f)
                if (moving.Near(Lane(_start + m + HalfLength + on), HalfWidth + Room)) return on;
            return look;
        }

        /// <summary>Whether somebody or something that moves is where the bus will stand.</summary>
        public bool Taken(StreetThings moving)
        {
            for (float on = -HalfLength - 3f; on <= HalfLength + 5f; on += .75f)
                if (moving.Near(Lane(_start + on), HalfWidth + Room)) return true;
            return false;
        }

        /// <summary>Whether any of these things lies where the bus waits or on the part of its way that is seen.</summary>
        public bool Crosses(StreetThings things)
        {
            for (float on = -HalfLength - 1f; on <= Math.Min(Length, SeenWay) + HalfLength; on += .75f)
                if (things.Near(Lane(_start + on), HalfWidth + Room)) return true;
            return false;
        }

        /// <summary>
        /// The ways the bus may take now, in the order they are tried: none where it would stand on somebody, or where a bus of the
        /// city is <paramref name="coming"/>. Those with nothing on the part that is seen come first (<paramref name="quiet"/> of
        /// them), for on the others it might have to wait before it has got anywhere.
        /// </summary>
        public static List<DepartureWay> Open(List<DepartureWay> ways, StreetThings moving, StreetThings coming, out int quiet, StreetThings approaching = null)
        {
            var open = new List<DepartureWay>();
            quiet = 0;
            foreach (DepartureWay way in ways)
            {
                if (way.Taken(moving) || way.Crosses(coming)) continue;
                // Drivers may brake or turn aside, so their projected paths only affect preference.
                if (way.Crosses(moving) || approaching != null && way.Crosses(approaching)) open.Add(way);
                else open.Insert(quiet++, way);
            }
            return open;
        }

        // ------------------------------------------------------------------ the search

        private readonly struct Link
        {
            public readonly Vec3 A, B;
            public readonly float Width;
            public readonly bool OneWay;

            public Link(Vec3 a, Vec3 b, float width, bool oneWay)
            {
                A = a;
                B = b;
                Width = width;
                OneWay = oneWay;
            }
        }

        /// <summary>
        /// The best few ways out along the streets near a post, the best first: long, close by and clear of houses, parked cars, wrecks,
        /// bodies, posts and everything built. Empty where no street is free for long enough.
        /// </summary>
        public static List<DepartureWay> Find(WorldState world, StreetMap map, StreetTraffic traffic, Vec3 post, int most = 16)
        {
            WorldLayout layout = world.Layout;
            StreetThings still = StreetThings.Standing(world, traffic, post, Reach + Longest + 20f);
            var links = new List<Link>();
            var meets = new Dictionary<long, List<int>>();
            for (int i = 0; i < layout.FixedRoadCount; i++)
            {
                RoadPath road = layout.Roads[i];
                if (!road.Paved || road.Rail || road.FootOnly || road.Airside || road.Width < NarrowestStreet) continue;
                for (int k = 1; k < road.Points.Count; k++)
                {
                    Vec3 a = road.Points[k - 1], b = road.Points[k];
                    if (Vec3.DistanceXZ(a, b) < .5f || WorldLayout.DistanceToSegmentXZ(post.X, post.Z, a, b, out _) > Reach + Longest) continue;
                    Meet(meets, a, links.Count);
                    Meet(meets, b, links.Count);
                    links.Add(new Link(a, b, road.Width, road.OneWay));
                }
            }
            var found = new List<(float Worth, DepartureWay Way)>();
            for (int i = 0; i < links.Count; i++)
            {
                if (WorldLayout.DistanceToSegmentXZ(post.X, post.Z, links[i].A, links[i].B, out _) > Reach) continue;
                Along(layout, links, meets, i, true, map, still, post, found);
                if (!links[i].OneWay) Along(layout, links, meets, i, false, map, still, post, found);
            }
            found.Sort((x, y) => y.Worth.CompareTo(x.Worth));
            var best = new List<(float Worth, DepartureWay Way)>();
            void Take(float apart, int upTo)
            {
                foreach ((float worth, DepartureWay way) in found)
                {
                    if (best.Count >= upTo) return;
                    Vec3 at = way.At(0f, out float yaw, out _);
                    if (!best.Exists(o => Vec3.DistanceXZ(o.Way.At(0f, out float other, out _), at) < apart && Math.Cos((other - yaw) * Math.PI / 180) > .5)) best.Add((worth, way));
                }
            }
            // Half of them well apart: what closes one stretch of a street mostly closes the next few metres too.
            Take(Apart, most / 2);
            Take(9f, most);
            best.Sort((x, y) => y.Worth.CompareTo(x.Worth));
            return best.ConvertAll(b => b.Way);
        }

        private static long Node(Vec3 p) => ((long)Math.Round(p.X * 2) << 32) ^ (uint)(int)Math.Round(p.Z * 2);

        private static void Meet(Dictionary<long, List<int>> meets, Vec3 p, int link)
        {
            if (!meets.TryGetValue(Node(p), out List<int> there)) meets[Node(p)] = there = new List<int>();
            there.Add(link);
        }

        /// <summary>The street that goes on straightest from the end of a link, or -1 where it ends at another.</summary>
        private static int Next(List<Link> links, Dictionary<long, List<int>> meets, int from, Vec3 end, Vec3 way, bool backwards)
        {
            int next = -1;
            float straightest = StraightOn;
            foreach (int i in meets[Node(end)])
            {
                if (i == from) continue;
                bool begins = Node(links[i].A) == Node(end);
                if (links[i].OneWay && begins == backwards) continue;
                Vec3 on = begins ? links[i].B - links[i].A : links[i].A - links[i].B;
                on.Y = 0f;
                on = on.Normalized;
                float straight = on.X * way.X + on.Z * way.Z;
                if (straight <= straightest) continue;
                straightest = straight;
                next = i;
            }
            return next;
        }

        private static void Along(WorldLayout layout, List<Link> links, Dictionary<long, List<int>> meets, int link, bool forth, StreetMap map, StreetThings still, Vec3 post, List<(float, DepartureWay)> found)
        {
            const float runUp = HalfLength + Axle + 2f;
            Link here = links[link];
            Vec3 a = forth ? here.A : here.B, b = forth ? here.B : here.A;
            // A little of what lies behind, for its tail, and as much of what lies ahead as it may drive.
            var line = new List<Vec3> { a, b };
            var widths = new List<float> { here.Width };
            float behind = 0f, ahead = Vec3.DistanceXZ(a, b);
            float first = ahead;
            for (int at = link, steps = 0; behind < runUp && steps < 8; steps++)
            {
                Vec3 way = Flat(line[0] - line[1]);
                int next = Next(links, meets, at, line[0], way, true);
                if (next < 0) break;
                Vec3 far = Node(links[next].A) == Node(line[0]) ? links[next].B : links[next].A;
                behind += Vec3.DistanceXZ(far, line[0]);
                line.Insert(0, far);
                widths.Insert(0, links[next].Width);
                at = next;
            }
            for (int at = link, steps = 0; ahead < first + Longest + runUp && steps < 24; steps++)
            {
                Vec3 end = line[line.Count - 1], way = Flat(end - line[line.Count - 2]);
                int next = Next(links, meets, at, end, way, false);
                if (next < 0) break;
                Vec3 far = Node(links[next].A) == Node(end) ? links[next].B : links[next].A;
                ahead += Vec3.DistanceXZ(far, end);
                line.Add(far);
                widths.Add(links[next].Width);
                at = next;
            }
            List<Vec3> middle = Metres(line, widths, out List<float> width);
            if (middle.Count < Shortest + 2f * runUp) return;

            bool Clear(int i, float aside)
            {
                Vec3 p = middle[i] + Right(middle, i) * aside;
                return !still.Near(p, HalfWidth + Room) && !map.Inside(p, HalfWidth + Room);
            }
            float Lane(int i) => Math.Max(1.35f, Math.Min(width[i] * .25f, 2.2f));
            float Kerb(int i) => width[i] >= KerbStreet ? width[i] * .5f - HalfWidth - .25f : Lane(i);
            var free = new bool[middle.Count];
            for (int i = 0; i < free.Length; i++) free[i] = Clear(i, Lane(i));

            for (float from = behind + 2f; from < behind + first; from += 5f)
            {
                int start = (int)Math.Round(from), tail = (int)Math.Ceiling(HalfLength + .5f);
                if (start < Axle + tail || start + Shortest > middle.Count) continue;
                float near = Vec3.DistanceXZ(middle[start], post);
                if (near > Reach) continue;
                // At the kerb if nobody has parked there, or else in the lane.
                var aside = new float[middle.Count];
                bool kerb = true;
                for (int i = 0; i < aside.Length; i++)
                {
                    float on = Math.Clamp((i - start - 2f) / PullsOut, 0f, 1f);
                    aside[i] = Kerb(i) + (Lane(i) - Kerb(i)) * on * on * (3f - 2f * on);
                    if (kerb && i >= start - tail && i <= start + 2 + PullsOut) kerb = Clear(i, aside[i]);
                }
                if (!kerb)
                    for (int i = 0; i < aside.Length; i++) aside[i] = Lane(i);
                int end = start - tail;
                while (end < middle.Count && end < start + Longest + tail && (kerb && end <= start + 2 + PullsOut || free[end])) end++;
                float length = end - 1 - start - tail - .5f;
                if (length < Shortest) continue;
                // A long way first, then one near the post, on a street with room to stand aside and look.
                float worth = Math.Min(length, 40f) - near * .12f + Math.Min(width[start], 10f) + (kerb ? 4f : 0f);
                found.Add((worth, new DepartureWay(layout, middle, aside, start, Math.Min(length, Longest), width[start])));
            }
        }

        private static Vec3 Flat(Vec3 way)
        {
            way.Y = 0f;
            return way.Normalized;
        }

        /// <summary>The line with its corners cut, as a point every metre, and how wide the street is at each.</summary>
        private static List<Vec3> Metres(List<Vec3> line, List<float> widths, out List<float> width)
        {
            const float cut = 6f;
            var round = new List<Vec3> { line[0] };
            var wide = new List<float>();
            for (int i = 1; i < line.Count; i++)
            {
                Vec3 a = line[i - 1], b = line[i];
                float length = Vec3.DistanceXZ(a, b), half = Math.Min(cut, length * .4f);
                if (i > 1)
                {
                    // Across the corner at a, from the end of the last straight to the beginning of this one.
                    Vec3 on = Vec3.Lerp(a, b, half / length), off = round[round.Count - 1];
                    for (int k = 1; k <= 4; k++)
                    {
                        float t = k / 4f;
                        round.Add(Vec3.Lerp(Vec3.Lerp(off, a, t), Vec3.Lerp(a, on, t), t));
                        wide.Add(Math.Min(widths[i - 2], widths[i - 1]));
                    }
                }
                round.Add(i < line.Count - 1 ? Vec3.Lerp(b, a, half / length) : b);
                wide.Add(widths[i - 1]);
            }
            var metres = new List<Vec3> { round[0] };
            width = new List<float> { wide[0] };
            float left = 1f;
            for (int i = 1; i < round.Count; i++)
            {
                float length = Vec3.DistanceXZ(round[i - 1], round[i]), on = left;
                for (; on <= length; on += 1f)
                {
                    metres.Add(Vec3.Lerp(round[i - 1], round[i], on / length));
                    width.Add(wide[i - 1]);
                }
                left = on - length;
            }
            return metres;
        }
    }

    /// <summary>Things in the streets around a place as circles on the plan, found again by where they are.</summary>
    public sealed class StreetThings
    {
        private const float Cell = 8f;
        private readonly Dictionary<long, List<(Vec3 At, float Radius)>> _cells = new Dictionary<long, List<(Vec3, float)>>();
        private readonly List<List<(Vec3 At, float Radius)>> _used = new List<List<(Vec3, float)>>();
        private Vec3 _about;
        private float _reach;

        public int Count { get; private set; }

        /// <summary>Empties it for another look around a place.</summary>
        public void Clear(Vec3 about, float reach)
        {
            foreach (List<(Vec3, float)> cell in _used) cell.Clear();
            _used.Clear();
            Count = 0;
            _about = about;
            _reach = reach;
        }

        public void Add(Vec3 at, float radius)
        {
            if (Math.Abs(at.X - _about.X) > _reach || Math.Abs(at.Z - _about.Z) > _reach) return;
            long key = Key((int)Math.Floor(at.X / Cell), (int)Math.Floor(at.Z / Cell));
            if (!_cells.TryGetValue(key, out List<(Vec3, float)> cell)) _cells[key] = cell = new List<(Vec3, float)>();
            if (cell.Count == 0) _used.Add(cell);
            cell.Add((at, radius));
            Count++;
        }

        /// <summary>A car, as a row of circles along its middle.</summary>
        public void AddCar(Vec3 at, float yaw, float halfWidth, float halfLength)
        {
            Vec3 along = WorldGenerator.Rotate(new Vec3(0f, 0f, 1f), yaw);
            float radius = halfWidth * 1.12f, end = Math.Max(0f, halfLength - halfWidth);
            int steps = Math.Max(1, (int)Math.Ceiling(end / halfWidth));
            for (int i = -steps; i <= steps; i++) Add(at + along * (end * i / steps), radius);
        }

        private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

        /// <summary>Whether anything reaches within <paramref name="room"/> of a point.</summary>
        public bool Near(Vec3 p, float room)
        {
            int x = (int)Math.Floor(p.X / Cell), z = (int)Math.Floor(p.Z / Cell);
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (_cells.TryGetValue(Key(x + i, z + j), out List<(Vec3 At, float Radius)> cell))
                        foreach ((Vec3 at, float radius) in cell)
                        {
                            float dx = at.X - p.X, dz = at.Z - p.Z, reach = radius + room;
                            if (dx * dx + dz * dz < reach * reach) return true;
                        }
            return false;
        }

        /// <summary>What stays where it is: parked cars and wrecks, trees, lamps and signals, everything built, and the dead.</summary>
        public static StreetThings Standing(WorldState world, StreetTraffic traffic, Vec3 about, float reach)
        {
            var things = new StreetThings();
            things.Clear(about, reach);
            foreach (VehicleState v in world.Vehicles.Values)
            {
                (float width, float length) = traffic.HalfSizeOf(v);
                things.AddCar(v.Position, v.Yaw, width, length);
            }
            foreach (ResourceNodeState n in world.ResourceNodes.Values)
                if (!n.Depleted)
                {
                    if (n.DefId.StartsWith("wreck", StringComparison.Ordinal)) things.AddCar(n.Position, n.Yaw, 1f, 2.4f);
                    else things.Add(n.Position, .7f * n.Scale);
                }
            foreach (Construction.Structure s in world.Structures.Values) things.Add(s.Position, 1.5f);
            foreach (Corpses.CorpseState c in world.Corpses.Values) things.Add(c.Position, .9f);
            for (int z = WorldLayout.ChunkOf(about.Z - reach); z <= WorldLayout.ChunkOf(about.Z + reach); z++)
                for (int x = WorldLayout.ChunkOf(about.X - reach); x <= WorldLayout.ChunkOf(about.X + reach); x++)
                {
                    ChunkContent c = world.Layout.GetChunk(x, z);
                    if (c == null) continue;
                    foreach ((Vec3 point, float _, ChunkContent.Kerb _) in c.StreetSides) things.Add(point, .35f);
                    foreach ((Vec3 point, float _) in c.TownLamps) things.Add(point, .25f);
                }
            foreach (StreetTraffic.District area in traffic.Districts)
                if (Math.Abs(area.A.X - about.X) < reach && Math.Abs(area.A.Z - about.Z) < reach)
                    foreach (Vec3 post in area.Posts) things.Add(post, .2f);
            return things;
        }

        /// <summary>
        /// Fills it with what moves in the streets now: the traffic, everybody on foot, and the <paramref name="services"/> that go
        /// by a timetable. The infected are not in this picture (<see cref="DepartureRun"/>).
        /// </summary>
        public void Watch(WorldState world, StreetTraffic traffic, IReadOnlyList<VehicleState> services, Vec3 about, float reach)
        {
            Clear(about, reach);
            // Every frame: by number, for walking through a list behind its interface makes garbage.
            AddCars(traffic.Cars);
            AddCars(traffic.NearbyCars);
            AddCars(traffic.Sirens);
            for (int i = 0; i < traffic.Nearby.Count; i++)
            {
                StreetTraffic.District area = traffic.Nearby[i];
                if (area.Shown && area.Panic == null) Add(area.Position, .5f);
            }
            for (int i = 0; i < traffic.People.Count; i++)
                if (traffic.People[i].InStreet) Add(traffic.People[i].At, .5f);
            foreach (Colony.ColonistState c in world.Colonists.Values) Add(c.Position, .5f);
            for (int i = 0; services != null && i < services.Count; i++)
                if (services[i].DefId == ServiceBus) AddCar(services[i].Position, services[i].Yaw, DepartureWay.HalfWidth, DepartureWay.HalfLength);
        }

        /// <summary>Adds the way that whoever is on a crossing still has before them: they will be in the street when the bus comes.</summary>
        public void Walkers(StreetTraffic traffic)
        {
            foreach (StreetTraffic.District area in traffic.Nearby)
            {
                if (!area.Walking || !area.Shown || area.Panic != null) continue;
                Vec3 from = area.Position, to = area.Returning ? area.A : area.B;
                float far = Vec3.DistanceXZ(from, to);
                for (float m = 1f; m < far; m++) Add(Vec3.Lerp(from, to, m / far), .5f);
            }
        }

        private void AddCars(IReadOnlyList<StreetTraffic.Car> cars)
        {
            for (int i = 0; i < cars.Count; i++)
                if (cars[i].OnDuty) AddCar(cars[i].Vehicle.Position, cars[i].Vehicle.Yaw, cars[i].HalfWidth, cars[i].HalfLength);
        }

        /// <summary>Streets the drivers could reach during a departure, even if they are still a block away at boarding.</summary>
        public void Approaches(StreetTraffic traffic, float seconds)
        {
            void Ahead(IReadOnlyList<StreetTraffic.Car> cars, bool sirens)
            {
                foreach (StreetTraffic.Car car in cars)
                {
                    if (!car.OnDuty || !car.Route.Near(_about, _reach + 5f)) continue;
                    double start = car.Route.TimeAt(car.Metres);
                    float until = seconds * (sirens ? StreetTraffic.SirenHaste : car.Haste);
                    for (float later = .25f; later < until + .25f; later += .25f)
                    {
                        Vec3 at = car.Route.Sample(start + later, out Vec3 forward, out _);
                        at += new Vec3(forward.Z, 0f, -forward.X) * car.Side;
                        AddCar(at, (float)(Math.Atan2(forward.X, forward.Z) * 180 / Math.PI), car.HalfWidth, car.HalfLength);
                    }
                }
            }
            Ahead(traffic.Cars, false);
            Ahead(traffic.NearbyCars, false);
            Ahead(traffic.Sirens, true);
        }

        private const string ServiceBus = "service_bus";

        /// <summary>
        /// Adds wherever the buses of the city's lines will be in the next <paramref name="seconds"/>. They keep to their timetable
        /// in the lane that <see cref="BusRun"/> plans and stop for nobody.
        /// </summary>
        public void Timetable(WorldState world, OutbreakTimeline fall, float seconds)
        {
            if (!(world.Layout.Chunks is BasinWorld basin)) return;
            double now = world.Clock.ElapsedSeconds;
            foreach (TransitLine line in basin.Lines)
            {
                if (line.From.Mode != "Bus") continue;
                VehicleState bus = line.CreateVehicle();
                double end = fall == null ? double.PositiveInfinity : fall.LineEndsAt(line.From.Position, line.To.Position);
                line.Locate(line.Until(end, now), bus);
                // Its mean speed over the round (m/s): too far away to come by, or how often to look so that no gap is left between two places.
                float fast = line.Length / (line.HalfPeriod - 12);
                if (Vec3.DistanceXZ(bus.Position, _about) > _reach * 1.5f + seconds * fast) continue;
                for (float later = 0f; later <= seconds; later += Math.Min(.5f, 6f / fast))
                {
                    line.Locate(line.Until(end, now + later), bus);
                    AddCar(bus.Position, bus.Yaw, DepartureWay.HalfWidth, DepartureWay.HalfLength);
                }
            }
        }
    }
}
