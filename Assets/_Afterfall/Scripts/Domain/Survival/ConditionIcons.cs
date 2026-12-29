using System;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Survival
{
    /// <summary>Everything the condition icons can say, in the order they are shown: what kills first comes first.</summary>
    public enum ConditionIcon
    {
        Bleeding,
        Infection,
        BadWound,
        Fracture,
        Sick,
        Cold,
        Hungry,
        Thirsty,
        Pain,
        Panic,
        Tired,
        Stress,
        Bored,
        Wet,
        Toilet,
        Dirty,
        Overloaded
    }

    /// <summary>
    /// The survivor's state in small icons: how bad each is (0 not shown, 1 mild to 4 grave), what it is called, and what it
    /// does and what helps against it. Reading a level allocates nothing.
    /// </summary>
    public static class ConditionIcons
    {
        public const int Count = (int)ConditionIcon.Overloaded + 1;

        /// <summary>The level of an icon for the survivor as they are now.</summary>
        public static int Level(ConditionIcon icon, PlayerState p, GameSettings settings, float carriedKg,
            float comfortKg = PlayerState.CarryComfortKg, float maxKg = PlayerState.CarryMaxKg)
        {
            SurvivalState v = p.Vitals;
            ConditionState c = p.Condition;
            if (v.IsDead) return 0;
            switch (icon)
            {
                case ConditionIcon.Bleeding:
                    int worst = 0;
                    for (int i = 0; i < v.Wounds.Count; i++)
                        if (v.Wounds[i].Bleeding) worst += v.Wounds[i].Kind == WoundKind.Deep ? 3 : v.Wounds[i].Kind == WoundKind.Scratch ? 0 : 2;
                    return Math.Min(4, worst);
                case ConditionIcon.Infection:
                    InfectionStage stage = InfectionRules.StageOf(c);
                    return stage <= InfectionStage.Hidden ? 0 : (int)stage;
                case ConditionIcon.BadWound:
                    float bad = 0f;
                    bool goingBad = false;
                    for (int i = 0; i < v.Wounds.Count; i++)
                    {
                        bad = Math.Max(bad, v.Wounds[i].Infection);
                        goingBad |= WoundRules.GoingBad(v.Wounds[i]);
                    }
                    return bad < WoundRules.InfectionShows ? (goingBad ? 1 : 0) : bad < 50f ? 2 : bad < 80f ? 3 : 4;
                case ConditionIcon.Fracture:
                    int broken = 0;
                    for (int i = 0; i < v.Wounds.Count; i++)
                        if (v.Wounds[i].Kind == WoundKind.Fracture) broken = Math.Max(broken, v.Wounds[i].Splinted ? 1 : 3);
                    return broken;
                case ConditionIcon.Sick: return v.Sickness <= 1f ? 0 : v.Sickness < 25f ? 1 : v.Sickness < 50f ? 2 : v.Sickness < 75f ? 3 : 4;
                case ConditionIcon.Cold: return v.Warmth >= 50f ? 0 : v.Warmth >= 30f ? 1 : v.Warmth >= 12f ? 2 : v.Warmth > 0f ? 3 : 4;
                case ConditionIcon.Hungry: return Need(v.Hunger);
                case ConditionIcon.Thirsty: return Need(v.Thirst);
                case ConditionIcon.Pain: return settings.Nerves ? ConditionRules.Level(ConditionRules.Pain(v, c), ConditionRules.PainSteps) : 0;
                case ConditionIcon.Panic: return c == null ? 0 : ConditionRules.Level(c.Panic, ConditionRules.PanicSteps);
                case ConditionIcon.Tired: return ConditionRules.Level(ConditionRules.FeltFatigue(c), ConditionRules.FatigueSteps);
                case ConditionIcon.Stress: return c == null ? 0 : ConditionRules.Level(c.Stress, ConditionRules.StressSteps);
                case ConditionIcon.Bored: return c == null ? 0 : ConditionRules.Level(c.Boredom, ConditionRules.BoredomSteps);
                case ConditionIcon.Wet:
                    float wet = WearRules.Wetness(p.Worn);
                    return wet < 0.15f ? 0 : wet < 0.45f ? 1 : wet < 0.75f ? 2 : 3;
                case ConditionIcon.Toilet: return v.Bladder < 60f ? 0 : v.Bladder < 80f ? 1 : v.Bladder < 93f ? 2 : 3;
                case ConditionIcon.Dirty: return v.Hygiene >= 40f ? 0 : v.Hygiene >= 20f ? 1 : v.Hygiene >= 5f ? 2 : 3;
                case ConditionIcon.Overloaded:
                    float over = (carriedKg - comfortKg) / Math.Max(1f, maxKg - comfortKg);
                    return over <= 0f ? 0 : over < 0.4f ? 1 : over < 0.8f ? 2 : 3;
                default: return 0;
            }
        }

        private static int Need(float left) => left >= 40f ? 0 : left >= 20f ? 1 : left >= 8f ? 2 : left > 0f ? 3 : 4;

        private static readonly string[][] Names =
        {
            new[] { "Bleeding", "Bleeding", "Bleeding badly", "Bleeding to death" },
            new[] { "Infected", "Queasy", "Fever", "Dying of the infection" },
            new[] { "Wound not healing", "Infected wound", "Badly infected wound", "Blood poisoning" },
            new[] { "Splinted bone", "Broken bone", "Broken bone", "Broken bone" },
            new[] { "Queasy stomach", "Sick", "Very sick", "Gravely ill" },
            new[] { "Chilly", "Cold", "Very cold", "Freezing" },
            new[] { "Getting hungry", "Hungry", "Very hungry", "Starving" },
            new[] { "Thirsty", "Very thirsty", "Parched", "Dying of thirst" },
            new[] { "Aching", "In pain", "In bad pain", "In agony" },
            new[] { "Uneasy", "Frightened", "Panicking", "Terrified" },
            new[] { "Drowsy", "Tired", "Very tired", "Exhausted" },
            new[] { "Tense", "Stressed", "Very stressed", "At breaking point" },
            new[] { "Bored", "Very bored", "Bored stiff", "Bored stiff" },
            new[] { "Damp clothes", "Wet clothes", "Soaked", "Soaked" },
            new[] { "Need a toilet", "Need a toilet badly", "Cannot hold it much longer", "Cannot hold it much longer" },
            new[] { "Grubby", "Dirty", "Filthy", "Filthy" },
            new[] { "Heavy load", "Very heavy load", "Overloaded", "Overloaded" }
        };

        public static string Name(ConditionIcon icon, int level) => Names[(int)icon][Math.Max(1, Math.Min(4, level)) - 1];

        /// <summary>What it does and what helps, in a sentence or two.</summary>
        public static string Hint(ConditionIcon icon, int level)
        {
            switch (icon)
            {
                case ConditionIcon.Bleeding: return "You lose health until the wound is dressed. Use a bandage from the backpack.";
                case ConditionIcon.Infection:
                    return level >= 4 ? "You have hours left, and you will rise again with everything you carry."
                        : "It gets worse over three days and nothing cures it. Antibiotics hold it back once.";
                case ConditionIcon.BadWound:
                    return level == 1 ? "Its dressing is dirty, or it is going bad. Cut the dressing off, clean the wound and dress it again."
                        : "It brings a fever that takes health. Disinfect it, or take antibiotics.";
                case ConditionIcon.Fracture:
                    return level == 1 ? "It is knitting. You still move or strike with less ease." : "A leg slows you and stops you jumping; an arm tires every swing. Splint it.";
                case ConditionIcon.Sick: return "You lose health for hours. Rest, eat well, and boil water before you drink it.";
                case ConditionIcon.Cold:
                    return level >= 4 ? "You are losing health. Get to a fire or under a roof now." : "You tire sooner and burn more food. Find a fire, a roof or warmer, drier clothes.";
                case ConditionIcon.Hungry: return level >= 4 ? "You are losing health. Eat now." : "Stamina comes back slower when you are very hungry. Eat something.";
                case ConditionIcon.Thirsty: return level >= 4 ? "You are losing health. Drink now." : "Stamina comes back slower when you are very thirsty. Drink something.";
                case ConditionIcon.Pain: return "It slows you and spoils your blows, your aim and your work. Dress the wound, or take painkillers.";
                case ConditionIcon.Panic: return "Your aim and your blows suffer. It passes once the infected are gone; beta blockers steady you.";
                case ConditionIcon.Tired: return "Stamina comes back slower, and in time everything else suffers. Sleep; coffee helps for a few hours.";
                case ConditionIcon.Stress: return "You work clumsily and sleep badly. A book, music, a sit-down, tea or a smoke help, and so does a good night.";
                case ConditionIcon.Bored: return "It turns into stress. Get out, find something to do, read, or play a game.";
                case ConditionIcon.Wet: return "Wet clothes keep you less warm. They dry indoors, and fast by a fire.";
                case ConditionIcon.Toilet: return "Find a toilet, or go outside and use the button in the inventory.";
                case ConditionIcon.Dirty: return level >= 2 ? "Wounds go bad sooner, and dirty hands spoil your food. Wash at a sink, bath or shower." : "Wash at a sink, bath or shower before it gets worse.";
                case ConditionIcon.Overloaded: return "You move slower, and a fall hurts more. Put something down.";
                default: return "";
            }
        }

        /// <summary>The name of its drawing.</summary>
        public static string Glyph(ConditionIcon icon) => Glyphs[(int)icon];

        private static readonly string[] Glyphs =
        {
            "cond_bleeding", "cond_infection", "cond_wound", "cond_fracture", "cond_sick", "cond_cold", "cond_hungry", "cond_thirsty", "cond_pain",
            "cond_panic", "cond_tired", "cond_stress", "cond_bored", "cond_wet", "cond_toilet", "cond_dirty", "cond_overloaded"
        };
    }
}
