using System;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>A padlock (<see cref="LockRules"/>): opened by the key that comes with it, or by a code.</summary>
    public sealed class PadlockStats
    {
        /// <summary>"keyed" (its key comes with it) or "combination" (whoever knows the code opens it: the survivor and the settlement).</summary>
        public string Kind { get; set; } = LockRules.Keyed;

        /// <summary>A hardened shackle: bolt cutters wear twice as much cutting it.</summary>
        public bool Hardened { get; set; }
    }

    /// <summary>A key: its <see cref="ItemStack.Tag"/> names the lock it opens. A blank has no tag yet: it is cut into a copy.</summary>
    public sealed class KeyStats
    {
        /// <summary>A key blank, cut with a file into a copy of another key.</summary>
        public bool Blank { get; set; }
    }

    /// <summary>Something thin and stiff enough to slip a door's spring latch (a credit card).</summary>
    public sealed class LatchStats
    {
        /// <summary>0..1: the chance one try slips the latch.</summary>
        public float Chance { get; set; } = 0.35f;
    }

    /// <summary>
    /// Locks and keys. A padlock goes on a storage structure (a crate, a chest, a locker) or a door without a lock of its
    /// own: the structure gets a lock name ("padlock 3"), and a keyed padlock's key, tagged with it, goes into the backpack.
    /// A padlocked store or door opens for whoever holds the key (any key item: a door key, a car key, a copy) or knows the
    /// code; the settlement's colonists know a combination, but a keyed padlock keeps them out unless one carries its key.
    /// Bolt cutters cut any padlock off, ruining it; a crowbar prises a padlock's hasp off, noisily. A credit card slips the
    /// spring latch of a locked door with its own lock now and then. A key blank and a file make a copy of a key.
    /// </summary>
    public static class LockRules
    {
        public const string Keyed = "keyed";
        public const string Combination = "combination";

        /// <summary>The tool action that cuts a padlock's shackle (bolt cutters).</summary>
        public const string CutAction = "cut_lock";

        /// <summary>The tool action that prises a padlock's hasp off (a crowbar).</summary>
        public const string PryAction = "pry";

        /// <summary>The tool action that cuts a key blank into a copy (a file).</summary>
        public const string CopyAction = "file";

        /// <summary>The item a cut or prised padlock leaves, if the content has it.</summary>
        public const string ScrapItem = "scrap_metal";

        /// <summary>Seconds of work: fitting or taking off a padlock, cutting one, prising one, a try at a latch, copying a key.</summary>
        public const float FitSeconds = 2f, CutSeconds = 3f, PrySeconds = 4f, SlipSeconds = 4f, CopySeconds = 6f;

        /// <summary>The world fixture that may be found padlocked, the padlock on it, and how often (from the fixture's own stream).</summary>
        public const string LockerFixture = "loot_locker";
        public const string LockerPadlock = "padlock";
        public const float LockerPadlockChance = 0.3f;

        /// <summary>How far a prised hasp is heard, in metres.</summary>
        public const float PryNoise = 25f;

        public static bool IsPadlock(ItemDefinition d) => d?.Padlock != null;
        public static bool IsKey(ItemDefinition d) => d?.Key != null && !d.Key.Blank;
        public static bool IsBlank(ItemDefinition d) => d?.Key != null && d.Key.Blank;
        public static bool IsLatchSlip(ItemDefinition d) => d?.Latch != null;

        /// <summary>Whether a structure carries a padlock.</summary>
        public static bool Padlocked(Structure s) => s != null && !string.IsNullOrEmpty(s.Padlock);

        /// <summary>Whether a padlock (or a door's own lock) is locked shut.</summary>
        public static bool IsLocked(Structure s, BuildingDefinition def) =>
            def != null && def.IsDoor ? s.DoorLocked : s.StorageLocked;

        /// <summary>Whether the padlock on it is a combination the survivor and the settlement know.</summary>
        public static bool KnowsCode(Structure s) => Padlocked(s) && !string.IsNullOrEmpty(s.PadlockCode);

        /// <summary>Whether <paramref name="inv"/> holds a key (any key item) tagged with <paramref name="lockId"/>.</summary>
        public static bool HasKey(Inventory inv, ItemCatalog items, string lockId)
        {
            if (inv == null || string.IsNullOrEmpty(lockId)) return false;
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || st.Tag != lockId) continue;
                if (items != null && items.TryGet(st.ItemId, out ItemDefinition d) ? IsKey(d) : st.ItemId == DoorRules.KeyItem) return true;
            }
            return false;
        }

        /// <summary>Whether someone with <paramref name="keys"/> can open the structure's lock (its key, or a code they know).</summary>
        public static bool CanOpen(Structure s, Inventory keys, ItemCatalog items) =>
            KnowsCode(s) || HasKey(keys, items, s.LockId);

        /// <summary>Whether the settlement's colonists may take from or put into a store: not while a keyed padlock holds it shut.</summary>
        public static bool ColonistsMayUse(Structure s) => !s.StorageLocked || KnowsCode(s);

        /// <summary>Why a padlock cannot go on the structure, or "".</summary>
        public static string FitProblem(Structure s, BuildingDefinition def)
        {
            if (s == null || def == null) return "There is nothing there to padlock.";
            if (!s.IsComplete) return $"Finish building the {def.Name.ToLowerInvariant()} first.";
            if (Padlocked(s)) return $"The {def.Name.ToLowerInvariant()} already has a padlock on it.";
            if (def.IsDoor)
            {
                if (!string.IsNullOrEmpty(s.LockId)) return $"The {def.Name.ToLowerInvariant()} has a lock of its own.";
                if (DoorRules.IsBroken(s, def)) return $"The {def.Name.ToLowerInvariant()} is broken off its hinges.";
                if (s.DoorOpen) return "Close the door before padlocking it.";
                return "";
            }
            if (s.Storage == null || s.Machine != null) return $"A padlock does not go on a {def.Name.ToLowerInvariant()}: only on a door or a store.";
            return "";
        }

        /// <summary>
        /// Puts the padlock in <paramref name="slot"/> on the structure and locks it. A keyed padlock's key, tagged with the new
        /// lock's name, goes into the backpack; a combination gets a three-digit code rolled from <paramref name="rng"/>.
        /// </summary>
        public static OpResult Fit(WorldState w, Structure s, BuildingDefinition def, Inventory bag, int slot, DeterministicRandom rng)
        {
            string problem = FitProblem(s, def);
            if (problem.Length > 0) return OpResult.Fail("cannot_fit", problem);
            ItemStack st = slot >= 0 && slot < bag.SlotCount ? bag.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !bag.Catalog.TryGet(st.ItemId, out ItemDefinition item) || !IsPadlock(item)) return OpResult.Fail("not_padlock", "That is not a padlock.");
            bool combination = item.Padlock.Kind == Combination;
            // The key goes where the padlock was, so there is always room for it.
            bag.TakeFromSlot(slot, 1);
            w.PadlocksFitted++;
            s.Padlock = item.Id;
            s.LockId = $"padlock {w.PadlocksFitted}";
            s.PadlockCode = combination ? rng.Range(0, 1000).ToString("000") : "";
            if (def.IsDoor) s.DoorLocked = true;
            else s.StorageLocked = true;
            s.Touched = true;
            string what = def.Name.ToLowerInvariant();
            if (combination) return OpResult.Success($"Padlocked the {what}. The code is {s.PadlockCode}; your people know it.");
            bag.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, s.LockId));
            return OpResult.Success($"Padlocked the {what}. Its key, labeled \"{AddressWords.Shown(s.LockId)}\", is in your backpack.");
        }

        /// <summary>Locks or unlocks a padlock already on the structure (its key, or the code).</summary>
        public static OpResult SetLocked(Structure s, BuildingDefinition def, Inventory keys, bool locked)
        {
            if (!Padlocked(s)) return OpResult.Fail("no_padlock", "There is no padlock on it.");
            if (IsLocked(s, def) == locked) return OpResult.Success(locked ? "Already locked." : "Already unlocked.");
            if (locked && def.IsDoor && s.DoorOpen) return OpResult.Fail("open", "Close the door before locking it.");
            if (!CanOpen(s, keys, keys?.Catalog)) return OpResult.Fail("no_key", $"You need the key to {AddressWords.Shown(s.LockId)}.");
            if (def.IsDoor) s.DoorLocked = locked;
            else s.StorageLocked = locked;
            s.Touched = true;
            string what = def.Name.ToLowerInvariant();
            return OpResult.Success(locked ? $"Locked the padlock on the {what}." : $"Unlocked the padlock on the {what}; it hangs open.");
        }

        /// <summary>Takes an open padlock off with its key or code: the padlock back in the backpack, its key with it.</summary>
        public static OpResult TakeOff(Structure s, BuildingDefinition def, Inventory bag)
        {
            if (!Padlocked(s)) return OpResult.Fail("no_padlock", "There is no padlock on it.");
            if (!CanOpen(s, bag, bag.Catalog)) return OpResult.Fail("no_key", $"You need the key to {AddressWords.Shown(s.LockId)}, or bolt cutters.");
            if (bag.SpaceFor(s.Padlock) < 1) return OpResult.Fail("inventory_full", "No room in your backpack for the padlock.");
            string lockId = s.LockId;
            bag.TryAdd(s.Padlock, 1);
            RemoveKeys(bag, lockId);
            string name = bag.Catalog.NameOf(s.Padlock).ToLowerInvariant();
            Clear(s, def);
            return OpResult.Success($"Took the {name} off the {def.Name.ToLowerInvariant()}.");
        }

        /// <summary>
        /// Cuts the padlock off with bolt cutters (or prises its hasp off with a crowbar): no key needed, the padlock is ruined
        /// and the tool wears (twice on a hardened shackle). A door's own lock has no shackle to cut.
        /// </summary>
        public static OpResult Break(Structure s, BuildingDefinition def, Inventory bag, ToolRef tool, bool pry)
        {
            if (s == null || def == null) return OpResult.Fail("missing", "There is nothing there.");
            if (!Padlocked(s))
                return OpResult.Fail("no_padlock", !string.IsNullOrEmpty(s.LockId) && s.DoorLocked
                    ? "That is the door's own lock: there is no shackle to cut. Find its key, or force the door."
                    : "There is no padlock on it.");
            if (!tool.Found) return OpResult.Fail("no_tool", pry ? "You need a crowbar to pry the hasp off." : "You need bolt cutters.");
            bool hardened = bag.Catalog.TryGet(s.Padlock, out ItemDefinition padlock) && padlock.Padlock != null && padlock.Padlock.Hardened;
            bool broke = ToolActions.Wear(tool);
            if (hardened && !broke) broke = ToolActions.Wear(tool);
            string name = padlock?.Name.ToLowerInvariant() ?? "padlock";
            if (bag.Catalog.Contains(ScrapItem)) bag.AddUpTo(ScrapItem, 1);
            Clear(s, def);
            string how = pry ? $"Pried the {name}'s hasp off the {def.Name.ToLowerInvariant()}" : $"Cut the {name} off the {def.Name.ToLowerInvariant()}";
            return OpResult.Success(how + (broke ? "; the tool gave out doing it." : "."));
        }

        /// <summary>
        /// One try at slipping the spring latch of a locked door with its own lock with a card from <paramref name="slot"/>: it
        /// opens on a roll of <paramref name="rng"/> under the card's chance (plus <paramref name="skill"/>); each try wears the card.
        /// </summary>
        public static OpResult Slip(Structure s, BuildingDefinition def, Inventory bag, int slot, DeterministicRandom rng, float skill = 0f)
        {
            if (s == null || def == null || !def.IsDoor) return OpResult.Fail("not_door", "A card only slips a door's latch.");
            ItemStack st = slot >= 0 && slot < bag.SlotCount ? bag.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !bag.Catalog.TryGet(st.ItemId, out ItemDefinition card) || !IsLatchSlip(card)) return OpResult.Fail("not_card", "That will not slip a latch.");
            if (Padlocked(s)) return OpResult.Fail("padlock", "A padlock has no latch to slip. Bolt cutters would do it.");
            if (!s.DoorLocked) return OpResult.Fail("unlocked", "It is not locked.");
            if (DoorRules.IsBroken(s, def)) return OpResult.Fail("broken", "The door is broken off its hinges.");
            bool opened = rng.NextFloat() < card.Latch.Chance + skill;
            bool bent = card.HasDurability && bag.Wear(slot, 1);
            string name = card.Name.ToLowerInvariant();
            if (!opened) return OpResult.Fail("latch_held", bent ? $"The latch held, and the {name} bent beyond use." : $"The latch held. Try the {name} again.");
            s.DoorLocked = false;
            s.Touched = true;
            return OpResult.Success($"Slipped the latch of {DoorRules.LockName(s)} with the {name}" + (bent ? "; the card is bent beyond use." : "."));
        }

        /// <summary>
        /// Cuts a key blank from the backpack or the worn bag into a copy of the key in <paramref name="keySlot"/> with a file, or
        /// at a key cutting machine with power (<paramref name="machine"/>, <see cref="FurnitureRules.KeyCutterStation"/>), which needs none.
        /// </summary>
        public static OpResult CopyKey(Inventory bag, int keySlot, ToolRef file, bool machine = false)
        {
            ItemStack key = keySlot >= 0 && keySlot < bag.SlotCount ? bag.GetSlot(keySlot) : ItemStack.Empty;
            if (key.IsEmpty || !bag.Catalog.TryGet(key.ItemId, out ItemDefinition def) || !IsKey(def) || string.IsNullOrEmpty(key.Tag))
                return OpResult.Fail("not_key", "Choose a key to copy.");
            int blank = -1;
            for (int i = 0; i < bag.SlotsAtHand && blank < 0; i++)
                if (!bag.GetSlot(i).IsEmpty && bag.Catalog.TryGet(bag.GetSlot(i).ItemId, out ItemDefinition b) && IsBlank(b)) blank = i;
            if (blank < 0) return OpResult.Fail("no_blank", "You need a key blank to cut the copy from.");
            if (!machine && !file.Found) return OpResult.Fail("no_tool", "You need a file, or a key cutting machine with power, to cut the copy.");
            int stacks = bag.SlotsAtHand;
            ItemStack taken = bag.TakeFromSlot(blank, 1);
            if (taken.IsEmpty) return OpResult.Fail("reserved", "The key blank is set aside.");
            if (!bag.TryAddStack(new ItemStack(key.ItemId, 1, 0, key.Tag)))
            {
                bag.PutBack(taken);
                return OpResult.Fail("inventory_full", "No room for the copy.");
            }
            if (!machine)
            {
                // With the last blank gone out of the bag, a file behind it there has moved up.
                if (ReferenceEquals(file.Inventory, bag) && blank < file.Slot && bag.SlotsAtHand < stacks) file.Slot--;
                ToolActions.Wear(file);
            }
            return OpResult.Success($"Cut a copy of the key to {AddressWords.Shown(key.Tag)}" + (machine ? " on the key cutting machine." : "."));
        }

        /// <summary>The padlock's state in words for the storage window or a door's prompt: "padlocked (key)", "padlocked, code 427".</summary>
        public static string Describe(Structure s, BuildingDefinition def, ItemCatalog items)
        {
            if (!Padlocked(s)) return "";
            string name = items != null ? items.NameOf(s.Padlock) : "Padlock";
            string state = IsLocked(s, def) ? "locked" : "open";
            return KnowsCode(s) ? $"{name}, {state} (code {s.PadlockCode})" : $"{name}, {state} ({AddressWords.Shown(s.LockId)})";
        }

        private static void Clear(Structure s, BuildingDefinition def)
        {
            s.Padlock = "";
            s.PadlockCode = "";
            s.LockId = "";
            if (def.IsDoor) s.DoorLocked = false;
            s.StorageLocked = false;
            s.Touched = true;
        }

        private static void RemoveKeys(Inventory bag, string lockId)
        {
            // From the last on: what lies in a worn bag moves up when something before it goes.
            for (int i = bag.SlotsAtHand - 1; i >= 0; i--)
            {
                ItemStack st = bag.GetSlot(i);
                if (!st.IsEmpty && st.Tag == lockId && bag.Catalog.TryGet(st.ItemId, out ItemDefinition d) && IsKey(d)) bag.TakeFromSlot(i, st.Quantity);
            }
        }
    }
}
