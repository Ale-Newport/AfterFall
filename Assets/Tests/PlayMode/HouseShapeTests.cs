using System.Collections.Generic;
using System.IO;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using Afterfall.Presentation.Art;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>What hangs on the outsides of city houses, by its shape alone: nearby, and in the far mesh that stands for it a block away.</summary>
    public class HouseShapeTests
    {
        [TestCase(-.30f, -.30f, true)]
        [TestCase(-.12f, -.30f, false)]
        [TestCase(0f, 0f, true)]
        [TestCase(0f, -.05f, false)]
        [TestCase(1f, .61f, true)]
        [TestCase(1f, .59f, false)]
        public void LookingDownFromTheCeilingRetainsTheRoomExposure(float level, float overhead, bool holds)
        {
            Assert.AreEqual(holds, AutoTour.HoldsExposure(level, overhead));
        }

        [Test]
        public void CivicUseAndOfficeAddressChooseTheVisibleFinish()
        {
            string[] ids =
            {
                "cb|city_tower|1284_6980|28.8|65.7|18|7|6c",
                "cb|city_tower|1559_7133|25.2|51.3|18|7|6c",
                "cb|city_midrise|1224_6945|28.8|11.7|21.6|84|6c",
                "cb|city_midrise|1880_7515|28.8|11.7|21.6|67|6c"
            };
            string[] names = { "Floor 1 · Office 1A", "Floor 1 · Office 1A", "Waiting", "Reading" };
            var seen = new HashSet<PlanBuilder.Interior>();
            for (int i = 0; i < ids.Length; i++)
            {
                var plan = BuildingPlans.Get(ids[i]);
                PlanRoom room = plan.Rooms.First(r => r.Name == names[i]);
                var first = PlanBuilder.InteriorFor(plan, room);
                Assert.AreNotEqual(PlanBuilder.Interior.Ordinary, first);
                Assert.IsTrue(seen.Add(first), names[i]);
                var again = BuildingPlans.Get(ids[i]);
                Assert.AreEqual(first, PlanBuilder.InteriorFor(again, again.Rooms.First(r => r.Name == names[i])));
                if (room.Function == "office")
                {
                    Assert.AreEqual(4, plan.Rooms.Where(r => r.Function == "office")
                        .Select(r => PlanBuilder.InteriorFor(plan, r)).Distinct().Count());
                }
            }
        }

        [Test]
        public void PaintContinuesAcrossTheTwoCornersAboveAnOfficeDoor()
        {
            var plan = BuildingPlans.Get("cb|city_tower|1284_6980|28.8|65.7|18|7|6c");
            PlanRoom office = plan.Rooms.First(r => r.Name == "Floor 1 · Office 1A");
            var parts = PlanBuilder.PrepareFloor(plan, office.Floor).Kit.Bake("Door head");
            try
            {
                Vector3[] vertices = parts.SelectMany(piece => piece.Mesh.vertices).ToArray();
                float top = plan.FloorY(office.Floor + 1) - plan.SlabThickness - .014f;
                int corners = 0;
                foreach (PlanWall wall in plan.Walls.Where(w => w.Floor == office.Floor && !w.Exterior))
                foreach (PlanOpening door in wall.Openings.Where(o => o.Kind == PlanOpeningKind.Door))
                {
                    bool along = wall.AlongX;
                    float start = along ? Mathf.Min(wall.X0, wall.X1) : Mathf.Min(wall.Z0, wall.Z1);
                    float plane = along ? wall.Z0 : wall.X0;
                    float side = Mathf.Sign((along ? office.Z0 + office.Z1 : office.X0 + office.X1) * .5f - plane);
                    float across = plane + side * (wall.Thickness * .5f + .06f);
                    if (across < (along ? office.Z0 : office.X0) || across > (along ? office.Z1 : office.X1)) continue;
                    float mid = start + door.Center;
                    if (mid < (along ? office.X0 : office.Z0) || mid > (along ? office.X1 : office.Z1)) continue;
                    foreach (float end in new[] { mid - door.Width * .5f, mid + door.Width * .5f })
                    {
                        // Each top corner belongs to both the lintel and the adjacent painted wall.
                        float face = plane + side * (wall.Thickness * .5f + .003f);
                        Vector3 corner = along ? new Vector3(end, top, face) : new Vector3(face, top, end);
                        Assert.GreaterOrEqual(vertices.Count(v => Vector3.Distance(v, corner) < .001f), 2, corner.ToString());
                        corners++;
                    }
                }
                Assert.GreaterOrEqual(corners, 2);
            }
            finally
            {
                foreach (var piece in parts) Object.DestroyImmediate(piece.Mesh);
            }
        }

        private const float Width = 14.4f, Depth = 12.6f;

        private static readonly Color Wall = new Color(.5f, .5f, .5f);

        // The style of a house that has these features (Frontage, HillsideArchitecture).
        private static int Style(int trim, int post, int finish, int form, int sides) => trim << 3 | post << 6 | finish << 8 | form << 12 | sides << 16;

        private static float Top(int floors) => floors * BuildingPlans.CityFloorHeight + 1.05f;

        private static Mesh Near(int style, float width, float depth, int floors, bool pitched, Programme use)
        {
            var m = new MeshBuilder();
            Frontage.Accents(m, style, width, depth, Top(floors), floors, pitched, metro: true, hillside: true);
            HillsideArchitecture.Build(m, style, width, depth, Top(floors), floors, pitched, use, null);
            return m.Build("Near");
        }

        private static Mesh Far(int style, float width, float depth, int floors, bool pitched, Programme use)
        {
            var m = new MeshBuilder();
            Frontage.Accents(m, style, width, depth, Top(floors), floors, pitched, skyline: floors < 9, metro: true, wall: Wall, hillside: true);
            HillsideArchitecture.FromAfar(m, style, width, depth, Top(floors), floors, pitched, use, null, Wall);
            return m.Build("Far");
        }

        /// <summary>How far before the front something stands at a place of it, as the eye across the street sees it; 0 for the bare wall.</summary>
        private static float Out(Mesh mesh, float front, float x, float y) => Out((mesh.vertices, mesh.triangles), front, x, y);

        private static float Out((Vector3[], int[]) shape, float front, float x, float y)
        {
            (Vector3[] v, int[] t) = shape;
            float best = front;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) <= best) continue;
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (area < 1e-7f) continue; // on edge, or turned away
                float s = ((x - a.x) * (c.y - a.y) - (c.x - a.x) * (y - a.y)) / area, r = ((b.x - a.x) * (y - a.y) - (x - a.x) * (b.y - a.y)) / area;
                if (s >= 0f && r >= 0f && s + r <= 1f) best = Mathf.Max(best, a.z + (b.z - a.z) * s + (c.z - a.z) * r);
            }
            return best - front;
        }

        // The house turned so that this wall of it (0 front, 1 right, 2 back, 3 left) is the front.
        private static (Vector3[], int[]) Turned(Mesh mesh, int side)
        {
            Vector3 Turn(Vector3 v) => side == 1 ? new Vector3(-v.z, v.y, v.x) : side == 2 ? new Vector3(-v.x, v.y, -v.z) : side == 3 ? new Vector3(v.z, v.y, -v.x) : v;
            return (mesh.vertices.Select(Turn).ToArray(), mesh.triangles);
        }

        [Test]
        public void ACornerOfStonesIsClosedAndThePipeIsNeverCut()
        {
            const float x = Width * .5f, z = Depth * .5f;
            for (int finish = 0; finish < 8; finish++)
            {
                Mesh house = Near(Style(1, 1, finish, 1, 0), Width, Depth, 2, true, Programme.Standard);
                float eaves = Top(2) - 1.05f;
                for (float y = 1f; y < eaves; y += .0437f)
                {
                    if (finish < 6) Assert.Greater(Out(house, z, x - .26f, y), .24f, $"finish {finish}: the pipe goes on at {y:0.00} m");
                    // The stones stand on the base, 49.5 cm high, and are 67.55 cm high each.
                    else Assert.Greater(Out(house, z, x - .2f, y), Mathf.Abs((y - .495f) / .6755f - Mathf.Round((y - .495f) / .6755f)) < .03f ? -.01f : .14f, $"finish {finish}: a stone at {y:0.00} m");
                }
                // The long stone and its base both run from 6 cm outside the corner to 57 cm inside it.
                // The shutter on the narrowest bay starts 57.5 cm in.
                if (finish >= 6)
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var shape = (house.vertices, house.triangles);
                        for (int cm = -6; cm < 57; cm++)
                        {
                            float at = side * (x - (cm + .5f) * .01f);
                            Assert.Greater(Out(shape, z, at, .8f), .14f, $"finish {finish}: the lowest stone at {at:0.000} m");
                            Assert.Greater(Out(shape, z, at, .3f), .16f, $"finish {finish}: the base at {at:0.000} m");
                        }
                        Assert.Less(Out(shape, z, side * (x - .575f), .8f), .14f, $"finish {finish}: the stone overlaps the shutter");
                    }
            }
        }

        [Test]
        public void TheBaseAndTheBandGoRoundTheCorner([Values(2, 4)] int floors, [Values(0, 1, 2, 3)] int form)
        {
            const float x = Width * .5f, z = Depth * .5f;
            Mesh house = Near(Style(0, 0, 0, form, 2), Width, Depth, floors, floors < 4, Programme.Standard);
            foreach (float side in new[] { -1f, 1f })
            {
                Assert.Greater(Out(house, z, side * (x - .1f), .3f), .16f, "the base on the front");
                Assert.Greater(Out(house, z, side * (x + .1f), .3f), .16f, "the end of the base");
                Assert.Greater(Out(house, z, side * (x + .1f), BuildingPlans.CityFloorHeight), .17f, "the end of the band");
            }
            // Not beside the board of a pub, which goes along the whole front before it.
            foreach (Mesh pub in new[] { Near(Style(0, 1, 0, form, 2), Width, Depth, 4, false, Programme.Pub), Far(Style(0, 1, 0, form, 2), Width, Depth, 4, false, Programme.Pub) })
                Assert.IsFalse(pub.vertices.Any(v => Mathf.Abs(v.y - BuildingPlans.CityFloorHeight) < .16f && Mathf.Abs(v.x) > x + .15f && v.z > z + .115f), "the end of a pub's band");
            // What lies inside of the wall is no deeper than the wall: its plaster would show it.
            foreach (Vector3 v in house.vertices)
                if (v.y < BuildingPlans.CityFloorHeight) Assert.IsTrue(Mathf.Abs(v.x) > x - .3f || Mathf.Abs(v.z) > z - .3f, $"{v} is in a room");
        }

        [Test]
        public void TheBaseStandsOnTheGround([Values(2, 3, 5)] int floors, [Values(Programme.Standard, Programme.Store)] Programme use, [Values(0, 1, 3)] int form)
        {
            // On a slope the pavement lies lower than the floor: a base that began above it hung there, with the wall under it.
            const float x = Width * .5f, z = Depth * .5f;
            int style = Style(0, 1, 0, form, 0);
            foreach (Mesh house in new[] { Near(style, Width, Depth, floors, floors < 4, use), Far(style, Width, Depth, floors, floors < 4, use) })
                for (int side = 1; side < 4; side += 2)
                    foreach (float along in new[] { -z + .1f, 0f, z - .1f })
                        for (float y = -.27f; y < .45f; y += .1f)
                            Assert.Greater(Out(Turned(house, side), x, along, y), .15f, $"{along:0.0} m along wall {side}, {y:0.00} m up");
        }

        [Test]
        public void ThePostOfACornerCoversTheEdgeOfTheHouse([Values(3, 5)] int floors, [Values(0, 1, 2, 3)] int form)
        {
            const float x = Width * .5f, z = Depth * .5f;
            int style = Style(0, 1, 0, form, 0);
            Mesh near = Near(style, Width, Depth, floors, false, Programme.Standard);
            for (float y = 1f; y < Top(floors) - 1.2f; y += .37f)
                foreach (float side in new[] { -1f, 1f })
                    foreach (float from in new[] { .004f, .1f, .2f })
                        Assert.Greater(Out(near, z, side * (x - from), y), .1f, $"{from} m from the edge, {y:0.0} m up");
            // Where it stands 1.5 cm before a board round the corner, that step has the light of the front.
            if (form != 0 && form != 3) return;
            Vector3[] v = near.vertices, n = near.normals;
            int turned = 0;
            for (int i = 0; i < v.Length; i++)
                if (Mathf.Abs(Mathf.Abs(v[i].x) - x - .005f) < .001f && v[i].z > z + .12f && v[i].y > 3f && Mathf.Abs(n[i].y) < .3f)
                {
                    Assert.Greater(n[i].z, .8f, $"the step at {v[i]}");
                    turned++;
                }
            Assert.Greater(turned, 0);
        }

        [Test]
        public void AWindowHasOnePairOfShutters_ClearOfItsSill([Values(0, 1, 2, 3)] int finish, [Values(2, 3)] int form, [Values(Programme.Standard, Programme.Store)] Programme use)
        {
            // Louvred ones hang there already (OpeningTrim, and the facade's shader from afar), but only on a home.
            const float z = Depth * .5f, middle = BuildingPlans.CityFloorHeight + 1.75f;
            bool louvred = use == Programme.Standard && Frontage.Louvred(finish << 8);
            Assert.AreEqual(finish == 0 || finish == 3, Frontage.Louvred(finish << 8));
            int style = Style(0, 1, finish, form, 0);
            Mesh near = Near(style, Width, Depth, 2, true, use), far = Far(style, Width, Depth, 2, true, use);
            for (float bay = -Width * .5f + BuildingPlans.BayOffset(Width) + 1.8f; bay < Width * .5f - 1f; bay += BuildingPlans.CityBay)
                foreach (float side in new[] { -1f, 1f })
                    foreach (Mesh house in new[] { near, far })
                    {
                        string what = (house == near ? "nearby" : "from afar") + $" at {bay:0.0}, {side}";
                        Assert.AreEqual(louvred ? 0f : .115f, Out(house, z, bay + side * 1.06f, middle), .01f, what);
                        // The sill and the guard reach 0.89 m from the middle of the window.
                        foreach (float y in new[] { middle - .68f, middle, middle + .68f }) Assert.AreEqual(0f, Out(house, z, bay + side * .87f, y), .001f, what + ": over the sill");
                    }
        }

        [Test]
        public void TheGuardOfAWindow_IsTheOneTheFacadePaints()
        {
            string facade = File.ReadAllText(Path.Combine(Application.dataPath, "_Afterfall", "Shaders", "AfterfallFacade.hlsl"));
            foreach (string face in new[]
            {
                "float2(0.91, sill - 0.12), float2(2.69, sill - 0.02), 0.0, 0.345,", "float2(0.94, sill + 0.405), float2(2.66, sill + 0.455), 0.286, 0.334,",
                "along = clamp(x, 0.96, 2.64), off = abs(x - 0.96 - floor((along - 0.96) / 0.21 + 0.5) * 0.21)"
            }) StringAssert.Contains(face, facade);
            int seen = 0;
            for (int n = 0; n < 60 && seen == 0; n++)
            {
                var block = new PropPlacement { Kind = "city_midrise", Position = new Vec3(1000f + n * 40f, 0f, 2000f), Size = new Vec3(21.6f, 14f, 14.4f), InteriorRevision = 5, MetreKey = true };
                BuildingPlan plan = BuildingPlans.Get(BuildingPlans.CityBlockPlanId(block));
                if (plan.Use != Programme.Flats && plan.Use != Programme.Standard || ((Frontage.Style(plan) >> 8) & 3) != 2) continue;
                Vector3[] all = PlanBuilder.PrepareFloor(plan, 1).Kit.Bake("Floor").SelectMany(piece => piece.Mesh.vertices).ToArray();
                foreach (PlanWindow w in PlanWindows.On(plan, 1).Where(w => w.OutZ > 0f))
                {
                    float sill = plan.FloorY(1) + w.Opening.Bottom, wall = plan.Depth * .5f;
                    // Where along the wall something stands this far before it at this height, as the shader counts it in the bay.
                    float[] At(float y, float off) => all.Where(v => Mathf.Abs(v.y - sill - y) < .002f && Mathf.Abs(v.z - wall - off) < .002f && Mathf.Abs(v.x - w.X) < 1.4f).Select(v => v.x - w.X + 1.8f).OrderBy(u => u).ToArray();
                    float[] deck = At(-.02f, .345f), rail = At(.455f, .334f), bars = At(.43f, .326f);
                    Assert.Greater(deck.Length * rail.Length, 0, w.Key);
                    Assert.AreEqual(.91f, deck[0], .003f);
                    Assert.AreEqual(2.69f, deck[deck.Length - 1], .003f);
                    Assert.AreEqual(.94f, rail[0], .003f);
                    Assert.AreEqual(2.66f, rail[rail.Length - 1], .003f);
                    foreach (float u in bars) Assert.AreEqual(.016f, Mathf.Abs((u - .96f) / .21f - Mathf.Round((u - .96f) / .21f)) * .21f, .003f, "a bar at " + u);
                    Assert.AreEqual(9, bars.Select(u => Mathf.RoundToInt((u - .96f) / .21f)).Distinct().Count());
                    seen++;
                }
            }
            Assert.Greater(seen, 0);
        }

        [Test]
        public void NoNarrowSideOfAWindowStandsWhereTheStreetSeesIt()
        {
            // Of a frame before its painted pane, or between two folds of a curtain: a pixel wide at most, in another light, a row of dots.
            int frames = 0, hems = 0;
            for (int n = 0; n < 6; n++)
            {
                var block = new PropPlacement { Kind = "city_midrise", Position = new Vec3(1000f + n * 40f, 0f, 2000f), Size = new Vec3(21.6f, 14f, 14.4f), InteriorRevision = 5, MetreKey = true };
                BuildingPlan plan = BuildingPlans.Get(BuildingPlans.CityBlockPlanId(block));
                Vector3[] all = PlanBuilder.PrepareFloor(plan, 1).Kit.Bake("Floor").SelectMany(piece => piece.Mesh.vertices).ToArray();
                foreach (PlanWindow w in PlanWindows.On(plan, 1))
                {
                    float sill = plan.FloorY(1) + w.Opening.Bottom, head = plan.FloorY(1) + w.Opening.Top;
                    foreach (Vector3 v in all)
                    {
                        // Metres along the wall from the middle of the window, and out from the middle of the wall.
                        float along = (v.x - w.X) * w.OutZ - (v.z - w.Z) * w.OutX, off = (v.x - w.X) * w.OutX + (v.z - w.Z) * w.OutZ;
                        if (Mathf.Abs(along) < w.Width * .5f - .02f && v.y > sill + .02f && v.y < head - .02f && off > 0f && off < w.Wall.Thickness * .5f - .01f)
                        {
                            Assert.Less(off, .0215f, $"{w.Key}: {v} stands before the pane");
                            frames++;
                        }
                        float room = -off - w.Wall.Thickness * .5f;
                        if (Mathf.Abs(along) > w.Width * .5f + .08f || Mathf.Abs(v.y - sill + .12f) > .0005f && Mathf.Abs(v.y - sill + .108f) > .0005f || room < .03f || room > .065f) continue;
                        Assert.Less(room, .035f, $"{w.Key}: a fold at {v} stands back behind the next");
                        hems++;
                    }
                }
            }
            Assert.Greater(frames, 100);
            Assert.Greater(hems, 100);
        }

        [Test]
        public void AnUpperBandOfASideEndsAtItsCorner([Values(1, 2)] int form, [Values(0, 1)] int post)
        {
            // Beside the post of the corner it reaches as far before the front as that; without one it would hang there as a cut block.
            const float x = Width * .5f, z = Depth * .5f;
            int style = Style(0, post, 0, form, 0);
            foreach (Mesh house in new[] { Near(style, Width, Depth, 4, false, Programme.Standard), Far(style, Width, Depth, 4, false, Programme.Standard) })
                foreach (float side in new[] { -1f, 1f })
                    for (int floor = 2; floor < 4; floor++)
                    {
                        float y = floor * BuildingPlans.CityFloorHeight, before = house.vertices.Where(v => v.x * side > x && Mathf.Abs(v.y - y) < .2f).Max(v => v.z) - z;
                        Assert.Greater(Out(Turned(house, side > 0f ? 1 : 3), x, 0f, y), .15f, "the band");
                        Assert.That(before, post > 0 ? Is.InRange(.1f, .15f) : Is.InRange(0f, .03f), "its end");
                    }
        }

        /// <summary>The facades' shader reads off the walls' texture coordinates in which bay of its grid a window is, and lights it by that.</summary>
        [Test]
        public void EveryWindowOfAWall_IsPaintedInTheBayWithTheLampOfItsRoom()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, coast: true, hillside: true);
            List<PropPlacement> blocks = layout.EnsureChunk(WorldLayout.ChunkOf(1360f), WorldLayout.ChunkOf(6970f)).Blocks.Concat(layout.EnsureChunk(WorldLayout.ChunkOf(952f), WorldLayout.ChunkOf(3657f)).Blocks).ToList();
            int seen = 0, moved = 0;
            foreach (PropPlacement block in blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind) && b.Kind != "city_tower").GroupBy(b => (b.Kind, b.Variant >> 4)).SelectMany(g => g.Take(3)))
            {
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(block).Plan;
                WallWindows windows = BuildingPlans.WindowsOf(plan);
                if (plan.Facade == BuildingPlans.Sheeting || windows == null) continue;
                StreetFront front = BuildingPlans.FrontOf(plan);
                int style = Frontage.Style(plan);
                bool office = WindowLamps.Office(plan);
                var walls = new MeshBuilder();
                Facades.Walls(walls, Color.white, style, office, false, plan.Width, plan.Depth, -.75f, plan.TotalHeight, front, windows);
                Mesh mesh = walls.Build("Walls");
                Vector3[] at = mesh.vertices, facing = mesh.normals;
                Vector2[] uv = mesh.uv;
                foreach (PlanWindow w in Enumerable.Range(0, plan.Floors).SelectMany(f => PlanWindows.On(plan, f)))
                {
                    if (!WallWindows.Paints(w.Opening) || w.Floor == 0 && w.OutZ > 0f && front.Behind(w.X)) continue;
                    int side = w.Wall.AlongX ? (w.OutZ > 0f ? 0 : 2) : (w.OutX > 0f ? 1 : 3);
                    float along = w.Wall.AlongX ? w.X : w.Z, y = plan.FloorY(w.Floor) + (w.Opening.Bottom + w.Opening.Top) * .5f, face = float.MinValue, u = 0f;
                    var outward = new Vector3(w.OutX, 0f, w.OutZ);
                    // A quad has its corners in a row: two below, two above.
                    for (int i = 0; i < at.Length; i += 4)
                    {
                        if (Vector3.Dot(facing[i], outward) < .9f || y < at[i].y || y > at[i + 2].y) continue;
                        float a = w.Wall.AlongX ? at[i].x : at[i].z, b = w.Wall.AlongX ? at[i + 1].x : at[i + 1].z, t = Mathf.InverseLerp(a, b, along);
                        if (along < Mathf.Min(a, b) || along > Mathf.Max(a, b) || Vector3.Dot(at[i], outward) <= face) continue;
                        face = Vector3.Dot(at[i], outward);
                        u = Mathf.Lerp(uv[i].x, uv[i + 1].x, t);
                    }
                    int bay = WindowLamps.Of(plan, style, side, w.Floor, along);
                    Assert.AreEqual(bay, Mathf.FloorToInt(u / BuildingPlans.CityBay), w.Key);
                    Assert.AreEqual((bay + .5f) * BuildingPlans.CityBay, u, .05f, w.Key + ": in the middle of its bay");
                    seen++;
                    if (bay != WindowLamps.Natural(style, office, plan.Width, plan.Depth, side, WallWindows.BayAt(w.Wall.AlongX ? plan.Width : plan.Depth, along))) moved++;
                }
                Object.DestroyImmediate(mesh);
            }
            Assert.Greater(seen, 200);
            Assert.Greater(moved, 10);
        }

        [Test]
        public void AFireEscapeKeepsItsLandingsAndFlightsABlockAway()
        {
            const float width = 21.6f, depth = 14.4f, z = depth * .5f;
            int style = Style(0, 1, 1, 1, 0);
            (Vector3[], int[]) near = Turned(Near(style, width, depth, 5, false, Programme.Flats), 2), far = Turned(Far(style, width, depth, 5, false, Programme.Flats), 2);
            int seen = 0;
            for (int level = 1; level < 5; level++)
                foreach (float x in new[] { -2.7f, -2.3f, -1.9f, 1.9f, 2.3f, 2.7f })
                {
                    float y = level * BuildingPlans.CityFloorHeight + .11f, now = Out(near, z, x, y);
                    if (now < 1.4f) continue;
                    Assert.AreEqual(now, Out(far, z, x, y), .1f, $"the landing of floor {level} at {x}");
                    seen++;
                }
            Assert.GreaterOrEqual(seen, 12, "each of them");
            for (int level = 1; level < 4; level++)
                Assert.Greater(Out(far, z, 0f, (level + .5f) * BuildingPlans.CityFloorHeight + .11f), 1.3f, "the flight up from floor " + level);
        }

        [Test]
        public void AClockTowerIsSeenFromEverywhereInItsTown()
        {
            const int floors = 3;
            var skyline = new MeshBuilder();
            HillsideArchitecture.Build(skyline, 0, 21.6f, 14.4f, Top(floors), floors, false, Programme.TownHall, null, true);
            Mesh near = Near(0, 21.6f, 14.4f, floors, false, Programme.TownHall);
            foreach (Mesh far in new[] { Far(0, 21.6f, 14.4f, floors, false, Programme.TownHall), skyline.Build("Skyline") })
                for (float y = Top(floors) + .2f; y < Top(floors) + 8.8f; y += .43f)
                    for (float x = -3.3f; x < 3.4f; x += .55f)
                        Assert.AreEqual(Out(near, 0f, x, y), Out(far, 0f, x, y), .15f, $"{x:0.0}, {y:0.0}");
        }

        [Test]
        public void TheRoofOfAClockTowerHasTheSidesOfItsTower()
        {
            Mesh house = Near(0, 21.6f, 14.4f, 3, false, Programme.TownHall);
            float top = Top(3);
            // The cornice reaches 3.5 m from the middle; the corners of the roof stand over its corners.
            Vector3[] foot = house.vertices.Where(v => Mathf.Abs(v.y - top - 5.3f) < .001f).ToArray();
            Assert.Greater(foot.Length, 0);
            foreach (Vector3 v in foot)
                if (new Vector2(v.x, v.z).magnitude > .1f)
                    foreach (float along in new[] { v.x, v.z }) Assert.That(Mathf.Abs(along), Is.InRange(3.4f, 3.5f), $"a corner of the roof at {v}");
        }

        [Test]
        public void AHouseHasItsDoorsABlockAway([Values(true, false)] bool home)
        {
            const float z = Depth * .5f;
            var front = new StreetFront { Doors = { -3.6f, 3.6f } };
            MeshBuilder close = new MeshBuilder(), away = new MeshBuilder();
            Doorstep.FromAfar(close, front, 9, Width, Depth, home, null, _ => 1);
            HillsideArchitecture.DoorsFromAfar(away, front, 9, Width, Depth, home, _ => 1, Wall);
            Mesh near = close.Build("Near"), far = away.Build("Far");
            Assert.LessOrEqual(far.triangles.Length / 3, 8 * front.Doors.Count);
            foreach (float door in front.Doors)
            {
                Assert.Greater(Out(far, z, door, 1.2f), .05f, "the leaf");
                foreach (float y in new[] { 2.8f, 2.87f }) Assert.AreEqual(Out(near, z, door, y), Out(far, z, door, y), .05f, "the canopy");
            }
            Assert.AreEqual(0f, Out(far, z, 0f, 1.2f), "nothing between them");
        }

        [Test]
        public void APublicBuildingKeepsItsBandAndPillarsABlockAway([Values(Programme.Hospital, Programme.TownHall)] Programme use)
        {
            const float width = 28.8f, depth = 21.6f, z = depth * .5f;
            var front = new StreetFront { Trade = GroundTrade.Public, Name = "HARBOR", Doors = { 0f } };
            MeshBuilder close = new MeshBuilder(), away = new MeshBuilder();
            Shopfront.Build(close, new MeshBuilder(), new MeshBuilder(), front, 0, use, width, depth, true);
            Shopfront.Far(away, front, 0, use, width, depth, true);
            Mesh near = close.Build("Near"), far = away.Build("Far");
            foreach (float y in new[] { 1.5f, 3.4f, 4.5f })
                for (float x = -width * .5f + .1f; x < width * .5f; x += .23f)
                    Assert.AreEqual(Out(near, z, x, y), Out(far, z, x, y), .01f, $"{x:0.0}, {y:0.0}");
            Assert.Less(far.triangles.Length / 3, 150);
        }

        /// <summary>The cross of a hospital hangs on a slab across the corner of its band, and nothing of the band comes out through its face.</summary>
        [Test]
        public void TheBandOfAHospitalEndsWithinTheSlabOfItsCross([Values(Programme.Hospital, Programme.Clinic)] Programme use)
        {
            const float width = 28.8f, depth = 21.6f, half = width * .5f;
            var trim = new MeshBuilder();
            Shopfront.Build(trim, new MeshBuilder(), new MeshBuilder(), new StreetFront { Trade = GroundTrade.Public, Name = "HARBOR", Doors = { 0f } }, 0, use, width, depth, true);
            Vector3[] corner = trim.Build("Front").vertices.Where(v => v.x > half - .5f && v.y > 3.66f && v.y < 5.1f).ToArray();
            Assert.Greater(corner.Length, 0);
            foreach (Vector3 v in corner) Assert.Less(v.x, half + .079f, $"at {v.y:0.00} it stands out of the slab");
        }

        [Test]
        public void ACrossGableStandsOnTheEaves([Values(1, 2, 3)] int tint, [Values(true, false)] bool detailed)
        {
            MeshBuilder tiles = new MeshBuilder(), masonry = new MeshBuilder(), gables = new MeshBuilder(), joinery = new MeshBuilder();
            gables.Color = Color.white;
            const float eave = 8f;
            HouseRoof.Build(tiles, masonry, gables, joinery, Width, Depth, eave, true, tint, detailed);
            float edge = joinery.Build("Eaves").vertices.Max(v => v.z);
            Vector3[] foot = gables.Build("Gables").vertices.Where(v => v.y < eave + .001f).ToArray();
            Assert.AreEqual(tint == 3 ? 4 : 2, foot.Length, "a triangle for each gable");
            foreach (Vector3 v in foot) Assert.Less(Mathf.Abs(v.z - edge), .01f, "it stands on the edge of the eaves, not before it");
        }

        [Test]
        public void ACopingIsThickEnoughForTheNextStreet()
        {
            var m = new MeshBuilder();
            FlatRoof.Masonry(m, Width, Depth, 10f, 10.9f, Wall);
            Vector3[] coping = m.Build("Roof").vertices.Where(v => v.y > 10.5f).ToArray();
            Assert.GreaterOrEqual(coping.Max(v => v.y) - coping.Min(v => v.y), .18f);
            Assert.Greater(coping.Max(v => v.y), 10.95f, "it lies on the parapet");
            foreach (Vector3 v in coping)
                Assert.IsTrue(Mathf.Abs(v.x) > Width * .5f - .4f || Mathf.Abs(v.z) > Depth * .5f - .4f, "and on nothing else");
        }

        [Test]
        public void WhatStandsOutNearbyStandsOutABlockAway()
        {
            foreach (Programme use in new[] { Programme.Standard, Programme.Flats, Programme.Hotel, Programme.Store, Programme.Pub, Programme.MarketHall })
                foreach (int floors in new[] { 2, 3, 5, 8, 12 })
                    for (int look = 0; look < 8; look++)
                    {
                        bool pitched = floors < 4 && use == Programme.Standard;
                        if (floors > 8 && use != Programme.Standard && use != Programme.Flats) continue;
                        int style = Style(look, look & 3, look, look & 3, look >> 1);
                        const float width = 21.6f, depth = 14.4f, z = depth * .5f, half = width * .5f;
                        Mesh near = Near(style, width, depth, floors, pitched, use), far = Far(style, width, depth, floors, pitched, use);
                        string what = $"{use}, {floors} floors, look {look}";
                        int triangles = far.triangles.Length / 3;
                        // A tower's trim is large enough to be drawn as it is.
                        Assert.Less(triangles, floors < 9 ? Mathf.Min(150 + 45 * floors, near.triangles.Length / 3) : 2000, what);
                        for (float y = 2.76f; y < Top(floors) - 1f; y += .62f)
                            for (float x = -half + .43f; x < half; x += .81f)
                            {
                                // Balconies, awnings and the board of a shop; no canopy or bracket is as deep.
                                float now = Out(near, z, x, y);
                                bool flowers = y > 4.7f && now > 1.3f; // the box before a balcony
                                if (now < .6f || flowers) continue;
                                // To within a hand's breadth along the wall.
                                float then = Mathf.Max(Out(far, z, x - .05f, y), Out(far, z, x + .05f, y));
                                Assert.AreEqual(now, then, .15f, $"{what}: at {x:0.0}, {y:0.0} m");
                            }
                        // The other walls: piers, shutters and corners at the height of the windows, and the base of the sides. At the back there are only its ends.
                        for (int side = 1; side < 4; side++)
                        {
                            (Vector3[], int[]) close = Turned(near, side), away = Turned(far, side);
                            float wall = side == 2 ? z : half, along = side == 2 ? half : z;
                            foreach (float y in new[] { .4f, BuildingPlans.CityFloorHeight * 1.5f })
                                for (float x = -along + .43f; x < along; x += .27f)
                                {
                                    float now = Out(close, wall, x, y);
                                    if (now < .15f || side == 2 && (y < 1f || now > 1f)) continue; // the bars of a fire escape
                                    Assert.AreEqual(now, Mathf.Max(Out(away, wall, x - .05f, y), Out(away, wall, x + .05f, y)), .15f, $"{what}: at {x:0.0}, {y:0.0} m of wall {side}");
                                }
                        }
                        // The trim of the corners.
                        if (Out(near, z, half - .15f, 1.5f) > .1f) Assert.Greater(Out(far, z, half - .15f, 1.5f), .08f, what + ": the corner");
                    }
        }

        [Test]
        public void AHangingSignSaysWhatIsSoldThere()
        {
            foreach (Programme use in new[] { Programme.Store, Programme.Pub, Programme.MarketHall })
            {
                Assert.IsTrue(HillsideArchitecture.HasAwning(use));
                var seen = new HashSet<string>();
                for (int n = 0; n < 400; n++)
                {
                    (string first, string second) = Shopfront.Hanging(use, n << 9);
                    seen.Add(first + second);
                    foreach (string line in new[] { first, second })
                    {
                        Assert.IsTrue(line.All(c => c == ' ' || SignLetters.Of(c, true) != null), line);
                        if (line.Length > 0) Assert.Greater(SignLetters.Fit(line, .94f, .27f, true), .09f, line + " can be read from across the street");
                    }
                    Assert.Greater(first.Length, 1);
                }
                Assert.GreaterOrEqual(seen.Count, use == Programme.MarketHall ? 1 : 6, use.ToString());
            }
        }

        [Test]
        public void AHangingSignCanBeReadOnEveryPaint([Values(0, 1, 2, 3, 4, 5, 6, 7)] int trim, [Values(Programme.Store, Programme.Pub)] Programme use)
        {
            float Light(Color c) => .2126f * c.r + .7152f * c.g + .0722f * c.b;
            const float z = Depth * .5f, board = Width * .5f - 1.05f;
            Mesh house = Near(Style(trim, 1, 0, 0, 0), Width, Depth, 4, false, use);
            Vector3[] v = house.vertices;
            Color[] c = house.colors;
            var paint = new List<float>();
            var letters = new List<float>();
            for (int i = 0; i < v.Length; i++)
            {
                if (v[i].z < z + .37f || v[i].z > z + 1.47f || v[i].y < 3.4f || v[i].y > 4.56f) continue;
                float off = Mathf.Abs(v[i].x - board);
                if (Mathf.Abs(off - .09f) < .002f) paint.Add(Light(c[i]));
                else if (Mathf.Abs(off - .097f) < .002f) letters.Add(Light(c[i]));
            }
            Assert.Greater(paint.Count, 0);
            Assert.Greater(letters.Count, 0);
            foreach (float letter in letters)
                foreach (float under in paint)
                    Assert.Greater((Mathf.Max(letter, under) + .05f) / (Mathf.Min(letter, under) + .05f), 2f, $"letters of {letter:0.00} on a board of {under:0.00}");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AShutDoorLeavesNoSlit(bool entrance)
        {
            const float wide = 1.6f, high = 2.3f;
            var kit = new StructureKit(false, 1);
            StructureModels.Door(kit, wide, high, .16f, new Color(.5f, .36f, .24f), entrance);
            StructurePart leaf = kit.Build("Door").First(p => p.Name == "Leaf");
            Vector3[] v = leaf.Layers.Where(l => l != null).SelectMany(l => l.vertices).Select(p => p + leaf.Origin).ToArray();
            // The jambs and the head are 5 cm thick.
            Assert.That(high - .05f - v.Max(p => p.y), Is.InRange(0f, .008f), "under the head");
            Assert.That(v.Min(p => p.x) + wide * .5f - .05f, Is.InRange(0f, .008f), "beside the hinges");
            Assert.That(wide * .5f - .05f - v.Max(p => p.x), Is.InRange(0f, .008f), "beside the lock");
        }
    }
}
