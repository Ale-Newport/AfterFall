using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.AI
{
    /// <summary>A sound in the world that the infected can hear (footsteps, combat, machines).</summary>
    public struct NoiseEvent
    {
        public Vec3 Position;
        public float Radius;
        public double Time;
        public string Source;

        /// <summary>The closed space it was made in (see <see cref="NoiseBoard.Shell"/>).</summary>
        public long Inside;

        /// <summary>It gets out of there through a broken or open window (see <see cref="NoiseBoard.Leaks"/>).</summary>
        public bool Leaks;
    }

    /// <summary>Short-lived buffer of recent noises. Not persisted.</summary>
    public sealed class NoiseBoard
    {
        public const double Lifetime = 1.5;
        private readonly List<NoiseEvent> _events = new List<NoiseEvent>();

        public IReadOnlyList<NoiseEvent> Events => _events;

        /// <summary>Raised for every noise as it is made (loud ones empty whole streets).</summary>
        public event Action<NoiseEvent> Emitted;

        /// <summary>
        /// Which closed space a point lies in: 0 in the open, otherwise the same number everywhere inside one building
        /// (null: walls do not matter).
        /// </summary>
        public Func<Vec3, long> Shell { get; set; }

        /// <summary>What is left of a noise's reach once it has to pass a wall.</summary>
        public const float WallFactor = 0.6f;

        /// <summary>Whether a noise made at a point gets out through a broken or open window (null: no window ever is).</summary>
        public Func<Vec3, bool> Leaks { get; set; }

        /// <summary>What is left of its reach then.</summary>
        public const float WindowFactor = 0.85f;

        /// <summary>Counts noises, so a listener knows whether anything new was made.</summary>
        public long Made { get; private set; }

        /// <summary>Makes a noise. One that comes from <paramref name="aloft"/> goes out over the roofs, whatever stands below it.</summary>
        public void Emit(Vec3 position, float radius, double now, string source, bool aloft = false)
        {
            if (radius <= 0f) return;
            var e = new NoiseEvent { Position = position, Radius = radius, Time = now, Source = source, Inside = aloft ? 0 : Shell?.Invoke(position) ?? 0 };
            e.Leaks = e.Inside != 0 && Leaks != null && Leaks(position);
            _events.Add(e);
            Made++;
            Emitted?.Invoke(e);
        }

        public void Expire(double now)
        {
            for (int i = _events.Count - 1; i >= 0; i--)
                if (now - _events[i].Time > Lifetime) _events.RemoveAt(i);
        }

        /// <summary>
        /// The noise that stands out most to a listener, if it hears any: what counts is how far inside a noise's reach it is,
        /// so a gunshot down the street drowns out footsteps next door. A wall between them takes away part of the reach.
        /// Noises of the source <paramref name="except"/> are left out.
        /// </summary>
        public bool TryHear(Vec3 listener, float hearingMultiplier, out NoiseEvent heard, string except = null)
        {
            heard = default;
            float best = -1f;
            long inside = -1;
            for (int i = 0; i < _events.Count; i++)
            {
                NoiseEvent e = _events[i];
                if (except != null && e.Source == except) continue;
                float d = Vec3.DistanceXZ(listener, e.Position), reach = e.Radius * hearingMultiplier;
                if (d > reach || reach <= 0f) continue;
                if (Shell != null && d > 0.5f)
                {
                    if (inside < 0) inside = Shell(listener);
                    if (e.Inside != inside) reach *= e.Leaks ? WindowFactor : WallFactor;
                    if (d > reach) continue;
                }
                float loudness = 1f - d / reach;
                if (loudness <= best) continue;
                best = loudness;
                heard = e;
            }
            return best >= 0f;
        }
    }

    public static class PerceptionRules
    {
        public static bool InViewCone(Vec3 from, float yawDegrees, Vec3 to, float fovDegrees)
        {
            float dx = to.X - from.X, dz = to.Z - from.Z;
            if (dx * dx + dz * dz < 1e-4f) return true;
            double angleTo = Math.Atan2(dx, dz) * 180.0 / Math.PI;
            double diff = Math.Abs(NormalizeAngle(angleTo - yawDegrees));
            return diff <= fovDegrees * 0.5;
        }

        /// <summary>Sight range after darkness and stealth modifiers.</summary>
        public static float EffectiveSightRange(ZombieArchetype a, float daylight01, bool targetCrouching, bool targetSprinting)
        {
            float light = 0.45f + 0.55f * Math.Max(0f, Math.Min(1f, daylight01));
            float stance = targetCrouching ? 0.6f : targetSprinting ? 1.15f : 1f;
            return a.SightRange * light * stance;
        }

        /// <summary>
        /// Vision check. Line of sight must be supplied by the caller (physics raycast in the
        /// game, assumed clear in pure simulations). Very close targets are sensed regardless
        /// of facing — but never through walls.
        /// </summary>
        public static bool CanSee(ZombieState z, ZombieArchetype a, Vec3 target, float daylight01, bool crouching, bool sprinting, bool lineOfSightClear, float weatherFactor = 1f)
        {
            if (!lineOfSightClear) return false;
            float d = Vec3.Distance(z.Position, target);
            if (d <= StealthRules.SenseRadius(z, a, target, crouching, sprinting)) return true;
            if (d > EffectiveSightRange(a, daylight01, crouching, sprinting) * weatherFactor) return false;
            return InViewCone(z.Position, z.Yaw, target, a.SightFovDegrees);
        }

        public static double NormalizeAngle(double deg)
        {
            deg %= 360.0;
            if (deg > 180) deg -= 360;
            if (deg < -180) deg += 360;
            return deg;
        }
    }

    /// <summary>
    /// Pure state machine for the infected:
    /// Idle/Wander → Investigate stimulus → Chase → Attack → lose target → Search → resume.
    /// No omniscience: it only reacts to what <see cref="ZombiePerception"/> reports.
    /// </summary>
    public static class ZombieBrain
    {
        /// <summary>
        /// How near a heard noise an investigating infected must be before it counts as there (m). The navigation's
        /// "reached" describes the last destination it was given, so one that has just heard a noise would otherwise stop
        /// at once and search about it instead of walking to it.
        /// </summary>
        public const float InvestigateArrival = 2.5f;

        public static ZombieDecision Think(ZombieState z, ZombieArchetype a, ZombiePerception p, DeterministicRandom rng, float dt)
        {
            var d = new ZombieDecision();
            if (z.IsDead) return d;

            z.ModeTime += dt;
            if (z.AttackCooldown > 0f) z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);

            bool seesTarget = p.TargetVisible && p.TargetAlive;
            if (seesTarget)
            {
                z.LastKnownTarget = p.TargetPosition;
                z.TimeSinceSeen = 0f;
                if (p.TargetDistance <= a.AttackRange) Enter(z, ZombieMode.Attack);
                else if (z.Mode != ZombieMode.Chase && z.Mode != ZombieMode.Attack) Enter(z, ZombieMode.Chase);
            }
            else
            {
                z.TimeSinceSeen += dt;
            }

            switch (z.Mode)
            {
                case ZombieMode.Idle:
                    if (TryInvestigate(z, p)) goto case ZombieMode.Investigate;
                    z.IdleTimer -= dt;
                    if (z.IdleTimer <= 0f)
                    {
                        Enter(z, ZombieMode.Wander);
                        z.MoveTarget = RandomPointNear(z.Home, a.WanderRadius, rng);
                        goto case ZombieMode.Wander;
                    }
                    break;

                case ZombieMode.Wander:
                    if (TryInvestigate(z, p)) goto case ZombieMode.Investigate;
                    if (p.ReachedDestination || p.PathFailed || z.ModeTime > 25f)
                    {
                        Enter(z, ZombieMode.Idle);
                        z.IdleTimer = rng.Range(2f, 7f);
                        break;
                    }
                    Move(ref d, z.MoveTarget, a.WalkSpeed);
                    break;

                case ZombieMode.Investigate:
                    if (p.HeardNoise) z.MoveTarget = p.NoisePosition;
                    bool there = p.ReachedDestination && Vec3.DistanceXZ(z.Position, z.MoveTarget) <= InvestigateArrival;
                    if (there || p.PathFailed || z.ModeTime > 20f)
                    {
                        Enter(z, ZombieMode.Search);
                        z.LastKnownTarget = z.MoveTarget;
                        break;
                    }
                    Move(ref d, z.MoveTarget, a.InvestigateSpeed);
                    break;

                case ZombieMode.Chase:
                    if (!p.TargetAlive)
                    {
                        Enter(z, ZombieMode.Search);
                        break;
                    }
                    if (!seesTarget && (z.TimeSinceSeen > a.LoseTargetSeconds || p.PathFailed))
                    {
                        Enter(z, ZombieMode.Search);
                        break;
                    }
                    Move(ref d, z.LastKnownTarget, a.ChaseSpeed);
                    break;

                case ZombieMode.Attack:
                    if (!p.TargetAlive || !seesTarget)
                    {
                        Enter(z, p.TargetAlive ? ZombieMode.Chase : ZombieMode.Search);
                        if (z.Mode == ZombieMode.Chase) Move(ref d, z.LastKnownTarget, a.ChaseSpeed);
                        break;
                    }
                    if (p.TargetDistance > a.AttackRange * 1.2f)
                    {
                        Enter(z, ZombieMode.Chase);
                        Move(ref d, z.LastKnownTarget, a.ChaseSpeed);
                        break;
                    }
                    d.FaceTarget = true;
                    d.FacePosition = p.TargetPosition;
                    if (z.AttackCooldown <= 0f && p.NoRoom) z.AttackCooldown -= dt;
                    else if (z.AttackCooldown <= 0f)
                    {
                        d.Attack = true;
                        z.AttackCooldown = a.AttackCooldown;
                    }
                    break;

                case ZombieMode.Search:
                    if (TryInvestigate(z, p)) goto case ZombieMode.Investigate;
                    if (z.ModeTime > a.SearchSeconds)
                    {
                        Enter(z, ZombieMode.Idle);
                        z.IdleTimer = rng.Range(1f, 4f);
                        break;
                    }
                    if (p.ReachedDestination || p.PathFailed || Vec3.DistanceXZ(z.Position, z.MoveTarget) < 1f || z.MoveTarget.Equals(Vec3.Zero))
                        z.MoveTarget = RandomPointNear(z.LastKnownTarget, 6f, rng);
                    Move(ref d, z.MoveTarget, a.InvestigateSpeed);
                    break;
            }
            return d;
        }

        private static bool TryInvestigate(ZombieState z, ZombiePerception p)
        {
            if (!p.HeardNoise) return false;
            Enter(z, ZombieMode.Investigate);
            z.MoveTarget = p.NoisePosition;
            return true;
        }

        private static void Enter(ZombieState z, ZombieMode mode)
        {
            if (z.Mode == mode) return;
            z.Mode = mode;
            z.ModeTime = 0f;
        }

        private static void Move(ref ZombieDecision d, Vec3 target, float speed)
        {
            d.Move = true;
            d.Destination = target;
            d.Speed = speed;
        }

        private static Vec3 RandomPointNear(Vec3 center, float radius, DeterministicRandom rng)
        {
            float ang = rng.Range(0f, (float)(Math.PI * 2));
            float r = rng.Range(radius * 0.3f, radius);
            return new Vec3(center.X + (float)Math.Cos(ang) * r, center.Y, center.Z + (float)Math.Sin(ang) * r);
        }
    }
}
