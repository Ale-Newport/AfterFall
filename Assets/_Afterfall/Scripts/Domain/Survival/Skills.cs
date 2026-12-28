using System;
using System.Collections.Generic;
using System.Globalization;

namespace Afterfall.Domain.Survival
{
    /// <summary>A skill as the player sees it: its name and what trains it.</summary>
    public sealed class SkillInfo
    {
        public SkillInfo(string id, string name, string group, string trainedBy)
        {
            Id = id;
            Name = name;
            Group = group;
            TrainedBy = trainedBy;
        }

        public string Id { get; }
        public string Name { get; }

        /// <summary>"Body", "Fighting", "Trades" or "Living off the land" (how the character window groups them).</summary>
        public string Group { get; }

        public string TrainedBy { get; }

        /// <summary>"Grows by sprinting and working out."</summary>
        public string Practice => "Grows by " + char.ToLowerInvariant(TrainedBy[0]) + TrainedBy.Substring(1);
    }

    /// <summary>What one level of a skill does to one modifier or bonus.</summary>
    public sealed class SkillEffect
    {
        public SkillEffect(string skill, string target, float perLevel)
        {
            Skill = skill;
            Target = target;
            PerLevel = perLevel;
        }

        public string Skill { get; }

        /// <summary>A name from <see cref="Mod"/> (or one of the skill-only names in <see cref="SkillRules"/>).</summary>
        public string Target { get; }

        /// <summary>Added to a factor of 1 for a multiplier, or to 0 for a bonus, for each level.</summary>
        public float PerLevel { get; }

        /// <summary>The factor (multipliers) or the amount added (bonuses) at <paramref name="level"/>.</summary>
        public float At(int level) => (ModText.IsBonus(Target) ? 0f : 1f) + PerLevel * level;
    }

    /// <summary>
    /// The skills a survivor improves by using them: how much practice each level takes and what it changes. Level 0 changes
    /// nothing at all, so a survivor without practice plays exactly by the base numbers.
    /// </summary>
    public static class SkillRules
    {
        public const int MaxLevel = 10;

        // Practice needed in all for each level.
        private static readonly float[] Totals = { 0f, 50f, 125f, 250f, 450f, 750f, 1200f, 1850f, 2750f, 4000f, 5600f };

        /// <summary>Multiplier: how much more the food the survivor has cooked fills them.</summary>
        public const string CookedFood = "cook.food";

        /// <summary>Bonus: chance of a bite at each cast.</summary>
        public const string BiteChance = "fish.bite";

        /// <summary>Bonus: share of a structure's materials that comes back when it is demolished.</summary>
        public const string Refund = "build.refund";

        public static readonly IReadOnlyList<SkillInfo> All = new[]
        {
            new SkillInfo(SkillIds.Strength, "Strength", "Body", "Swinging heavy tools and weapons, and walking with a heavy load."),
            new SkillInfo(SkillIds.Fitness, "Fitness", "Body", "Sprinting and working out."),
            new SkillInfo(SkillIds.Stealth, "Stealth", "Body", "Creeping past infected that have not noticed you."),
            new SkillInfo(SkillIds.Blades, "Blades", "Fighting", "Hitting the infected with knives, axes and other edges."),
            new SkillInfo(SkillIds.Blunt, "Blunt weapons", "Fighting", "Hitting the infected with bats, hammers, bars or bare hands."),
            new SkillInfo(SkillIds.Firearms, "Firearms", "Fighting", "Hitting what you shoot at."),
            new SkillInfo(SkillIds.Building, "Building", "Trades", "Finishing and repairing structures."),
            new SkillInfo(SkillIds.Crafting, "Crafting", "Trades", "Making things and taking them apart."),
            new SkillInfo(SkillIds.Mechanics, "Mechanics", "Trades", "Repairing vehicles and hotwiring them."),
            new SkillInfo(SkillIds.Locks, "Locks", "Trades", "Slipping latches and forcing locks."),
            new SkillInfo(SkillIds.FirstAid, "First aid", "Trades", "Treating wounds."),
            new SkillInfo(SkillIds.Cooking, "Cooking", "Living off the land", "Cooking food and preparing meals."),
            new SkillInfo(SkillIds.Farming, "Farming", "Living off the land", "Planting, watering and harvesting."),
            new SkillInfo(SkillIds.Fishing, "Fishing", "Living off the land", "Casting a line or a net."),
            new SkillInfo(SkillIds.Foraging, "Foraging", "Living off the land", "Gathering wood, stone, plants and salvage.")
        };

