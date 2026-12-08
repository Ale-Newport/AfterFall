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
    /// The scripted tour's storage scene: a birch dresser with its mirror and a steel locker are set down by the
    /// settlement's crate; the dresser holds as many stacks as its item says, takes the planks put in it, is named for
    /// itself when looked at ("[E] Open Birch Dresser with Mirror"), is the settlement's to designate, and will not be
    /// packed up until it is emptied.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator StorageScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            RemoveZombies(gc);
            OpenGround(gc, town.Crate.Position.ToUnity(), out Vector3 open, out Vector3 forward);
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            Vector3 spot = Ground(gc, open - forward * 3f);
            float face = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            StandAndLook(gc, spot + forward * 4f, spot);
            yield return Seconds(0.5f);
            var pieces = new (string Id, Vector3 At)[]
            {
                ("birch_dresser", spot - side * 0.9f),
                ("steel_locker", spot + side * 0.7f),
            };
            var placed = new List<Structure>();
            var problems = new List<string>();
            var left = new List<ItemAmount>();
            foreach (var p in pieces)
            {
                left.AddRange(MakeRoom(s, bag, town.Crate.Storage, s.Content.Items.Get(p.Id).Weight));
                Grant(bag, p.Id, 1);
                OpResult r = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.PlacedStorage), SlotOf(bag, p.Id), Ground(gc, p.At), face, out Structure st);
                if (r.Ok && st != null) placed.Add(st);
                else problems.Add($"{p.Id}: {r.Message}");
                yield return Seconds(0.3f);
            }
            Check(placed.Count == pieces.Length && placed.All(p => p.DefId == FurnitureRules.PlacedStorage),
                "Set down a birch dresser with its mirror and a steel locker by the settlement" + (problems.Count > 0 ? " (" + string.Join("; ", problems) + ")" : ""));

            // The dresser holds what its item says and takes the planks put in it; it is the settlement's, and it is
            // named for itself.
            Structure dresser = placed.FirstOrDefault(p => p.SourceItem == "birch_dresser");
            FurnitureStats f = s.Content.Items.Get("birch_dresser").Furniture;
            Grant(bag, "planks", 4);
            OpResult stored = dresser?.Storage != null ? InventoryTransfers.TryTransfer(bag, dresser.Storage, "planks", 4) : OpResult.Fail("missing", "no dresser");
            StructureView view = dresser != null ? gc.Sync.StructureViewOf(dresser.Id) : null;
            string prompt = view != null ? view.Prompt(gc) : "";
            OpResult designated = dresser != null ? s.SetStorageAccepts(dresser.Id, ItemCategory.Construction, true) : OpResult.Fail("missing", "no dresser");
            Check(stored.Ok && dresser.Storage.SlotCount == f.Slots && dresser.Storage.Count("planks") == 4 && !dresser.IsGear && designated.Ok
                  && prompt.StartsWith("[E] Open Birch Dresser with Mirror"),
                $"The dresser holds {dresser?.Storage?.SlotCount ?? 0} stacks and the planks put in it, and is the settlement's: \"{prompt}\"");

            StandAndLook(gc, spot + forward * 3.6f + side * 0.6f + Vector3.up * 0.3f, spot + Vector3.up * 0.8f);
            gc.CameraRig.Look(face + 180f - 8f, 12f);
            yield return Seconds(0.8f);
            yield return Capture("20zc_a_dresser_and_a_locker");

            // With the planks in it, the dresser will not come up; emptied, it does.
            OpResult full = dresser != null ? s.Construction.PackUp(dresser, bag) : OpResult.Fail("missing", "no dresser");
            if (dresser?.Storage != null)
            {
                InventoryTransfers.TryTransfer(dresser.Storage, bag, "planks", dresser.Storage.Count("planks"));
                // Anything a colonist put away in it meanwhile goes back to the crate.
                InventoryTransfers.TransferAll(dresser.Storage, town.Crate.Storage);
            }
            OpResult empty = dresser != null ? s.Construction.PackUp(dresser, bag) : OpResult.Fail("missing", "no dresser");
            Check(!full.Ok && empty.Ok && bag.Count("birch_dresser") == 1,
                $"Packing up the dresser is refused while it holds the planks ({full.Message}) and done once it is emptied ({empty.Message})");
            foreach (Structure st in placed)
                if (s.World.Structures.ContainsKey(st.Id)) s.Construction.PackUp(st, bag);
            foreach (var p in pieces) bag.TryRemove(p.Id, bag.Count(p.Id));
            bag.TryRemove("planks", Mathf.Min(4, bag.Count("planks")));
            foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }
    }
}
