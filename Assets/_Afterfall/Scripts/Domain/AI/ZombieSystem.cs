using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.AI
{
    /// <summary>Navigation feedback for a zombie's current destination.</summary>
    public struct ZombieNavStatus
    {
        public bool ReachedDestination;
        public bool PathFailed;
        public WayToGoal Way;
    }

    /// <summary>What an adapter knows of an infected's way to a place, such as its current destination.</summary>
    public enum WayToGoal
    {
        /// <summary>It cannot tell (it moves bodies in straight lines).</summary>
        Unknown,

        /// <summary>It is being worked out.</summary>
        Pending,

        /// <summary>It leads all the way there: whoever does not get on is held up by others, not by a wall.</summary>
        Whole,

        /// <summary>It ends before a wall, a barrier or a closed door.</summary>
        Short
    }

    /// <summary>For adapters that can tell whether an infected gets to a place on foot.</summary>
    public interface IWayAdapter
    {
        WayToGoal WayTo(ZombieState zombie, Vec3 place);
    }

    /// <summary>For adapters that know the walls around an infected.</summary>
    public interface IRoomAdapter
    {
        /// <summary>How far an infected gets on its way straight to <paramref name="place"/>, a step away.</summary>
        Vec3 Towards(ZombieState zombie, Vec3 place);
    }

    /// <summary>
    /// Bridges the pure AI to a physical world. The game implements it with raycasts and
    /// NavMeshAgents; tests use <see cref="DirectZombieAdapter"/>.
    /// </summary>
    public interface IZombieWorldAdapter
    {
        bool HasLineOfSight(ZombieState zombie, Vec3 target);
        ZombieNavStatus GetNavStatus(ZombieState zombie);
        void Apply(ZombieState zombie, ZombieArchetype archetype, ZombieDecision decision, float dt);
    }

    /// <summary>Straight-line movement with unobstructed sight. Used headless and in tests.</summary>
    public sealed class DirectZombieAdapter : IZombieWorldAdapter, IRoomAdapter
    {
        private readonly Dictionary<EntityId, Vec3> _destinations = new Dictionary<EntityId, Vec3>();

        /// <summary>Optional collision test: returns true if a body cannot stand at the position.</summary>
        public Func<Vec3, bool> IsBlocked { get; set; }

        public bool HasLineOfSight(ZombieState zombie, Vec3 target) => true;

        public Vec3 Towards(ZombieState zombie, Vec3 place) => IsBlocked != null && IsBlocked(place) ? zombie.Position : place;

        public ZombieNavStatus GetNavStatus(ZombieState zombie)
        {
            if (!_destinations.TryGetValue(zombie.Id, out Vec3 dest)) return new ZombieNavStatus { ReachedDestination = true };
            return new ZombieNavStatus { ReachedDestination = Vec3.DistanceXZ(zombie.Position, dest) < 0.8f };
        }

        public void Apply(ZombieState zombie, ZombieArchetype archetype, ZombieDecision decision, float dt)
        {
            Vec3 thrown = zombie.TakePush(ZombieSystem.PushSpeed * dt);
            if (!thrown.Equals(Vec3.Zero) && (IsBlocked == null || !IsBlocked(zombie.Position + thrown))) zombie.Position += thrown;
            if (decision.Move)
            {
                _destinations[zombie.Id] = decision.Destination;
                Vec3 delta = decision.Destination - zombie.Position;
                delta.Y = 0;
                float dist = delta.Magnitude;
                if (dist > 0.05f)
                {
                    float step = Math.Min(dist, decision.Speed * dt);
                    Vec3 next = zombie.Position + delta.Normalized * step;
                    if (IsBlocked == null || !IsBlocked(next)) zombie.Position = next;
                    zombie.Yaw = (float)(Math.Atan2(delta.X, delta.Z) * 180.0 / Math.PI);
                }
            }
            if (decision.FaceTarget)
            {
                Vec3 delta = decision.FacePosition - zombie.Position;
                zombie.Yaw = (float)(Math.Atan2(delta.X, delta.Z) * 180.0 / Math.PI);
            }
        }
    }

    /// <summary>Runs perception and decision making for every infected at a fixed rate (10 Hz).</summary>
    public sealed partial class ZombieSystem : ISimulationSystem
    {
        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly EventBus _bus;
        private readonly DeterministicRandom _rng;

        public ZombieSystem(WorldState world, ContentDatabase content, EventBus bus)
        {
            _world = world;
            _content = content;
            _bus = bus;
            _rng = world.ZombieRng;
        }

        public const float BreachReach = 2.4f;
        public const float StallSeconds = 2.5f;
        public const float StructureDamageMultiplier = 1.5f;

        private readonly Dictionary<EntityId, double> _breachWarnings = new Dictionary<EntityId, double>();

        public string Name => "Infected AI";

        /// <summary>Used to damage player structures that block the infected (set by the session).</summary>
        public ConstructionService Construction { get; set; }

        /// <summary>Weather multipliers on sight and hearing ranges (rain and storms hide the survivors); 1 when unset.</summary>
        public Func<float> SightFactor { get; set; }

        public Func<float> HearingFactor { get; set; }

        /// <summary>True when something the infected cannot see through (a device's smoke) lies between two points.</summary>
        public Func<Vec3, Vec3, bool> Obscured { get; set; }

        /// <summary>Metres lit by the survivor's carried light (0 when none is on): a lit survivor is seen at night as by day.</summary>
        public Func<float> PlayerLightRadius { get; set; }

        /// <summary>People the infected may hunt who are not entities of the world (null when there are none).</summary>
        public IPreySource Crowd { get; set; }

        /// <summary>People of the world who are not colonists and whom the infected may hunt now (null when there are none).</summary>
        public Func<IReadOnlyList<Colony.ColonistState>> Strangers { get; set; }

        public NoiseBoard Noise { get; } = new NoiseBoard();
        public IZombieWorldAdapter Adapter { get; set; } = new DirectZombieAdapter();

        /// <summary>Invoked when a zombie lands an attack on the player (damage already scaled by difficulty).</summary>
        public event Action<ZombieState, float> PlayerHit;

        /// <summary>Invoked when a zombie lands an attack on a colonist (colonist id, damage, where it stands).</summary>
        public event Action<EntityId, float, Vec3> ColonistHit;

        public int AliveCount
        {
            get
            {
                int n = 0;
                foreach (ZombieState z in _world.Zombies.Values)
                    if (!z.IsDead) n++;
                return n;
            }
        }

        public void Tick(double dt)
        {
            double now = _world.Clock.ElapsedSeconds;
            Noise.Expire(now);
            PlayerState player = _world.Player;
            bool alive = player != null && !player.Vitals.IsDead && !player.Activity.Flying;
            float daylight = _world.Clock.Daylight01;
            float sightFactor = SightFactor?.Invoke() ?? 1f;
            float hearingFactor = HearingFactor?.Invoke() ?? 1f;
            float playerDaylight = (PlayerLightRadius?.Invoke() ?? 0f) > 0f ? 1f : daylight;
            float sneak = alive && player.Activity.Crouching ? SneakSight?.Invoke() ?? 1f : 1f;
            bool newNoise = Noise.Made != _noisesHeard;
            _noisesHeard = Noise.Made;
            SortIds();
            CountBatterers();
            CountAtWindows();
            GiveTurns();
            GiveSearches();
            IReadOnlyList<Colony.ColonistState> strangers = _ids.Count > 0 ? Strangers?.Invoke() : null;
            foreach (EntityId id in _ids)
            {
                ZombieState z = _world.Zombies[id];
                if (z.IsDead)
                {
                    z.DeadTime += (float)dt;
                    if (z.DeadTime >= CorpseRules.SettleSeconds) _gone.Add(id);
                    continue;
                }
                z.Lag += (float)dt;
                if (!ThinksNow(z, player, newNoise, hearingFactor)) continue;
                // Whatever time went by since its last thought passes now.
                float fdt = z.Lag;
                z.Lag = 0f;
                ZombieArchetype a = _content.Archetype(z.Archetype);
                if (Climbs(z, fdt) || Fighting(z, a, player, alive, fdt) || Breathes(z, a, player, alive, fdt, now)) continue;
                var p = new ZombiePerception { TargetAlive = alive };
                EntityId colonistTarget = EntityId.None;
                if (player != null)
                {
                    p.TargetPosition = player.Position;
                    p.TargetDistance = Vec3.Distance(z.Position, player.Position);
                    // The line of sight is a ray through the world: only for whoever stands in the infected's view.
                    p.TargetVisible = alive && p.TargetDistance <= a.SightRange * 1.2f
                        && PerceptionRules.CanSee(z, a, player.Position, playerDaylight, player.Activity.Crouching, player.Activity.Sprinting, true, sightFactor * sneak)
                        && Adapter.HasLineOfSight(z, player.Position) && !(Obscured?.Invoke(z.Position, player.Position) ?? false);
                    p.TargetVisible = Notices(z, a, p.TargetVisible, p.TargetDistance, player, fdt);
                    Meet(z, a, player, alive, p.TargetDistance);
                }
                // Colonists are prey too: the nearest visible living one wins if closer than a visible player.
                foreach (Colony.ColonistState c in _world.Colonists.Values)
                    if (c.Recruited && c.Activity != Colony.ColonistActivity.Down && Prefers(z, a, c.Position, daylight, sightFactor, ref p)) colonistTarget = c.Id;
                for (int i = 0; strangers != null && i < strangers.Count; i++)
                    if (strangers[i].Activity != Colony.ColonistActivity.Down && Prefers(z, a, strangers[i].Position, daylight, sightFactor, ref p)) colonistTarget = strangers[i].Id;
                // People of the living city (street walkers) are not entities; whoever keeps them answers for them.
                int crowdTarget = -1;
                if (Crowd != null && Crowd.TryNearest(z.Position, a.SightRange * 1.2f, out int walker, out Vec3 walkerAt))
                {
                    if (Prefers(z, a, walkerAt, daylight, sightFactor, ref p))
                    {
                        colonistTarget = EntityId.None;
                        crowdTarget = walker;
                    }
                }
                // Once it is after someone, noises no longer matter to it.
                // On its way to a noise it is not turned round by blows at a barrier, its own among them.
                if (!Hunts(z) && Noise.TryHear(z.Position, a.HearingMultiplier * hearingFactor, out NoiseEvent heard, z.Mode == ZombieMode.Investigate ? BreachSource : null))
                {
                    p.HeardNoise = true;
                    p.NoisePosition = heard.Position;
                }
                ZombieNavStatus nav = Adapter.GetNavStatus(z);
                p.ReachedDestination = nav.ReachedDestination;
                p.PathFailed = nav.PathFailed;

                if (TryBreach(z, a, p, nav.Way, fdt, now)) continue;

                bool atSurvivor = !colonistTarget.IsValid && crowdTarget < 0;
                bool turn = HasTurn(z);
                p.NoRoom = atSurvivor && !turn && _room <= 0;
                bool hunted = Hunts(z);
                ZombieDecision d = ZombieBrain.Think(z, a, p, _rng, fdt);
                KeepOff(z, a, p, atSurvivor, ref d);
                // One that draws breath to scream does not call as well: the breath is all the warning there is.
                if (!hunted && p.TargetVisible && Hunts(z) && z.ScreamIn <= 0f) Moan(z, now);
                CrawlOn(z, a, d, fdt);
                // The arms go up now; the blow lands when the wind-up runs out (Fighting).
                if (d.Attack)
                {
                    StartBlow(z, a, colonistTarget, crowdTarget);
                    if (atSurvivor && !turn) _room--;
                }
                Adapter.Apply(z, a, d, fdt);
                TrackProgress(z, d, nav.Way, fdt);
                if (d.Attack && z.WindUp <= 0f) LandBlow(z, a, player, alive);
            }
            // Fallen and still: from now on they are bodies that lie there, not infected.
            foreach (EntityId id in _gone)
            {
                _world.AddCorpse(CorpseRules.Of(_world.Zombies[id], _world, _content.Archetype(_world.Zombies[id].Archetype).Crawls));
                _world.Zombies.Remove(id);
            }
            _gone.Clear();
        }

        /// <summary>Makes someone at a place its prey if it sees them there and nobody it sees is nearer.</summary>
        private bool Prefers(ZombieState z, ZombieArchetype a, Vec3 at, float daylight, float sightFactor, ref ZombiePerception p)
        {
            float distance = Vec3.Distance(z.Position, at);
            if (distance > a.SightRange * 1.2f || (p.TargetVisible && distance >= p.TargetDistance)) return false;
            if (!PerceptionRules.CanSee(z, a, at, daylight, false, false, true, sightFactor)) return false;
            if (!Adapter.HasLineOfSight(z, at) || (Obscured?.Invoke(z.Position, at) ?? false)) return false;
            p.TargetVisible = true;
            p.TargetAlive = true;
            p.TargetPosition = at;
            p.TargetDistance = distance;
            return true;
        }

        /// <summary>
        /// Infected that stop making progress toward their goal next to a player-built blocking
        /// structure start battering it until it breaks or the survivor comes within reach.
        /// </summary>
        private bool TryBreach(ZombieState z, ZombieArchetype a, ZombiePerception p, WayToGoal way, float dt, double now)
        {
            if (Construction == null) return false;
            if (p.TargetVisible && p.TargetAlive && p.TargetDistance <= a.AttackRange)
            {
                // Seen but not within its grasp: there is a window between them.
                bool pane = !CanReach(z, p.TargetPosition);
                if (!pane || (z.AtWindow.Length == 0 && !FindWindowBetween(z, p.TargetPosition)))
                {
                    z.BreachTarget = EntityId.None;
                    z.LeaveWindow();
                    return false;
                }
            }
            if (z.AtWindow.Length > 0) return WorkAtWindow(z, a, p, dt, now);
            if (!z.BreachTarget.IsValid)
            {
                if (z.StallTime < StallSeconds || way == WayToGoal.Pending || !MaySearch(z)) return false;
                // Nothing to break here, or no room at it: it looks again after another while.
                z.StallTime = 0f;
                // Held up by others and not by a wall, it leaves doors and barriers alone. The house whose door they fill has windows too.
                Structure blocker = way != WayToGoal.Whole ? BarrierTowards(z, GoalOf(z)) : null;
                // A window at its elbow comes before a door farther along the wall.
                if (FindWindow(z, blocker == null ? BreachReach : Vec3.DistanceXZ(blocker.Position, z.Position) - FootprintRadius(blocker))) return WorkAtWindow(z, a, p, dt, now);
                if (blocker == null || !JoinBatterers(blocker.Id)) return false;
                z.BreachTarget = blocker.Id;
                z.LastKnownTarget = GoalOf(z);
                z.LastGoalDistance = -1f;
            }
            if (!_world.Structures.TryGetValue(z.BreachTarget, out Structure target) || !StillInTheWay(target) || PreyIsOut(z, p, target))
            {
                z.BreachTarget = EntityId.None;
                return false;
            }
            if (GoesUpTo(target, z, a, dt)) return true;
            if (!z.BreachTarget.IsValid) return false;

            KeepArmsOut(target, z);
            z.AttackCooldown = Math.Max(0f, z.AttackCooldown - dt);
            var d = new ZombieDecision { FaceTarget = true, FacePosition = target.Position };
            if (z.AttackCooldown <= 0f)
            {
                if (WayRound(z))
                {
                    GiveUpBarrier(z);
                    return false;
                }
                d.Attack = d.Breaks = true;
                z.AttackCooldown = a.AttackCooldown;
                Noise.Emit(target.Position, 14f, now, BreachSource);
                BuildingDefinition def = _content.Building(target.DefId);
                // Of their own the survivor hears wherever they are, of somebody else's door only beside it.
                if ((target.PlayerBuilt || Nearby(target.Position)) && (!_breachWarnings.TryGetValue(target.Id, out double last) || now - last > 20.0))
                {
                    _breachWarnings[target.Id] = now;
                    string what = target.PlayerBuilt ? $"your {def?.Name ?? "structure"}" : Names.Article(def?.Name ?? "door") + " nearby";
                    _bus?.Publish(new Notification($"The infected are breaking through {what}!", Severity.Danger));
                }
                if (Construction.Damage(target, a.AttackDamage * StructureDamageMultiplier * _world.Settings.EnemyDamage, "the infected", z.Position))
                    z.BreachTarget = EntityId.None;
                // Barbed wire cuts whoever tears at it.
                if (def != null && def.Thorns > 0f && Damage(z.Id, def.Thorns, target.Position, new HitImpact { FromNobody = true }))
                {
                    z.BreachTarget = EntityId.None;
                    return true;
                }
            }
            Adapter.Apply(z, a, d, dt);
            return true;
        }

        private static void TrackProgress(ZombieState z, ZombieDecision d, WayToGoal way, float dt, float climb = 0f)
        {
            bool pursuing = d.Move && (z.Mode == ZombieMode.Chase || z.Mode == ZombieMode.Investigate);
            if (!pursuing)
            {
                z.StallTime = 0f;
                z.LastGoalDistance = -1f;
                return;
            }
            float dist = Vec3.DistanceXZ(z.Position, d.Destination) + climb;
            if (z.LastGoalDistance < 0f || dist < z.LastGoalDistance - 0.1f)
            {
                z.LastGoalDistance = dist;
                z.StallTime = 0f;
            }
            else if (dist > 1.5f || way == WayToGoal.Short)
            {
                // However near on the map: it may be just behind the door, or on the floor above.
                z.StallTime += dt;
            }
        }

        /// <summary>Nearest complete, player-built defensive structure that blocks movement within reach.</summary>
        public Structure NearestBlocker(Vec3 position, float reach)
        {
            Structure best = null;
            float bestD = float.MaxValue;
            foreach (Structure s in _world.StructuresNear(position, reach + 16f))
            {
                if (!s.IsComplete) continue;
                if (!HoldsUp(s, position)) continue;
                float d = Vec3.DistanceXZ(s.Position, position) - FootprintRadius(s);
                if (d <= reach && d < bestD)
                {
                    bestD = d;
                    best = s;
                }
            }
            return best;
        }

        /// <summary>True if a point lies inside the footprint of a complete blocking player structure.</summary>
        public bool IsInsideBlocker(Vec3 p, float margin)
        {
            foreach (Structure s in _world.StructuresNear(p, margin + 16f))
            {
                if (!s.IsComplete) continue;
                BuildingDefinition def = _content.Building(s.DefId);
                if (def == null || !def.BlocksMovement || def.Snap == SnapMode.Foundation || def.Snap == SnapMode.Roof) continue;
                if (def.IsDoor ? DoorRules.IsPassable(s, def) || Math.Abs(s.Position.Y - p.Y) > DoorRules.FloorReach : !s.PlayerBuilt) continue;
                double r = -s.Yaw * Math.PI / 180.0;
                float dx = p.X - s.Position.X, dz = p.Z - s.Position.Z;
                float lx = (float)(dx * Math.Cos(r) + dz * Math.Sin(r));
                float lz = (float)(-dx * Math.Sin(r) + dz * Math.Cos(r));
                if (Math.Abs(lx) <= def.SizeX * 0.5f + margin && Math.Abs(lz) <= def.SizeZ * 0.5f + margin) return true;
            }
            return false;
        }

        private float FootprintRadius(Structure s)
        {
            BuildingDefinition def = _content.Building(s.DefId);
            return def == null ? 0.5f : 0.5f * Math.Max(def.SizeX, def.SizeZ);
        }

        public ZombieState Spawn(Vec3 position, string archetype, DeterministicRandom rng)
        {
            ZombieArchetype a = _content.Archetype(archetype);
            var z = new ZombieState
            {
                Id = _world.Ids.Allocate(),
                Archetype = a.Id,
                Position = position,
                Home = position,
                Health = a.MaxHealth,
                Yaw = rng.Range(0f, 360f),
                Mode = ZombieMode.Idle,
                IdleTimer = rng.Range(0.5f, 4f),
                Ahead = a.Crawls ? CrawlAhead : 0f
            };
            z.Lag = FirstLag(z.Id);
            // Views of infected are kept by a scan of their own, so the world is not marked as changed for one more.
            _world.Zombies[z.Id] = z;
            _bus?.Publish(new ZombieSpawned(z.Id));
            return z;
        }

        /// <summary>Damages a zombie. Being hit reveals the attacker's position (see <see cref="HitImpact.FromNobody"/>). Returns true if it died.</summary>
        public bool Damage(EntityId id, float amount, Vec3 attackerPosition) => Damage(id, amount, attackerPosition, default);

        /// <summary>As above, with what the blow does besides the harm: throwing back, staggering, knocking down.</summary>
        public bool Damage(EntityId id, float amount, Vec3 attackerPosition, HitImpact impact)
        {
            if (!_world.Zombies.TryGetValue(id, out ZombieState z) || z.IsDead || amount <= 0f) return false;
            ZombieArchetype a = _content.Archetype(z.Archetype);
            float guard = Guard(z, a, impact);
            if (guard > 0f)
            {
                amount *= 1f - guard;
                impact.Force *= 1f - 0.5f * guard;
                impact.Glanced = true;
            }
            if (impact.Kind != HitKind.None) LoseBreath(z);
            z.Health -= amount;
            if (z.Health <= 0f)
            {
                z.Health = 0f;
                z.Mode = ZombieMode.Dead;
                z.ModeTime = 0f;
                // One that lies already stays where it lies.
                bool falls = z.Down <= 0f && !a.Crawls && !impact.RunOver;
                Fell(z, attackerPosition, impact);
                _world.Metrics.ZombiesKilled++;
                Announce(z, attackerPosition, amount, impact);
                EndFight(z);
                if (falls && OthersLie(z, a, out Vec3 beside)) z.Position = beside;
                _bus?.Publish(new ZombieKilled(z.Id, z.Position));
                Swell(z, a);
                return true;
            }
            if (!Cripple(z, a, impact)) Feel(z, attackerPosition, impact);
            Announce(z, attackerPosition, amount, impact);
            if (!impact.FromNobody) Notice(z, attackerPosition, impact);
            return false;
        }
    }
}
