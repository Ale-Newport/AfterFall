using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The rows of a recipe list while somebody goes through them: they keep their places, their marks change, and the place stays with its recipe.</summary>
    public class RecipeRowsTests
    {
        private static MachineRecipes Furnace(GameSession s, out Structure furnace)
        {
            furnace = TestSupport.Build(s.World, "furnace", new Vec3(s.Player.Position.X + 2f, s.Player.Position.Y, s.Player.Position.Z));
            var recipes = new MachineRecipes(s, furnace.Id);
            recipes.Refresh();
            return recipes;
        }

        // The machine takes its ingredients and puts out its products while the player looks for the next recipe with the pad.
        [Test]
        public void WhileThePlayerGoesThroughTheRows_TheyStayWhereTheyAre_AndSoDoesThePlayer()
        {
            GameSession s = TestSupport.NewSession(81);
            MachineRecipes recipes = Furnace(s, out Structure furnace);
            Assert.IsTrue(s.Machines.SetRecipe(furnace, "charcoal").Ok);
            var rows = new RecipeRows(into => recipes.Select(null, into));
            Assert.AreEqual(RowChange.Order, rows.Update(recipes.Revision, false));
            Assert.AreEqual("charcoal", rows.Shown[rows.At("charcoal")].Recipe.Id, "the keys begin at the recipe that is set");

            rows.Standing = rows.Shown[7].Recipe.Id;
            string[] before = rows.Shown.Select(e => e.Recipe.Id).ToArray();
            for (int cycle = 0; cycle < 3; cycle++)
            {
                furnace.Machine.Input.TryAdd("wood", 3);
                furnace.Machine.Fuel.TryAdd("charcoal", 1);
                Assert.IsTrue(recipes.Refresh());
                Assert.AreEqual(RowChange.Marks, rows.Update(recipes.Revision, true));
                Assert.AreEqual(RowChange.None, rows.Update(recipes.Revision, true), "one change is drawn once");
                furnace.Machine.Input.TryRemove("wood", 3);
                recipes.Refresh();
                rows.Update(recipes.Revision, true);
                CollectionAssert.AreEqual(before, rows.Shown.Select(e => e.Recipe.Id).ToArray());
                Assert.AreEqual(7, rows.At("charcoal"));
            }
        }

        [Test]
        public void WhenThePlayerIsDone_TheRowsAreInOrderAgain_AndThePlaceWentWithItsRecipe()
        {
            GameSession s = TestSupport.NewSession(82);
            MachineRecipes recipes = Furnace(s, out Structure furnace);
            var rows = new RecipeRows(into => recipes.Select(null, into));
            rows.Update(recipes.Revision, false);
            RecipeEntry last = rows.Shown.Last(e => e.Standing != RecipeStanding.Locked);
            rows.Standing = last.Recipe.Id;
            furnace.Machine.Fuel.TryAdd("charcoal", 1);
            foreach (Afterfall.Domain.Items.ItemAmount a in last.Recipe.Inputs) furnace.Machine.Input.TryAdd(a.ItemId, a.Quantity);
            recipes.Refresh();
            Assert.AreEqual(RowChange.Marks, rows.Update(recipes.Revision, true));
            Assert.AreNotEqual(0, rows.At(null));
            Assert.AreEqual(RowChange.Order, rows.Update(recipes.Revision, false), "nothing new since, but the order was put off");
            Assert.AreEqual(RowChange.None, rows.Update(recipes.Revision, false));
            Assert.AreEqual(RecipeStanding.Ready, rows.Shown[rows.At(null)].Standing);
            Assert.AreEqual(last.Recipe.Id, rows.Shown[rows.At(null)].Recipe.Id);
        }

        [Test]
        public void ASearch_ListsAnew_WhoeverGoesThroughTheRows()
        {
            GameSession s = TestSupport.NewSession(83);
            MachineRecipes recipes = Furnace(s, out _);
            string[] words = null;
            var rows = new RecipeRows(into => recipes.Select(words, into));
            rows.Update(recipes.Revision, false);
            int all = rows.Shown.Count;
            rows.Standing = "charcoal";
            words = new[] { "iron", "ore" };
            rows.Ask();
            Assert.AreEqual(RowChange.Order, rows.Update(recipes.Revision, true));
            Assert.Less(rows.Shown.Count, all);
            Assert.AreEqual(-1, rows.At("charcoal"), "what the search leaves out has no place");
        }

        [Test]
        public void AskedToFollow_ThePlayerStandsOnTheFirstRecipe_WhenTheOldOneIsLeftOut()
        {
            GameSession s = TestSupport.NewSession(83);
            RecipeBook book = s.RecipeBook;
            book.Refresh();
            string uses = "";
            var rows = new RecipeRows(into => book.Select("", null, uses, false, false, into));
            rows.Update(book.Revision, false);
            rows.Standing = "bandage";
            uses = "planks";
            rows.Ask(true);
            rows.Update(book.Revision, false);
            Assert.AreEqual(rows.Shown[0].Recipe.Id, rows.Standing, "The recipe shown below the list is one of the list.");
            string first = rows.Shown[1].Recipe.Id;
            rows.Standing = first;
            rows.Ask(true);
            rows.Update(book.Revision, false);
            Assert.AreEqual(first, rows.Standing, "A recipe that is still listed is kept.");
            uses = "";
            rows.Ask();
            rows.Update(book.Revision, false);
            Assert.AreEqual(first, rows.Standing);
        }

        [Test]
        public void TheStationsAtHand_AreNamed()
        {
            GameSession s = TestSupport.NewSession(83);
            s.RecipeBook.Refresh();
            Assert.AreEqual("", s.RecipeBook.StationsHere());
            TestSupport.Build(s.World, "workbench", s.Player.Position);
            TestSupport.Run(s, 1);
            s.RecipeBook.Refresh();
            Assert.AreEqual("Workbench", s.RecipeBook.StationsHere());
        }

        [Test]
        public void AStationThatDoesNotWork_IsNamedAsThat()
        {
            GameSession s = TestSupport.NewSession(83);
            // The campfire the game begins beside.
            Structure fire = s.World.StructuresNear(s.Player.Position, 3f).First(x => x.Heater != null);
            fire.Heater.Lit = false;
            s.RecipeBook.Refresh();
            Assert.AreEqual("", s.RecipeBook.StationsHere());
            Assert.AreEqual("Campfire: not burning.", s.RecipeBook.AroundHere());
            fire.Enabled = fire.Heater.Lit = true;
            fire.Heater.BurnRemaining = 600f;
            TestSupport.Run(s, 1);
            s.RecipeBook.Refresh();
            Assert.AreEqual("At hand: Campfire.", s.RecipeBook.AroundHere());

            // A cooker without power beside the fire: both are told.
            string cooker = s.Content.Buildings.Values.First(b => b.Cooker != null && !string.IsNullOrEmpty(b.CraftingStation)).Id;
            Structure cold = TestSupport.Build(s.World, cooker, s.Player.Position);
            s.RecipeBook.Refresh();
            TestSupport.Run(s, 1);
            s.RecipeBook.Refresh();
            Assert.AreEqual($"At hand: Campfire. {s.Content.Building(cooker).Name}: no power.", s.RecipeBook.AroundHere());
            s.World.RemoveStructure(cold.Id);

            // The gas stove of a kitchen cooks like a campfire, and is called what it is.
            Structure stove = TestSupport.Build(s.World, "stove", s.Player.Position);
            TestSupport.Run(s, 1);
            s.RecipeBook.Refresh();
            Assert.AreEqual("At hand: Campfire, Gas Stove (works as a campfire).", s.RecipeBook.AroundHere());
            s.World.RemoveStructure(stove.Id);
            s.World.RemoveStructure(fire.Id);
            TestSupport.Run(s, 1);
            s.RecipeBook.Refresh();
            Assert.AreEqual("", s.RecipeBook.StationsHere());
            Assert.AreEqual("No station here. Many recipes need one.", s.RecipeBook.AroundHere(), "nothing is out of order where nothing stands");
        }

        // Both cook, so the recipes stand as they stood; what they are cooked at has another name.
        [Test]
        public void OneFireLeftForAnother_IsCalledByTheNameOfTheOneAtHand()
        {
            GameSession s = TestSupport.NewSession(83);
            Vec3 camp = s.Player.Position, kitchen = camp + new Vec3(40f, 0f, 0f);
            Structure fire = s.World.StructuresNear(camp, 3f).First(x => x.Heater != null);
            fire.Enabled = fire.Heater.Lit = true;
            fire.Heater.BurnRemaining = 600f;
            TestSupport.Build(s.World, "stove", kitchen);
            s.RecipeBook.Refresh();
            foreach ((Vec3 at, string said) in new[]
            {
                (camp, "At hand: Campfire."), (kitchen, "At hand: Gas Stove (works as a campfire)."), (camp, "At hand: Campfire.")
            })
            {
                s.Player.Position = at;
                s.RecipeBook.Refresh();
                Assert.AreEqual(said, s.RecipeBook.AroundHere());
                Assert.IsFalse(s.RecipeBook.Refresh(), "standing still there is nothing to work out again");
            }
        }

        [Test]
        public void OfTwoCookers_TheOneThatWorksIsEnough()
        {
            GameSession s = TestSupport.NewSession(83);
            foreach (Structure x in s.World.StructuresNear(s.Player.Position, 6f).ToList()) s.World.RemoveStructure(x.Id);
            BuildingDefinition def = s.Content.Buildings.Values.First(b => b.Cooker != null && b.CraftingStation == "campfire");
            Structure hot = TestSupport.Build(s.World, def.Id, s.Player.Position);
            TestSupport.Build(s.World, def.Id, s.Player.Position + new Vec3(1f, 0f, 0f));
            hot.Power.Powered = true;
            s.RecipeBook.Refresh();
            Assert.AreEqual($"At hand: {def.Name} (works as a campfire).", s.RecipeBook.AroundHere());
            hot.Power.Powered = false;
            TestSupport.Run(s, 1);
            s.RecipeBook.Refresh();
            Assert.AreEqual($"{def.Name}: no power.", s.RecipeBook.AroundHere(), "one line for both");
        }

        [Test]
        public void TheWorkbenchOfAHouse_IsAtHandForAsLongAsTheSurvivorStaysBesideIt()
        {
            GameSession s = TestSupport.NewSession(83);
            Vec3 bench = s.Player.Position + new Vec3(1f, 0f, 0f);
            Assert.IsTrue(s.UseFitting("workbench", "house/bench", bench, out _).Ok);
            TestSupport.Run(s, 90);
            s.RecipeBook.Refresh();
            Assert.AreEqual("Workbench", s.RecipeBook.StationsHere(), "a long piece of work is not cut short");
            s.World.RemovedFittings.Add("house/bench");
            TestSupport.Run(s, 1);
            s.RecipeBook.Refresh();
            Assert.AreEqual("", s.RecipeBook.StationsHere(), "it has been taken apart");
        }
    }
}
