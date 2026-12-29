using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.Art.Items;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Whoever sleeps lies on the bed, whichever it is: inside its edges, on what is lain on, the head where the pillow is.</summary>
    public sealed class BerthTests
    {
        private static readonly ContentDatabase Content = TestSupport.Content;

        private static IEnumerable<BuildingDefinition> Built => Content.Buildings.Values.Where(b => b.IsBed && b.Id != FurnitureRules.PlacedBed);

        private static IEnumerable<ItemDefinition> SetDown => Content.Items.All.Where(i => i.Furniture != null && i.Furniture.Kind == FurnitureRules.Bed);

        /// <summary>A place on the sleeper, <paramref name="up"/> the body from the soles and to their right, seen from the middle of the bed.</summary>
        private static void On(Berth b, float up, float right, out float x, out float z)
        {
            double yaw = b.Yaw * Math.PI / 180.0;
            float ahead = b.Feet - up, side = b.Across + right;
            x = (float)(Math.Cos(yaw) * side + Math.Sin(yaw) * ahead);
            z = (float)(-Math.Sin(yaw) * side + Math.Cos(yaw) * ahead);
        }

        private static void InsideTheEdges(string bed, Berth b, float halfX, float halfZ)
        {
            // From the crown of the head to the soles, as wide as the shoulders.
            foreach (float up in new[] { b.Drawn, Berth.ToHips, Berth.ToHead + 0.12f })
                foreach (float right in new[] { -0.2f, 0.2f })
                {
                    // Half sitting up, a body is shorter seen from above.
                    float length = up > Berth.ToHips + 0.1f ? Berth.ToHips + 0.1f + (up - Berth.ToHips - 0.1f) * (float)Math.Cos(b.Recline * Math.PI / 180.0) : up;
                    On(b, length, right, out float x, out float z);
                    Assert.LessOrEqual(Math.Abs(x), halfX + 0.02f, $"{bed}: {up:0.00} m up the body lies over the edge at x {x:0.00}");
                    Assert.LessOrEqual(Math.Abs(z), halfZ + 0.02f, $"{bed}: {up:0.00} m up the body lies over the edge at z {z:0.00}");
                }
        }

        [Test]
        public void EveryBedIsLainInInsideItsEdges()
        {
            Assert.GreaterOrEqual(Built.Count(), 6);
            foreach (BuildingDefinition d in Built)
            {
                Berth b = Berths.Of(d, null);
                InsideTheEdges(d.Id, b, d.SizeX * 0.5f, d.SizeZ * 0.5f);
                Assert.LessOrEqual(b.Height, d.SizeY, d.Id);
            }
            BuildingDefinition placed = Content.Building(FurnitureRules.PlacedBed);
            Assert.GreaterOrEqual(SetDown.Count(), 3);
            foreach (ItemDefinition i in SetDown) InsideTheEdges(i.Id, Berths.Of(placed, i), i.Furniture.Width * 0.5f, i.Furniture.Depth * 0.5f);
            InsideTheEdges("bed of a cottage", Berths.Fitted("bed", 1.08f, 1.98f), 0.54f, 0.99f);
            InsideTheEdges("settee", Berths.Fitted("sofa", 1.72f, 0.79f), 0.86f, 0.395f);
            InsideTheEdges("sofa", Berths.Fitted("sofa", 2f, 0.85f), 1f, 0.425f);
        }

        [Test]
        public void TheHeadLiesAtTheEndOfThePillow()
        {
            On(Berths.Of(Content.Building("bed"), null), Berth.ToHead, 0f, out float x, out _);
            Assert.Greater(x, 0.6f, "The headboard of the simple bed is at +X.");
            On(Berths.Of(Content.Building("laid_sleeping_bag"), null), Berth.ToHead, 0f, out x, out _);
            Assert.Greater(x, 0.6f, "The hood of the sleeping bag is at +X.");
            On(Berths.Of(Content.Building("bed_double"), null), Berth.ToHead, 0f, out _, out float z);
            Assert.Less(z, -0.6f, "The headboard of the double bed is at -Z.");
            On(Berths.Of(Content.Building("pitched_tent"), null), Berth.ToHead, 0f, out x, out _);
            Assert.Less(x, -0.6f, "The door of the tent is at +X, and nobody lies with their head in it.");
        }

        /// <summary>The highest point of a set-down model over a spot of the floor.</summary>
        private static float Top(ItemMesh m, float x, float z)
        {
            float top = 0f;
            foreach (List<int> part in m.Triangles.Values)
                for (int t = 0; t + 2 < part.Count; t += 3)
                {
                    P3 a = m.Positions[part[t]], b = m.Positions[part[t + 1]], c = m.Positions[part[t + 2]];
                    float d = (b.Z - c.Z) * (a.X - c.X) + (c.X - b.X) * (a.Z - c.Z);
                    if (Math.Abs(d) < 1e-9f) continue;
                    float u = ((b.Z - c.Z) * (x - c.X) + (c.X - b.X) * (z - c.Z)) / d, v = ((c.Z - a.Z) * (x - c.X) + (a.X - c.X) * (z - c.Z)) / d;
                    if (u < 0f || v < 0f || u + v > 1f) continue;
                    top = Math.Max(top, u * a.Y + v * b.Y + (1f - u - v) * c.Y);
                }
            return top;
        }

        [Test]
        public void ABedThatWasSetDownIsLainOnAndNotIn()
        {
            BuildingDefinition placed = Content.Building(FurnitureRules.PlacedBed);
            foreach (ItemDefinition i in SetDown)
            {
                Berth b = Berths.Of(placed, i);
                ItemMesh mesh = ItemShapes.Build(i).Mesh;
                foreach (float up in new[] { 0.15f, 0.5f, Berth.ToHips - 0.05f })
                {
                    On(b, up, 0f, out float x, out float z);
                    Assert.AreEqual(Top(mesh, x, z), b.Height, 0.035f, $"{i.Id}, {up:0.00} m from the soles");
                }
                if (b.Recline > 0f) continue;
                On(b, Berth.ToHead, 0f, out float hx, out float hz);
                Assert.AreEqual(Top(mesh, hx, hz), b.Height + b.Pillow, 0.035f, $"{i.Id}, under the head");
            }
        }

        [Test]
        public void AFutonIsLainOnBetweenItsArms()
        {
            ItemDefinition futon = Content.Items.Get("futon");
            Berth b = Berths.Fitted("sofa", futon.Furniture.Width, futon.Furniture.Depth);
            ItemMesh mesh = ItemShapes.Build(futon).Mesh;
            foreach (float up in new[] { b.Drawn + 0.05f, 0.5f, Berth.ToHips, Berth.ToHead })
            {
                On(b, up, 0f, out float x, out float z);
                Assert.AreEqual(Top(mesh, x, z), b.Height, 0.035f, $"{up:0.00} m from the soles");
            }
            InsideTheEdges("futon", b, futon.Furniture.Width * 0.5f, futon.Furniture.Depth * 0.5f);
        }

        /// <summary>The dark cord along the edges of the bare mattress goes round its corners with the cloth: straight bars would stand off them.</summary>
        [Test]
        public void ThePipingOfAMattress_IsSewnToIt()
        {
            ItemDefinition item = Content.Items.Get("single_mattress");
            ItemMesh mesh = ItemShapes.Build(item).Mesh, bare = new ItemMesh();
            float w = item.Furniture.Width, d = item.Furniture.Depth, h = item.Furniture.Height;
            Prim.RoundBox(bare, Xf.Move(0f, h * 0.5f, 0f), w, h, d, 0.35f, mesh.Colors[0]);
            int cord = 0, corners = 0;
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                P3 p = mesh.Positions[i];
                // The buttons and the stripes are on the top.
                if (mesh.Colors[i].R > 0.45f || p.Y > h - 0.012f) continue;
                cord++;
                float off = bare.Positions.Min(q => (q - p).Length);
                if (Math.Abs(p.X) > w * 0.38f && Math.Abs(p.Z) > d * 0.38f)
                {
                    corners++;
                    Assert.Less(off, 0.012f, $"({p.X:0.00}, {p.Y:0.00}, {p.Z:0.00}) is off the cloth");
                }
                Assert.LessOrEqual(Math.Abs(p.X), w * 0.5f + 0.008f);
                Assert.LessOrEqual(Math.Abs(p.Z), d * 0.5f + 0.008f);
            }
            Assert.Greater(cord, 100, "it has a cord");
            Assert.Greater(corners, 40, "that goes round the corners");
        }

        [Test]
        public void ABedIsGotIntoFromBesideIt()
        {
            foreach (BuildingDefinition d in Built)
            {
                Berth b = Berths.Of(d, null);
                float across = Math.Abs(Math.Sin(b.Yaw * Math.PI / 180.0)) > 0.5 ? d.SizeZ * 0.5f : d.SizeX * 0.5f;
                Assert.LessOrEqual(b.HalfWidth, across + 0.001f, d.Id);
                // Somebody who lies on it has room beside them before its edge, and does not have to cross it to stand.
                Assert.Greater(b.HalfWidth, Math.Abs(b.Across), d.Id);
                if (!d.Shelter) Assert.AreEqual(across, b.HalfWidth, 0.1f, d.Id + ": whoever gets up stands clear of its box");
            }
        }

        [Test]
        public void TheFloorIsLainOnWhereOneStands()
        {
            Berth b = Berths.Floor();
            // From the middle of the bed that is not there to the place beside its end.
            Assert.AreEqual(0f, b.End + Berth.StepOff, 1e-4f, "They sit down where they stand.");
            Assert.AreEqual(0f, b.Height);
            Assert.IsTrue(b.OnGround);
        }
    }
}
