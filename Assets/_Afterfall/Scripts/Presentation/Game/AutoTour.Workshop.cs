using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's workshop scene, after the sickbay: a bench grinder and a key cutting machine set down by the
    /// settlement's generator are wired to its grid. With the survivor at them they have power: a dull blade is held to the
    /// grinder's wheel and sharpened with no whetstone carried, and a key copied from a blank with no file. Both are packed
    /// up again.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator WorkshopScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            town.Gen.Generator.Fuel.TryAdd("fuel_can", 1);
            if (!town.Gen.Enabled) s.ToggleEnabled(town.Gen.Id);
            // The blade: the first edged tool by id, whetstones and files carried set aside so the grinder does the work.
            ItemDefinition blade = s.Content.Items.All.Where(SharpenRules.IsEdged).OrderBy(d => d.Id, System.StringComparer.Ordinal).First();
            string[] handed = { "bench_grinder", "key_cutting_machine", blade.Id, DoorRules.KeyItem, "key_blank" };
            Dictionary<string, int> had = handed.ToDictionary(id => id, id => bag.Count(id));
            var sharpeners = new List<ItemAmount>();
            for (int i = 0; i < bag.SlotCount; i++)
            {
                ItemStack st = bag.GetSlot(i);
                if (!st.IsEmpty && SharpenRules.IsSharpener(s.Content.Items.Get(st.ItemId))) sharpeners.Add(new ItemAmount(st.ItemId, st.Quantity));
            }
            foreach (ItemAmount a in sharpeners) InventoryTransfers.TryTransfer(bag, town.Crate.Storage, a.ItemId, a.Quantity);
            List<ItemAmount> left = MakeRoom(s, bag, town.Crate.Storage, s.Content.Items.Get("bench_grinder").Weight + 2f);

            // Clear, level ground 4 m out from the generator: the grinder, the key cutter beside it, the survivor before both.
            Vector3 g = town.Gen.Position.ToUnity();
            Vector3 at = ClearSpotBy(gc, g, 4f, out Vector3 dir, out Vector3 side);
            Vector3 cutterAt = Ground(gc, at + side * 1.4f);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            StandAndLook(gc, at + dir * 1.3f + side * 0.6f, at + Vector3.up * 0.8f);
            yield return Seconds(0.3f);
            var placed = new List<Structure>();
            foreach ((string id, Vector3 spot) in new[] { ("bench_grinder", at), ("key_cutting_machine", cutterAt) })
            {
                Grant(bag, id, 1);
                ItemDefinition item = s.Content.Items.Get(id);
                OpResult set = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(item.Furniture)), SlotOf(bag, id), Ground(gc, spot), yaw, out Structure st);
                if (set.Ok && st != null) placed.Add(st);
                Check(set.Ok && st != null && st.DefId == FurnitureRules.BuildingOf(item.Furniture),
                    $"Set down a {item.Name.ToLowerInvariant()} by the settlement's generator{(set.Ok ? "" : " (" + set.Message + ")")}");
                yield return Seconds(0.3f);
            }
            Structure grinder = placed.FirstOrDefault(x => x.SourceItem == "bench_grinder");
            Structure cutter = placed.FirstOrDefault(x => x.SourceItem == "key_cutting_machine");
            if (grinder != null && cutter != null)
            {
                // Wired in, with the generator running and the survivor at them, both have power and say so.
                yield return Seconds(1.5f);
                StructureView view = gc.Sync.StructureViewOf(grinder.Id);
                string prompt = view != null ? view.Prompt(gc) : "";
                Check(grinder.Power.Powered && cutter.Power.Powered && prompt.StartsWith("[E] Use Bench Grinder — powered"),
                    $"The grinder and the key cutter are wired to the grid and have power while the survivor stands at them: \"{prompt}\" (drawing {grinder.Power.DemandWatts:0} W and {cutter.Power.DemandWatts:0} W)");

                // A dull blade held to the wheel comes back sharp, with no whetstone or file carried.
                bag.TryAdd(blade.Id, 1, blade.MaxDurability / 4);
                int slot = -1;
                for (int i = 0; i < bag.SlotCount && slot < 0; i++)
                    if (bag.GetSlot(i).ItemId == blade.Id && bag.GetSlot(i).Durability <= blade.MaxDurability / 4) slot = i;
                s.Player.NextActionTime = 0;
                OpResult sharpen = slot >= 0 ? gc.Sharpen(slot) : OpResult.Fail("missing", "no blade");
                yield return Until(() => slot >= 0 && bag.GetSlot(slot).Durability > blade.MaxDurability / 4, 3f);
                yield return Seconds(0.2f);
                Check(sharpen.Ok && slot >= 0 && bag.GetSlot(slot).Durability > blade.MaxDurability / 4,
                    $"Held a dull {blade.Name.ToLowerInvariant()} to the grinder's wheel with no whetstone carried: {(slot >= 0 ? 100 * bag.GetSlot(slot).Durability / blade.MaxDurability : 0)} % sharp ({sharpen.Message})");
                StandAndLook(gc, ClearViewOf(gc, (at + cutterAt) * 0.5f + Vector3.up * 0.7f, new[]
                {
                    at + dir * 2.6f + side * 1.6f, at + dir * 2.6f - side * 0.4f, at + dir * 3.2f + side * 0.7f,
                }), (at + cutterAt) * 0.5f + Vector3.up * 0.6f);
                yield return Seconds(0.6f);
                FilmAt(gc, (at + cutterAt) * 0.5f + Vector3.up * 0.65f, new[] { at + Vector3.up * 0.6f, cutterAt + Vector3.up * 0.6f },
                    3.2f, 1.1f, Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg, 52f, "grinder and cutter", inTheWood: true);
                yield return Capture("21k_a_bench_grinder_and_a_key_cutter");
                Film(gc, false);

                // A key copied from a blank on the cutter, with no file.
                Grant(bag, "key_blank", 1);
                bag.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, "tour workshop"));
                int keys = bag.Count(DoorRules.KeyItem);
                StandAndLook(gc, cutterAt + dir * 1.2f, cutterAt + Vector3.up * 0.3f);
                yield return Seconds(1f);
                s.Player.NextActionTime = 0;
                OpResult copy = s.CopyKey(SlotOf(bag, DoorRules.KeyItem));
                Check(copy.Ok && bag.Count(DoorRules.KeyItem) == keys + 1, $"Cut a copy of a key from a blank on the key cutter with no file: {copy.Message}");
            }

            // Packed up one at a time, each comes back whole; what the scene handed out is taken back.
            int back = PackUpEach(s, bag, placed);
            Check(back == 2 && placed.Count == 2, $"Packed the grinder and the key cutter up again ({back} of {placed.Count})");
            foreach (string id in handed)
                if (bag.Count(id) > had[id]) bag.TryRemove(id, bag.Count(id) - had[id]);
            foreach (ItemAmount a in left.Concat(sharpeners)) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }

        /// <summary>
        /// Clear, level ground <paramref name="distance"/> out from <paramref name="g"/> with room beside it and in front of it
        /// for the survivor; <paramref name="dir"/> points away from <paramref name="g"/> and <paramref name="side"/> across.
        /// </summary>
        private static Vector3 ClearSpotBy(GameController gc, Vector3 g, float distance, out Vector3 dir, out Vector3 side)
        {
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource, Layers.Vehicle);
            for (int i = 0; i < 16; i++)
            {
                float angle = (i + 0.25f) * Mathf.PI / 8f;
                dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                side = Vector3.Cross(Vector3.up, dir);
                Vector3 at = Ground(gc, g + dir * distance);
                if (!Physics.CheckSphere(at + Vector3.up, 1.1f, solid, QueryTriggerInteraction.Ignore)
                    && !Physics.CheckSphere(Ground(gc, at + side * 1.6f) + Vector3.up, 0.9f, solid, QueryTriggerInteraction.Ignore)
                    && !Physics.CheckSphere(Ground(gc, at + dir * 3f + side * 0.8f) + Vector3.up, 1f, solid, QueryTriggerInteraction.Ignore)
                    && Mathf.Abs(at.y - g.y) < 1f)
                    return at;
            }
            Vector3 spot = FreeSpotNear(gc, g, distance);
            dir = Flat(spot - g).normalized;
            side = Vector3.Cross(Vector3.up, dir);
            return spot;
        }
    }
}
