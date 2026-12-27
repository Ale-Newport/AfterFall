using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// The infected in a fight. A blow is announced: the arms go up when it starts and it lands
    /// <see cref="ZombieArchetype.AttackWindup"/> seconds later, only if whoever it was meant for is still there.
    /// A hard enough hit makes the infected reel (which breaks off its blow), is thrown back, or goes down.
    /// </summary>
    public sealed partial class ZombieSystem
    {
        /// <summary>How far (of the attack range) and how wide (degrees) a blow reaches when it lands.</summary>
        public const float BlowReach = 1.15f, BlowArc = 120f;

        /// <summary>Seconds on the ground and, after them, getting back up.</summary>
        public const float DownSeconds = 2.5f, GetUpSeconds = 0.8f;

        /// <summary>The share of an infected's poise a blow's force must reach to stagger it, and how long that lasts.</summary>
        public const float StaggerShare = 0.4f, StaggerMin = 0.35f, StaggerMax = 0.9f;

        /// <summary>After this many staggers in a row it stands firm for <see cref="SteadySeconds"/>, so nothing can be hit helpless forever.</summary>
        public const int StaggersInARow = 2;

        public const float SteadySeconds = 1.2f;

        /// <summary>How fast a struck body is thrown back (m/s), and the furthest one blow or several together throw it (m).</summary>
        public const float PushSpeed = 6f, PushMax = 1.8f;

        /// <summary>How fast an infected steps in while its arms are up, against its running pace.</summary>
        private const float StepInPace = 0.4f, StepInTo = 1.0f;

        private const float Instant = 1e-4f;

        /// <summary>
        /// Most infected raising their arms against the survivor at once, so a crowd can be read and fought: the others wait
        /// until one of those blows is over, and whoever has waited longest is next. One fewer on Exploration.
        /// </summary>
        public const int StrikersAtOnce = 4, StrikersExploring = 3;

        /// <summary>Those whose turn it is this tick, and how many more may strike without one.</summary>
        private readonly ZombieState[] _turn = new ZombieState[StrikersAtOnce];
        private int _turns, _room;

        /// <summary>Hands the free places to those that have waited longest, by nothing but what is saved.</summary>
        private void GiveTurns()
        {
            int free = _world.Settings.Preset == DifficultyPreset.Exploration ? StrikersExploring : StrikersAtOnce;
            foreach (ZombieState z in _world.Zombies.Values)
                if (z.WindUp > 0f && !z.WindUpTarget.IsValid && z.WindUpPrey < 0) free--;
            _turns = 0;
            _room = Math.Max(0, free);
            if (_room == 0) return;
            foreach (EntityId id in _ids)
            {
                ZombieState z = _world.Zombies[id];
                if (z.AttackCooldown >= 0f || z.Mode != ZombieMode.Attack || z.IsDead || z.WindUp > 0f || z.Stagger > 0f || z.Down > 0f) continue;
                int i = _turns;
                if (_turns < free) _turns++;
                else if (z.AttackCooldown < _turn[free - 1].AttackCooldown) i = free - 1;
                else continue;
                for (; i > 0 && _turn[i - 1].AttackCooldown > z.AttackCooldown; i--) _turn[i] = _turn[i - 1];
                _turn[i] = z;
            }
            _room = free - _turns;
        }

        private bool HasTurn(ZombieState z)
        {
            for (int i = 0; i < _turns; i++)
                if (_turn[i] == z) return true;
            return false;
        }

        /// <summary>Reeling, lying down or striking: the body is busy, so nothing is perceived or decided this tick.</summary>
        private bool Fighting(ZombieState z, ZombieArchetype a, PlayerState player, bool alive, float dt)
        {
            if (z.Down > 0f || z.Stagger > 0f)
            {
                z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
                if (z.Down > 0f)
                {
                    z.Down -= dt;
                    z.Stagger = 0f;
                    if (z.Down <= Instant)
                    {
                        // On its feet again: not to be knocked straight back down.
                        z.Down = 0f;
                        z.Staggers = StaggersInARow;
                        z.StaggerClock = SteadySeconds;
                    }
                }
                else
                {
                    z.Stagger -= dt;
                    if (z.Stagger <= Instant)
                    {
                        z.Stagger = 0f;
                        z.StaggerClock = SteadySeconds;
                    }
                }
                Adapter.Apply(z, a, default, dt);
                return true;
            }
            if (z.StaggerClock > 0f)
            {
                z.StaggerClock -= dt;
                if (z.StaggerClock <= Instant)
                {
                    z.StaggerClock = 0f;
                    z.Staggers = 0;
                }
            }
            if (z.WindUp <= 0f) return false;

            z.ModeTime += dt;
            z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
            z.WindUp -= dt;
            // Committed: it strikes at where its prey stood when the arms went up, stepping in on it.
            var d = new ZombieDecision { FaceTarget = true, FacePosition = z.LastKnownTarget };
            if (z.WindUp > Instant && Vec3.DistanceXZ(z.Position, z.LastKnownTarget) > StepInTo)
            {
                d.Move = true;
                d.Destination = z.LastKnownTarget;
                d.Speed = a.ChaseSpeed * StepInPace;
            }
            Adapter.Apply(z, a, d, dt);
            if (z.WindUp <= Instant) LandBlow(z, a, player, alive);
            return true;
        }

        private static void StartBlow(ZombieState z, ZombieArchetype a, EntityId colonist, int prey)
        {
            z.WindUp = Math.Max(0f, a.AttackWindup);
            z.WindUpTarget = colonist;
            z.WindUpPrey = prey;
        }

        private static void DropBlow(ZombieState z)
        {
            z.WindUp = 0f;
            z.WindUpTarget = EntityId.None;
            z.WindUpPrey = -1;
        }

        private static void EndFight(ZombieState z)
        {
            DropBlow(z);
            z.LeaveWindow();
            z.Stagger = z.Down = z.PushX = z.PushZ = z.StaggerClock = 0f;
            z.Staggers = 0;
        }

        /// <summary>The arms come down: whoever the blow was meant for is hurt if still in front of it, within reach and in the open.</summary>
        private void LandBlow(ZombieState z, ZombieArchetype a, PlayerState player, bool alive)
        {
            float harm = a.AttackDamage * _world.Settings.EnemyDamage;
            EntityId colonist = z.WindUpTarget;
            int prey = z.WindUpPrey;
            DropBlow(z);
            if (prey >= 0)
            {
                if (Crowd != null && Crowd.TryLocate(prey, out Vec3 at) && Reaches(z, a, at)) Crowd.Strike(prey, z.Id, harm);
            }
            else if (colonist.IsValid)
            {
                if (_world.Colonists.TryGetValue(colonist, out ColonistState c) && c.Activity != ColonistActivity.Down && Reaches(z, a, c.Position))
                    ColonistHit?.Invoke(colonist, harm);
            }
            else if (alive && Reaches(z, a, player.Position)) PlayerHit?.Invoke(z, harm);
        }

        private bool Reaches(ZombieState z, ZombieArchetype a, Vec3 target) =>
            Vec3.Distance(z.Position, target) <= a.AttackRange * BlowReach
            && PerceptionRules.InViewCone(z.Position, z.Yaw, target, BlowArc)
            && CanReach(z, target);

        /// <summary>
        /// A blow without harm of its own (a shove): throws the body back from <paramref name="from"/> and may stagger or fell it.
        /// Returns true if it staggered or went down.
        /// </summary>
        public bool Push(EntityId id, Vec3 from, HitImpact impact)
        {
            if (!_world.Zombies.TryGetValue(id, out ZombieState z) || z.IsDead) return false;
            LoseBreath(z);
            bool moved = Feel(z, from, impact);
            Announce(z, from, 0f, impact);
            Notice(z, from, impact);
            return moved;
        }

        /// <summary>Holds an infected where it stands for <paramref name="seconds"/>, without hurting or alarming it.</summary>
        public void Hold(EntityId id, float seconds)
        {
            if (_world.Zombies.TryGetValue(id, out ZombieState z) && !z.IsDead && !z.IsDown) z.Stagger = Math.Max(z.Stagger, seconds);
        }

        /// <summary>What a blow does to a body that survives it. Returns true if it staggers or goes down.</summary>
        private bool Feel(ZombieState z, Vec3 from, HitImpact impact)
        {
            if (impact.Force <= 0f && impact.KnockdownChance <= 0f && impact.MinStagger <= 0f) return false;
            float poise = Math.Max(0.05f, _content.Archetype(z.Archetype).Poise);
            bool steady = z.Steady;
            Vec3 away = z.Position - from;
            away.Y = 0f;
            if (away.SqrMagnitude < 1e-4f) away = new Vec3((float)-Math.Sin(z.Yaw * Math.PI / 180.0), 0f, (float)-Math.Cos(z.Yaw * Math.PI / 180.0));
            Vec3 push = new Vec3(z.PushX, 0f, z.PushZ) + away.Normalized * (z.Down > 0f ? 0f : impact.Force * (steady ? 0.35f : 1f));
            if (push.Magnitude > PushMax) push = push.Normalized * PushMax;
            z.PushX = push.X;
            z.PushZ = push.Z;
            if (z.Down > 0f || steady) return false;
            if (impact.KnockdownChance > 0f && !_content.Archetype(z.Archetype).Crawls && _world.CombatRng.Chance(impact.KnockdownChance))
            {
                DropBlow(z);
                z.LeaveWindow();
                z.Stagger = 0f;
                Fell(z, from, impact);
                if (!impact.RunOver && OthersLie(z, _content.Archetype(z.Archetype), out Vec3 beside))
                {
                    z.PushX = beside.X - z.Position.X;
                    z.PushZ = beside.Z - z.Position.Z;
                }
                z.Down = DownSeconds + GetUpSeconds;
                return true;
            }
            if (z.Staggers >= StaggersInARow) return false;
            if (impact.Force < poise * StaggerShare && impact.MinStagger <= 0f) return false;
            DropBlow(z);
            z.LeaveWindow();
            z.Staggers++;
            z.StaggerClock = 0f;
            z.Stagger = Math.Max(z.Stagger, Math.Max(impact.MinStagger, Math.Min(StaggerMax, Math.Max(StaggerMin, 0.35f + 0.4f * impact.Force / poise))));
            return true;
        }

        /// <summary>How it goes down: away from the blow, and the way that blow throws a body. One that lies already stays as it lies.</summary>
        private static void Fell(ZombieState z, Vec3 from, HitImpact impact)
        {
            if (z.Down > 0f) return;
            z.Fall = impact.RunOver ? BodyFall.Crushed : impact.Kind == HitKind.Blast ? BodyFall.Thrown : impact.Zone == HitZone.Head ? BodyFall.Dropped : BodyFall.Toppled;
            Vec3 along = z.Position - from;
            if (impact.Kind == HitKind.None || along.X * along.X + along.Z * along.Z < 1e-4f) return;
            double yaw = z.Yaw * Math.PI / 180.0;
            z.FellForward = along.X * Math.Sin(yaw) + along.Z * Math.Cos(yaw) > 0.0;
        }

        private readonly List<(Vec3 Feet, Vec3 Along)> _lying = new List<(Vec3, Vec3)>();

        /// <summary>
        /// Whether others lie already where one falls, and the place <paramref name="beside"/> them it comes down on instead: from
        /// where the blow throws it, a step aside. It is the falling that takes it there: one that lies on the ground is not
        /// moved when it dies.
        /// </summary>
        private bool OthersLie(ZombieState z, ZombieArchetype a, out Vec3 beside)
        {
            beside = z.Position;
            if (!(Adapter is IRoomAdapter room)) return false;
            const float near = 2f * CorpseRules.Length + PushMax + CorpseRules.MostAside;
            _lying.Clear();
            foreach (CorpseState c in _world.Corpses.Values)
                if (!c.Held && Vec3.Distance(c.Position, z.Position) < near) _lying.Add((c.Position, CorpseRules.Along(c)));
            foreach (ZombieState o in _world.Zombies.Values)
                if ((o.IsDead || o.Down > 0f) && !o.Id.Equals(z.Id) && Vec3.Distance(o.Position, z.Position) < near) _lying.Add(Lies(o, _content.Archetype(o.Archetype)));
            if (_lying.Count == 0) return false;
            // A wall may stop it before.
            if (z.PushX != 0f || z.PushZ != 0f) beside = room.Towards(z, z.Position + new Vec3(z.PushX, 0f, z.PushZ));
            beside = CorpseRules.Beside(beside, Lies(z, a).Along, _lying, place => room.Towards(z, place));
            return true;
        }

        /// <summary>Where the feet of one on the ground come to rest and which way it lies from there (see <see cref="CorpseRules.Of(ZombieState, WorldState, bool)"/>).</summary>
        private static (Vec3 Feet, Vec3 Along) Lies(ZombieState z, ZombieArchetype a)
        {
            Vec3 along = CorpseRules.Along(z.Yaw, z.FellForward || a.Crawls), rests = z.Position + new Vec3(z.PushX, 0f, z.PushZ);
            return (a.Crawls ? rests - along * z.Ahead : rests, along);
        }

        private void Announce(ZombieState z, Vec3 from, float amount, HitImpact impact)
        {
            if (impact.Kind == HitKind.None) return;
            _bus?.Publish(new InfectedStruck(z.Id, z.Position, from, amount, impact, z.IsDead, z.Stagger > 0f && !z.IsDead, z.Down > 0f));
        }

        /// <summary>Being struck tells it where the attacker is, and by the survivor's own hand also who it was.</summary>
        private static void Notice(ZombieState z, Vec3 attackerPosition, HitImpact impact)
        {
            if (impact.ByPlayer) MadeOut(z);
            z.LastKnownTarget = attackerPosition;
            z.TimeSinceSeen = 0f;
            if (z.Mode != ZombieMode.Attack) z.Mode = ZombieMode.Chase;
        }
    }
}
