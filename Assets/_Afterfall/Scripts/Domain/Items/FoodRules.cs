using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Survival;

namespace Afterfall.Domain.Items
{
    /// <summary>How fresh a piece of food is.</summary>
    public enum Freshness
    {
        /// <summary>Does not spoil (canned, dried, sealed).</summary>
        Keeps,
        Fresh,
        Stale,
        Rotten
    }

    /// <summary>
    /// Spoiling, cooking and eating <see cref="FoodStats"/> food. Perishable food is dated by its
    /// <see cref="ItemState.Created"/> game hour; cooking sets <see cref="ItemState.Cook"/>. Effects:
    /// cooked food nourishes more and warms, stale food less, rotten food hurts; raw meat, fish and eggs,
    /// rotten food and untreated water can cause food poisoning (<see cref="SurvivalState.Sickness"/>).
    /// </summary>
    public static class FoodRules
    {
        public const float CookedHungerFactor = 1.2f;
        public const float CookedWarmth = 4f;
        public const float BurntHungerFactor = 0.5f;
        public const float StaleHungerFactor = 0.7f;
        public const float RottenHungerFactor = 0.3f;
        public const float RottenHealth = -6f;
        public const float UnsafeRawSicknessChance = 0.45f;
        public const float StaleSicknessChance = 0.1f;
        public const float RottenSicknessChance = 0.6f;

        /// <summary>Sickness added by one bout of food poisoning.</summary>
        public const float UpsetSickness = 35f;

        /// <summary>What opens a sealed tin: a tin opener, or failing that a knife.</summary>
        public const string OpenerRequirement = "open_can|cut";

        /// <summary>A tool's name inside a sentence: "Tin Opener" → "tin opener"; words with digits ("P38") are kept.</summary>
        private static string Common(string name)
        {
            string[] words = name.Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                bool digits = false;
                foreach (char ch in words[i]) digits |= char.IsDigit(ch);
                if (!digits) words[i] = words[i].ToLowerInvariant();
            }
            return string.Join(" ", words);
        }

        /// <summary>
        /// Whether a careful eater would eat it as it is: not rotten, and not raw when it must be cooked first.
        /// Colonists only eat such food; the survivor may eat anything.
        /// </summary>
        public static bool IsSafeToEat(ItemDefinition def, ItemState state, double nowHours) =>
            def?.Food != null && FreshnessOf(def, state, nowHours) != Freshness.Rotten &&
            !(def.Food.UnsafeRaw && (state?.Cook ?? CookState.Raw) == CookState.Raw);

        /// <summary>Game hours since the food was made; 0 when it carries no date.</summary>
        public static double AgeHours(ItemState state, double nowHours) =>
            state != null && state.HasCreated ? Math.Max(0.0, nowHours - state.Created) : 0.0;

        public static Freshness FreshnessOf(ItemDefinition def, ItemState state, double nowHours)
        {
            FoodStats f = def?.Food;
            if (f == null || !f.Perishable) return Freshness.Keeps;
            double age = AgeHours(state, nowHours);
            if (age >= f.EffectiveRottenHours) return Freshness.Rotten;
            if (age >= f.FreshHours) return Freshness.Stale;
            return Freshness.Fresh;
        }

        /// <summary>0..1 of the fresh time left (1 = just made; 0 = stale or worse); 1 for food that keeps.</summary>
        public static float FreshFraction(ItemDefinition def, ItemState state, double nowHours)
        {
            FoodStats f = def?.Food;
            if (f == null || !f.Perishable) return 1f;
            double left = 1.0 - AgeHours(state, nowHours) / f.FreshHours;
            return (float)Math.Max(0.0, Math.Min(1.0, left));
        }

        /// <summary>The effect of eating one unit in this state (before any sickness roll).</summary>
        public static ConsumableEffect EffectOf(ItemDefinition def, ItemState state, double nowHours)
        {
            FoodStats f = def.Food;
            float hunger = f.EffectiveHunger, health = f.Health, warmth = f.Warmth;
            CookState cook = state?.Cook ?? CookState.Raw;
            if (cook == CookState.Cooked)
            {
                hunger *= CookedHungerFactor;
                warmth += CookedWarmth;
            }
            else if (cook == CookState.Burnt)
            {
                hunger *= BurntHungerFactor;
            }
            switch (FreshnessOf(def, state, nowHours))
            {
                case Freshness.Stale:
                    hunger *= StaleHungerFactor;
                    break;
                case Freshness.Rotten:
                    hunger *= RottenHungerFactor;
                    health = Math.Min(health, 0f) + RottenHealth;
                    break;
            }
            return new ConsumableEffect { Hunger = hunger, Thirst = f.Thirst, Health = health, Stamina = f.Stamina, Warmth = warmth, Returns = f.Returns };
        }

        /// <summary>Chance that eating one unit in this state causes food poisoning.</summary>
        public static float SicknessChance(ItemDefinition def, ItemState state, double nowHours)
        {
            FoodStats f = def.Food;
            float chance = 0f;
            if (f.UnsafeRaw && (state?.Cook ?? CookState.Raw) == CookState.Raw) chance = UnsafeRawSicknessChance;
            switch (FreshnessOf(def, state, nowHours))
            {
                case Freshness.Stale: chance = Math.Max(chance, StaleSicknessChance); break;
                case Freshness.Rotten: chance = Math.Max(chance, RottenSicknessChance); break;
            }
            return chance;
        }

