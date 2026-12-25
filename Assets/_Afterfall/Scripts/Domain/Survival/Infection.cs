using System;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Survival
{
    /// <summary>How far the infection has come. Nothing cures it.</summary>
    public enum InfectionStage
    {
        None,

        /// <summary>Carried, and nothing shows yet.</summary>
        Hidden,
        Queasy,
        Fever,
        Dying
    }

    /// <summary>
    /// The infection: where a blow lands and what the clothes there stop, which wounds carry it, how it runs its course over
    /// three days, and how antibiotics hold it back once. Whoever dies with it rises again.
    /// </summary>
    public static class InfectionRules
    {
        /// <summary>Game hours after the bite at which each stage begins, and at which it kills.</summary>
        public const float QueasyAt = 12f, FeverAt = 36f, DyingAt = 60f, DeathAt = 72f;

        /// <summary>How long antibiotics hold it where it is. They do so once.</summary>
        public const float AntibioticHours = 12f;

        /// <summary>The share of blows that are a bite on bare skin, and the share of scratches and cuts that carry it when they can.</summary>
        public const float BiteChance = 0.12f, ScratchCarries = 0.07f, CutCarries = 0.2f;

        /// <summary>Health the last hours take, a game hour.</summary>
        public const float FeverDrain = 0.6f, DyingDrain = 4f;

        public static InfectionStage StageOf(ConditionState c)
        {
            if (c == null || !c.Infected) return InfectionStage.None;
            float h = c.InfectedHours;
            return h >= DyingAt ? InfectionStage.Dying : h >= FeverAt ? InfectionStage.Fever : h >= QueasyAt ? InfectionStage.Queasy : InfectionStage.Hidden;
        }

        /// <summary>The survivor now carries it (nothing changes for one who already does).</summary>
        public static bool Infect(ConditionState c)
        {
            if (c.Infected) return false;
            c.ClearInfection();
            c.InfectedHours = 0f;
            return true;
        }

        /// <summary>
        /// Runs the infection on by <paramref name="hours"/> game hours. The fever drains health and stops wounds healing;
        /// at <see cref="DeathAt"/> it kills. Returns the health lost.
        /// </summary>
        public static float Tick(ConditionState c, SurvivalState v, float hours)
        {
            if (!c.Infected || v.IsDead || hours <= 0f) return 0f;
            float held = Math.Min(hours, c.InfectionHeldHours);
            c.InfectionHeldHours -= held;
            c.InfectedHours += hours - held;
            InfectionStage stage = StageOf(c);
            float drain = stage == InfectionStage.Dying ? DyingDrain : stage == InfectionStage.Fever ? FeverDrain : 0f;
            float lost = c.InfectedHours >= DeathAt ? v.Health : Math.Min(v.Health, drain * hours);
            v.Health -= lost;
            return lost;
        }

        /// <summary>Antibiotics against the infection itself: they hold it back once.</summary>
        public static bool Hold(ConditionState c)
        {
            if (c == null || !c.Infected || c.InfectionTreated) return false;
            c.InfectionTreated = true;
            c.InfectionHeldHours = AntibioticHours;
            return true;
        }

        /// <summary>What the stages do to the survivor (1 = nothing).</summary>
        public static float Factor(string name, InfectionStage stage)
        {
            if (stage <= InfectionStage.Hidden) return 1f;
            bool fever = stage >= InfectionStage.Fever, dying = stage == InfectionStage.Dying;
            switch (name)
            {
                case Mod.StaminaRegen: return dying ? 0.5f : fever ? 0.7f : 0.85f;
                case Mod.MoveSpeed: return dying ? 0.82f : fever ? 0.94f : 1f;
                case Mod.MeleeDamage: return dying ? 0.8f : fever ? 0.92f : 1f;
                case Mod.GunSpread: return dying ? 1.3f : fever ? 1.12f : 1f;
                case Mod.ThirstRate: return fever ? 1.35f : 1f;
                case Mod.HealRate: return fever ? 0f : 0.7f;
                default: return 1f;
            }
        }

        // ------------------------------------------------------------------------------------------ where a blow lands

        /// <summary>A part of the body a blow can land on: what the player reads, what covers it, and how often it is hit.</summary>
        public struct HitPlace
        {
            public string Name;
            public string Part;
            public int Weight;
        }

        /// <summary>The arms are raised in defence, so they take most of it.</summary>
        public static readonly HitPlace[] Places =
        {
            new HitPlace { Name = "left hand", Part = "hands", Weight = 10 }, new HitPlace { Name = "right hand", Part = "hands", Weight = 10 },
            new HitPlace { Name = "left forearm", Part = "arms", Weight = 13 }, new HitPlace { Name = "right forearm", Part = "arms", Weight = 13 },
            new HitPlace { Name = "left upper arm", Part = "upper_arms", Weight = 8 }, new HitPlace { Name = "right upper arm", Part = "upper_arms", Weight = 8 },
            new HitPlace { Name = "neck", Part = "neck", Weight = 7 }, new HitPlace { Name = "chest", Part = "torso", Weight = 10 },
            new HitPlace { Name = "back", Part = "torso", Weight = 8 }, new HitPlace { Name = "left thigh", Part = "legs", Weight = 4 },
            new HitPlace { Name = "right thigh", Part = "legs", Weight = 4 }, new HitPlace { Name = "right calf", Part = "legs", Weight = 5 }
        };

        public static HitPlace PickPlace(DeterministicRandom rng)
        {
            int total = 0;
            foreach (HitPlace p in Places) total += p.Weight;
            int roll = rng.Range(0, total);
            foreach (HitPlace p in Places)
            {
                roll -= p.Weight;
                if (roll < 0) return p;
            }
            return Places[0];
        }

        /// <summary>
        /// What a blow of the infected leaves (<paramref name="damage"/> is what clothing let through): where it lands, whether
        /// it is a bite, and otherwise the wound it leaves, if any. What is worn over that part stops part of either.
        /// </summary>
        public static Wound Strike(SurvivalState v, Inventory worn, ItemCatalog items, float damage, float woundFactor, DeterministicRandom rng)
        {
            if (v.IsDead || damage <= 0.5f) return null;
            HitPlace at = PickPlace(rng);
            WearRules.Cover(worn, items, at.Part, out float scratch, out float bite);
            if (rng.Chance(BiteChance * woundFactor * (1f - bite))) return WoundRules.Inflict(v, WoundKind.Bite, at.Name);
            float chance = Math.Max(0.1f, Math.Min(0.8f, damage / 30f)) * woundFactor * (1f - scratch);
            if (!rng.Chance(chance)) return null;
            float roll = rng.NextFloat();
            WoundKind kind = damage > 12f && roll < 0.2f ? WoundKind.Deep : roll < 0.6f ? WoundKind.Cut : WoundKind.Scratch;
            return WoundRules.Inflict(v, kind, at.Name);
        }

        /// <summary>Whether a wound the infected left carries the infection.</summary>
        public static bool Carries(Wound w, InfectionMode mode, DeterministicRandom rng)
        {
            if (w == null || mode == InfectionMode.Off) return false;
            if (w.Kind == WoundKind.Bite) return true;
            if (mode != InfectionMode.BitesAndScratches) return false;
            return rng.Chance(w.Kind == WoundKind.Scratch ? ScratchCarries : CutCarries);
        }
    }
}
