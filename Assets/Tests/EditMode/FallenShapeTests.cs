using System;
using System.Linq;
using System.Numerics;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What lies about on a pavement after the fall: clothes, wheels and splinters, by their shape.</summary>
    public sealed class FallenShapeTests
    {
        private static Func<int, float> Noise(int seed) => i =>
        {
            uint h = unchecked((uint)(seed * 73856093) ^ (uint)((i + 7) * 19349663));
            h = unchecked((h ^ (h >> 13)) * 1274126177u);
            return ((h ^ (h >> 16)) & 0xffff) / 65536f;
        };

        private static Vector3 Normal(FallenShapes.Shape s, int t)
        {
            Vector3 a = s.Corners[s.Triangles[t]].At, b = s.Corners[s.Triangles[t + 1]].At, c = s.Corners[s.Triangles[t + 2]].At;
            return Vector3.Cross(b - a, c - a);
        }

        private static void Sound(FallenShapes.Shape s)
        {
            Assert.IsTrue(s.Triangles.All(i => i >= 0 && i < s.Corners.Count));
            foreach (FallenShapes.Corner c in s.Corners)
            {
                Assert.AreEqual(1f, c.Normal.Length(), .01f);
                Assert.GreaterOrEqual(c.At.Y, 0f, "Nothing sticks in the ground");
            }
        }

        [Test]
        public void ClothesLieFlatInOneColor()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                FallenShapes.Shape s = FallenShapes.Garment(Noise(seed));
                Sound(s);
                float top = s.Corners.Max(c => c.At.Y), wide = s.Corners.Max(c => c.At.X) - s.Corners.Min(c => c.At.X), high = s.Corners.Max(c => c.At.Z) - s.Corners.Min(c => c.At.Z);
                Assert.That(top, Is.InRange(.015f, .045f), "Cloth on the ground, and no tent");
                Assert.That(Math.Max(wide, high), Is.InRange(.35f, 1.05f));
                float dark = s.Corners.Min(c => c.Shade), light = s.Corners.Max(c => c.Shade);
                Assert.LessOrEqual(light / dark, 1.17f, "One shade, give or take");
                for (int t = 0; t < s.Triangles.Count; t += 3) Assert.Greater(Normal(s, t).Y, 0f, $"Seed {seed}: every piece of it faces up");
            }
        }

        [Test]
        public void ABurntWheelHasItsRimSunkInTheTire()
        {
            for (int seed = 0; seed < 60; seed++)
            {
                FallenShapes.Shape s = FallenShapes.Wheel(Noise(seed));
                Sound(s);
                var tire = s.Corners.Where(c => c.Of == FallenShapes.Matter.Tire).ToList();
                var rim = s.Corners.Where(c => c.Of != FallenShapes.Matter.Tire).ToList();
                float Out(FallenShapes.Corner c) => new Vector2(c.At.X, c.At.Z).Length();
                // About one axis: the middle of each is over the middle of the other.
                foreach (var part in new[] { tire, rim })
                {
                    Assert.AreEqual(0f, part.Average(c => c.At.X), .002f);
                    Assert.AreEqual(0f, part.Average(c => c.At.Z), .002f);
                }
                Assert.Greater(tire.Min(Out), .2f, "The tire is a ring and no tub with a lid");
                Assert.Less(rim.Max(Out), tire.Min(Out) + .01f);
                Assert.Less(rim.Where(c => Out(c) < .18f).Max(c => c.At.Y), tire.Max(c => c.At.Y) - .025f, "The disc sits deeper than the tire");
                Assert.Greater(rim.Count(c => c.Of == FallenShapes.Matter.Hole), 4);
                for (int t = 0; t < s.Triangles.Count; t += 3)
                {
                    Vector3 middle = (s.Corners[s.Triangles[t]].At + s.Corners[s.Triangles[t + 1]].At + s.Corners[s.Triangles[t + 2]].At) / 3f, n = Normal(s, t);
                    if (n.LengthSquared() < 1e-14f) continue;
                    bool outside = new Vector2(middle.X, middle.Z).Length() > .29f;
                    Assert.IsTrue(outside ? n.X * middle.X + n.Z * middle.Z > 0f : n.Y > 0f, "Seen from outside and above");
                }
            }
        }

        [Test]
        public void SplintersAreSmallAndDarkWithOneBrightEdge()
        {
            FallenShapes.Shape s = FallenShapes.Splinters(Noise(3), 400, 1.9f, .25f, 1.2f);
            Sound(s);
            int glass = 0, edge = 0;
            double all = 0, bright = 0;
            for (int t = 0; t < s.Triangles.Count; t += 3)
            {
                Vector3[] p = { s.Corners[s.Triangles[t]].At, s.Corners[s.Triangles[t + 1]].At, s.Corners[s.Triangles[t + 2]].At };
                float longest = Math.Max(Vector3.Distance(p[0], p[1]), Math.Max(Vector3.Distance(p[1], p[2]), Vector3.Distance(p[2], p[0])));
                Assert.That(longest, Is.InRange(.015f, .095f), "Two to nine centimeters");
                Assert.Greater(Normal(s, t).Y, 0f);
                if (s.Corners[s.Triangles[t]].Of == FallenShapes.Matter.Edge)
                {
                    edge++;
                    bright += Normal(s, t).Length() / 2;
                }
                else
                {
                    glass++;
                    all += Normal(s, t).Length() / 2;
                }
                foreach (Vector3 q in p)
                {
                    Assert.Less(Math.Abs(q.X), 1f);
                    Assert.That(q.Z, Is.InRange(.2f, 1.25f));
                }
            }
            Assert.AreEqual(400, glass);
            Assert.AreEqual(400, edge);
            Assert.Less(bright / all, .35, "Only a line of light on each");
        }
    }
}
