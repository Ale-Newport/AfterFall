using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Taking things out of furniture, for every piece that holds any: where the hand goes, from where, and that neither an arm nor the survivor goes through it.</summary>
    public sealed class FurnitureReachTests
    {
        private const float Body = 0.35f;

        private static IEnumerable<TestCaseData> Pieces()
        {
            foreach (BuildingDefinition b in TestSupport.Content.Buildings.Values)
                if (b.Storage != null && !FurnitureRules.IsFurniture(b.Id)) yield return new TestCaseData(FurnitureFigures.Of(b, null)).SetName("{m}(" + b.Id + ")");
            foreach (ItemDefinition i in TestSupport.Content.Items.All)
                if (i.Furniture != null && i.Furniture.Kind == FurnitureRules.Storage)
                    yield return new TestCaseData(FurnitureFigures.Of(TestSupport.Content.Building(FurnitureRules.BuildingOf(i.Furniture)), i)).SetName("{m}(" + i.Id + ")");
        }

        private static IEnumerable<TestCaseData> Tall() => Pieces().Where(p => ((FurnitureFigures)p.Arguments[0]).FromFront);

        /// <summary>Everywhere a body may stand round the piece, from touching it to three meters off.</summary>
        private static IEnumerable<Vector3> Around(FurnitureFigures f)
        {
            for (float x = -f.HalfX - 3f; x <= f.HalfX + 3f; x += 0.17f)
                for (float z = -f.HalfZ - 3f; z <= f.HalfZ + 3f; z += 0.17f)
                    if (ToPiece(f, new Vector3(x, 0f, z)) >= Body + 0.03f) yield return new Vector3(x, 0f, z);
        }

        private static float ToPiece(FurnitureFigures f, Vector3 at) =>
            new Vector2(MathF.Max(0f, MathF.Abs(at.X) - f.HalfX), MathF.Max(0f, MathF.Abs(at.Z) - f.HalfZ)).Length();

        /// <summary>The nearest a straight way comes to the piece.</summary>
        private static float Passes(FurnitureFigures f, Vector3 from, Vector3 to)
        {
            float least = float.MaxValue;
            for (int i = 0; i <= 60; i++) least = MathF.Min(least, ToPiece(f, Vector3.Lerp(from, to, i / 60f)));
            return least;
        }

        [TestCaseSource(nameof(Tall))]
        public void WhoTakesFromATallPiece_StandsBeforeItsFront(FurnitureFigures f)
        {
            foreach (Vector3 from in Around(f))
                for (int choice = 0; choice < 3; choice++)
                {
                    Vector3 hand = FurnitureReach.AtFront(f, from, choice), spot = FurnitureReach.Stand(f, hand);
                    Assert.Greater(ToPiece(f, spot), Body + 0.03f, "a body has room there");
                    Assert.IsTrue(FurnitureReach.Gets(f, spot, hand), "from there the arms get to it");
                    Assert.Less(FurnitureReach.Along(spot, hand), FurnitureReach.Arm, "without another step");
                    Assert.Less(MathF.Abs(hand.X), f.HalfX, "between the sides");
                    if (f.Open) Assert.That(hand.Z, Is.InRange(-f.HalfZ, f.HalfZ - 0.1f), "in between the shelves");
                    else Assert.Greater(hand.Z, f.HalfZ + 0.05f, "at the door, not in it");
                }
        }

        [TestCaseSource(nameof(Tall))]
        public void NoArmGoesThroughASide(FurnitureFigures f)
        {
            int inFront = 0;
            foreach (Vector3 from in Around(f))
            {
                Vector3 hand = FurnitureReach.AtFront(f, from);
                if (!FurnitureReach.Gets(f, from, hand)) continue;
                inFront++;
                Assert.Greater(from.Z, f.HalfZ, "before the front");
                if (!f.Open) continue;
                // From both shoulders to where the hands feel about: in at the front, and not past an edge of it.
                foreach ((float shoulder, float feels) in new[] { (-0.19f, -0.16f), (0.19f, 0.28f) })
                {
                    Vector3 a = from + new Vector3(shoulder, 0f, 0f), b = hand + new Vector3(feels, 0f, 0f);
                    Assert.Less(MathF.Abs(Vector3.Lerp(a, b, (a.Z - f.HalfZ) / (a.Z - b.Z)).X), f.HalfX, $"from {from}");
                    Assert.Less(MathF.Abs(b.X), f.HalfX);
                }
            }
            Assert.Greater(inFront, 0, "somebody before it takes from it as they stand");
        }

        [TestCaseSource(nameof(Tall))]
        public void TheWayBeforeTheFront_LeadsRoundThePiece(FurnitureFigures f)
        {
            var ways = new FurnitureReach.Way[5];
            foreach (Vector3 from in Around(f))
            {
                Vector3 spot = FurnitureReach.Stand(f, FurnitureReach.AtFront(f, from));
                int n = FurnitureReach.Ways(f, from, spot, ways);
                Assert.Greater(n, 0, $"from {from}");
                for (int i = 0; i < n; i++)
                {
                    FurnitureReach.Way w = ways[i];
                    if (i > 0) Assert.LessOrEqual(ways[i - 1].Length, w.Length, "the shortest first");
                    var legs = new List<Vector3> { from };
                    if (w.Corners > 0) legs.Add(w.First);
                    if (w.Corners > 1) legs.Add(w.Second);
                    legs.Add(spot);
                    float length = 0f;
                    for (int k = 1; k < legs.Count; k++)
                    {
                        // Close by a corner of it already, one brushes along it.
                        Assert.Greater(Passes(f, legs[k - 1], legs[k]), k == 1 ? 0.24f : 0.32f, $"from {from} by {w.Corners} corners");
                        length += FurnitureReach.Along(legs[k - 1], legs[k]);
                    }
                    Assert.AreEqual(length, w.Length, 0.001f);
                }
                if (from.Z > f.HalfZ + 0.5f) Assert.AreEqual(0, ways[0].Corners, "straight from before it");
                if (from.Z < -f.HalfZ - 0.4f && MathF.Abs(from.X) < f.HalfX) Assert.AreEqual(2, ways[0].Corners, "from behind it round two corners");
                Assert.Less(ways[0].Length, FurnitureReach.Along(from, spot) + 2f * (f.HalfX + f.HalfZ) + 1.4f, "no detour");
            }
        }

        [TestCaseSource(nameof(Tall))]
        public void WithNoWayToTheFront_TheHandStaysOutside(FurnitureFigures f)
        {
            foreach (Vector3 from in Around(f))
            {
                Vector3 hand = FurnitureReach.Outside(f, from);
                Assert.AreEqual(0.1f, ToPiece(f, hand), 0.001f, "a hand's length from it");
                Assert.Greater(Passes(f, from, hand), 0.09f, "and nothing of it between");
                Assert.That(hand.Y, Is.InRange(0.2f, f.Height));
            }
        }

        [TestCaseSource(nameof(Pieces))]
        public void LowPieces_AreTakenFromOnTop(FurnitureFigures f)
        {
            if (f.FromFront)
            {
                Assert.IsTrue(f.Hung || f.Height > FurnitureReach.TopReach);
                return;
            }
            foreach (Vector3 from in Around(f))
            {
                Vector3 hand = FurnitureReach.OnTop(f, from);
                Assert.AreEqual(f.Height + 0.03f, hand.Y, 0.001f);
                Assert.AreEqual(0f, ToPiece(f, hand), 0.001f, "over it");
                Assert.Less(FurnitureReach.Along(from, hand), ToPiece(f, from) + 0.2f, "at the near edge");
            }
        }

        [Test]
        public void ShelvesAreOpen_AndDoorsAreShut()
        {
            FurnitureFigures Of(string id) => TestSupport.Content.Items.TryGet(id, out ItemDefinition i)
                ? FurnitureFigures.Of(TestSupport.Content.Building(FurnitureRules.BuildingOf(i.Furniture)), i) : FurnitureFigures.Of(TestSupport.Content.Building(id), null);
            foreach (string id in new[] { "loot_shelf", "loot_bookshelf", "oak_bookcase", "shop_shelving", "magazine_rack", "wall_shelves", "birch_dresser" }) Assert.IsTrue(Of(id).Open && Of(id).FromFront, id);
            foreach (string id in new[] { "loot_fridge", "loot_wardrobe", "loot_locker", "steel_locker", "kitchen_fridge", "medicine_cabinet", "wall_cabinet", "chestnut_tallboy" }) Assert.IsTrue(!Of(id).Open && Of(id).FromFront, id);
            // Its own size, not that of the building it became.
            Assert.AreEqual(1.8f, Of("steel_locker").Height, 0.001f);
        }
    }
}
