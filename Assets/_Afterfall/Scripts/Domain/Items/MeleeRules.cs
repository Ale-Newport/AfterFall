using Afterfall.Domain.AI;
using Afterfall.Domain.Survival;

namespace Afterfall.Domain.Items
{
    /// <summary>How a way of striking behaves, whatever the weapon: whom it reaches and what it does to a body.</summary>
    public struct MeleeClass
    {
        public HitKind Kind;

        /// <summary>How many infected one swing hits, nearest first.</summary>
        public int Targets;

        /// <summary>Width of the swing in front of the survivor (degrees).</summary>
        public float Arc;

        /// <summary>Metres added to the weapon's own range.</summary>
        public float Reach;

        /// <summary>What a critical hit multiplies the damage by.</summary>
        public float Critical;

        /// <summary>Chance to knock an infected down.</summary>
        public float Knockdown;

        /// <summary>Multiplies the weapon's knockback.</summary>
        public float Force;
    }

    /// <summary>
    /// What makes one weapon fight unlike another. The class comes from the swing (<see cref="ToolStats.EffectiveSwing"/>) and
    /// whether both hands hold it; damage, range, speed and knockback stay the item's own. A swing that reaches somebody always
    /// hits: nothing here is a random miss.
    /// </summary>
    public static class MeleeRules
    {
        public const float FistDamage = 7f, FistStamina = 6f, FistCooldown = 0.6f, FistRange = 1.6f, FistKnockback = 0.3f, FistCrit = 0.05f;

        /// <summary>Below this share of full stamina a swing is weak and slow.</summary>
        public const float TiredBelow = 0.25f, TiredDamage = 0.7f, TiredCooldown = 1.25f;

        /// <summary>Drawing a big weapon back this long (seconds) makes the blow a charged one.</summary>
        public const float ChargeSeconds = 0.45f, ChargeDamage = 1.6f, ChargeForce = 1.5f, ChargeStamina = 1.6f;

        /// <summary>A body on the ground cannot turn a blow aside.</summary>
        public const float DownedDamage = 2f;

        public static MeleeClass Of(ToolStats tool)
        {
            if (tool == null) return new MeleeClass { Kind = HitKind.Fist, Targets = 1, Arc = 60f, Critical = 2f, Force = 1f };
            bool two = tool.TwoHanded;
            switch (tool.EffectiveSwing)
            {
                case SwingStyle.Stab: return new MeleeClass { Kind = HitKind.Stab, Targets = 1, Arc = 50f, Critical = 3f, Force = 0.6f };
                case SwingStyle.Thrust: return new MeleeClass { Kind = HitKind.Stab, Targets = 1, Arc = 35f, Reach = 0.3f, Critical = 2f, Force = 1.4f };
                case SwingStyle.Slash: return new MeleeClass { Kind = HitKind.Blade, Targets = two ? 3 : 2, Arc = 110f, Critical = 2f, Force = 1.1f };
                case SwingStyle.Chop: return new MeleeClass { Kind = HitKind.Blade, Targets = 1, Arc = 60f, Critical = 2f, Knockdown = 0.1f, Force = 1.2f };
                case SwingStyle.Heavy:
                    return new MeleeClass { Kind = tool.Type == ToolType.Axe ? HitKind.Blade : HitKind.Blunt, Targets = 3, Arc = 120f, Critical = 2f, Knockdown = 0.45f, Force = 1.4f };
                default: return new MeleeClass { Kind = HitKind.Blunt, Targets = two ? 2 : 1, Arc = 100f, Critical = 2f, Knockdown = 0.12f, Force = 1.2f };
            }
        }

        /// <summary>The part of the blow that reaches the first, second and later infected of one swing.</summary>
        public static float Share(int index) => index <= 0 ? 1f : index == 1 ? 0.6f : 0.4f;

        /// <summary>Weapons heavy enough to be drawn back for a harder blow.</summary>
        public static bool CanCharge(ToolStats tool) =>
            tool != null && (tool.TwoHanded || tool.EffectiveSwing == SwingStyle.Heavy) && tool.EffectiveSwing != SwingStyle.Thrust && tool.EffectiveSwing != SwingStyle.Stab;

        /// <summary>A blow whoever strikes feels in their arms: a heavy weapon, or one drawn back first.</summary>
        public static bool IsHeavy(ToolStats tool, bool charged) => tool != null && (charged || tool.EffectiveSwing == SwingStyle.Heavy);

        /// <summary>The skill a weapon trains: anything that cuts or pierces is a blade, the rest (fists too) is blunt.</summary>
        public static string SkillOf(ToolStats tool)
        {
            if (tool == null) return SkillIds.Blunt;
            HitKind kind = Of(tool).Kind;
            return kind == HitKind.Blade || kind == HitKind.Stab ? SkillIds.Blades : SkillIds.Blunt;
        }
    }
}
