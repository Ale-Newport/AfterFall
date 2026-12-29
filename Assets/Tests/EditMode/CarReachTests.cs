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
