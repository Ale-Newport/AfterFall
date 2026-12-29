using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Leaves and boughs before the camera (AfterfallClearView.hlsl): a spray gives way as a whole and a bough ends in a point, never
    /// cut off along a line, and what is left hides neither the picture nor the survivor.
    /// </summary>
    public sealed class ClearViewTests
    {
        private static string Code(string file) =>
            Regex.Replace(File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", file)), @"//[^\n]*", "");

        private static IEnumerable<(string Name, TreeModel Model)> Grown()
        {
            for (int shape = 0; shape < TreeForge.Shapes; shape++)
            {
                TreeForge.ShapeAt(shape, out TreeKind kind, out int variant);
                for (int level = 0; level < TreeForge.Levels; level++) yield return ($"{kind} {variant}, level {level}", TreeForge.Grow(kind, variant, level));
            }
            foreach (ShrubKind kind in new[] { ShrubKind.YoungSpruce, ShrubKind.YoungBirch, ShrubKind.Hazel, ShrubKind.Bramble, ShrubKind.Berries })
                yield return ($"{kind}", TreeForge.Grow(kind, 0, 0));
            foreach (CropKind kind in Enum.GetValues(typeof(CropKind))) yield return ($"{kind}", TreeForge.Grow(kind, 2f, 2f));
            yield return ("felled pine", TreeForge.CutTrunk(TreeKind.Pine, 0, TreeForge.Grow(TreeKind.Pine, 0, 0).Bark));
        }

        /// <summary>The points of a mesh by the connected piece they belong to.</summary>
        private static IEnumerable<int[]> Pieces(TreeMesh m)
        {
            int[] piece = Enumerable.Range(0, m.Points.Count).ToArray();
            int Of(int i) => piece[i] == i ? i : piece[i] = Of(piece[i]);
            for (int i = 0; i < m.Triangles.Count; i += 3)
            {
                piece[Of(m.Triangles[i])] = Of(m.Triangles[i + 2]);
                piece[Of(m.Triangles[i + 1])] = Of(m.Triangles[i + 2]);
            }
            return Enumerable.Range(0, piece.Length).GroupBy(Of).Select(g => g.ToArray());
        }

        private static Vector3 Foot(TreeMesh m, int i) => new Vector3(m.Feet[i].X, m.Feet[i].Y, m.Feet[i].Z);

        [Test]
        public void AllCornersOfASprayKnowTheSameSpray()
        {
            int sprays = 0;
            float farthest = 0f;
            foreach ((string name, TreeModel t) in Grown())
            {
                foreach (TreeMesh m in new[] { t.Bark, t.Crown })
                {
                    Assert.AreEqual(m.Points.Count, m.Feet.Count, name);
                    Assert.AreEqual(m.Points.Count, m.Ways.Count, name);
                }
                foreach (int[] card in Pieces(t.Crown))
                {
                    int first = card[0];
                    if (t.Crown.Uvs[first].Z < 0f)
                    {
                        foreach (int i in card) Assert.IsTrue(t.Crown.Uvs[i].Z < 0f, $"{name}: a piece of wood in the crown stays as a whole");
                        continue;
                    }
                    sprays++;
                    Vector4 foot = t.Crown.Feet[first];
                    Vector3 way = t.Crown.Ways[first], middle = Foot(t.Crown, first) + way * foot.W;
                    Assert.Greater(foot.W, 0f, name);
                    Assert.AreEqual(1f, way.Length(), 1e-3f, name);
                    foreach (int i in card)
                    {
                        Assert.IsTrue(t.Crown.Feet[i] == foot && t.Crown.Ways[i] == way && t.Crown.Sway[i].Y == t.Crown.Sway[first].Y && t.Crown.Uvs[i].Z >= 0f, $"{name}: the corners of one spray differ");
                        // Across a clearing fewer and wider sprays fill a crown; none of those is ever near the camera.
                        if (!name.EndsWith("level 1") && !name.EndsWith("level 2")) farthest = Math.Max(farthest, (t.Crown.Points[i] - middle).Length() / foot.W);
                    }
                }
            }
            Assert.Greater(sprays, 10000);
            Assert.Less(farthest, 2.2f, "in halves of its length: a corner far from its spray would be left before the camera");
        }

        [Test]
        public void ABoughDrawsBackIntoItsMiddle_AndATrunkStaysWhereItIs()
        {
            int rings = 0;
            foreach ((string name, TreeModel t) in Grown())
            {
                TreeMesh m = t.Bark;
                for (int i = 0; i < m.Points.Count; i++)
                    if (m.Sway[i].X <= 0f) Assert.AreEqual(m.Points[i], Foot(m, i), $"{name}: a point of the trunk");
                    else Assert.Less((m.Points[i] - Foot(m, i)).Length(), 0.6f, $"{name}: a bough as thick as a house");
                // What lies between two rings is answered for by both of them, each for its half.
                for (int i = 0; i < m.Triangles.Count; i++)
                {
                    int one = m.Triangles[i], next = m.Triangles[i % 3 == 2 ? i - 2 : i + 1];
                    if (m.Sway[one].X > 0f && m.Sway[next].X > 0f) Assert.LessOrEqual((Foot(m, one) - Foot(m, next)).Length(), Math.Min(m.Feet[one].W, m.Feet[next].W) * 2f + 1e-3f, $"{name}: a piece of a bough that nobody answers for");
                }
                // The corners of a ring lie around the place they share.
                foreach (var ring in Enumerable.Range(0, m.Points.Count).Where(i => m.Sway[i].X > 0f).GroupBy(i => m.Feet[i]))
                {
                    if (ring.Count() < 4) continue;
                    rings++;
                    Vector3 middle = Vector3.Zero, foot = new Vector3(ring.Key.X, ring.Key.Y, ring.Key.Z);
                    foreach (int i in ring) middle += m.Points[i] / ring.Count();
                    float wide = ring.Max(i => (m.Points[i] - foot).Length());
                    Assert.Less((middle - foot).Length(), wide * 0.75f + 1e-4f, $"{name}: a ring of a bough beside its own middle");
                }
            }
            Assert.Greater(rings, 5000);
        }

        // ------------------------------------------------------------------ the rule of the shader

        private static float Saturate(float x) => Math.Max(0f, Math.Min(1f, x));

        private static float Turn(float phase) => phase * 0.618034f - (float)Math.Floor(phase * 0.618034f);

        /// <summary>AfterfallClearViewLeft, for a survivor one metre wide in the picture.</summary>
        private static float Left(Vector3 middle, float reach, float turn, Vector3 eye, Vector3 survivor)
        {
            Vector3 to = middle - eye, way = survivor - eye;
            float away = way.Length(), along = Vector3.Dot(to, way) / away;
            float aside = Math.Max(0f, (to - way * (along / away)).Length() - reach) * away / Math.Max(0.05f, along);
            float before = along < 0f ? 0f : Saturate((away - along + reach) * 2f - 0.4f);
            float gone = Math.Max(Saturate((2.2f + reach - to.Length()) / 0.9f), before * Saturate(2f - aside));
            return Saturate(1f + (turn - gone * (1f + 0.15f)) / 0.15f);
        }

        [Test]
        public void TheTestAndTheShaderUseTheSameRule()
        {
            string code = Regex.Replace(Code("AfterfallClearView.hlsl"), @"\s+", " ");
            StringAssert.Contains("AfterfallClearViewLeft(middleWS, input.foot.w * size, AfterfallClearViewTurn(input.sway.y))", Code("AfterfallWoodsBark.hlsl"));
            foreach (string line in new[]
            {
                "return frac(phase * 0.618034);",
                "float aside = max(0.0, length(to - way * (along / away)) - reach) * away / max(0.05, along) / _AfterfallClearView.w;",
                "float before = saturate((away - along + reach) * 2.0 - 0.4) * step(0.0, along);",
                "float gone = max(saturate((2.2 + reach - length(to)) / 0.9), before * saturate(2.0 - aside));",
                "const float soft = 0.15; return saturate(1.0 + (turn - gone * (1.0 + soft)) / soft);",
            }) StringAssert.Contains(line, code);
        }

        [Test]
        public void NothingOfACrownIsLeftBeforeTheEyeOrBeforeTheSurvivor()
        {
            int gone = 0, whole = 0, between = 0;
            var hidden = new List<string>();
            foreach ((TreeKind kind, int variant) in new[] { (TreeKind.Oak, 0), (TreeKind.Oak, 2), (TreeKind.Birch, 1), (TreeKind.Pine, 1), (TreeKind.Spruce, 0) })
            {
                TreeMesh m = TreeForge.Grow(kind, variant, 0).Crown;
                int[][] sprays = Pieces(m).Where(c => m.Uvs[c[0]].Z >= 0f).ToArray();
                for (int angle = 0; angle < 360; angle += 30)
                {
                    // The survivor stands beside the trunk, the camera 4.1 m behind them.
                    float a = angle * (float)Math.PI / 180f;
                    var ahead = new Vector3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                    Vector3 survivor = new Vector3(1.4f, 1.1f, 0.3f), eye = survivor - ahead * 4.1f + Vector3.UnitY * 1.7f;
                    foreach (int[] card in sprays)
                    {
                        int first = card[0];
                        float half = m.Feet[first].W, left = Left(Foot(m, first) + m.Ways[first] * half, half, Turn(m.Sway[first].Y), eye, survivor);
                        if (left <= 0f)
                        {
                            gone++;
                            continue;
                        }
                        if (left < 1f) between++;
                        else whole++;
                        foreach (int i in card)
                        {
                            Vector3 p = Vector3.Lerp(Foot(m, i), m.Points[i], left), way = survivor - eye;
                            float away = way.Length(), along = Vector3.Dot(p - eye, way) / away;
                            if ((p - eye).Length() < 0.9f) hidden.Add($"{kind} {variant} from {angle}: {(p - eye).Length():0.00} m before the eye");
                            // Before the survivor's chest, in the size it has where they stand.
                            else if (along > 0f && along < away - 0.7f && (p - eye - way * (along / away)).Length() * away / along < 0.35f)
                                hidden.Add($"{kind} {variant} from {angle}: before the survivor, {along:0.0} m from the eye");
                        }
                    }
                }
            }
            TestContext.WriteLine($"{gone} sprays gone, {between} drawing back, {whole} whole");
            Assert.IsEmpty(hidden);
            // Drawing back lasts a moment: almost every spray is either there or not.
            Assert.Greater(gone, 1000);
            Assert.Less(between, gone / 3);
            Assert.Greater(whole, gone);
        }

        /// <summary>
        /// The camera looks steeply down on the survivor from between the limbs of an oak. The rings of a limb stand a metre apart: each
        /// answers for the way to the next, or a piece between two rings that are both clear of the survivor would cross them.
        /// </summary>
        [TestCase(0)]
        [TestCase(2)]
        public void NoBoughOfAnOakCrossesTheSurvivor_SeenFromAbove(int variant)
        {
            TreeMesh m = TreeForge.Grow(TreeKind.Oak, variant, 0).Bark;
            var boughs = new List<int>();
            for (int i = 0; i < m.Triangles.Count; i += 3)
                if (m.Sway[m.Triangles[i]].X > 0f && m.Sway[m.Triangles[i + 1]].X > 0f && m.Sway[m.Triangles[i + 2]].X > 0f) boughs.Add(i);
            Assert.Greater(boughs.Count, 500);
            const float pitch = 55f * (float)Math.PI / 180f;
            var body = (from x in Enumerable.Range(-3, 7) from y in Enumerable.Range(1, 16) select new Vector3(x * 0.06f, y * 0.1f, 0f)).ToArray();
            int places = 0, bare = 0, kept = 0;
            float worst = 0f;
            string at = "";
            var now = new Vector3[m.Points.Count];
            for (int place = 0; place < 4 * 13 * 13; place++)
            {
                float x = (place % 13 - 6) * 0.75f, z = (place / 13 % 13 - 6) * 0.75f, turned = place / 169 * (float)Math.PI / 2f;
                if (x * x + z * z < 1f) continue;
                // The survivor stands at x, z from the trunk; the camera looks ahead and down at them.
                Vector3 stands = new Vector3(x, 0f, z), ahead = new Vector3((float)Math.Sin(turned), 0f, (float)Math.Cos(turned)), right = new Vector3(ahead.Z, 0f, -ahead.X);
                Vector3 survivor = stands + new Vector3(0f, 1.1f, 0f), eye = stands + new Vector3(0f, 1.6f + 4.1f * (float)Math.Sin(pitch), 0f) - ahead * 4.1f * (float)Math.Cos(pitch);
                for (int i = 0; i < now.Length; i++)
                    now[i] = m.Sway[i].X > 0f ? Vector3.Lerp(Foot(m, i), m.Points[i], Left(Foot(m, i), m.Feet[i].W, Turn(m.Sway[i].Y), eye, survivor)) : m.Points[i];
                // Only what comes near the line of sight can cross the body.
                Vector3 sight = Vector3.Normalize(survivor - eye);
                int[] close = boughs.Where(i =>
                {
                    Vector3 a = m.Points[m.Triangles[i]] - eye, b = m.Points[m.Triangles[i + 1]] - eye, c = m.Points[m.Triangles[i + 2]] - eye;
                    return (a - sight * Vector3.Dot(a, sight)).Length() < 1.2f + Math.Max((a - b).Length(), (a - c).Length());
                }).ToArray();
                int before = 0, after = 0;
                foreach (Vector3 part in body)
                {
                    Vector3 way = stands + right * part.X + Vector3.UnitY * part.Y - eye;
                    if (close.Any(i => Crosses(eye, way, m.Points[m.Triangles[i]], m.Points[m.Triangles[i + 1]], m.Points[m.Triangles[i + 2]]))) before++;
                    if (close.Any(i => Crosses(eye, way, now[m.Triangles[i]], now[m.Triangles[i + 1]], now[m.Triangles[i + 2]]))) after++;
                }
                places++;
                if (before > 0) bare++;
                kept += after;
                if (after <= worst * body.Length) continue;
                worst = after / (float)body.Length;
                at = $"{x:0.0}, {z:0.0}, turned {place / 169 * 90}";
            }
            TestContext.WriteLine($"Oak {variant}: {bare} of {places} places have a bough before the survivor; {kept} rays still meet one, at most {worst:P0} of a body ({at})");
            Assert.Greater(bare, 5, "the test looks at places where a bough is in the way");
            Assert.AreEqual(0, kept, $"a bough crosses the survivor at {at}");
        }

        /// <summary>Whether the way from a point meets a triangle before its end (Moeller and Trumbore).</summary>
        private static bool Crosses(Vector3 from, Vector3 way, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, p = Vector3.Cross(way, ac);
            float det = Vector3.Dot(ab, p);
            if (Math.Abs(det) < 1e-9f) return false;
            Vector3 s = from - a, q = Vector3.Cross(s, ab);
            float u = Vector3.Dot(s, p) / det, v = Vector3.Dot(way, q) / det, t = Vector3.Dot(ac, q) / det;
            return u >= 0f && v >= 0f && u + v <= 1f && t > 0f && t < 1f;
        }

        // ------------------------------------------------------------------ where it is asked for

        [TestCase("AfterfallWoodsCrown.shader", "CrownPoint")]
        [TestCase("AfterfallWoodsBark.shader", "BarkPoint")]
        public void ThePictureAndItsDepthGiveWay_TheShadowsStayWhole(string shader, string point)
        {
            string code = Code(shader);
            foreach (Match pass in Regex.Matches(code, @"""LightMode"" = ""(\w+)"".*?ENDHLSL", RegexOptions.Singleline))
            {
                Match call = Regex.Match(pass.Value, point + @"\(input, (true|false),");
                Assert.IsTrue(call.Success, $"{shader}, {pass.Groups[1].Value}");
                Assert.AreEqual(pass.Groups[1].Value != "ShadowCaster", call.Groups[1].Value == "true", $"{shader}, {pass.Groups[1].Value}");
            }
        }

        [Test]
        public void TheTreesOfTheStreetsDoTheSame()
        {
            foreach (Match pass in Regex.Matches(Code("AfterfallFoliage.shader"), @"""LightMode"" = ""(\w+)"".*?ENDHLSL", RegexOptions.Singleline))
                Assert.AreEqual(pass.Groups[1].Value != "ShadowCaster", pass.Value.Contains("FoliagePoint("), pass.Groups[1].Value);
        }

        [Test]
        public void NoPixelIsCutOutForTheCamera()
        {
            foreach (string file in Directory.GetFiles(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders")).Select(Path.GetFileName).Where(f => f.EndsWith(".shader") || f.EndsWith(".hlsl")))
            {
                string code = Code(file);
                foreach (Match body in Regex.Matches(code, @"(\w+)\s*\([^()]*\)\s*(?::\s*\w+\s*)?\{(?:[^{}]|\{[^{}]*\})*\}"))
                    if (body.Value.Contains("AfterfallGiveWay(") || body.Value.Contains("AfterfallClearViewLeft("))
                        CollectionAssert.Contains(new[] { "AfterfallGiveWay", "AfterfallClearViewLeft", "CrownPoint", "BarkPoint", "FoliagePoint" }, body.Groups[1].Value, file);
            }
        }
    }
}
