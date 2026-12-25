using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>Shoving the infected off, and stamping on one that is down (<see cref="ShoveRules"/>).</summary>
    public sealed partial class GameSession
    {
        /// <summary>Whether a shove can start now.</summary>
        public bool CanShove(out string reason) => ArmsUp(ShoveRules.Stamina, "Too tired to shove.", out reason);

        /// <summary>Whether a kick downwards can start now.</summary>
        public bool CanStomp(out string reason) => ArmsUp(ShoveRules.StompStamina, "Too tired to stomp.", out reason);

        private bool ArmsUp(float stamina, string tired, out string reason)
        {
            reason = "";
            if (Player.Vitals.IsDead) reason = DeadReason;
            else if (Player.InVehicle) reason = "Not from inside a vehicle.";
            else if (Player.Vitals.Stamina < stamina * ModifierFor(Mod.MeleeStamina, SkillIds.Blunt) * 0.5f) reason = tired;
            return reason.Length == 0;
        }

        /// <summary>
        /// Shoves the infected in front (the presentation says who, nearest first) with both arms: no harm, but they stagger
        /// back and may fall, most easily from behind. Weaker when out of breath; one that lies down already cannot be shoved.
        /// </summary>
        public OpResult Shove(IReadOnlyList<EntityId> targets)
        {
            if (!CanShove(out string why)) return OpResult.Fail(Player.Vitals.IsDead ? "dead" : Player.InVehicle ? "in_vehicle" : "exhausted", why);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            bool tired = Winded;
            SurvivalRules.TrySpendStamina(Player.Vitals, ShoveRules.Stamina * ModifierFor(Mod.MeleeStamina, SkillIds.Blunt));
            Player.NextActionTime = Now + ShoveRules.Cooldown * ModifierFor(Mod.MeleeCooldown, SkillIds.Blunt);
            EmitNoise(Player.Position, ShoveRules.Noise, "combat");
            int moved = 0, down = 0;
            foreach (ZombieState z in InReach(targets, ShoveRules.Reach + ReachSlack, ShoveRules.Targets))
            {
                if (Zombies.LiesLow(z)) continue;
                bool behind = !PerceptionRules.InViewCone(z.Position, z.Yaw, Player.Position, 200f);
                bool light = Content.Archetype(z.Archetype).Poise < ShoveRules.LightPoise;
                if (Zombies.Push(z.Id, Player.Position, ShoveRules.Impact(behind, light, z.Stagger > 0f, tired)) && z.IsDown) down++;
                moved++;
            }
            if (moved > 0) Practise(SkillIds.Strength, ArmPractice);
            return OpResult.Success(down > 0 ? "It goes down." : moved > 0 ? "Shoved" : "Miss");
        }

        /// <summary>Stamps on an infected that lies on the ground.</summary>
        public OpResult Stomp(EntityId target)
        {
            if (!CanStomp(out string why)) return OpResult.Fail(Player.Vitals.IsDead ? "dead" : Player.InVehicle ? "in_vehicle" : "exhausted", why);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            if (!World.Zombies.TryGetValue(target, out ZombieState z) || z.IsDead) return OpResult.Fail("missing", "Nothing there to finish.");
            if (!Zombies.LiesLow(z)) return OpResult.Fail("standing", "It is back on its feet.");
            // A body is as long as it is tall: its feet may be further off than its head.
            if (Vec3.Distance(z.Position, Player.Position) > ShoveRules.StompReach + BodyLength + ReachSlack * 0.5f) return OpResult.Fail("too_far", "Too far away.");
            bool tired = Winded;
            SurvivalRules.TrySpendStamina(Player.Vitals, ShoveRules.StompStamina * ModifierFor(Mod.MeleeStamina, SkillIds.Blunt));
            Player.NextActionTime = Now + ShoveRules.StompCooldown * ModifierFor(Mod.MeleeCooldown, SkillIds.Blunt);
            EmitNoise(Player.Position, ShoveRules.StompNoise, "combat");
            bool critical = World.CombatRng.Chance(ShoveRules.StompCrit);
            float harm = ShoveRules.StompDamage * ModifierFor(Mod.MeleeDamage, SkillIds.Blunt) * (tired ? MeleeRules.TiredDamage : 1f) * (critical ? 2f : 1f);
            bool killed = Zombies.Damage(z.Id, harm, Player.Position, new HitImpact { Kind = HitKind.Stomp, Critical = critical, Heavy = true, ByPlayer = true });
            Practise(SkillIds.Blunt, HitPractice + (killed ? KillPractice : 0f));
            return OpResult.Success(killed ? "Killed!" : "Hit");
        }

        private const float BodyLength = 1.8f;
    }
}