        /// <summary>
        /// Eats one unit from <paramref name="slot"/>: applies its effect, may cause food poisoning
        /// (<paramref name="rng"/>), and puts any leftover (a can, a wrapper) back into the inventory. A sealed tin is
        /// opened first with a tin opener or a knife from <paramref name="tools"/> (the inventory itself when null).
        /// </summary>
        public static OpResult Eat(Inventory inv, int slot, SurvivalState vitals, double nowHours, DeterministicRandom rng, IReadOnlyList<Inventory> tools = null)
        {
            if (inv == null || slot < 0 || slot >= inv.SlotCount) return OpResult.Fail("invalid", "Nothing there.");
            ItemStack st = inv.GetSlot(slot);
            if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out ItemDefinition def) || def.Food == null)
                return OpResult.Fail("not_food", "You cannot eat that.");
            if (vitals == null || vitals.IsDead) return OpResult.Fail("dead", "You cannot eat now.");
            if (inv.Available(st.ItemId) < 1) return OpResult.Fail("reserved", "Someone is about to take it.");
            ToolRef opener = default;
            if (def.Food.Sealed)
            {
                opener = ToolActions.Find(OpenerRequirement, tools ?? new[] { inv });
                if (!opener.Found) return OpResult.Fail("sealed", $"The {Lower(def.Name)} is sealed: open it with a tin opener or a knife.");
            }
            if (!string.IsNullOrEmpty(def.Food.Returns) && inv.Catalog.TryGet(def.Food.Returns, out _) && st.Quantity > 1
                && inv.SpaceFor(def.Food.Returns) < 1)
                return OpResult.Fail("no_space", "No room for what is left after eating.");

            ConsumableEffect effect = EffectOf(def, st.State, nowHours);
            float chance = SicknessChance(def, st.State, nowHours);
            Freshness fresh = FreshnessOf(def, st.State, nowHours);
            CookState cook = st.State?.Cook ?? CookState.Raw;
            string openedWith = opener.Found ? opener.Inventory.Catalog.NameOf(opener.ItemId) : null;
            if (inv.TakeFromSlot(slot, 1).IsEmpty) return OpResult.Fail("invalid", "Nothing there.");
            if (opener.Found) ToolActions.Wear(opener);
            SurvivalRules.Apply(vitals, effect);
            if (!string.IsNullOrEmpty(effect.Returns) && inv.Catalog.TryGet(effect.Returns, out _)) inv.AddUpTo(effect.Returns, 1);

            string what = cook == CookState.Cooked ? "cooked " + Lower(def.Name) : cook == CookState.Burnt ? "burnt " + Lower(def.Name) : Lower(def.Name);
            string msg = fresh == Freshness.Rotten ? $"Ate rotten {what}. It tasted foul." :
                fresh == Freshness.Stale ? $"Ate stale {what}." : $"Ate {what}.";
            if (openedWith != null) msg = $"Opened it with the {Common(openedWith)}. " + msg;
            if (chance > 0f && rng != null && rng.Chance(chance))
            {
                Upset(vitals);
                msg += " Your stomach turns: food poisoning.";
            }
            return OpResult.Success(msg);
        }

        /// <summary>Food poisoning: an immediate loss of stamina and water, then sickness that drains health for hours.</summary>
        public static void Upset(SurvivalState vitals)
        {
            if (vitals == null || vitals.IsDead) return;
            vitals.Sickness = Math.Min(100f, vitals.Sickness + UpsetSickness);
            vitals.Stamina = Math.Max(0f, vitals.Stamina - 25f);
            vitals.Thirst = Math.Max(0f, vitals.Thirst - 8f);
        }

        /// <summary>Whether the stack in this state can still be cooked (raw cookable food).</summary>
        public static bool CanCook(ItemDefinition def, ItemState state) =>
            def?.Food != null && def.Food.Cookable && (state?.Cook ?? CookState.Raw) == CookState.Raw;

        /// <summary>Game minutes to cook <paramref name="quantity"/> units together at one fire.</summary>
        public static float CookMinutes(ItemDefinition def, int quantity) =>
            def?.Food == null ? 0f : def.Food.CookMinutes * (1f + 0.25f * Math.Max(0, quantity - 1));

        /// <summary>
        /// Cooks the whole stack in <paramref name="slot"/> (raw → cooked). The caller checks for a lit fire and
        /// spends the time; overcooking (<paramref name="burn"/>) leaves it burnt.
        /// </summary>
        public static OpResult Cook(Inventory inv, int slot, bool burn = false)
        {
            if (inv == null || slot < 0 || slot >= inv.SlotCount) return OpResult.Fail("invalid", "Nothing there.");
            ItemStack st = inv.GetSlot(slot);
            if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out ItemDefinition def) || def.Food == null || !def.Food.Cookable)
                return OpResult.Fail("not_cookable", "That cannot be cooked.");
            if (!CanCook(def, st.State)) return OpResult.Fail("cooked", $"The {Lower(def.Name)} is already cooked.");
            if (inv.ReservedOutgoing(st.ItemId) > 0) return OpResult.Fail("reserved", "Someone is about to take it.");
            CookState to = burn ? CookState.Burnt : CookState.Cooked;
            inv.SetSlotRaw(slot, st.WithState((st.State ?? ItemState.Default).WithCook(to)));
            return OpResult.Success(burn ? $"The {Lower(def.Name)} burnt." : $"Cooked {st.Quantity} {Lower(def.Name)}.");
        }

        private static string Lower(string s) => string.IsNullOrEmpty(s) ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);
    }
}
