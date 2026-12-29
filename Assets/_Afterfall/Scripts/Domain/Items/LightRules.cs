using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Hand-held lights: switched on and off (a candle, torch or oil lantern is lit with a flame instead), they drain
    /// their battery or fuel over game time while on, go out when spent (a candle or torch is then gone), and are
    /// refilled with their refill item. The brightest one carried lights the survivor's surroundings, which also lets
    /// the infected see the survivor at night as if it were day (<see cref="Radius"/>).
    /// </summary>
    public static class LightRules
    {
        public static bool IsOn(ItemStack st) => st.State != null && st.State.On;
        public static float Spent(ItemStack st) => st.State?.Spent ?? 0f;

        /// <summary>Game hours of light left in it.</summary>
        public static float HoursLeft(ItemDefinition def, ItemStack st) => def?.Light == null ? 0f : def.Light.Hours * (1f - Spent(st));

        /// <summary>
        /// Switches the light in <paramref name="slot"/> on or off. Lighting a flame light takes a flame: a fire starter
        /// carried (one of its uses) or another light already burning; wet weather can blow it out.
        /// </summary>
        public static OpResult Toggle(Inventory inv, int slot, ItemCatalog items, DeterministicRandom rng, float wet01)
        {
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def) || def.Light == null) return OpResult.Fail("not_light", "That is not a light.");
            ItemState state = st.State ?? ItemState.Default;
            if (state.On)
            {
                inv.SetSlotRaw(slot, st.WithState(state.WithOn(false)));
                return OpResult.Success(def.Light.NeedsFlame ? $"You put out the {def.Name}." : $"You switch off the {def.Name}.");
            }
            if (state.Spent >= 1f)
            {
                string refill = string.IsNullOrEmpty(def.Light.Refill) ? "" : $" Refill it with {items.NameOf(def.Light.Refill)}.";
                return OpResult.Fail("spent", (def.Light.Power == "battery" ? $"The {def.Name}'s batteries are flat." : $"The {def.Name} is out of fuel.") + refill);
            }
            string with = "";
            if (def.Light.NeedsFlame)
            {
                int flame = FireStartRules.FindFlame(inv, items, -1, slot);
                if (flame < 0) return OpResult.Fail("no_flame", $"You need matches, a lighter or another flame to light the {def.Name}.");
                with = items.NameOf(inv.GetSlot(flame).ItemId);
                if (!FireStartRules.Strike(inv, flame, items, rng, wet01, out string failed)) return OpResult.Fail("did_not_catch", failed);
                st = inv.GetSlot(slot);
                state = st.State ?? ItemState.Default;
            }
            inv.SetSlotRaw(slot, st.WithState(state.WithOn(true)));
            return OpResult.Success(def.Light.NeedsFlame ? $"You light the {def.Name} with the {with}." : $"You switch on the {def.Name}.");
        }

        /// <summary>
        /// Refills a light, a fire starter or a radio with its refill item (one used up), back to full; a camera is loaded
        /// with a new roll of film.
        /// </summary>
        public static OpResult Refill(Inventory inv, int slot, ItemCatalog items)
        {
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def)) return OpResult.Fail("empty", "Nothing there.");
            bool camera = def.Camera != null;
            string refill = def.Light?.Refill ?? def.FireStarter?.Refill ?? def.Radio?.Refill ?? def.Camera?.Film ?? (def.Tool?.Charges > 0 ? def.Tool.Recharge : null);
            if (string.IsNullOrEmpty(refill))
                return OpResult.Fail("not_refillable", camera ? $"The {def.Name} takes no new film." : $"The {def.Name} cannot be refilled.");
            ItemState state = st.State ?? ItemState.Default;
            if (state.Spent <= 0f) return OpResult.Fail("full", camera ? $"The {def.Name} has a fresh roll in it." : $"The {def.Name} is full.");
            if (inv.Available(refill) <= 0) return OpResult.Fail("no_refill", $"You need {items.NameOf(refill)} to {(camera ? "load" : "refill")} it.");
            if (!inv.TryRemove(refill, 1)) return OpResult.Fail("reserved", "That is set aside.");
            inv.SetSlotRaw(slot, inv.GetSlot(slot).WithState(state.WithSpent(0f)));
            return OpResult.Success(camera ? $"Loaded the {def.Name} with a new {items.NameOf(refill)}." : $"Refilled the {def.Name} with {items.NameOf(refill)}.");
        }

        /// <summary>
        /// Drains every light that is on in <paramref name="inv"/> by <paramref name="gameHours"/>. A spent light goes out;
        /// a candle or torch burns away. What went out is added to <paramref name="messages"/>.
        /// </summary>
        public static void Tick(Inventory inv, ItemCatalog items, double gameHours, List<string> messages)
        {
            if (inv == null || gameHours <= 0) return;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !IsOn(st) || !items.TryGet(st.ItemId, out ItemDefinition def) || def.Light == null) continue;
                float spent = st.State.Spent + (float)(gameHours / Math.Max(0.01f, def.Light.Hours));
                if (spent < 1f)
                {
                    inv.SetSlotRaw(i, st.WithState(st.State.WithSpent(spent)));
                    continue;
                }
                if (def.Light.BurnsAway)
                {
                    inv.SetSlotRaw(i, ItemStack.Empty);
                    messages?.Add($"Your {def.Name} has burned away.");
                }
                else
                {
                    inv.SetSlotRaw(i, st.WithState(st.State.WithSpent(1f).WithOn(false)));
                    messages?.Add(def.Light.Power == "battery" ? $"Your {def.Name} dies: the batteries are flat." : $"Your {def.Name} goes out: it is out of fuel.");
                }
            }
        }

        /// <summary>
        /// Metres lit around the survivor: the brightest light switched on in <paramref name="inv"/>, or the weapon
        /// light on the firearm held in <paramref name="heldSlot"/>.
        /// </summary>
        public static float Radius(Inventory inv, ItemCatalog items, int heldSlot)
        {
            if (inv == null) return 0f;
            float best = 0f;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def)) continue;
                if (def.Light != null && IsOn(st)) best = Math.Max(best, def.Light.Radius);
                else if (i == heldSlot && def.Firearm != null) best = Math.Max(best, FirearmRules.Stats(def, st, items).LightRadius);
            }
            return best;
        }

        /// <summary>The light (or held firearm with a weapon light) that gives <see cref="Radius"/>; -1 when none is on.</summary>
        public static int Brightest(Inventory inv, ItemCatalog items, int heldSlot)
        {
            int slot = -1;
            float best = 0f;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def)) continue;
                float r = def.Light != null && IsOn(st) ? def.Light.Radius : i == heldSlot && def.Firearm != null ? FirearmRules.Stats(def, st, items).LightRadius : 0f;
                if (r > best)
                {
                    best = r;
                    slot = i;
                }
            }
            return slot;
        }

        /// <summary>"On · 6.5 h left" for the item's detail.</summary>
        public static string Describe(ItemDefinition def, ItemStack st, ItemCatalog items)
        {
            if (def?.Light == null) return "";
            string power = def.Light.Power == "battery" ? "battery" : def.Light.Power == "flame" ? "burns" : "fuel";
            string refill = string.IsNullOrEmpty(def.Light.Refill) ? "" : $" · refill: {items.NameOf(def.Light.Refill)}";
            return $"{(IsOn(st) ? (def.Light.NeedsFlame ? "Lit" : "On") : "Off")} · lights {def.Light.Radius:0} m · {power} {HoursLeft(def, st):0.#}/{def.Light.Hours:0.#} h{refill}";
        }
    }

    /// <summary>
    /// Making a flame: matches, lighters and a blowtorch light campfires and flame lights. Each try uses one of the
    /// starter's uses (rain and wind can blow it out); an empty match box is thrown away, an empty lighter can be
    /// refilled. A light already burning (a candle, a torch) lights another flame without using anything.
    /// </summary>
    public static class FireStartRules
    {
        public static int UsesLeft(ItemDefinition def, ItemStack st) =>
            def?.FireStarter == null ? 0 : (int)Math.Round(def.FireStarter.Uses * (1f - (st.State?.Spent ?? 0f)));

        /// <summary>
        /// The flame to use: the preferred slot when it can give one, else a fire starter with uses left (the one with
        /// the fewest uses first, so boxes get finished), else a burning flame light. -1 when there is none.
        /// </summary>
        public static int FindFlame(Inventory inv, ItemCatalog items, int preferSlot = -1, int exceptSlot = -1)
        {
            if (preferSlot >= 0 && preferSlot != exceptSlot && GivesFlame(inv, preferSlot, items)) return preferSlot;
            int best = -1, bestUses = int.MaxValue, lit = -1;
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                if (i == exceptSlot) continue;
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def)) continue;
                int uses = UsesLeft(def, st);
                if (def.FireStarter != null && uses > 0 && uses < bestUses)
                {
                    best = i;
                    bestUses = uses;
                }
                else if (lit < 0 && def.Light != null && def.Light.NeedsFlame && LightRules.IsOn(st)) lit = i;
            }
            return best >= 0 ? best : lit;
        }

        public static bool GivesFlame(Inventory inv, int slot, ItemCatalog items)
        {
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def)) return false;
            return UsesLeft(def, st) > 0 || (def.Light != null && def.Light.NeedsFlame && LightRules.IsOn(st));
        }

        /// <summary>
        /// Tries to make a flame with the item in <paramref name="slot"/>. A fire starter uses one use whether or not it
        /// catches; <paramref name="wet01"/> (rain on an exposed spot) lowers the chance. Returns whether it caught.
        /// </summary>
        public static bool Strike(Inventory inv, int slot, ItemCatalog items, DeterministicRandom rng, float wet01, out string message)
        {
            message = "";
            ItemStack st = inv.GetSlot(slot);
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def)) return false;
            if (def.FireStarter == null) return def.Light != null && LightRules.IsOn(st);
            int uses = UsesLeft(def, st);
            if (uses <= 0)
            {
                message = $"The {def.Name} is used up.";
                return false;
            }
            float chance = def.FireStarter.Reliability * (1f - 0.6f * Math.Max(0f, Math.Min(1f, wet01)));
            bool caught = rng.Chance(chance);
            int left = uses - 1;
            ItemState state = st.State ?? ItemState.Default;
            if (left <= 0 && string.IsNullOrEmpty(def.FireStarter.Refill)) inv.SetSlotRaw(slot, ItemStack.Empty);
            else inv.SetSlotRaw(slot, st.WithState(state.WithSpent(1f - left / (float)def.FireStarter.Uses)));
            if (!caught) message = wet01 > 0.05f ? $"The rain puts out the flame from the {def.Name}. Try again, or find shelter." : $"The flame from the {def.Name} goes out. Try again.";
            return caught;
        }

        /// <summary>"12/30 uses · refill: Lighter Fluid" for the item's detail.</summary>
        public static string Describe(ItemDefinition def, ItemStack st, ItemCatalog items)
        {
            if (def?.FireStarter == null) return "";
            string refill = string.IsNullOrEmpty(def.FireStarter.Refill) ? "" : $" · refill: {items.NameOf(def.FireStarter.Refill)}";
            return $"Fire starter · {UsesLeft(def, st)}/{def.FireStarter.Uses} uses{refill}";
        }
    }
}
