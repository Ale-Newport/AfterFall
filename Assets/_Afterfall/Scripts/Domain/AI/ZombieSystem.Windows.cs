using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;

namespace Afterfall.Domain.AI
{
    /// <summary>For adapters that tell seeing somebody from getting at them: glass is seen through but struck on.</summary>
    public interface IReachAdapter
    {
        /// <summary>Whether nothing solid, glass included, is between an infected and somebody.</summary>
        bool CanReach(ZombieState zombie, Vec3 target);
    }

    /// <summary>
    /// The infected at the windows of a house: held up outside while whoever they are after is in there, they beat the planks
    /// down, then the glass in, and climb through one after the other. They see through glass, not through curtains.
    /// </summary>
    public sealed partial class ZombieSystem
    {
        /// <summary>The windows of the buildings that stand (set by the session; null: walls have none).</summary>
        public WindowMap Windows { get; set; }

        /// <summary>How far a blow at planks is heard, as at a door.</summary>
        private const float BreachNoise = 14f;

        /// <summary>Within this distance of a window an infected begins to climb; from further it steps up to it.</summary>
        private const float ClimbFromWithin = 1.6f;

        /// <summary>Metres within which the survivor is told of a window or a door that is not their own being broken in.</summary>
        private const float NearbyWarning = 40f;

        private readonly Dictionary<string, int> _atWindow = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, double> _windowWarnings = new Dictionary<string, double>(StringComparer.Ordinal);

        private bool CanReach(ZombieState z, Vec3 target) => Adapter is IReachAdapter r ? r.CanReach(z, target) : Adapter.HasLineOfSight(z, target);

        /// <summary>Whether an infected could see somebody at a place if it looked: nothing solid, drawn or boarded up is between them.</summary>
        public bool Sees(ZombieState z, Vec3 target) => Adapter.HasLineOfSight(z, target) && !(Obscured?.Invoke(z.Position, target) ?? false);

        /// <summary>Whether one of the infected is climbing through a window now.</summary>
        public bool SomeoneIn(string key)
        {
            foreach (ZombieState z in _world.Zombies.Values)
                if (z.IsClimbing && z.AtWindow == key) return true;
            return false;
        }

        private void CountAtWindows()
        {
            _atWindow.Clear();
            foreach (ZombieState z in _world.Zombies.Values)
            {
                if (z.IsDead || z.AtWindow.Length == 0) continue;
                _atWindow.TryGetValue(z.AtWindow, out int n);
                _atWindow[z.AtWindow] = n + 1;
            }
        }

        /// <summary>A sill is out of reach of one that crawls: it goes round by the doors.</summary>
        private bool Creeps(ZombieState z) => _content.Archetype(z.Archetype).Crawls;

        private bool JoinAtWindow(ZombieState z, string key)
        {
            _atWindow.TryGetValue(key, out int n);
            if (n >= MostBatterers) return false;
            _atWindow[key] = n + 1;
            z.AtWindow = key;
            z.StallTime = 0f;
            z.LastGoalDistance = -1f;
            return true;
        }

        /// <summary>
        /// Held up at a house: the nearest window within reach that leads to what it is after, unless a door is nearer
        /// (<paramref name="door"/>: how far that is).
        /// </summary>
        private bool FindWindow(ZombieState z, float door)
        {
            if (Windows == null || Creeps(z)) return false;
            Vec3 goal = z.Mode == ZombieMode.Investigate ? z.MoveTarget : z.LastKnownTarget;
            bool Leads(WindowSite s)
            {
                if (s.Window.Floor != 0 || Windows.ShutterDown(s.Window)) return false;
                bool outside = s.Outward(z.Position) > 0f, within = s.Building.ToPlan(goal, out _, out _, out _);
                if (outside != within) return false;
                return Windows.TryWay(s, outside, Windows.Ground, out _, out _, out _);
            }
            return Windows.TryNearest(z.Position, Math.Min(door, BreachReach), Leads, out WindowSite site) && JoinAtWindow(z, site.Key);
        }

