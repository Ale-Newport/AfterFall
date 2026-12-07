using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's kitchen scene at the cold-snap campfire: a beef stew is cooked in a pot and stirred with a
    /// wooden spoon (the crafting panel shows the recipe), served into two bowls with the pot given back, and a sealed tin
    /// is opened with a tin opener.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator KitchenScene(GameController gc, Structure fire)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            string[] used = { "pot", "water_bottle", "beef", "potato", "carrots", "wooden_spoon", "bowl", "stew_bowl", "pot_of_stew", "empty_bottle",
                              "canned_chili", "tin_can", "tin_opener" };
            var had = new int[used.Length];
            for (int k = 0; k < used.Length; k++) had[k] = bag.Count(used[k]);

            // A stew: meat, potato and carrots in a pot of water over the fire, stirred with a spoon.
            const string stew = "stew_beef_pot";
            foreach (string id in new[] { "pot", "water_bottle", "beef", "potato", "carrots", "wooden_spoon" }) Grant(bag, id, 1);
            var window = new InventoryWindow(gc.Ui, gc, true);
            gc.Ui.OpenWindow(window);
            window.ShowRecipe(stew, "stew");
            yield return Seconds(0.6f);
            yield return Capture("21c3_cooking_a_stew");
            int pots = bag.Count("pot_of_stew");
            OpResult cooking = s.Craft(stew);
            RecipeDefinition r = s.Content.Recipe(stew);
            float until = Time.realtimeSinceStartup + P((r != null ? r.Duration : 20f) + 8f);
            while (Time.realtimeSinceStartup < until && bag.Count("pot_of_stew") == pots) yield return null;
            gc.Ui.CloseWindow();
            Check(cooking.Ok && bag.Count("pot_of_stew") == pots + 1 && bag.Count("wooden_spoon") > had[5],
                $"A beef stew cooked in a pot over the campfire, stirred with a wooden spoon ({cooking.Message})");

            // Served into two bowls: the pot comes back empty.
            Grant(bag, "bowl", 2);
            int bowls = bag.Count("stew_bowl"), emptyPots = bag.Count("pot");
            const string serve = "serve_pot_of_stew_bowl";
            OpResult served = s.Craft(serve);
            RecipeDefinition sr = s.Content.Recipe(serve);
            until = Time.realtimeSinceStartup + P((sr != null ? sr.Duration : 3f) + 6f);
            while (Time.realtimeSinceStartup < until && bag.Count("stew_bowl") == bowls) yield return null;
            Check(served.Ok && bag.Count("stew_bowl") == bowls + 2 && bag.Count("pot") == emptyPots + 1,
                $"The stew was served into two bowls and the pot came back ({served.Message})");
            var details = new InventoryWindow(gc.Ui, gc, false);
            gc.Ui.OpenWindow(details);
            details.SelectSlot(SlotOf(bag, "stew_bowl"));
            yield return Seconds(0.6f);
            yield return Capture("21c4_two_bowls_of_stew");
            gc.Ui.CloseWindow();

            // A sealed tin waits for something to open it; a tin opener does.
            Grant(bag, "canned_chili", 1);
            bool knife = ToolActions.Find(FoodRules.OpenerRequirement, s.ToolSources()).Found;
            s.Player.NextActionTime = 0;
            OpResult shut = knife ? OpResult.Fail("knife", "a knife was already carried") : s.UseItem(SlotOf(bag, "canned_chili"));
            Grant(bag, "tin_opener", 1);
            s.Player.NextActionTime = 0;
            int tins = bag.Count("tin_can");
            OpResult opened = s.UseItem(SlotOf(bag, "canned_chili"));
            Check(!shut.Ok && opened.Ok && bag.Count("tin_can") == tins + 1,
                $"A sealed tin is refused without an opener ({shut.Message}) and eaten with a tin opener ({opened.Message})");

            for (int k = 0; k < used.Length; k++)
                for (int i = bag.SlotCount - 1; i >= 0 && bag.Count(used[k]) > had[k]; i--)
                    if (!bag.GetSlot(i).IsEmpty && bag.GetSlot(i).ItemId == used[k])
                        bag.TakeFromSlot(i, System.Math.Min(bag.GetSlot(i).Quantity, bag.Count(used[k]) - had[k]));
        }
    }
}
