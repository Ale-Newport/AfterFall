using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Survival;

namespace Afterfall.Domain.Items
{
    /// <summary>A fluid that vessels hold (<c>fluids.json</c>). Effects are per litre drunk.</summary>
    public sealed class FluidDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";

        /// <summary>"water", "drink", "fuel", "oil", "paint", "chemical": what vessels accept it.</summary>
        public string Group { get; set; } = "drink";

        /// <summary>sRGB hex for the liquid in icons and models.</summary>
        public string Color { get; set; } = "#9CC4E4";

        public bool Drinkable { get; set; } = true;

        public float Thirst { get; set; }
        public float Hunger { get; set; }
        public float Health { get; set; }
        public float Stamina { get; set; }
        public float Warmth { get; set; }

        /// <summary>0..1 chance per drink of a stomach upset (untreated water).</summary>
        public float Sickness { get; set; }

        /// <summary>Boiling turns it into this fluid ("" = boiling changes nothing).</summary>
        public string BoilsTo { get; set; } = "";
    }

    /// <summary>
    /// Filling, pouring, drinking and boiling fluids held in <see cref="FluidContainerStats"/> vessels. Volumes are
    /// whole millilitres and always conserved: a pour moves exactly what leaves one vessel into the other.
    /// </summary>
    public static class FluidRules
    {
        /// <summary>The fluid groups that can mix in one vessel: only the same fluid.</summary>
        public static bool CanHold(ItemDefinition vessel, FluidDefinition fluid) =>
            vessel?.Fluid != null && fluid != null && vessel.Fluid.AcceptsGroup(fluid.Group);

        public static int Contents(ItemStack s) => s.State?.FluidMl ?? 0;
        public static string FluidOf(ItemStack s) => s.State?.Fluid;

        /// <summary>The state of a newly found or made vessel: its <see cref="FluidContainerStats.StartsWith"/> fluid.</summary>
        public static ItemState InitialState(ItemDefinition def)
        {
            if (def?.Fluid == null || string.IsNullOrEmpty(def.Fluid.StartsWith)) return null;
            int ml = def.Fluid.StartsMl > 0 ? Math.Min(def.Fluid.StartsMl, def.Fluid.CapacityMl) : def.Fluid.CapacityMl;
            return ItemState.Default.WithFluid(def.Fluid.StartsWith, ml);
        }

        /// <summary>Fills the vessel in <paramref name="slot"/> from an endless source (a lake, a pump, a tap).</summary>
        public static OpResult Fill(Inventory inv, int slot, FluidDefinition fluid, Dictionary<string, FluidDefinition> fluids)
        {
            if (!TryVessel(inv, slot, out ItemStack st, out ItemDefinition def, out OpResult fail)) return fail;
            if (!CanHold(def, fluid)) return OpResult.Fail("wrong_fluid", $"{def.Name} cannot hold {fluid?.Name ?? "that"}.");
            string held = FluidOf(st);
            if (held != null && held != fluid.Id)
                return OpResult.Fail("mixed", $"Empty the {Lower(Name(held, fluids))} out of the {def.Name} first.");
            int room = def.Fluid.CapacityMl - Contents(st);
            if (room <= 0) return OpResult.Fail("full", $"{def.Name} is already full.");
            inv.SetSlotRaw(slot, st.WithState((st.State ?? ItemState.Default).WithFluid(fluid.Id, Contents(st) + room)));
            return OpResult.Success($"Filled the {def.Name} with {Lower(fluid.Name)} ({def.Fluid.CapacityMl} ml).");
        }

        /// <summary>
        /// Pours up to <paramref name="ml"/> (≤ 0: as much as fits) from one vessel into another. Returns the
        /// millilitres moved in the message; nothing changes on failure.
        /// </summary>
        public static OpResult Pour(Inventory fromInv, int fromSlot, Inventory toInv, int toSlot, int ml,
            Dictionary<string, FluidDefinition> fluids, out int moved)
        {
            moved = 0;
            if (!TryVessel(fromInv, fromSlot, out ItemStack src, out ItemDefinition srcDef, out OpResult fail)) return fail;
            if (!TryVessel(toInv, toSlot, out ItemStack dst, out ItemDefinition dstDef, out fail)) return fail;
            if (ReferenceEquals(fromInv, toInv) && fromSlot == toSlot) return OpResult.Fail("same", "Pick another container to pour into.");
            string fluidId = FluidOf(src);
            if (fluidId == null) return OpResult.Fail("empty", $"The {srcDef.Name} is empty.");
            fluids.TryGetValue(fluidId, out FluidDefinition fluid);
            if (fluid == null || !CanHold(dstDef, fluid)) return OpResult.Fail("wrong_fluid", $"{dstDef.Name} cannot hold {Lower(Name(fluidId, fluids))}.");
            string there = FluidOf(dst);
            if (there != null && there != fluidId) return OpResult.Fail("mixed", $"The {dstDef.Name} holds {Lower(Name(there, fluids))}; empty it first.");
            int room = dstDef.Fluid.CapacityMl - Contents(dst);
            if (room <= 0) return OpResult.Fail("full", $"The {dstDef.Name} is full.");
            int amount = Math.Min(Contents(src), room);
            if (ml > 0) amount = Math.Min(amount, ml);
            ItemState srcState = src.State.WithFluid(fluidId, Contents(src) - amount);
            ItemState dstState = (dst.State ?? ItemState.Default).WithFluid(fluidId, Contents(dst) + amount);
            fromInv.SetSlotRaw(fromSlot, src.WithState(srcState));
            toInv.SetSlotRaw(toSlot, dst.WithState(dstState));
            moved = amount;
            return OpResult.Success($"Poured {amount} ml of {Lower(fluid.Name)} into the {dstDef.Name}.");
        }

        /// <summary>Empties a vessel onto the ground.</summary>
        public static OpResult Empty(Inventory inv, int slot, out int spilled)
        {
            spilled = 0;
            if (!TryVessel(inv, slot, out ItemStack st, out ItemDefinition def, out OpResult fail)) return fail;
            spilled = Contents(st);
            if (spilled <= 0) return OpResult.Fail("empty", $"The {def.Name} is already empty.");
            inv.SetSlotRaw(slot, st.WithState(st.State.WithFluid(null, 0)));
            return OpResult.Success($"Emptied the {def.Name}.");
        }

        /// <summary>
        /// Drinks one sip (<see cref="FluidContainerStats.SipMl"/>, or what is left) and applies the fluid's effects
        /// scaled by the volume. <paramref name="rng"/> decides a stomach upset from untreated water.
        /// </summary>
        public static OpResult Drink(Inventory inv, int slot, SurvivalState vitals, Dictionary<string, FluidDefinition> fluids,
            DeterministicRandom rng, out int drunk, float sicknessFactor = 1f)
        {
            drunk = 0;
            if (!TryVessel(inv, slot, out ItemStack st, out ItemDefinition def, out OpResult fail)) return fail;
            string fluidId = FluidOf(st);
            if (fluidId == null) return OpResult.Fail("empty", $"The {def.Name} is empty.");
            if (!fluids.TryGetValue(fluidId, out FluidDefinition fluid) || !fluid.Drinkable)
                return OpResult.Fail("not_drinkable", $"You cannot drink {Lower(Name(fluidId, fluids))}.");
            drunk = Math.Min(Contents(st), Math.Max(1, def.Fluid.SipMl));
            float litres = drunk / 1000f;
            SurvivalRules.Apply(vitals, new ConsumableEffect
            {
                Thirst = fluid.Thirst * litres,
                Hunger = fluid.Hunger * litres,
                Health = fluid.Health * litres,
                Stamina = fluid.Stamina * litres,
                Warmth = fluid.Warmth * litres
            });
            inv.SetSlotRaw(slot, st.WithState(st.State.WithFluid(fluidId, Contents(st) - drunk)));
            string msg = $"Drank {drunk} ml of {Lower(fluid.Name)}.";
            if (fluid.Sickness > 0f && rng != null && rng.Chance(Math.Min(1f, fluid.Sickness * sicknessFactor)))
            {
                FoodRules.Upset(vitals);
                msg += " Your stomach turns: it was not safe to drink.";
            }
            return OpResult.Success(msg);
        }

        /// <summary>Boils what a heatproof vessel holds (untreated water becomes safe).</summary>
        public static OpResult Boil(Inventory inv, int slot, Dictionary<string, FluidDefinition> fluids)
        {
            if (!TryVessel(inv, slot, out ItemStack st, out ItemDefinition def, out OpResult fail)) return fail;
            if (!def.Fluid.Heatproof) return OpResult.Fail("not_heatproof", $"The {def.Name} cannot go on a fire.");
            string fluidId = FluidOf(st);
            if (fluidId == null) return OpResult.Fail("empty", $"The {def.Name} is empty.");
            if (!fluids.TryGetValue(fluidId, out FluidDefinition fluid) || string.IsNullOrEmpty(fluid.BoilsTo))
                return OpResult.Fail("nothing_to_boil", $"Boiling {Lower(Name(fluidId, fluids))} changes nothing.");
            inv.SetSlotRaw(slot, st.WithState(st.State.WithFluid(fluid.BoilsTo, Contents(st))));
            return OpResult.Success($"Boiled the {Lower(fluid.Name)}: it is now {Lower(Name(fluid.BoilsTo, fluids))}.");
        }

        private static bool TryVessel(Inventory inv, int slot, out ItemStack st, out ItemDefinition def, out OpResult fail)
        {
            st = default;
            def = null;
            fail = default;
            if (inv == null || slot < 0 || slot >= inv.SlotsAtHand)
            {
                fail = OpResult.Fail("invalid", "Nothing there.");
                return false;
            }
            st = inv.GetSlot(slot);
            if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out def) || def.Fluid == null)
            {
                fail = OpResult.Fail("not_vessel", "That does not hold liquids.");
                return false;
            }
            if (inv.ReservedOutgoing(st.ItemId) > 0 && inv.Available(st.ItemId) < 1)
            {
                fail = OpResult.Fail("reserved", "Someone is about to take it.");
                return false;
            }
            return true;
        }

        private static string Name(string fluidId, Dictionary<string, FluidDefinition> fluids) =>
            fluidId != null && fluids != null && fluids.TryGetValue(fluidId, out FluidDefinition f) ? f.Name : fluidId ?? "nothing";

        private static string Lower(string s) => string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);
    }
}
