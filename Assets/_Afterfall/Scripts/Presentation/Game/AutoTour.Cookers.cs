using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's cooking scene, after the fridge: a kitchen range set down within the generator's cable reach is
    /// wired to the grid and has power while the survivor stands at it ("[E] Use Kitchen Range — powered"), and a potato
    /// bakes on it; a brazier set down beside it is fed a log and lit with matches. Burning, the brazier will not pack up;
    /// put out, both are packed up.
    /// </summary>
    public sealed partial class AutoTour
    {
        /// <summary>
        /// The first of <paramref name="stands"/> on open ground from which the camera (a few metres behind the survivor) sees
        /// <paramref name="target"/> with no tree, prop or building between; the first one if none does.
        /// </summary>
        private Vector3 ClearViewOf(GameController gc, Vector3 target, Vector3[] stands)
        {
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource) | 1;
            FindUprights(gc, target, 40f);
            foreach (Vector3 stand in stands)
            {
                Vector3 p = Ground(gc, stand);
                Vector3 look = Flat(target - p).normalized;
                Vector3 eye = p - look * 4f + Vector3.up * 2.4f;
                if (Physics.CheckSphere(p + Vector3.up * 1.2f, 0.8f, solid, QueryTriggerInteraction.Ignore)) continue;
                if (!ShoulderClear(p, target)) continue;
                if (Physics.Linecast(eye, target, solid, QueryTriggerInteraction.Ignore) || Physics.Linecast(p + Vector3.up * 1.6f, eye, solid, QueryTriggerInteraction.Ignore)) continue;
                return p;
            }
            Line("No stand has a clear view of what is to be filmed next; the picture is taken from the first");
            return Ground(gc, stands[0]);
        }

        private IEnumerator CookerScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            town.Gen.Generator.Fuel.TryAdd("fuel_can", 1);
            if (!town.Gen.Enabled) s.ToggleEnabled(town.Gen.Id);
            // What the survivor already carries of what the scene hands out, so only the scene's own is taken back.
            string[] handed = { "kitchen_range", "fire_brazier", "wood", "matches", "potato", "baked_potato" };
            Dictionary<string, int> had = handed.ToDictionary(id => id, id => bag.Count(id));

            // Clear, level ground 4 m out from the generator for the range, with room beside it for the brazier and in front
            // of both for the survivor.
            Vector3 g = town.Gen.Position.ToUnity();
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource, Layers.Vehicle);
            Vector3 at = Vector3.zero, dir = Vector3.forward, side = Vector3.right;
            bool clear = false;
            for (int i = 0; i < 16 && !clear; i++)
            {
                float angle = (i + 0.25f) * Mathf.PI / 8f;
                dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                side = Vector3.Cross(Vector3.up, dir);
                at = Ground(gc, g + dir * 4f);
                clear = !Physics.CheckSphere(at + Vector3.up, 1.1f, solid, QueryTriggerInteraction.Ignore)
                        && !Physics.CheckSphere(Ground(gc, at + side * 2.2f) + Vector3.up, 0.9f, solid, QueryTriggerInteraction.Ignore)
                        && !Physics.CheckSphere(Ground(gc, at + dir * 3f + side * 1.1f) + Vector3.up, 1f, solid, QueryTriggerInteraction.Ignore)
                        && Mathf.Abs(at.y - g.y) < 1f;
            }
            if (!clear)
            {
                at = FreeSpotNear(gc, g, 4f);
                dir = Flat(at - g).normalized;
                side = Vector3.Cross(Vector3.up, dir);
            }
            Vector3 fireAt = Ground(gc, at + side * 2.2f);
            // The range faces away from the generator, towards where the survivor stands to cook at it.
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            StandAndLook(gc, at + dir * 2.2f + side * 1.1f, at + Vector3.up * 0.8f);
            yield return Seconds(0.3f);
            // A range is heavy: the heaviest things carried wait in the crate until it is set down.
            ItemDefinition rangeItem = s.Content.Items.Get("kitchen_range"), brazierItem = s.Content.Items.Get("fire_brazier");
            List<ItemAmount> left = MakeRoom(s, bag, town.Crate.Storage, rangeItem.Weight + 2f);
            Grant(bag, "kitchen_range", 1);
            OpResult set = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(rangeItem.Furniture)), SlotOf(bag, "kitchen_range"), Ground(gc, at), yaw,
                out Structure range);
            Check(set.Ok && range != null && range.DefId == FurnitureRules.PlacedCooker,
                $"Set down a kitchen range by the settlement's generator{(set.Ok ? "" : " (" + set.Message + ")")}");
            Grant(bag, "fire_brazier", 1);
            OpResult setFire = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(brazierItem.Furniture)), SlotOf(bag, "fire_brazier"), fireAt, yaw,
                out Structure brazier);
            Check(setFire.Ok && brazier != null && brazier.DefId == FurnitureRules.PlacedBrazier && !brazier.Enabled,
                $"Set down a brazier beside it, unlit{(setFire.Ok ? "" : " (" + setFire.Message + ")")}");
            if (range == null || brazier == null)
            {
                if (range != null) s.Construction.PackUp(range, bag);
                if (brazier != null) s.Construction.PackUp(brazier, bag);
                bag.TryRemove("kitchen_range", bag.Count("kitchen_range"));
                bag.TryRemove("fire_brazier", bag.Count("fire_brazier"));
                foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
                yield break;
            }

            // Wired in, with the generator running and the survivor at it, the range has power and says so; a potato bakes on it.
            yield return Seconds(1.5f);
            bool wired = s.World.PowerLinks.Any(l => l.Involves(range.Id));
            StructureView view = gc.Sync.StructureViewOf(range.Id);
            string prompt = view != null ? view.Prompt(gc) : "";
            Check(wired && range.Power.Powered && prompt.StartsWith("[E] Use Kitchen Range — powered"),
                $"The range is wired to the grid and has power while the survivor stands at it: \"{prompt}\" ({range.Power.Reason}; drawing {range.Power.DemandWatts:0} W; generator {town.Gen.Generator.Status})");
            // The queue works its head job only: anything still cooking from an earlier scene finishes first.
            yield return Until(() => s.Player.Crafting.Jobs.Count == 0, 20f);
            string before = string.Join(", ", s.Player.Crafting.Jobs.Select(j => j.RecipeId + (j.AwaitingSpace ? " (waiting for room)" : "")));
            Grant(bag, "potato", 1);
            int baked = bag.Count("baked_potato");
            RecipeDefinition r = s.Content.Recipe("bake_potato");
            OpResult crafted = s.Craft("bake_potato");
            yield return Until(() => bag.Count("baked_potato") > baked, ((r != null ? r.Duration : 6f) + 1f) * 4f);
            CraftJob job = s.Player.Crafting.Jobs.FirstOrDefault(j => j.RecipeId == "bake_potato");
            Check(crafted.Ok && bag.Count("baked_potato") == baked + 1, $"A potato bakes on the range ({crafted.Message}"
                + (job != null ? $"; still {job.Progress:0.0} of {job.Duration:0} s{(job.AwaitingSpace ? ", waiting for room in the bag" : "")}" : "")
                + (before.Length > 0 ? $"; queued before it: {before}" : "") + ")");

            // The brazier, fed with logs and lit with matches, burns beside it and says so.
            brazier.Heater.Fuel.TryAdd("wood", 2);
            bag.TryAdd("matches", 1, -1, NewItems.StateOf(s.Content.Items.Get("matches")));
            OpResult lit = default;
            for (int i = 0; i < 10 && !brazier.Enabled; i++)
            {
                s.Player.NextActionTime = 0;
                lit = s.LightFire(brazier.Id);
            }
            yield return Seconds(1.5f);
            StructureView fireView = gc.Sync.StructureViewOf(brazier.Id);
            string firePrompt = fireView != null ? fireView.Prompt(gc) : "";
            Check(brazier.Heater.Lit && firePrompt.StartsWith("[E] Tend Brazier"), $"The brazier is lit and burns: \"{firePrompt}\" ({lit.Message})");
            // Trees stand all around: the camera hangs where it has both of them in the picture, the front of the range too, and no
            // spray before the lens.
            FilmAt(gc, (at + fireAt) * 0.5f + Vector3.up * 0.6f, new[] { Over(gc, range, 0.1f), at + dir * 0.55f + Vector3.up * 0.4f, Over(gc, brazier, 0.1f) }, 4.6f, 1.9f, Bearing(dir), 50f,
                "The range and the brazier", true);
            yield return Seconds(1.5f);
            yield return Capture("21g_a_range_and_a_brazier");
            Film(gc, false);

            // Burning, the brazier stays where it is; put out, it comes up with its fuel, and the range with its cable. The
            // two together are more than the survivor can carry, so the range is taken back out of the backpack first.
            OpResult hot = s.Construction.PackUp(brazier, bag);
            s.ToggleEnabled(brazier.Id);
            OpResult packedRange = s.Construction.PackUp(range, bag);
            bool rangeBack = bag.Count("kitchen_range") == 1 && !s.World.PowerLinks.Any(l => l.Involves(range.Id));
            bag.TryRemove("kitchen_range", bag.Count("kitchen_range"));
            int wood = bag.Count("wood");
            OpResult packedFire = s.Construction.PackUp(brazier, bag);
            Check(!hot.Ok && packedRange.Ok && rangeBack && packedFire.Ok && bag.Count("fire_brazier") == 1 && bag.Count("wood") > wood,
                $"Burning, the brazier stays ({hot.Message}); put out, both are packed up, the range with its cable and the brazier with its logs ({packedRange.Message} {packedFire.Message})");
            foreach (string id in handed)
                if (bag.Count(id) > had[id]) bag.TryRemove(id, bag.Count(id) - had[id]);
            foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }
    }
}
