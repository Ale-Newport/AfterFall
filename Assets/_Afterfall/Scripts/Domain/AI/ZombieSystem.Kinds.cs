using System;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// What the uncommon infected do that the others do not (<see cref="InfectedKinds"/>). Each can be told apart from afar, says
    /// what it is about to do, and has something that works against it: a crawler is stamped on; a bloated one is left alone
    /// where it falls; a screamer is hit, or loses sight of its prey, before it has drawn breath; armour covers neither the legs
    /// nor anybody on the ground.
    /// </summary>
    public sealed partial class ZombieSystem
    {
        /// <summary>A screamer draws breath for this long, in sight of its prey and within this distance of it, and is heard this far (m).</summary>
        public const float BreathSeconds = 1.5f, ScreamRange = 22f, ScreamRadius = 38f;

        /// <summary>Seconds before the same one screams again, and before it tries again once something stopped it.</summary>
        public const float ScreamPause = 40f, BrokenOffPause = 8f;

        /// <summary>It backs away from prey nearer than the first and comes no nearer than the second (m).</summary>
        public const float BackOff = 7f, StandsOff = 12f;

        /// <summary>A crawler's position is this far ahead of its feet, about under its chest (m).</summary>
        public const float CrawlAhead = 1.2f;

        /// <summary>A shot in the legs that leaves a walker less than this share of its health takes them from under it for good.</summary>
        public const float CrippledBelow = 0.5f;

        /// <summary>How near an uncommon one must be, in the open, for the survivor to see what it is (m).</summary>
        public const float MeetRange = 25f;

        /// <summary>Makes an infected one of another kind, with that kind's strength.</summary>
        public void Become(ZombieState z, string kind)
        {
            if (!_content.Archetypes.TryGetValue(kind, out ZombieArchetype a)) return;
            z.Archetype = a.Id;
            z.Health = a.MaxHealth;
            z.Ahead = a.Crawls ? CrawlAhead : 0f;
        }

        /// <summary>On the ground, whether knocked down or because it crawls: it is struck from above and can be stamped on.</summary>
        public bool LiesLow(ZombieState z) => z.IsDown || (!z.IsDead && _content.Archetype(z.Archetype).Crawls);

        // ------------------------------------------------------------------ armour

        /// <summary>
        /// The share of a blow that a vest or a helmet takes. Nothing covers the legs; on the ground, or by a lucky blow, the
        /// gaps are found; and neither fire, a blast nor a wheel asks for them.
        /// </summary>
        public static float Guard(ZombieState z, ZombieArchetype a, in HitImpact impact)
        {
            if ((a.BodyArmour <= 0f && a.HeadArmour <= 0f) || z.Down > 0f || impact.RunOver) return 0f;
            switch (impact.Kind)
            {
                case HitKind.None:
                case HitKind.Blast:
                case HitKind.Stomp:
                case HitKind.Shove: return 0f;
            }
            if (impact.Critical && impact.Kind != HitKind.Shot) return 0f;
            return impact.Zone == HitZone.Head ? a.HeadArmour : impact.Zone == HitZone.Legs ? 0f : a.BodyArmour;
        }

        // ------------------------------------------------------------------ crawlers

        /// <summary>A walker shot in the legs goes down and crawls from then on.</summary>
        private bool Cripple(ZombieState z, ZombieArchetype a, in HitImpact impact)
        {
            if (!_world.Settings.UncommonInfected || impact.Kind != HitKind.Shot || impact.Zone != HitZone.Legs || a.Id != "wanderer" || z.Health > a.MaxHealth * CrippledBelow
                || !_content.Archetypes.TryGetValue(InfectedKinds.Crawler, out ZombieArchetype crawler)) return false;
            DropBlow(z);
            z.Stagger = 0f;
            if (z.Down <= 0f)
            {
                z.Fall = BodyFall.Toppled;
                z.FellForward = true;
            }
            z.Down = DownSeconds;
            z.Archetype = crawler.Id;
            z.Health = Math.Min(z.Health, crawler.MaxHealth);
            z.Ahead = 0f;
            return true;
        }

        /// <summary>One that fell where it stood gets its chest ahead of where its feet were as it crawls on.</summary>
        private static void CrawlOn(ZombieState z, ZombieArchetype a, in ZombieDecision d, float dt)
        {
            if (a.Crawls && d.Move && z.Ahead < CrawlAhead) z.Ahead = Math.Min(CrawlAhead, z.Ahead + d.Speed * 0.7f * dt);
        }

        // ------------------------------------------------------------------ screamers

        /// <summary>
        /// Drawing breath: it stands and faces its prey. Out of its sight, or struck (<see cref="LoseBreath"/>), nothing comes of it.
        /// True while it is at it, so that nothing else is decided.
        /// </summary>
        private bool Breathes(ZombieState z, ZombieArchetype a, PlayerState player, bool alive, float dt, double now)
        {
            if (!a.Screams) return false;
            if (z.ScreamIn <= 0f)
            {
                z.ScreamRest = Math.Max(0f, z.ScreamRest - dt);
                return false;
            }
            if (!alive || !Adapter.HasLineOfSight(z, player.Position) || (Obscured?.Invoke(z.Position, player.Position) ?? false))
            {
                LoseBreath(z);
                return false;
            }
            z.ModeTime += dt;
            z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
            z.LastKnownTarget = player.Position;
            z.TimeSinceSeen = 0f;
            z.ScreamIn -= dt;
            if (z.ScreamIn <= Instant)
            {
                z.ScreamIn = 0f;
                z.ScreamRest = ScreamPause;
                Noise.Emit(z.Position, ScreamRadius, now, "scream");
                _bus?.Publish(new InfectedScreamed(z.Id, z.Position, true));
            }
            Adapter.Apply(z, a, new ZombieDecision { FaceTarget = true, FacePosition = player.Position }, dt);
            return true;
        }

        /// <summary>Whatever throws it off stops the scream before it comes.</summary>
        private static void LoseBreath(ZombieState z)
        {
            if (z.ScreamIn <= 0f) return;
            z.ScreamIn = 0f;
            z.ScreamRest = BrokenOffPause;
        }

        /// <summary>A screamer does not close in: it calls the others and keeps its distance, and only claws at whoever has reached it.</summary>
        private void KeepOff(ZombieState z, ZombieArchetype a, in ZombiePerception p, bool atSurvivor, ref ZombieDecision d)
        {
            if (!a.Screams || d.Attack || !p.TargetVisible || !p.TargetAlive || !Hunts(z)) return;
            if (atSurvivor && z.ScreamRest <= 0f && p.TargetDistance <= ScreamRange)
            {
                z.ScreamIn = BreathSeconds;
                d = new ZombieDecision { FaceTarget = true, FacePosition = p.TargetPosition };
                _bus?.Publish(new InfectedScreamed(z.Id, z.Position, false));
                return;
            }
            if (z.Mode == ZombieMode.Attack || p.TargetDistance >= StandsOff) return;
            d = new ZombieDecision { FaceTarget = true, FacePosition = p.TargetPosition };
            if (p.TargetDistance >= BackOff) return;
            Vec3 away = z.Position - p.TargetPosition;
            away.Y = 0f;
            d.FaceTarget = false;
            d.Move = true;
            d.Destination = z.Position + (away.SqrMagnitude > 1e-4f ? away.Normalized : new Vec3(0f, 0f, 1f)) * BackOff;
            d.Speed = a.ChaseSpeed;
        }

        // ------------------------------------------------------------------ bloated ones, and meeting any of them

        /// <summary>It is dead, and what it is full of is not done yet.</summary>
        private void Swell(ZombieState z, ZombieArchetype a)
        {
            if (!a.Bursts) return;
            double yaw = z.Yaw * Math.PI / 180.0, way = z.FellForward ? 0.9 : -0.9;
            var middle = new Vec3((float)(Math.Sin(yaw) * way), 0f, (float)(Math.Cos(yaw) * way));
            _world.GasClouds.Add(new GasCloud { Position = z.Position + middle });
            _bus?.Publish(new BodySwells(z.Id, z.Position + middle));
        }

        /// <summary>The first time one of a kind stands in the open near the survivor, they see what it is and what helps.</summary>
        private void Meet(ZombieState z, ZombieArchetype a, PlayerState player, bool alive, float distance)
        {
            if (a.Hint.Length == 0 || !alive || distance > MeetRange || _world.KindsMet.Contains(a.Id) || !Adapter.HasLineOfSight(z, player.Position)) return;
            _world.KindsMet.Add(a.Id);
            _bus?.Publish(new Notification(a.Hint, Severity.Warning));
        }
    }
}
