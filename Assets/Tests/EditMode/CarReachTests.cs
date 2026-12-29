using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Somebody on foot at an open door: where they stand, how they get there, and that no leaf goes through them; and the chain between two vehicles.</summary>
    public sealed class CarReachTests
    {
        private const float Body = 0.35f, Open = 62f;
        private static readonly string[] Cabs = CarForge.Visuals.Where(v => v != "atv").ToArray();
        private static readonly Dictionary<string, CarFigures> Made = new Dictionary<string, CarFigures>();

        private static CarFigures Of(string visual)
        {
            lock (Made)
            {
                if (!Made.TryGetValue(visual, out CarFigures f)) Made[visual] = f = CarForge.Make(visual, 1).Figures;
                return f;
            }
        }

        /// <summary>How far a spot is from the open leaf, seen from above.</summary>
        private static float ToLeaf(CarFigures f, CarDoor d, Vector3 at)
        {
            float a = Open * MathF.PI / 180f;
            var hinge = new Vector2(d.Side * f.Side, d.Front);
            Vector2 leaf = new Vector2(d.Side * MathF.Sin(a), -MathF.Cos(a)) * (d.Front - d.Back), p = new Vector2(at.X, at.Z) - hinge;
            return (p - leaf * Math.Clamp(Vector2.Dot(p, leaf) / leaf.LengthSquared(), 0f, 1f)).Length();
        }

        [Test]
        public void WhoReachesIn_StandsInTheOpening([ValueSource(nameof(Cabs))] string visual)
        {
            CarFigures f = Of(visual);
            foreach (CarDoor d in f.Doors.Take(2))
            {
                Vector3 spot = CarReach.Opening(f, d, Open, Body), hand = CarReach.Hand(spot, f.Glovebox);
                Assert.Greater(spot.X * d.Side, f.Side + Body, "beside the body, not in it");
                Assert.Less(spot.X * d.Side, f.Side + Body + 0.1f, "close to it");
                Assert.That(spot.Z, Is.InRange(d.Back - 0.01f, d.Front - 0.3f), "before the opening");
                Assert.Greater(ToLeaf(f, d, spot), Body, "clear of the leaf");
                // From before its outer face the leaf would lie between them and the cabin.
                Assert.IsTrue(CarReach.Swept(f, d, Open, Body, spot, out _), "between the leaf and the body");
                Assert.Less(new Vector2(hand.X - spot.X, hand.Z - spot.Z).Length(), CarReach.Arm + 0.001f);
                Assert.Less(MathF.Abs(hand.X), f.Side - 0.1f, "the hands are inside");
                if (d.Side * f.Glovebox.X > 0f) Assert.Less(Vector3.Distance(hand, f.Glovebox), 0.12f, "from the passenger's side they get to the glovebox");
            }
        }

        [Test]
        public void TheWayIntoTheOpening_LeadsRoundTheLeaf([ValueSource(nameof(Cabs))] string visual)
        {
            CarFigures f = Of(visual);
            foreach (CarDoor d in f.Doors.Take(2))
            {
                Vector3 spot = CarReach.Opening(f, d, Open, Body);
                float length = d.Front - d.Back;
                int round = 0;
                for (int i = 0; i <= 24; i++)
                {
                    // From before the wing round to beside the rear door.
                    float a = i / 24f * MathF.PI * 0.9f;
                    var from = new Vector3(d.Side * (f.Side + 0.4f + MathF.Sin(a) * 1.8f), 0f, d.Front - length * 0.5f + MathF.Cos(a) * 2.2f);
                    if (ToLeaf(f, d, from) < Body) continue;
                    bool past = CarReach.Past(f, d, Open, Body, from, spot, out Vector3 by);
                    if (past) round++;
                    Vector3[] way = past ? new[] { from, by, spot } : new[] { from, spot };
                    for (int k = 1; k < way.Length; k++)
                        for (float t = 0f; t <= 1f; t += 0.05f)
                            Assert.Greater(ToLeaf(f, d, Vector3.Lerp(way[k - 1], way[k], t)), Body * 0.5f, $"from {from} {(past ? "round the leaf" : "straight")}: no way through it, at most a shoulder that slides along");
                }
                Assert.That(round, Is.InRange(4, 20), "from before the leaf one goes round it, from behind it straight");
            }
        }

        [Test]
        public void WhoShutsTheDoor_StepsOutOfItsWay([ValueSource(nameof(Cabs))] string visual)
        {
            CarFigures f = Of(visual);
            foreach (CarDoor d in f.Doors)
            {
                Assert.IsTrue(CarReach.Swept(f, d, Open, Body, CarReach.Opening(f, d, Open, Body), out Vector3 clear));
                Assert.IsFalse(CarReach.Swept(f, d, Open, Body, clear, out _), "from there nobody has to step aside again");
                Assert.Greater(clear.X * d.Side, f.Side + Body, "beside the body");
                var hinge = new Vector2(d.Side * f.Side, d.Front);
                float length = d.Front - d.Back;
                for (float a = 0f; a <= Open; a += 2f)
                {
                    float r = a * MathF.PI / 180f;
                    Vector2 end = hinge + new Vector2(d.Side * MathF.Sin(r), -MathF.Cos(r)) * length;
                    float off = Vector2.Distance(end, new Vector2(clear.X, clear.Z));
                    Assert.That(off, Is.InRange(Body * 0.9f, 1.15f), $"the end of the leaf passes at {a} degrees, and stays within an arm");
                }
                // Before its outer face, and well behind it, nobody is in its way.
                Assert.IsFalse(CarReach.Swept(f, d, Open, Body, new Vector3(d.Side * (f.Side + 0.6f), 0f, d.Front + 0.3f), out _));
                Assert.IsFalse(CarReach.Swept(f, d, Open, Body, new Vector3(d.Side * (f.Side + 0.6f), 0f, d.Back - 1f), out _));
            }
        }

        // ------------------------------------------------------------------ over an edge

        private static readonly Dictionary<string, CarModel> Models = new Dictionary<string, CarModel>();

        private static CarModel Model(string visual)
        {
            lock (Models)
            {
                if (!Models.TryGetValue(visual, out CarModel m)) Models[visual] = m = CarForge.Make(visual, 1);
                return m;
            }
        }

        private static readonly string[] All = CarForge.Visuals.ToArray();

        /// <summary>How far along a line the first face of a part is, as it stands open by a share; more than one if there is none on it.</summary>
        private static float Hit(CarPart part, float share, Vector3 from, Vector3 to)
        {
            float first = float.MaxValue;
            Matrix4x4 pose = part.Pose(share);
            Vector3[] points = part.Mesh.Vertices.Select(v => Vector3.Transform(v.P, pose)).ToArray();
            Vector3 way = to - from;
            foreach (List<int> faces in new[] { part.Mesh.Solid, part.Mesh.Glass })
                for (int t = 0; t < faces.Count; t += 3)
                {
                    Vector3 a = points[faces[t]], u = points[faces[t + 1]] - a, v = points[faces[t + 2]] - a, h = Vector3.Cross(way, v);
                    float det = Vector3.Dot(u, h);
                    if (MathF.Abs(det) < 1e-12f) continue;
                    float p = Vector3.Dot(from - a, h) / det;
                    Vector3 q = Vector3.Cross(from - a, u);
                    float r = Vector3.Dot(way, q) / det, far = Vector3.Dot(v, q) / det;
                    if (p >= 0f && r >= 0f && p + r <= 1f && far >= 0f) first = MathF.Min(first, far);
                }
            return first;
        }

        /// <summary>What a trunk, a bed, a rack or an engine bay looks like to somebody who works in it: which part is its lid, and whether that is open.</summary>
        private static IEnumerable<(bool Hood, bool Open)> Edges(string visual)
        {
            yield return (false, visual != "atv");
            if (visual == "pickup") yield return (false, false);
            if (visual != "atv") yield return (true, true);
        }

        [Test]
        public void WhoBendsOverAnEdge_HasTheirHandsInside_AndTheirHeadOutsideTheLid([ValueSource(nameof(All))] string visual)
        {
            CarModel m = Model(visual);
            CarFigures f = m.Figures;
            foreach ((bool hood, bool open) in Edges(visual))
                foreach (float x in new[] { -0.9f, -0.2f, 0f, 0.25f, 1.1f })
                {
                    string at = $"{visual}, {(hood ? "hood" : "back")} {(open ? "open" : "shut")}, from {x}";
                    float way = hood ? 1f : -1f, skin = hood ? f.Nose : -f.Tail;
                    Vector3 spot = CarReach.Over(f, hood, open, Body, new Vector3(x, 0f, way * (skin + 1.3f)), out Vector3 hand, out _);
                    // Inside by more than a hand is long, from behind a tailgate that is down as well.
                    Assert.Greater(skin - hand.Z * way, 0.14f, at + ": in over the edge");
                    float apart = spot.Z * way - hand.Z * way;
                    Assert.That(apart, Is.InRange(0.55f, 0.901f), at + ": as far as arms get from a body that bends");
                    Assert.AreEqual(spot.X, hand.X, 1e-4f, "straight ahead");
                    Assert.Less(MathF.Abs(hand.X), f.Side - 0.3f);

                    CarPart[] lids = hood ? new[] { m.Bonnet } : m.Lids.ToArray();
                    foreach (float side in new[] { -0.15f, 0f, 0.15f })
                    {
                        Vector3 palm = hand + new Vector3(side, 0f, 0f), elbow = palm + new Vector3(0f, 0.3f, way * 0.2f);
                        Assert.Greater(Hit(m.Body, 0f, elbow, palm), 1f, at + ": nothing of the body between the elbow and the hand");
                        // There is a floor below, and the hands are over it; a rack is made of bars.
                        if (!hood && visual != "atv") Assert.Less(Hit(m.Body, 0f, palm, palm - Vector3.UnitY), 1f, at + ": over a floor");
                        foreach (CarPart lid in lids) Assert.Greater(Hit(lid, open ? 1f : 0f, elbow, palm), 1f, at + ": the lid is not in the way");
                    }
                    if (visual == "atv") Assert.That(m.Body.Mesh.Vertices.Where(v => MathF.Abs(v.P.X) < 0.4f && MathF.Abs(v.P.Z - hand.Z) < 0.2f).Max(v => v.P.Y), Is.InRange(hand.Y - 0.12f, hand.Y - 0.01f), "on the rack");
                    // The farther the hands are off and the lower, the deeper the bow: where the pose of a search with both hands on their place has the head.
                    float bow = apart - 0.58f, high = hand.Y - 0.81f;
                    var head = new Vector3(spot.X, 1.44f - bow * 0.94f + high * 0.9f, spot.Z - way * (0.39f + bow * 0.56f - high * 0.4f));
                    foreach (CarPart lid in lids)
                        foreach (Vector3 size in new[] { new Vector3(0f, 0.11f, 0f), new Vector3(0f, 0.07f, -way * 0.09f), new Vector3(0f, 0f, -way * 0.11f), new Vector3(0f, 0.07f, way * 0.09f) })
                            if (open) Assert.Greater(Hit(lid, 1f, head, head + size), 1f, at + $": the head at {head} is not in the raised lid");
                    // And before they bend and after: the taller of the survivors measures 1.76 m.
                    foreach (CarPart lid in lids)
                        foreach (Vector3 aside in new[] { Vector3.Zero, new Vector3(0.09f, 0f, 0f), new Vector3(-0.09f, 0f, 0f), new Vector3(0f, 0f, 0.12f), new Vector3(0f, 0f, -0.12f) })
                            if (open) Assert.Greater(Hit(lid, 1f, spot + aside + Vector3.UnitY * 1.2f, spot + aside + Vector3.UnitY * 1.77f), 1f, at + ": nor when they stand up there");
                }
        }

        [Test]
        public void TheFloorOfTheTrunkStaysInsideTheTail([ValueSource(nameof(Cabs))] string visual)
        {
            CarPlan plan = CarPlans.Of(visual);
            if (plan.Back == BackDoor.Drop) return; // an open bed instead of a tray
            CarLoop foot = (plan.Box ?? plan.Lower).Foot;
            float end = plan.Tail + 0.05f;
            float y = plan.RearSeats ? plan.SillLine.At(end) + 0.08f : plan.FloorY;
            int corners = 0;
            foreach (CarVertex v in CarForge.Make(visual, 0).Body.Mesh.Vertices)
            {
                if (MathF.Abs(v.P.Z - end) > 0.001f || MathF.Abs(v.P.Y - y) > 0.001f || v.N.Y < 0.99f) continue;
                float u = v.P.X / foot.HalfAt(foot.BackSide);
                Assert.Greater(v.P.Z, foot.Back + (foot.BackSide - foot.Back) * u * u, visual);
                corners++;
            }
            Assert.GreaterOrEqual(corners, 2, visual);
        }

        [Test]
        public void WhoShutsTheTrunk_StepsOutOfTheWayOfItsLid([ValueSource(nameof(Cabs))] string visual)
        {
            CarModel m = Model(visual);
            CarFigures f = m.Figures;
            // How far behind the tail anything of the lids passes that is no farther aside than this.
            float Out(float x, float wide)
            {
                float far = 0f;
                foreach (CarPart lid in m.Lids)
                    for (float share = 0f; share <= 1f; share += 0.02f)
                    {
                        Matrix4x4 pose = lid.Pose(share);
                        foreach (CarVertex v in lid.Mesh.Vertices)
                        {
                            Vector3 p = Vector3.Transform(v.P, pose);
                            if (MathF.Abs(p.X - x) < wide) far = MathF.Max(far, f.Tail - p.Z);
                        }
                    }
                return far;
            }
            foreach (float x in new[] { -0.8f, -0.3f, 0f, 0.3f, 0.8f })
            {
                Vector3 worked = CarReach.Over(f, false, true, Body, new Vector3(x, 0f, f.Tail - 1.3f), out _, out _);
                float sweep = Out(worked.X, 0.25f);
                // Half as thick as wide, and with the hands before it.
                bool met = f.Tail - worked.Z < sweep + 0.12f, steps = CarReach.UnderLid(f, Body, worked, out Vector3 clear);
                if (met) Assert.IsTrue(steps, $"{visual}: from {worked} the lid, which gets {sweep:0.00} m out, would go through them");
                if (!steps) continue;
                if (visual == "van" || visual == "ambulance") Assert.Less(Vector2.Distance(new Vector2(clear.X, clear.Z), new Vector2(f.LidOpen.X, f.LidOpen.Z)), 0.85f, "within reach of the left door");
                else Assert.AreEqual(worked.X, clear.X, 1e-4f, "straight back");
                Assert.That(f.Tail - clear.Z, Is.InRange(Out(clear.X, 0.25f) + 0.3f, Out(0f, 2f) + 0.4f), "clear of it, and no farther than that");
                Assert.IsFalse(CarReach.UnderLid(f, Body, clear, out _), "from there nobody has to step back again");
            }
            Assert.IsFalse(CarReach.UnderLid(f, Body, new Vector3(f.Side + 0.4f, 0f, f.Tail - 0.3f), out _), "beside it");
            Assert.IsFalse(CarReach.UnderLid(f, Body, new Vector3(0f, 0f, f.Nose + 0.5f), out _), "before it");
            // The doors of a van and a high tailgate pass where one stood; the lid of a saloon goes up and down before them.
            bool high = visual == "van" || visual == "ambulance" || visual == "suv" || visual == "wagon" || visual == "hatchback";
            Assert.AreEqual(high, CarReach.UnderLid(f, Body, CarReach.Over(f, false, true, Body, new Vector3(0f, 0f, f.Tail - 1.3f), out _, out _), out _), visual);
        }

        [Test]
        public void TheWayToTheEdge_LeadsRoundTheCornerAndTheOpenDoors([ValueSource(nameof(All))] string visual)
        {
            CarFigures f = Of(visual);
            foreach ((bool hood, bool open) in Edges(visual))
            {
                float way = hood ? 1f : -1f, skin = hood ? f.Nose : -f.Tail;
                bool pair = !hood && (visual == "van" || visual == "ambulance");
                int round = 0, all = 0;
                for (float x = -2.4f; x <= 2.41f; x += 0.3f)
                    for (float z = -1f; z <= 2.2f; z += 0.2f)
                    {
                        var from = new Vector3(x, 0f, way * (skin + z));
                        // Not from within the body or an open door.
                        if (Clear(f, hood, open, from) < Body) continue;
                        Vector3 spot = CarReach.Over(f, hood, open, Body, from, out _, out Vector3? by);
                        // Close up to a tailgate that is down: it is no higher than the knees, and nobody bumps into it.
                        Assert.Greater(Clear(f, hood, open, spot), visual == "pickup" && !hood && open ? 0.25f : Body, "where they stand there is room");
                        all++;
                        if (by.HasValue) round++;
                        Vector3[] steps = by.HasValue ? new[] { from, by.Value, spot } : new[] { from, spot };
                        for (int k = 1; k < steps.Length; k++)
                            for (float t = 0f; t <= 1f; t += 0.04f)
                                Assert.Greater(Clear(f, hood, open, Vector3.Lerp(steps[k - 1], steps[k], t)), Body * 0.45f, $"{visual} {(hood ? "hood" : "back")}: from {from} by {by} to {spot}");
                    }
                Assert.That(round / (float)all, Is.InRange(0.15f, pair ? 0.85f : 0.75f), "round the corner from beside it, straight from behind");
            }
        }

        /// <summary>How far a spot is from the body, its bumpers and what stands open at the back of it, seen from above.</summary>
        private static float Clear(CarFigures f, bool hood, bool open, Vector3 at)
        {
            float To(Vector2 a, Vector2 b)
            {
                Vector2 p = new Vector2(at.X, at.Z), wall = b - a;
                return Vector2.Distance(p, a + wall * Math.Clamp(Vector2.Dot(p - a, wall) / wall.LengthSquared(), 0f, 1f));
            }
            float back = MathF.Min(f.Tail, f.HitchRear.Z), front = MathF.Max(f.Nose, f.HitchFront.Z);
            if (!hood && open && f.LidOpen.Y < f.LidHand.Y - 0.1f) back = f.LidOpen.Z;
            var nearest = new Vector2(MathF.Max(0f, MathF.Abs(at.X) - f.Side), MathF.Max(0f, MathF.Max(at.Z - front, back - at.Z)));
            float least = nearest.Length();
            if (!hood && MathF.Abs(f.LidOpen.X) > f.Side * 0.9f)
                foreach (float side in new[] { -1f, 1f }) least = MathF.Min(least, To(new Vector2(side * f.Side, f.Tail), new Vector2(side * MathF.Abs(f.LidOpen.X), f.LidOpen.Z)));
            return least;
        }

        // ------------------------------------------------------------------ the chain

        [Test]
        public void ASlackChain_LiesOnTheRoad_AndDoesNotSinkIntoIt([Values(0.4f, 1f, 1.7f, 2.3f, 2.8f, 2.99f, 3f, 3.05f)] float span, [Values(0f, 0.15f, -0.1f)] float slope)
        {
            var chain = new CarChain(40);
            Vector3 a = new Vector3(1f, 5.42f, 2f), b = a + new Vector3(0.6f, 0f, 0.8f) * span + new Vector3(0f, slope + 0.05f, 0f);
            float floorA = 5f, floorB = 5f + slope;
            chain.Lay(a, b, 3f, floorA, floorB);
            Vector3 line = b - a;
            float length = 0f;
            int lying = 0;
            for (int i = 0; i < chain.At.Length; i++)
            {
                Vector3 p = chain.At[i];
                float t = Math.Clamp(Vector2.Dot(new Vector2(p.X - a.X, p.Z - a.Z), new Vector2(line.X, line.Z)) / new Vector2(line.X, line.Z).LengthSquared(), 0f, 1f), floor = floorA + (floorB - floorA) * t;
                Assert.Greater(p.Y, floor + CarChain.Rest - 0.004f, $"link {i} is on the road, not in it");
                Assert.AreEqual(1f, chain.Along[i].Length(), 1e-3f);
                if (p.Y < floor + CarChain.Rest + 0.004f)
                {
                    lying++;
                    // Where it lies, the links lie with the road.
                    if (i > 0 && i < chain.At.Length - 1 && chain.At[i - 1].Y < floor + 0.05f && chain.At[i + 1].Y < floor + 0.05f) Assert.Less(MathF.Abs(chain.Along[i].Y), 0.35f, $"link {i} lies flat");
                }
                if (i > 0) length += Vector3.Distance(chain.At[i - 1], p);
            }
            Assert.Less(Vector3.Distance(chain.At[0], a), 0.08f, "hooked in at the one end");
            Assert.Less(Vector3.Distance(chain.At[^1], b), 0.08f, "and at the other");
            float far = Vector3.Distance(a, b);
            if (far > 2.2f && far < 2.95f) Assert.That(length, Is.InRange(2.75f, 3.25f), "its links are neither torn apart nor heaped up");
            if (span < 2.5f) Assert.Greater(lying, 6, "a slack one lies on the road");
            if (far >= 2.999f) Assert.AreEqual(0, lying, "a tight one hangs free");
        }

        [Test]
        public void TheChain_ComesTautWithoutAJerk()
        {
            CarChain one = new CarChain(40), two = new CarChain(40);
            Vector3 a = new Vector3(0f, 0.42f, 0f);
            for (float span = 1.2f; span < 3.05f; span += 0.01f)
            {
                one.Lay(a, new Vector3(0f, 0.45f, span), 3f, 0f, 0f);
                two.Lay(a, new Vector3(0f, 0.45f, span + 0.002f), 3f, 0f, 0f);
                for (int i = 0; i < one.At.Length; i++) Assert.Less(Vector3.Distance(one.At[i], two.At[i]), 0.06f, $"link {i} at {span} m");
            }
        }
    }
}
