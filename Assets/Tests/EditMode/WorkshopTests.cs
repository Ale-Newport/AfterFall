using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.Power;
using Afterfall.Domain.Technology;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The workshop's odds and ends: hardware bolted into mechanical parts with a wrench, a drawer pried apart for its
    /// planks and nails, iron poured into a ceramic cast that comes back whole, scrap welded into sheet at a powered
    /// workshop, fishing tackle bent from paper clips and a cork, a broken rod glued, a compass that reads the heading,
    /// and junk that breaks down into useful parts.
    /// </summary>
    public sealed class WorkshopTests
    {
        private static GameSession Bench(int seed)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            s.World.Tech.Unlocked.Add("metalworking");
            TestSupport.Build(s.World, "workbench", s.Player.Position + new Vec3(2f, 0f, 0f));
            return s;
        }

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        /// <summary>Queues <paramref name="recipe"/> and lets it finish.</summary>
        private static void Make(GameSession s, string recipe)
        {
            RecipeDefinition r = s.Content.Recipe(recipe);
            Assert.IsNotNull(r, recipe);
            OpResult q = s.Craft(r.Id);
            Assert.IsTrue(q.Ok, q.Message);
            TestSupport.Run(s, r.Duration + 0.5);
        }

        [Test]
        public void NutsAndBolts_AreTurnedHomeWithAWrench_IntoMechanicalParts_AndTheWrenchWears()
        {
            GameSession s = Bench(8101);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("nuts_bolts", 6));
            Assert.IsTrue(bag.TryAdd("small_sheet_metal", 2));
            CraftCheck without = s.CheckRecipe("bolt_mechanical_parts");
            Assert.IsFalse(without.CanCraft);
            CollectionAssert.Contains(without.MissingTools, "wrench");
            Assert.IsFalse(s.Craft("bolt_mechanical_parts").Ok, "no wrench, no parts");

            Assert.IsTrue(bag.TryAdd("pipe_wrench", 1));
            int wrench = SlotOf(bag, "pipe_wrench");
            int before = bag.GetSlot(wrench).Durability;
            Make(s, "bolt_mechanical_parts");
            Assert.AreEqual(1, bag.Count("mechanical_parts"));
            Assert.AreEqual(0, bag.Count("nuts_bolts"));
            Assert.AreEqual(1, bag.Count("pipe_wrench"), "the wrench is kept");
            Assert.Less(bag.GetSlot(wrench).Durability, before, "and worn");
        }

        [Test]
        public void ADrawer_IsPriedApartWithACrowbar_ForPlanksAndNails()
        {
            GameSession s = Bench(8102);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("drawer", 1));
            Assert.IsFalse(s.CheckRecipe("pry_apart_drawer").CanCraft, "bare hands do not pry it apart");
            Assert.IsTrue(bag.TryAdd("crowbar", 1));
            Make(s, "pry_apart_drawer");
            Assert.AreEqual(0, bag.Count("drawer"));
            Assert.AreEqual(2, bag.Count("planks"));
            Assert.AreEqual(3, bag.Count("nails"));
        }

        [Test]
        public void IronPouredIntoACeramicCast_MakesTwoIngots_AndTheCastAndCrucibleComeBack()
        {
            GameSession s = Bench(8103);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("ceramic_crucible_iron", 1));
            Assert.IsTrue(bag.TryAdd("ceramic_ingot_cast", 1));
            Make(s, "pour_ceramic_crucible_iron_cast");
            Assert.AreEqual(2, bag.Count("iron_ingot"));
            Assert.AreEqual(1, bag.Count("ceramic_ingot_cast"), "the cast is used again");
            Assert.AreEqual(1, bag.Count("ceramic_crucible"), "the crucible comes back empty");
        }

        [Test]
        public void APoweredWorkshop_WeldsScrapIntoSheetMetal_WithWeldingRods()
        {
            WorldState w = TestSupport.BareWorld();
            var tech = new TechnologyService(TestSupport.Content.Techs, w.Tech, null);
            tech.Evaluate();
            w.Tech.Unlocked.Add("metalworking");
            w.Tech.Unlocked.Add("electricity");
            var machines = new MachineSystem(w, TestSupport.Content, null, tech);
            var power = new PowerSystem(w, TestSupport.Content, null);
            Structure gen = TestSupport.Build(w, "generator", new Vec3(0f, 0f, 0f));
            Structure shop = TestSupport.Build(w, "workshop", new Vec3(3f, 0f, 0f));
            gen.Generator.Fuel.TryAdd("charcoal", 2);
            shop.Machine.RecipeId = "weld_sheet_metal";
            shop.Machine.Input.TryAdd("scrap_metal", 6);
            float duration = TestSupport.Content.Recipe("weld_sheet_metal").Duration;
            for (double t = 0; t < duration * 2 + 4; t += 0.25)
            {
                power.Tick(0.25);
                machines.Tick(0.25);
                w.Clock.Advance(0.25);
            }
            Assert.AreEqual(0, shop.Machine.Output.Count("sheet_metal"), "no rods, no weld");
            Assert.AreNotEqual(MachineStatus.Working, shop.Machine.Status);

            shop.Machine.Input.TryAdd("welding_rods", 2);
            for (double t = 0; t < duration * 2 + 4; t += 0.25)
            {
                power.Tick(0.25);
                machines.Tick(0.25);
                w.Clock.Advance(0.25);
            }
            Assert.AreEqual(2, shop.Machine.Output.Count("sheet_metal"), shop.Machine.StatusDetail);
            Assert.AreEqual(0, shop.Machine.Input.Count("welding_rods"));
            Assert.AreEqual(0, shop.Machine.Input.Count("scrap_metal"));
        }

        [Test]
        public void PaperClipsAndACork_MakeHooksAndAFloat_AndEpoxyMendsABrokenRod()
        {
            GameSession s = Bench(8104);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("paperclip", 2));
            Assert.IsTrue(bag.TryAdd("cork", 1));
            Assert.IsTrue(bag.TryAdd("pliers", 1));
            Assert.IsTrue(bag.TryAdd("kitchen_knife", 1));
            Make(s, "bend_paperclip_hook");
            Assert.AreEqual(1, bag.Count("fishing_hook"));
            Make(s, "make_cork_bobber");
            Assert.AreEqual(1, bag.Count("bobber"));
            Assert.AreEqual(0, bag.Count("paperclip"));
            Assert.AreEqual(0, bag.Count("cork"));

            Assert.IsTrue(bag.TryAdd("fishing_rod_break", 1));
            Assert.IsTrue(bag.TryAdd("epoxy", 1));
            Make(s, "glue_fishing_rod");
            Assert.AreEqual(1, bag.Count("fishing_rod"));
            Assert.AreEqual(0, bag.Count("epoxy"));
        }

        [Test]
        public void ACompass_GivesTheHeadingToTheDegree_OnlyWhileCarried()
        {
            GameSession s = Bench(8105);
            Inventory bag = s.Player.Inventory;
            Assert.AreEqual("", CompassRules.Reading(bag, s.Content.Items, 90f), "no compass, no heading");
            Assert.IsTrue(bag.TryAdd("compass_directional", 1));
            Assert.AreEqual("Heading 090° E", CompassRules.Reading(bag, s.Content.Items, 90f));
            Assert.AreEqual("Heading 315° NW", CompassRules.Reading(bag, s.Content.Items, -45f));
            Assert.AreEqual("Heading 000° N", CompassRules.Reading(bag, s.Content.Items, 359.8f));
            bag.TryRemove("compass_directional", 1);
            Assert.IsFalse(CompassRules.Carried(bag, s.Content.Items));
        }

        [Test]
        public void Junk_BreaksDownIntoUsefulParts_AFanIntoAMotor_ClutterIntoClips()
        {
            GameSession s = Bench(8106);
            Inventory bag = s.Player.Inventory;
            Assert.IsTrue(bag.TryAdd("blower_fan", 1));
            Assert.IsTrue(s.BreakDown(SlotOf(bag, "blower_fan")).Ok);
            Assert.AreEqual(1, bag.Count("electric_motor"));
            Assert.AreEqual(1, bag.Count("scrap_metal"));
            Assert.IsTrue(bag.TryAdd("clitter", 1));
            Assert.IsTrue(s.BreakDown(SlotOf(bag, "clitter")).Ok);
            Assert.AreEqual(2, bag.Count("paperclip"));
            Assert.AreEqual(1, bag.Count("rubber_band"));
            Assert.AreEqual(0, bag.Count("clitter"));
        }

        [Test]
        public void StarterFluid_Burns_AFireBoardLightsFires_AndAGlazedJarHoldsTwoLitres()
        {
            ItemCatalog items = TestSupport.Content.Items;
            Assert.Greater(items.Get("bbq_starter_fluid").BurnSeconds, 0f);
            ItemDefinition board = items.Get("pierced_wood");
            Assert.IsNotNull(board.FireStarter);
            Assert.Less(board.FireStarter.Reliability, 0.5f, "a fire board is less sure than a match");
            ItemDefinition jar = items.Get("clay_jar_glazed");
            Assert.IsTrue(jar.IsFluidContainer);
            Assert.AreEqual(2000, jar.Fluid.CapacityMl);
            Assert.AreEqual(1, jar.MaxStack);
        }
    }
}
