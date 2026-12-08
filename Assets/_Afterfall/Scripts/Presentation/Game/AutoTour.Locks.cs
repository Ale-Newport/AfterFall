using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's locks scene: two crates by the settlement; the survivor padlocks one with a keyed padlock (its
    /// key comes into the backpack and the settlement keeps out) and the other with a combination padlock (the settlement
    /// knows the code), cuts a copy of the key from a blank with a file, and the padlocks hang on the crates' fronts.
    /// Bolt cutters then cut the keyed padlock off.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator LocksScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            var before = new Dictionary<string, int>();
            foreach (KeyValuePair<string, int> kv in bag.Totals()) before[kv.Key] = kv.Value;

            Structure keyed = null, coded = null;
            yield return Construct(gc, "storage_crate", town.Site + new Vector3(-20f, 0f, -22f), x => keyed = x, 0f, 8f);
            if (keyed == null) yield break;
            yield return Construct(gc, "storage_crate", keyed.Position.ToUnity() + new Vector3(1.8f, 0f, 0f), x => coded = x, 1.6f, 6f, keyed.Yaw);
            if (coded == null) yield break;
            keyed.Storage.TryAdd("planks", 4);

            Grant(bag, "padlock", 1);
            Grant(bag, "combination_padlock", 1);
            Grant(bag, "key_blank", 1);
            Grant(bag, "file", 1);
            Grant(bag, "bolt_cutters", 1);

            yield return LockOn(gc, keyed, () => gc.FitPadlock(keyed.Id, SlotOf(bag, "padlock")));
            Check(keyed.Padlock == "padlock" && keyed.StorageLocked && LockRules.HasKey(bag, s.Content.Items, keyed.LockId) && !LockRules.ColonistsMayUse(keyed),
                $"Padlocked a crate: its key, labelled \"{keyed.LockId}\", is in the backpack, and the settlement keeps out of it");
            yield return LockOn(gc, coded, () => gc.FitPadlock(coded.Id, SlotOf(bag, "combination_padlock")));
            Check(coded.PadlockCode.Length == 3 && coded.StorageLocked && LockRules.ColonistsMayUse(coded),
                $"A combination padlock on the second crate: code {coded.PadlockCode}, which the settlement knows");

            int keySlot = -1;
            for (int i = 0; i < bag.SlotCount && keySlot < 0; i++)
                if (bag.GetSlot(i).Tag == keyed.LockId) keySlot = i;
            s.Player.NextActionTime = 0;
            OpResult copy = keySlot >= 0 ? s.CopyKey(keySlot) : OpResult.Fail("no_key", "the key did not come");
            int keys = 0;
            for (int i = 0; i < bag.SlotCount; i++)
                if (bag.GetSlot(i).Tag == keyed.LockId) keys += bag.GetSlot(i).Quantity;
            Check(copy.Ok && keys == 2 && bag.Count("key_blank") == 0, $"Cut a copy of the key from a blank with a file: {copy.Message}");

            bool hung = true;
            foreach (Structure c in new[] { keyed, coded })
            {
                StructureView view = gc.Sync.StructureViewOf(c.Id);
                Transform lockModel = view != null ? view.transform.Find("Padlock") : null;
                hung &= lockModel != null && lockModel.GetComponent<MeshFilter>()?.sharedMesh != null;
            }
            Check(hung, "Each padlock hangs on its crate's front");

            // Seen from in front: the two crates with their padlocks.
            Vector3 mid = (keyed.Position.ToUnity() + coded.Position.ToUnity()) * 0.5f;
            Quaternion rot = Quaternion.Euler(0f, keyed.Yaw, 0f);
            StandAndLook(gc, Ground(gc, mid + rot * new Vector3(0.4f, 0f, 2.4f)), mid + Vector3.up * 0.5f);
            yield return Seconds(0.8f);
            yield return Capture("20q_two_padlocked_crates");

            yield return LockOn(gc, keyed, () => gc.BreakPadlock(keyed.Id, SlotOf(bag, "bolt_cutters")));
            Check(!LockRules.Padlocked(keyed) && !keyed.StorageLocked && bag.Count("padlock") == 0,
                "Bolt cutters cut the keyed padlock off: the crate is open and the padlock ruined");

            // Leave the crates unlocked for the settlement and the backpack as it was.
            if (LockRules.Padlocked(coded))
            {
                s.Player.NextActionTime = 0;
                s.SetPadlock(coded.Id, false);
            }
            var extra = new List<KeyValuePair<string, int>>();
            foreach (KeyValuePair<string, int> kv in bag.Totals())
            {
                int was = before.TryGetValue(kv.Key, out int n) ? n : 0;
                if (kv.Value > was) extra.Add(new KeyValuePair<string, int>(kv.Key, kv.Value - was));
            }
            foreach (KeyValuePair<string, int> kv in extra) bag.TryRemove(kv.Key, kv.Value);
        }

        /// <summary>Stands in front of <paramref name="store"/> and works its lock: a hand to it, the change at the contact moment.</summary>
        private IEnumerator LockOn(GameController gc, Structure store, System.Func<OpResult> act)
        {
            Quaternion rot = Quaternion.Euler(0f, store.Yaw, 0f);
            Vector3 front = store.Position.ToUnity() + rot * new Vector3(0f, 0f, gc.Session.Content.Building(store.DefId).SizeZ * 0.5f + 0.75f);
            StandAndLook(gc, Ground(gc, front), store.Position.ToUnity() + Vector3.up * 0.6f);
            yield return null;
            gc.Session.Player.NextActionTime = 0;
            OpResult r = act();
            if (!r.Ok)
            {
                Line($"FAIL: working the lock on the {store.DefId}: {r.Message}");
                yield break;
            }
            yield return Seconds(1.6f);
        }
    }
}
