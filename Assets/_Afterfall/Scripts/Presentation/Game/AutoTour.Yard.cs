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
    /// The scripted tour's yard scene: an arched headstone, a birdbath and a wheelie bin set down near the settlement's
    /// crate; the headstone gives the colonist a place to remember the dead, the bin is solid but cheers nobody, and the
    /// prompt names the piece rather than the building it became. The survivor leaves the heaviest of what they carry in
    /// the crate to have room for each piece, and takes it back afterwards.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator YardScene(GameController gc, Settlement town)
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
            var pieces = new (string Id, Vector3 At, float Yaw)[]
            {
                ("arched_headstone", spot - side * 1.4f, face),
                ("birdbath", spot, 0f),
                ("wheelie_bin", spot + side * 1.5f, face),
            };
            var placed = new List<Structure>();
            var problems = new List<string>();
            var left = new List<ItemAmount>();
            foreach (var p in pieces)
            {
                left.AddRange(MakeRoom(s, bag, town.Crate.Storage, s.Content.Items.Get(p.Id).Weight));
                Grant(bag, p.Id, 1);
                OpResult r = gc.Build.FromItemAt(s.Content.Building(FurnitureRules.Placed), SlotOf(bag, p.Id), Ground(gc, p.At), p.Yaw, out Structure st);
                if (r.Ok && st != null) placed.Add(st);
                else problems.Add($"{p.Id}: {r.Message}");
                yield return Seconds(0.3f);
            }
            Check(placed.Count == pieces.Length, "Set down an arched headstone, a birdbath and a wheelie bin by the settlement" +
                (problems.Count > 0 ? " (" + string.Join("; ", problems) + ")" : ""));

            Structure bin = placed.FirstOrDefault(p => p.SourceItem == "wheelie_bin");
            StructureView binView = bin != null ? gc.Sync.StructureViewOf(bin.Id) : null;
            bool solid = binView != null && binView.GetComponentsInChildren<BoxCollider>().Any(b => !b.isTrigger);
            string prompt = binView != null ? binView.Prompt(gc) : "";
            Check(solid && prompt.StartsWith("Wheeled Trash Can"), $"The trash can is solid and named for what it is: \"{prompt}\"");

            StandAndLook(gc, spot + forward * 4.2f - side * 0.8f + Vector3.up * 0.3f, spot + Vector3.up * 0.5f);
            gc.CameraRig.Look(face + 180f + 10f, 16f);
            yield return Seconds(0.8f);
            yield return Capture("20zb_a_headstone_a_birdbath_and_a_bin");

            float start = Time.realtimeSinceStartup;
            string reason = ComfortStats.KindOf("memorials").Reason;
            while (Time.realtimeSinceStartup - start < P(4f) && !town.Mara.MoraleReasons.Any(m => m.Reason == reason)) yield return null;
            Check(town.Mara.MoraleReasons.Any(m => m.Reason == reason),
                $"The headstone gives {town.Mara.Name} {reason}: {string.Join(", ", town.Mara.MoraleReasons.Select(m => $"{m.Reason} {m.Points:+0;-0}"))}");
            foreach (Structure st in placed)
                if (s.World.Structures.ContainsKey(st.Id)) s.Construction.PackUp(st, bag);
            foreach (var p in pieces) bag.TryRemove(p.Id, bag.Count(p.Id));
            foreach (ItemAmount a in left) InventoryTransfers.TryTransfer(town.Crate.Storage, bag, a.ItemId, a.Quantity);
        }

        /// <summary>
        /// Leaves the heaviest stacks the survivor carries in <paramref name="store"/> until the bag has room for
        /// <paramref name="kg"/> more, as a survivor would before lifting something heavy; returns what was left there.
        /// </summary>
        private static List<ItemAmount> MakeRoom(GameSession s, Inventory bag, Inventory store, float kg, int freeSlots = 0)
        {
            var left = new List<ItemAmount>();
            while ((bag.MaxWeight > 0f && bag.TotalWeight + kg > bag.MaxWeight) ||
                (freeSlots > 0 && Enumerable.Range(0, bag.SlotCount).Count(i => bag.GetSlot(i).IsEmpty) < freeSlots))
            {
                int heaviest = -1;
                float most = 0f;
                for (int i = 0; i < bag.SlotCount; i++)
                {
                    ItemStack st = bag.GetSlot(i);
                    if (st.IsEmpty) continue;
                    float w = Inventory.StackWeight(s.Content.Items, st);
                    if (w <= most) continue;
                    most = w;
                    heaviest = i;
                }
                if (heaviest < 0) break;
                ItemStack h = bag.GetSlot(heaviest);
                string id = h.ItemId;
                int q = h.Quantity;
                if (!InventoryTransfers.TryTransferSlot(bag, heaviest, store, q).Ok) break;
                left.Add(new ItemAmount(id, q));
            }
            return left;
        }
    }
}
