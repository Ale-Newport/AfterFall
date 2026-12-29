using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.Art.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Furniture: set down from the backpack and packed up whole, and a settlement furnished with it cheers its people.</summary>
    public sealed class FurnitureTests
    {
        private static GameSession Quiet(int seed)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in new List<EntityId>(s.World.Zombies.Keys)) s.World.Zombies.Remove(id);
            return s;
        }

        private static int Slot(GameSession s, string id)
        {
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        [Test]
        public void TheWearOfPaintIsNoWallpaperOnLargeThings()
        {
            int painted = 0, broad = 0;
            foreach (ItemDefinition item in TestSupport.Content.Items.All.Where(i => i.Art != null))
            {
                ItemMesh m = ItemShapes.Build(item).Mesh;
                if (!m.Triangles.TryGetValue(ItemSurface.Painted, out List<int> list)) continue;
                painted++;
                if (m.PaintScale > 0.5f) broad++;
                float Extent(System.Func<P3, float> along) => list.Max(i => along(m.Positions[i])) - list.Min(i => along(m.Positions[i]));
                float[] sides = { Extent(q => q.X), Extent(q => q.Y), Extent(q => q.Z) };
                System.Array.Sort(sides);
                Assert.That(Surface.PaintedMetal.TileMeters * m.PaintScale, Is.GreaterThan(sides[1] * 0.99f), $"{item.Id}: the same chips come round again across a face {sides[1]:0.00} m broad");
            }
            Assert.Greater(painted, 100);
            Assert.Greater(broad, 5);
            foreach (string shape in new[] { "fridge", "chest_freezer", "washing_machine" })
            {
                ItemMesh m = ItemShapes.Build(new ItemArt { Shape = shape }).Mesh;
                Assert.IsTrue(m.Triangles.ContainsKey(ItemSurface.Enamel) && !m.Triangles.ContainsKey(ItemSurface.Painted), $"{shape}: white goods have a plain coat");
            }
        }

        [Test]
        public void NoDaylightShowsBetweenAWheeledTrashCanAndItsLid()
        {
            ItemDefinition can = TestSupport.Content.Items.Get("wheelie_bin");
            ItemMesh m = ItemShapes.Build(can).Mesh;
            // Whether a level look at it meets a face that is turned to the eye.
            bool Meets(P3 eye, P3 way)
            {
                foreach (List<int> list in m.Triangles.Values)
                    for (int i = 0; i < list.Count; i += 3)
                    {
                        P3 a = m.Positions[list[i]], u = m.Positions[list[i + 1]] - a, v = m.Positions[list[i + 2]] - a, p = P3.Cross(way, v), t = eye - a, q = P3.Cross(t, u);
                        P3 normal = m.Normals[list[i]] + m.Normals[list[i + 1]] + m.Normals[list[i + 2]];
                        float det = P3.Dot(u, p);
                        if (System.Math.Abs(det) < 1e-9f || P3.Dot(normal, way) >= 0f) continue;
                        float x = P3.Dot(t, p) / det, y = P3.Dot(way, q) / det;
                        if (x >= 0f && y >= 0f && x + y <= 1f) return true;
                    }
                return false;
            }
            float h = can.Art.P["h"], w = can.Art.P["w"], d = can.Art.P["d"];
            for (float y = 0.1f; y < h * 0.95f + 0.015f; y += 0.002f)
                foreach (float s in new[] { -0.4f, 0.013f, 0.4f })
                {
                    Assert.IsTrue(Meets(new P3(s * w, y, 3f), new P3(0f, 0f, -1f)), $"from the front at {y:0.000} m");
                    Assert.IsTrue(Meets(new P3(3f, y, s * d), new P3(-1f, 0f, 0f)), $"from the side at {y:0.000} m");
                }
        }

        [Test]
        public void EnamelIsSmoothWherePlainPaintIsRough()
        {
            // A lamp from the side shows every slope of a coat (AfterfallSurface.shader): the steepest hundredth of each, in degrees.
            float Slope(Surface s)
            {
                SurfaceMaps maps = s.Generate(s.Resolution);
                float[] slopes = Enumerable.Range(0, maps.Size * maps.Size)
                    .Select(i => (float)System.Math.Sqrt(System.Math.Pow(maps.Detail[i * 4] * 2 - 1, 2) + System.Math.Pow(maps.Detail[i * 4 + 1] * 2 - 1, 2)) * s.NormalStrength * 57.3f).OrderBy(x => x).ToArray();
                return slopes[slopes.Length * 99 / 100];
            }
            float enamel = Slope(Surface.Enamel), plain = Slope(Surface.Plain);
            TestContext.WriteLine($"enamel {enamel:0.00}, plain paint {plain:0.00} degrees");
            Assert.Less(enamel, 1f);
            Assert.Less(enamel, plain / 5f);
            Assert.Greater(Surface.Enamel.Smoothness, Surface.Plain.Smoothness);
        }

        /// <summary>A settlement of one recruited colonist, a bed and a crate beside the survivor.</summary>
        private static ColonistState Settle(GameSession s, out Structure crate)
        {
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            ColonistState c = s.World.Colonists.Values.First();
            c.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            return c;
        }

        private static bool Cheered(ColonistState c, string kind) =>
            c.MoraleReasons.Any(m => m.Reason == ComfortStats.KindOf(kind).Reason);

        [Test]
        public void FittingsUseEquippedResourcesAndReturnInputsWhenPowerIsUnavailable()
        {
            GameSession game = Quiet(737);
            Vec3 at = game.Player.Position;
            var bag = game.Player.Inventory;
            bag.ClearAll();
            Assert.IsTrue(bag.TryAdd("bread", 1));
            Assert.IsFalse(game.UseFitting("toaster", null, at, out _).Ok);
            Assert.AreEqual(1, bag.Count("bread"));
            var gen = TestSupport.Build(game.World, "generator", at + new Vec3(4, 0, 0));
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 1));
            TestSupport.Run(game, 2, .25);
            Assert.IsTrue(game.SettlementPowered());
            Assert.IsTrue(game.UseFitting("toaster", null, at, out _).Ok);
            Assert.AreEqual(1, bag.Count("toast"));
            Assert.AreEqual(0, bag.Count("bread"));
            Assert.IsFalse(game.UseFitting("toaster", null, at, out _).Ok);
            var v = game.Player.Vitals;
            v.Stamina = 35;
            v.Warmth = 45;
            Assert.IsTrue(game.UseFitting("exercise", null, at, out _).Ok);
            Assert.AreEqual(20f, v.Stamina);
            Assert.AreEqual(53f, v.Warmth);
            Assert.IsTrue(game.UseFitting("instrument", null, at, out _).Ok);
            Assert.AreEqual(20f, v.Stamina, "playing takes a moment");
            TestSupport.Run(game, GameSession.RestDuration + 1, .25);
            Assert.GreaterOrEqual(v.Stamina, 35f);
            Assert.IsTrue(game.UseFitting("examine", null, at, out _).Ok);
        }

        [Test]
        public void EveryPiece_IsAFurnitureKind_SetDownOrHung_WithARealSize()
        {
            GameSession s = Quiet(7101);
            int n = 0, hung = 0;
            foreach (ItemDefinition d in s.Content.Items.All)
            {
                if (d.Furniture == null) continue;
                n++;
                CollectionAssert.Contains(FurnitureRules.Kinds, d.Furniture.Kind, d.Id);
                Assert.AreEqual(FurnitureRules.BuildingOf(d.Furniture), d.Deploys, d.Id);
                Assert.IsNull(d.Comfort, $"{d.Id} cheers a settlement set down, not stored");
                // Fixtures, stores, cookers, fires, beds, machines and planters are useful, not comforts.
                bool useful = d.Furniture.Kind == FurnitureRules.Fixture || d.Furniture.Kind == FurnitureRules.Storage
                              || d.Furniture.Kind == FurnitureRules.Cooker || d.Furniture.Kind == FurnitureRules.Fire
                              || d.Furniture.Kind == FurnitureRules.Bed || d.Furniture.Kind == FurnitureRules.Machine
                              || d.Furniture.Kind == FurnitureRules.Planter;
                if (!useful) Assert.IsNotNull(ComfortStats.KindOf(FurnitureRules.ComfortOf(d.Furniture)), d.Id);
                else Assert.IsNull(FurnitureRules.ComfortOf(d.Furniture), $"{d.Id} is a fixture, a store, a cooker, a fire, a bed, a machine or a planter: no comfort");
                Assert.That(d.Furniture.Width, Is.InRange(0.1f, FurnitureRules.MaxSize), d.Id);
                Assert.That(d.Furniture.Height, Is.InRange(0.1f, FurnitureRules.MaxSize), d.Id);
                if (FurnitureRules.OnWall(d.Furniture))
                {
                    hung++;
                    Assert.AreEqual("Hang", CampRules.Verb(d), d.Id);
                    Assert.LessOrEqual(d.Furniture.Depth, FurnitureRules.WallDepthMax, $"{d.Id} lies flat on the wall");
                    Assert.IsFalse(FurnitureRules.Solid(d.Furniture), $"{d.Id} is in nobody's way");
                }
                else Assert.AreEqual("Set down", CampRules.Verb(d), d.Id);
            }
            Assert.Greater(n, 30, "the catalogue has furniture");
            Assert.Greater(hung, 40, "and pieces to hang on the walls");
            Assert.IsNotNull(s.Content.Building(FurnitureRules.Placed));
            Assert.AreEqual(BuildingDefinition.WallMount, s.Content.Building(FurnitureRules.Hung).Mount);
        }

        [Test]
        public void AChair_IsSetDownWhole_AndPackedUpWhole()
        {
            GameSession s = Quiet(7102);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Assert.IsTrue(bag.TryAdd("wooden_chair", 1));
            OpResult set = s.PlaceFromItem(Slot(s, "wooden_chair"), s.Player.Position + new Vec3(2f, 0f, 0f), 90f, new PlacementProbe(), out Structure chair);
            Assert.IsTrue(set.Ok, set.Message);
            StringAssert.StartsWith("Set down", set.Message);
            Assert.AreEqual(FurnitureRules.Placed, chair.DefId);
            Assert.AreEqual("wooden_chair", chair.SourceItem);
            Assert.AreEqual(0, bag.Count("wooden_chair"), "it is no longer carried");
            Assert.IsTrue(FurnitureRules.Solid(FurnitureRules.StatsOf(s.Content, chair)), "a chair is walked round");
            OpResult packed = s.Construction.PackUp(chair, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("wooden_chair"));
            Assert.IsFalse(s.World.Structures.ContainsKey(chair.Id));
        }

        [Test]
        public void FurnitureSetDownAtTheSettlement_CheersTheColonists_OnlyWhileItStandsThere()
        {
            GameSession s = Quiet(7103);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsFalse(Cheered(c, "seating"));
            // In the crate it is only something stored: nobody sits on it there.
            Assert.IsTrue(crate.Storage.TryAdd("armchair", 1));
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsFalse(Cheered(c, "seating"), "an armchair in a crate is no seat");
            crate.Storage.ClearAll();
            Assert.IsTrue(bag.TryAdd("armchair", 1));
            Assert.IsTrue(bag.TryAdd("round_table", 1));
            Assert.IsTrue(bag.TryAdd("potted_fern", 1));
            Vec3 at = crate.Position + new Vec3(0f, 0f, 4f);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "armchair"), at, 0f, new PlacementProbe(), out Structure seat).Ok);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "round_table"), at + new Vec3(1.5f, 0f, 0f), 0f, new PlacementProbe(), out _).Ok);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "potted_fern"), at + new Vec3(-1.5f, 0f, 0f), 0f, new PlacementProbe(), out _).Ok);
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            foreach (string kind in new[] { "seating", "tables", "plants" })
                Assert.IsTrue(Cheered(c, kind), $"'{ComfortStats.KindOf(kind).Reason}' among {string.Join(", ", c.MoraleReasons.Select(m => m.Reason))}");
            Assert.IsTrue(s.Construction.PackUp(seat, bag).Ok);
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsFalse(Cheered(c, "seating"), "the armchair was taken away");
            Assert.IsTrue(Cheered(c, "tables"));
        }

        [Test]
        public void FurnitureFarFromTheSettlement_CheersNobody_AndEachKindCountsOnce()
        {
            GameSession s = Quiet(7104);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Assert.IsTrue(bag.TryAdd("kitchen_chair", 1));
            Vec3 far = crate.Position + new Vec3(FurnitureRules.Reach + 10f, 0f, 0f);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "kitchen_chair"), far, 0f, new PlacementProbe(), out Structure lone).Ok);
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsFalse(Cheered(c, "seating"), "a chair out in the fields is not at the settlement");
            Assert.IsTrue(s.Construction.PackUp(lone, bag).Ok);
            Assert.IsTrue(bag.TryAdd("wooden_chair", 1));
            for (int i = 0; i < 2; i++)
            {
                string id = i == 0 ? "kitchen_chair" : "wooden_chair";
                Assert.IsTrue(s.PlaceFromItem(Slot(s, id), crate.Position + new Vec3(i * 1.2f, 0f, 3f), 0f, new PlacementProbe(), out _).Ok, id);
            }
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            float points = c.MoraleReasons.Where(m => m.Reason == ComfortStats.KindOf("seating").Reason).Sum(m => m.Points);
            Assert.AreEqual(ComfortStats.KindOf("seating").Points, points, 0.01f, "two chairs are one kind of comfort");
        }

        [Test]
        public void APainting_HangsOnlyOnAWall_AtTheHeightItWasHung_AndComesDownWhole()
        {
            GameSession s = Quiet(7106);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Assert.IsTrue(bag.TryAdd("landscape_painting", 1));
            Vec3 at = s.Player.Position + new Vec3(2f, 1.3f, 0f);
            OpResult nowhere = s.PlaceFromItem(Slot(s, "landscape_painting"), at, 90f, new PlacementProbe(), out _);
            Assert.IsFalse(nowhere.Ok, "there is nothing to hang it on");
            StringAssert.Contains("hangs on a wall", nowhere.Message);
            Assert.AreEqual(1, bag.Count("landscape_painting"), "a refused painting stays in the backpack");
            // On a wall the ground under it does not matter: it hangs, it does not stand.
            var wall = new PlacementProbe { OnWall = true, HasGround = false, SlopeDegrees = 60f };
            OpResult hung = s.PlaceFromItem(Slot(s, "landscape_painting"), at, 90f, wall, out Structure p);
            Assert.IsTrue(hung.Ok, hung.Message);
            StringAssert.StartsWith("Hung", hung.Message);
            Assert.AreEqual(FurnitureRules.Hung, p.DefId);
            Assert.AreEqual("landscape_painting", p.SourceItem);
            Assert.AreEqual(at.Y, p.Position.Y, 1e-4f, "it stays at the height it was hung");
            Assert.AreEqual(0, bag.Count("landscape_painting"));
            OpResult down = s.Construction.PackUp(p, bag);
            Assert.IsTrue(down.Ok, down.Message);
            StringAssert.StartsWith("Took down", down.Message);
            Assert.AreEqual(1, bag.Count("landscape_painting"));
            // A chair is not hung: aiming at a wall does not make it one.
            Assert.IsTrue(bag.TryAdd("wooden_chair", 1));
            OpResult chairSet = s.PlaceFromItem(Slot(s, "wooden_chair"), s.Player.Position + new Vec3(2f, 0f, 0f), 0f, new PlacementProbe { OnWall = true }, out Structure chair);
            Assert.IsTrue(chairSet.Ok, chairSet.Message);
            Assert.AreEqual(FurnitureRules.Placed, chair.DefId);
        }

        [Test]
        public void PicturesAndAMirrorHungAtTheSettlement_CheerTheColonists()
        {
            GameSession s = Quiet(7107);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsFalse(Cheered(c, "pictures"));
            Assert.IsTrue(bag.TryAdd("seascape_painting", 1));
            Assert.IsTrue(bag.TryAdd("wall_mirror", 1));
            var wall = new PlacementProbe { OnWall = true };
            Vec3 at = crate.Position + new Vec3(0f, 1.4f, 3f);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "seascape_painting"), at, 180f, wall, out Structure painting).Ok);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "wall_mirror"), at + new Vec3(1.4f, 0f, 0f), 180f, wall, out _).Ok);
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsTrue(Cheered(c, "pictures"), string.Join(", ", c.MoraleReasons.Select(m => m.Reason)));
            Assert.IsTrue(Cheered(c, "decor"), "a mirror is a decoration");
            Assert.IsTrue(s.Construction.PackUp(painting, bag).Ok);
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsFalse(Cheered(c, "pictures"), "the picture was taken down");
        }

        [Test]
        public void ASkullIsMountedAtTheWorkbench_FromTheSkullItself()
        {
            GameSession s = Quiet(7108);
            RecipeDefinition mount = s.Content.Recipes.Values.FirstOrDefault(r => r.Outputs.Any(o => o.ItemId == "mounted_cow_skull"));
            Assert.IsNotNull(mount, "a cow skull is mounted on a shield");
            Assert.IsTrue(mount.Inputs.Any(i => i.ItemId == "cow_skull"), "from the cow skull");
            Assert.IsFalse(s.Content.Recipes.Values.Any(r => r.Inputs.Any(i => i.ItemId == "mounted_cow_skull")), "a mounted trophy is not broken up for bone");
        }

        private static GameSession RoundTrip(GameSession s)
        {
            string text = SaveSerializer.Serialize(s.World, "furniture", 0);
            WorldState w = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            return new GameSession(TestSupport.Content, w);
        }

        [Test]
        public void AChestOfDrawersSetDown_KeepsTheSettlementsGoods_AndComesUpOnlyEmptyAndUnlocked()
        {
            GameSession s = Quiet(7113);
            Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            ItemDefinition def = s.Content.Items.Get("birch_drawers");
            Assert.AreEqual(FurnitureRules.PlacedStorage, def.Deploys);
            Assert.IsTrue(bag.TryAdd("birch_drawers", 1));
            Vec3 at = crate.Position + new Vec3(0f, 0f, 3f);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "birch_drawers"), at, 0f, new PlacementProbe(), out Structure chest).Ok);
            Assert.AreEqual(FurnitureRules.PlacedStorage, chest.DefId);
            Assert.IsNotNull(chest.Storage, "set down, it holds things");
            Assert.AreEqual(def.Furniture.Slots, chest.Storage.SlotCount);
            Assert.AreEqual("Birch Chest of Drawers", chest.Storage.Label);
            Assert.IsFalse(chest.IsGear, "it is the settlement's storage, not the survivor's gear");
            Assert.IsTrue(s.SetStorageAccepts(chest.Id, ItemCategory.FoodMedicine, false).Ok, "it can be designated like a crate");

            // What is put in it stays, through a save, and it will not come up while it holds anything.
            Assert.IsTrue(bag.TryAdd("planks", 6));
            Assert.IsTrue(InventoryTransfers.TryTransfer(bag, chest.Storage, "planks", 6).Ok);
            OpResult full = s.Construction.PackUp(chest, bag);
            Assert.IsFalse(full.Ok);
            StringAssert.Contains("Empty the", full.Message);
            Assert.AreEqual(6, chest.Storage.Count("planks"));
            s = RoundTrip(s);
            chest = s.World.Structures[chest.Id];
            bag = s.Player.Inventory;
            Assert.AreEqual(def.Furniture.Slots, chest.Storage.SlotCount);
            Assert.AreEqual(6, chest.Storage.Count("planks"));
            Assert.AreEqual("Birch Chest of Drawers", chest.Storage.Label);

            // Emptied, a padlock fits it like a crate's and holds it down until it is taken off.
            Assert.IsTrue(InventoryTransfers.TryTransfer(chest.Storage, bag, "planks", 6).Ok);
            s.Player.Position = chest.Position + new Vec3(0f, 0f, 1f);
            Assert.IsTrue(bag.TryAdd("combination_padlock", 1));
            OpResult fit = s.FitPadlock(chest.Id, Slot(s, "combination_padlock"));
            Assert.IsTrue(fit.Ok, fit.Message);
            OpResult locked = s.Construction.PackUp(chest, bag);
            Assert.IsFalse(locked.Ok);
            StringAssert.Contains("padlock", locked.Message);
            s.Player.NextActionTime = 0;
            Assert.IsTrue(s.SetPadlock(chest.Id, false).Ok);
            s.Player.NextActionTime = 0;
            OpResult off = s.TakeOffPadlock(chest.Id);
            Assert.IsTrue(off.Ok, off.Message);
            OpResult packed = s.Construction.PackUp(chest, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("birch_drawers"));
            Assert.IsFalse(s.World.Structures.ContainsKey(chest.Id));
        }

        /// <summary>The freshness of the first stack of <paramref name="id"/> in <paramref name="inv"/>.</summary>
        private static Freshness FreshnessIn(GameSession s, Inventory inv, string id, out double age)
        {
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.ItemId != id) continue;
                age = FoodRules.AgeHours(st.State, s.World.Clock.GameHours);
                return FoodRules.FreshnessOf(s.Content.Items.Get(id), st.State, s.World.Clock.GameHours);
            }
            age = -1.0;
            return Freshness.Keeps;
        }

        /// <summary>Lets <paramref name="hours"/> game hours go by in two-hour steps, the world ticking a second after each.</summary>
        private static void Hours(GameSession s, double hours)
        {
            for (double h = 0; h < hours; h += 2.0)
            {
                s.World.Clock.Advance(s.World.Clock.SecondsPerGameHour * 2.0);
                TestSupport.Run(s, 1.0, 0.25);
            }
        }

        [Test]
        public void AFridgeAndAFreezerOnTheGenerator_KeepTheBreadThatGoesStaleInACrate_OnlyWhileTheyHavePower()
        {
            GameSession s = Quiet(7127);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Vec3 p = s.Player.Position;
            Structure crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            Structure gen = TestSupport.Build(s.World, "generator", crate.Position + new Vec3(0f, 0f, 4f));
            ItemDefinition fridgeDef = s.Content.Items.Get("kitchen_fridge"), freezerDef = s.Content.Items.Get("chest_freezer");
            Assert.AreEqual(FurnitureRules.PlacedFridge, fridgeDef.Deploys);
            Assert.AreEqual(FurnitureRules.PlacedFreezer, freezerDef.Deploys);
            StringAssert.Contains("spoils at a quarter of the pace", FurnitureRules.Describe(fridgeDef.Furniture));
            StringAssert.Contains("does not spoil", FurnitureRules.Describe(freezerDef.Furniture));
            // Each is carried over and set down in turn: they are too heavy to carry together.
            Assert.IsTrue(bag.TryAdd("kitchen_fridge", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "kitchen_fridge"), gen.Position + new Vec3(3f, 0f, 0f), 0f, new PlacementProbe(), out Structure fridge).Ok);
            Assert.IsTrue(bag.TryAdd("chest_freezer", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "chest_freezer"), gen.Position + new Vec3(-3f, 0f, 0f), 0f, new PlacementProbe(), out Structure freezer).Ok);
            Assert.AreEqual(FurnitureRules.PlacedFridge, fridge.DefId);
            Assert.AreEqual(FurnitureRules.PlacedFreezer, freezer.DefId);
            Assert.AreEqual(fridgeDef.Furniture.Slots, fridge.Storage.SlotCount);
            Assert.AreEqual("Kitchen Fridge", fridge.Storage.Label);
            Assert.IsFalse(fridge.IsGear, "it is the settlement's storage");
            Assert.IsTrue(s.World.HasPowerLink(fridge.Id, gen.Id) && s.World.HasPowerLink(freezer.Id, gen.Id), "set down within a cable's reach, both are wired to the generator");

            // Without fuel in the generator neither is cold.
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsFalse(ColdStorage.IsCold(s.Content, fridge));
            StringAssert.Contains("No power", fridge.Power.Reason);

            // Fuelled, both run day and night, drawing their watts.
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(ColdStorage.IsCold(s.Content, fridge), fridge.Power.Reason);
            Assert.IsTrue(ColdStorage.IsCold(s.Content, freezer), freezer.Power.Reason);
            Assert.AreEqual(s.Content.Building(FurnitureRules.PlacedFridge).Cooler.PowerWatts, fridge.Power.DemandWatts, 1e-3);
            Assert.AreEqual(s.Content.Building(FurnitureRules.PlacedFreezer).Cooler.PowerWatts, freezer.Power.DemandWatts, 1e-3);

            // Fresh bread in each, and in the crate: a hundred hours on, the crate's is stale, the fridge's has aged a quarter
            // as much and is fresh, and the freezer's has not aged at all.
            Assert.IsTrue(crate.Storage.TryAdd("bread", 2));
            Assert.IsTrue(fridge.Storage.TryAdd("bread", 2));
            Assert.IsTrue(freezer.Storage.TryAdd("bread", 2));
            Hours(s, 100.0);
            Assert.IsTrue(ColdStorage.IsCold(s.Content, fridge), fridge.Power.Reason);
            Assert.AreEqual(Freshness.Stale, FreshnessIn(s, crate.Storage, "bread", out double crateAge));
            Assert.AreEqual(Freshness.Fresh, FreshnessIn(s, fridge.Storage, "bread", out double fridgeAge));
            Assert.AreEqual(Freshness.Fresh, FreshnessIn(s, freezer.Storage, "bread", out double freezerAge));
            Assert.AreEqual(crateAge * 0.25, fridgeAge, 2.0, "a fridge takes three quarters of each hour off");
            Assert.Less(freezerAge, 1.0, "a freezer stops it ageing");

            // A save keeps the bread's age and the stores on the grid.
            s = RoundTrip(s);
            fridge = s.World.Structures[fridge.Id];
            freezer = s.World.Structures[freezer.Id];
            gen = s.World.Structures[gen.Id];
            bag = s.Player.Inventory;
            FreshnessIn(s, fridge.Storage, "bread", out double loadedAge);
            Assert.AreEqual(fridgeAge, loadedAge, 1e-6);
            Assert.IsTrue(s.World.HasPowerLink(fridge.Id, gen.Id));

            // With the generator emptied they are cupboards: in another hundred hours the freezer's bread goes stale too.
            gen.Generator.Fuel.ClearAll();
            gen.Generator.BufferJoules = 0;
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsFalse(ColdStorage.IsCold(s.Content, freezer));
            Hours(s, 100.0);
            Assert.AreEqual(Freshness.Stale, FreshnessIn(s, freezer.Storage, "bread", out _));

            // It will not come up with food in it; emptied, it is packed up with its cable.
            OpResult full = s.Construction.PackUp(fridge, bag);
            Assert.IsFalse(full.Ok);
            StringAssert.Contains("Empty the", full.Message);
            fridge.Storage.ClearAll();
            OpResult packed = s.Construction.PackUp(fridge, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("kitchen_fridge"));
            Assert.IsFalse(s.World.PowerLinks.Any(l => l.Involves(fridge.Id)));
        }

        [Test]
        public void AFridgeTooHeavyToCarry_IsCaughtByTheCatalogueValidator()
        {
            // The validator looks at what every item is for, not only seeds' (it once ran these checks for seeds alone).
            ItemDefinition fridge = TestSupport.Content.Items.Get("kitchen_fridge");
            float weight = fridge.Weight;
            try
            {
                fridge.Weight = PlayerState.CarryMaxKg + 10f;
                List<string> errors = ContentValidator.Validate(TestSupport.Content);
                Assert.IsTrue(errors.Any(e => e.StartsWith("Item kitchen_fridge:") && e.Contains("weighs at most")), string.Join("\n", errors));
            }
            finally
            {
                fridge.Weight = weight;
            }
            Assert.IsEmpty(ContentValidator.Validate(TestSupport.Content));
        }

        [Test]
        public void Colonists_PutTheFoodThatSpoilsInAColdFridge_AndLeaveTheRestWhereItIs()
        {
            GameSession s = Quiet(7129);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Structure gen = TestSupport.Build(s.World, "generator", crate.Position + new Vec3(0f, 0f, 4f));
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            Assert.IsTrue(bag.TryAdd("larder_fridge", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "larder_fridge"), gen.Position + new Vec3(3f, 0f, 0f), 0f, new PlacementProbe(), out Structure fridge).Ok);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(ColdStorage.IsCold(s.Content, fridge), fridge.Power.Reason);

            // Bread and planks left in the crate: the bread is carried to the cold fridge, the planks stay where they are.
            Assert.IsTrue(crate.Storage.TryAdd("bread", 3));
            Assert.IsTrue(crate.Storage.TryAdd("planks", 4));
            TestSupport.Run(s, 120, 0.1);
            Assert.AreEqual(3, fridge.Storage.Count("bread"), $"the colonist put the bread in the fridge ({c.Status})");
            Assert.AreEqual(4, crate.Storage.Count("planks"));
            Assert.AreEqual(0, fridge.Storage.Count("planks"));
        }

        [Test]
        public void AWallCabinet_HangsOnAWall_AndHoldsWhatItSays()
        {
            GameSession s = Quiet(7117);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            ItemDefinition def = s.Content.Items.Get("wall_cabinet");
            Assert.AreEqual(FurnitureRules.HungStorage, def.Deploys);
            Assert.IsTrue(bag.TryAdd("wall_cabinet", 1));
            Vec3 at = s.Player.Position + new Vec3(2f, 1.4f, 0f);
            Assert.IsFalse(s.PlaceFromItem(Slot(s, "wall_cabinet"), at, 0f, new PlacementProbe(), out _).Ok, "not on thin air");
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "wall_cabinet"), at, 0f, new PlacementProbe { OnWall = true }, out Structure cab).Ok);
            Assert.AreEqual(FurnitureRules.HungStorage, cab.DefId);
            Assert.AreEqual(def.Furniture.Slots, cab.Storage.SlotCount);
            Assert.IsFalse(FurnitureRules.Solid(def.Furniture));
            StringAssert.Contains($"holds {def.Furniture.Slots} stacks", FurnitureRules.Describe(def.Furniture));
            OpResult down = s.Construction.PackUp(cab, bag);
            Assert.IsTrue(down.Ok, down.Message);
            StringAssert.StartsWith("Took down", down.Message);
        }

        [Test]
        public void AFloorLampSetDownByTheGenerator_LightsAtNightOnItsPower_AndCheersTheSettlement()
        {
            GameSession s = Quiet(7121);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            ItemDefinition def = s.Content.Items.Get("floor_lamp");
            Assert.AreEqual(FurnitureRules.PlacedLamp, def.Deploys);
            BuildingDefinition b = s.Content.Building(def.Deploys);
            Assert.IsNotNull(b.Light, "a lamp set down is a light on the grid");
            Structure gen = TestSupport.Build(s.World, "generator", crate.Position + new Vec3(0f, 0f, 4f));
            Assert.IsTrue(bag.TryAdd("floor_lamp", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "floor_lamp"), gen.Position + new Vec3(3f, 0f, 0f), 0f, new PlacementProbe(), out Structure lamp).Ok);
            Assert.AreEqual(FurnitureRules.PlacedLamp, lamp.DefId);
            Assert.IsTrue(s.World.HasPowerLink(lamp.Id, gen.Id), "set down within a cable's reach, it is wired to the generator");

            // By day it is off; at night, with no fuel in the generator, it is dark and cheers nobody.
            while (s.World.Clock.IsNight) s.World.Clock.Advance(60);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(lamp.Power.Powered);
            StringAssert.Contains("daylight", lamp.Power.Reason);
            while (!s.World.Clock.IsNight) s.World.Clock.Advance(60);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(lamp.Power.Powered, "no fuel, no light");
            Assert.IsFalse(Cheered(c, "lamps"), "lamplight needs power");

            // Fuelled, the generator lights it: it draws its watts, and the colonist has lamplight in the evening.
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(lamp.Power.Powered, lamp.Power.Reason);
            Assert.AreEqual(b.Light.PowerWatts, lamp.Power.DemandWatts, 1e-3);
            Assert.IsTrue(Cheered(c, "lamps"));

            // Switched off it goes dark; a save keeps it on the grid; packed up, its cable comes away with it.
            Assert.IsTrue(s.ToggleEnabled(lamp.Id).Ok);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsFalse(lamp.Power.Powered);
            StringAssert.Contains("Switched off", lamp.Power.Reason);
            Assert.IsTrue(s.ToggleEnabled(lamp.Id).Ok);
            s = RoundTrip(s);
            lamp = s.World.Structures[lamp.Id];
            bag = s.Player.Inventory;
            Assert.IsTrue(s.World.HasPowerLink(lamp.Id, gen.Id));
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(lamp.Power.Powered, lamp.Power.Reason);
            OpResult packed = s.Construction.PackUp(lamp, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("floor_lamp"));
            Assert.IsFalse(s.World.PowerLinks.Any(l => l.Involves(lamp.Id)), "its cable comes away with it");
        }

        [Test]
        public void ALampPost_CarriesTheCableFurtherThanAFloorLampReaches()
        {
            GameSession s = Quiet(7123);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Structure gen = TestSupport.Build(s.World, "generator", s.Player.Position + new Vec3(6f, 0f, 0f));
            foreach (ItemDefinition d in s.Content.Items.All)
            {
                if (d.Furniture?.Kind != FurnitureRules.Lamp) continue;
                BuildingDefinition b = s.Content.Building(d.Deploys);
                Assert.IsNotNull(b?.Light, $"{d.Id} is a light set down");
                Assert.IsTrue(b.FromItem && FurnitureRules.IsLamp(b.Id), d.Id);
            }
            float small = s.Content.Building(FurnitureRules.PlacedLamp).Light.PowerWatts;
            Assert.Less(small, s.Content.Building(FurnitureRules.PlacedPostLamp).Light.PowerWatts);
            Assert.Less(s.Content.Building(FurnitureRules.PlacedPostLamp).Light.PowerWatts, s.Content.Building(FurnitureRules.PlacedWorkLight).Light.PowerWatts);

            // 7 m from the generator (whose cable reaches 6 m) a floor lamp is out of reach; a lantern post, which carries the cable 8 m, is not.
            Vec3 at = gen.Position + new Vec3(0f, 0f, 7f);
            Assert.IsTrue(bag.TryAdd("floor_lamp", 1) && bag.TryAdd("lantern_post", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "floor_lamp"), at, 0f, new PlacementProbe(), out Structure floor).Ok);
            Assert.IsFalse(s.World.PowerLinks.Any(l => l.Involves(floor.Id)), "too far for its cable");
            Assert.IsTrue(s.Construction.PackUp(floor, bag).Ok);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "lantern_post"), at, 0f, new PlacementProbe(), out Structure post).Ok);
            Assert.AreEqual(FurnitureRules.PlacedPostLamp, post.DefId);
            Assert.IsTrue(s.World.HasPowerLink(post.Id, gen.Id), "the post reaches the generator");

            // And the floor lamp set down 7.5 m beyond the post is wired to the post.
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "floor_lamp"), post.Position + new Vec3(0f, 0f, 7.5f), 0f, new PlacementProbe(), out Structure beyond).Ok);
            Assert.IsTrue(s.World.HasPowerLink(beyond.Id, post.Id), "the floor lamp beyond is wired to the post");
            Assert.IsNotNull(s.Content.Building(FurnitureRules.PlacedWorkLight));
        }

        [Test]
        public void AHeadstoneAtTheSettlement_IsAPlaceToRememberTheDead_ButABinCheersNobody()
        {
            GameSession s = Quiet(7109);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Assert.IsTrue(bag.TryAdd("wheelie_bin", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "wheelie_bin"), crate.Position + new Vec3(0f, 0f, 3f), 0f, new PlacementProbe(), out Structure bin).Ok);
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            var before = c.MoraleReasons.Select(m => m.Reason).ToList();
            Assert.IsFalse(Cheered(c, "memorials"));
            Assert.IsFalse(Cheered(c, "decor"), "neither the crate nor the bin is a decoration");
            Assert.IsNull(FurnitureRules.ComfortOf(null));
            Assert.IsTrue(FurnitureRules.Solid(FurnitureRules.StatsOf(s.Content, bin)), "a wheelie bin is in the way");
            StringAssert.Contains("go around it", FurnitureRules.Describe(s.Content.Items.Get("wheelie_bin").Furniture));
            Assert.IsTrue(bag.TryAdd("arched_headstone", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "arched_headstone"), crate.Position + new Vec3(3f, 0f, 3f), 0f, new PlacementProbe(), out _).Ok);
            TestSupport.Run(s, ColonySystem.MoraleInterval * 1.5, 0.25);
            Assert.IsTrue(Cheered(c, "memorials"), string.Join(", ", c.MoraleReasons.Select(m => m.Reason)));
            CollectionAssert.AreEqual(new[] { ComfortStats.KindOf("memorials").Reason }, c.MoraleReasons.Select(m => m.Reason).Except(before).ToList(),
                "the headstone added a place to remember the dead, and the bin nothing");
        }

        [Test]
        public void FurnitureIsBuiltAtTheWorkbench_AndSmallPotsAreNotInTheWay()
        {
            GameSession s = Quiet(7105);
            bool built = false;
            foreach (RecipeDefinition r in s.Content.Recipes.Values)
                foreach (ItemAmount o in r.Outputs)
                    if (o.ItemId == "wooden_chair") built = true;
            Assert.IsTrue(built, "a wooden chair is made from planks and nails");
            Assert.IsFalse(FurnitureRules.Solid(s.Content.Items.Get("potted_cactus").Furniture), "a small pot is stepped round, not walked into");
            Assert.IsTrue(FurnitureRules.Solid(s.Content.Items.Get("long_table").Furniture));
            StringAssert.Contains("somewhere to sit", FurnitureRules.Describe(s.Content.Items.Get("armchair").Furniture));
        }

        [Test]
        public void AKitchenRangeOnTheGenerator_CooksWhatAFireCooks_OnlyWithPower_AndDrawsOnlyWhileTheSurvivorStandsAtIt()
        {
            GameSession s = Quiet(7131);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Vec3 p = s.Player.Position;
            Structure gen = TestSupport.Build(s.World, "generator", new Vec3(p.X + 8f, p.Y, p.Z));
            ItemDefinition def = s.Content.Items.Get("kitchen_range");
            Assert.AreEqual(FurnitureRules.PlacedCooker, def.Deploys);
            BuildingDefinition b = s.Content.Building(def.Deploys);
            Assert.AreEqual("campfire", b.CraftingStation, "a cooker cooks what a fire cooks");
            Assert.IsNotNull(b.Cooker);
            Assert.AreEqual(FurnitureRules.PlacedSmallCooker, s.Content.Items.Get("microwave_oven").Deploys);
            Assert.IsTrue(bag.TryAdd("kitchen_range", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "kitchen_range"), gen.Position + new Vec3(-3f, 0f, 0f), 0f, new PlacementProbe(), out Structure range).Ok);
            Assert.AreEqual(FurnitureRules.PlacedCooker, range.DefId);
            Assert.IsTrue(s.World.HasPowerLink(range.Id, gen.Id), "set down within a cable's reach, it is wired to the generator");
            Assert.IsTrue(bag.TryAdd("potato", 1));

            // The survivor stands at it, but the generator has no fuel: no power, and the potato will not bake.
            s.Player.Position = range.Position + new Vec3(0f, 0f, 1.5f);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsFalse(range.Power.Powered);
            StringAssert.Contains("No power", range.Power.Reason);
            CraftCheck cold = s.CheckRecipe("bake_potato");
            Assert.IsFalse(cold.CanCraft);
            Assert.IsTrue(cold.StationMissing, cold.Reason);

            // Fuelled, it draws its watts while the survivor stands at it, and the potato bakes.
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(range.Power.Powered, range.Power.Reason);
            Assert.AreEqual(b.Cooker.PowerWatts, range.Power.DemandWatts, 1e-3);
            CraftCheck hot = s.CheckRecipe("bake_potato");
            Assert.IsTrue(hot.CanCraft, hot.Reason);

            // Walked away from, it is idle and draws nothing.
            s.Player.Position = range.Position + new Vec3(0f, 0f, 20f);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsFalse(range.Power.Powered);
            Assert.AreEqual(0f, range.Power.DemandWatts, 1e-3);
            StringAssert.StartsWith("Idle", range.Power.Reason);

            // A save keeps it on the grid; packed up, its cable comes away with it.
            s = RoundTrip(s);
            range = s.World.Structures[range.Id];
            bag = s.Player.Inventory;
            Assert.IsTrue(s.World.HasPowerLink(range.Id, gen.Id));
            s.Player.Position = range.Position + new Vec3(0f, 0f, 1.5f);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(range.Power.Powered, range.Power.Reason);
            Assert.IsTrue(s.CheckRecipe("bake_potato").CanCraft);
            OpResult packed = s.Construction.PackUp(range, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("kitchen_range"));
            Assert.IsFalse(s.World.PowerLinks.Any(l => l.Involves(range.Id)), "its cable comes away with it");
        }

        [Test]
        public void ABrazierSetDown_IsFedAndLitLikeACampfire_WarmsAndCooks_AndComesUpOnlyOnceItIsOut()
        {
            GameSession s = Quiet(7133);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Vec3 p = s.Player.Position;
            ItemDefinition def = s.Content.Items.Get("fire_brazier");
            Assert.AreEqual(FurnitureRules.PlacedBrazier, def.Deploys);
            Assert.AreEqual(FurnitureRules.PlacedGrill, s.Content.Items.Get("kettle_grill").Deploys);
            Assert.AreEqual(FurnitureRules.PlacedWoodStove, s.Content.Items.Get("wood_stove").Deploys);
            BuildingDefinition b = s.Content.Building(def.Deploys);
            Assert.IsNotNull(b.Heater);
            Assert.AreEqual("campfire", b.CraftingStation);
            Assert.IsTrue(bag.TryAdd("fire_brazier", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "fire_brazier"), new Vec3(p.X + 2f, p.Y, p.Z), 0f, new PlacementProbe(), out Structure brazier).Ok);
            Assert.AreEqual(FurnitureRules.PlacedBrazier, brazier.DefId);
            Assert.IsFalse(brazier.Enabled, "a brazier is set down unlit");
            Assert.IsTrue(bag.TryAdd("potato", 1));
            Assert.IsFalse(s.CheckRecipe("bake_potato").CanCraft, "an unlit brazier cooks nothing");

            // Fed with logs and lit with matches, it burns, warms and cooks; it is named for itself.
            Assert.AreEqual("no_fuel", s.LightFire(brazier.Id).Code);
            Assert.IsTrue(brazier.Heater.Fuel.TryAdd("wood", 2));
            Assert.IsTrue(bag.TryAdd("matches", 1, -1, NewItems.StateOf(s.Content.Items.Get("matches"))));
            OpResult r = default;
            for (int i = 0; i < 10 && !brazier.Enabled; i++)
            {
                s.Player.NextActionTime = 0;
                r = s.LightFire(brazier.Id);
            }
            Assert.IsTrue(brazier.Enabled, r.Message);
            StringAssert.Contains("light the brazier", r.Message);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(brazier.Heater.Lit, brazier.Heater.Status);
            Assert.AreEqual(b.Heater.WarmthC, Climate.HeatAt(brazier, b, brazier.Position + new Vec3(1f, 0f, 0f)), 1e-3);
            CraftCheck bake = s.CheckRecipe("bake_potato");
            Assert.IsTrue(bake.CanCraft, bake.Reason);

            // Burning, it stays where it is; put out, it comes up whole with what fuel is left in it.
            OpResult hot = s.Construction.PackUp(brazier, bag);
            Assert.AreEqual("burning", hot.Code, hot.Message);
            Assert.IsTrue(s.ToggleEnabled(brazier.Id).Ok);
            int left = brazier.Heater.Fuel.Count("wood");
            Assert.Greater(left, 0);
            OpResult packed = s.Construction.PackUp(brazier, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("fire_brazier"));
            Assert.AreEqual(left, bag.Count("wood"), "the fuel left in it goes back in the backpack");
        }

        [Test]
        public void ACoffeeMakerAtTheSettlement_CheersItsPeople_OnlyWhileTheSettlementHasPower()
        {
            GameSession s = Quiet(7135);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            ItemDefinition def = s.Content.Items.Get("coffee_maker");
            Assert.AreEqual(FurnitureRules.Placed, def.Deploys);
            Assert.AreEqual("appliances", FurnitureRules.ComfortOf(def.Furniture));
            Assert.IsTrue(ComfortStats.KindOf("appliances").Powered);
            Structure gen = TestSupport.Build(s.World, "generator", crate.Position + new Vec3(0f, 0f, 6f));
            Assert.IsTrue(bag.TryAdd("coffee_maker", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "coffee_maker"), crate.Position + new Vec3(0f, 0f, 2f), 0f, new PlacementProbe(), out Structure maker).Ok);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(Cheered(c, "appliances"), "a coffee maker is no use without power");
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(Cheered(c, "appliances"), string.Join(", ", c.MoraleReasons.Select(m => m.Reason)));
            OpResult packed = s.Construction.PackUp(maker, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("coffee_maker"));
        }

        [Test]
        public void AWashroomAtTheSettlement_CheersItsPeople_OnlyWithRunningWater_AndAChemicalToiletWithout()
        {
            GameSession s = Quiet(7137);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Assert.AreEqual(ComfortStats.RunningWater, ComfortStats.KindOf("washroom").Needs);
            Assert.AreEqual(FurnitureRules.Hung, s.Content.Items.Get("cloakroom_basin").Deploys, "a wall basin hangs on the wall");
            foreach (string id in new[] { "porcelain_toilet", "kitchen_sink", "washer_dryer", "chemical_toilet" })
            {
                Assert.IsTrue(bag.TryAdd(id, 1), id);
                Vec3 at = crate.Position + new Vec3(-3f + 2f * System.Array.IndexOf(new[] { "porcelain_toilet", "kitchen_sink", "washer_dryer", "chemical_toilet" }, id), 0f, 3f);
                OpResult set = s.PlaceFromItem(Slot(s, id), at, 0f, new PlacementProbe(), out _);
                Assert.IsTrue(set.Ok, id + ": " + set.Message);
            }

            // No water and no power: only the chemical toilet, which needs neither, cheers.
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(Cheered(c, "latrine"), "a chemical toilet needs no water");
            Assert.IsFalse(Cheered(c, "washroom"));
            Assert.IsFalse(Cheered(c, "laundry"));

            // A fuelled generator gives power but no water: still no washroom.
            Structure gen = TestSupport.Build(s.World, "generator", crate.Position + new Vec3(0f, 0f, 8f));
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(Cheered(c, "washroom"), "power is not running water");

            // A water pump on the generator's grid by the settlement: running water, a washroom and a washing machine.
            Structure pump = TestSupport.Build(s.World, "water_pump", gen.Position + new Vec3(3f, 0f, 0f));
            if (!s.World.HasPowerLink(pump.Id, gen.Id)) Assert.IsTrue(s.ConnectPower(pump.Id, gen.Id).Ok);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(Cheered(c, "washroom"), string.Join(", ", c.MoraleReasons.Select(m => m.Reason)));
            Assert.IsTrue(Cheered(c, "laundry"));

            // The pump switched off, the taps run dry; the generator empty, so does the pump.
            Assert.IsTrue(s.ToggleEnabled(pump.Id).Ok);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(Cheered(c, "washroom"), "a pump switched off gives no water");
            Assert.IsTrue(s.ToggleEnabled(pump.Id).Ok);
            gen.Generator.Fuel.ClearAll();
            gen.Generator.BufferJoules = 0;
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(Cheered(c, "washroom"), "a pump without power gives no water");
            Assert.IsTrue(Cheered(c, "latrine"));
        }

        [Test]
        public void AnArcadeCabinetAtTheSettlement_CheersItsPeople_OnlyWithPower_AndAnAmplifier_OnlyWithAnInstrumentToPlay()
        {
            GameSession s = Quiet(7139);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Assert.AreEqual("instruments", ComfortStats.KindOf("stage").Needs);
            Assert.IsTrue(ComfortStats.KindOf("amusements").Powered);
            string[] pieces = { "arcade_cabinet", "guitar_amplifier", "film_projector", "multi_gym" };
            for (int i = 0; i < pieces.Length; i++)
            {
                Assert.IsTrue(bag.TryAdd(pieces[i], 1), pieces[i]);
                OpResult set = s.PlaceFromItem(Slot(s, pieces[i]), crate.Position + new Vec3(-4.5f + 3f * i, 0f, 3.5f), 0f, new PlacementProbe(), out _);
                Assert.IsTrue(set.Ok, pieces[i] + ": " + set.Message);
            }

            // No power: only the multi-gym, which needs none, cheers.
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(Cheered(c, "fitness"), "a multi-gym needs no power");
            Assert.IsFalse(Cheered(c, "amusements"));
            Assert.IsFalse(Cheered(c, "screens"));

            // A fuelled generator: the arcade and the projector cheer; the amplifier has nothing to play through it.
            Structure gen = TestSupport.Build(s.World, "generator", crate.Position + new Vec3(0f, 0f, 9f));
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(Cheered(c, "amusements"), string.Join(", ", c.MoraleReasons.Select(m => m.Reason)));
            Assert.IsTrue(Cheered(c, "screens"), "a projector is a screen to watch");
            Assert.IsFalse(Cheered(c, "stage"), "an amplifier with nothing to play through it");

            // A snare drum set down behind the crate: an instrument to play, and with the amplifier a stage.
            Assert.IsTrue(bag.TryAdd("snare_drum", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "snare_drum"), crate.Position + new Vec3(0f, 0f, -3.5f), 0f, new PlacementProbe(), out _).Ok);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(Cheered(c, "instruments"));
            Assert.IsTrue(Cheered(c, "stage"), string.Join(", ", c.MoraleReasons.Select(m => m.Reason)));

            // The generator empty, the arcade and the stage go dark; the drum and the gym still count.
            gen.Generator.Fuel.ClearAll();
            gen.Generator.BufferJoules = 0;
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(Cheered(c, "amusements"));
            Assert.IsFalse(Cheered(c, "stage"));
            Assert.IsTrue(Cheered(c, "instruments"));
            Assert.IsTrue(Cheered(c, "fitness"));
        }

        [Test]
        public void AMattressSetDown_IsAFreeBed_ARespawnPoint_AndAColonistSleepingInItCountsIt_AndAMicroscopeMakesASickbay()
        {
            GameSession s = Quiet(7141);
            ColonistState c = Settle(s, out Structure crate);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            const string rested = "a proper bed to sleep in";
            Assert.IsTrue(bag.TryAdd("single_mattress", 1));
            OpResult set = s.PlaceFromItem(Slot(s, "single_mattress"), crate.Position + new Vec3(0f, 0f, 4f), 0f, new PlacementProbe(), out Structure mattress);
            Assert.IsTrue(set.Ok, set.Message);
            Assert.AreEqual(FurnitureRules.PlacedBed, mattress.DefId);
            Assert.IsTrue(s.Content.Building(mattress.DefId).IsBed);
            Assert.AreEqual(mattress.Id, s.Colony.FreeBed()?.Id, "the colonist has the bedroll; the mattress is the free bed");

            // On the bedroll the colonist has a bed but no proper one; moved to the mattress, they count it.
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsFalse(c.MoraleReasons.Any(m => m.Reason == rested));
            EntityId bedroll = c.HomeBed;
            c.HomeBed = mattress.Id;
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(c.MoraleReasons.Any(m => m.Reason == rested && System.Math.Abs(m.Points - 2f) < 0.01f),
                string.Join(", ", c.MoraleReasons.Select(m => m.Reason)));

            // The survivor rests on it from close by: their respawn point.
            s.Player.Position = mattress.Position + new Vec3(1f, 0f, 0f);
            Assert.IsTrue(s.SetSpawnPoint(mattress.Id).Ok);
            Assert.AreEqual(mattress.Id, s.Player.SpawnStructureId);

            // A microscope set down by the crate makes a sickbay.
            Assert.IsTrue(bag.TryAdd("lab_microscope", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "lab_microscope"), crate.Position + new Vec3(-3f, 0f, 3f), 0f, new PlacementProbe(), out _).Ok);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.IsTrue(Cheered(c, "infirmary"));

            // Packed up, the mattress comes back whole; the colonist goes back to the bedroll.
            c.HomeBed = bedroll;
            OpResult packed = s.Construction.PackUp(mattress, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("single_mattress"));
            Assert.IsFalse(s.World.Structures.ContainsKey(mattress.Id));
        }

        [Test]
        public void AGrinderAndAKeyCutterOnTheGrid_SharpenAndCopyWithoutAStoneOrAFile_OnlyWithPower_AndAForgeSmeltsWithFuelAndPower()
        {
            GameSession s = Quiet(7143);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Vec3 p = s.Player.Position;
            Structure gen = TestSupport.Build(s.World, "generator", new Vec3(p.X + 8f, p.Y, p.Z));
            Assert.IsTrue(bag.TryAdd("bench_grinder", 1));
            Assert.IsTrue(bag.TryAdd("key_cutting_machine", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "bench_grinder"), gen.Position + new Vec3(-3f, 0f, 0f), 0f, new PlacementProbe(), out Structure grinder).Ok);
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "key_cutting_machine"), gen.Position + new Vec3(-3f, 0f, 1.5f), 0f, new PlacementProbe(), out Structure cutter).Ok);
            Assert.AreEqual(FurnitureRules.PlacedGrinder, grinder.DefId);
            Assert.AreEqual(FurnitureRules.PlacedKeyCutter, cutter.DefId);
            Assert.AreEqual(FurnitureRules.GrinderStation, s.Content.Building(grinder.DefId).CraftingStation);

            // A dull blade, a key and a blank, but no whetstone and no file; the generator has no fuel.
            ItemDefinition blade = s.Content.Items.All.Where(SharpenRules.IsEdged).OrderBy(d => d.Id, System.StringComparer.Ordinal).First();
            Assert.IsTrue(bag.TryAdd(blade.Id, 1, blade.MaxDurability / 4));
            Assert.IsTrue(bag.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, "shed 3")));
            Assert.IsTrue(bag.TryAdd("key_blank", 1));
            s.Player.Position = grinder.Position + new Vec3(0f, 0f, 1.2f);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsFalse(grinder.Power.Powered);
            OpResult dull = s.Sharpen(Slot(s, blade.Id));
            Assert.IsFalse(dull.Ok);
            StringAssert.Contains("bench grinder with power", dull.Message);
            StringAssert.Contains("key cutting machine with power", s.CopyKeyProblem(Slot(s, DoorRules.KeyItem)));
            Assert.IsFalse(s.CopyKey(Slot(s, DoorRules.KeyItem)).Ok);

            // Fuelled, both draw their watts while the survivor stands at them: the blade is sharpened and the key copied.
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsTrue(grinder.Power.Powered, grinder.Power.Reason);
            Assert.IsTrue(cutter.Power.Powered, cutter.Power.Reason);
            Assert.AreEqual(s.Content.Building(grinder.DefId).Cooker.PowerWatts, grinder.Power.DemandWatts, 1e-3);
            int before = bag.GetSlot(Slot(s, blade.Id)).Durability;
            OpResult sharp = s.Sharpen(Slot(s, blade.Id));
            Assert.IsTrue(sharp.Ok, sharp.Message);
            StringAssert.Contains("bench grinder", sharp.Message);
            Assert.Greater(bag.GetSlot(Slot(s, blade.Id)).Durability, before);
            s.Player.NextActionTime = 0;
            OpResult copy = s.CopyKey(Slot(s, DoorRules.KeyItem));
            Assert.IsTrue(copy.Ok, copy.Message);
            Assert.AreEqual(2, bag.Count(DoorRules.KeyItem));
            Assert.AreEqual(0, bag.Count("key_blank"));

            // Walked away from, they are idle and draw nothing.
            s.Player.Position = grinder.Position + new Vec3(0f, 0f, 20f);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.AreEqual(0f, grinder.Power.DemandWatts, 1e-3);
            Assert.AreEqual("Idle: it draws power only while someone works at it", grinder.Power.Reason);

            // The forge is a furnace on the grid: given a furnace recipe, its inputs and charcoal, it smelts only while its
            // blower has power.
            Assert.IsTrue(bag.TryAdd("blower_forge", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "blower_forge"), gen.Position + new Vec3(3f, 0f, 0f), 0f, new PlacementProbe(), out Structure forge).Ok);
            Assert.AreEqual(FurnitureRules.PlacedForge, forge.DefId);
            Assert.AreEqual("furnace", s.Content.Building(forge.DefId).Machine.Station);
            RecipeDefinition glass = s.Content.Recipe("glass_in_crucible");
            Assert.AreEqual("furnace", glass.Station);
            s.Player.Position = forge.Position + new Vec3(0f, 0f, 1.5f);
            Assert.IsTrue(s.SetMachineRecipe(forge.Id, glass.Id).Ok);
            foreach (ItemAmount a in glass.Inputs) Assert.IsTrue(forge.Machine.Input.TryAdd(a.ItemId, a.Quantity));
            Assert.IsTrue(forge.Machine.Fuel.TryAdd("charcoal", 2));
            gen.Generator.Fuel.ClearAll();
            gen.Generator.BufferJoules = 0;
            TestSupport.Run(s, glass.Duration + 5.0, 0.25);
            string made = glass.Outputs[0].ItemId;
            Assert.AreEqual(0, forge.Machine.Output.Count(made), "without power for its blower the forge smelts nothing");
            Assert.IsTrue(gen.Generator.Fuel.TryAdd("fuel_can", 2));
            TestSupport.Run(s, glass.Duration + 5.0, 0.25);
            Assert.AreEqual(1, forge.Machine.Output.Count(made), forge.Machine.StatusDetail);

            // Packed up one at a time (together they are more than can be carried), each comes back whole.
            forge.Machine.Output.ClearAll();
            forge.Machine.Fuel.ClearAll();
            foreach (Structure st in new[] { grinder, cutter, forge })
            {
                string id = st.SourceItem;
                Assert.IsTrue(s.Construction.PackUp(st, bag).Ok, id);
                Assert.AreEqual(1, bag.Count(id), id);
                bag.TryRemove(id, 1);
            }
        }

        [Test]
        public void ARaisedBedSetDown_GrowsACrop_ComesUpOnlyEmpty_AndSalvagedWindowsGiveGlass_AndBrokenGlassMelts()
        {
            GameSession s = Quiet(7151);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            Vec3 p = s.Player.Position;

            // Set down, the raised bed is a plot, no comfort.
            Assert.IsTrue(bag.TryAdd("raised_plant_bed", 1));
            Assert.IsTrue(s.PlaceFromItem(Slot(s, "raised_plant_bed"), p + new Vec3(2f, 0f, 0f), 0f, new PlacementProbe(), out Structure bed).Ok);
            Assert.AreEqual(FurnitureRules.PlacedPlanter, bed.DefId);
            Assert.IsNotNull(bed.Crop, "a raised bed is a plot");
            Assert.IsNotNull(s.Content.Building(bed.DefId).Farm);
            Assert.IsNull(FurnitureRules.ComfortOf(s.Content.Items.Get("raised_plant_bed").Furniture));

            // Planted and watered, it grows and will not come up; harvested, it is packed up whole.
            Assert.IsTrue(bag.TryAdd("seed_potato", 1));
            Assert.IsTrue(bag.TryAdd("water_bottle", 1));
            Assert.IsTrue(s.PlantCrop(bed.Id).Ok);
            Assert.IsTrue(s.WaterCrop(bed.Id).Ok);
            OpResult early = s.Construction.PackUp(bed, bag);
            Assert.IsFalse(early.Ok);
            StringAssert.Contains("harvest it first", early.Message);
            Assert.IsTrue(s.World.Structures.ContainsKey(bed.Id));
            s.Farming.Tick(60.0);
            Assert.Greater(bed.Crop.Growth, 0f, "watered, the crop grows");
            bed.Crop.Growth = 1f;
            Assert.IsTrue(s.HarvestCrop(bed.Id).Ok);
            Assert.Greater(bag.Count("potato"), 0);
            Assert.IsTrue(s.Construction.PackUp(bed, bag).Ok);
            Assert.AreEqual(1, bag.Count("raised_plant_bed"));

            // A salvaged window taken apart at a workbench gives its glass and its frame, with a screwdriver only.
            bag.ClearAll();
            TestSupport.Build(s.World, "workbench", p + new Vec3(-2f, 0f, 0f));
            Assert.IsTrue(bag.TryAdd("sash_window", 1));
            Assert.IsFalse(s.Craft("take_apart_sash_window").Ok, "no screwdriver");
            Assert.IsTrue(bag.TryAdd("screwdriver", 1));
            RecipeDefinition apart = s.Content.Recipe("take_apart_sash_window");
            OpResult craft = s.Craft(apart.Id);
            Assert.IsTrue(craft.Ok, craft.Message);
            TestSupport.Run(s, apart.Duration + 1.0, 0.25);
            Assert.AreEqual(1, bag.Count("glass_panel"));
            Assert.AreEqual(2, bag.Count("planks"));
            Assert.AreEqual(0, bag.Count("sash_window"));
            Assert.AreEqual(1, bag.Count("screwdriver"), "the screwdriver is kept");
            Assert.IsTrue(bag.TryAdd("sliding_window", 1));
            Assert.IsTrue(s.Craft("take_apart_sliding_window").Ok);
            TestSupport.Run(s, s.Content.Recipe("take_apart_sliding_window").Duration + 1.0, 0.25);
            Assert.AreEqual(3, bag.Count("glass_panel"), "a sliding window has two panes");

            // Broken glass melts down in a crucible at the furnace, as bottles do.
            Structure furnace = TestSupport.Build(s.World, "furnace", p + new Vec3(0f, 0f, 5f));
            RecipeDefinition shards = s.Content.Recipe("glass_from_shards");
            s.Player.Position = furnace.Position + new Vec3(0f, 0f, 1.5f);
            Assert.IsTrue(s.SetMachineRecipe(furnace.Id, shards.Id).Ok);
            foreach (ItemAmount a in shards.Inputs) Assert.IsTrue(furnace.Machine.Input.TryAdd(a.ItemId, a.Quantity));
            Assert.IsTrue(furnace.Machine.Fuel.TryAdd("charcoal", 2));
            TestSupport.Run(s, shards.Duration + 5.0, 0.25);
            Assert.AreEqual(1, furnace.Machine.Output.Count("ceramic_crucible_with_glass"), furnace.Machine.StatusDetail);
        }
    }
}
