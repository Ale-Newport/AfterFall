using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// The survivor's side of a fight. The presentation says who stands in the way of a blow (arc, walls); these commands decide
    /// what it costs and what it does. The numbers of each weapon class are in <see cref="MeleeRules"/>.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>Slack for a target that moved between the picture and the blow (metres).</summary>
        private const float ReachSlack = 1.0f;

        /// <summary>Experience for a blow that lands, for a kill, and for the arms behind a heavy one.</summary>
        private const float HitPractice = 2f, KillPractice = 6f, ArmPractice = 0.5f;

        /// <summary>How the held item strikes (bare hands when it is no weapon).</summary>
        public MeleeClass HeldMelee => MeleeRules.Of(EquippedItem?.Tool);

        /// <summary>How far a blow of the held item reaches.</summary>
        public float AttackRange => (EquippedItem?.Tool?.Range ?? MeleeRules.FistRange) + HeldMelee.Reach;

        /// <summary>Out of breath: blows are weaker and slower until some of it is back.</summary>
        public bool Winded => Player.Vitals.Stamina < Player.Vitals.MaxStamina * MeleeRules.TiredBelow;

        private float SwingCost(bool charged)
        {
            // A broken arm or hand makes every swing harder.
            float cost = (EquippedItem?.Tool?.StaminaCost ?? MeleeRules.FistStamina) * WoundRules.SwingCostFactor(Player.Vitals) * Modifier(Mod.MeleeStamina);
            return charged ? cost * MeleeRules.ChargeStamina : cost;
        }

        /// <summary>Whether a swing can start now (checked before the wind-up; the blow itself is <see cref="MeleeAttack(IReadOnlyList{EntityId})"/>).</summary>
        public bool CanSwing(out string reason)
        {
            reason = "";
            if (Player.Vitals.IsDead) reason = DeadReason;
            else if (Player.Vitals.Stamina < SwingCost(false) * 0.5f) reason = "Too exhausted to swing.";
            return reason.Length == 0;
        }

        /// <summary>
        /// Melee attack. The presentation determines candidate targets with a physics overlap;
        /// the domain validates range, stamina and cooldown and applies damage.
        /// </summary>
        public OpResult MeleeAttack(IReadOnlyList<EntityId> zombieTargets) => MeleeAttack(zombieTargets, false);

        /// <summary>As above; a <paramref name="charged"/> blow of a big weapon was drawn back first: harder, and harder on the arms.</summary>
        public OpResult MeleeAttack(IReadOnlyList<EntityId> zombieTargets, bool charged)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            ItemDefinition weapon = EquippedItem;
            ToolStats stats = weapon?.Tool;
            MeleeClass kind = MeleeRules.Of(stats);
            charged &= MeleeRules.CanCharge(stats);
            bool tired = Winded;
            if (!SurvivalRules.TrySpendStamina(Player.Vitals, SwingCost(charged))) return OpResult.Fail("exhausted", "Too exhausted to swing.");
            float cooldown = (stats?.Cooldown ?? MeleeRules.FistCooldown) * Modifier(Mod.MeleeCooldown) * (tired ? MeleeRules.TiredCooldown : 1f);
            Player.NextActionTime = Now + cooldown;
            EmitNoise(Player.Position, 9f, "combat");

            float damage = (stats?.Damage ?? MeleeRules.FistDamage) * Modifier(Mod.MeleeDamage) * (tired ? MeleeRules.TiredDamage : 1f) * (charged ? MeleeRules.ChargeDamage : 1f);
            float force = (stats?.Knockback ?? MeleeRules.FistKnockback) * kind.Force * (tired ? MeleeRules.TiredDamage : 1f) * (charged ? MeleeRules.ChargeForce : 1f);
            bool heavy = MeleeRules.IsHeavy(stats, charged);
            string skill = MeleeRules.SkillOf(stats);
            int hits = 0, kills = 0;
            List<ZombieState> struck = InReach(zombieTargets, AttackRange + ReachSlack, kind.Targets);
            foreach (ZombieState z in struck)
            {
                bool critical = World.CombatRng.Chance(stats?.CritChance ?? MeleeRules.FistCrit);
                float harm = damage * MeleeRules.Share(hits) * (critical ? kind.Critical : 1f) * (Zombies.LiesLow(z) ? MeleeRules.DownedDamage : 1f);
                var impact = new HitImpact
                {
                    Kind = kind.Kind, Force = force * MeleeRules.Share(hits), KnockdownChance = Math.Min(1f, kind.Knockdown * (charged ? ChargedKnockdown : 1f)),
                    Critical = critical, Heavy = heavy, ByPlayer = true
                };
                hits++;
                bool killed = Zombies.Damage(z.Id, harm, Player.Position, impact);
                if (killed) kills++;
                Practise(skill, HitPractice + (killed ? KillPractice : 0f));
                if (heavy || stats != null && stats.TwoHanded) Practise(SkillIds.Strength, ArmPractice);
            }
            if (hits > 0 && stats != null) WearEquipped(stats.WearPerUse);
            return OpResult.Success(kills > 0 ? "Killed!" : hits > 0 ? "Hit" : "Miss");
        }

        private const float ChargedKnockdown = 1.6f;

        private readonly List<ZombieState> _reached = new List<ZombieState>();

        /// <summary>The living infected among <paramref name="ids"/> within <paramref name="range"/>, nearest first, at most <paramref name="count"/>.</summary>
        private List<ZombieState> InReach(IReadOnlyList<EntityId> ids, float range, int count)
        {
            _reached.Clear();
            if (ids != null)
                foreach (EntityId id in ids)
                    if (World.Zombies.TryGetValue(id, out ZombieState z) && !z.IsDead && Vec3.Distance(z.Position, Player.Position) <= range && !_reached.Contains(z)) _reached.Add(z);
            _reached.Sort((a, b) =>
            {
                int near = Vec3.Distance(a.Position, Player.Position).CompareTo(Vec3.Distance(b.Position, Player.Position));
                return near != 0 ? near : a.Id.CompareTo(b.Id);
            });
            if (_reached.Count > count) _reached.RemoveRange(count, _reached.Count - count);
            return _reached;
        }
    }
}