        /// <summary>Its prey is within arm's length behind a pane or planks: it goes for the window between them.</summary>
        private bool FindWindowBetween(ZombieState z, Vec3 prey)
        {
            var chest = new Vec3(0f, 1.3f, 0f);
            return Windows != null && !Creeps(z) && Windows.TryBetween(z.Position + chest, prey + chest, s => !Windows.ShutterDown(s.Window), out WindowSite site) && JoinAtWindow(z, site.Key);
        }

        /// <summary>One tick at its window. False when it has given it up.</summary>
        private bool WorkAtWindow(ZombieState z, ZombieArchetype a, ZombiePerception p, float dt, double now)
        {
            if (Windows == null || !Windows.TryFind(z.AtWindow, out WindowSite site) || Vec3.DistanceXZ(site.Middle, z.Position) > BreachReach + 0.6f + site.Window.Width * 0.5f
                // It sees its prey, and not on the other side.
                || (p.TargetVisible && p.TargetAlive && site.Building.ToPlan(p.TargetPosition, out _, out _, out _) != site.Outward(z.Position) > 0f))
            {
                z.LeaveWindow();
                return false;
            }
            if (a.Crawls)
            {
                // Its legs were shot from under it at the sill.
                z.LeaveWindow();
                return false;
            }
            WindowState s = _world.WindowAt(site.Key);
            z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
            var d = new ZombieDecision { FaceTarget = true, FacePosition = site.Middle };
            if (WindowRules.Passable(s))
            {
                bool inward = site.Outward(z.Position) > 0f;
                if (!Windows.TryWay(site, inward, Windows.Ground, out Vec3 from, out Vec3 to, out _))
                {
                    z.LeaveWindow();
                    return false;
                }
                if (SomeoneIn(site.Key)) Adapter.Apply(z, a, d, dt);
                else if (Vec3.DistanceXZ(z.Position, from) > ClimbFromWithin && !OutOfPatience(z, site, dt))
                {
                    d.Move = true;
                    d.Destination = from;
                    d.Speed = a.InvestigateSpeed;
                    Adapter.Apply(z, a, d, dt);
                }
                else if (site.DistanceTo(z.Position) <= BreachReach) BeginClimb(z, site, to, now);
                else
                {
                    z.LeaveWindow();
                    return false;
                }
                return true;
            }
            if (GoesUpToWindow(site, z, a, dt)) return true;
            if (z.AtWindow.Length == 0) return false;
            if (z.AttackCooldown <= 0f)
            {
                d.Attack = d.Breaks = true;
                z.AttackCooldown = a.AttackCooldown;
                if (s == null) _world.Windows[site.Key] = s = new WindowState { Drawn = site.Window.DrawnAtFirst };
                bool planks = s.PlankHealth > 0f;
                bool broke = WindowRules.Hit(s, a.AttackDamage * StructureDamageMultiplier * _world.Settings.EnemyDamage, out bool gone);
                Noise.Emit(site.Middle, broke ? WindowRules.BreakNoise : planks ? BreachNoise : WindowRules.TapNoise, now, BreachSource);
                Warn(site, now, planks ? "The infected are tearing at a boarded window!" : "The infected are breaking a window!");
                _world.MarkChanged();
                _bus?.Publish(new WindowChanged(site.Key, broke ? WindowChange.Broken : gone ? WindowChange.Unboarded : WindowChange.Struck, site.Middle));
            }
            Adapter.Apply(z, a, d, dt);
            return true;
        }

        /// <summary>
        /// Takes one that a blow threw off back to the glass before it strikes again. True while it is on its way; one that
        /// cannot get there strikes over whoever stands before it if it is close enough, and gives the window up otherwise.
        /// </summary>
        private bool GoesUpToWindow(WindowSite site, ZombieState z, ZombieArchetype a, float dt)
        {
            float off = site.DistanceTo(z.Position);
            if (off <= StrikeReach)
            {
                z.StallTime = 0f;
                z.LastGoalDistance = -1f;
                return false;
            }
            if (OutOfPatience(z, site, dt))
            {
                if (off > BreachReach) z.LeaveWindow();
                return false;
            }
            float side = site.Outward(z.Position) > 0f ? 1f : -1f;
            Vec3 at = site.At(0f, 0f, side * (site.Window.Wall.Thickness * 0.5f + 0.5f));
            at.Y = z.Position.Y;
            var d = new ZombieDecision { Move = true, Destination = at, Speed = z.Mode == ZombieMode.Chase ? a.ChaseSpeed : a.InvestigateSpeed };
            Adapter.Apply(z, a, d, dt);
            return true;
        }

