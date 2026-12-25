namespace Afterfall.Domain.Survival
{
    /// <summary>
    /// Names of the multipliers that skills, traits and the survivor's condition put on what they do.
    /// <c>GameSession.Modifier(name)</c> gives the product of every source, 1 when nothing applies.
    /// Additive ones (chances, metres) are named in their comment and start at 0 through <c>GameSession.Bonus</c>.
    /// </summary>
    public static class Mod
    {
        // Moving
        public const string MoveSpeed = "move.speed";
        public const string SprintDrain = "sprint.drain";
        public const string StaminaRegen = "stamina.regen";
        public const string StepNoise = "step.noise";
        public const string CarryComfort = "carry.comfort";
        public const string CarryMax = "carry.max";

        // Fighting
        public const string MeleeDamage = "melee.damage";
        public const string MeleeStamina = "melee.stamina";
        public const string MeleeCooldown = "melee.cooldown";
        public const string GunSpread = "gun.spread";
        public const string ReloadTime = "gun.reload";
        public const string JamChance = "gun.jam";
        public const string DamageTaken = "damage.taken";
        public const string WoundChance = "wound.chance";

        /// <summary>How far the infected notice a crouched survivor.</summary>
        public const string SneakSight = "sneak.sight";

        // Living
        public const string HungerRate = "hunger.rate";
        public const string ThirstRate = "thirst.rate";
        public const string FatigueRate = "fatigue.rate";
        public const string PanicRate = "panic.rate";
        public const string SicknessChance = "sickness.chance";
        public const string HealRate = "heal.rate";
        public const string WoundInfection = "wound.infection";

        // Working
        public const string BuildSpeed = "build.speed";
        public const string RepairCost = "repair.cost";
        public const string CraftSpeed = "craft.speed";
        public const string HarvestSpeed = "harvest.speed";
        public const string TreatHealth = "treat.health";
        public const string VehicleRepair = "vehicle.repair";
        public const string LootSpeed = "loot.speed";
        public const string ReadSpeed = "read.speed";

        /// <summary>Bonus (added): chance of hotwiring an ignition.</summary>
        public const string HotwireChance = "hotwire.chance";

        /// <summary>Bonus (added): chance of slipping a latch or forcing a lock quietly.</summary>
        public const string LockChance = "lock.chance";

        /// <summary>Bonus (added): chance of one extra item when gathering, farming or fishing.</summary>
        public const string ExtraYield = "extra.yield";
    }

    /// <summary>Names of the skills a survivor improves by using them (see <c>GameSession.Practise</c>). They are save keys.</summary>
    public static class SkillIds
    {
        public const string Strength = "strength", Fitness = "fitness", Blades = "blades", Blunt = "blunt", Firearms = "firearms", Stealth = "stealth";
        public const string Building = "building", Crafting = "crafting", Mechanics = "mechanics", Locks = "locks", FirstAid = "first_aid";
        public const string Cooking = "cooking", Farming = "farming", Fishing = "fishing", Foraging = "foraging";
    }
}
