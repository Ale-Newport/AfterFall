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
    /// The scripted tour's raised bed scene, after the workshop: a raised plant bed set down by the settlement's crate is a
    /// plot. A seed potato is planted in it and watered, and with the crop growing the bed will not be packed up. The crop is
    /// ripened (a tour shortcut), harvested, and the empty bed packed up again.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator RaisedBedScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            string[] handed = { "raised_plant_bed", "seed_potato", "water_bottle", "empty_bottle", "potato" };
            Dictionary<string, int> had = handed.ToDictionary(id => id, id => bag.Count(id));
            List<ItemAmount> left = MakeRoom(s, bag, town.Crate.Storage, s.Content.Items.Get("raised_plant_bed").Weight + 3f);

            // Open ground by the crate, the bed across the survivor's view.
            OpenGround(gc, town.Crate.Position.ToUnity(), out Vector3 open, out Vector3 forward);
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 spot = Ground(gc, open - forward * 3f);
            Vector3 stand = spot + forward * 2.2f;
            StandAndLook(gc, stand, spot);
            yield return Seconds(0.5f);
            float face = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            Grant(bag, "raised_plant_bed", 1);
            ItemDefinition item = s.Content.Items.Get("raised_plant_bed");
            OpResult set = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.BuildingOf(item.Furniture)), SlotOf(bag, "raised_plant_bed"), spot, face,
                out Structure bed);
            Check(set.Ok && bed != null && bed.DefId == FurnitureRules.PlacedPlanter && bed.Crop != null,
                $"Set down a raised plant bed by the settlement's crate, a plot to grow a crop in{(set.Ok ? "" : " (" + set.Message + ")")}");
            if (bed != null && bed.Crop != null)
            {
                yield return Seconds(0.5f);
                // Planted and watered, the bed will not come up with a crop growing in it.
                Grant(bag, "seed_potato", 1);
                Grant(bag, "water_bottle", 1);
                OpResult planted = s.PlantCrop(bed.Id, "seed_potato");
                OpResult watered = s.WaterCrop(bed.Id);
                OpResult early = s.Construction.PackUp(bed, bag);
                yield return Seconds(0.5f);
                StructureView view = gc.Sync.StructureViewOf(bed.Id);
                string prompt = view != null ? view.Prompt(gc) : "";
                Check(planted.Ok && watered.Ok && !early.Ok && bed.Crop.Planted && s.World.Structures.ContainsKey(bed.Id),
                    $"Planted a seed potato in the raised bed and watered it; with the crop in it, it stays ({early.Message}): \"{prompt}\"");

                bed.Crop.Growth = 0.8f; // tour shortcut: the potatoes most of the way grown, to be seen
                StandAndLook(gc, stand + side * 0.9f + Vector3.up * 0.3f, spot + Vector3.up * 0.6f);
                gc.CameraRig.Look(face + 180f - 25f, 24f);
                yield return Seconds(0.8f);
                yield return Capture("21l_potatoes_in_a_raised_bed");

                bed.Crop.Growth = 1f; // tour shortcut: ripen the crop so the harvest happens now
                int potatoes = bag.Count("potato");
                OpResult harvested = s.HarvestCrop(bed.Id);
                int got = bag.Count("potato") - potatoes;
                OpResult packed = s.Construction.PackUp(bed, bag);
                Check(harvested.Ok && got > 0 && packed.Ok && bag.Count("raised_plant_bed") == had["raised_plant_bed"] + 1,
                    $"Harvested {got} potatoes from the raised bed and packed it up again, empty ({harvested.Message} {packed.Message})");
            }

            // What the scene handed out is taken back; what was set aside comes out of the crate.
            foreach (string id in handed)
                if (bag.Count(id) > had[id]) bag.TryRemove(id, bag.Count(id) - had[id]);
            foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }
    }
}
