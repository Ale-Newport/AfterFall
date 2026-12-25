using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>Follows each projectile of a shot through the world: adds what it met on an infected to <paramref name="hits"/>.</summary>
    public delegate void ShotTrace(IReadOnlyList<ShotOffset> pellets, List<ShotHit> hits);

    /// <summary>Shooting where the survivor points: the shot strays by the rules (<see cref="GunRules"/>), the presentation follows it.</summary>
    public sealed partial class GameSession
    {
        /// <summary>Experience for a shot that hits, and for each it kills.</summary>
        private const float ShotPractice = 3f, ShotKillPractice = 5f;

        /// <summary>A broken arm or hand shakes: the share of the extra effort of a swing that also throws the aim off.</summary>
        private const float ArmShake = 0.75f;

        private readonly List<ZombieState> _aimedAt = new List<ZombieState>();
        private readonly List<ShotHit> _landed = new List<ShotHit>();
        private readonly List<ShotOffset> _pellets = new List<ShotOffset>();

        private ShotStats _shot;
        private string _shotGun;
        private int _shotVersion = -1, _shotSlot = -1;

        /// <summary>The held firearm's statistics, worked out again only when the backpack or the hand changes.</summary>
        private ShotStats CurrentShot()
        {
            Inventory pack = Player.Inventory;
            if (_shotVersion != pack.Version || _shotSlot != Player.SelectedHotbar || _shotGun != HeldFirearm.Id)
            {
                _shotVersion = pack.Version;
                _shotSlot = Player.SelectedHotbar;
                _shotGun = HeldFirearm.Id;
                _shot = FirearmRules.Stats(HeldFirearm, Player.EquippedStack, Content.Items);
            }
            return _shot;
        }

        /// <summary>Degrees round the crosshair within which the next shot's projectiles go, as the survivor stands or moves now (0 without a firearm).</summary>
        public float GunSpread(bool aiming)
        {
            if (HeldFirearm == null) return 0f;
            ShotStats s = CurrentShot();
            return BulletSpread(s, aiming) + GunRules.PatternDegrees(s);
        }

        private float BulletSpread(in ShotStats s, bool aiming)
        {
            PlayerActivity a = Player.Activity;
            float arms = 1f + (WoundRules.SwingCostFactor(Player.Vitals) - 1f) * ArmShake;
            return GunRules.SpreadDegrees(s, aiming, a.Moving, a.Sprinting, a.Crouching, GunRules.BloomAfter(Player.GunBloom, Now - Player.GunBloomAt), arms) * Modifier(Mod.GunSpread);
        }

        /// <summary>
        /// Fires the held firearm along the line of sight: uses a round, may jam, is heard, and strays by aim, movement and how
        /// fast the last shots came. <paramref name="trace"/> follows the projectiles; what they hit is hurt by where it was hit.
        /// </summary>
        public OpResult Shoot(bool aiming, ShotTrace trace)
        {
            if (!CanFire(out string why)) return OpResult.Fail("cannot_fire", why);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            ItemDefinition gun = HeldFirearm;
            ShotStats stats = CurrentShot();
            DeterministicRandom rng = World.CombatRng;
            float spread = BulletSpread(stats, aiming);
            OpResult pulled = PullTrigger(gun, stats, rng);
            if (!pulled.Ok) return pulled;
            Player.GunBloom = Math.Min(GunRules.BloomMax, GunRules.BloomAfter(Player.GunBloom, Now - Player.GunBloomAt) + GunRules.BloomPerShot);
            Player.GunBloomAt = Now;

            ShotOffset line = GunRules.Stray(spread, false, rng);
            float pattern = GunRules.PatternDegrees(stats);
            _pellets.Clear();
            for (int i = 0; i < stats.Pellets; i++)
            {
                ShotOffset own = stats.Pellets > 1 ? GunRules.Stray(pattern, true, rng) : default;
                _pellets.Add(new ShotOffset(line.Right + own.Right, line.Up + own.Up));
            }
            _landed.Clear();
            trace?.Invoke(_pellets, _landed);
            return LandShot(gun, stats, _landed);
        }

        /// <summary>Uses a round of the held firearm; a jam or an empty chamber says so instead.</summary>
        private OpResult PullTrigger(ItemDefinition gun, in ShotStats stats, DeterministicRandom rng)
        {
            ShotOutcome outcome = FirearmRules.Shoot(Player.Inventory, Player.SelectedHotbar, Content.Items, rng, Modifier(Mod.JamChance));
            if (outcome == ShotOutcome.Empty)
            {
                Player.NextActionTime = Now + 0.3;
                return OpResult.Fail("empty", $"Click. The {gun.Name} is empty: reload [R].");
            }
            if (outcome == ShotOutcome.Jammed)
            {
                Player.NextActionTime = Now + 0.4;
                return OpResult.Fail("jammed", $"The {gun.Name} jams: clear it [R].");
            }
            if (outcome != ShotOutcome.Fired) return OpResult.Fail("not_firearm", "That is not a firearm.");
            Player.NextActionTime = Now + stats.Cooldown;
            // Shooting puts a book down, and everything around hears it.
            if (Player.Reading != null) ReadingRules.Stop(Player);
            EmitNoise(Player.Position, stats.Noise, "gunshot");
            return OpResult.Success("");
        }

        /// <summary>Hurts whoever the projectiles met, each body once for all that hit it.</summary>
        private OpResult LandShot(ItemDefinition gun, in ShotStats stats, List<ShotHit> landed)
        {
            int hits = 0, kills = 0;
            int count = Math.Min(landed.Count, stats.Pellets);
            for (int i = 0; i < count; i++)
            {
                EntityId id = landed[i].Id;
                bool counted = false;
                for (int k = 0; k < i && !counted; k++) counted = landed[k].Id == id;
                if (counted || !World.Zombies.TryGetValue(id, out ZombieState z) || z.IsDead) continue;
                float d = Vec3.Distance(z.Position, Player.Position);
                if (d > stats.Range * FirearmRules.MaxRangeFactor + ReachSlack) continue;
                float share = 0f;
                int pellets = 0;
                HitZone zone = HitZone.Legs;
                for (int k = i; k < count; k++)
                {
                    if (landed[k].Id != id) continue;
                    pellets++;
                    share += GunRules.ZoneDamage(landed[k].Zone);
                    if (landed[k].Zone == HitZone.Head || (landed[k].Zone == HitZone.Torso && zone == HitZone.Legs)) zone = landed[k].Zone;
                }
                float harm = FirearmRules.DamageAt(stats, d) * share;
                bool killed = Zombies.Damage(id, harm, Player.Position, GunRules.Impact(stats, zone, harm, d));
                hits += pellets;
                if (killed) kills++;
                Events.Publish(new ShotLanded(gun.Id, id, z.Position, zone, pellets, harm, d, killed));
            }
            if (hits > 0) Practise(SkillIds.Firearms, ShotPractice + ShotKillPractice * kills);
            Events.Publish(new ShotFired(gun.Id, Player.Position, stats.Noise, hits, kills));
            string tail = FirearmRules.Rounds(Player.EquippedStack) == 0 ? " Empty." : "";
            return OpResult.Success((kills > 0 ? "Killed!" : hits > 0 ? "Hit." : "Missed.") + tail);
        }

        /// <summary>
        /// Rounds for the held firearm that are carried but not in it: loose ones and those in spare magazines it takes
        /// (0 without a firearm).
        /// </summary>
        public int CarriedRounds
        {
            get
            {
                ItemDefinition gun = HeldFirearm;
                if (gun == null) return 0;
                Inventory pack = Player.Inventory;
                int rounds = pack.Available(gun.Firearm.Ammo);
                if (!FirearmRules.UsesMagazine(gun)) return rounds;
                for (int i = 0; i < pack.SlotCount; i++)
                {
                    ItemStack st = pack.GetSlot(i);
                    if (!st.IsEmpty && st.ItemId == gun.Firearm.Magazine) rounds += FirearmRules.Rounds(st) * st.Quantity;
                }
                return rounds;
            }
        }
    }
}
