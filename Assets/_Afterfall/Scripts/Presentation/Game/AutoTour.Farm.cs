using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Farming;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's farming scene: ground broken with a hoe, cabbages planted, fertilised and sprayed from the
    /// inventory, then wheat grown in the same plot and reaped with a scythe. The plot is cleared away afterwards so the
    /// scenes after this one find the settlement as it was.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator FarmScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            Grant(bag, "garden_hoe", 1);
            int hoe = SlotOf(bag, "garden_hoe");
            int wearBefore = hoe >= 0 ? bag.GetSlot(hoe).Durability : 0;
            Structure field = null;
            yield return Construct(gc, "tilled_plot", town.Site + new Vector3(-6f, 0f, 6f), x => field = x, 4f, 14f);
            if (field == null) yield break;
            hoe = SlotOf(bag, "garden_hoe");
            Check(field.IsComplete && field.Crop != null && hoe >= 0 && bag.GetSlot(hoe).Durability < wearBefore,
                $"Broke ground for a tilled plot with a garden hoe and no materials (hoe {wearBefore} -> {(hoe >= 0 ? bag.GetSlot(hoe).Durability : 0)})");

            // Cabbage seeds planted from the inventory, the soil fertilised with manure and mulched with grass cuttings, and
            // the crop sprayed.
            Grant(bag, "cabbage_seed", 3);
            Grant(bag, "dung_cow", 1);
            Grant(bag, "grass_bag", 1);
            Grant(bag, "gardening_spray_aphids", 1);
            int rubbishBags = bag.Count("garbagebag");
            StandAndLook(gc, StandSpot(gc, field), field.Position.ToUnity());
            yield return null;
            yield return null;
            OpResult fed = gc.UseOnPlot(SlotOf(bag, "dung_cow"));
            yield return UntilContact(gc, BodyAction.Harvest);
            yield return Seconds(0.8f);
            OpResult planted = gc.UseOnPlot(SlotOf(bag, "cabbage_seed"));
            yield return UntilContact(gc, BodyAction.Harvest);
            yield return Seconds(0.8f);
            OpResult sprayed = gc.UseOnPlot(SlotOf(bag, "gardening_spray_aphids"));
            yield return UntilContact(gc, BodyAction.Harvest);
            yield return Seconds(0.8f);
            OpResult mulched = gc.UseOnPlot(SlotOf(bag, "grass_bag"));
            yield return UntilContact(gc, BodyAction.Harvest);
            yield return Seconds(0.8f);
            Check(fed.Ok && planted.Ok && sprayed.Ok && field.Crop.SeedId == "cabbage_seed" && field.Crop.Fertilized && field.Crop.Protected,
                $"Fertilised the plot, planted cabbage and sprayed it from the inventory (planted '{field.Crop.SeedId}', fertilised {field.Crop.Fertilized}, sprayed {field.Crop.Protected}; {fed.Message}{planted.Message}{sprayed.Message})");
            StructureView fieldView = gc.Sync.StructureViewOf(field.Id);
            string care = fieldView != null ? fieldView.Prompt(gc) : "";
            Check(mulched.Ok && field.Crop.Mulched && bag.Count("garbagebag") == rubbishBags + 1 && care.Contains("mulched"),
                $"Mulched the plot with a bag of grass cuttings and kept the rubbish bag ({mulched.Message}): \"{care}\"");
            if (bag.Count("garbagebag") > rubbishBags) bag.TryRemove("garbagebag", bag.Count("garbagebag") - rubbishBags);

            field.Crop.Water = 100f;
            float g0 = field.Crop.Growth;
            yield return Seconds(2f);
            float grown = field.Crop.Growth - g0;
            field.Crop.Growth = 1f; // tour shortcut: ripen the crop so the harvest happens now
            int cabbages = bag.Count("cabbage");
            OpResult harvested = s.HarvestCrop(field.Id);
            int got = bag.Count("cabbage") - cabbages;
            Check(grown > 0f && harvested.Ok && got >= 2 && !field.Crop.Planted && bag.Count("cabbage_seed") >= 2,
                $"The fertilised cabbage grew ({grown * 100f:0.00}% in 2 s) and gave {got} cabbages with the spray's extra one ({harvested.Message})");

            // Wheat in the same plot, seen growing, then cut with a scythe for the full harvest.
            Grant(bag, "wheat_seed", 2);
            Grant(bag, "scythe", 1);
            OpResult wheat = s.PlantCrop(field.Id, "wheat_seed");
            field.Crop.Water = 100f;
            field.Crop.Growth = 0.85f;
            // Look at the plot from the side with nothing tall between it and the camera.
            Vector3 side = ClearSide(s, field.Position.ToUnity());
            Vector3 at = field.Position.ToUnity() + side * 3.2f;
            StandAndLook(gc, at, field.Position.ToUnity());
            gc.CameraRig.Look(Mathf.Atan2(-side.x, -side.z) * Mathf.Rad2Deg, 24f);
            yield return Seconds(1.2f);
            yield return Capture("20d_tilled_plot_wheat");
            CropPlan plan = s.Farming.PlanOf(field);
            field.Crop.Growth = 1f;
            int sheaves = bag.Count("wheat_sheaf");
            OpResult reaped = s.HarvestCrop(field.Id);
            int cut = bag.Count("wheat_sheaf") - sheaves;
            Check(wheat.Ok && plan.Form == "grain" && reaped.Ok && reaped.Message.Contains("Scythe") && cut >= plan.YieldMin,
                $"Wheat grew in the plot as grain and the scythe cut the full harvest: {cut} sheaves ({reaped.Message})");

            // Clear the plot and the gear away for the scenes after this one.
            s.World.RemoveStructure(field.Id);
            foreach (string id in new[] { "garden_hoe", "scythe", "cabbage", "cabbage_seed", "wheat_sheaf", "wheat_seed", "gardening_spray", "gardening_spray_aphids", "dung_cow" })
                for (int i = 0; i < bag.SlotCount; i++)
                    if (!bag.GetSlot(i).IsEmpty && bag.GetSlot(i).ItemId == id) bag.TakeFromSlot(i, bag.GetSlot(i).Quantity);
        }

        /// <summary>
        /// Of eight directions round <paramref name="target"/>, the one whose line out to a camera 9 m away passes
        /// farthest from any tree, rock or structure: the view is not blocked.
        /// </summary>
        private static Vector3 ClearSide(GameSession s, Vector3 target)
        {
            Vector3 best = new Vector3(0.7071f, 0f, -0.7071f);
            float bestScore = -1f;
            for (int k = 0; k < 8; k++)
            {
                float ang = k * Mathf.PI / 4f;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                float score = float.MaxValue;
                void Near(Vector3 p)
                {
                    Vector3 d = p - target;
                    d.y = 0f;
                    float along = Mathf.Clamp(Vector3.Dot(d, dir), 0f, 9f);
                    if (d.magnitude > 14f) return;
                    score = Mathf.Min(score, (d - dir * along).magnitude);
                }
                foreach (ResourceNodeState n in s.World.ResourceNodes.Values)
                    if (!n.Depleted) Near(n.Position.ToUnity());
                foreach (Structure st in s.World.Structures.Values)
                    if (Vector3.Distance(st.Position.ToUnity(), target) > 1.5f) Near(st.Position.ToUnity());
                if (score > bestScore)
                {
                    bestScore = score;
                    best = dir;
                }
            }
            return best;
        }

        private static int SlotOf(Inventory inv, string itemId)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == itemId) return i;
            return -1;
        }
    }
}
