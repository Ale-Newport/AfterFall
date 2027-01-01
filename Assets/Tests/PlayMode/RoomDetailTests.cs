using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;
using Collection = Afterfall.Presentation.PlanBuilder.Collection;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>Geometry still has to fit when a room is mirrored, rotated or streamed again.</summary>
    public class RoomDetailTests
    {
        [Test]
        public void IsolatedHitchDoesNotThrottleAndSustainedLoadRecovers()
        {
            var pressure = new RenderPressure();
            pressure.Observe(87);
            Assert.IsFalse(pressure.Sharing);
            for (int i = 0; i < 7; i++) pressure.Observe(6);
            pressure.Observe(16);
            Assert.IsFalse(pressure.Sharing);
            pressure.Observe(13);
            Assert.IsTrue(pressure.Sharing);
            for (int i = 0; i < 100; i++) pressure.Observe(i % 5 == 0 ? 14 : 6);
            Assert.IsTrue(pressure.Sharing);
            for (int i = 0; i < 48; i++) pressure.Observe(5);
            Assert.IsFalse(pressure.Sharing);
        }

        [Test]
        public void SlowestSixtyIncludesOverlappingAndLastWindows()
        {
            var sample = Enumerable.Repeat(8f, 59).ToList();
            Assert.AreEqual(0, AutoTour.SlowestSixty(sample));
            sample.Add(87);
            Assert.AreEqual(559, AutoTour.SlowestSixty(sample));
            sample.Add(41);
            sample.AddRange(Enumerable.Repeat(8f, 59));
            Assert.AreEqual(592, AutoTour.SlowestSixty(sample));
            sample.Add(200);
            Assert.AreEqual(672, AutoTour.SlowestSixty(sample));
        }

        [Test]
        public void AFrameThatRanLateDoesNotPayForAnotherInterval()
        {
            var clock = new FrameDeadline();
            Assert.AreEqual(0, clock.Remaining(100));
            clock.Started(100, 80);
            Assert.AreEqual(53, clock.Remaining(127));
            clock.Started(186, 80);
            Assert.AreEqual(74, clock.Remaining(186));
            Assert.AreEqual(0, clock.Remaining(305));
            clock.Started(305, 80);
            Assert.AreEqual(80, clock.Remaining(305));
            Assert.AreEqual(0, clock.Remaining(385));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void FittingsStayWithinTheirOwnersAndKeepTheShowerOpen(int turn)
        {
            var at = new Vector3(3.21f, 4.7f, -2.13f);
            var rotation = Quaternion.Euler(0, turn * 90f, 0);
            var inverse = Quaternion.Inverse(rotation);
            Vector3[] CheckFit(System.Action<PlanBuilder.PlanKit> build, float x, float z, float low, float high)
            {
                var kit = new PlanBuilder.PlanKit();
                build(kit);
                var parts = kit.Bake("Fittings");
                try
                {
                    foreach (var piece in parts)
                        Assert.IsTrue(piece.Mesh.normals.All(n => Mathf.Abs(n.sqrMagnitude - 1f) < .001f));
                    Vector3[] points = parts.SelectMany(piece => piece.Mesh.vertices).Select(v => inverse * (v - at)).ToArray();
                    Assert.IsNotEmpty(points);
                    var outside = points.Where(v => Mathf.Abs(v.x) > x || Mathf.Abs(v.z) > z || v.y < low || v.y > high);
                    Assert.IsEmpty(outside.Take(5).Select(v => v.ToString("F6")).ToArray());
                    return points;
                }
                finally
                {
                    foreach (var piece in parts) Object.DestroyImmediate(piece.Mesh);
                }
            }
            CheckFit(k => PlanBuilder.Chair(k, at, rotation, turn % 2 == 0), .221f, .221f, 0, .971f);
            CheckFit(k => PlanBuilder.PlaceSetting(k, at, rotation, turn), .24f, .155f, .763f, .88f);
            CheckFit(k => PlanBuilder.OpenBook(k, at, rotation, turn), .2f, .16f, 0, .045f);
            CheckFit(k => PlanBuilder.PantryJars(k, at, rotation, turn), .68f, .15f, .914f, 1.144f);
            CheckFit(k => PlanBuilder.Pendant(k, at, turn % 2 == 0), .355f, .355f, -.505f, 0);
            CheckFit(k => PlanBuilder.CoffeeBreak(k, at, rotation, turn), .5f, .275f, .134f, .55f);
            CheckFit(k => PlanBuilder.ReadingDesk(k, at, rotation, turn, true), .751f, .676f, 0, 1.22f);
            CheckFit(k => PlanBuilder.ReadingDesk(k, at, rotation, turn, false), .751f, .676f, 0, 1f);
            Vector3[] dial = CheckFit(k => PlanBuilder.StoppedClock(k, at, rotation * Vector3.forward, turn * 501, turn % 2 == 0),
                .385f, .072f, 1.62f, 2.45f);
            Assert.IsTrue(dial.All(v => v.z > 0));
            CheckFit(k => PlanBuilder.SanitaryWare(k, at, rotation), .211f, .301f, 0, .75f);
            Vector3[] lamp = CheckFit(k => PlanBuilder.WorkLight(k, at, rotation, Color.white), .7f, .35f, .749f, 1.38f);
            Assert.IsTrue(lamp.All(v => v.x < -.28f || v.y > 1.15f));
            Vector3[] screen = CheckFit(k => PlanBuilder.ShowerScreen(k, at, rotation, turn), .45f, .45f, .12f, 2.1f);
            float opening = (turn & 1) == 0 ? -1 : 1;
            Assert.IsTrue(screen.All(v => v.y > 2 || v.x * opening < 0 || v.x * opening > .4f));
        }

        [Test]
        public void NewGraphicsSettingsKeepTheChosenResolution()
        {
            var settings = new AppSettings();
            Assert.AreEqual(1f, settings.SceneScale);
            Assert.IsFalse(settings.AdaptiveScale);
            Assert.IsFalse(settings.SyncToDisplay);
        }

        [Test]
        public void FramePacingAndResolutionLoadIndependently()
        {
            const string scale = "afterfall.settings.adaptiveScale", sync = "afterfall.settings.syncToDisplay";
            int oldScale = PlayerPrefs.GetInt(scale, -1), oldSync = PlayerPrefs.GetInt(sync, -1);
            try
            {
                PlayerPrefs.DeleteKey(scale);
                PlayerPrefs.DeleteKey(sync);
                Assert.IsFalse(AppSettings.Load().AdaptiveScale);
                Assert.IsFalse(AppSettings.Load().SyncToDisplay);
                PlayerPrefs.SetInt(sync, 1);
                var synced = AppSettings.Load();
                Assert.IsTrue(synced.SyncToDisplay);
                Assert.IsFalse(synced.AdaptiveScale);
                PlayerPrefs.SetInt(sync, 0);
                PlayerPrefs.SetInt(scale, 1);
                var adaptive = AppSettings.Load();
                Assert.IsFalse(adaptive.SyncToDisplay);
                Assert.IsTrue(adaptive.AdaptiveScale);
            }
            finally
            {
                if (oldScale < 0) PlayerPrefs.DeleteKey(scale);
                else PlayerPrefs.SetInt(scale, oldScale);
                if (oldSync < 0) PlayerPrefs.DeleteKey(sync);
                else PlayerPrefs.SetInt(sync, oldSync);
            }
        }

        [TestCase("cb|city_semi|1341_6978|12.6|8.1|10.8|1|6c", 0)]
        [TestCase("cb|city_tower|1284_6980|28.8|65.7|18|7|6c", 1)]
        public void TheJoinedCasterPreservesEveryTriangleAndBiasNormal(string id, int floor)
        {
            var root = new GameObject("Shadows");
            try
            {
                var work = PlanBuilder.PrepareFloor(BuildingPlans.Get(id), floor);
                while (!PlanBuilder.Realize(root.transform, work, 0f)) { }
                var parts = root.GetComponentsInChildren<MeshRenderer>();
                Mesh Of(MeshRenderer r) => r.GetComponent<MeshFilter>().sharedMesh;
                var caster = parts.Single(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly);
                var sources = parts.Where(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off).ToArray();
                Assert.GreaterOrEqual(sources.Length, 3);
                Assert.IsFalse(sources.Any(r => Of(r) == work.Glass || Of(r) == work.Room));
                Assert.IsTrue(sources.All(r => r.sharedMaterial.shader == caster.sharedMaterial.shader));
                Mesh combined = Of(caster);
                Assert.IsFalse(combined.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color));
                Assert.IsTrue(sources.SelectMany(r => Of(r).vertices).SequenceEqual(combined.vertices));
                Assert.IsTrue(sources.SelectMany(r => Of(r).normals).SequenceEqual(combined.normals));
                int offset = 0;
                var indices = new List<int>();
                foreach (var r in sources)
                {
                    indices.AddRange(Of(r).triangles.Select(i => i + offset));
                    offset += Of(r).vertexCount;
                }
                CollectionAssert.AreEqual(indices, combined.triangles);
            }
            finally
            {
                foreach (var filter in root.GetComponentsInChildren<MeshFilter>()) Object.DestroyImmediate(filter.sharedMesh);
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ChangingTheDyeDoesNotRequireAnotherDrawOrChangeOcclusion()
        {
            var kit = new PlanBuilder.PlanKit();
            var colors = new[] { new Color(.2f, .4f, .6f), new Color(.8f, .3f, .1f) };
            foreach (var color in colors)
            {
                var b = kit[new PlanBuilder.M(Afterfall.Presentation.Art.Surface.Fabric, color)];
                b.Color = new Color(.5f, 1, .7f, .83f);
                b.Quad(Vector3.zero, Vector3.up, Vector3.one - Vector3.forward, Vector3.right);
            }
            kit.Pack();
            Assert.AreEqual(1, kit.Count);
            var part = kit.Bake("Dyes").Single();
            try
            {
                Assert.AreEqual(8, part.Mesh.vertexCount);
                Assert.AreEqual(12, part.Mesh.triangles.Length);
                for (int i = 0; i < 8; i++)
                    Assert.AreEqual(colors[i / 4].linear * new Color(.5f, 1, .7f, .83f), part.Mesh.colors[i]);
            }
            finally { Object.DestroyImmediate(part.Mesh); }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void TheKitchenCutoutIsOpenAboveTheStrainer(int turn)
        {
            var kit = new PlanBuilder.PlanKit();
            var at = new Vector3(3.21f, 4.7f, -2.13f);
            var rotation = Quaternion.Euler(0, turn * 90f, 0);
            PlanBuilder.Scullery(kit, at, rotation);
            var parts = kit.Bake("Sink");
            try
            {
                Assert.AreEqual(2, parts.Count);
                var inverse = Quaternion.Inverse(rotation);
                bool sawDrain = false;
                foreach (var piece in parts)
                {
                    var v = piece.Mesh.vertices.Select(x => inverse * (x - at)).ToArray();
                    Assert.IsTrue(v.All(x => Mathf.Abs(x.x) <= .921f && Mathf.Abs(x.z) <= .321f));
                    var indices = piece.Mesh.triangles;
                    for (int i = 0; i < indices.Length; i += 3)
                    {
                        Vector3 a = v[indices[i]], b = v[indices[i + 1]], c = v[indices[i + 2]];
                        if (Mathf.Min(a.x, b.x, c.x) > .4f || Mathf.Max(a.x, b.x, c.x) < .4f ||
                            Mathf.Min(a.z, b.z, c.z) > 0 || Mathf.Max(a.z, b.z, c.z) < 0) continue;
                        Assert.Less(Mathf.Max(a.y, b.y, c.y), .753f);
                        sawDrain |= a.y > .751f;
                    }
                }
                Assert.IsTrue(sawDrain);
            }
            finally
            {
                foreach (var piece in parts) Object.DestroyImmediate(piece.Mesh);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void TheCoverStaysOnTheBedAndHasAnUpwardFace(int variant)
        {
            var b = new MeshBuilder();
            Upholstery.Cover(b, .8f, 1.05f, Color.gray, Color.white, variant);
            Mesh mesh = b.Build("Bedding");
            try
            {
                Assert.Less(mesh.bounds.max.x, .8f);
                Assert.Greater(mesh.bounds.min.x, -.8f);
                Assert.Less(mesh.bounds.max.z, .99f);
                Assert.Greater(mesh.bounds.min.z, -.56f);
                Assert.Less(mesh.bounds.min.y, .38f);
                Assert.Greater(mesh.bounds.max.y, .59f);
                var v = mesh.vertices;
                var t = mesh.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], c = v[t[i + 1]], d = v[t[i + 2]];
                    Assert.Greater(Vector3.Cross(c - a, d - a).y, 0f);
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        [Test]
        public void TheMaterialsUsedInTheWalkHaveSupportedShaders()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Ignore("This check requires a graphics device.");
            Material[] materials = Resources.LoadAll<Material>("Materials");
            CollectionAssert.IsSubsetOf(new[] { "AfterfallCharacter", "AfterfallCharacterNormal", "AfterfallCharacterCutout",
                "AfterfallLit", "AfterfallSurface" }, materials.Select(m => m.name));
            foreach (Material material in materials)
            {
                Assert.IsNotNull(material.shader, material.name);
                Assert.AreNotEqual("Hidden/InternalErrorShader", material.shader.name, material.name);
                Assert.IsTrue(material.shader.isSupported, material.name);
            }
        }

        [TestCase("Teacher · reader", Collection.Books)]
        [TestCase("Nurse · gardener", Collection.Cuttings)]
        [TestCase("Mechanic · cyclist", Collection.Repair)]
        [TestCase("Cook · family", Collection.Cuttings)]
        [TestCase("Designer · studio", Collection.Swatches)]
        [TestCase("Retired couple · music", Collection.Records)]
        [TestCase("Student · shared", Collection.Books)]
        [TestCase("Shopkeeper · family", Collection.Cuttings)]
        public void HouseholdAndRoomChooseTheCollection(string home, object expected)
        {
            var room = new PlanRoom { Function = "living kitchen", Household = home };
            Assert.AreEqual(Collection.Crockery, PlanBuilder.CollectionFor(room, 1));
            Assert.AreEqual(expected, PlanBuilder.CollectionFor(room, 2));
            room.Function = "bathroom";
            Assert.AreEqual(Collection.Towels, PlanBuilder.CollectionFor(room, 2));
            room.Function = "office";
            Assert.AreEqual(Collection.Files, PlanBuilder.CollectionFor(room, 2));
            room.Function = "suite";
            Assert.AreEqual(Collection.Relief, PlanBuilder.CollectionFor(room, 3));
        }

        [TestCase(0)]
        [TestCase(90)]
        [TestCase(180)]
        [TestCase(270)]
        public void CollectionsStayInsideTheirReservedFace(int yaw)
        {
            Vector3 at = new Vector3(-5, 11.6f, 4);
            Quaternion turn = Quaternion.Euler(0, yaw, 0), inverse = Quaternion.Inverse(turn);
            foreach (Collection kind in System.Enum.GetValues(typeof(Collection)))
            {
                if (kind == Collection.Print) continue;
                float width = kind == Collection.Towels ? .78f : kind == Collection.Crockery ? 1.23f :
                    kind == Collection.Files || kind == Collection.Relief ? 1.92f : 1.54f;
                var kit = new PlanBuilder.PlanKit();
                PlanBuilder.CollectionDisplay(kit, kind, at, turn * Vector3.forward, yaw + 7, Color.white);
                Assert.LessOrEqual(kit.Count, 3);
                var parts = kit.Bake(kind.ToString());
                try
                {
                    Vector3[] local = parts.SelectMany(piece => piece.Mesh.vertices).Select(v => inverse * (v - at)).ToArray();
                    Assert.That(local.Length, Is.InRange(12, 5500), kind.ToString());
                    Assert.IsTrue(local.All(v => Mathf.Abs(v.x) <= width * .5f && v.y >= 1.36f && v.y <= 2.45f &&
                        v.z >= -.0001f && v.z <= .18f), kind.ToString());
                }
                finally
                {
                    foreach (var piece in parts) Object.DestroyImmediate(piece.Mesh);
                }
            }
        }

        [TestCase(0)]
        [TestCase(90)]
        [TestCase(180)]
        [TestCase(270)]
        public void GuideReadsFromTheVisitorsSideAndUsesRealDoorGaps(int yaw)
        {
            Vector3 face = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 right = Vector3.Cross(face, Vector3.up);
            Assert.Less(Vector2.Distance(Vector2.right, PlanBuilder.GuidePosition(right, face)), .0001f);
            Assert.Less(Vector2.Distance(Vector2.up, PlanBuilder.GuidePosition(-face, face)), .0001f);
            var plan = new BuildingPlan { Width = 12f, Depth = 10f, Floors = 2 };
            var wall = new PlanWall { X0 = 5, X1 = -5, Z0 = -3f, Z1 = -3f, Floor = 1 };
            wall.Openings.Add(new PlanOpening { Kind = PlanOpeningKind.Door, Center = 2f, Width = 1f });
            wall.Openings.Add(new PlanOpening { Kind = PlanOpeningKind.Window, Center = 6f, Width = 1.4f });
            plan.Walls.Add(wall);
            plan.Walls.Add(new PlanWall { Floor = 0, X1 = 2f, Openings = { new PlanOpening { Width = 1f } } });
            var kit = new PlanBuilder.PlanKit();
            PlanBuilder.FloorGuide(kit, plan, 1, Vector3.zero, face);
            var parts = kit.Bake("Guide");
            try
            {
                Mesh mesh = parts.Single().Mesh;
                var vertices = mesh.vertices;
                var gap = mesh.triangles.Select(i => vertices[i]).Where(v => Mathf.Abs(Vector3.Dot(v, face) - .054f) < .0001f).ToArray();
                Assert.AreEqual(6, gap.Length);
                Assert.AreEqual(4, gap.Distinct().Count());
                var center = gap.Aggregate(Vector3.zero, (a, v) => a + v) / gap.Length;
                var projected = new Vector2(Vector3.Dot(center, right) - .175f, center.y - 1.91f);
                float scale = .773f / (yaw % 180 == 0 ? 10f : 12f);
                Assert.Less(Vector2.Distance(projected, PlanBuilder.GuidePosition(new Vector3(-3, 0, -3), face) * scale), .0001f);
            }
            finally
            {
                foreach (var piece in parts) Object.DestroyImmediate(piece.Mesh);
            }
        }

        [TestCase(2.45f, 1.94f, false, true)]
        [TestCase(1.1f, .75f, false)]
        [TestCase(.99f, 1.94f, false)]
        [TestCase(4.6f, 3.2f, true)]
        [TestCase(1.46f, 3.2f, true)]
        public void TextileFillsTheFootprintExactlyOnceBelowTheStitches(float x, float z, bool contract, bool hotel = false)
        {
            var cloth = new MeshBuilder();
            PlanBuilder.Weave(cloth, Vector3.zero, Quaternion.identity, x, z, 17, contract, hotel);
            Mesh mesh = cloth.Build("Runner");
            try
            {
                Vector3[] v = mesh.vertices;
                int[] ix = mesh.triangles;
                Assert.IsTrue(v.All(p => Mathf.Abs(p.x) <= x && Mathf.Abs(p.z) <= z && p.y >= 0 && p.y <= .005f));
                float area = 0;
                for (int i = 0; i < ix.Length; i += 3)
                {
                    Vector3 a = v[ix[i]], b = v[ix[i + 1]], c = v[ix[i + 2]];
                    float twice = Vector3.Cross(b - a, c - a).y;
                    Assert.Positive(twice);
                    if (a.y == 0) area += twice * .5f;
                }
                Assert.AreEqual(4 * x * z, area, .0001f);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
                cloth.Recycle();
            }
        }

        [TestCase("cb|city_semi|1341_6978|12.6|8.1|10.8|1|6c", 0)]
        [TestCase("cb|city_midrise|1368_7001|19.8|22.5|14.4|245|6c", 2)]
        [TestCase("cb|city_tower|1284_6980|28.8|65.7|18|7|6c", 1)]
        public void StreamingAgainPreservesTheFinishAndFixtureKeys(string id, int floor)
        {
            BuildingPlan p = BuildingPlans.Get(id);
            string[] keys = p.Fixtures.Select(f => f.Key).ToArray();
            List<PropKit.Piece> first = PlanBuilder.PrepareFloor(p, floor).Kit.Bake("First visit");
            List<PropKit.Piece> again = PlanBuilder.PrepareFloor(p, floor).Kit.Bake("Return");
            try
            {
                Assert.AreEqual(first.Count, again.Count);
                for (int i = 0; i < first.Count; i++)
                {
                    Assert.AreSame(first[i].Material, again[i].Material);
                    Assert.IsTrue(first[i].Mesh.vertices.SequenceEqual(again[i].Mesh.vertices));
                    Assert.IsTrue(first[i].Mesh.colors32.SequenceEqual(again[i].Mesh.colors32));
                }
                CollectionAssert.AreEqual(keys, p.Fixtures.Select(f => f.Key));
            }
            finally
            {
                foreach (var piece in first.Concat(again)) Object.DestroyImmediate(piece.Mesh);
            }
        }
    }
}
