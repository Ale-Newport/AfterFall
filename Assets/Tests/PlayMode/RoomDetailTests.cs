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
                var vertices = parts.Single().Mesh.vertices;
                var gap = vertices.Where(v => Mathf.Abs(Vector3.Dot(v, face) - .054f) < .0001f).ToArray();
                Assert.AreEqual(6, gap.Length);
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
