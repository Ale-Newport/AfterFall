using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>What one pull of the trigger did.</summary>
    public enum ShotOutcome
    {
        /// <summary>A round was fired.</summary>
        Fired,
        /// <summary>Nothing loaded: a click.</summary>
        Empty,
        /// <summary>It jammed (now, or it was already): clear it before it fires again.</summary>
        Jammed,
        /// <summary>The held item is not a firearm.</summary>
        NotAFirearm
    }

    /// <summary>A firearm's statistics with its fitted accessories applied.</summary>
    public struct ShotStats
    {
        public float Damage;
        public float Range;
        public float Accuracy;
        public int Pellets;
        public float Noise;
        public float Cooldown;
        public float ReloadSeconds;
        public bool Automatic;

        /// <summary>Metres lit by a fitted weapon light (0 without one).</summary>
        public float LightRadius;
    }

    /// <summary>
    /// The game rules of firearms, magazines and their accessories. They are kept abstract: a weapon holds rounds of
    /// one ammunition item (in itself or in an inserted magazine), each shot uses one, is heard far away, hits by
    /// distance and accuracy, and wears the weapon, which then jams more often. Every refusal says why
    /// (<see cref="OpResult"/>); item movement goes through the inventory so nothing appears or vanishes.
    /// </summary>
    public static class FirearmRules
    {
        /// <summary>A shot beyond this many times the range cannot hit.</summary>
        public const float MaxRangeFactor = 2f;

        /// <summary>Durability a shot takes off the weapon; firing never wears it below 1 (it jams instead).</summary>
        public const int WearPerShot = 1;

        /// <summary>Extra jam chance of a weapon worn right down (rises with the square of the wear).</summary>
        public const float WornJamChance = 0.25f;

        private static readonly IReadOnlyList<string> NoParts = Array.Empty<string>();

        public static int Rounds(ItemStack st) => st.State?.Rounds ?? 0;
        public static string InsertedMagazine(ItemStack st) => st.State?.Magazine;
        public static bool IsJammed(ItemStack st) => st.State != null && st.State.Jammed;
        public static IReadOnlyList<string> Parts(ItemStack st) => st.State?.Parts ?? NoParts;

        public static bool UsesMagazine(ItemDefinition gun) => gun?.Firearm != null && !string.IsNullOrEmpty(gun.Firearm.Magazine);

        /// <summary>Rounds it can hold now: its own capacity, or the inserted magazine's (0 when it takes one and has none).</summary>
        public static int Capacity(ItemDefinition def, ItemStack st, ItemCatalog items)
        {
            if (def?.Magazine != null) return def.Magazine.Capacity;
            if (def?.Firearm == null) return 0;
            if (!UsesMagazine(def)) return def.Firearm.Capacity;
            string mag = InsertedMagazine(st);
            return mag != null && items.TryGet(mag, out ItemDefinition m) && m.Magazine != null ? m.Magazine.Capacity : 0;
        }

        /// <summary>The round item a firearm or magazine takes.</summary>
        public static string AmmoOf(ItemDefinition def) => def?.Firearm != null ? def.Firearm.Ammo : def?.Magazine != null ? def.Magazine.Ammo : null;

        /// <summary>Whether <paramref name="part"/> fits <paramref name="gun"/>: the weapon has its slot and is of a kind it fits.</summary>
        public static bool Fits(ItemDefinition gun, ItemDefinition part, out string reason)
        {
            reason = "";
            if (gun?.Firearm == null || part?.Attachment == null)
            {
                reason = "Only accessories fit firearms.";
                return false;
            }
            if (gun.Firearm.Slots == null || Array.IndexOf(gun.Firearm.Slots, part.Attachment.Slot) < 0)
            {
                reason = $"The {gun.Name} has nowhere to fit a {part.Name}.";
                return false;
            }
            string[] fits = part.Attachment.Fits;
            if (fits != null && fits.Length > 0 && Array.IndexOf(fits, gun.Subcategory) < 0)
            {
                reason = $"A {part.Name} does not fit a {gun.Subcategory}.";
                return false;
            }
            return true;
        }

        /// <summary>The weapon's statistics with its accessories applied.</summary>
        public static ShotStats Stats(ItemDefinition gun, ItemStack st, ItemCatalog items)
        {
            FirearmStats f = gun.Firearm;
            var s = new ShotStats
            {
                Damage = f.Damage, Range = f.Range, Accuracy = f.Accuracy, Pellets = Math.Max(1, f.Pellets), Noise = f.Noise,
                Cooldown = f.Cooldown, ReloadSeconds = f.ReloadSeconds, Automatic = f.Automatic
            };
            foreach (string id in Parts(st))
            {
                if (!items.TryGet(id, out ItemDefinition p) || p.Attachment == null) continue;
                AttachmentStats a = p.Attachment;
                s.Range += a.Range;
                s.Accuracy += a.Accuracy;
                s.Cooldown *= a.Cooldown > 0f ? a.Cooldown : 1f;
                s.ReloadSeconds *= a.Reload > 0f ? a.Reload : 1f;
                s.LightRadius = Math.Max(s.LightRadius, a.LightRadius);
            }
            s.Accuracy = Math.Max(0.05f, Math.Min(0.98f, s.Accuracy));
            return s;
        }

        /// <summary>Chance to hit a target <paramref name="distance"/> metres away: full accuracy close in, less towards the range, falling to nothing at twice it.</summary>
        public static float HitChance(in ShotStats s, float distance)
        {
            if (distance > s.Range * MaxRangeFactor) return 0f;
            float k = distance <= s.Range ? 1f - 0.3f * (distance / Math.Max(0.1f, s.Range)) : 0.7f * (1f - (distance - s.Range) / Math.Max(0.1f, s.Range));
            return Math.Max(0f, Math.Min(0.98f, s.Accuracy * k));
        }

        /// <summary>Damage of a hit at <paramref name="distance"/>: full within the range, 60 % beyond it.</summary>
        public static float DamageAt(in ShotStats s, float distance) => distance <= s.Range ? s.Damage : s.Damage * 0.6f;

        /// <summary>Chance a shot jams: the weapon's own, plus more the more worn it is.</summary>
        public static float JamChance(ItemDefinition gun, ItemStack st)
        {
            float wear = gun.MaxDurability > 0 ? 1f - Math.Max(0f, Math.Min(1f, st.Durability / (float)gun.MaxDurability)) : 0f;
            return Math.Min(0.6f, gun.Firearm.JamChance + WornJamChance * wear * wear);
        }

        /// <summary>
        /// Pulls the trigger of the firearm in <paramref name="slot"/>: a loaded, working weapon uses a round and wears a
        /// little; a worn one may jam instead (the round stays), <paramref name="jamFactor"/> times as often. The caller
        /// applies hits and noise.
        /// </summary>
        public static ShotOutcome Shoot(Inventory inv, int slot, ItemCatalog items, DeterministicRandom rng, float jamFactor = 1f)
        {
            ItemStack st = inv.GetSlot(slot);
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition gun) || gun.Firearm == null) return ShotOutcome.NotAFirearm;
            if (IsJammed(st)) return ShotOutcome.Jammed;
            int rounds = Rounds(st);
            if (rounds <= 0) return ShotOutcome.Empty;
            ItemState state = st.State ?? ItemState.Default;
            if (rng.Chance(JamChance(gun, st) * jamFactor))
            {
                inv.SetSlotRaw(slot, st.WithState(state.WithJammed(true)));
                return ShotOutcome.Jammed;
            }
            int durability = gun.HasDurability ? Math.Max(1, st.Durability - WearPerShot) : st.Durability;
            inv.SetSlotRaw(slot, new ItemStack(st.ItemId, st.Quantity, durability, st.Tag, state.WithRounds(rounds - 1)));
            return ShotOutcome.Fired;
        }

        /// <summary>
        /// Readies the firearm in <paramref name="slot"/>: clears a jam; or, for a weapon that takes magazines, puts in the
        /// fullest magazine carried (the one inside goes back to the backpack) or tops up the inserted one from loose
        /// rounds; or loads loose rounds into a weapon that holds its own. With <paramref name="checkOnly"/> nothing
        /// changes: the result says whether it would do something (and why not), before the body starts the motion.
        /// </summary>
        public static OpResult Reload(Inventory inv, int slot, ItemCatalog items, bool checkOnly = false)
        {
            if (!Firearm(inv, slot, items, out ItemStack st, out ItemDefinition gun, out OpResult fail)) return fail;
            ItemState state = st.State ?? ItemState.Default;
            if (state.Jammed)
            {
                if (checkOnly) return OpResult.Success("");
                inv.SetSlotRaw(slot, st.WithState(state.WithJammed(false)));
                return OpResult.Success($"You clear the jam in the {gun.Name}.");
            }
            string ammo = gun.Firearm.Ammo;
            string ammoName = items.NameOf(ammo);
            if (!UsesMagazine(gun))
            {
                int room = gun.Firearm.Capacity - state.Rounds;
                if (room <= 0) return OpResult.Fail("full", $"The {gun.Name} is fully loaded.");
                int n = Math.Min(room, inv.Available(ammo));
                if (n <= 0) return OpResult.Fail("no_ammo", $"No {ammoName} to load.");
                if (checkOnly) return OpResult.Success("");
                if (!inv.TryRemove(ammo, n)) return OpResult.Fail("reserved", "Those rounds are set aside.");
                inv.SetSlotRaw(slot, inv.GetSlot(slot).WithState(state.WithRounds(state.Rounds + n)));
                return OpResult.Success($"Loaded {Names.Counted(n, ammoName)} ({state.Rounds + n}/{gun.Firearm.Capacity}).");
            }

            string magId = gun.Firearm.Magazine;
            string magName = items.NameOf(magId);
            int magCap = items.TryGet(magId, out ItemDefinition magDef) && magDef.Magazine != null ? magDef.Magazine.Capacity : 0;
            int inserted = state.Magazine != null ? state.Rounds : -1;
            int best = -1, bestRounds = Math.Max(0, inserted);
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack m = inv.GetSlot(i);
                if (i == slot || m.IsEmpty || m.ItemId != magId) continue;
                int r = Rounds(m);
                if (r > bestRounds) { best = i; bestRounds = r; }
            }
            if (best >= 0) return checkOnly ? OpResult.Success("") : Swap(inv, slot, best, items, gun);

            int loose = inv.Available(ammo);
            if (state.Magazine != null)
            {
                int room = magCap - state.Rounds;
                if (room <= 0) return OpResult.Fail("full", $"The {gun.Name} is fully loaded.");
                if (loose <= 0) return OpResult.Fail("no_ammo", $"No fuller {magName} and no {ammoName} to top it up.");
                int n = Math.Min(room, loose);
                if (checkOnly) return OpResult.Success("");
                if (!inv.TryRemove(ammo, n)) return OpResult.Fail("reserved", "Those rounds are set aside.");
                inv.SetSlotRaw(slot, inv.GetSlot(slot).WithState(state.WithRounds(state.Rounds + n)));
                return OpResult.Success($"Topped up the {magName}: {state.Rounds + n}/{magCap}.");
            }
            // No magazine in it and none loaded: fill an empty one from loose rounds and put it in.
            int empty = -1;
            for (int i = 0; i < inv.SlotCount && empty < 0; i++)
                if (i != slot && inv.GetSlot(i).ItemId == magId) empty = i;
            if (empty < 0) return OpResult.Fail("no_magazine", $"The {gun.Name} takes a {magName}, and you have none.");
            if (loose <= 0) return OpResult.Fail("no_ammo", $"No {ammoName} to load the {magName} with.");
            if (checkOnly) return OpResult.Success("");
            OpResult filled = LoadMagazine(inv, empty, items);
            if (!filled.Ok) return filled;
            return Swap(inv, slot, empty, items, gun);
        }

        /// <summary>Puts the magazine in <paramref name="magSlot"/> into the firearm, returning the one inside (if any) to the backpack.</summary>
        private static OpResult Swap(Inventory inv, int slot, int magSlot, ItemCatalog items, ItemDefinition gun)
        {
            ItemStack st = inv.GetSlot(slot);
            ItemState state = st.State ?? ItemState.Default;
            ItemStack taken = inv.TakeFromSlot(magSlot, 1);
            if (taken.IsEmpty) return OpResult.Fail("reserved", "That magazine is set aside.");
            if (state.Magazine != null && !inv.TryAdd(state.Magazine, 1, -1, MagazineState(state.Rounds)))
            {
                inv.TryAddStack(taken);
                return OpResult.Fail("inventory_full", "No room in the backpack for the magazine inside.");
            }
            int rounds = Rounds(taken);
            inv.SetSlotRaw(slot, inv.GetSlot(slot).WithState(state.WithMagazine(taken.ItemId, rounds)));
            return OpResult.Success($"Magazine in: {rounds}/{Capacity(gun, inv.GetSlot(slot), items)} in the {gun.Name}.");
        }

        /// <summary>Fills the magazine in <paramref name="slot"/> with loose rounds from the same inventory.</summary>
        public static OpResult LoadMagazine(Inventory inv, int slot, ItemCatalog items)
        {
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def) || def.Magazine == null) return OpResult.Fail("not_magazine", "That is not a magazine.");
            int rounds = Rounds(st);
            int room = def.Magazine.Capacity - rounds;
            if (room <= 0) return OpResult.Fail("full", $"The {def.Name} is full.");
            int n = Math.Min(room, inv.Available(def.Magazine.Ammo));
            if (n <= 0) return OpResult.Fail("no_ammo", $"No {items.NameOf(def.Magazine.Ammo)} to load.");
            if (!inv.TryRemove(def.Magazine.Ammo, n)) return OpResult.Fail("reserved", "Those rounds are set aside.");
            inv.SetSlotRaw(slot, inv.GetSlot(slot).WithState((st.State ?? ItemState.Default).WithRounds(rounds + n)));
            return OpResult.Success($"Loaded the {def.Name}: {rounds + n}/{def.Magazine.Capacity}.");
        }

        /// <summary>
        /// Unloads the firearm or magazine in <paramref name="slot"/>: a weapon's magazine comes out whole (with its rounds),
        /// otherwise the rounds go back to the backpack as loose rounds.
        /// </summary>
        public static OpResult Unload(Inventory inv, int slot, ItemCatalog items)
        {
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def) || (def.Firearm == null && def.Magazine == null))
                return OpResult.Fail("not_firearm", "Nothing to unload.");
            ItemState state = st.State ?? ItemState.Default;
            if (def.Firearm != null && state.Magazine != null)
            {
                if (!inv.TryAdd(state.Magazine, 1, -1, MagazineState(state.Rounds))) return OpResult.Fail("inventory_full", "No room in the backpack for the magazine.");
                inv.SetSlotRaw(slot, inv.GetSlot(slot).WithState(state.WithMagazine(null, 0)));
                return OpResult.Success($"Took the {items.NameOf(state.Magazine)} out ({Afterfall.Core.Counted.Of(state.Rounds, "round")}).");
            }
            if (state.Rounds <= 0) return OpResult.Fail("empty", $"The {def.Name} is not loaded.");
            string ammo = AmmoOf(def);
            if (inv.SpaceFor(ammo) < state.Rounds) return OpResult.Fail("inventory_full", "No room in the backpack for the rounds.");
            inv.SetSlotRaw(slot, st.WithState(state.WithRounds(0)));
            inv.TryAdd(ammo, state.Rounds);
            return OpResult.Success($"Unloaded {Names.Counted(state.Rounds, items.NameOf(ammo))}.");
        }

        /// <summary>Fits the accessory in <paramref name="partSlot"/> to the firearm in <paramref name="gunSlot"/> (one per slot).</summary>
        public static OpResult Attach(Inventory inv, int gunSlot, int partSlot, ItemCatalog items)
        {
            if (!Firearm(inv, gunSlot, items, out ItemStack gun, out ItemDefinition gunDef, out OpResult fail)) return fail;
            ItemStack part = partSlot >= 0 && partSlot < inv.SlotCount ? inv.GetSlot(partSlot) : ItemStack.Empty;
            if (part.IsEmpty || !items.TryGet(part.ItemId, out ItemDefinition partDef) || partDef.Attachment == null) return OpResult.Fail("not_part", "That is not a firearm accessory.");
            if (!Fits(gunDef, partDef, out string why)) return OpResult.Fail("does_not_fit", why);
            var parts = new List<string>(Parts(gun));
            foreach (string id in parts)
                if (items.TryGet(id, out ItemDefinition d) && d.Attachment != null && d.Attachment.Slot == partDef.Attachment.Slot)
                    return OpResult.Fail("slot_taken", $"The {gunDef.Name} already has a {d.Name} there.");
            if (inv.TakeFromSlot(partSlot, 1).IsEmpty) return OpResult.Fail("reserved", "That item is set aside.");
            parts.Add(partDef.Id);
            inv.SetSlotRaw(gunSlot, inv.GetSlot(gunSlot).WithState((gun.State ?? ItemState.Default).WithParts(parts)));
            return OpResult.Success($"Fitted the {partDef.Name} to the {gunDef.Name}.");
        }

        /// <summary>Takes accessory number <paramref name="index"/> off the firearm into the backpack.</summary>
        public static OpResult Detach(Inventory inv, int gunSlot, int index, ItemCatalog items)
        {
            if (!Firearm(inv, gunSlot, items, out ItemStack gun, out ItemDefinition gunDef, out OpResult fail)) return fail;
            var parts = new List<string>(Parts(gun));
            if (index < 0 || index >= parts.Count) return OpResult.Fail("missing", "Nothing fitted there.");
            string id = parts[index];
            if (!inv.TryAdd(id, 1)) return OpResult.Fail("inventory_full", "No room in the backpack.");
            parts.RemoveAt(index);
            inv.SetSlotRaw(gunSlot, inv.GetSlot(gunSlot).WithState((gun.State ?? ItemState.Default).WithParts(parts)));
            return OpResult.Success($"Took the {items.NameOf(id)} off the {gunDef.Name}.");
        }

        /// <summary>A short status for the item's detail and the HUD: "7/15 · red dot · jammed".</summary>
        public static string Describe(ItemDefinition def, ItemStack st, ItemCatalog items)
        {
            if (def?.Magazine != null) return $"{Rounds(st)}/{def.Magazine.Capacity} {items.NameOf(def.Magazine.Ammo)}";
            if (def?.Firearm == null) return "";
            var bits = new List<string>();
            int cap = Capacity(def, st, items);
            if (UsesMagazine(def) && InsertedMagazine(st) == null) bits.Add("no magazine");
            else bits.Add($"{Rounds(st)}/{cap} {items.NameOf(def.Firearm.Ammo)}");
            foreach (string p in Parts(st)) bits.Add(items.NameOf(p));
            if (IsJammed(st)) bits.Add("jammed");
            return string.Join(" · ", bits);
        }

        private static ItemState MagazineState(int rounds) => rounds > 0 ? new ItemState(rounds: rounds) : null;

        private static bool Firearm(Inventory inv, int slot, ItemCatalog items, out ItemStack st, out ItemDefinition def, out OpResult fail)
        {
            st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            def = null;
            fail = default;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out def) || def.Firearm == null)
            {
                fail = OpResult.Fail("not_firearm", "That is not a firearm.");
                return false;
            }
            return true;
        }
    }
}
