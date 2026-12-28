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
    /// The scripted tour's tools scene: at the settlement's workbench a cutting board is sawn (the crafting panel shows
    /// the saw it needs), then a dull kitchen knife is sharpened on a whetstone by hand.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator ToolsScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            Structure bench = null;
            float best = float.MaxValue;
            foreach (Structure st in s.World.Structures.Values)
            {
                if (st.DefId != "workbench" || !st.IsComplete) continue;
                float d = Vector3.Distance(st.Position.ToUnity(), town.Site);
                if (d < best) { best = d; bench = st; }
            }
            if (bench == null)
            {
                Check(false, "The settlement has a workbench for the tools scene");
                yield break;
            }
            StandAndLook(gc, StandSpot(gc, bench), bench.Position.ToUnity());
            yield return null;

            // What the bag held before, so the scene leaves it as it found it.
            string[] used = { "saw", "planks", "cutting_board_wooden", "kitchen_knife", "whetstone" };
            var had = new int[used.Length];
            for (int k = 0; k < used.Length; k++) had[k] = bag.Count(used[k]);

            // A cutting board needs a saw: without one the panel says so, with one it is made and the saw wears.
            const string board = "craft_cutting_board_wooden";
            Grant(bag, "planks", 2);
            CraftCheck without = s.CheckRecipe(board);
            var window = new InventoryWindow(gc.Ui, gc);
            gc.Ui.OpenWindow(window);
            window.ShowRecipe(board, "cutting board");
            yield return Seconds(0.6f);
            yield return Capture("20e_crafting_needs_a_saw");
            Grant(bag, "saw", 1);
            int saw = SlotOf(bag, "saw");
            int sawBefore = saw >= 0 ? bag.GetSlot(saw).Durability : 0;
            window.Refresh();
            yield return Seconds(0.4f);
            yield return Capture("20e2_with_a_saw_it_can_be_made");
            int boards = bag.Count("cutting_board_wooden");
            OpResult crafted = s.Craft(board);
            RecipeDefinition r = s.Content.Recipe(board);
            yield return Until(() => bag.Count("cutting_board_wooden") > boards, ((r != null ? r.Duration : 4f) + 1f) * 3f);
            gc.Ui.CloseWindow();
            saw = SlotOf(bag, "saw");
            Check(!without.CanCraft && without.MissingTools.Contains("saw") && crafted.Ok && bag.Count("cutting_board_wooden") == boards + 1 &&
                  saw >= 0 && bag.GetSlot(saw).Durability < sawBefore,
                $"A cutting board needs a saw ({without.Reason}); with one it was made and the saw wore ({sawBefore} -> {(saw >= 0 ? bag.GetSlot(saw).Durability : 0)})");

            // A dull knife sharpened on a whetstone, by hand.
            Grant(bag, "kitchen_knife", 1);
            Grant(bag, "whetstone", 1);
            int knife = SlotOf(bag, "kitchen_knife");
            ItemDefinition knifeDef = s.Content.Items.Get("kitchen_knife");
            if (knife >= 0) bag.Wear(knife, knifeDef.MaxDurability - knifeDef.MaxDurability * 2 / 5);
            int dull = knife >= 0 ? bag.GetSlot(knife).Durability : 0;
            // The knife's details: worn, edged, and a Sharpen button because a whetstone is carried.
            var details = new InventoryWindow(gc.Ui, gc);
            gc.Ui.OpenWindow(details);
            details.SelectSlot(knife);
            yield return Seconds(0.6f);
            yield return Capture("20f_a_dull_knife_and_a_whetstone");
            gc.Ui.CloseWindow();
            OpResult started = gc.Sharpen(knife);
            yield return UntilContact(gc, BodyAction.Saw);
            yield return Capture("20g_sharpening_a_knife");
            yield return Seconds(0.8f);
            knife = SlotOf(bag, "kitchen_knife");
            Check(started.Ok && knife >= 0 && bag.GetSlot(knife).Durability > dull,
                $"A dull kitchen knife was sharpened on a whetstone ({dull} -> {(knife >= 0 ? bag.GetSlot(knife).Durability : 0)} of {knifeDef.MaxDurability})");
            yield return Seconds(0.8f);
            Check(gc.Player.Rig.Action == BodyAction.None, $"The knife is sharp and the hands are at rest again (they {(gc.Player.Rig.Action == BodyAction.None ? "do nothing" : "still " + gc.Player.Rig.Action)})");
            yield return Capture("20g2_the_knife_is_sharp");

            for (int k = 0; k < used.Length; k++)
                for (int i = bag.SlotCount - 1; i >= 0 && bag.Count(used[k]) > had[k]; i--)
                    if (!bag.GetSlot(i).IsEmpty && bag.GetSlot(i).ItemId == used[k])
                        bag.TakeFromSlot(i, System.Math.Min(bag.GetSlot(i).Quantity, bag.Count(used[k]) - had[k]));
        }
    }
}
