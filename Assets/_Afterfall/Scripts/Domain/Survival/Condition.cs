using System;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Survival
{
    /// <summary>
    /// The survivor's fatigue, nerves and the infection they may carry, saved with the player. The default has no effect.
    /// Scales run 0..100 and higher is worse.
    /// </summary>
    public sealed class ConditionState
    {
        /// <summary>How tired: grows over the waking day, sleep takes it away.</summary>
        public float Fatigue { get; set; }

        /// <summary>Fear of the infected close by: rises in seconds and passes in seconds.</summary>
        public float Panic { get; set; }

        /// <summary>What has worn on the survivor over hours: danger, pain, hunger, dirt, the dead.</summary>
        public float Stress { get; set; }

        public float Boredom { get; set; }

        /// <summary>Game hours left of what was taken: painkillers, sleeping pills, beta blockers, antidepressants, coffee.</summary>
        public float PainkillerHours { get; set; }

        public float SleepAidHours { get; set; }
        public float CalmHours { get; set; }
        public float MoodHours { get; set; }
        public float WakefulHours { get; set; }

        /// <summary>Game hours the infection has run, or below 0 when the survivor does not carry it (<see cref="InfectionRules"/>).</summary>
        public float InfectedHours { get; set; } = -1f;

        /// <summary>Game hours for which antibiotics still hold the infection where it is; they do so once.</summary>
        public float InfectionHeldHours { get; set; }

        public bool InfectionTreated { get; set; }

        /// <summary>The last stage of the infection the survivor was told of.</summary>
        public InfectionStage InfectionTold { get; set; }

        /// <summary>Rolls made so far: each is drawn from its own stream keyed by this count, so a save resumes them.</summary>
        public int Rolls { get; set; }

        /// <summary>What the survivor last saw around them: the panic it calls for, whether the dead lie near, and the seconds until they look again.</summary>
        public float Threat { get; set; }

        public bool NearBodies { get; set; }
        public float SenseIn { get; set; }

        /// <summary>Seconds left of sitting down for a moment, and what each of them gives back.</summary>
        public float RestSeconds { get; set; }

        public float RestStamina { get; set; }
        public float RestStress { get; set; }
        public float RestBoredom { get; set; }

        /// <summary>Game hours until sitting down or a game eases the mind again (<see cref="ConditionRules.EasePerHour"/>).</summary>
        public float EasedHours { get; set; }

        public bool Infected => InfectedHours >= 0f;

        /// <summary>Waking after a death: rested enough to go on, calm, and without the infection.</summary>
        public void ResetForRespawn()
        {
            Fatigue = Math.Min(Fatigue, 30f);
            Panic = 0f;
            Stress = Math.Min(100f, Math.Min(Stress, 40f) + 10f);
            Boredom = 0f;
            PainkillerHours = SleepAidHours = CalmHours = MoodHours = WakefulHours = 0f;
            ClearInfection();
            RestSeconds = EasedHours = 0f;
            Threat = 0f;
            NearBodies = false;
        }

        public void ClearInfection()
        {
            InfectedHours = -1f;
            InfectionHeldHours = 0f;
            InfectionTreated = false;
            InfectionTold = InfectionStage.None;
        }
    }

    /// <summary>What the survivor is doing and what is around them, for one step of <see cref="ConditionRules.Tick"/>.</summary>
    public struct ConditionInputs
    {
        public bool Moving, Sprinting, Sheltered, Asleep, Reading, Music, Busy, NearBodies;

        /// <summary>How well the survivor sleeps, 0..1 and above (<see cref="SleepRules.Quality"/>).</summary>
        public float SleepQuality;

        /// <summary>The panic what is around them calls for, 0..100 (<see cref="ConditionRules.ThreatPanic"/>).</summary>
        public float Threat;

        /// <summary>Multipliers from skills and traits (1 = none).</summary>
        public float FatigueRate, PanicRate;
    }

    /// <summary>
    /// Fatigue, panic, pain, stress and boredom: what raises and eases them, and what they do to the survivor. Each has four
    /// steps, felt from the second one on; the sum of every penalty is clamped (<see cref="Factor"/>), so being hurt, scared
    /// and tired at once is bad but never a spiral nobody gets out of.
    /// </summary>
    public static class ConditionRules
    {
        /// <summary>Fatigue a waking game hour adds (72 over a day of sixteen), and what an hour of good sleep takes away.</summary>
        public const float FatiguePerHour = 4.5f, SprintFatigue = 1.35f, SleepRecoveryPerHour = 10f;

        /// <summary>Where each step begins.</summary>
        public static readonly float[] FatigueSteps = { 40f, 60f, 80f, 95f };

        public static readonly float[] PanicSteps = { 15f, 35f, 60f, 85f };
        public static readonly float[] PainSteps = { 10f, 25f, 45f, 70f };
        public static readonly float[] StressSteps = { 35f, 55f, 75f, 90f };
        public static readonly float[] BoredomSteps = { 45f, 65f, 85f, 101f };

        /// <summary>Panic a second: rising toward the threat, and passing once it is gone.</summary>
        public const float PanicRise = 25f, PanicFall = 6f;

        /// <summary>How near an infected must be to frighten (m).</summary>
        public const float PanicRange = 20f;

        /// <summary>The stress that sitting down and playing can take away in a game hour, however often one does it.</summary>
        public const float EasePerHour = 10f;

        /// <summary>How much of the fatigue coffee hides while it works.</summary>
        public const float CoffeeLift = 15f;

        // ------------------------------------------------------------------------------------------ levels

        /// <summary>0 (none) to 4 (worst) on a scale of steps.</summary>
        public static int Level(float value, float[] steps)
        {
            int n = 0;
            while (n < steps.Length && value >= steps[n]) n++;
            return n;
        }

        /// <summary>The fatigue the survivor feels (coffee hides some of it for a while).</summary>
        public static float FeltFatigue(ConditionState c) =>
            c == null ? 0f : Math.Max(0f, c.Fatigue - (c.WakefulHours > 0f ? CoffeeLift : 0f));

        /// <summary>How much the survivor's wounds hurt, 0..100: worst for broken bones, half once dressed or splinted, dulled by painkillers.</summary>
        public static float Pain(SurvivalState v, ConditionState c)
        {
            float sum = 0f, worst = 0f;
            for (int i = 0; i < v.Wounds.Count; i++)
            {
                Wound w = v.Wounds[i];
                float p = Hurt(w.Kind) * (0.3f + 0.7f * Math.Min(1f, w.Severity / WoundRules.StartSeverity(w.Kind)));
                if (w.Infection >= WoundRules.InfectionShows) p += 12f;
                if ((w.Dressed || w.Splinted) && !w.Embedded) p *= 0.5f;
                sum += p;
                worst = Math.Max(worst, p);
            }
            // Many small hurts add up to less than their sum.
            float pain = worst + (sum - worst) * 0.4f;
            if (c != null && c.PainkillerHours > 0f) pain *= 0.35f;
            return Math.Min(100f, pain);
        }

        private static float Hurt(WoundKind k) =>
            k == WoundKind.Scratch ? 6f : k == WoundKind.Cut ? 16f : k == WoundKind.Shard ? 24f : k == WoundKind.Deep ? 40f : k == WoundKind.Bite ? 38f : 55f;

        /// <summary>
        /// The panic that <paramref name="count"/> infected in sight call for, the nearest of them <paramref name="nearest"/>
        /// metres away. Every kill hardens the survivor a little, down to half the fear.
        /// </summary>
        public static float ThreatPanic(int count, float nearest, bool dark, int kills)
        {
            if (count <= 0) return 0f;
            float near = 1f - Math.Max(0f, Math.Min(1f, nearest / PanicRange));
            float fear = 14f * Math.Min(5, count) + 45f * near + (dark ? 15f : 0f);
            float hardened = 1f - 0.5f * Math.Min(1f, kills / 100f);
            return Math.Min(100f, fear * hardened);
        }

        // ------------------------------------------------------------------------------------------ time

        /// <summary>Advances the condition by <paramref name="dt"/> seconds, which are <paramref name="hours"/> game hours.</summary>
        public static void Tick(ConditionState c, SurvivalState v, GameSettings settings, in ConditionInputs i, float dt, float hours)
        {
            c.PainkillerHours = Math.Max(0f, c.PainkillerHours - hours);
            c.SleepAidHours = Math.Max(0f, c.SleepAidHours - hours);
            c.CalmHours = Math.Max(0f, c.CalmHours - hours);
            c.MoodHours = Math.Max(0f, c.MoodHours - hours);
            c.WakefulHours = Math.Max(0f, c.WakefulHours - hours);
            c.EasedHours = Math.Max(0f, c.EasedHours - hours);

            if (!settings.SleepNeeded) c.Fatigue = 0f;
            else if (i.Asleep) c.Fatigue = Clamp(c.Fatigue - SleepRecoveryPerHour * i.SleepQuality * hours);
            else
                c.Fatigue = Clamp(c.Fatigue + FatiguePerHour * i.FatigueRate * (i.Sprinting ? SprintFatigue : 1f) * (c.Stress >= StressSteps[2] ? 1.15f : 1f) * hours);

            if (!settings.Nerves)
            {
                c.Panic = c.Stress = c.Boredom = 0f;
                return;
            }

            // Nerves decide how far panic goes, not how soon it gets there.
            float threat = Math.Min(100f, i.Threat * i.PanicRate * (c.CalmHours > 0f ? 0.6f : 1f));
            c.Panic = threat > c.Panic
                ? Math.Min(threat, c.Panic + PanicRise * dt)
                : Math.Max(threat, c.Panic - PanicFall * dt);

            c.Stress = Clamp(c.Stress + StressPerHour(c, v, i) * hours);
            c.Boredom = Clamp(c.Boredom + BoredomPerHour(c, i) * hours);
        }

        /// <summary>What a game hour like this one does to stress.</summary>
        public static float StressPerHour(ConditionState c, SurvivalState v, in ConditionInputs i)
        {
            if (i.Asleep) return -5f * Math.Min(1f, i.SleepQuality);
            float up = 0f;
            if (c.Panic >= PanicSteps[2]) up += 8f;
            if (i.NearBodies) up += 3f;
            if (Pain(v, c) >= PainSteps[2]) up += 2f;
            if (v.Hygiene < 20f) up += 1f;
            if (v.Bladder > 85f) up += 2f;
            if (v.Hunger < 20f) up += 2f;
            if (v.Thirst < 20f) up += 2f;
            if (v.Warmth < 30f) up += 2f;
            if (c.Boredom >= BoredomSteps[1]) up += 1.5f;
            if (FeltFatigue(c) >= FatigueSteps[2]) up += 1.5f;
            if (c.MoodHours > 0f) up *= 0.5f;
            float down = i.Reading ? 8f : 0f;
            if (i.Music) down += 3f;
            if (c.MoodHours > 0f) down += 2f;
            // A quiet hour eases the mind by itself.
            if (up <= 0f) down += 1.5f;
            return up - down;
        }

        /// <summary>What a game hour like this one does to boredom.</summary>
        public static float BoredomPerHour(ConditionState c, in ConditionInputs i)
        {
            if (i.Asleep) return -2f;
            if (c.Panic >= PanicSteps[0]) return -30f;
            if (i.Reading) return -20f;
            float rate = i.Busy ? -5f : i.Sheltered ? (i.Moving ? 1f : 4f) : i.Moving ? -6f : 2f;
            return i.Music ? rate - 5f : rate;
        }

        // ------------------------------------------------------------------------------------------ what it does

        private static readonly float[] TiredRegen = { 1f, 0.92f, 0.78f, 0.6f, 0.45f };
        private static readonly float[] TiredSprint = { 1f, 1f, 1.05f, 1.15f, 1.3f };
        private static readonly float[] TiredSpeed = { 1f, 1f, 1f, 0.96f, 0.86f };
        private static readonly float[] TiredBlows = { 1f, 1f, 0.95f, 0.86f, 0.74f };
        private static readonly float[] TiredSwing = { 1f, 1f, 1.05f, 1.12f, 1.25f };
        private static readonly float[] TiredAim = { 1f, 1f, 1.08f, 1.2f, 1.35f };
        private static readonly float[] TiredHands = { 1f, 1f, 0.96f, 0.88f, 0.78f };
        private static readonly float[] PanicBlows = { 1f, 1f, 0.97f, 0.92f, 0.85f };
        private static readonly float[] PanicAim = { 1f, 1.05f, 1.2f, 1.45f, 1.75f };
        private static readonly float[] PanicReload = { 1f, 1f, 1.08f, 1.18f, 1.3f };
        private static readonly float[] PainSpeed = { 1f, 1f, 0.97f, 0.92f, 0.85f };
        private static readonly float[] PainBlows = { 1f, 1f, 0.95f, 0.88f, 0.8f };
        private static readonly float[] PainAim = { 1f, 1f, 1.06f, 1.15f, 1.25f };
        private static readonly float[] PainHands = { 1f, 1f, 0.96f, 0.9f, 0.82f };
        private static readonly float[] StressHands = { 1f, 1f, 0.97f, 0.92f, 0.86f };
        private static readonly float[] StressRegen = { 1f, 1f, 1f, 0.95f, 0.88f };

        /// <summary>
        /// What the survivor's condition puts on <paramref name="name"/> (<see cref="Mod"/>), every source multiplied and the
        /// result clamped. Wounds, dirt and the infection count whatever the settings; fatigue and nerves only when they are on
        /// (their values stay 0 otherwise).
        /// </summary>
        public static float Factor(string name, ConditionState c, SurvivalState v, GameSettings settings, bool asleep)
        {
            int tired = c == null ? 0 : Level(FeltFatigue(c), FatigueSteps);
            int panic = c == null ? 0 : Level(c.Panic, PanicSteps);
            int stress = c == null ? 0 : Level(c.Stress, StressSteps);
            int pain = settings.Nerves ? Level(Pain(v, c), PainSteps) : 0;
            float f = InfectionRules.Factor(name, InfectionRules.StageOf(c));
            switch (name)
            {
                case Mod.StaminaRegen: return Math.Max(0.35f, f * TiredRegen[tired] * StressRegen[stress]);
                case Mod.SprintDrain: return Math.Min(1.4f, f * TiredSprint[tired]);
                case Mod.MoveSpeed: return Math.Max(0.7f, f * TiredSpeed[tired] * PainSpeed[pain]);
                case Mod.MeleeDamage: return Math.Max(0.55f, f * TiredBlows[tired] * PanicBlows[panic] * PainBlows[pain] * WoundRules.ArmFactor(v, 0.8f));
                case Mod.MeleeStamina: return Math.Min(1.35f, f * TiredSwing[tired]);
                case Mod.GunSpread: return Math.Min(2.4f, f * TiredAim[tired] * PanicAim[panic] * PainAim[pain] * WoundRules.ArmFactor(v, 1.4f));
                case Mod.ReloadTime: return Math.Min(1.8f, f * PanicReload[panic] * WoundRules.ArmFactor(v, 1.3f) / TiredHands[tired]);
                case Mod.BuildSpeed:
                case Mod.CraftSpeed:
                case Mod.HarvestSpeed:
                case Mod.ReadSpeed:
                case Mod.LootSpeed: return Math.Max(0.6f, f * TiredHands[tired] * PainHands[pain] * StressHands[stress]);
                case Mod.HungerRate:
                case Mod.ThirstRate: return f * (asleep ? 0.6f : 1f);
                case Mod.HealRate: return f * (asleep ? 1.5f : 1f);
                case Mod.WoundInfection: return f * (v.Hygiene < 20f ? 1.5f : v.Hygiene < 40f ? 1.2f : 1f);
                // Eating with filthy hands.
                case Mod.SicknessChance: return f * (v.Hygiene < 20f ? 1.4f : 1f);
                default: return f;
            }
        }

        /// <summary>What the survivor's condition adds to a chance (<see cref="Mod"/>): hands that shake are worse at locks and wires.</summary>
        public static float Bonus(string name, ConditionState c)
        {
            if (c == null || (name != Mod.HotwireChance && name != Mod.LockChance)) return 0f;
            int panic = Level(c.Panic, PanicSteps), tired = Level(FeltFatigue(c), FatigueSteps);
            return -0.04f * Math.Max(0, panic - 1) - 0.03f * Math.Max(0, tired - 2);
        }

        private static float Clamp(float v) => v < 0f ? 0f : v > 100f ? 100f : v;
    }
}
