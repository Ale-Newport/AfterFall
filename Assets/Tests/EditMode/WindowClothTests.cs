using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What hangs at a window from the end of the street hangs there in the room as well.</summary>
    public sealed class WindowClothTests
    {
        private static string Shader(string name) => File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders", name + ".hlsl"));

        // The walls are painted by a shader and the cloth is cut by a mesh: one rule, written down twice.
        [Test]
        public void TheShaderAndTheRooms_GoByTheSameNumbers()
        {
            string facade = Shader("AfterfallFacade"), mains = Shader("AfterfallMains");
            float Defined(string name)
            {
                Match m = Regex.Match(facade, @"#define " + name + @" ([\d.]+)\b");
                Assert.IsTrue(m.Success, name);
                return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            }
            foreach (var (name, value) in new[]
            {
                ("AF_CLOTH_BACK", WindowCloths.Back), ("AF_CLOTH_BACK_MORE", WindowCloths.BackMore), ("AF_CLOTH_DOWN", WindowCloths.Down), ("AF_CLOTH_DOWN_MORE", WindowCloths.DownMore),
                ("AF_CLOTH_ALL_DOWN", WindowCloths.AllDown), ("AF_CLOTH_CURTAINED", WindowCloths.Curtained), ("AF_CLOTH_HUNG", WindowCloths.Hung), ("AF_CLOTH_OFFICE", WindowCloths.OfficeBlinds),
                ("AF_CLOTH_UNDYED", WindowCloths.Undyed)
            }) Assert.AreEqual(value, Defined(name), 1e-5f, name);

            // The kinds go to the shader as numbers.
            Assert.AreEqual(new[] { 0, 1, 2, 3, 4, 5 }, new[] { WindowCloth.ByTheBay, WindowCloth.None, WindowCloth.Curtains, WindowCloth.Blind, WindowCloth.BlindDown, WindowCloth.CurtainsDrawn }.Select(c => (int)c).ToArray());
            StringAssert.Contains("if (kind == 2u) return float3(AF_CLOTH_BACK + AF_CLOTH_BACK_MORE * w.y, AF_CLOTH_BACK + AF_CLOTH_BACK_MORE * w.z, 0.0);", facade);
            StringAssert.Contains("if (kind == 3u) return float3(0.0, 0.0, AF_CLOTH_DOWN + AF_CLOTH_DOWN_MORE * w.y);", facade);
            StringAssert.Contains("if (kind == 4u) return float3(0.0, 0.0, AF_CLOTH_ALL_DOWN);", facade);
            StringAssert.Contains("w = AfterfallCityRandom(cell.x, cell.y, 13);", facade);
            StringAssert.Contains("r = AfterfallCityRandom(pair, cell.y, 11)", facade);

            // The dyes: undyed, wine and blue green, as a room of each has them.
            Match dyes = Regex.Match(facade, @"half3 AfterfallDye\(float4 r\)\s*\{\s*return lerp\(half3\(([^)]*)\), lerp\(half3\(([^)]*)\), half3\(([^)]*)\), \(half\)r\.z\)");
            Assert.IsTrue(dyes.Success);
            float[][] painted = Enumerable.Range(1, 3).Select(i => dyes.Groups[i].Value.Split(',').Select(v => float.Parse(v.Trim().TrimEnd('h'), CultureInfo.InvariantCulture)).ToArray()).ToArray();
            int undyed = 0, dyed = 0;
            for (int bay = 0; bay < 200; bay += 2)
            {
                WindowCloths.Dye(bay, 3, out float r, out float g, out float b);
                float tone = FacadeDice.Throw(bay >> 1, 3, 11, 2);
                bool cream = FacadeDice.Throw(bay >> 1, 3, 11, 3) < WindowCloths.Undyed;
                float[] cloth = { r, g, b };
                for (int i = 0; i < 3; i++) Assert.AreEqual(cream ? painted[0][i] : painted[1][i] + (painted[2][i] - painted[1][i]) * tone, cloth[i], 1e-4f);
                WindowCloths.Dye(bay + 1, 3, out float r2, out _, out _);
                Assert.AreEqual(r, r2, "both windows of a room have the same cloth");
                if (cream) undyed++;
                else dyed++;
            }
            Assert.Greater(undyed, 30);
            Assert.Greater(dyed, 25);

            // The dice.
            foreach (string number in new[] { "73856093u", "19349663u", "83492791u", "(h >> 15)) * 2246822519u", "(h >> 13)) * 3266489917u", "h ^ (h >> 16)" }) StringAssert.Contains(number, mains);
            Assert.AreEqual(0u, FacadeDice.Hash(0, 0, 0));
            uint h = FacadeDice.Hash(12, 3, 13);
            for (int i = 0; i < 4; i++) Assert.AreEqual((h >> (8 * i) & 255u) / 255f, FacadeDice.Throw(12, 3, 13, i));
        }

        [Test]
        public void ClothThatIsNotDrawn_LeavesMostOfTheWindowFree()
        {
            var hung = new Dictionary<WindowCloth, int>();
            for (int bay = 0; bay < 60; bay++)
                for (int storey = 0; storey < 8; storey++)
                {
                    foreach (WindowCloth kind in new[] { WindowCloth.ByTheBay, WindowCloth.Curtains, WindowCloth.Blind })
                        foreach (bool office in new[] { false, true })
                        {
                            Hanging h = WindowCloths.At(kind, bay, storey, office);
                            Assert.GreaterOrEqual((1f - h.Start - h.End) * (1f - h.Down), 0.599f, $"{kind} in bay {bay}, storey {storey}");
                            if (kind != WindowCloth.ByTheBay) Assert.AreEqual(kind, h.Kind);
                            else if (!office)
                            {
                                hung.TryGetValue(h.Kind, out int n);
                                hung[h.Kind] = n + 1;
                            }
                        }
                    Hanging drawn = WindowCloths.At(WindowCloth.CurtainsDrawn, bay, storey, false), down = WindowCloths.At(WindowCloth.BlindDown, bay, storey, false);
                    Assert.AreEqual(1f, drawn.Start + drawn.End, 1e-4f);
                    Assert.Greater(down.Down, 0.95f);
                }
            Assert.AreEqual(WindowCloths.Curtained, hung[WindowCloth.Curtains] / 480f, 0.08f);
            Assert.AreEqual(WindowCloths.Hung - WindowCloths.Curtained, hung[WindowCloth.Blind] / 480f, 0.08f);
        }

        // From afar and on the storeys of a shell nobody is in the wall says it, near by the plan: neither may say something else.
        [Test]
        public void EveryPaintedWindow_HasTheClothOfItsRoom([Values(true, false)] bool coast)
        {
            var hung = new Dictionary<WindowCloth, int>();
            var problems = new List<string>();
            int blocks = 0, stretches = 0;
            foreach (PropPlacement b in FacadesTests.Blocks(coast))
            {
                WallWindows windows = BuildingPlans.WindowsOf(b);
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                if (windows == null || plan.Facade == BuildingPlans.Sheeting) continue;
                List<WallStretch> walls = new WallStretches(plan.Width, plan.Depth, BuildingPlans.FrontOf(b), windows, 0UL).Between(-0.75f, plan.TotalHeight).ToList();
                blocks++;
                stretches += walls.Count;
                for (int floor = 0; floor < plan.Floors; floor++)
                    foreach (PlanWindow w in PlanWindows.On(plan, floor).Where(w => WallWindows.Paints(w.Opening)))
                    {
                        int side = w.Wall.AlongX ? (w.OutZ > 0f ? 0 : 2) : (w.OutX > 0f ? 1 : 3);
                        float along = w.Wall.AlongX ? w.X : w.Z, middle = plan.FloorY(floor) + (w.Opening.Bottom + w.Opening.Top) * 0.5f;
                        WallStretch at = walls.Single(s => s.Side == side && s.From < along && s.To > along && s.Bottom < middle && s.Top > middle);
                        WindowCloth real = WindowCloths.Of(w, w.DrawnAtFirst);
                        // Behind a shop's glass nothing hangs, whoever says so.
                        bool tall = w.Opening.Bottom < 0.75f;
                        WindowCloth painted = tall && at.Cloth == WindowCloth.ByTheBay ? WindowCloth.None : at.Cloth;
                        if (painted != real) problems.Add($"{w.Key}: {painted} on the wall, {real} in the room");
                        // One the fall broke is painted over by itself (CityMesher.FallenWindow).
                        WindowCloth alone = windows.ClothAt(side, floor, WallWindows.BayAt(w.Wall.AlongX ? plan.Width : plan.Depth, along));
                        if (alone != at.Cloth) problems.Add($"{w.Key}: {alone} in its bay, {at.Cloth} on the wall");
                        hung.TryGetValue(real, out int n);
                        hung[real] = n + 1;
                    }
            }
            Assert.IsEmpty(problems, $"{problems.Count}:\n" + string.Join("\n", problems.Take(12)));
            TestContext.WriteLine($"{blocks} buildings, {stretches} stretches of wall; {string.Join(", ", hung.Select(h => h.Key + " " + h.Value))}");
            if (coast) foreach (WindowCloth kind in new[] { WindowCloth.None, WindowCloth.Curtains, WindowCloth.Blind, WindowCloth.BlindDown }) Assert.IsTrue(hung.ContainsKey(kind), kind.ToString());
        }

        // The window in the first and the last bay of a shopfront is as wide as the glass before it, but for what its corner takes.
        [Test]
        public void ADisplayAtACorner_IsAsWideAsItFits()
        {
            int corners = 0, narrow = 0;
            foreach (PropPlacement b in FacadesTests.Blocks(true).Where(b => b.InteriorRevision == 5))
            {
                StreetFront front = BuildingPlans.FrontOf(b);
                if (!front.TallFront) continue;
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                foreach (PlanWindow w in PlanWindows.On(plan, 0).Where(w => w.OutZ > 0f && w.X > front.From && w.X < front.To))
                {
                    float corner = Math.Min(w.X - front.From, front.To - w.X);
                    Assert.LessOrEqual(w.Width * 0.5f, corner - 0.299f, w.Key + " reaches into the corner");
                    if (corner > 1.81f || corner < 1.76f) continue;
                    // A door or an inner wall beside it still keeps it narrow.
                    if (front.Doors.Any(d => Math.Abs(d - w.X) < 2.45f) || plan.Walls.Any(i => i.Floor == 0 && !i.Exterior && !i.AlongX && Math.Max(i.Z0, i.Z1) > w.Wall.Z0 - 0.6f && Math.Abs(i.X0 - w.X) < 1.7f))
                    {
                        narrow++;
                        continue;
                    }
                    Assert.AreEqual((corner - 0.3f) * 2f, w.Width, 0.02f, w.Key);
                    Assert.AreEqual(w.Width, BuildingPlans.OpeningAt(front, front.Bays.First(x => Math.Abs(x - w.X) < 0.1f), b.InteriorRevision).Width, 0.001f, w.Key);
                    corners++;
                }
            }
            TestContext.WriteLine($"{corners} at a corner, {narrow} narrow ones");
            Assert.Greater(corners, 5);
        }
    }
}
