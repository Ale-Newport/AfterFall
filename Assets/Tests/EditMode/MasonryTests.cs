using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Building with the workshop's materials: brick walls that outlast wooden ones, a glazed window, tiled and shingled
    /// roofs that shelter, a brick fireplace that warms a room and cooks, a quern that mills grain into flour (a mortar does
    /// it slowly by hand), sandbags that need no foundation, barbed wire that cuts the infected tearing at it, a clay pot
    /// that grows a plant indoors, and a folding barricade set up from the backpack.
    /// </summary>
    public sealed class MasonryTests
    {
        private static GameSession Session(int seed)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            foreach (ZombieState z in s.World.Zombies.Values.ToList()) s.World.Zombies.Remove(z.Id);
            s.Player.Inventory.ClearAll();
            s.Weather.ForceFront(WeatherKind.Clear, 48, true);
            s.World.Tech.Unlocked.Add("agriculture");
            return s;
        }

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        [Test]
        public void BrickWalls_TakeMoreThanTwiceTheBlowsOfWood_AndStandOnlyOnAFoundation()
        {
            var db = TestSupport.Content;
            BuildingDefinition brick = db.Building("brick_wall"), wood = db.Building("wall"), glazed = db.Building("glazed_window_wall");
            Assert.Greater(brick.MaxHealth, wood.MaxHealth * 2f);
            Assert.AreEqual(SnapMode.Wall, brick.Snap);
            Assert.IsTrue(brick.IsDefensive && glazed.IsDefensive);
            Assert.AreEqual(wood.SizeX, brick.SizeX, "a brick wall fits the same 3 m foundation edge");
            CollectionAssert.Contains(brick.Cost.Select(c => c.ItemId).ToList(), "clay_brick");
            CollectionAssert.Contains(glazed.Cost.Select(c => c.ItemId).ToList(), "glass_panel");

            GameSession s = Session(9101);
            PlacementResult loose = PlacementRules.Evaluate(brick, new PlacementProbe(), s.World.Tech, s.Tech, s.Player.Inventory);
            Assert.IsFalse(loose.Valid);
            StringAssert.Contains("foundation", string.Join(" ", loose.Reasons));
            Assert.IsTrue(PlacementRules.Evaluate(brick, new PlacementProbe { OnSupport = true }, s.World.Tech, s.Tech, s.Player.Inventory).Valid);

            // The same blows: the wooden wall falls, the brick one still stands.
            Structure w = TestSupport.Build(s.World, "wall", s.Player.Position + new Vec3(4f, 0f, 0f));
            Structure b = TestSupport.Build(s.World, "brick_wall", s.Player.Position + new Vec3(-4f, 0f, 0f));
            for (int i = 0; i < 20; i++)
            {
                s.Construction.Damage(w, 18f, "the infected");
                s.Construction.Damage(b, 18f, "the infected");
            }
            Assert.IsFalse(s.World.Structures.ContainsKey(w.Id), "twenty blows bring the wooden wall down");
            Assert.IsTrue(s.World.Structures.ContainsKey(b.Id), "the brick wall still stands");
        }

        [Test]
        public void TiledAndShingledRoofs_KeepTheRainOff_WhatIsUnderThem()
        {
            GameSession s = Session(9102);
            foreach (string roof in new[] { "tiled_roof", "shingled_roof" })
            {
                BuildingDefinition def = s.Content.Building(roof);
                Assert.AreEqual(SnapMode.Roof, def.Snap);
                Assert.IsTrue(def.ProvidesSupport);
                Vec3 at = s.Player.Position + new Vec3(roof == "tiled_roof" ? 10f : -10f, 0f, 10f);
                Assert.IsFalse(Climate.IsSheltered(s.World, s.Content, at + new Vec3(0f, 0.5f, 0f)));
                TestSupport.Build(s.World, roof, at + new Vec3(0f, 3f, 0f));
                Assert.IsTrue(Climate.IsSheltered(s.World, s.Content, at + new Vec3(0f, 0.5f, 0f)), roof);
            }
        }

        [Test]
        public void ABrickFireplace_WarmsFurtherThanACampfire_BurnsSlower_AndCooks()
        {
            GameSession s = Session(9103);
            Vec3 p = s.Player.Position;
            Structure hearth = TestSupport.Build(s.World, "fireplace", p + new Vec3(2f, 0f, 0f));
            Structure camp = TestSupport.Build(s.World, "campfire", p + new Vec3(40f, 0f, 0f));
            foreach (Structure f in new[] { hearth, camp })
            {
                f.Enabled = false;
                f.Heater.Fuel.TryAdd("wood", 2);
            }
            Assert.IsFalse(s.StationsInRange().Contains("campfire"), "a cold hearth cooks nothing");

            s.Player.Inventory.TryAdd("lighter", 1);
            OpResult r = default;
            for (int i = 0; i < 10 && !hearth.Enabled; i++)
            {
                s.Player.NextActionTime = 0;
                r = s.LightFire(hearth.Id);
            }
            Assert.IsTrue(hearth.Enabled, r.Message);
            camp.Enabled = true;
            TestSupport.Run(s, 2, 0.25);
            Assert.IsTrue(hearth.Heater.Lit && camp.Heater.Lit);
            Assert.IsTrue(s.StationsInRange().Contains("campfire"), "a burning hearth is a cooking fire");

            BuildingDefinition hd = s.Content.Building("fireplace"), cd = s.Content.Building("campfire");
            Assert.Greater(Climate.HeatAt(hearth, hd, hearth.Position + new Vec3(5.5f, 0f, 0f)), 5f, "warm at the far side of a room");
            Assert.AreEqual(0f, Climate.HeatAt(camp, cd, camp.Position + new Vec3(5.5f, 0f, 0f)), "a campfire does not reach that far");
            Assert.Greater(s.Heaters.FuelSecondsLeft(hearth.Heater, hd.Heater), s.Heaters.FuelSecondsLeft(camp.Heater, cd.Heater) * 1.2f, "the same logs last longer in the hearth");
        }

        [Test]
        public void AQuern_MillsGrainIntoFlour_AndAMortarDoesItSlowlyByHand()
        {
            GameSession s = Session(9104);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("wheat_sheaf", 10));
            CraftCheck far = s.CheckRecipe("mill_flour_wheat");
            Assert.IsTrue(far.StationMissing, "no quern, no milling");
            StringAssert.Contains("Quern", CraftingRules.StationName("quern"));

            TestSupport.Build(s.World, "quern", s.Player.Position + new Vec3(1.5f, 0f, 0f));
            RecipeDefinition mill = s.Content.Recipe("mill_flour_wheat");
            OpResult q = s.Craft(mill.Id);
            Assert.IsTrue(q.Ok, q.Message);
            TestSupport.Run(s, mill.Duration + 0.5);
            Assert.AreEqual(1, bag.Count("flour"));
            Assert.AreEqual(0, bag.Count("wheat_sheaf"));

            Assert.IsTrue(bag.TryAdd("corn", 4));
            RecipeDefinition corn = s.Content.Recipe("mill_cornflour");
            Assert.IsTrue(s.Craft(corn.Id).Ok);
            TestSupport.Run(s, corn.Duration + 0.5);
            Assert.AreEqual(1, bag.Count("cornflour"));

            // By hand: a mortar and pestle, more grain and four times as long.
            RecipeDefinition hand = s.Content.Recipe("grind_flour_wheat");
            Assert.IsEmpty(hand.Station ?? "");
            Assert.Greater(hand.Duration, mill.Duration * 3f);
            Assert.IsTrue(bag.TryAdd("wheat_sheaf", 12));
            CraftCheck bare = s.CheckRecipe(hand.Id);
            CollectionAssert.Contains(bare.MissingTools, "grind");
            Assert.IsTrue(bag.TryAdd("mortar_pestle", 1));
            Assert.IsTrue(s.Craft(hand.Id).Ok);
            TestSupport.Run(s, hand.Duration + 0.5);
            Assert.AreEqual(2, bag.Count("flour"));
        }

        [Test]
        public void ASandbagWall_NeedsNoFoundation_AndStandsInTheInfectedsWay()
        {
            GameSession s = Session(9105);
            BuildingDefinition def = s.Content.Building("sandbag_wall");
            Assert.IsFalse(def.RequiresSupport);
            Assert.IsTrue(PlacementRules.Evaluate(def, new PlacementProbe(), s.World.Tech, s.Tech, s.Player.Inventory).Valid);
            Assert.Greater(def.MaxHealth, s.Content.Building("barricade").MaxHealth);
            Structure wall = TestSupport.Build(s.World, "sandbag_wall", s.Player.Position + new Vec3(1f, 0f, 0f));
            Assert.AreEqual(wall.Id, s.Zombies.NearestBlocker(s.Player.Position, 3f).Id, "the infected batter it like any barricade");
        }

        [Test]
        public void BarbedWire_CutsTheInfectedTearingAtIt_UntilItFalls()
        {
            GameSession s = Session(9106);
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.2); // midday
            Vec3 p = s.Player.Position;
            Structure fence = TestSupport.Build(s.World, "barbed_wire_fence", new Vec3(p.X + 4f, p.Y, p.Z));
            fence.Yaw = 90f; // across the infected's straight path
            ZombieState z = s.Zombies.Spawn(new Vec3(p.X + 8f, p.Y, p.Z), "wanderer", new DeterministicRandom(3));
            z.Yaw = -90f;
            float full = z.Health;
            int hits = 0;
            s.Events.Subscribe<PlayerDamaged>(e => hits++);

            TestSupport.Run(s, 8, 0.1);
            Assert.IsTrue(z.BreachTarget.IsValid || z.IsDead, "it tears at the wire");
            Assert.Less(z.Health, full, "and the wire cuts it");
            TestSupport.Run(s, 30, 0.1);
            Assert.IsTrue(z.IsDead, $"a lone wanderer dies on the wire (health {z.Health:0})");
            Assert.IsTrue(s.World.Structures.ContainsKey(fence.Id), "before it breaks the fence");
            Assert.Less(fence.Health, s.Content.Building("barbed_wire_fence").MaxHealth);
            Assert.AreEqual(0, hits, "and never reached the survivor");
        }

        [Test]
        public void AClayPot_GrowsAPlantIndoors_WateredByHand_WhileRainWatersOneOutside()
        {
            GameSession s = Session(9107);
            Inventory bag = s.Player.Inventory;
            Vec3 p = s.Player.Position;
            Structure inside = TestSupport.Build(s.World, "clay_pot_planter", p + new Vec3(1f, 0f, 0f));
            Structure outside = TestSupport.Build(s.World, "clay_pot_planter", p + new Vec3(-12f, 0f, 0f));
            TestSupport.Build(s.World, "tiled_roof", inside.Position + new Vec3(0f, 3f, 0f));
            Assert.IsFalse(Climate.IsExposed(s.World, s.Content, inside));
            Assert.IsTrue(Climate.IsExposed(s.World, s.Content, outside));
            inside.Crop.Water = 0f;
            outside.Crop.Water = 0f;
            s.Weather.ForceFront(WeatherKind.Rain, 6, true);
            TestSupport.Run(s, 20, 0.25);
            Assert.AreEqual(0f, inside.Crop.Water, "no rain falls indoors");
            Assert.Greater(outside.Crop.Water, 0f, "the rain waters the pot outside");

            Assert.IsTrue(bag.TryAdd("seed_potato", 1));
            Assert.IsTrue(s.PlantCrop(inside.Id).Ok);
            Assert.IsTrue(bag.TryAdd("water_bottle", 1));
            OpResult watered = s.WaterCrop(inside.Id);
            Assert.IsTrue(watered.Ok, watered.Message);
            StringAssert.Contains("clay pot planter", watered.Message);
            float grow = s.Content.Building("clay_pot_planter").Farm.GrowSeconds;
            for (int t = 0; t < grow + 20; t++) s.Farming.Tick(1.0);
            Assert.IsTrue(inside.Crop.Ready, $"grown {inside.Crop.Growth:P0}, water {inside.Crop.Water:0}");
        }

        [Test]
        public void AFoldingBarricade_IsSetUpFromTheBackpack_HoldsTheInfectedBack_AndFoldsUpAgain()
        {
            GameSession s = Session(9108);
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.2);
            Inventory bag = s.Player.Inventory;
            ItemDefinition item = s.Content.Items.Get("barricade_cube_folded");
            Assert.AreEqual("unfolded_barricade", CampRules.BuildingFor(item));
            Assert.AreEqual("Set up", CampRules.Verb(item));
            Assert.AreEqual(1, item.MaxStack);
            Assert.IsFalse(s.Content.Building("unfolded_barricade").Buildable, "it is not built from the menu");

            Assert.IsTrue(bag.TryAdd("barricade_cube_folded", 1));
            Vec3 p = s.Player.Position;
            OpResult set = s.PlaceFromItem(SlotOf(bag, "barricade_cube_folded"), new Vec3(p.X + 4f, p.Y, p.Z), 90f, new PlacementProbe(), out Structure st);
            Assert.IsTrue(set.Ok, set.Message);
            StringAssert.StartsWith("Set up", set.Message);
            Assert.AreEqual(0, bag.Count("barricade_cube_folded"));
            Assert.IsTrue(st.IsComplete && s.Content.Building(st.DefId).IsDefensive);

            ZombieState z = s.Zombies.Spawn(new Vec3(p.X + 8f, p.Y, p.Z), "wanderer", new DeterministicRandom(5));
            z.Yaw = -90f;
            TestSupport.Run(s, 8, 0.1);
            Assert.Greater(z.Position.X, p.X + 4.2f, "the barricade holds it back");
            Assert.Less(st.Health, s.Content.Building("unfolded_barricade").MaxHealth, "while it batters the barricade");
            s.World.Zombies.Remove(z.Id);

            OpResult packed = s.Construction.PackUp(st, bag);
            Assert.IsTrue(packed.Ok, packed.Message);
            Assert.AreEqual(1, bag.Count("barricade_cube_folded"));
            Assert.IsFalse(s.World.Structures.ContainsKey(st.Id));
        }
    }
}
