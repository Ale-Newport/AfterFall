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
    /// The scripted tour's fridge scene, after the lamps: a kitchen fridge set down within the generator's cable reach is
    /// wired to the settlement's grid, bread is put in it, and with the generator running it is cold ("[E] Open Kitchen
    /// Fridge — cold"); emptied, it is packed up with its cable.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator FridgeScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            town.Gen.Generator.Fuel.TryAdd("fuel_can", 1);
            if (!town.Gen.Enabled) s.ToggleEnabled(town.Gen.Id);

            // Clear, level ground 4 m out from the generator, within its cable's reach.
            Vector3 g = town.Gen.Position.ToUnity();
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource, Layers.Vehicle);
            Vector3 at = Vector3.zero, dir = Vector3.forward;
            bool clear = false;
            for (int i = 0; i < 16 && !clear; i++)
            {
                float angle = (i + 0.5f) * Mathf.PI / 8f;
                dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                at = Ground(gc, g + dir * 4f);
                clear = !Physics.CheckSphere(at + Vector3.up, 1.1f, solid, QueryTriggerInteraction.Ignore)
                        && !Physics.CheckSphere(Ground(gc, at + dir * 3f) + Vector3.up, 1f, solid, QueryTriggerInteraction.Ignore)
                        && Mathf.Abs(at.y - g.y) < 1f;
            }
            if (!clear)
            {
                at = FreeSpotNear(gc, g, 4f);
                dir = Flat(at - g).normalized;
            }
            // The fridge's door faces away from the generator, towards where the survivor stands to look at it.
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            StandAndLook(gc, at + dir * 3f + side * 1.2f, at + Vector3.up * 1f);
            yield return Seconds(0.3f);
            // A fridge is heavy: the heaviest things carried wait in the crate until it is set down.
            ItemDefinition item = s.Content.Items.Get("kitchen_fridge");
            List<ItemAmount> left = MakeRoom(s, bag, town.Crate.Storage, item.Weight + 2f, 3);
            Grant(bag, "kitchen_fridge", 1);
            OpResult set = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(item.Furniture)), SlotOf(bag, "kitchen_fridge"), Ground(gc, at), yaw,
                out Structure fridge);
            Check(set.Ok && fridge != null && fridge.DefId == FurnitureRules.PlacedFridge,
                $"Set down a kitchen fridge by the settlement's generator{(set.Ok ? "" : " (" + set.Message + ")")}");
            if (fridge == null)
            {
                bag.TryRemove("kitchen_fridge", bag.Count("kitchen_fridge"));
                foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
                yield break;
            }

            // Bread put in it; wired in and with the generator running, it is cold, and says so.
            Grant(bag, "bread", 2);
            OpResult stocked = InventoryTransfers.TryTransfer(bag, fridge.Storage, "bread", 2);
            yield return Seconds(1.5f);
            bool wired = s.World.PowerLinks.Any(l => l.Involves(fridge.Id));
            Check(stocked.Ok && wired && ColdStorage.IsCold(s.Content, fridge) && fridge.Storage.Count("bread") == 2,
                $"The fridge is wired to the grid and cold with bread in it ({fridge.Power?.Reason}; drawing {fridge.Power?.DemandWatts:0} W; generator {town.Gen.Generator.Status})");
            StructureView view = gc.Sync.StructureViewOf(fridge.Id);
            string prompt = view != null ? view.Prompt(gc) : "";
            Check(prompt.StartsWith("[E] Open Kitchen Fridge — cold"), $"The fridge says it is cold: \"{prompt}\"");
            yield return Seconds(0.5f);
            yield return Capture("21f_a_fridge_on_the_grid");

            // Emptied, it is packed up whole and its cable comes away with it.
            // Return the contents to the settlement crate before lifting the appliance.
            for (int i = 0; i < fridge.Storage.SlotCount; i++)
            {
                var stack = fridge.Storage.GetSlot(i);
                if (!stack.IsEmpty) InventoryTransfers.TryTransferSlot(fridge.Storage, i, town.Crate.Storage, stack.Quantity);
            }
            OpResult packed = s.Construction.PackUp(fridge, bag);
            Check(packed.Ok && bag.Count("kitchen_fridge") == 1 && !s.World.PowerLinks.Any(l => l.Involves(fridge.Id)),
                $"Emptied, the fridge is packed up with its cable ({packed.Message})");
            bag.TryRemove("kitchen_fridge", bag.Count("kitchen_fridge"));
            bag.TryRemove("bread", bag.Count("bread"));
            foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }
    }
}