        public static readonly IReadOnlyList<SkillEffect> Effects = new[]
        {
            new SkillEffect(SkillIds.Strength, Mod.CarryComfort, 0.035f),
            new SkillEffect(SkillIds.Strength, Mod.CarryMax, 0.027f),
            new SkillEffect(SkillIds.Strength, Mod.MeleeDamage, 0.02f),
            new SkillEffect(SkillIds.Fitness, Mod.SprintDrain, -0.04f),
            new SkillEffect(SkillIds.Fitness, Mod.StaminaRegen, 0.04f),
            new SkillEffect(SkillIds.Stealth, Mod.StepNoise, -0.05f),
            new SkillEffect(SkillIds.Stealth, Mod.SneakSight, -0.03f),
            new SkillEffect(SkillIds.Blades, Mod.MeleeDamage, 0.05f),
            new SkillEffect(SkillIds.Blades, Mod.MeleeStamina, -0.03f),
            new SkillEffect(SkillIds.Blades, Mod.MeleeCooldown, -0.02f),
            new SkillEffect(SkillIds.Blunt, Mod.MeleeDamage, 0.05f),
            new SkillEffect(SkillIds.Blunt, Mod.MeleeStamina, -0.03f),
            new SkillEffect(SkillIds.Blunt, Mod.MeleeCooldown, -0.02f),
            new SkillEffect(SkillIds.Firearms, Mod.GunSpread, -0.05f),
            new SkillEffect(SkillIds.Firearms, Mod.JamChance, -0.05f),
            new SkillEffect(SkillIds.Firearms, Mod.ReloadTime, -0.04f),
            new SkillEffect(SkillIds.Building, Mod.BuildSpeed, 0.08f),
            new SkillEffect(SkillIds.Building, Mod.RepairCost, -0.04f),
            new SkillEffect(SkillIds.Building, Refund, 0.02f),
            new SkillEffect(SkillIds.Crafting, Mod.CraftSpeed, 0.06f),
            new SkillEffect(SkillIds.Mechanics, Mod.VehicleRepair, 0.06f),
            new SkillEffect(SkillIds.Mechanics, Mod.HotwireChance, 0.03f),
            new SkillEffect(SkillIds.Locks, Mod.LockChance, 0.04f),
            new SkillEffect(SkillIds.FirstAid, Mod.TreatHealth, 0.05f),
            new SkillEffect(SkillIds.FirstAid, Mod.WoundInfection, -0.04f),
            new SkillEffect(SkillIds.Cooking, Mod.CraftSpeed, 0.06f),
            new SkillEffect(SkillIds.Cooking, CookedFood, 0.02f),
            new SkillEffect(SkillIds.Farming, Mod.ExtraYield, 0.05f),
            new SkillEffect(SkillIds.Fishing, BiteChance, 0.02f),
            new SkillEffect(SkillIds.Foraging, Mod.HarvestSpeed, 0.04f),
            new SkillEffect(SkillIds.Foraging, Mod.LootSpeed, 0.04f),
            new SkillEffect(SkillIds.Foraging, Mod.ExtraYield, 0.05f)
        };

        private static readonly Dictionary<string, SkillInfo> ById = Index();
        private static readonly Dictionary<string, SkillEffect[]> ByTarget = IndexTargets();

        public static SkillInfo Info(string id) => id != null && ById.TryGetValue(id, out SkillInfo s) ? s : null;

        /// <summary>The effects that change <paramref name="target"/> (none: an empty list).</summary>
        public static SkillEffect[] EffectsOn(string target) =>
            target != null && ByTarget.TryGetValue(target, out SkillEffect[] list) ? list : Array.Empty<SkillEffect>();

        /// <summary>
        /// Whether an effect only counts while its own skill is the one being used: a blade's sweep trains and rewards Blades,
        /// a stew Cooking, a harvest Farming. The others always count.
        /// </summary>
        public static bool OnlyInUse(SkillEffect e)
        {
            switch (e.Target)
            {
                case Mod.MeleeDamage:
                case Mod.MeleeStamina:
                case Mod.MeleeCooldown:
                    return e.Skill != SkillIds.Strength;
                case Mod.CraftSpeed: case Mod.ExtraYield: return true;
                default: return false;
            }
        }

        public static int LevelAt(float practice)
        {
            int level = 0;
            while (level < MaxLevel && practice >= Totals[level + 1]) level++;
            return level;
        }

        /// <summary>Practice needed in all to reach <paramref name="level"/>.</summary>
        public static float PracticeFor(int level) => Totals[Math.Max(0, Math.Min(MaxLevel, level))];

        /// <summary>0..1 of the way from this level to the next (1 at the top).</summary>
        public static float Progress(float practice)
        {
            int level = LevelAt(practice);
            if (level >= MaxLevel) return 1f;
            return (practice - Totals[level]) / (Totals[level + 1] - Totals[level]);
        }

