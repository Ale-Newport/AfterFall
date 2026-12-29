using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>A tree that is cut down: its trunk is the stump's other half, and comes to lie before it, not through it.</summary>
    public class TreeFallTests
    {
        private static IEnumerable<(TreeKind Kind, int Variant)> Trees()
        {
            for (int shape = 0; shape < TreeForge.Shapes; shape++)
            {
                TreeForge.ShapeAt(shape, out TreeKind kind, out int variant);
                yield return (kind, variant);
            }
        }

        [Test]
        public void TheTrunkBeginsWhereTheStumpEnds_AndIsClosedThere()
        {
            foreach ((TreeKind kind, int variant) in Trees())
            {
                string what = $"{kind} {variant}";
                TreeMesh whole = TreeForge.Grow(kind, variant, 0).Bark, wood = TreeForge.CutTrunk(kind, variant, whole).Bark, stump = TreeForge.CutStump(kind, variant).Bark;
                TreeCut cut = TreeForge.CutOf(kind, variant, whole);
                Assert.AreEqual(cut.Middle.Y - 0.004f, Trunk(wood).Min(p => p.Y), 1e-4f, what + ": nothing of the foot hangs from it");
                Assert.AreEqual(whole.Points.Count - Trunk(whole).Count(), wood.Points.Count - Trunk(wood).Count(), what + ": every bough comes along, down to the lowest");
                Assert.AreEqual(whole.Points.Max(p => p.Y), wood.Points.Max(p => p.Y), 1e-4f, what + ": it is as tall as it stood");
                Assert.IsTrue(wood.Triangles.All(i => i >= 0 && i < wood.Points.Count), what);
                Assert.Less(wood.Points.Count, 65000, what);
                // The rims are the same line, so that no gap shows before it moves.
                float rim = stump.Points.Where(p => Math.Abs(p.Y - cut.Middle.Y) < 1e-4f).Max(p => Level(p, cut)), other = Trunk(wood).Where(p => Math.Abs(p.Y - cut.Middle.Y) < 1e-4f).Max(p => Level(p, cut));
                Assert.AreEqual(rim, other, 1e-4f, what);
                Assert.AreEqual(rim, cut.Radius, 1e-4f, what);

                // The sawn face looks down, is pale, and covers the whole cut: no look into a hollow trunk.
                float face = 0f;
                for (int i = 0; i < wood.Triangles.Count; i += 3)
                {
                    Vector3 a = wood.Points[wood.Triangles[i]], b = wood.Points[wood.Triangles[i + 1]], c = wood.Points[wood.Triangles[i + 2]];
                    if (wood.Sway[wood.Triangles[i]].X > 0f || Math.Max(a.Y, Math.Max(b.Y, c.Y)) > cut.Middle.Y - 0.003f) continue;
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    Assert.LessOrEqual(n.Y, 0f, what + ": it looks down");
                    face -= n.Y * 0.5f;
                }
                Assert.Greater(face, 3.1416f * cut.Radius * cut.Radius * 0.6f, what + ": closed");
            }
        }

        // Boughs sway, the trunk does not.
        private static IEnumerable<Vector3> Trunk(TreeMesh m) => m.Points.Where((p, i) => m.Sway[i].X <= 0f);

        private static float Level(Vector3 p, in TreeCut cut) => new Vector2(p.X - cut.Middle.X, p.Z - cut.Middle.Z).Length();

        /// <summary>How far the stump reaches from its middle to one side, at every height: its rows up to the cut.</summary>
        private static float StumpAt(List<Vector3> stump, Vector3 middle, Vector3 side, float height)
        {
            float reach = 0f;
            foreach (Vector3 p in stump)
            {
                Vector3 off = p - middle;
                float along = off.X * side.X + off.Z * side.Z, beside = Math.Abs(off.X * side.Z - off.Z * side.X);
                if (p.Y >= height - 0.03f && beside < 0.1f) reach = Math.Max(reach, along);
            }
            return reach;
        }

        [Test]
        public void OnItsWayDownNoPartOfTheTrunkGoesThroughTheStump([Values(0f, 1.9f, 4.1f)] float yaw, [Values(-0.12f, 0f, 0.12f)] float slope)
        {
            foreach ((TreeKind kind, int variant) in Trees())
            {
                string what = $"{kind} {variant}, turned {yaw}, slope {slope}";
                TreeMesh whole = TreeForge.Grow(kind, variant, 0).Bark;
                TreeCut cut = TreeForge.CutOf(kind, variant, whole);
                const float wide = 1.1f, tall = 0.95f;
                var way = new Vector3(0.6f, 0f, 0.8f);
                float drop = slope * TreeFall.Reach(cut, wide);
                var fall = new TreeFall(cut, yaw, wide, tall, way, 88f * 3.14159f / 180f - (float)Math.Atan(slope), drop);
                Quaternion stood = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
                var size = new Vector3(wide, tall, wide);
                List<Vector3> stump = TreeForge.CutStump(kind, variant).Bark.Points.Where(p => p.Y <= cut.Middle.Y + 0.001f).Select(p => Vector3.Transform(p * size, stood)).ToList();
                Vector3 middle = Vector3.Transform(cut.Middle * size, stood);
                List<Vector3> butt = Trunk(TreeForge.CutTrunk(kind, variant, whole).Bark).Where(p => p.Y < cut.Middle.Y + 1.2f && Level(p, cut) < cut.Radius * 1.5f).ToList();

                Vector3 last = Vector3.Zero;
                for (float t = 0f; t <= TreeFall.Falls + 1f; t += 0.03f)
                {
                    fall.At(t, out Vector3 foot, out Quaternion turn);
                    if (t == 0f) Assert.Less(foot.Length(), 1e-4f, what + ": it begins where it stood");
                    Assert.Less((foot - last).Length(), 0.35f, $"{what}: it leaps at {t:0.00} s");
                    last = foot;
                    foreach (Vector3 p in butt)
                    {
                        Vector3 at = Vector3.Transform(p * size, turn) + foot, off = at - middle;
                        if (at.Y > middle.Y - 0.03f) continue;
                        float out2 = new Vector2(off.X, off.Z).Length();
                        Vector3 side = out2 < 1e-3f ? way : new Vector3(off.X / out2, 0f, off.Z / out2);
                        Assert.Greater(out2, StumpAt(stump, middle, side, at.Y) - 0.05f, $"{what}: wood in the stump at {t:0.00} s, {at.Y:0.00} m over the ground");
                    }
                }
                // Then it lies on the ground before it, along the slope, its lowest side in the grass.
                fall.At(TreeFall.Falls + TreeFall.Lies, out Vector3 lies, out Quaternion still);
                Vector3 end = Vector3.Transform(cut.Middle * size, still) + lies;
                Assert.Less((end - fall.Butt).Length(), 0.01f, what);
                Assert.Greater(Vector3.Dot(end - middle, way), cut.Foot * wide, what + ": before the foot of the stump");
                float low = butt.Where(p => p.Y < cut.Middle.Y + 0.05f).Min(p => (Vector3.Transform(p * size, still) + lies).Y) - drop;
                Assert.That(low, Is.InRange(-0.08f, 0.05f), what + ": on the ground");
                Vector3 up = Vector3.Transform(Vector3.UnitY, still);
                Assert.That(up.Y / Vector3.Dot(up, way), Is.InRange(slope - 0.01f, slope + 0.08f), what + ": along the slope");
            }
        }
    }
}
