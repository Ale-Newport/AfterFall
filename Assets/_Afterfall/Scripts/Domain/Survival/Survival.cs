using System;
using System.Collections.Generic;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Survival
{
    public sealed class SurvivalState
    {
        public float Health { get; set; } = 100f;
        public float MaxHealth { get; set; } = 100f;
        public float Stamina { get; set; } = 100f;
        public float MaxStamina { get; set; } = 100f;

        /// <summary>100 = fully fed, 0 = starving.</summary>
        public float Hunger { get; set; } = 85f;

        /// <summary>100 = fully hydrated, 0 = dehydrated.</summary>
        public float Thirst { get; set; } = 80f;

        public float Hygiene { get; set; } = 85f;
        public float Bladder { get; set; }

        /// <summary>Body warmth: 100 = comfortable, below the cold threshold = chilled, 0 = freezing (losing health).</summary>
        public float Warmth { get; set; } = 100f;

        /// <summary>Seconds since stamina was last spent (regen waits for a short delay).</summary>
        public float SinceExertion { get; set; } = 10f;

        /// <summary>0..100 food poisoning from spoiled or undercooked food and untreated water; drains health while it lasts.</summary>
        public float Sickness { get; set; }

        /// <summary>Wounds on the body (<see cref="WoundRules"/>): bleeding, going bad and healing over game hours.</summary>
        public List<Wound> Wounds { get; set; } = new List<Wound>();

        public bool IsDead => Health <= 0f;

        public void ResetForRespawn()
        {
            Health = MaxHealth * 0.6f;
            Stamina = MaxStamina;
            Hunger = Math.Max(Hunger, 50f);
            Thirst = Math.Max(Thirst, 50f);
            Hygiene = 85f;
            Bladder = 0f;
            Warmth = Math.Max(Warmth, 60f);
            SinceExertion = 10f;
            Sickness = 0f;
            Wounds.Clear();
        }
    }

    /// <summary>Balance parameters for the survival model (per game day/hour, scaled by day length).</summary>
    public sealed class SurvivalConfig
    {
        /// <summary>Game days for hunger to fall from 100 to 0 at drain multiplier 1.</summary>
        public float HungerDaysToEmpty { get; set; } = 2.2f;

        public float ThirstDaysToEmpty { get; set; } = 1.4f;
        public float SprintStaminaPerSecond { get; set; } = 13f;
        public float StaminaRegenPerSecond { get; set; } = 20f;
        public float StaminaRegenDelay { get; set; } = 0.9f;

        /// <summary>Health lost per game hour at 0 hunger.</summary>
        public float StarvingDamagePerHour { get; set; } = 8f;

        /// <summary>Health lost per game hour at 0 thirst.</summary>
        public float DehydrationDamagePerHour { get; set; } = 12f;

        public float HealthRegenPerHour { get; set; } = 4f;
        public float WellFedThreshold { get; set; } = 50f;
        public float LowThreshold { get; set; } = 20f;

        /// <summary>At or above this felt temperature (°C) the body warms up; below it, it cools.</summary>
        public float ComfortTemperatureC { get; set; } = 10f;

        /// <summary>Warmth lost per game hour for each degree below comfort.</summary>
        public float WarmthLossPerDegreeHour { get; set; } = 1.3f;

        /// <summary>Warmth regained per game hour at comfort, plus <see cref="WarmthGainPerDegreeHour"/> per degree above it.</summary>
        public float WarmthRecoveryPerHour { get; set; } = 4f;

        public float WarmthGainPerDegreeHour { get; set; } = 1.5f;

        /// <summary>Below this warmth you are cold: hunger drains faster and stamina returns slower.</summary>
        public float ColdThreshold { get; set; } = 30f;

        /// <summary>Health lost per game hour at 0 warmth.</summary>
        public float FreezingDamagePerHour { get; set; } = 10f;

        /// <summary>Health lost per game hour at full sickness (scaled by how sick).</summary>
        public float SicknessDamagePerHour { get; set; } = 6f;

        /// <summary>Sickness points the body clears per game hour.</summary>
        public float SicknessRecoveryPerHour { get; set; } = 8f;
    }

    /// <summary>What skills, traits and condition put on the survivor's body (1 = nothing).</summary>
    public struct BodyRates
    {
        public float StaminaRegen, SprintDrain, Hunger, Thirst, Heal;

        public static readonly BodyRates Normal = new BodyRates { StaminaRegen = 1f, SprintDrain = 1f, Hunger = 1f, Thirst = 1f, Heal = 1f };
    }

    public static class SurvivalRules
    {
        public static float Tick(SurvivalState s, SurvivalConfig c, PlayerActivity activity, double dt, double secondsPerGameHour, float drainMultiplier) =>
            Tick(s, c, activity, dt, secondsPerGameHour, drainMultiplier, BodyRates.Normal);

        /// <summary>
        /// Advances needs by <paramref name="dt"/> simulation seconds. Returns health lost to
        /// starvation/dehydration this step (for feedback), never negative.
        /// </summary>
        public static float Tick(SurvivalState s, SurvivalConfig c, PlayerActivity activity, double dt, double secondsPerGameHour, float drainMultiplier, in BodyRates rates)
        {
            if (s.IsDead || dt <= 0) return 0f;
            double secondsPerDay = secondsPerGameHour * 24.0;
            float exertion = activity.Sprinting ? 1.6f : activity.Moving ? 1.1f : 1f;
            bool cold = IsCold(s, c);
            // A cold body burns more food to stay warm.
            if (cold) exertion *= 1.35f;

            s.Hunger = Clamp(s.Hunger - (float)(100.0 / (c.HungerDaysToEmpty * secondsPerDay) * dt) * drainMultiplier * exertion * rates.Hunger, 0f, 100f);
            s.Thirst = Clamp(s.Thirst - (float)(100.0 / (c.ThirstDaysToEmpty * secondsPerDay) * dt) * drainMultiplier * exertion * rates.Thirst, 0f, 100f);

            // Stamina
            if (activity.Sprinting && activity.Moving)
            {
                s.Stamina = Clamp(s.Stamina - c.SprintStaminaPerSecond * rates.SprintDrain * (float)dt, 0f, s.MaxStamina);
                s.SinceExertion = 0f;
            }
            else
            {
                s.SinceExertion += (float)dt;
                if (s.SinceExertion >= c.StaminaRegenDelay)
                {
                    float regen = c.StaminaRegenPerSecond * rates.StaminaRegen;
                    if (s.Hunger < c.LowThreshold) regen *= 0.5f;
                    if (s.Thirst < c.LowThreshold) regen *= 0.5f;
                    if (cold) regen *= 0.6f;
                    s.Stamina = Clamp(s.Stamina + regen * (float)dt, 0f, s.MaxStamina);
                }
            }

            // Health
            float hours = (float)(dt / secondsPerGameHour);
            float damage = 0f;
            if (s.Hunger <= 0f) damage += c.StarvingDamagePerHour * hours;
            if (s.Thirst <= 0f) damage += c.DehydrationDamagePerHour * hours;
            bool sick = s.Sickness > 0f;
            if (sick)
            {
                damage += c.SicknessDamagePerHour * (s.Sickness / 100f) * hours;
                s.Sickness = Clamp(s.Sickness - c.SicknessRecoveryPerHour * hours, 0f, 100f);
            }
            if (damage > 0f)
            {
                s.Health = Clamp(s.Health - damage, 0f, s.MaxHealth);
            }
            // A wound that bleeds or has gone bad keeps the body from mending.
            else if (s.Hunger >= c.WellFedThreshold && s.Thirst >= c.WellFedThreshold && !cold && !WoundRules.IsBleeding(s) && !WoundRules.IsInfected(s))
            {
                s.Health = Clamp(s.Health + c.HealthRegenPerHour * rates.Heal * hours, 0f, s.MaxHealth);
            }
            return damage;
        }

        public static bool IsCold(SurvivalState s, SurvivalConfig c) => s.Warmth < c.ColdThreshold;

        /// <summary>
        /// Moves body warmth toward the felt temperature: it falls below the comfort temperature (faster
        /// the colder it is) and recovers above it. Returns the health lost to freezing this step.
        /// </summary>
        public static float TickWarmth(SurvivalState s, SurvivalConfig c, float feltTemperatureC, double dt, double secondsPerGameHour)
        {
            if (s.IsDead || dt <= 0) return 0f;
            float hours = (float)(dt / secondsPerGameHour);
            float delta = feltTemperatureC < c.ComfortTemperatureC
                ? -(c.ComfortTemperatureC - feltTemperatureC) * c.WarmthLossPerDegreeHour * hours
                : (c.WarmthRecoveryPerHour + (feltTemperatureC - c.ComfortTemperatureC) * c.WarmthGainPerDegreeHour) * hours;
            s.Warmth = Clamp(s.Warmth + delta, 0f, 100f);
            if (s.Warmth > 0f) return 0f;
            float damage = c.FreezingDamagePerHour * hours;
            s.Health = Clamp(s.Health - damage, 0f, s.MaxHealth);
            return damage;
        }

        public static bool TrySpendStamina(SurvivalState s, float amount)
        {
            if (s.IsDead) return false;
            if (s.Stamina < amount * 0.5f) return false; // allow finishing a swing while tired, not spamming at zero
            s.Stamina = Math.Max(0f, s.Stamina - amount);
            s.SinceExertion = 0f;
            return true;
        }

        public static void Apply(SurvivalState s, ConsumableEffect e)
        {
            if (e == null || s.IsDead) return;
            s.Hunger = Clamp(s.Hunger + e.Hunger, 0f, 100f);
            s.Thirst = Clamp(s.Thirst + e.Thirst, 0f, 100f);
            s.Health = Clamp(s.Health + e.Health, 0f, s.MaxHealth);
            s.Stamina = Clamp(s.Stamina + e.Stamina, 0f, s.MaxStamina);
            s.Warmth = Clamp(s.Warmth + e.Warmth, 0f, 100f);
        }

        /// <summary>Applies damage; returns true if this damage killed the character.</summary>
        public static bool Damage(SurvivalState s, float amount)
        {
            if (s.IsDead || amount <= 0f) return false;
            s.Health = Math.Max(0f, s.Health - amount);
            return s.IsDead;
        }

        /// <summary>Speed multiplier from carried weight: 1 below the comfort limit, down to 0.55 at the hard cap.</summary>
        public static float EncumbranceSpeedFactor(float carried, float comfortLimit, float hardLimit)
        {
            if (carried <= comfortLimit || hardLimit <= comfortLimit) return 1f;
            float t = Clamp((carried - comfortLimit) / (hardLimit - comfortLimit), 0f, 1f);
            return 1f - 0.45f * t;
        }

        private static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