        /// <summary>What a recipe of <paramref name="category"/> trains.</summary>
        public static string ForRecipe(string category)
        {
            switch (category)
            {
                case "Cooking": case "Baking": case "Kitchen prep": case "Serving": return SkillIds.Cooking;
                default: return SkillIds.Crafting;
            }
        }

        /// <summary>
        /// Practice for finishing a recipe: half its seconds, 1 to 15. Taking things out of their packaging teaches nothing.
        /// </summary>
        public static float RecipePractice(string category, float seconds) =>
            category == "Unpacking" ? 0f : Math.Max(1f, Math.Min(15f, seconds * 0.5f));

        /// <summary>
        /// Practice for finishing a structure that takes <paramref name="workSeconds"/> to build, at most 30. It is given at the
        /// end, so starting blueprints and cancelling them teaches nothing.
        /// </summary>
        public static float BuildPractice(float workSeconds) => Math.Max(1f, Math.Min(30f, workSeconds * 0.5f));

        private static Dictionary<string, SkillInfo> Index()
        {
            var d = new Dictionary<string, SkillInfo>(StringComparer.Ordinal);
            foreach (SkillInfo s in All) d.Add(s.Id, s);
            return d;
        }

        private static Dictionary<string, SkillEffect[]> IndexTargets()
        {
            var lists = new Dictionary<string, List<SkillEffect>>(StringComparer.Ordinal);
            foreach (SkillEffect e in Effects)
            {
                if (!lists.TryGetValue(e.Target, out List<SkillEffect> l)) lists.Add(e.Target, l = new List<SkillEffect>());
                l.Add(e);
            }
            var d = new Dictionary<string, SkillEffect[]>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, List<SkillEffect>> kv in lists) d.Add(kv.Key, kv.Value.ToArray());
            return d;
        }
    }

    /// <summary>One survivor's practice in every skill. A skill never practised is not kept, so an untouched book is empty.</summary>
    public sealed class SkillBook
    {
        private sealed class Entry
        {
            public float Practice;
            public int Level;
        }

        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>(StringComparer.Ordinal);

        public bool IsEmpty => _entries.Count == 0;

        public int Level(string skill) => skill != null && _entries.TryGetValue(skill, out Entry e) ? e.Level : 0;

        public float Practice(string skill) => skill != null && _entries.TryGetValue(skill, out Entry e) ? e.Practice : 0f;

        /// <summary>Adds practice (nothing past the last level); returns how many levels it brought.</summary>
        public int Gain(string skill, float amount)
        {
            if (SkillRules.Info(skill) == null || !(amount > 0f)) return 0;
            int before = Level(skill);
            Set(skill, Practice(skill) + amount);
            return Level(skill) - before;
        }

        public void Set(string skill, float practice)
        {
            if (SkillRules.Info(skill) == null || float.IsNaN(practice)) return;
            float value = Math.Max(0f, Math.Min(SkillRules.PracticeFor(SkillRules.MaxLevel), practice));
            if (value <= 0f)
            {
                _entries.Remove(skill);
                return;
            }
            if (!_entries.TryGetValue(skill, out Entry e)) _entries.Add(skill, e = new Entry());
            e.Practice = value;
            e.Level = SkillRules.LevelAt(value);
        }

        /// <summary>Practice by skill id, in id order (saves).</summary>
        public SortedDictionary<string, float> ToSorted()
        {
            var d = new SortedDictionary<string, float>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, Entry> kv in _entries) d.Add(kv.Key, kv.Value.Practice);
            return d;
        }
    }

    /// <summary>
    /// How modifiers and bonuses read to the player. Trait cards, skill rows and the character window all describe numbers
    /// through this, so what is written is always what the numbers do.
    /// </summary>
    public static class ModText
    {
        private sealed class Entry
        {
            public string Name;
            public bool LessIsBetter;
            public bool Bonus;
        }

        private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>(StringComparer.Ordinal)
        {
            { Mod.MoveSpeed, More("Walking speed") },
            { Mod.SprintDrain, Less("Stamina spent sprinting") },
            { Mod.StaminaRegen, More("Stamina recovery") },
            { Mod.StepNoise, Less("Footstep noise") },
            { Mod.CarryComfort, More("Weight carried with ease") },
            { Mod.CarryMax, More("Most weight you can carry") },
            { Mod.MeleeDamage, More("Melee damage") },
            { Mod.MeleeStamina, Less("Stamina per swing") },
            { Mod.MeleeCooldown, Less("Time between swings") },
            { Mod.GunSpread, Less("Spread of shots") },
            { Mod.ReloadTime, Less("Reloading time") },
            { Mod.JamChance, Less("Jams") },
            { Mod.DamageTaken, Less("Harm from the infected") },
            { Mod.WoundChance, Less("Chance of a wound") },
            { Mod.SneakSight, Less("Visibility when crouching") },
            { Mod.HungerRate, Less("Hunger") },
            { Mod.ThirstRate, Less("Thirst") },
            { Mod.FatigueRate, Less("Tiredness") },
            { Mod.PanicRate, Less("Panic") },
            { Mod.SicknessChance, Less("Chance of food poisoning") },
            { Mod.HealRate, More("Natural healing") },
            { Mod.WoundInfection, Less("Wound infection") },
            { Mod.BuildSpeed, More("Building speed") },
            { Mod.RepairCost, Less("Materials for repairs") },
            { Mod.CraftSpeed, More("Crafting speed") },
            { Mod.HarvestSpeed, More("Gathering speed") },
            { Mod.TreatHealth, More("Health from treating yourself") },
            { Mod.VehicleRepair, More("Condition restored to vehicles") },
            { Mod.LootSpeed, More("Searching speed") },
            { Mod.ReadSpeed, More("Reading speed") },
            { SkillRules.CookedFood, More("Food value of cooked meals") },
            { Mod.HotwireChance, Chance("Chance to hotwire") },
            { Mod.LockChance, Chance("Chance to open a lock") },
            { Mod.ExtraYield, Chance("Chance of one extra item") },
            { SkillRules.BiteChance, Chance("Chance of a bite") },
            { SkillRules.Refund, Chance("Materials back from demolishing") }
        };

        private static Entry More(string name) => new Entry { Name = name };
        private static Entry Less(string name) => new Entry { Name = name, LessIsBetter = true };
        private static Entry Chance(string name) => new Entry { Name = name, Bonus = true };

        /// <summary>Every name with a description, in the order they are shown.</summary>
        public static IEnumerable<string> Names => Entries.Keys;

        public static bool Known(string name) => name != null && Entries.ContainsKey(name);

        /// <summary>Whether <paramref name="name"/> is added to (chances, shares) rather than multiplied.</summary>
        public static bool IsBonus(string name) => name != null && Entries.TryGetValue(name, out Entry e) && e.Bonus;

        /// <summary>Whether <paramref name="value"/> (a factor, or a bonus) helps the survivor.</summary>
        public static bool Helps(string name, float value)
        {
            if (!Entries.TryGetValue(name, out Entry e)) return value >= 1f;
            return e.Bonus ? value > 0f : e.LessIsBetter ? value < 1f : value > 1f;
        }

        /// <summary>"Building speed +24%", the number kept on the line of its word; "" when it changes nothing worth a percent.</summary>
        public static string Describe(string name, float value, string label = null)
        {
            bool known = Entries.TryGetValue(name ?? "", out Entry e);
            float percent = (float)Math.Round((known && e.Bonus ? value : value - 1f) * 100f);
            if (Math.Abs(percent) < 0.5f) return "";
            return $"{label ?? (known ? e.Name : name)}\u00A0{(percent > 0f ? "+" : "−")}{Math.Abs(percent).ToString("0", CultureInfo.InvariantCulture)}%";
        }

        /// <summary>"Learns Locks 25% faster", "Learns everything 25% slower"; "" when it makes no difference worth a percent.</summary>
        public static string Learns(string what, float factor)
        {
            string change = Learning(factor);
            return change.Length == 0 ? "" : $"Learns {what} {change}";
        }

        /// <summary>"25% faster", "10% slower", or "" for the ordinary pace.</summary>
        public static string Learning(float factor)
        {
            float percent = (float)Math.Round((factor - 1f) * 100f);
            return Math.Abs(percent) < 0.5f ? "" : $"{Math.Abs(percent).ToString("0", CultureInfo.InvariantCulture)}% {(percent > 0f ? "faster" : "slower")}";
        }

        /// <summary>What a skill's effect is called where the plain name would not say which work it means.</summary>
        public static string LabelFor(SkillEffect e)
        {
            if (e.Target == Mod.CraftSpeed && e.Skill == SkillIds.Cooking) return "Cooking speed";
            if (e.Target == Mod.ExtraYield) return e.Skill == SkillIds.Farming ? "Chance of one extra crop" : "Chance of one extra item gathered";
            if (e.Skill == SkillIds.Blades && e.Target == Mod.MeleeDamage) return "Damage with blades";
            if (e.Skill == SkillIds.Blunt && e.Target == Mod.MeleeDamage) return "Damage with blunt weapons";
            return null;
        }
    }
}
