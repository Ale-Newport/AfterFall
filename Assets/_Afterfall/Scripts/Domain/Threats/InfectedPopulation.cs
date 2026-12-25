using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Threats
{
    /// <summary>
    /// Every infected in the world. Each square of land holds a number of them, from the seed and what stands there; those near
    /// the survivor step out as bodies, never in sight, and fold back into the land when the survivor has gone. Whoever is
    /// killed is gone, so a street that has been cleared stays clear until others wander in.
    /// </summary>
    public sealed partial class InfectedPopulation : ISimulationSystem
    {
        /// <summary>Squares within this distance of the survivor bring out bodies (far enough past <see cref="DrawnDistance"/> for a drive).</summary>
        public const float BodyRange = 190f;

        /// <summary>No body is drawn beyond this distance, so one may appear there whatever the camera faces.</summary>
        public const float DrawnDistance = 160f;

        /// <summary>Bodies with nothing on their mind go back into the land beyond this distance.</summary>
        public const float FoldDistance = 220f;

        /// <summary>Beyond this distance every body goes back (the survivor travelled away at once).</summary>
        public const float LostDistance = 280f;

        /// <summary>Bodies at once unless the graphics quality says otherwise.</summary>
        public const int DefaultCap = 60;

        /// <summary>By day this part of a street's infected is out; the rest keep inside until night or until something wakes them.</summary>
        private const float DayActivity = 0.55f;

        /// <summary>No idle body goes back into the land nearer than this, not even out of sight.</summary>
        private const float NearestFold = 70f;

        private const float WakingHeat = 220f;
        private const int PerTick = 4, PerSquare = 2, SpotTries = 5;
        private const float SteepestSpot = 32f, WallRoom = 0.7f;

        /// <summary>Every hour this part of the difference between two neighbouring squares walks over.</summary>
        private const float DriftPerHour = 0.0025f;

        private const int MostDriftHours = 72;

        private readonly WorldState _world;
        private readonly EventBus _bus;
        private readonly ZombieSystem _zombies;
        private readonly ThreatDirector _threats;
        private readonly PopulationState _state;
        private readonly BuildingFootprints _buildings;

        private readonly Dictionary<long, int> _bodies = new Dictionary<long, int>();
        private readonly Dictionary<int, int> _members = new Dictionary<int, int>();
        private readonly List<ZombieState> _folding = new List<ZombieState>();
        private readonly List<Square> _squares = new List<Square>();
        private readonly List<long> _keys = new List<long>();
        private int _living, _streetCap;

        private struct Square
        {
            public long Key;
            public float Distance;
            public int Missing;
        }

        private static readonly Comparison<Square> NearestFirst = (a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance) : a.Key.CompareTo(b.Key);

        public InfectedPopulation(WorldState world, EventBus bus, ZombieSystem zombies, ThreatDirector threats, BuildingFootprints buildings)
        {
            _world = world;
            _bus = bus;
            _zombies = zombies;
            _threats = threats;
            _buildings = buildings;
            _state = world.Population;
            Land = new InfectedLand(world);
            _zombies.Noise.Emitted += OnNoise;
        }

        public string Name => "Infected population";

        /// <summary>How many infected each square holds by itself.</summary>
        public InfectedLand Land { get; }

        /// <summary>Most bodies at once (set from the graphics quality).</summary>
        public int ActiveCap { get; set; } = DefaultCap;

        /// <summary>How far a place has fallen, 0 to 1 (null: everywhere, wholly).</summary>
        public Func<Vec3, float> Intensity { get; set; }

        public void Tick(double dt)
        {
            if (_world.Player == null || _world.Layout == null || !_threats.SpawningEnabled) return;
            double now = _world.Clock.ElapsedSeconds;
            Adopt();
            CountBodies();
            FoldFar();
            MoveGroups(now);
            PlanHordes(now);
            _streetCap = ActiveCap - Coming();
            Shed();
            BringOut(now);
            Drift();
        }

        // ------------------------------------------------------------------ the numbers

        /// <summary>
        /// How much of its full strength a place has: the world's density, how far it has fallen, and a gentle start to every
        /// game that does not begin weeks after the fall. The two grow with time, so the numbers only ever rise by themselves.
        /// </summary>
        public float ShareAt(Vec3 at)
        {
            float fallen = Intensity?.Invoke(at) ?? 1f;
            double hours = _world.Clock.GameHours;
            // Where the fever is older than the game, the first days are long over.
            if (_world.Outbreak.Started) hours = Math.Max(hours, (_world.Clock.ElapsedSeconds - _world.Outbreak.StartedAt) / _world.Clock.SecondsPerGameHour);
            return _world.Settings.EnemyDensity * Math.Max(0f, Math.Min(fallen, FirstDays(hours)));
        }

        /// <summary>A fifth of the infected are about at first, all of them after two and a half days.</summary>
        public static float FirstDays(double gameHours) => (float)Math.Max(0.2, Math.Min(1.0, 0.2 + 0.8 * (gameHours - 12.0) / 48.0));

        /// <summary>Infected in a square that are not bodies in the world now.</summary>
        public int Hidden(long key)
        {
            int change = _state.Cells.TryGetValue(key, out InfectedCell cell) ? cell.Change : 0;
            return Math.Max(0, Land.Holds(key, ShareAt(InfectedLand.Centre(key))) + change);
        }

        /// <summary>Infected in a square, bodies included.</summary>
        public int Total(long key)
        {
            int bodies = 0;
            foreach (ZombieState z in _world.Zombies.Values)
                if (!z.IsDead && InfectedLand.KeyOf(z.Position) == key) bodies++;
            return Hidden(key) + bodies;
        }

        /// <summary>Empties every square within a distance, as if all of them had been killed, and disbands the groups there (creative tools).</summary>
        public void EmptyAround(Vec3 centre, float range)
        {
            Adopt();
            _state.Groups.RemoveAll(g => Vec3.DistanceXZ(g.Position, centre) < range);
            for (int z = InfectedLand.Of(centre.Z - range); z <= InfectedLand.Of(centre.Z + range); z++)
                for (int x = InfectedLand.Of(centre.X - range); x <= InfectedLand.Of(centre.X + range); x++)
                {
                    long key = InfectedLand.Key(x, z);
                    if (Vec3.DistanceXZ(InfectedLand.Centre(key), centre) > range) continue;
                    _state.Cells.TryGetValue(key, out InfectedCell cell);
                    Change(key, -Land.Holds(key, _world.Settings.EnemyDensity) - cell.Change);
                }
        }

        private void Change(long key, int by)
        {
            if (by == 0) return;
            _state.Cells.TryGetValue(key, out InfectedCell cell);
            cell.Change += by;
            cell.SeenHour = (float)_world.Clock.GameHours;
            if (cell.Change == 0) _state.Cells.Remove(key);
            else _state.Cells[key] = cell;
        }

        private void CountBodies()
        {
            _bodies.Clear();
            _members.Clear();
            _living = 0;
            foreach (ZombieState z in _world.Zombies.Values)
            {
                if (z.IsDead) continue;
                _living++;
                Count(z, 1);
            }
        }

        private void Count(ZombieState z, int by)
        {
            long key = InfectedLand.KeyOf(z.Position);
            _bodies.TryGetValue(key, out int n);
            _bodies[key] = n + by;
            if (z.Group == 0) return;
            _members.TryGetValue(z.Group, out int m);
            _members[z.Group] = m + by;
        }

        /// <summary>
        /// The bodies a new game or an older save starts with come out of the squares they stand in (out of what those will hold
        /// once the first days are over, so nobody is counted twice later).
        /// </summary>
        private void Adopt()
        {
            if (_state.Adopted) return;
            _state.Adopted = true;
            CountBodies();
            foreach (KeyValuePair<long, int> here in _bodies)
                Change(here.Key, -Math.Min(here.Value, Land.Holds(here.Key, _world.Settings.EnemyDensity)));
        }

        // ------------------------------------------------------------------ back into the land

        private void FoldFar()
        {
            Vec3 player = _world.Player.Position;
            _folding.Clear();
            foreach (ZombieState z in _world.Zombies.Values)
            {
                // The one the survivor became keeps what they carried, so it stays somebody.
                if (z.IsDead || _world.CarriesBelongings(z.Id)) continue;
                float d = Vec3.DistanceXZ(z.Position, player);
                if (d > LostDistance || (d > FoldDistance && (z.Group != 0 || Idles(z)))) _folding.Add(z);
            }
            foreach (ZombieState z in _folding) Fold(z);
        }

        private static bool Idles(ZombieState z) => z.Mode == ZombieMode.Idle || z.Mode == ZombieMode.Wander;

        private void Fold(ZombieState z)
        {
            _world.Zombies.Remove(z.Id);
            _living--;
            Count(z, -1);
            InfectedGroup group = GroupOf(z.Group);
            if (group != null && Vec3.DistanceXZ(group.Position, z.Position) < 160f)
            {
                group.Count++;
                return;
            }
            long key = InfectedLand.KeyOf(z.Position);
            if (!Land.Habitable(key)) key = InfectedLand.KeyOf(z.Home);
            if (Land.Habitable(key)) Change(key, 1);
        }

        /// <summary>Folds back the farthest idle body nobody can see, for one that is wanted much nearer.</summary>
        private bool MakeRoom(float wantedAt)
        {
            Vec3 player = _world.Player.Position;
            ZombieState far = null;
            float best = Math.Max(NearestFold, wantedAt + 40f);
            foreach (ZombieState z in _world.Zombies.Values)
            {
                if (z.IsDead || z.Group != 0 || !Idles(z) || _world.CarriesBelongings(z.Id)) continue;
                float d = Vec3.DistanceXZ(z.Position, player);
                if (d < best || (d == best && (far == null || z.Id.Value > far.Id.Value))) continue;
                if (d < DrawnDistance && _threats.IsInView(z.Position)) continue;
                best = d;
                far = z;
            }
            if (far == null) return false;
            Fold(far);
            return true;
        }

        /// <summary>
        /// Bodies kept free for a group on its way: whoever has been announced must also be able to arrive, however crowded the
        /// streets are.
        /// </summary>
        private int Coming()
        {
            int n = 0;
            foreach (InfectedGroup g in _state.Groups)
                if (g.Count > 0 && (g.Kind == InfectedGroupKind.Raid || (g.Warned && Vec3.DistanceXZ(g.Position, _world.Player.Position) <= BodyRange + 10f))) n += g.Count;
            return Math.Min(n, ActiveCap / 3);
        }

        /// <summary>Sends idle bodies back until there is room for those who are coming (also after the graphics quality was lowered).</summary>
        private void Shed()
        {
            for (int i = 0; i < PerTick && _living > _streetCap; i++)
                if (!MakeRoom(0f)) return;
        }

        // ------------------------------------------------------------------ out of the land

        private void BringOut(double now)
        {
            int left = PerTick - BringOutGroups(now);
            Vec3 player = _world.Player.Position;
            float hour = (float)_world.Clock.GameHours;
            float activity = _world.Clock.IsNight ? 1f : Math.Min(1f, DayActivity + _world.Threat.Heat / WakingHeat);
            int wanted = 0;
            _squares.Clear();
            int x0 = InfectedLand.Of(player.X - BodyRange), x1 = InfectedLand.Of(player.X + BodyRange);
            int z0 = InfectedLand.Of(player.Z - BodyRange), z1 = InfectedLand.Of(player.Z + BodyRange);
            for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float near = Reach(player, x, z, out float farthest);
                    if (near > BodyRange) continue;
                    long key = InfectedLand.Key(x, z);
                    if (_state.Cells.TryGetValue(key, out InfectedCell cell) && cell.SeenHour != hour)
                    {
                        cell.SeenHour = hour;
                        _state.Cells[key] = cell;
                    }
                    int hidden = Hidden(key);
                    _bodies.TryGetValue(key, out int bodies);
                    int want = (int)Math.Floor((hidden + bodies) * activity + 0.5f);
                    wanted += want;
                    int missing = Math.Min(hidden, want - bodies);
                    if (missing > 0 && farthest > ThreatDirector.MinSpawnDistance) _squares.Add(new Square { Key = key, Distance = near, Missing = missing });
                }
            _threats.TargetPopulation = Math.Min(ActiveCap, wanted);
            _squares.Sort(NearestFirst);
            foreach (Square s in _squares)
            {
                if (left <= 0) break;
                for (int i = Math.Min(s.Missing, PerSquare); i > 0 && left > 0; i--)
                {
                    if (_living >= _streetCap && !MakeRoom(s.Distance)) return;
                    if (!TrySpot(s.Key, out Vec3 at)) break;
                    Change(s.Key, -1);
                    StepOut(at, now, ThreatDirector.RunnerShare(_world.Clock.IsNight));
                    left--;
                }
            }
        }

        /// <summary>Distance from a point to the nearest point of a square, and to its farthest corner.</summary>
        private static float Reach(Vec3 p, int x, int z, out float farthest)
        {
            float ax = x * InfectedLand.Size - p.X, bx = ax + InfectedLand.Size, az = z * InfectedLand.Size - p.Z, bz = az + InfectedLand.Size;
            float fx = Math.Max(Math.Abs(ax), Math.Abs(bx)), fz = Math.Max(Math.Abs(az), Math.Abs(bz));
            farthest = (float)Math.Sqrt(fx * fx + fz * fz);
            float nx = Math.Max(0f, Math.Max(ax, -bx)), nz = Math.Max(0f, Math.Max(az, -bz));
            return (float)Math.Sqrt(nx * nx + nz * nz);
        }

        private ZombieState StepOut(Vec3 at, double now, float runners, bool marching = false)
        {
            ZombieState z = _zombies.Spawn(at, _threats.PickArchetype(runners, _state.Rng), _state.Rng);
            string kind = InfectedKinds.Choose(_world, z.Id, at, marching);
            if (kind.Length > 0) _zombies.Become(z, kind);
            _world.Threat.SpawnedTotal++;
            _world.Threat.LastSpawnAt = now;
            _living++;
            Count(z, 1);
            return z;
        }

        private bool TrySpot(long key, out Vec3 at)
        {
            DeterministicRandom rng = _state.Rng;
            List<Vec3> marked = Land.Marked(key);
            if (marked != null && marked.Count > 0)
            {
                int start = rng.Range(0, marked.Count);
                for (int i = 0; i < marked.Count; i++)
                {
                    Vec3 p = marked[(start + i) % marked.Count];
                    if (InfectedLand.KeyOf(p) != key || !IsFair(p)) continue;
                    at = _world.Layout.Ground(p.X + rng.Range(-3f, 3f), p.Z + rng.Range(-3f, 3f));
                    // Two who start from the same mark do not stand in each other.
                    if (!IsOpen(at) || !IsFair(at)) at = p;
                    return true;
                }
            }
            InfectedLand.FromKey(key, out int cx, out int cz);
            for (int i = 0; i < SpotTries; i++)
            {
                float x = (cx + rng.NextFloat()) * InfectedLand.Size, z = (cz + rng.NextFloat()) * InfectedLand.Size;
                if (TryStand(x, z, out at)) return true;
            }
            at = default;
            return false;
        }

        private bool TryStand(float x, float z, out Vec3 at)
        {
            at = default;
            WorldLayout l = _world.Layout;
            if (!l.IsInsideMap(x, z, 4f)) return false;
            // Ground nobody has walked near yet is not made for this.
            if (l.IsChunked && !l.HasChunk(WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z))) return false;
            float d = Vec3.DistanceXZ(new Vec3(x, 0f, z), _world.Player.Position);
            if (d > BodyRange + 10f) return false;
            Vec3 p = l.Ground(x, z);
            if (!IsOpen(p) || !IsFair(p)) return false;
            at = p;
            return true;
        }

        /// <summary>Whether someone can stand at a point of the ground: dry, not too steep, and outside every building.</summary>
        public bool IsOpen(Vec3 p)
        {
            WorldLayout l = _world.Layout;
            if (l.IsWater(p.X, p.Z) || (l.IsChunked && p.Y < l.SeaLevel + 0.3f)) return false;
            return l.Height.SlopeDegrees(p.X, p.Z) <= SteepestSpot && _buildings.At(l, p, WallRoom) == BuildingFootprints.Outside;
        }

        /// <summary>Whether an infected may appear at a point: not beside the survivor, not near a base and not in sight.</summary>
        public bool IsFair(Vec3 p)
        {
            float d = Vec3.Distance(p, _world.Player.Position);
            if (d < ThreatDirector.MinSpawnDistance || _world.Layout.IsWater(p.X, p.Z)) return false;
            if (_threats.NearBase(p, ThreatDirector.BaseExclusionRadius)) return false;
            return d > DrawnDistance || !_threats.IsInView(p);
        }

        // ------------------------------------------------------------------ time passes

        private void Drift()
        {
            int hour = (int)Math.Floor(_world.Clock.GameHours);
            if (_state.DriftedHours < 0) _state.DriftedHours = hour;
            int steps = Math.Min(MostDriftHours, hour - _state.DriftedHours);
            for (int i = steps; i > 0; i--) DriftHour(hour - i + 1);
            _state.DriftedHours = hour;
        }

        private int Deviation(long key)
        {
            _bodies.TryGetValue(key, out int bodies);
            return bodies + (_state.Cells.TryGetValue(key, out InfectedCell cell) ? cell.Change : 0);
        }

        /// <summary>
        /// One hour of wandering: where a square has fewer than the land holds by itself and its neighbour more, now and then one
        /// walks over. With <see cref="InfectedReturn"/> on, newcomers also reach places nobody has visited for days.
        /// </summary>
        private void DriftHour(int hour)
        {
            _keys.Clear();
            _keys.AddRange(_state.Cells.Keys);
            _keys.Sort();
            DeterministicRandom rng = _state.Rng;
            Returning(_world.Settings.InfectedRespawn, out float afterDays, out float perDay);
            foreach (long key in _keys)
            {
                int here = Deviation(key);
                if (perDay > 0f && here < 0 && _state.Cells.TryGetValue(key, out InfectedCell cell) && hour - cell.SeenHour >= afterDays * 24f)
                {
                    int back = Math.Min(-here, (int)Math.Floor(-here * perDay / 24f + rng.NextFloat()));
                    if (back > 0 && !_threats.NearBase(InfectedLand.Centre(key), HomeDistance))
                    {
                        float seen = cell.SeenHour;
                        Change(key, back);
                        // Coming back is not a visit.
                        if (_state.Cells.TryGetValue(key, out cell))
                        {
                            cell.SeenHour = seen;
                            _state.Cells[key] = cell;
                        }
                    }
                }
                InfectedLand.FromKey(key, out int x, out int z);
                Trade(key, InfectedLand.Key(x + 1, z), rng, false);
                Trade(key, InfectedLand.Key(x, z + 1), rng, false);
                Trade(key, InfectedLand.Key(x - 1, z), rng, true);
                Trade(key, InfectedLand.Key(x, z - 1), rng, true);
            }
        }

        /// <summary>No one drifts into a square within this distance of a finished structure of the survivor's.</summary>
        private const float HomeDistance = 60f + InfectedLand.Size * 0.5f;

        private void Trade(long key, long next, DeterministicRandom rng, bool onlyUntouched)
        {
            // Each pair is worked out once: from its lower square when both have changed.
            if (onlyUntouched && _state.Cells.ContainsKey(next)) return;
            int difference = Deviation(next) - Deviation(key);
            if (difference == 0 || !rng.Chance(Math.Abs(difference) * DriftPerHour)) return;
            long from = difference > 0 ? next : key, to = difference > 0 ? key : next;
            if (Hidden(from) == 0 || !Land.Habitable(to) || _threats.NearBase(InfectedLand.Centre(to), HomeDistance)) return;
            float seen = _state.Cells.TryGetValue(to, out InfectedCell cell) ? cell.SeenHour : (float)_world.Clock.GameHours;
            Change(from, -1);
            Change(to, 1);
            if (!_state.Cells.TryGetValue(to, out cell)) return;
            cell.SeenHour = seen;
            _state.Cells[to] = cell;
        }

        /// <summary>Days without the survivor before anyone returns, and the part of the missing that comes each day after that.</summary>
        public static void Returning(InfectedReturn setting, out float afterDays, out float perDay)
        {
            afterDays = setting == InfectedReturn.Normal ? 2f : 6f;
            perDay = setting == InfectedReturn.Normal ? 0.25f : setting == InfectedReturn.Slow ? 0.05f : 0f;
        }
    }
}