        /// <summary>
        /// Counts how long it has come no nearer to the glass itself, down to the last step: whatever keeps it off, it does not
        /// stand there for good.
        /// </summary>
        private static bool OutOfPatience(ZombieState z, WindowSite site, float dt)
        {
            if (z.StallTime >= StallSeconds) return true;
            float off = site.DistanceTo(z.Position);
            if (z.LastGoalDistance < 0f || off < z.LastGoalDistance - 0.1f)
            {
                z.LastGoalDistance = off;
                z.StallTime = 0f;
            }
            else z.StallTime += dt;
            return false;
        }

        private void Warn(WindowSite site, double now, string text)
        {
            if (!Nearby(site.Middle)) return;
            string key = site.Key + text;
            if (_windowWarnings.TryGetValue(key, out double last) && now - last <= 20.0) return;
            _windowWarnings[key] = now;
            _bus?.Publish(new Notification(text, Severity.Danger));
        }

        private bool Nearby(Vec3 place) => _world.Player != null && Vec3.Distance(_world.Player.Position, place) <= NearbyWarning;

        private void BeginClimb(ZombieState z, WindowSite site, Vec3 to, double now)
        {
            z.AtWindow = site.Key;
            z.Climb = WindowRules.InfectedClimbSeconds;
            z.ClimbFrom = z.Position;
            z.ClimbOver = site.OverSill;
            z.ClimbTo = to;
            z.BreachTarget = EntityId.None;
            DropBlow(z);
            Noise.Emit(site.Middle, WindowRules.ClimbNoise, now, "breach");
            if (_world.Player != null && site.Building.ToPlan(_world.Player.Position, out _, out _, out _)) Warn(site, now, "Something is climbing in through a window!");
            _bus?.Publish(new InfectedClimbs(z.Id, site.Key));
        }

        /// <summary>
        /// An infected whose way leads through an open or broken window has come to it: it climbs, or waits while another one does.
        /// True when it is climbing.
        /// </summary>
        public bool ClimbThrough(ZombieState z, string key)
        {
            if (z.IsClimbing) return true;
            if (z.IsDead || z.Stagger > 0f || z.Down > 0f || z.WindUp > 0f || Windows == null || Creeps(z) || !WindowRules.Passable(_world.WindowAt(key)) || SomeoneIn(key)) return false;
            if (!Windows.TryFind(key, out WindowSite site) || !Windows.TryWay(site, site.Outward(z.Position) > 0f, Windows.Ground, out _, out Vec3 to, out _)) return false;
            BeginClimb(z, site, to, _world.Clock.ElapsedSeconds);
            return true;
        }

        /// <summary>Half way through a window it does nothing else.</summary>
        private bool Climbs(ZombieState z, float dt)
        {
            if (z.Climb <= 0f) return false;
            z.Climb = Math.Max(0f, z.Climb - dt);
            z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
            z.StallTime = 0f;
            z.LastGoalDistance = -1f;
            Vec3 along = z.ClimbTo - z.ClimbFrom;
            z.Yaw = (float)(Math.Atan2(along.X, along.Z) * 180.0 / Math.PI);
            if (z.Climb > Instant)
            {
                z.Position = ZombieState.ClimbPath(z.ClimbFrom, z.ClimbOver, z.ClimbTo, 1f - z.Climb / WindowRules.InfectedClimbSeconds);
                return true;
            }
            z.Climb = 0f;
            z.AtWindow = "";
            z.Position = z.ClimbTo;
            return true;
        }
    }
}
