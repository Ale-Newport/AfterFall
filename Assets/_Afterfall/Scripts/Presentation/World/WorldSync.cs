using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Keeps GameObjects in sync with the authoritative world state. Views are created,
    /// rebuilt or destroyed when <see cref="WorldState.Version"/> changes; domain state is
    /// never derived from GameObjects (except physical positions reported back).
    /// </summary>
    public sealed partial class WorldSync : MonoBehaviour
    {
        /// <summary>
        /// In a large world resource nodes (trees, rocks, plants) only have views within this range
        /// of the survivor; they are distance-culled at 260 m anyway. The small valley builds them all.
        /// </summary>
        public const float NodeViewRadius = 300f;
        private const float NodeKeepMargin = 40f, NodeRescanStep = 24f;
        private bool _streamNodes;
        private Vector3 _nodeFocus;
        private float _nodeScan;

        private GameController _gc;
        private Transform _nodesRoot, _structuresRoot, _dropsRoot, _zombiesRoot;
        private readonly Dictionary<EntityId, ResourceNodeView> _nodes = new Dictionary<EntityId, ResourceNodeView>();
        private readonly Dictionary<EntityId, StructureView> _structures = new Dictionary<EntityId, StructureView>();
        private readonly Dictionary<EntityId, DropView> _drops = new Dictionary<EntityId, DropView>();
        private readonly Dictionary<EntityId, ZombieView> _zombies = new Dictionary<EntityId, ZombieView>();
        private readonly Dictionary<EntityId, ColonistView> _colonists = new Dictionary<EntityId, ColonistView>();
        private Transform _colonistsRoot;
        private readonly Dictionary<EntityId, VehicleView> _vehicles = new Dictionary<EntityId, VehicleView>();
        private Transform _vehiclesRoot;
        private readonly Dictionary<EntityId, AnimalView> _animals = new Dictionary<EntityId, AnimalView>();
        private Transform _animalsRoot;
        private int _version = -1;
        private float _zombieScan;

        public IReadOnlyDictionary<EntityId, StructureView> Structures => _structures;
        public IReadOnlyDictionary<EntityId, ZombieView> Zombies => _zombies;
        public IReadOnlyDictionary<EntityId, ColonistView> Colonists => _colonists;
        public ColonistView ColonistViewOf(EntityId id) => _colonists.TryGetValue(id, out ColonistView v) ? v : null;

        public void Initialize(GameController gc)
        {
            _gc = gc;
            _nodesRoot = Root("Resources");
            _structuresRoot = Root("Structures");
            _dropsRoot = Root("Drops");
            _zombiesRoot = Root("Infected");
            _corpsesRoot = Root("Bodies");
            _colonistsRoot = Root("Survivors");
            _vehiclesRoot = Root("Vehicles");
            _animalsRoot = Root("Livestock");
            _streamNodes = gc.Session.World.Layout.Size > 600f;
            _nodeFocus = NodeFocus();
            ReadyModels();
            Reconcile(true);
        }

        // What stands in the houses and streets of the world is modelled behind the loading screen (vehicles and wrecks: VehicleKit.Ready).
        // Each of these models takes a few milliseconds the first time, and a street has several nobody has seen yet.
        private void ReadyModels()
        {
            foreach (BuildingDefinition def in _gc.Session.Content.Buildings.Values)
                if (def.Category == BuildingCategory.WorldProp) StructureVisuals.Ready(def);
        }

        private Transform Root(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        public ZombieView ZombieViewOf(EntityId id) => _zombies.TryGetValue(id, out ZombieView v) ? v : null;
        public VehicleView VehicleViewOf(EntityId id) => _vehicles.TryGetValue(id, out VehicleView v) ? v : null;
        public AnimalView AnimalViewOf(EntityId id) => _animals.TryGetValue(id, out AnimalView v) ? v : null;
        public IReadOnlyDictionary<EntityId, AnimalView> Animals => _animals;
        public IEnumerable<VehicleView> Vehicles => _vehicles.Values;
        public ResourceNodeView NodeViewOf(EntityId id) => _nodes.TryGetValue(id, out ResourceNodeView v) ? v : null;
        public DropView DropViewOf(EntityId id) => _drops.TryGetValue(id, out DropView v) ? v : null;
        public StructureView StructureViewOf(EntityId id) => _structures.TryGetValue(id, out StructureView v) ? v : null;

        private void LateUpdate()
        {
            if (_gc == null || _gc.Session == null) return;
            if (BodiesAway)
            {
                LateUpdateAsleep();
                return;
            }
            // Before anything takes the bodies of the fallen away: theirs are copied as they lie.
            SyncCorpses();
            if (_gc.Session.World.Version != _version) Reconcile();

            float dt = Time.deltaTime;
            Vector3 observer = _gc.CameraRig != null && _gc.CameraRig.Camera != null ? _gc.CameraRig.Camera.transform.position : _nodeFocus;
            foreach (KeyValuePair<EntityId, StructureView> kv in _structures)
                if (_gc.Session.World.Structures.TryGetValue(kv.Key, out Structure s))
                {
                    kv.Value.RefreshVisualState(s, dt, observer, s.Crop != null ? _gc.Session.Farming.PlanOf(s).Form : null);
                    kv.Value.RefreshPadlock(s, _gc.Session.Content.Items);
                    kv.Value.RefreshPlanks(s);
                    kv.Value.RefreshDevice(s, _gc.Session.Content, dt);
                    kv.Value.RefreshFurniture(s, _gc.Session.Content);
                    kv.Value.RefreshAnimalSupply(s, _gc.Session.Content);
                }
            WatchFittings(observer, dt);

            if (_streamNodes)
            {
                // A place the survivor wakes up in is built behind the loading screen, while time stands still.
                _nodeScan -= Mathf.Max(dt, Time.unscaledDeltaTime);
                if (_nodeScan <= 0f)
                {
                    _nodeScan = 0.5f;
                    Vector3 f = NodeFocus();
                    float dx = f.x - _nodeFocus.x, dz = f.z - _nodeFocus.z;
                    if (dx * dx + dz * dz > NodeRescanStep * NodeRescanStep)
                    {
                        _nodeFocus = f;
                        StreamNodes();
                    }
                }
            }

            _zombieScan -= dt;
            if (_zombieScan <= 0f)
            {
                _zombieScan = 0.5f;
                SyncZombieViews();
                SyncAnimalViews();
            }
            else GiveBodies();
        }

        public int NodeViewCount => _nodes.Count;

        /// <summary>The floating origin moved (the views moved with the world anchor): re-place NavMesh agents on the moved NavMesh.</summary>
        public void OnWorldShifted()
        {
            foreach (ZombieView z in _zombies.Values)
                if (z != null) z.Shifted();
            foreach (ColonistView c in _colonists.Values)
                if (c != null) c.Shifted();
            foreach (AnimalView a in _animals.Values)
                if (a != null) a.Shifted();
            foreach (VehicleView v in _vehicles.Values)
                if (v != null) v.Shifted();
        }

        /// <summary>The survivor in world coordinates (node positions are world positions).</summary>
        private Vector3 NodeFocus()
        {
            Vec3 p = _gc.Session.World.Player.Position;
            return new Vector3(p.X, p.Y, p.Z);
        }

        /// <summary>In a large world, views of the world's structures and parked vehicles exist only this near the survivor.</summary>
        public const float StructureViewRadius = 350f, VehicleViewRadius = 700f, SurvivorViewRadius = 400f;

        private bool InRange(Vec3 p, float radius)
        {
            if (!_streamNodes || !_gc.Session.World.Layout.IsChunked) return true;
            Vec3 f = _gc.Session.World.Player != null ? _gc.Session.World.Player.Position : p;
            float dx = p.X - f.X, dz = p.Z - f.Z;
            return dx * dx + dz * dz <= radius * radius;
        }

        private bool InNodeRange(Vec3 p, float extra)
        {
            if (!_streamNodes) return true;
            float dx = p.X - _nodeFocus.x, dz = p.Z - _nodeFocus.z, r = NodeViewRadius + extra;
            return dx * dx + dz * dz <= r * r;
        }

        /// <summary>Builds node views that came into range and drops those well out of it.</summary>
        private void StreamNodes()
        {
            WorldState w = _gc.Session.World;
            var drop = new List<EntityId>();
            foreach (KeyValuePair<EntityId, ResourceNodeView> kv in _nodes)
                if (!w.ResourceNodes.TryGetValue(kv.Key, out ResourceNodeState n) || !InNodeRange(n.Position, NodeKeepMargin)) drop.Add(kv.Key);
            foreach (EntityId id in drop)
            {
                if (_nodes[id] != null) Destroy(_nodes[id].gameObject);
                _nodes.Remove(id);
            }
            foreach (ResourceNodeState n in w.ResourceNodes.Values)
                if (!_nodes.ContainsKey(n.Id) && InNodeRange(n.Position, 0f)) CreateNodeView(n);

            // The world's structures and parked vehicles follow the same rule (with their own ranges).
            var far = new List<EntityId>();
            foreach (KeyValuePair<EntityId, StructureView> kv in _structures)
                if (w.Structures.TryGetValue(kv.Key, out Structure s) && !s.PlayerBuilt && !InRange(s.Position, StructureViewRadius + 50f)) far.Add(kv.Key);
            foreach (EntityId id in far)
            {
                if (_structures[id] != null) Destroy(_structures[id].gameObject);
                _structures.Remove(id);
            }
            foreach (Structure s in w.Structures.Values)
                if (!_structures.TryGetValue(s.Id, out StructureView view))
                {
                    if (s.PlayerBuilt || InRange(s.Position, StructureViewRadius)) CreateStructureView(s);
                }
                else if (!view.Settled && InRange(s.Position, StructureViewRadius)) Settle(s, view);
            foreach (KeyValuePair<EntityId, DropView> kv in _drops)
                if (kv.Value != null && !kv.Value.Settled && w.Drops.TryGetValue(kv.Key, out WorldDrop lies) && InRange(lies.Position, StructureViewRadius)) kv.Value.Settle(w.Layout, lies.Position);
            far.Clear();
            foreach (KeyValuePair<EntityId, VehicleView> kv in _vehicles)
                if (kv.Value != null && !kv.Value.Driven && w.Vehicles.TryGetValue(kv.Key, out var v) && (w.Player == null || w.Player.VehicleId != kv.Key) && !InRange(v.Position, VehicleViewRadius + 100f)) far.Add(kv.Key);
            foreach (EntityId id in far)
            {
                Destroy(_vehicles[id].gameObject);
                _vehicles.Remove(id);
            }
            // Survivors waiting to be found, the same way (colonists always have a view).
            far.Clear();
            foreach (KeyValuePair<EntityId, ColonistView> kv in _colonists)
                if (kv.Value != null && w.Colonists.TryGetValue(kv.Key, out var sv) && !sv.Recruited && !InRange(sv.Position, SurvivorViewRadius + 50f)) far.Add(kv.Key);
            foreach (EntityId id in far)
            {
                Destroy(_colonists[id].gameObject);
                _colonists.Remove(id);
            }
            foreach (Afterfall.Domain.Colony.ColonistState c in w.Colonists.Values)
                if (!_colonists.ContainsKey(c.Id) && (c.Recruited || InRange(c.Position, SurvivorViewRadius))) _colonists[c.Id] = ColonistView.Create(_colonistsRoot, c, _gc);
            foreach (Afterfall.Domain.Vehicles.VehicleState v in w.Vehicles.Values)
            {
                if (_vehicles.ContainsKey(v.Id) || !InRange(v.Position, VehicleViewRadius)) continue;
                Afterfall.Domain.Vehicles.VehicleDefinition def = _gc.Session.Content.Vehicle(v.DefId);
                if (def != null) _vehicles[v.Id] = VehicleView.Create(_gc, v, def, _vehiclesRoot);
            }
        }

        private void CreateNodeView(ResourceNodeState n)
        {
            ResourceNodeDefinition def = _gc.Session.Content.Node(n.DefId);
            if (def == null) return;
            var go = new GameObject($"{n.DefId}{n.Id}");
            go.transform.SetParent(_nodesRoot, false);
            go.transform.SetPositionAndRotation(n.Position.ToUnity(), Quaternion.Euler(0, n.Yaw, 0));
            go.transform.localScale = Vector3.one * n.Scale;
            NodeVisuals.Build(go.transform, def, n, _gc.Woods != null, _gc.Session.World.Layout);
            Shapes.SetLayerRecursive(go, Layers.Resource);
            var v = go.AddComponent<ResourceNodeView>();
            v.Id = n.Id;
            v.Def = def;
            v.BuiltDepleted = n.Depleted;
            _nodes[n.Id] = v;
        }

        /// <param name="everyone">Gives all infected near the survivor their bodies at once: for a world that was just built.</param>
        public void Reconcile(bool everyone = false)
        {
            WorldState w = _gc.Session.World;
            _version = w.Version;

            // Resource nodes
            RemoveMissing(_nodes, w.ResourceNodes);
            foreach (ResourceNodeState n in w.ResourceNodes.Values)
            {
                if (_nodes.TryGetValue(n.Id, out ResourceNodeView view))
                {
                    if (view.BuiltDepleted == n.Depleted) continue;
                    Destroy(view.gameObject);
                    _nodes.Remove(n.Id);
                }
                if (InNodeRange(n.Position, 0f)) CreateNodeView(n);
            }

            // Structures (in a large world, the world's own ones only near the survivor)
            RemoveMissing(_structures, w.Structures);
            foreach (Structure s in w.Structures.Values)
            {
                if (_structures.TryGetValue(s.Id, out StructureView view))
                {
                    if (view.BuiltComplete == s.IsComplete) continue;
                    Destroy(view.gameObject);
                    _structures.Remove(s.Id);
                }
                if (!s.PlayerBuilt && !InRange(s.Position, StructureViewRadius)) continue;
                CreateStructureView(s);
            }

            // Drops
            RemoveMissing(_drops, w.Drops);
            foreach (WorldDrop d in w.Drops.Values)
            {
                if (_drops.ContainsKey(d.Id)) continue;
                var go = new GameObject($"Drop{d.Id}");
                go.transform.SetParent(_dropsRoot, false);
                go.transform.position = d.Position.ToUnity();
                NodeVisuals.BuildDrop(go.transform, d.IsBelongings);
                Shapes.SetLayerRecursive(go, Layers.Interactable);
                Transform beacon = go.transform.Find("Beacon");
                if (beacon != null) beacon.gameObject.layer = 0; // Default: not distance-culled, visible from the strategic view
                DropView view = go.AddComponent<DropView>();
                view.Id = d.Id;
                view.Shine(_gc, beacon != null ? beacon.gameObject : null);
                if (InRange(d.Position, StructureViewRadius)) view.Settle(w.Layout, d.Position);
                _drops[d.Id] = view;
            }

            // Survivors and colonists
            RemoveMissing(_colonists, w.Colonists);
            foreach (ColonistState c in w.Colonists.Values)
                if (!_colonists.ContainsKey(c.Id) && (c.Recruited || InRange(c.Position, SurvivorViewRadius))) _colonists[c.Id] = ColonistView.Create(_colonistsRoot, c, _gc);

            // Vehicles: new ones get a body; one moved by a command (not by its own physics) is placed there.
            RemoveMissing(_vehicles, w.Vehicles);
            foreach (Afterfall.Domain.Vehicles.VehicleState v in w.Vehicles.Values)
            {
                Afterfall.Domain.Vehicles.VehicleDefinition def = _gc.Session.Content.Vehicle(v.DefId);
                if (def == null) continue;
                if (_vehicles.TryGetValue(v.Id, out VehicleView view))
                {
                    if (!view.Driven && (view.transform.position - v.Position.ToUnity()).sqrMagnitude > 1f) view.Place(v.Position, v.Yaw);
                    continue;
                }
                if (w.Player == null || w.Player.VehicleId != v.Id)
                    if (!InRange(v.Position, VehicleViewRadius)) continue;
                _vehicles[v.Id] = VehicleView.Create(_gc, v, def, _vehiclesRoot);
            }

            // Those that lie there feel out the floor under them, so it is built, and known to the physics, before they are.
            if (everyone) Physics.SyncTransforms();
            SyncZombieViews(everyone);
            SyncAnimalViews();
            if (everyone) SyncCorpses(true);
        }

        /// <summary>Livestock has a body within this distance of the survivor (and always the one on the lead).</summary>
        public const float AnimalViewRadius = 180f;

        private void SyncAnimalViews()
        {
            if (BodiesAway) return;
            WorldState w = _gc.Session.World;
            Vector3 player = w.Player.Position.ToUnity();
            List<EntityId> remove = null;
            foreach (KeyValuePair<EntityId, AnimalView> kv in _animals)
            {
                if (w.Animals.TryGetValue(kv.Key, out Afterfall.Domain.Animals.AnimalState a) && (a.Led || Vector3.Distance(a.Position.ToUnity(), player) <= AnimalViewRadius + 20f)) continue;
                (remove ??= new List<EntityId>()).Add(kv.Key);
            }
            if (remove != null)
                foreach (EntityId id in remove)
                {
                    if (_animals[id] != null) Destroy(_animals[id].gameObject);
                    _animals.Remove(id);
                }
            foreach (Afterfall.Domain.Animals.AnimalState a in w.Animals.Values)
            {
                if (_animals.ContainsKey(a.Id)) continue;
                if (!a.Led && Vector3.Distance(a.Position.ToUnity(), player) > AnimalViewRadius) continue;
                _animals[a.Id] = AnimalView.Create(_animalsRoot, a, _gc);
            }
        }

        private void CreateStructureView(Structure s)
        {
            BuildingDefinition def = _gc.Session.Content.Building(s.DefId);
            if (def == null) return;
            var go = new GameObject($"{s.DefId}{s.Id}");
            go.transform.SetParent(_structuresRoot, false);
            go.transform.SetPositionAndRotation(s.Position.ToUnity(), Quaternion.Euler(0, s.Yaw, 0));
            StructureVisuals.Build(go.transform, def, s.IsComplete ? null : MaterialLibrary.Ghost(StructureVisuals.BlueprintTint), s.IsComplete);
            Shapes.SetLayerRecursive(go, Layers.Structure);
            var view = go.AddComponent<StructureView>();
            view.Game = _gc;
            view.Id = s.Id;
            view.Def = def;
            view.BuiltComplete = s.IsComplete;
            view.CacheParts();
            // Tiny seeded storage is behind walls for most of its 350 m lifetime. Only
            // cull its renderers. Keep the inventory, collision and navigation unchanged.
            if (!s.PlayerBuilt && s.DefId.StartsWith("loot_", System.StringComparison.Ordinal))
            {
                var lod = go.AddComponent<LODGroup>();
                lod.SetLODs(new[] { new LOD(.016f, go.GetComponentsInChildren<Renderer>()) });
                lod.RecalculateBounds();
            }
            if (s.IsComplete && def.BlocksMovement && def.Category != BuildingCategory.WorldProp) AddObstacles(go, def);
            _structures[s.Id] = view;
            AddFitting(s, view);
            if (InRange(s.Position, StructureViewRadius)) Settle(s, view);
        }

        /// <summary>
        /// Lets a finished or planned piece stand on the ground as it lies there. Far away in a large world it waits until somebody
        /// comes near (<see cref="StreamNodes"/>): the ground there is not worked out yet.
        /// </summary>
        private void Settle(Structure s, StructureView view)
        {
            view.Settled = true;
            WorldState w = _gc.Session.World;
            GroundPose pose = GroundFit.Of(w, _gc.Session.Content, s);
            Vector3 at = s.Position.ToUnity();
            GroundPoses.Stand(view.transform, at, s.Yaw, pose);
            view.KeepUpright();
            FurnitureStats piece = FurnitureRules.StatsOf(_gc.Session.Content, s);
            GroundStance stance = GroundFit.StanceOf(view.Def, piece);
            if (!Art.EarthPad.Needed(stance, pose)) return;
            GroundFit.Footprint(view.Def, piece, out float width, out float depth);
            EarthUnder.Create(view.transform, s.IsComplete ? null : MaterialLibrary.Ghost(StructureVisuals.BlueprintTint), Layers.Structure)
                .Shape(stance, pose, width, depth, at, s.Yaw, w.Layout.HeightAt);
        }

        /// <summary>Parts lower than this are stepped onto (foundations); parts starting higher are overhead (lintels, roofs).</summary>
        private const float StepHeight = 0.6f, HeadHeight = 1.9f;

        /// <summary>
        /// Carves the NavMesh with one obstacle per solid box part that blocks a walking person.
        /// A single footprint box sealed doorway openings and turned foundations into holes.
        /// </summary>
        private static void AddObstacles(GameObject go, BuildingDefinition def)
        {
            Transform root = go.transform;
            bool any = false;
            foreach (BoxCollider box in go.GetComponentsInChildren<BoxCollider>())
            {
                if (box.isTrigger || box.GetComponent<UnityEngine.AI.NavMeshObstacle>() != null) continue;
                float centerY = root.InverseTransformPoint(box.transform.TransformPoint(box.center)).y;
                float halfY = 0.5f * box.size.y * Mathf.Abs(box.transform.lossyScale.y / root.lossyScale.y);
                if (centerY + halfY < StepHeight || centerY - halfY > HeadHeight) continue;
                var obstacle = box.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                obstacle.carving = true;
                obstacle.carveOnlyStationary = true;
                obstacle.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                obstacle.center = box.center;
                obstacle.size = box.size;
                any = true;
            }
            if (any || def.SizeY < StepHeight) return;
            var whole = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
            whole.carving = true;
            whole.carveOnlyStationary = true;
            whole.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
            whole.center = new Vector3(0, def.SizeY * 0.5f, 0);
            whole.size = new Vector3(def.SizeX, Mathf.Max(0.5f, def.SizeY), def.SizeZ);
        }

        private static void RemoveMissing<TView, TState>(Dictionary<EntityId, TView> views, Dictionary<EntityId, TState> states) where TView : Component
        {
            List<EntityId> gone = null;
            foreach (EntityId id in views.Keys)
                if (!states.ContainsKey(id)) (gone ?? (gone = new List<EntityId>())).Add(id);
            if (gone == null) return;
            foreach (EntityId id in gone)
            {
                if (views[id] != null) Destroy(views[id].gameObject);
                views.Remove(id);
            }
        }
    }
}
