using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>Sneaking past the infected and taking one down from behind (<see cref="StealthRules"/>).</summary>
    public sealed partial class GameSession
    {
        partial void CreateCombat()
        {
            Zombies.SneakSight = () => Modifier(Mod.SneakSight);
        }

        partial void TickCombat(double dt)
        {
            // Creeping past somebody who has not noticed is how it is learned.
            PlayerActivity a = Player.Activity;
            if (!a.Crouching || !a.Moving || a.Flying || a.Driving) return;
            foreach (ZombieState z in World.Zombies.Values)
            {
                if (!StealthRules.Unaware(z) || Vec3.Distance(z.Position, Player.Position) > StealthRules.PracticeRange) continue;
                Practise(SkillIds.Stealth, StealthRules.PracticePerSecond * (float)dt);
                return;
            }
        }

        /// <summary>Whether an infected can be taken down now: unaware, from behind, crouched, within reach.</summary>
        public bool CanTakeDown(EntityId id, out string reason)
        {
            reason = "";
            if (!World.Zombies.TryGetValue(id, out ZombieState z) || z.IsDead) reason = "Nothing there.";
            else if (Zombies.LiesLow(z)) reason = "It is too low to take hold of.";
            else if (!ArmsUp(StealthRules.TakedownStamina, "Too tired.", out string tired)) reason = tired;
            else if (!StealthRules.Unaware(z)) reason = StealthRules.HuntsAnother(z) ? "It is hunting." : "It has noticed you.";
            else if (!Player.Activity.Crouching) reason = "Crouch to come up on it unheard.";
            else if (Vec3.Distance(z.Position, Player.Position) > StealthRules.TakedownReach) reason = "Get closer.";
            else if (!StealthRules.Behind(z, Player.Position, StealthRules.TakedownArc)) reason = "Get behind it.";
            return reason.Length == 0;
        }

        /// <summary>
        /// Takes hold of an unaware infected from behind for up to <paramref name="seconds"/>; the blow itself is
        /// <see cref="TakeDown"/>. While it is held it neither moves nor looks round.
        /// </summary>
        public OpResult Seize(EntityId id, float seconds)
        {
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            if (!CanTakeDown(id, out string why)) return OpResult.Fail("cannot_take_down", why);
            Zombies.Hold(id, seconds);
            return OpResult.Success("");
        }

        /// <summary>
        /// Takes an unaware infected down from behind, almost without a sound. A blade kills it outright; a blunt weapon or bare
        /// hands do three times their harm and put it on the ground. Hard on the weapon.
        /// </summary>
        public OpResult TakeDown(EntityId id)
        {
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            if (!CanTakeDown(id, out string why)) return OpResult.Fail(Player.Vitals.IsDead ? "dead" : "cannot_take_down", why);
            ZombieState z = World.Zombies[id];
            ToolStats tool = EquippedItem?.Tool;
            MeleeClass kind = MeleeRules.Of(tool);
            bool blade = kind.Kind == HitKind.Blade || kind.Kind == HitKind.Stab;
            SurvivalRules.TrySpendStamina(Player.Vitals, StealthRules.TakedownStamina * Modifier(Mod.MeleeStamina));
            Player.NextActionTime = Now + StealthRules.TakedownCooldown * Modifier(Mod.MeleeCooldown);
            EmitNoise(Player.Position, StealthRules.TakedownNoise, "combat");
            float harm = blade ? z.Health : (tool?.Damage ?? MeleeRules.FistDamage) * Modifier(Mod.MeleeDamage) * StealthRules.TakedownDamage;
            bool killed = Zombies.Damage(id, harm, Player.Position, new HitImpact { Kind = kind.Kind, KnockdownChance = 1f, Critical = true, ByPlayer = true });
            if (tool != null) WearEquipped(tool.WearPerUse * 2);
            Practise(MeleeRules.SkillOf(tool), HitPractice + (killed ? KillPractice : 0f));
            return OpResult.Success(killed ? "Killed!" : "It goes down.");
        }
    }
}
