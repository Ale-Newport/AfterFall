using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The real buildings of Kesselmouth around the survivor. A city block within
    /// <see cref="BuildRadius"/> is built from its plan (made on a worker): its outside in full and the
    /// floors around the survivor's floor with their walls, stairs and furniture (one floor per frame),
    /// while its merged stand-in is left out of the chunk's city mesh. As the survivor climbs, floors
    /// are built above and dropped below; their doors and furniture are seeded in the simulation as
    /// they come into range. Beyond <see cref="DropRadius"/> the stand-in comes back first, then the
    /// building goes. Tall buildings have a lift on every floor.
    /// </summary>
    public sealed class CityBuildingViews : MonoBehaviour
    {
        public const float BuildRadius = 45f, DropRadius = 75f;

        private sealed class Entry
        {
            public string Id;
            public long Chunk;
            public PropPlacement Block;

            /// <summary>Its place in <see cref="ChunkContent.Blocks"/>.</summary>
            public int Index;
            public Task<PlacedPlan> Planning;
            public PlacedPlan Placed;

            /// <summary>What the fall has done to the windows of its front, as its far view shows them; null without an outbreak.</summary>
            public List<DecorPiece> Traces;

            /// <summary>As of when; -1 for one that stood when the game was saved, whose windows may be from any time.</summary>
            public double TracedAt;

            /// <summary>Its street doors, and how they stood when the outside was last drawn.</summary>
            public readonly List<PlanFixture> Doors = new List<PlanFixture>();
            public int DoorsShown;
            public GameObject Root, Below, Above;
            public readonly Dictionary<int, GameObject> Floors = new Dictionary<int, GameObject>();
            public int From = -1, To = -2, WantFrom = -1, WantTo = -2;
            public bool Leaving;
            public int LeaveVersion;

            /// <summary>Built floors to make again: furniture on them was taken apart.</summary>
            public readonly HashSet<int> Refit = new HashSet<int>();

            /// <summary>The floor a lift ride is taking the survivor to (its floors are kept while it gets ready), or -1.</summary>
            public int Ride = -1;

            /// <summary>The floor being built (worked out on a worker, then made in slices, hidden until whole), or -1.</summary>
            public int Building = -1;
            public Task<PlanBuilder.FloorWork> Prep;
            public GameObject Pending;
            public int Slices;
            public bool Prepared;

            /// <summary>Its objects are all made; what is left are the windows that look different (how many have been seen to).</summary>
            public bool Made;
            public int WindowsShown;
            public float SlowestSlice;
        }

        /// <summary>Main-thread time per frame for making a floor's objects (ms).</summary>
        public const float SliceBudgetMs = 1.25f;

        private GameController _gc;
        private WorldLayout _layout;
        private Transform _root;
        private readonly Dictionary<string, Entry> _entries = new Dictionary<string, Entry>();
        private readonly HashSet<string> _near = new HashSet<string>();
        private readonly List<string> _gone = new List<string>();
        private float _scan;
        private bool _deferred;

        public int Count => _entries.Count;
        public int BuiltFloors
        {
            get
            {
                int n = 0;
                foreach (Entry e in _entries.Values) n += e.Floors.Count;
                return n;
            }
        }

        public void Initialize(GameController gc, WorldLayout layout, Transform root)
        {
            _gc = gc;
            _layout = layout;
            _root = root;
            if (gc.Chunks != null) gc.Chunks.Standing = StandingIn;
        }

        private void StandingIn(long chunk, List<int> blocks)
        {
            foreach (Entry e in _entries.Values)
                if (e.Chunk == chunk && e.Root != null && !e.Leaving) blocks.Add(e.Index);
        }

        // The stand-in goes, or comes back, in the same frame as the building.
        private void Stand(Entry e, bool real)
        {
            _gc.Chunks.Stand(e.Chunk, e.Index, real);
            Walked(e);
        }

        // Where one can walk changes with a building that comes or goes.
        private void Walked(Entry e)
        {
            float r = (e.Block.Size.X + e.Block.Size.Z) * .5f;
            _gc.MarkNavDirty(new Rect(e.Block.Position.X - r, e.Block.Position.Z - r, 2f * r, 2f * r));
        }

        /// <summary>The real building the survivor is in (or next to), if any.</summary>
        public PlacedPlan BuildingAt(Vector3 unityPosition, out int floor)
        {
            floor = -1;
            Vec3 p = unityPosition.ToSim();
            foreach (Entry e in _entries.Values)
            {
                if (e.Placed == null) continue;
                if (e.Placed.ToPlan(p, out float x, out float z, out int f))
                {
                    floor = f;
                    return e.Placed;
                }
            }
            return null;
        }

        /// <summary>
        /// The buildings near the survivor with the storeys that stand, for the light in their rooms. While a lift gets another
        /// storey ready the survivor still sees the old one.
        /// </summary>
        internal void Lit(List<RoomLighting.Candidate> near, float reach)
        {
            Vector3 me = _gc.Player.transform.position.ToWorld();
            Vec3 feet = _gc.Player.transform.position.ToSim();
            foreach (Entry e in _entries.Values)
            {
                if (e.Placed == null || e.Leaving || (e.Floors.Count == 0 && e.Building < 0)) continue;
                float distance = Distance(me, e.Block);
                if (distance > reach) continue;
                LitStoreys lit = e.Ride >= 0 && e.Placed.ToPlan(feet, out _, out _, out int standing)
                    ? LitStoreys.Riding(e.Placed.Plan.Floors, standing, e.Ride)
                    : new LitStoreys(e.WantFrom, Mathf.Min(e.WantTo, e.WantFrom + 2));
                near.Add(new RoomLighting.Candidate { Placed = e.Placed, Lit = lit, Distance = distance });
            }
        }

        private void Update()
        {
            if (_gc == null || !_gc.Running || _gc.Player == null) return;
            _scan -= Time.unscaledDeltaTime;
            if (_gc.DeferScenery(ref _deferred)) return;
            double started = Time.realtimeSinceStartupAsDouble;
            Vector3 me = _gc.Player.transform.position.ToWorld();

            if (_fallen.Count > 0) FallNext();

            // Many plans can finish together after an arrival. Integrate the closest one first.
            Entry ready = null;
            float nearest = DropRadius;
            foreach (Entry e in _entries.Values)
            {
                if (e.Leaving || e.Planning == null || !e.Planning.IsCompleted) continue;
                float distance = Distance(me, e.Block);
                if (distance >= nearest) continue;
                nearest = distance;
                ready = e;
            }
            if (ready != null)
            {
                ready.Placed = ready.Planning.Result;
                ready.Planning = null;
                Create(ready);
            }
            else
            {
                foreach (Entry e in _entries.Values)
                    if (e.Root != null && !e.Leaving && Step(e)) break;
            }

            // A finished floor and a block scan can otherwise consume two full slices.
            if (_scan <= 0f && (_scan <= -.05f ||
                _gc.StreamingThisFrameMs + (Time.realtimeSinceStartupAsDouble - started) * 1000 < SliceBudgetMs))
            {
                _scan = 0.25f;
                Scan(me);
            }
            _gc.RecordStreamingTime((float)((Time.realtimeSinceStartupAsDouble - started) * 1000));
        }

        /// <summary>Seconds between two looks for fronts that no longer stand.</summary>
        private const float SweepEvery = 4f;
        private float _nextSweep;

        private void Scan(Vector3 me)
        {
            // Blocks near the survivor, in the chunks around them.
            int cx = WorldLayout.ChunkOf(me.x), cz = WorldLayout.ChunkOf(me.z);
            var near = _near;
            near.Clear();
            bool everywhere = true;
            HashSet<string> standing = _gc.Session.World.StandingFronts;
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    ChunkContent c = _layout.GetChunk(x, z);
                    if (c == null)
                    {
                        everywhere = false;
                        continue;
                    }
                    for (int i = 0; i < c.Blocks.Count; i++)
                    {
                        PropPlacement b = c.Blocks[i];
                        // Conservative even at 45 degrees. Skip the inverse rotation for distant parcels.
                        float limit = DropRadius + (b.Size.X + b.Size.Z) * .5f;
                        if (Mathf.Abs(me.x - b.Position.X) > limit || Mathf.Abs(me.z - b.Position.Z) > limit) continue;
                        if (!BuildingPlans.IsCityBlock(b.Kind)) continue;
                        float d = Distance(me, b);
                        if (d > DropRadius) continue;
                        string id = BuildingPlans.CityBlockPlanId(b);
                        near.Add(id);
                        if (_entries.ContainsKey(id)) continue;
                        // One that stood when the game was saved stands again, as it would have without the save.
                        if (d < BuildRadius || (standing.Contains(id) && !_gc.Session.World.IsOwnHouse(id))) _entries[id] = Plan(id, c, i);
                    }
                }

            var gone = _gone;
            gone.Clear();
            foreach (Entry e in _entries.Values)
            {
                if (!near.Contains(e.Id) && !e.Leaving)
                {
                    // Out of range: bring the stand-in back, and with that the building goes. Where its windows are not those of
                    // the stand-in any more, that is drawn again first.
                    e.Leaving = true;
                    if (e.Root == null)
                    {
                        gone.Add(e.Id);
                        continue;
                    }
                    if (_gc.Chunks.StandInReady(e.Chunk, e.Id, e.Traces != null && e.Traces.Count > 0))
                    {
                        Stand(e, false);
                        gone.Add(e.Id);
                        continue;
                    }
                    e.LeaveVersion = _gc.Chunks.DetailVersion(e.Chunk);
                    _gc.Chunks.Rebuild(e.Chunk);
                    continue;
                }
                if (e.Leaving)
                {
                    int v = _gc.Chunks.DetailVersion(e.Chunk);
                    if (v >= 0 && v <= e.LeaveVersion) continue;
                    // The street drawn again brought its stand-in with it.
                    Walked(e);
                    gone.Add(e.Id);
                    continue;
                }
                if (e.Placed == null) continue;
                // Which floors to build: around the survivor's floor inside, the ground floor and the next from outside.
                Vec3 p = me.FromWorld().ToSim();
                int floor;
                bool inside = e.Placed.ToPlan(p, out _, out _, out floor);
                int n = e.Placed.Plan.Floors;
                if (e.Ride >= 0)
                {
                    e.WantFrom = Mathf.Clamp(e.Ride - 1, 0, n - 1);
                    e.WantTo = Mathf.Clamp(e.Ride + 1, 0, n - 1);
                }
                else if (inside)
                {
                    e.WantFrom = Mathf.Clamp(floor - 1, 0, n - 1);
                    e.WantTo = Mathf.Clamp(floor + 1, 0, n - 1);
                }
                else if (Distance(me, e.Block) < 22f)
                {
                    e.WantFrom = 0;
                    e.WantTo = Mathf.Min(1, n - 1);
                }
                else
                {
                    e.WantFrom = 0;
                    e.WantTo = -1; // just the outside
                    if (e.Root != null && e.Floors.Count == 0 && DoorsNow(e, null) != e.DoorsShown) Redraw(e, 0);
                }
            }
            foreach (string id in gone) Remove(id);

            // Fronts that no longer stand: of a loaded game, or a house that was home until now. The survivor's own are asked about
            // again every time, so not at every look around.
            if (!everywhere || Time.unscaledTime < _nextSweep) return;
            _nextSweep = Time.unscaledTime + SweepEvery;
            gone.Clear();
            foreach (string id in standing)
                if (!near.Contains(id) && !_entries.ContainsKey(id)) gone.Add(id);
            foreach (string id in gone) _gc.Session.FrontGone(id);
        }

        private Entry Plan(string id, ChunkContent c, int index)
        {
            PropPlacement block = c.Blocks[index];
            StreetDecor decor = _gc.Session.Outbreak != null ? _gc.Session.StreetDecor : null;
            double at = _gc.Chunks.TracedAt(c.Key);
            var e = new Entry { Id = id, Chunk = c.Key, Block = block, Index = index, TracedAt = _gc.Session.World.StandingFronts.Contains(id) ? -1 : at };
            e.Planning = _gc.PrepareScenery(() =>
            {
                if (decor != null) e.Traces = decor.WindowsOf(c, block, at);
                return BuildingPlans.PlaceCityBlock(block);
            });
            return e;
        }

        /// <summary>Distance from a point (world) to a block's footprint.</summary>
        private static float Distance(Vector3 me, PropPlacement b)
        {
            Vec3 local = WorldGenerator.Rotate(new Vec3(me.x - b.Position.X, 0f, me.z - b.Position.Z), -b.Yaw);
            float dx = Mathf.Max(0f, Mathf.Abs(local.X) - b.Size.X * 0.5f), dz = Mathf.Max(0f, Mathf.Abs(local.Z) - b.Size.Z * 0.5f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private void Create(Entry e)
        {
            if (e.Leaving || e.Placed == null) return;
            e.Root = new GameObject("Building " + e.Placed.Plan.Name);
            e.Root.transform.SetParent(_root, false);
            Vec3 o = e.Placed.Origin;
            e.Root.transform.localPosition = new Vector3(o.X, o.Y, o.Z); // world coordinates under the anchor
            e.Root.transform.localRotation = Quaternion.Euler(0f, e.Placed.Yaw, 0f);
            Shapes.SetLayerRecursive(e.Root, Layers.Prop);
            _gc.Session.City.Activate(e.Placed);
            _gc.Session.FrontStands(e.Placed, e.Traces);
            foreach (PlanFixture f in e.Placed.Plan.Fixtures)
                if (f.Z > 0f && FrontDoors.IsStreetDoor(f)) e.Doors.Add(f);
            e.WantFrom = 0;
            e.WantTo = -1;
            Part(e, PlanBuilder.ShellPart.Roof, 0, -1);
            Reshell(e);
            AlarmPanels.HangBells(e.Root.transform, e.Placed.Plan, _gc.Session);
            Stand(e, true);
        }

        /// <summary>The longest main-thread step of a floor build since <see cref="ResetTimings"/>, in ms, and what it spent (performance checks).</summary>
        public float SlowestFloorMs { get; private set; }

        public string SlowestFloor { get; private set; } = "";

        public void ResetTimings()
        {
            SlowestFloorMs = 0f;
            SlowestFloor = "";
        }

        /// <summary>
        /// Drops floors out of range, or builds the nearest missing one: its geometry and colliders are
        /// worked out on a worker, then made into objects <see cref="SliceBudgetMs"/> at a time, hidden until
        /// the floor is whole. Returns true if it did main-thread work.
        /// </summary>
        private bool Step(Entry e)
        {
            // A floor still being built that is no longer wanted is abandoned.
            if (e.Building >= 0 && e.Ride < 0 && (e.Building < e.WantFrom || e.Building > e.WantTo)) CancelBuild(e);
            // Drop floors out of range first (cheap). During a lift ride nothing is dropped: the survivor
            // still stands on the floor they are leaving.
            foreach (KeyValuePair<int, GameObject> kv in e.Floors)
                if (e.Ride < 0 && (kv.Key < e.WantFrom || kv.Key > e.WantTo))
                {
                    RetirePart(kv.Value);
                    e.Floors.Remove(kv.Key);
                    _gc.Sync?.ShowFittings(e.Id);
                    Reshell(e);
                    return true;
                }
            if (e.Building >= 0)
            {
                if (!e.Prep.IsCompleted) return false;
                if (e.Prep.IsFaulted)
                {
                    Debug.LogException(e.Prep.Exception);
                    CancelBuild(e);
                    return false;
                }
                PlanBuilder.FloorWork work = e.Prep.Result;
                // Activation, seeding and the facade replacement have a frame of their own.
                // Keep the old shell until all floor objects are ready to show together.
                if (e.Prepared) Finish(e, work);
                else
                {
                    var slice = System.Diagnostics.Stopwatch.StartNew();
                    float budget = _gc.SceneryUnderLoad && e.Ride < 0 ? SliceBudgetMs * .5f : SliceBudgetMs;
                    if (!e.Made) e.Made = PlanBuilder.Realize(e.Pending.transform, work, budget);
                    else
                    {
                        if (e.WindowsShown == 0) StreamedMeshes.TakeOwnership(e.Pending, work.Glass, work.Room);
                        e.Prepared = _gc.ShowWindows(work, ref e.WindowsShown, budget);
                    }
                    e.Slices++;
                    e.SlowestSlice = Mathf.Max(e.SlowestSlice, (float)slice.Elapsed.TotalMilliseconds);
                }
                return true;
            }
            // Then a floor that lost a piece of furniture: made again beside the old one, which goes when it is whole.
            if (e.Refit.Count > 0)
            {
                int again = -1;
                foreach (int f in e.Refit)
                    if (e.Floors.ContainsKey(f)) again = f;
                if (again < 0) e.Refit.Clear();
                else
                {
                    e.Refit.Remove(again);
                    StartFloor(e, again);
                    return false;
                }
            }
            // The floor in the middle of the range (the survivor's, or a lift's destination) first.
            int mid = e.Ride >= 0 ? e.Ride : (e.WantFrom + e.WantTo) / 2;
            for (int k = 0; k <= 2 * (e.WantTo - e.WantFrom + 1); k++)
            {
                int f = mid + (k % 2 == 0 ? k / 2 : -(k + 1) / 2);
                if (f < e.WantFrom || f > e.WantTo || e.Floors.ContainsKey(f)) continue;
                StartFloor(e, f);
                return false;
            }
            return false;
        }

        private void StartFloor(Entry e, int f)
        {
            BuildingPlan plan = e.Placed.Plan;
            e.Building = f;
            e.Prepared = e.Made = false;
            e.WindowsShown = 0;
            e.Slices = 0;
            e.SlowestSlice = 0f;
            e.Pending = new GameObject($"Floor {f}");
            e.Pending.SetActive(false);
            e.Pending.transform.SetParent(e.Root.transform, false);
            HashSet<int> gone = _gc.Session.World.RemovedIn(plan.Id);
            Dictionary<string, WindowState> windows = _gc.Session.World.WindowsIn(plan.Id);
            e.Prep = _gc.PrepareScenery(() => PlanBuilder.PrepareFloor(plan, f, gone, windows));
        }

        /// <summary>A window of a storey that is not built was changed: the part of the outside that shows it is drawn again.</summary>
        internal void RedrawOutside(string planId, int floor)
        {
            if (!_entries.TryGetValue(planId, out Entry e) || e.Root == null || e.Floors.ContainsKey(floor)) return;
            Redraw(e, floor);
            // Its far view may be on the way with the window as it was.
            if (e.Leaving) _gc.Chunks.Rebuild(e.Chunk);
        }

        private void Redraw(Entry e, int floor)
        {
            ref GameObject part = ref e.Above;
            if (floor < e.From) part = ref e.Below;
            RetirePart(part);
            part = null;
            Reshell(e);
        }

        // The standing buildings whose windows have yet to follow the fall.
        private readonly Queue<string> _fallen = new Queue<string>();
        private bool _fallMoved;

        /// <summary>
        /// The outbreak began, or was <paramref name="moved"/> to another day (creative mode): the windows of the fronts that stand
        /// are those of that day, one building a frame. The survivor's own stay as they are.
        /// </summary>
        internal void FallAgain(bool moved)
        {
            _fallMoved = moved || (_fallMoved && _fallen.Count > 0);
            _fallen.Clear();
            var again = new List<string>();
            foreach (Entry e in _entries.Values)
            {
                if (e.Leaving) continue;
                // Its windows are being looked up for the day before.
                if (e.Root == null && (_fallMoved || !_gc.Session.World.StandingFronts.Contains(e.Id))) again.Add(e.Id);
                else _fallen.Enqueue(e.Id);
            }
            foreach (string id in again) Remove(id);
        }

        private void FallNext()
        {
            Entry e = null;
            while (_fallen.Count > 0 && (e == null || e.Leaving || e.Root == null)) _entries.TryGetValue(_fallen.Dequeue(), out e);
            GameSession session = _gc.Session;
            if (e == null || e.Leaving || e.Root == null || (!_fallMoved && session.World.StandingFronts.Contains(e.Id))) return;
            if (session.World.IsOwnHouse(e.Id))
            {
                session.FrontStands(e.Placed, null);
                return;
            }
            ChunkContent c = _layout.GetChunk(WorldLayout.ChunkOf(e.Block.Position.X), WorldLayout.ChunkOf(e.Block.Position.Z));
            if (c == null) return;
            session.FrontGone(e.Id);
            e.TracedAt = session.Now;
            session.FrontStands(e.Placed, session.StreetDecor.WindowsOf(c, e.Block, e.TracedAt));
            RoomLighting.FloorChanged(e.Id, 0);
            if (e.Floors.ContainsKey(0)) e.Refit.Add(0);
            // One that is being made is looked over when it is whole (Finish).
            else if (e.Building != 0) Redraw(e, 0);
        }

        /// <summary>A window of a building was changed: its storey is made again without it (<see cref="WindowPane"/>).</summary>
        internal void RefitFloor(string planId, int floor)
        {
            foreach (Entry e in _entries.Values)
            {
                if (e.Placed == null || e.Placed.Plan.Id != planId) continue;
                // One that is being made already may have been worked out before the change: Finish looks.
                if (e.Building != floor) e.Refit.Add(floor);
                return;
            }
        }

        /// <summary>A piece of a building's furniture was taken apart: its floor is made again without it.</summary>
        public void Refit(string planId, int ordinal)
        {
            foreach (Entry e in _entries.Values)
            {
                if (e.Placed == null || e.Placed.Plan.Id != planId || ordinal < 0 || ordinal >= e.Placed.Plan.Decor.Count) continue;
                e.Refit.Add(e.Placed.Plan.Decor[ordinal].Floor);
                return;
            }
        }

        /// <summary>A floor made whole: lifts, layer, shown; its fittings seeded, the shell redrawn around it, the NavMesh told.</summary>
        private void Finish(Entry e, PlanBuilder.FloorWork work)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            BuildingPlan plan = e.Placed.Plan;
            int f = e.Building;
            GameObject go = e.Pending;
            AddLifts(go.transform, e, f);
            Shapes.SetLayerRecursive(go, Layers.Prop);
            bool again = e.Floors.TryGetValue(f, out GameObject old);
            if (again) RetirePart(old);
            go.SetActive(true);
            if (!again) PlanBuilder.Arrive(go);
            e.Floors[f] = go;
            _gc.Sync?.ShowFittings(e.Id);
            if (_gc.ShowWindows(work)) e.Refit.Add(f);
            e.Building = -1;
            e.Pending = null;
            e.Prep = null;
            float show = (float)sw.Elapsed.TotalMilliseconds;
            int seeded = _gc.Session.City.SeedFloors(e.Placed, f, f);
            float seed = (float)sw.Elapsed.TotalMilliseconds - show;
            Reshell(e);
            float finish = (float)sw.Elapsed.TotalMilliseconds;
            float worst = Mathf.Max(e.SlowestSlice, finish);
            if (worst > SlowestFloorMs)
            {
                SlowestFloorMs = worst;
                SlowestFloor = $"{plan.Name} floor {f}: worked out in {work.PrepareMs:0.0} ms on a worker, made in {e.Slices} slices ({work.RealizeMs:0.0} ms, the longest {e.SlowestSlice:0.0}), " +
                               $"then shown {show:0.0} ms, {seeded} fittings {seed:0.0} ms, shell {finish - show - seed:0.0} ms";
            }
            Vec3 o = e.Placed.Origin;
            float r = Mathf.Max(plan.Width, plan.Depth);
            _gc.MarkNavDirty(new Rect(o.X - r, o.Z - r, 2f * r, 2f * r));
        }

        private static void CancelBuild(Entry e)
        {
            if (e.Pending != null) DestroyBuilt(e.Pending);
            e.Pending = null;
            e.Prep = null;
            e.Building = -1;
        }

        // Destroy runs after the update. A lift arrival or a physics query in this frame
        // must not hit the old shell's solid cap inside the newly occupied floor.
        internal static void RetirePart(GameObject part)
        {
            if (part == null) return;
            part.SetActive(false);
            Destroy(part);
        }

        /// <summary>
        /// The outside around the built floors (always a run of consecutive floors): only the part that
        /// changed is redrawn, the facade below when the lowest floor changed, above when the highest did.
        /// </summary>
        private void Reshell(Entry e)
        {
            int from = int.MaxValue, to = int.MinValue;
            foreach (int f in e.Floors.Keys)
            {
                from = Mathf.Min(from, f);
                to = Mathf.Max(to, f);
            }
            if (e.Floors.Count == 0)
            {
                from = 0;
                to = -1;
            }
            if (from != e.From || e.Below == null)
            {
                RetirePart(e.Below);
                e.Below = Part(e, PlanBuilder.ShellPart.Below, from, to);
                e.From = from;
            }
            if (to != e.To || e.Above == null)
            {
                RetirePart(e.Above);
                e.Above = Part(e, PlanBuilder.ShellPart.Above, from, to);
                e.To = to;
            }
        }

        private GameObject Part(Entry e, PlanBuilder.ShellPart part, int from, int to)
        {
            var go = new GameObject("Shell " + part);
            go.transform.SetParent(e.Root.transform, false);
            Dictionary<string, WindowState> windows = null;
            List<PlanBuilder.ShellDoor> doors = null;
            if (part != PlanBuilder.ShellPart.Roof)
            {
                windows = _gc.Session.World.WindowsIn(e.Id);
                doors = new List<PlanBuilder.ShellDoor>();
                e.DoorsShown = DoorsNow(e, doors);
            }
            PlanBuilder.BuildShellPart(go.transform, e.Placed.Plan, part, from, to, windows, doors, e.Placed.Block == null ? null : e.Placed.Block.GardenAt);
            StreamedMeshes.TakeOwnership(go);
            Shapes.SetLayerRecursive(go, Layers.Prop);
            return go;
        }

        // How the street doors stand, as one number to compare; and what the outside has to show of them.
        private int DoorsNow(Entry e, List<PlanBuilder.ShellDoor> into)
        {
            int all = 0;
            foreach (PlanFixture f in e.Doors)
            {
                Structure s = _gc.Session.World.StructureAtKey(f.Key);
                BuildingDefinition def = s != null ? _gc.Session.Content.Building(s.DefId) : null;
                bool open = def != null && DoorRules.IsPassable(s, def);
                int planks = PlankRules.Count(s);
                all = all * 11 + planks * 2 + (open ? 1 : 0);
                if (into == null) continue;
                Vec3 at = e.Placed.ToWorld(f.X, f.Z, 0);
                into.Add(new PlanBuilder.ShellDoor { X = f.X, Open = open, Planks = planks, Leaf = StructureVisuals.VariantAt(new Vector3(at.X, at.Y, at.Z)) });
            }
            return all;
        }

        private void AddLifts(Transform floor, Entry e, int f)
        {
            BuildingPlan plan = e.Placed.Plan;
            if (!plan.Lift) return;
            foreach (PlanDecor d in plan.Decor)
            {
                if (d.Floor != f || d.Kind != "lift") continue;
                var go = new GameObject("Lift");
                go.transform.SetParent(floor, false);
                go.transform.localPosition = new Vector3(d.X, plan.FloorY(f) + 1.1f, d.Z);
                go.transform.localRotation = Quaternion.Euler(0f, d.Yaw, 0f);
                var box = go.AddComponent<BoxCollider>();
                box.size = new Vector3(1.5f, 2.2f, 0.5f);
                box.center = new Vector3(0f, 0f, 0.25f);
                box.isTrigger = true;
                go.layer = Layers.Interactable;
                LiftPanel panel = go.AddComponent<LiftPanel>();
                panel.Views = this;
                panel.BuildingId = e.Id;
                panel.Floor = f;
            }
        }

        private void OnDestroy()
        {
            // Unity skips OnDestroy for objects which have never been active.
            foreach (var entry in _entries.Values)
                if (entry.Pending != null) CancelBuild(entry);
        }

        private static void DestroyBuilt(GameObject go)
        {
            foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>(true)) Destroy(mf.sharedMesh);
            Destroy(go);
        }

        private void Remove(string id)
        {
            if (!_entries.TryGetValue(id, out Entry e)) return;
            if (e.Pending != null) CancelBuild(e);
            if (e.Root != null) Destroy(e.Root);
            if (e.Placed != null) _gc.Session.City.Deactivate(e.Placed.Plan.Id);
            _gc.Session.FrontGone(id);
            // Its far view was drawn with the windows as they stood. If the fall has got further meanwhile it is drawn once more.
            OutbreakTimeline fall = _gc.Session.Outbreak;
            if (e.Root != null && fall != null && (e.TracedAt < 0 || fall.StageAt(e.Block.Position, e.TracedAt) != fall.StageAt(e.Block.Position, _gc.Chunks.TracedAt(e.Chunk)))) _gc.Chunks.Rebuild(e.Chunk);
            _entries.Remove(id);
            _gc.Sync?.ShowFittings(id);
        }

        /// <summary>Whether a storey of a building is built, so what stands on it can be seen (<see cref="WorldSync.ShowFittings"/>).</summary>
        internal bool Stands(string id, int floor) => _entries.TryGetValue(id, out Entry e) && e.Placed != null && e.Floors.ContainsKey(floor);

        /// <summary>Whether the building around a place (if there is one) has the floor at that height built.</summary>
        public bool StandsAt(Vec3 place) => Built(place, 0.5f);

        /// <summary>Whether a place lies in a building on a storey that is not built: there is nothing there to be seen, and no wall to ask for.</summary>
        internal bool Hides(Vec3 place) => !Built(place, 0f);

        private bool Built(Vec3 place, float round)
        {
            var at = new Vector3(place.X, place.Y, place.Z);
            int cx = WorldLayout.ChunkOf(place.X), cz = WorldLayout.ChunkOf(place.Z);
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++)
                {
                    ChunkContent c = _layout.GetChunk(x, z);
                    if (c == null) continue;
                    foreach (PropPlacement b in c.Blocks)
                    {
                        if (!BuildingPlans.IsCityBlock(b.Kind) || Distance(at, b) > round) continue;
                        if (!_entries.TryGetValue(BuildingPlans.CityBlockPlanId(b), out Entry e) || e.Placed == null || e.Root == null) return false;
                        if (e.Placed.ToPlan(place, out _, out _, out int floor) && !e.Floors.ContainsKey(floor)) return false;
                    }
                }
            return true;
        }

        /// <summary>The floors and name of a building by id, for the lift window.</summary>
        public PlacedPlan Building(string id) => _entries.TryGetValue(id, out Entry e) ? e.Placed : null;

        /// <summary>
        /// Takes the lift: the survivor steps out on <paramref name="floor"/> in front of the lift
        /// doors, once that floor is built (its neighbours follow).
        /// </summary>
        public void TakeLift(string id, int floor)
        {
            if (!_entries.TryGetValue(id, out Entry e) || e.Placed == null) return;
            BuildingPlan plan = e.Placed.Plan;
            floor = Mathf.Clamp(floor, 0, plan.Floors - 1);
            StartCoroutine(Ride(e, floor));
        }

        private System.Collections.IEnumerator Ride(Entry e, int floor)
        {
            BuildingPlan plan = e.Placed.Plan;
            e.Ride = floor;
            e.WantFrom = Mathf.Max(0, floor - 1);
            e.WantTo = Mathf.Min(plan.Floors - 1, floor + 1);
            RoomLighting.Look(_gc);
            float until = Time.realtimeSinceStartup + 10f;
            while (!e.Floors.ContainsKey(floor) && Time.realtimeSinceStartup < until && e.Root != null)
            {
                Step(e);
                yield return null;
            }
            PlanDecor lift = plan.Decor.Find(d => d.Floor == floor && d.Kind == "lift");
            if (lift == null || !e.Floors.ContainsKey(floor))
            {
                e.Ride = -1;
                _gc.Toast("The elevator doors will not open. Try again.", Afterfall.Domain.Events.Severity.Warning);
                yield break;
            }
            // The doors stay shut until the storey has its light too: worked out on another thread, it can take longer than the walls.
            until = Time.realtimeSinceStartup + 2f;
            while (!RoomLighting.Ready(e.Placed, floor) && Time.realtimeSinceStartup < until && e.Root != null) yield return null;
            if (e.Root == null) yield break;
            // A step out of the doors, facing away from them.
            Vec3 at = e.Placed.ToWorld(lift.X + 0.9f, lift.Z, floor);
            Vector3 target = new Vector3(at.X, at.Y + 0.05f, at.Z).FromWorld();
            Physics.SyncTransforms();
            _gc.Player.Teleport(target);
            _gc.Session.ReportPlayerTransform(target.ToSim(), _gc.Session.Player.Yaw, new PlayerActivity());
            // The eye comes along at once: on a flight through the storeys between, which have no light, it would open and shut.
            _gc.CameraRig.Settle();
            RoomLighting.Arrive(_gc);
            _gc.Audio?.Play2D("click", 0.6f);
            _gc.Toast($"{plan.Name}: floor {AddressWords.Floor(floor)}.", Afterfall.Domain.Events.Severity.Info);
            // From here the survivor's own floor decides what is built.
            yield return null;
            e.Ride = -1;
        }
    }

    /// <summary>A lift's call panel: opens the floor list.</summary>
    public sealed class LiftPanel : MonoBehaviour, IInteractable
    {
        public CityBuildingViews Views;
        public string BuildingId;
        public int Floor;

        public string Prompt(GameController gc) => $"[E] Take the elevator (you are on floor {AddressWords.Floor(Floor)})";

        public void Interact(GameController gc)
        {
            PlacedPlan building = Views.Building(BuildingId);
            if (building != null) gc.Ui.OpenWindow(new UI.LiftWindow(gc.Ui, gc, Views, BuildingId, building, Floor));
        }

        public bool HoldToInteract => false;
        public void InteractHeld(GameController gc, float dt) { }
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => transform.position;
    }
}
