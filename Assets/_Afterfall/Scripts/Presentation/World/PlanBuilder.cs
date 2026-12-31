using System;
using System.Collections.Generic;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Builds a multi-storey building from its <see cref="BuildingPlan"/>: brick exterior walls with
    /// plaster inside, window glazing, interior partitions with door openings, a concrete slab per
    /// floor with holes where the stairs rise, walkable stair flights (stepped visuals over an
    /// invisible ramp the NavMesh and the character controller use), guard rails, a flat roof with a
    /// parapet, floor finishes per room and the furniture decoration. Doors, containers and
    /// furniture with a use are structures placed from the same plan, so walls and doorways agree.
    /// </summary>
    internal static partial class PlanBuilder
    {
        private const float Bevel = 0.01f;

        private static M Mat(Surface s, Color c, float? smooth = null, float? metal = null) => new M(s, c, smooth, metal);

        private static M Brick => Mat(Surface.Brick, new Color(0.6f, 0.36f, 0.28f));
        private static M Plaster => Mat(Surface.Plaster, new Color(0.8f, 0.77f, 0.7f));
        private static M Concrete => Mat(Surface.Concrete, new Color(0.56f, 0.55f, 0.52f));
        private static M Tiles => Mat(PropSurfaces.FloorTiles, new Color(0.74f, 0.72f, 0.67f), 0.35f);
        private static M Planks => Mat(Surface.Planks, new Color(0.56f, 0.41f, 0.27f));
        private static M Ceiling => Mat(PropSurfaces.CeilingTiles, new Color(0.84f, 0.82f, 0.77f));
        private static M Glass => Mat(Surface.Glass, new Color(0.17f, 0.21f, 0.23f), 0.9f);

        private static M Steel => Mat(Surface.Metal, new Color(0.5f, 0.52f, 0.52f), 0.35f, 0.65f);
        private static M Trim => Mat(Surface.PaintedMetal, new Color(0.72f, 0.7f, 0.64f));
        private static M Wood => Mat(Surface.Wood, new Color(0.46f, 0.34f, 0.23f));
        private static M Fabric => Mat(Surface.Fabric, new Color(0.36f, 0.42f, 0.5f));
        private static M Porcelain => Mat(Surface.PaintedMetal, new Color(0.88f, 0.87f, 0.83f), 0.6f);

        private static readonly Dictionary<string, List<PropKit.Piece>> Cache = new Dictionary<string, List<PropKit.Piece>>();

        public static void Build(Transform t, BuildingPlan plan)
        {
            if (plan == null) return;
            string key = "plan:" + plan.Id;
            if (!Cache.TryGetValue(key, out List<PropKit.Piece> pieces) || !pieces.TrueForAll(x => x.Mesh != null && x.Material != null))
            {
                var kit = new PlanKit();
                Visuals(kit, plan, -1);
                Cache[key] = pieces = kit.Bake(key);
            }
            PropKit.Spawn(t, pieces);
            Colliders(t, plan, -1);
        }

        /// <summary>
        /// One floor of a building (a city building is built a floor or three at a time around the
        /// survivor): its slab, walls, rooms, stair up, rails and furniture, with colliders, all at once.
        /// The meshes are not cached: destroy them with the floor.
        /// </summary>
        public static void BuildFloor(Transform t, BuildingPlan plan, int floor)
        {
            FloorWork work = PrepareFloor(plan, floor);
            while (!Realize(t, work, float.MaxValue)) { }
        }

        /// <summary>A floor's geometry and colliders worked out off the main thread, then made into objects in steps.</summary>
        public sealed class FloorWork
        {
            internal string Name;
            internal PlanKit Kit;
            internal BoxList Boxes;
            internal int NextGroup, NextBox;
            internal Transform Colliders;

            /// <summary>Time spent working it out (off the main thread) and making it (on it), in ms.</summary>
            public float PrepareMs, RealizeMs;

            /// <summary>The meshes that hold the glass and the panes painted before it: they stay readable, so that a pane can go at once.</summary>
            internal Mesh Glass, Room;
            internal MeshBuilder.Casters Casters;
            internal bool[] Joined;

            /// <summary>Its windows, once their colliders are made.</summary>
            internal IReadOnlyList<WindowPane> Windows => Boxes.Windows;
        }

        /// <summary>
        /// Works out a floor's meshes and colliders. Touches no Unity object, so it runs on a worker
        /// thread: materials are keys resolved when the floor is made.
        /// </summary>
        /// <remarks>
        /// <paramref name="gone"/>: places in the plan's furniture list of pieces that were taken apart (null: none);
        /// <paramref name="windows"/>: windows that were changed (null: none); floor -1 is the whole building.
        /// </remarks>
        public static FloorWork PrepareFloor(BuildingPlan plan, int floor, HashSet<int> gone = null, Dictionary<string, WindowState> windows = null)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var work = new FloorWork { Name = $"{plan.Name} floor {floor}", Kit = new PlanKit { Windows = windows } };
            Visuals(work.Kit, plan, floor, gone);
            work.Boxes = ColliderSpecs(plan, floor, gone);
            work.Kit.Pack();
            if (floor >= 0) work.Casters = work.Kit.JoinCasters(out work.Joined);
            work.PrepareMs = (float)sw.Elapsed.TotalMilliseconds;
            return work;
        }

        /// <summary>
        /// Makes a prepared floor's meshes, renderers and colliders under <paramref name="t"/>, stopping once
        /// <paramref name="budgetMs"/> is spent (main thread). True when the whole floor is made.
        /// </summary>
        public static bool Realize(Transform t, FloorWork work, float budgetMs)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                while (work.NextGroup < work.Kit.Count)
                {
                    bool joined = work.Joined != null && work.Joined[work.NextGroup];
                    M key = work.Kit.KeyAt(work.NextGroup);
                    PropKit.Piece piece = work.Kit.BakeGroup(work.NextGroup++, work.Name);
                    if (key.Equals(Glass)) work.Glass = piece?.Mesh;
                    else if (key.Equals(PaintedPane)) work.Room = piece?.Mesh;
                    if (piece != null) Shapes.Mesh(t, piece.Name, piece.Mesh, piece.Material, piece.Position, piece.Rotation, piece.Shadows && !joined);
                    if (sw.Elapsed.TotalMilliseconds > budgetMs) return false;
                }
                if (work.Casters != null)
                {
                    GameObject caster = Shapes.Mesh(t, "Storey shadows", work.Casters.Upload(), Plaster.Resolve(), Vector3.zero);
                    caster.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                    work.Casters = null;
                    if (sw.Elapsed.TotalMilliseconds > budgetMs) return false;
                }
                if (work.Colliders == null)
                {
                    work.Colliders = new GameObject("Colliders").transform;
                    work.Colliders.SetParent(t, false);
                }
                while (work.NextBox < work.Boxes.Count)
                {
                    work.Boxes.Make(work.Colliders, work.NextBox++);
                    if ((work.NextBox & 3) == 0 && sw.Elapsed.TotalMilliseconds > budgetMs) return false;
                }
                if (work.Windows != null)
                    foreach (WindowPane pane in work.Windows)
                        if (work.Kit.Panes.TryGetValue(pane.Window.Key, out PaneRange range)) pane.Batched(work.Glass, work.Room, range);
                return true;
            }
            finally
            {
                work.RealizeMs += (float)sw.Elapsed.TotalMilliseconds;
            }
        }

        // ------------------------------------------------------------ materials as keys, kits and collider lists

        /// <summary>A material by what it is (surface, tint, finish, or one of the city's looks), so geometry can be built off the main thread.</summary>
        internal readonly struct M : IEquatable<M>
        {
            public readonly Surface Surface;
            public readonly Color Tint;
            public readonly float Smooth, Metal; // NaN: the surface's own
            public readonly CityLook? Look;

            public M(Surface surface, Color tint, float? smooth = null, float? metal = null, CityLook? look = null)
            {
                Surface = surface;
                Tint = tint;
                Smooth = smooth ?? float.NaN;
                Metal = metal ?? float.NaN;
                Look = look;
            }

            /// <summary>The material itself (main thread: it may be made now).</summary>
            public Material Resolve() => Equals(Glass) ? MaterialLibrary.WindowGlass() : Look == CityLook.Pane ? MaterialLibrary.PaintedPane() : Look.HasValue
                ? (Look.Value == CityLook.Lamp ? CityLights.Lamp : MaterialLibrary.City(Surface, Look.Value))
                : MaterialLibrary.Surface(Surface, Tint, float.IsNaN(Smooth) ? (float?)null : Smooth, float.IsNaN(Metal) ? (float?)null : Metal, true, 1f, 0f, null, false);

            public bool Equals(M o) => ReferenceEquals(Surface, o.Surface) && Tint == o.Tint && Look == o.Look
                && (Smooth == o.Smooth || (float.IsNaN(Smooth) && float.IsNaN(o.Smooth))) && (Metal == o.Metal || (float.IsNaN(Metal) && float.IsNaN(o.Metal)));

            public override bool Equals(object obj) => obj is M o && Equals(o);

            public override int GetHashCode() => (Surface != null ? Surface.GetHashCode() : 0) ^ Tint.GetHashCode() ^ (Look.HasValue ? (int)Look.Value : 0);
        }

        /// <summary>Mesh builders by material key; baked into pieces on the main thread.</summary>
        internal sealed class PlanKit
        {
            private readonly List<(M Key, MeshBuilder Builder)> _groups = new List<(M, MeshBuilder)>();

            /// <summary>The building's changed windows (null: none), left out of the batch.</summary>
            public Dictionary<string, WindowState> Windows;

            /// <summary>Where the panes that are in the batch lie, by window.</summary>
            public readonly Dictionary<string, PaneRange> Panes = new Dictionary<string, PaneRange>();

            private StreetFront _front;

            /// <summary>The street front of the building, worked out once.</summary>
            public StreetFront FrontOf(BuildingPlan p) => _front ?? (_front = BuildingPlans.FrontOf(p));

            public bool Changed(PlanWindow w) => Windows != null && Windows.TryGetValue(w.Key, out WindowState s) && WindowRules.Redrawn(w, s);

            private List<WallPatch> _walls;
            private int _wallsOf = -1;

            /// <summary>What has the walls of a floor, for the prints that hang where they are free.</summary>
            public List<WallPatch> Walls(BuildingPlan p, int floor)
            {
                if (_wallsOf == floor) return _walls;
                _walls = WallSpace.Standing(p, floor);
                WallSpace.Prints(p, floor, _walls);
                _wallsOf = floor;
                return _walls;
            }

            public M KeyAt(int i) => _groups[i].Key;

            public MeshBuilder this[M key]
            {
                get
                {
                    foreach ((M k, MeshBuilder b) in _groups)
                        if (k.Equals(key)) return b;
                    var builder = new MeshBuilder();
                    _groups.Add((key, builder));
                    return builder;
                }
            }

            public int Count => _groups.Count;

            /// <summary>The last of the work that needs no main thread.</summary>
            public void Pack()
            {
                // A dye does not need its own renderer on every storey. Keep
                // separate finishes and all editable window index ranges intact.
                for (int i = 0; i < _groups.Count; i++)
                {
                    (M key, MeshBuilder first) = _groups[i];
                    if (key.Look.HasValue || key.Surface == Surface.Glass || !first.CanTint) continue;
                    M White(M m) => new M(m.Surface, Color.white, m.Smooth, m.Metal);
                    M plain = White(key);
                    MeshBuilder batch = null;
                    for (int j = i + 1; j < _groups.Count; j++)
                    {
                        (M other, MeshBuilder next) = _groups[j];
                        if (other.Look.HasValue || !next.CanTint || !White(other).Equals(plain)) continue;
                        if (batch == null)
                        {
                            batch = new MeshBuilder();
                            batch.AppendTinted(first, key.Tint.linear);
                            first.Recycle();
                            _groups[i] = (plain, batch);
                        }
                        batch.AppendTinted(next, other.Tint.linear);
                        next.Recycle();
                        _groups.RemoveAt(j--);
                    }
                }
                foreach ((M _, MeshBuilder b) in _groups) b.Pack();
            }

            // Keep large meshes independently cullable. Glass can break without a
            // rebuild and city materials have separate shader passes.
            internal MeshBuilder.Casters JoinCasters(out bool[] joined)
            {
                joined = null;
                int vertices = 0, indices = 0, count = 0;
                for (int i = 0; i < Count; i++)
                {
                    (M key, MeshBuilder b) = _groups[i];
                    if (key.Look.HasValue || key.Surface == Surface.Glass || b.VertexCount == 0 ||
                        b.VertexCount > 4096 || vertices + b.VertexCount > 32768) continue;
                    (joined ??= new bool[Count])[i] = true;
                    vertices += b.VertexCount;
                    indices += b.IndexCount;
                    count++;
                }
                if (count < 3)
                {
                    joined = null;
                    return null;
                }
                var batch = new MeshBuilder.Casters(vertices, indices);
                for (int i = 0; i < Count; i++)
                    if (joined[i]) batch.Add(_groups[i].Builder);
                return batch;
            }

            /// <summary>One group as a piece (mesh and material), or null when it is empty (main thread, once: its geometry goes with it).</summary>
            public PropKit.Piece BakeGroup(int i, string name)
            {
                (M key, MeshBuilder b) = _groups[i];
                if (b.VertexCount == 0) return null;
                Mesh mesh = b.Build(name);
                b.Recycle();
                return new PropKit.Piece { Name = "Mesh", Material = key.Resolve(), Mesh = mesh, Position = Vector3.zero, Rotation = Quaternion.identity, Shadows = true };
            }

            public List<PropKit.Piece> Bake(string name)
            {
                var pieces = new List<PropKit.Piece>();
                for (int i = 0; i < _groups.Count; i++)
                {
                    PropKit.Piece piece = BakeGroup(i, name);
                    if (piece != null) pieces.Add(piece);
                }
                return pieces;
            }
        }

        /// <summary>Box colliders to make: name, centre, size, turn, and whether nobody may stand on it.</summary>
        internal sealed class BoxList
        {
            private readonly List<(string Name, Vector3 Center, Vector3 Size, Quaternion Rotation, bool NotWalkable)> _boxes =
                new List<(string, Vector3, Vector3, Quaternion, bool)>();

            private Dictionary<int, (string Kind, string Key)> _fittings;

            public void Fit(int index, string kind, string plan, int ordinal)
            {
                if (_fittings == null) _fittings = new Dictionary<int, (string, string)>();
                _fittings.Add(index, (kind, Services.GameSession.ActionFor(kind) == Services.FittingAction.Store || Afterfall.Domain.Items.DismantleRules.ComesApart(kind)
                    ? WorldState.FittingKey(plan, ordinal, kind) : null));
            }

            private Dictionary<int, PlanWindow> _glazed;
            private List<WindowPane> _windows;

            /// <summary>The windows made so far (null: none).</summary>
            public IReadOnlyList<WindowPane> Windows => _windows;

            /// <summary>The box is the pane of a window in an outer wall.</summary>
            public void Pane(int index, PlanWindow window) => (_glazed ?? (_glazed = new Dictionary<int, PlanWindow>())).Add(index, window);

            public int Count => _boxes.Count;

            public int Add(string name, Vector3 center, Vector3 size)
            {
                _boxes.Add((name, center, size, Quaternion.identity, false));
                return _boxes.Count - 1;
            }

            public void Rotate(int i, Quaternion rotation)
            {
                var b = _boxes[i];
                b.Rotation = rotation;
                _boxes[i] = b;
            }

            public void NotWalkable(int i)
            {
                var b = _boxes[i];
                b.NotWalkable = true;
                _boxes[i] = b;
            }

            public void Make(Transform parent, int i)
            {
                var b = _boxes[i];
                GameObject go = Box(parent, b.Name, b.Center, b.Size);
                go.transform.localRotation = b.Rotation;
                if (b.NotWalkable) Shapes.NotWalkable(go);
                if (_fittings != null && _fittings.TryGetValue(i, out var fit)) FittingView.Attach(go, fit.Kind, fit.Key);
                if (_glazed != null && _glazed.TryGetValue(i, out PlanWindow window)) (_windows ?? (_windows = new List<WindowPane>())).Add(WindowPane.Attach(go, window));
            }
        }

        /// <summary>True for a city building, whose outer walls are the street's (the drawn windows fall in the real openings).</summary>
        private static bool FacadeWalls(BuildingPlan p) => CitySurfaces.FacadeOf(p.Facade) != null && InCity(p);

        private static bool InCity(BuildingPlan p) => p.Id.StartsWith(BuildingPlans.CityBlockKind + "|", StringComparison.Ordinal);

        /// <summary>As <see cref="FacadeWalls"/>, for the street's own parts.</summary>
        internal static bool StreetFacade(BuildingPlan p) => FacadeWalls(p);

        public static Material FacadeMaterial(BuildingPlan p) => FacadeKey(p).Resolve();

        private static M FacadeKey(BuildingPlan p, CityLook look = CityLook.Windows) => new M(CitySurfaces.FacadeOf(p.Facade), Color.white, look: look);

        // What has the glass that is laid onto the wall of a shell (Facades.LaidGlass) and the panes of its street doors: the walls themselves, if they have a facade.
        private static M PaneKey(BuildingPlan p) => FacadeWalls(p) ? FacadeKey(p) : new M(CitySurfaces.FacadeRender, Color.white, look: CityLook.Windows);

        private static M DisplayGlass => new M(Surface.Plain, Color.white, look: CityLook.Display);
        private static M LitSigns => new M(Surface.Plain, Color.white, look: CityLook.Lamp);

        internal static bool Offices(BuildingPlan p) => WindowLamps.Office(p);

        // Painted heads and shutters round the windows of the front (OpeningTrim, and the shader on unbuilt floors).
        private static bool Dressed(BuildingPlan p) => FacadeWalls(p) && p.InteriorRevision == 3 && (p.Use == Programme.Standard || p.Use == Programme.Flats);

        /// <summary>The parts of a city building's outside, redrawn one at a time as floors come and go.</summary>
        public enum ShellPart
        {
            /// <summary>The roof and its plant, and what is built onto the front (never changes).</summary>
            Roof,

            /// <summary>The facade below the lowest built floor, with the cap under it.</summary>
            Below,

            /// <summary>The facade above the highest built floor, with the cap over it and the roof slab.</summary>
            Above
        }

        /// <summary>How a street door stands, for an outside whose ground floor is not built: where along the front it is, whether one can walk in, the planks across it.</summary>
        internal struct ShellDoor
        {
            public float X;
            public bool Open;
            public int Planks;

            /// <summary>Which of the doors' colours it has (<see cref="StructureVisuals.VariantAt"/>).</summary>
            public int Leaf;
        }

        /// <summary>
        /// One part of a city building's outside where its floors are not built: facades (with the
        /// texture's windows) below <paramref name="from"/> or above <paramref name="to"/> with plaster inside
        /// and a cap closing the built floors off from the empty ones, or the roof. Empty when there is
        /// nothing to draw (no floors below, or the top floor built). <paramref name="windows"/> (the changed ones, by key)
        /// and <paramref name="doors"/> (the street doors) are drawn as they stand; <paramref name="garden"/>: metres to the pavement at a door (<see cref="PropPlacement.GardenAt"/>).
        /// </summary>
        public static void BuildShellPart(Transform t, BuildingPlan p, ShellPart part, int from, int to, Dictionary<string, WindowState> windows = null, List<ShellDoor> doors = null, Func<float, float> garden = null)
        {
            var kit = new PlanKit();
            var boxes = new BoxList();
            float hx = p.Width * 0.5f, hz = p.Depth * 0.5f;
            void Span(float y0, float y1)
            {
                float h = y1 - y0, c = (y0 + y1) * 0.5f;
                StreetFront front = y0 < 0f ? BuildingPlans.FrontOf(p) : null;
                int style = Frontage.Style(p);
                if (FacadeWalls(p))
                {
                    Facades.Walls(kit[FacadeKey(p)], Frontage.Finish(p.Facade, style), style, Offices(p), Dressed(p), p.Width, p.Depth, y0, y1, front, BuildingPlans.WindowsOf(p));
                    if (front != null && front.Displays) Shopfront.Panes(kit[DisplayGlass], front, style, p.Width, p.Depth);
                }
                else
                {
                    // The shell of what has no facade (a warehouse) shares the real walls' material and colour until
                    // the streamed floor replaces it: the facades' vertex alpha would be shade in that one.
                    MeshBuilder f = kit[WallMaterial(p)];
                    f.Color = Color.white;
                    f.Box(new Vector3(0f, c, hz - 0.11f), new Vector3(p.Width, h, 0.22f));
                    f.Box(new Vector3(0f, c, -hz + 0.11f), new Vector3(p.Width, h, 0.22f));
                    f.Box(new Vector3(-hx + 0.11f, c, 0f), new Vector3(0.22f, h, p.Depth));
                    f.Box(new Vector3(hx - 0.11f, c, 0f), new Vector3(0.22f, h, p.Depth));
                }
                WallWindows drawn = BuildingPlans.WindowsOf(p);
                if (drawn != null && drawn.Laid.Count > 0) CityMesher.LaidWindows(kit[PaneKey(p)], kit[Mat(Surface.Plain, Color.white)], Matrix4x4.identity, p.Width, p.Depth, drawn, y0, y1);
                if (front != null) StreetDoors(front);
                // Plaster behind, so the empty floors read as walls from inside too.
                MeshBuilder pl = kit[Plaster];
                pl.Color = new Color(0.8f, 0.8f, 0.8f, 0.9f);
                // Its ends stay behind the facades, too: in the plane of one they would show as a line down its edge.
                float wide = p.Width - 2f * Masonry, deep = p.Depth - 2f * Masonry;
                pl.Box(new Vector3(0f, c, hz - Ext), new Vector3(wide, h, 0.1f));
                pl.Box(new Vector3(0f, c, -hz + Ext), new Vector3(wide, h, 0.1f));
                pl.Box(new Vector3(-hx + Ext, c, 0f), new Vector3(0.1f, h, deep));
                pl.Box(new Vector3(hx - Ext, c, 0f), new Vector3(0.1f, h, deep));
                boxes.NotWalkable(boxes.Add("Facade", new Vector3(0f, c, hz - Ext * 0.5f), new Vector3(p.Width, h, Ext)));
                boxes.NotWalkable(boxes.Add("Facade", new Vector3(0f, c, -hz + Ext * 0.5f), new Vector3(p.Width, h, Ext)));
                boxes.NotWalkable(boxes.Add("Facade", new Vector3(-hx + Ext * 0.5f, c, 0f), new Vector3(Ext, h, p.Depth)));
                boxes.NotWalkable(boxes.Add("Facade", new Vector3(hx - Ext * 0.5f, c, 0f), new Vector3(Ext, h, p.Depth)));
            }
            void StreetDoors(StreetFront front)
            {
                MeshBuilder m = kit[Mat(Surface.Plain, Color.white)];
                MeshBuilder walls = kit[PaneKey(p)];
                foreach (float x in front.Doors)
                    Doorstep.Leaf(m, x, p.Depth, doors == null ? 0 : doors.Find(d => Mathf.Abs(d.X - x) < 0.1f).Leaf, walls,
                        WindowLamps.OfDoor(BuildingPlans.WindowsOf(p), front, Frontage.Style(p), Offices(p), p.Width, p.Depth, x));
                if (doors != null)
                    foreach (ShellDoor door in doors) CityMesher.PaintDoor(m, door.X, p.Depth * 0.5f, door.Open, door.Planks);
            }
            // Over the windows the facade shows, in the mesh of its trim.
            void Changed(int lowest, int highest)
            {
                if (windows == null) return;
                MeshBuilder m = kit[Mat(Surface.Plain, Color.white)];
                StreetFront front = BuildingPlans.FrontOf(p);
                foreach (KeyValuePair<string, WindowState> kv in windows)
                {
                    PlanWindow w = PlanWindows.Find(p, kv.Key);
                    if (w == null || w.Floor < lowest || w.Floor > highest) continue;
                    CityMesher.FarWindow window = CityMesher.FarWindow.Of(w, front);
                    CityMesher.PaintWindow(m, window.In(Matrix4x4.identity), window, kv.Value);
                    if (window.Repainted(kv.Value)) CityMesher.Repaint(kit[window.Shop ? DisplayGlass : FacadeKey(p)], window, kv.Value, front, BuildingPlans.WindowsOf(p), p.Facade, Frontage.Style(p), Offices(p), Dressed(p), p.Width, p.Depth);
                }
                m.Matrix = Matrix4x4.identity;
            }
            void Cap(float y)
            {
                MeshBuilder slab = kit[Concrete];
                slab.Color = new Color(0.85f, 0.85f, 0.85f, 0.9f);
                slab.Box(new Vector3(0f, y, 0f), new Vector3(p.Width - 0.1f, 0.24f, p.Depth - 0.1f));
                boxes.Add("Cap", new Vector3(0f, y, 0f), new Vector3(p.Width, 0.24f, p.Depth));
            }
            switch (part)
            {
                case ShellPart.Roof:
                    Roof(kit, p, garden);
                    break;
                case ShellPart.Below:
                    if (from <= 0) break;
                    Span(-0.75f, p.FloorY(from) - p.SlabThickness);
                    Changed(0, from - 1);
                    Cap(p.FloorY(from) - p.SlabThickness - 0.12f);
                    break;
                case ShellPart.Above:
                    if (to >= p.Floors - 1) break;
                    Span(p.FloorY(to + 1) - p.SlabThickness, p.TotalHeight);
                    Changed(to + 1, p.Floors - 1);
                    Cap(p.FloorY(to + 1) + 0.12f);
                    boxes.NotWalkable(boxes.Add("Roof", new Vector3(0f, p.RoofY - p.SlabThickness * 0.5f, 0f), new Vector3(p.Width, p.SlabThickness, p.Depth)));
                    break;
            }
            PropKit.Spawn(t, kit.Bake($"{p.Name} {part}"));
            if (boxes.Count == 0) return;
            var root = new GameObject("Colliders").transform;
            root.SetParent(t, false);
            for (int i = 0; i < boxes.Count; i++) boxes.Make(root, i);
        }

        private const float Ext = 0.3f;

        // How far the slabs end behind the outer faces of the walls. In the same plane they would show through them, in stripes.
        private const float SlabInset = 0.02f;

        // ------------------------------------------------------------ geometry shared by visuals and colliders

        /// <summary>One solid rectangle of a wall: u along the wall from its start, v height above the origin.</summary>
        private struct Piece
        {
            public float U0, U1, V0, V1;
        }

        private static float WallBottom(BuildingPlan p, PlanWall w) => w.Floor == 0 ? (w.Exterior ? -0.75f : p.FloorY(0)) : p.FloorY(w.Floor) - (w.Exterior ? p.SlabThickness : 0f);

        private static float WallTop(BuildingPlan p, PlanWall w) => w.Exterior && w.Floor == p.Floors - 1 ? p.RoofY + p.ParapetHeight : p.FloorY(w.Floor + 1) - p.SlabThickness;

        private static List<Piece> Pieces(BuildingPlan p, PlanWall w)
        {
            float v0 = WallBottom(p, w), v1 = WallTop(p, w), floor = p.FloorY(w.Floor);
            var holes = new List<PlanOpening>(w.Openings);
            holes.Sort((a, b) => a.Center.CompareTo(b.Center));
            var list = new List<Piece>();
            float u = 0f;
            foreach (PlanOpening o in holes)
            {
                float a = o.Center - o.Width * 0.5f, b = o.Center + o.Width * 0.5f;
                if (a > u) list.Add(new Piece { U0 = u, U1 = a, V0 = v0, V1 = v1 });
                if (floor + o.Bottom > v0 + 0.01f) list.Add(new Piece { U0 = a, U1 = b, V0 = v0, V1 = floor + o.Bottom });
                if (floor + o.Top < v1 - 0.01f) list.Add(new Piece { U0 = a, U1 = b, V0 = floor + o.Top, V1 = v1 });
                u = b;
            }
            if (u < w.Length) list.Add(new Piece { U0 = u, U1 = w.Length, V0 = v0, V1 = v1 });
            return list;
        }

        /// <summary>Box centre and size for a wall piece, offset across the wall by <paramref name="offset"/> with thickness <paramref name="th"/>.</summary>
        private static void WallBox(PlanWall w, Piece pc, float offset, float th, out Vector3 center, out Vector3 size)
        {
            float uc = (pc.U0 + pc.U1) * 0.5f, len = pc.U1 - pc.U0, vc = (pc.V0 + pc.V1) * 0.5f, h = pc.V1 - pc.V0;
            if (w.AlongX)
            {
                center = new Vector3(Mathf.Min(w.X0, w.X1) + uc, vc, w.Z0 + offset);
                size = new Vector3(len, h, th);
            }
            else
            {
                center = new Vector3(w.X0 + offset, vc, Mathf.Min(w.Z0, w.Z1) + uc);
                size = new Vector3(th, h, len);
            }
        }

        /// <summary>Outward direction across an exterior wall (+1 or -1 along the wall's normal axis).</summary>
        private static float Outward(PlanWall w) => w.AlongX ? Mathf.Sign(w.Z0) : Mathf.Sign(w.X0);

        /// <summary>The rectangle minus holes, as boxes (strips between the holes' X edges).</summary>
        private static List<Rect> Subtract(Rect area, List<PlanHole> holes)
        {
            var xs = new List<float> { area.xMin, area.xMax };
            foreach (PlanHole h in holes)
            {
                xs.Add(Mathf.Clamp(Mathf.Min(h.X0, h.X1), area.xMin, area.xMax));
                xs.Add(Mathf.Clamp(Mathf.Max(h.X0, h.X1), area.xMin, area.xMax));
            }
            xs.Sort();
            var result = new List<Rect>();
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                float xa = xs[i], xb = xs[i + 1];
                if (xb - xa < 0.01f) continue;
                var cuts = new List<Vector2>();
                foreach (PlanHole h in holes)
                    if (Mathf.Min(h.X0, h.X1) <= xa + 0.001f && Mathf.Max(h.X0, h.X1) >= xb - 0.001f) cuts.Add(new Vector2(Mathf.Min(h.Z0, h.Z1), Mathf.Max(h.Z0, h.Z1)));
                cuts.Sort((a, b) => a.x.CompareTo(b.x));
                float z = area.yMin;
                foreach (Vector2 c in cuts)
                {
                    if (c.x > z + 0.01f) result.Add(Rect.MinMaxRect(xa, z, xb, Mathf.Min(c.x, area.yMax)));
                    z = Mathf.Max(z, c.y);
                }
                if (area.yMax > z + 0.01f) result.Add(Rect.MinMaxRect(xa, z, xb, area.yMax));
            }
            return result;
        }

        private static List<PlanHole> HolesOn(BuildingPlan p, int floor) => p.Holes.FindAll(h => h.Floor == floor);

        // ------------------------------------------------------------ visuals

        private static void Visuals(PlanKit kit, BuildingPlan p, int only, HashSet<int> gone = null)
        {
            float hx = p.Width * 0.5f, hz = p.Depth * 0.5f;
            bool facade = FacadeWalls(p);
            // Slabs: a foundation, one per upper floor (with stair holes) and the roof. A single floor
            // builds its own slab, and the roof when it is the top floor.
            for (int f = 0; f <= p.Floors; f++)
            {
                if (only >= 0 && f != only && !(f == p.Floors && only == p.Floors - 1)) continue;
                float top = p.FloorY(f), bottom = f == 0 ? -0.75f : top - p.SlabThickness;
                MeshBuilder slab = kit[Concrete];
                slab.Color = new Color(0.92f, 0.92f, 0.92f, 0.95f);
                foreach (Rect r in Subtract(Rect.MinMaxRect(-hx + SlabInset, -hz + SlabInset, hx - SlabInset, hz - SlabInset), HolesOn(p, f)))
                    slab.Box(new Vector3(r.center.x, (top + bottom) * 0.5f, r.center.y), new Vector3(r.width, top - bottom, r.height), null, Bevel);
                if (f > 0 && f < p.Floors && !facade)
                {
                    // A concrete band marks each floor line outside. (In the city it would come and go with the floors that are built.)
                    MeshBuilder band = kit[Concrete];
                    band.Color = new Color(0.8f, 0.8f, 0.78f, 1f);
                    band.Box(new Vector3(0f, top - p.SlabThickness * 0.5f, hz + 0.03f), new Vector3(p.Width + 0.08f, p.SlabThickness + 0.06f, 0.06f));
                    band.Box(new Vector3(0f, top - p.SlabThickness * 0.5f, -hz - 0.03f), new Vector3(p.Width + 0.08f, p.SlabThickness + 0.06f, 0.06f));
                    band.Box(new Vector3(hx + 0.03f, top - p.SlabThickness * 0.5f, 0f), new Vector3(0.06f, p.SlabThickness + 0.06f, p.Depth + 0.08f));
                    band.Box(new Vector3(-hx - 0.03f, top - p.SlabThickness * 0.5f, 0f), new Vector3(0.06f, p.SlabThickness + 0.06f, p.Depth + 0.08f));
                }
            }

            // Floor finishes and ceilings per room.
            foreach (PlanRoom room in p.Rooms)
            {
                if (only >= 0 && room.Floor != only) continue;
                Rect area = Rect.MinMaxRect(Mathf.Min(room.X0, room.X1), Mathf.Min(room.Z0, room.Z1), Mathf.Max(room.X0, room.X1), Mathf.Max(room.Z0, room.Z1));
                if (p.Use != Programme.Standard && (room.Name == "Corridor" || room.Name == "Concourse") &&
                    p.Use != Programme.Flats && p.Use != Programme.Store && p.Use != Programme.Hotel && p.Use != Programme.Hostel && p.Use != Programme.Pub)
                    Wayfinding(kit, p, room);
                M finish = room.Finish == "tiles" && p.Use != Programme.Standard ? Mat(CitySurfaces.ArcadeCeramic, Color.white) :
                    room.Finish == "tiles" ? Tiles : room.Finish == "concrete" ? Concrete : room.Finish == "carpet" ? Carpet(room.Floor + (int)(room.X0 * 7f)) : room.Finish == "lino" ? Lino : Planks;
                Interior style = InteriorFor(p, room);
                if (style == Interior.Reading || style == Interior.Paneling) finish = Planks;
                if (style == Interior.Drafting) finish = Concrete;
                if (style == Interior.Ledger) finish = Carpet(2);
                MeshBuilder fb = kit[finish];
                Color floorTone = Color.Lerp(Color.white, Palette(style, Enamels[Scheme(p, room) % Enamels.Length]),
                    Washroom(room) ? .47f : Workroom(room) ? .29f : .105f);
                fb.Color = new Color(floorTone.r, floorTone.g, floorTone.b, .9f);
                float y = p.FloorY(room.Floor);
                foreach (Rect r in Subtract(area, HolesOn(p, room.Floor)))
                    FloorField(kit, fb, p, room, r, y);
                if (p.Lift && StairHall(room))
                    foreach (PlanDecor d in p.Decor)
                        if (d.Floor == room.Floor && d.Kind == "lift" && room.Z1 - d.Z > 4.8f)
                            Runner(kit, p, room, Rect.MinMaxRect(room.X0, d.Z, room.X1, room.Z1 - .5f), y, true);
                MeshBuilder cb = kit[Ceiling];
                cb.Color = new Color(1f, 1f, 1f, 0.85f);
                float cy = p.FloorY(room.Floor + 1) - p.SlabThickness - 0.006f;
                foreach (Rect r in Subtract(area, HolesOn(p, room.Floor + 1)))
                    cb.Box(new Vector3(r.center.x, cy, r.center.y), new Vector3(r.width, 0.012f, r.height));
            }

            // Walls: brick outside and plaster inside for the shell, plaster both sides inside.
            foreach (PlanWall w in p.Walls)
            {
                if (only >= 0 && w.Floor != only) continue;
                foreach (Piece pc in Pieces(p, w))
                {
                    float deck = p.FloorY(w.Floor);
                    Piece room = BetweenTheSides(p, w, pc), foot = BesideCasings(w, room);
                    if (p.DomesticRevision && pc.V0 <= deck + .015f && pc.V1 >= deck + .15f && foot.U1 > foot.U0 + 0.01f)
                    {
                        Piece skirt = foot;
                        skirt.V0 = deck + .01f;
                        skirt.V1 = deck + .145f;
                        float offset = w.Exterior ? -Outward(w) * w.Thickness * .5f : 0;
                        WallBox(w, skirt, offset, w.Exterior ? .048f : w.Thickness + .048f, out var pos, out var size);
                        var board = kit[Wood];
                        board.Color = new Color(.55f, .50f, .46f);
                        board.Box(pos, size);
                    }
                    // Only the baseboard stops beside the casing. Cutting the paint
                    // there would expose a strip of bare wall above either jamb.
                    if (w.Exterior) WallFinish(kit, p, w, room, (int)-Outward(w));
                    else
                    {
                        WallFinish(kit, p, w, room, 1);
                        WallFinish(kit, p, w, room, -1);
                    }
                    if (w.Exterior)
                    {
                        float o = Outward(w);
                        // Under a doorway the slab is the threshold: the wall ends just below its top.
                        Piece outer = ToTheCorner(p, w, pc, Masonry);
                        if (pc.V1 < deck + 0.001f) outer.V1 -= SlabInset;
                        WallBox(w, outer, o * (w.Thickness - Masonry) * 0.5f, Masonry, out Vector3 c, out Vector3 s);
                        MeshBuilder brick = kit[facade ? Concrete : WallMaterial(p)];
                        brick.Color = new Color(1f, 1f, 1f, 1f);
                        // A wall runs on from one piece to the next: bevels would draw a groove from every window up and down it.
                        brick.Box(c, s);
                        if (facade) FacadeFace(kit, p, w, ToTheCorner(p, w, pc, 0f));
                        // The inner plaster stops at the slab above (the brick carries on to the parapet).
                        Piece inner = room;
                        inner.V0 = Mathf.Max(pc.V0, p.FloorY(w.Floor));
                        inner.V1 = Mathf.Min(pc.V1, p.FloorY(w.Floor + 1) - p.SlabThickness);
                        if (inner.V1 > inner.V0 + 0.01f && inner.U1 > inner.U0 + 0.01f)
                        {
                            WallBox(w, inner, -o * (w.Thickness * 0.5f - 0.04f), 0.08f, out c, out s);
                            MeshBuilder pl = kit[Plaster];
                            pl.Color = new Color(1f, 1f, 1f, 0.9f);
                            pl.Box(c, s);
                        }
                    }
                    else
                    {
                        WallBox(w, pc, 0f, w.Thickness, out Vector3 c, out Vector3 s);
                        MeshBuilder pl = kit[Plaster];
                        pl.Color = new Color(0.97f, 0.97f, 0.97f, 0.9f);
                        pl.Box(c, s);
                    }
                }
                foreach (PlanOpening o in w.Openings) OpeningTrim(kit, p, w, o);
            }

            foreach (PlanStair s in p.Stairs)
                if (only < 0 || s.FromFloor == only) Stair(kit, p, s);
            foreach (PlanRail r in p.Rails)
                if (only < 0 || r.Floor == only) Rail(kit, p.FloorY(r.Floor), new Vector3(r.X0, 0f, r.Z0), new Vector3(r.X1, 0f, r.Z1));
            if (only < 0) Roof(kit, p, null);
            if (only <= 0) Entrance(kit, p);
            if (p.DomesticRevision)
                foreach (var f in p.Fixtures)
                {
                    if (only >= 0 && f.Floor != only) continue;
                    if (f.DefId == "loot_cabinet") WallCupboard(kit, p, f);
                    else if ((p.Hillside && (f.DefId == "stove" || f.DefId == "bed_double")) ||
                        (f.DefId == "loot_sink" && f.LootTable == "bathroom"))
                        HomeDetails(kit, p, f.DefId, f.Floor, f.X, f.Z, f.Yaw);
                }
            for (int f = Mathf.Max(0, only); f <= (only < 0 ? p.Floors - 1 : only); f++)
                RoomDisplays(kit, p, f);
            AisleSigns(kit, p, only);
            CeilingLamps(kit, p, only);
            for (int i = 0; i < p.Decor.Count; i++)
                if ((only < 0 || p.Decor[i].Floor == only) && (gone == null || !gone.Contains(i))) Decor(kit, p, p.Decor[i]);
        }

        /// <summary>The outer face of a city building's wall piece in its facade texture (UVs from the building's corner, up from its base).</summary>
        private static void FacadeFace(PlanKit kit, BuildingPlan p, PlanWall w, Piece pc)
        {
            MeshBuilder f = kit[FacadeKey(p, CityLook.Openings)];
            float o = Outward(w), start = w.AlongX ? Mathf.Min(w.X0, w.X1) : Mathf.Min(w.Z0, w.Z1);
            int side = Facades.SideOf(w.AlongX, o), style = Frontage.Style(p);
            Color finish = Frontage.Finish(p.Facade, style);
            finish.a = Facades.Code(style, Dressed(p) && side == 0);
            f.Color = finish;
            Facades.Clad(f, w, style, Offices(p), p.Width, p.Depth, side, start + pc.U0, start + pc.U1, pc.V0, pc.V1, 0.004f);
        }

        /// <summary>The sheeting of a warehouse's walls, near and far.</summary>
        internal static M Sheeting => Mat(PropSurfaces.CorrugatedHorizontal, new Color(0.62f, 0.64f, 0.62f), 0.35f, 0.5f);

        private static M WallMaterial(BuildingPlan p)
        {
            switch (p.Facade)
            {
                case "stone": return Mat(Surface.Stone, new Color(0.78f, 0.75f, 0.68f));
                case "corrugated": return Sheeting;
                case "render": return Mat(Surface.Plaster, new Color(0.86f, 0.84f, 0.78f));
                case "concrete": return Concrete;
                default: return Brick;
            }
        }

        private static M Lino => Mat(CitySurfaces.Lino, new Color(0.66f, 0.68f, 0.62f), 0.5f);

        private static readonly Color[] Fabrics =
        {
            new Color(0.36f, 0.42f, 0.5f), new Color(0.55f, 0.32f, 0.28f), new Color(0.42f, 0.48f, 0.34f), new Color(0.6f, 0.52f, 0.4f), new Color(0.3f, 0.3f, 0.34f), new Color(0.58f, 0.44f, 0.52f)
        };

        private static M Carpet(int variant) => Mat(CitySurfaces.Carpet, Color.Lerp(Fabrics[((variant % Fabrics.Length) + Fabrics.Length) % Fabrics.Length], Color.white, 0.25f));

        private static M FabricOf(int variant) => Mat(Surface.Fabric, Fabrics[((variant % Fabrics.Length) + Fabrics.Length) % Fabrics.Length]);

        // Fit the finish over the furnishing that owns the footprint, where WallSpace says that the wall is free.
        private static void HomeDetails(PlanKit kit, BuildingPlan p, string kind, int floor, float x, float z, float yaw)
        {
            bool bed = kind == "bed_double", cooker = kind == "stove", toilet = kind == "toilet";
            bool basin = kind == "loot_sink";
            Quaternion r = Quaternion.Euler(0, yaw, 0);
            Vector3 front = r * Vector3.forward;
            var origin = new Vector3(x, p.FloorY(floor), z);
            int tone = (Frontage.Style(p) + floor + Mathf.RoundToInt(x + z)) & 7;
            void Part(M finish, float u, float y, float v, float width, float height, float length, float tint = 1)
            {
                var mesh = kit[finish];
                mesh.Color = new Color(tint, tint, tint);
                mesh.Box(origin + r * new Vector3(u, y, v), new Vector3(width, height, length), r);
            }
            if (WallSpace.Over(p, kind, basin ? "bathroom" : "", floor, x, z, yaw, bed || kind == "sofa" ? kit.Walls(p, floor) : null, out _, out float gap) == WallFitting.None) return;
            origin -= front * gap;
            if (basin)
            {
                Part(Wood, 0, 1.54f, .04f, .645f, .731f, .082f);
                Part(Glass, 0, 1.54f, .089f, .581f, .669f, .025f);
                Part(Steel, 0, 1.929f, .119f, .48f, .084f, .176f);
                Part(Porcelain, 0, 1.884f, .145f, .41f, .019f, .1f);
            }
            else if (cooker)
            {
                Part(Tiles, 0, 1.315f, .018f, .60f, .91f, .04f);
                Part(Steel, 0, 1.81f, .26f, .6f, .115f, .52f);
                Part(Trim, 0, 1.97f, .17f, .47f, .215f, .33f);
                Part(Steel, 0, (p.FloorHeight + 2.07f - p.SlabThickness) * .5f, .13f,
                    .255f, p.FloorHeight - p.SlabThickness - 2.07f, .245f);
                Part(Porcelain, 0, 1.75f, .43f, .43f, .02f, .065f);
                Part(Steel, 0, 1.59f, .075f, .46f, .026f, .022f);
                for (int i = -1; i <= 1; i++)
                {
                    Part(Wood, i * .135f, 1.47f, .087f, .026f, .25f, .024f);
                    Part(i == 0 ? Wood : Steel, i * .135f, 1.32f, .087f, .094f, .126f, .028f);
                }
            }
            else if (toilet)
            {
                Part(Steel, 0, 1.54f, .087f, .49f, .031f, .031f);
                for (int i = -1; i <= 1; i += 2)
                    Part(Steel, i * .217f, 1.54f, .048f, .031f, .031f, .096f);
                Part(FabricOf(tone), 0, 1.27f, .114f, .348f, .59f, .042f);
                Part(Porcelain, 0, 1.04f, .136f, .35f, .031f, .005f);
            }
            else
            {
                // Framed prints, no two alike in a group. The table and bed stay usable.
                int count = bed || tone < 4 ? 2 : 3, first = (Frontage.Style(p) / 8 + floor * 3 + Mathf.RoundToInt(x * 2f - z * 3f)) & 0x7fffffff;
                for (int i = 0; i < count; i++)
                {
                    float u = (i - (count - 1) * .5f) * .584f;
                    float h = 1.76f + (count == 3 && i == 1 ? .11f : 0);
                    Part(Wood, u, h, .024f, .51f, .704f, .048f, .7f);
                    Part(Porcelain, u, h, .053f, .457f, .648f, .012f);
                    int motif = (first + i) % Motifs;
                    Part(FabricOf(tone + motif), u, h, .064f, .388f, .536f, .014f);
                    if (motif == 0) Part(FabricOf(tone + 2), u, h - .159f, .074f, .388f, .215f, .012f);
                    Print(kit[Mat(Surface.Plain, Color.white)], motif, tone % 2 == 1, (a, b, v) => origin + r * new Vector3(u + a, h + b, v));
                }
            }
        }

        // Fit upper doors to the existing base unit, only on an unbroken wall.
        private static void WallCupboard(PlanKit kit, BuildingPlan p, PlanFixture f)
        {
            if (WallSpace.Over(p, f.DefId, f.LootTable, f.Floor, f.X, f.Z, f.Yaw, null, out _, out float gap) == WallFitting.None) return;
            var turn = Quaternion.Euler(0, f.Yaw, 0);
            Vector3 back = new Vector3(f.X, p.FloorY(f.Floor), f.Z) - turn * Vector3.forward * gap;
            CabinetDoors(kit, back, turn, 2, .99f, 1.515f, 2.245f, Frontage.Style(p) & 7);
        }

        private static void CabinetDoors(PlanKit kit, Vector3 back, Quaternion turn, int doors, float width, float bottom, float top, int tone)
        {
            float h = top - bottom, w = width / doors, y = (bottom + top) * .5f;
            void Part(M material, Color tint, float u, float v, float depth, float x, float height, float z)
            {
                MeshBuilder m = kit[material];
                m.Color = tint;
                m.Box(back + turn * new Vector3(u, v, depth), new Vector3(x, height, z), turn);
                m.Color = Color.white;
            }
            Part(Wood, Color.gray, 0, y, .15f, width, h, .30f);
            Color dye = Color.Lerp(Enamels[tone], Paper, .44f);
            for (int j = 0; j < doors; j++)
            {
                float u = (j - (doors - 1) * .5f) * w;
                Part(Wood, Color.white, u, y, .312f, w - .014f, h - .02f, .04f);
                Part(Trim, dye * .69f, u, y, .335f, w - .107f, h - .132f, .008f);
                Part(Porcelain, dye, u, y, .341f, w - .14f, h - .162f, .008f);
                Part(Steel, Paper, u + (j % 2 == 0 ? 1 : -1) * (w * .5f - .04f), bottom + .163f, .345f, .02f, .14f, .032f);
            }
        }

        // The width of a door's casing on the wall.
        private const float DoorCasing = 0.07f;

        // What runs along the foot of a wall ends where the casing of a door begins.
        private static Piece BesideCasings(PlanWall w, Piece pc)
        {
            foreach (PlanOpening o in w.Openings)
            {
                if (o.Kind != PlanOpeningKind.Door) continue;
                if (Mathf.Abs(pc.U1 - (o.Center - o.Width * 0.5f)) < 0.01f) pc.U1 -= DoorCasing;
                if (Mathf.Abs(pc.U0 - (o.Center + o.Width * 0.5f)) < 0.01f) pc.U0 += DoorCasing;
            }
            return pc;
        }

        private static void OpeningTrim(PlanKit kit, BuildingPlan p, PlanWall w, PlanOpening o)
        {
            float floor = p.FloorY(w.Floor);
            var pc = new Piece { U0 = o.Center - o.Width * 0.5f, U1 = o.Center + o.Width * 0.5f, V0 = floor + o.Bottom, V1 = floor + o.Top };
            MeshBuilder trim = kit[Trim];
            trim.Color = new Color(0.95f, 0.95f, 0.95f, 1f);
            if (o.Kind == PlanOpeningKind.Window)
            {
                // One that was changed is drawn by its WindowPane.
                PlanWindow window = w.Exterior ? PlanWindows.Of(p, w, o) : null;
                if (window == null || !kit.Changed(window))
                {
                    if (window != null) Hangings(kit, window, pc, window.DrawnAtFirst);
                    Glazing(kit, p, w, o, pc, window, window != null, window == null ? WindowCloth.None : WindowCloths.Of(window, window.DrawnAtFirst));
                }
                var sill = new Piece { U0 = pc.U0 - 0.06f, U1 = pc.U1 + 0.06f, V0 = pc.V0 - 0.06f, V1 = pc.V0 };
                trim.Color = new Color(0.95f, 0.95f, 0.95f, 1f);
                WallBox(w, sill, w.Exterior ? Outward(w) * (w.Thickness * 0.5f) : 0f, w.Thickness + 0.1f, out Vector3 c, out Vector3 s);
                trim.Box(c, s, null, 0.008f);
                if (w.Exterior)
                {
                    float way = Outward(w), face = w.Thickness * 0.5f;
                    // From the frame into the room the opening is plastered, over a sill board that stands out a little.
                    MeshBuilder plaster = kit[Plaster];
                    plaster.Color = new Color(1f, 1f, 1f, 0.9f);
                    Lining(plaster, w, pc, Mathf.Min(-way * 0.02f, -way * face), Mathf.Max(-way * 0.02f, -way * face), 0.003f);
                    WallBox(w, new Piece { U0 = pc.U0 - 0.05f, U1 = pc.U1 + 0.05f, V0 = pc.V0 - 0.012f, V1 = pc.V0 + 0.012f }, -way * (face + 0.028f + 0.02f) * 0.5f, face + 0.028f - 0.02f, out c, out s);
                    trim.Box(c, s);
                    if (p.Facade == "corrugated")
                        // The cut edges of the sheeting are ribbed: they lie under boards.
                        foreach (Piece board in new[]
                        {
                            new Piece { U0 = pc.U0 - 0.05f, U1 = pc.U0 + 0.012f, V0 = pc.V0, V1 = pc.V1 + 0.05f }, new Piece { U0 = pc.U1 - 0.012f, U1 = pc.U1 + 0.05f, V0 = pc.V0, V1 = pc.V1 + 0.05f },
                            new Piece { U0 = pc.U0 + 0.012f, U1 = pc.U1 - 0.012f, V0 = pc.V1 - 0.012f, V1 = pc.V1 + 0.05f }
                        })
                        {
                            WallBox(w, board, way * (face + 0.02f + 0.02f) * 0.5f, face + 0.02f - 0.02f, out c, out s);
                            trim.Box(c, s);
                        }
                }
                if (w.Exterior && w.AlongX && Outward(w) > 0 && Dressed(p))
                {
                    int style = Frontage.Style(p);
                    int profile = (style >> 8) & 3;
                    float z = w.Thickness * .5f;
                    // thin: its narrow sides have the light of the front, or they are a row of bright dashes.
                    void Detail(float u, float width, float y, float height, float offset, float depth, bool thin = false)
                    {
                        var part = new Piece { U0 = u - width / 2, U1 = u + width / 2, V0 = y - height / 2, V1 = y + height / 2 };
                        int first = trim.VertexCount;
                        WallBox(w, part, z + offset, depth, out var at, out var size);
                        trim.Box(at, size);
                        if (thin) trim.RoundSides(first, trim.Matrix.MultiplyVector(Vector3.forward).normalized);
                    }
                    trim.Color = Frontage.Trim(style);
                    Detail(o.Center, o.Width + .36f, pc.V1 + .105f, .19f, .063f, .15f);
                    if (Frontage.Louvred(style))
                    {
                        // Louvered shutters stay on the masonry to either side of the opening.
                        for (int side = -1; side <= 1; side += 2)
                        {
                            float u = o.Center + side * (o.Width * .5f + .23f);
                            Detail(u, .32f, (pc.V0 + pc.V1) / 2, pc.V1 - pc.V0, .046f, .08f);
                            for (int i = 1; i <= 5; i++)
                                Detail(u, .285f, Mathf.Lerp(pc.V0, pc.V1, i / 6f), .047f, .099f, .038f, true);
                        }
                    }
                    if (profile >= 2 && w.Floor > 0)
                    {
                        // Shallow Juliet guards outside upper sills, between shutters of plain boards (HillsideArchitecture), which begin
                        // 0.895 m from the middle. The facade's shader paints the same (AfterfallGuard).
                        Detail(o.Center, o.Width + .18f, pc.V0 - .07f, .1f, .17f, .35f);
                        Detail(o.Center, o.Width + .12f, pc.V0 + .43f, .05f, .31f, .048f, true);
                        for (int i = 0; i <= 8; i++)
                            Detail(Mathf.Lerp(pc.U0 - .04f, pc.U1 + .04f, i / 8f), .032f, pc.V0 + .2f, .46f, .31f, .032f, true);
                    }
                }
            }
            else
            {
                // A door casing around the opening on both faces.
                foreach (float side in new[] { -1f, 1f })
                {
                    float off = side * (w.Thickness * 0.5f + 0.01f);
                    Vector3 front = w.AlongX ? new Vector3(0f, 0f, side) : new Vector3(side, 0f, 0f), along = w.AlongX ? Vector3.right : Vector3.forward;
                    void Board(float u0, float u1, float v0, Vector3 into)
                    {
                        int first = trim.VertexCount;
                        WallBox(w, new Piece { U0 = u0, U1 = u1, V0 = v0, V1 = pc.V1 + DoorCasing }, off, 0.03f, out Vector3 c, out Vector3 s);
                        trim.Box(c, s);
                        trim.RoundSides(first, trim.Matrix.MultiplyVector(front).normalized, trim.Matrix.MultiplyVector(into).normalized);
                    }
                    Board(pc.U0 - DoorCasing, pc.U0, pc.V0, along);
                    Board(pc.U1, pc.U1 + DoorCasing, pc.V0, -along);
                    Board(pc.U0, pc.U1, pc.V1, Vector3.down);
                }
                Lining(trim, w, pc, -w.Thickness * 0.5f, w.Thickness * 0.5f, 0.003f);
            }
        }

        // The two sides and the head of an opening, between two depths off the middle of the wall: what is cut through is not to be seen. No collider.
        private static void Lining(MeshBuilder m, PlanWall w, Piece pc, float from, float to, float inset)
        {
            float start = w.AlongX ? Mathf.Min(w.X0, w.X1) : Mathf.Min(w.Z0, w.Z1), u0 = pc.U0 + inset, u1 = pc.U1 - inset, v1 = pc.V1 - inset;
            Vector3 At(float u, float v, float off) => w.AlongX ? new Vector3(start + u, v, w.Z0 + off) : new Vector3(w.X0 + off, v, start + u);
            // Each faces into the opening, away from a place in the wall behind it.
            float half = (pc.V0 + v1) * 0.5f, mid = (from + to) * 0.5f;
            m.Face(At(u0 - 1f, half, mid), At(u0, pc.V0, to), At(u0, v1, to), At(u0, v1, from), At(u0, pc.V0, from));
            m.Face(At(u1 + 1f, half, mid), At(u1, pc.V0, from), At(u1, v1, from), At(u1, v1, to), At(u1, pc.V0, to));
            m.Face(At((u0 + u1) * 0.5f, v1 + 1f, mid), At(u0, v1, from), At(u0, v1, to), At(u1, v1, to), At(u1, v1, from));
        }

        private static void Stair(PlanKit kit, BuildingPlan p, PlanStair s)
        {
            int steps = Mathf.Max(8, Mathf.RoundToInt(p.FloorHeight / 0.19f));
            float y0 = p.FloorY(s.FromFloor), rise = p.FloorHeight / steps;
            float dir = Mathf.Sign(s.ZEnd - s.ZStart), run = Mathf.Abs(s.ZEnd - s.ZStart), tread = run / steps;
            float xa = Mathf.Min(s.X0, s.X1), xb = Mathf.Max(s.X0, s.X1), xc = (xa + xb) * 0.5f, width = xb - xa - 0.04f;
            MeshBuilder concrete = kit[Concrete];
            MeshBuilder nosing = kit[Tiles];
            for (int i = 0; i < steps; i++)
            {
                float za = s.ZStart + dir * i * tread, zb = s.ZStart + dir * (i + 1) * tread;
                float top = y0 + (i + 1) * rise;
                concrete.Color = new Color(0.9f, 0.9f, 0.9f, 0.9f);
                concrete.Box(new Vector3(xc, top - rise * 0.5f - 0.1f, (za + zb) * 0.5f), new Vector3(width, rise + 0.2f, tread), null, 0.004f);
                nosing.Color = new Color(0.85f, 0.85f, 0.85f, 1f);
                nosing.Box(new Vector3(xc, top + 0.005f, (za + zb) * 0.5f), new Vector3(width, 0.012f, tread + 0.01f));
            }
            // The sloped soffit under the flight.
            float len = Mathf.Sqrt(run * run + p.FloorHeight * p.FloorHeight);
            float angle = Mathf.Atan2(p.FloorHeight, run) * Mathf.Rad2Deg;
            Quaternion rot = Quaternion.Euler(dir > 0 ? -angle : angle, 0f, 0f);
            Vector3 mid = new Vector3(xc, y0 + p.FloorHeight * 0.5f - 0.32f, (s.ZStart + s.ZEnd) * 0.5f);
            concrete.Color = new Color(0.85f, 0.85f, 0.85f, 0.85f);
            concrete.Box(mid, new Vector3(width, 0.18f, len), rot);
            // Handrails on the sides that are not against an outer wall.
            float inner = p.Width * 0.5f - 0.35f;
            foreach (float x in new[] { xa, xb })
            {
                if (Mathf.Abs(x) > inner) continue;
                Vector3 a = new Vector3(x, y0, s.ZStart), b = new Vector3(x, y0 + p.FloorHeight, s.ZEnd);
                SlopedRail(kit, a, b);
            }
        }

        private static void SlopedRail(PlanKit kit, Vector3 a, Vector3 b)
        {
            MeshBuilder steel = kit[Steel];
            steel.Color = new Color(0.9f, 0.9f, 0.9f, 1f);
            Vector3 top0 = a + Vector3.up * 0.95f, top1 = b + Vector3.up * 0.95f;
            Vector3 d = top1 - top0;
            steel.Box((top0 + top1) * 0.5f, new Vector3(0.05f, 0.05f, d.magnitude), Quaternion.LookRotation(d.normalized, Vector3.up));
            int posts = Mathf.Max(2, Mathf.CeilToInt(d.magnitude / 1.1f));
            for (int i = 0; i <= posts; i++)
            {
                Vector3 q = Vector3.Lerp(a, b, i / (float)posts);
                steel.Box(q + Vector3.up * 0.475f, new Vector3(0.035f, 0.95f, 0.035f));
            }
        }

        private static void Rail(PlanKit kit, float y, Vector3 a, Vector3 b)
        {
            a.y = y;
            b.y = y;
            SlopedRail(kit, a, b);
            MeshBuilder steel = kit[Steel];
            Vector3 d = b - a;
            if (d.sqrMagnitude < 0.01f) return;
            // A mid rail as well on level guards.
            steel.Box((a + b) * 0.5f + Vector3.up * 0.5f, new Vector3(0.03f, 0.03f, d.magnitude), Quaternion.LookRotation(d.normalized, Vector3.up));
        }

        private static void Roof(PlanKit kit, BuildingPlan p, Func<float, float> garden)
        {
            int style = Frontage.Style(p);
            if (FacadeWalls(p))
                Frontage.Accents(kit[Mat(Surface.Plain, Color.white)], style, p.Width, p.Depth, p.TotalHeight, p.Floors, p.PitchedRoof, metro: p.DomesticRevision, hillside: p.Hillside);
            if (FacadeWalls(p))
                Shopfront.Build(kit[Mat(Surface.Plain, Color.white)], kit[LitSigns], kit[DisplayGlass], BuildingPlans.FrontOf(p), style, p.Use, p.Width, p.Depth, p.Hillside);
            if (InCity(p)) Doorsteps(kit, p, style, p.HippedRoof ? garden : null);
            if (p.Hillside)
                HillsideArchitecture.Build(kit[Mat(Surface.Plain, Color.white)], style, p.Width, p.Depth,
                    p.TotalHeight, p.Floors, p.PitchedRoof, p.Use, BuildingPlans.WindowsOf(p));
            if (p.PitchedRoof)
            {
                Color tone = p.HippedRoof ? new Color(0.55f, 0.32f, 0.24f) : new Color(0.42f, 0.44f, 0.48f);
                MeshBuilder gables = kit[Mat(p.Facade == "brick" ? Surface.Brick : Surface.Plaster, Color.white)];
                gables.Color = Frontage.Gable(p.Facade, style);
                HouseRoof.Build(kit[Mat(Surface.Shingles, tone)], kit[Mat(Surface.Brick, Color.white)], gables, kit[Mat(Surface.Plain, Color.white)], p.Width, p.Depth, p.TotalHeight, p.HippedRoof, style & 7, true);
                return;
            }
            FlatRoof.Masonry(kit[FlatRoof.Stone], p.Width, p.Depth, p.RoofY, p.TotalHeight, Frontage.Finish(p.Facade, style));
            if (!InCity(p) || BuildingPlans.HasRoofPlant(p.Floors)) FlatRoof.Machinery(kit[FlatRoof.Casing], p.Width, p.Depth, p.RoofY);
        }

        private static void Lettering(PlanKit kit, string title, Vector3 centre, Vector3 facing, float cap)
        {
            Lettering(kit[Porcelain], title, centre, facing, cap);
        }

        internal static void Lettering(MeshBuilder b, string title, Vector3 centre, Vector3 facing, float cap) =>
            Lettering(b, title, centre, facing, cap, new Color(1f, .98f, .89f));

        /// <summary>
        /// A line of sign lettering (<see cref="SignLetters"/>) <paramref name="cap"/> metres high, in the mesh the sign belongs to:
        /// a street of names needs neither a canvas per shop nor a font load on the worker.
        /// </summary>
        internal static void Lettering(MeshBuilder b, string title, Vector3 centre, Vector3 facing, float cap, Color white, bool bold = false)
        {
            Vector3 right = Vector3.Cross(facing, Vector3.up) * cap, up = Vector3.up * cap;
            Vector3 pen = centre - right * (SignLetters.Width(title, bold) * .5f) - up * .5f;
            for (int i = 0; i < title.Length; i++)
            {
                SignLetters.Glyph g = SignLetters.Of(title[i], bold);
                if (g != null)
                {
                    int start = b.VertexCount;
                    for (int k = 0; k < g.Points.Length; k += 2) b.Vertex(pen + right * g.Points[k] + up * g.Points[k + 1], facing, white);
                    for (int k = 0; k < g.Triangles.Length; k += 3) b.Triangle(start + g.Triangles[k], start + g.Triangles[k + 1], start + g.Triangles[k + 2]);
                }
                pen += right * SignLetters.Advance(title, i, bold);
            }
        }

        private static void Wayfinding(PlanKit kit, BuildingPlan p, PlanRoom hall)
        {
            MeshBuilder panels = kit[Trim];
            float y = p.FloorY(hall.Floor);
            foreach (PlanRoom room in p.Rooms)
            {
                if (room.Floor != hall.Floor || room.X0 < hall.X0 - .01f) continue;
                int side = Mathf.Abs(room.Z0 - hall.Z1) < .01f ? 1 : Mathf.Abs(room.Z1 - hall.Z0) < .01f ? -1 : 0;
                if (side == 0) continue;
                float x = (room.X0 + room.X1) * .5f, z = side > 0 ? room.Z0 : room.Z1;
                Vector3 inward = Vector3.back * side;
                Vector3 panel = new Vector3(x, y + 2.77f, z) + inward * .14f;
                Color tint = room.Name == "Pharmacy" || room.Name == "Treatment" ? new Color(.05f,.43f,.33f) :
                    p.Use == Programme.Terminal ? new Color(.07f, .15f, .27f) :
                    p.Use == Programme.MarketHall && side > 0 ? new Color(.58f, .21f, .08f) : new Color(.08f, .25f, .32f);
                panels.Color = tint;
                panels.Box(panel, new Vector3(room.X1 - room.X0 - .12f, .61f, .12f), null, .012f);
                string sign = AddressWords.Shown(room.Name);
                Lettering(kit, sign, panel + inward * .067f, inward, SignLetters.Fit(sign, room.X1 - room.X0 - .4f, .34f));
                foreach (int dir in new[] { -1, 1 })
                {
                    panels.Color = tint;
                    panels.Box(new Vector3(x + dir * 1.08f, y + 1.23f, z) + inward * .097f, new Vector3(.17f, 2.46f, .05f));
                    float span = (room.X1 - room.X0) / 2 - 1.22f;
                    panels.Box(new Vector3(x + dir * (1.2f + span / 2), y + .97f, z) + inward * .09f, new Vector3(span, .085f, .04f));
                }
                Vector3 light = new Vector3(x, y + p.FloorHeight - p.SlabThickness - .11f, z) + inward * .65f;
                panels.Color = new Color(.4f,.43f,.45f);
                panels.Box(light, new Vector3(2.55f, .12f, .32f));
                MeshBuilder diffuser = kit[Porcelain];
                diffuser.Color = new Color(1f, 1f, .96f);
                diffuser.Box(light - Vector3.up * .09f, new Vector3(2.44f, .085f, .28f));
            }
        }


        private static void Entrance(PlanKit kit, BuildingPlan p)
        {
            // In the city that is there whether or not the ground floor is built (Doorsteps).
            if (InCity(p)) return;
            // A small concrete canopy and step over the front door(s) on the ground floor.
            foreach (PlanWall w in p.Walls)
            {
                if (!w.Exterior || w.Floor != 0) continue;
                foreach (PlanOpening o in w.Openings)
                {
                    if (o.Kind != PlanOpeningKind.Door) continue;
                    float outward = Outward(w);
                    var canopy = new Piece { U0 = o.Center - o.Width * 0.5f - 0.5f, U1 = o.Center + o.Width * 0.5f + 0.5f, V0 = p.FloorY(0) + o.Top + 0.3f, V1 = p.FloorY(0) + o.Top + 0.45f };
                    WallBox(w, canopy, outward * (w.Thickness * 0.5f + 0.6f), 1.2f, out Vector3 c, out Vector3 s);
                    kit[Concrete].Color = new Color(0.9f, 0.9f, 0.9f, 1f);
                    kit[Concrete].Box(c, s, null, 0.02f);
                    var step = new Piece { U0 = o.Center - o.Width * 0.5f - 0.3f, U1 = o.Center + o.Width * 0.5f + 0.3f, V0 = -0.3f, V1 = p.FloorY(0) - 0.005f };
                    // It reaches in under the door as far as the slab, over the brick between the two.
                    WallBox(w, step, outward * (w.Thickness * 0.5f + 0.42f), 0.96f, out c, out s);
                    kit[Concrete].Box(c, s, null, 0.02f);
                }
            }
        }

        // What is built about the street doors (Doorstep), with each household's own address and bells.
        private static void Doorsteps(PlanKit kit, BuildingPlan p, int style, Func<float, float> garden)
        {
            StreetFront front = BuildingPlans.FrontOf(p);
            bool dressed = Dressed(p);
            foreach (PlanFixture door in p.Fixtures)
            {
                if (!FrontDoors.IsStreetDoor(door)) continue;
                bool home = dressed && Doorstep.Own(front, door.X);
                Doorstep.Surround((timber, centre, size) =>
                {
                    MeshBuilder m = kit[timber ? Trim : Concrete];
                    m.Color = timber ? Doorstep.Timber(style, door.X, p.Width) : new Color(0.9f, 0.9f, 0.9f, 1f);
                    m.Box(centre, size, null, timber ? 0.007f : 0.012f);
                }, door.X, p.Depth, home, garden?.Invoke(door.X) ?? 0f);
                if (!home) continue;
                Doorstep.Address(kit[Porcelain], FrontDoors.Address(p, door), door.X, p.Depth);
                var plate = new Vector3(door.X + 0.96f, 1.325f, p.Depth * 0.5f + 0.188f);
                kit[Steel].Color = new Color(.63f, .61f, .54f);
                kit[Steel].Box(plate, new Vector3(0.148f, 0.35f, 0.065f), null, .008f);
                kit[Porcelain].Color = Color.white;
                for (int i = 0; i < 3; i++) kit[Porcelain].Box(plate + new Vector3(0f, i * .06f - .1f, .034f), new Vector3(.032f, .032f, .032f));
            }
        }

        // ------------------------------------------------------------ decoration

        private static void Decor(PlanKit kit, BuildingPlan p, PlanDecor d)
        {
            float y = p.FloorY(d.Floor);
            Quaternion r = Quaternion.Euler(0f, d.Yaw, 0f);
            Vector3 o = new Vector3(d.X, y, d.Z);
            void Box(M m, Vector3 local, Vector3 size, float bevel = 0.01f, float shade = 1f)
            {
                MeshBuilder b = kit[m];
                b.Color = new Color(shade, shade, shade, 0.95f);
                b.Box(o + r * local, size, r, bevel);
            }
            if (p.Hillside && (d.Kind == "sofa" || d.Kind == "toilet"))
                HomeDetails(kit, p, d.Kind, d.Floor, d.X, d.Z, d.Yaw);
            void Round(M m, Vector3 basePoint, float height, float bottom, float top)
            {
                var mesh = kit[m];
                mesh.Color = Color.white;
                Vector3 a = o + r * basePoint;
                mesh.Cylinder(a, a + Vector3.up * height, bottom, top, 12);
            }
            Tabletop(kit, p, d, o, r);
            switch (d.Kind)
            {
                case "sofa":
                {
                    M cloth = d.Variant == 0 ? Fabric : FabricOf(d.Variant);
                    if (p.DomesticRevision) Throw(kit, o, r, (d.Variant ^ Frontage.Style(p)) & 0x7fffffff);
                    Box(cloth, new Vector3(0f, 0.19f, 0f), new Vector3(1.96f, 0.29f, 0.80f), 0.04f, 0.84f);
                    for (int i = -1; i <= 1; i++)
                        Box(cloth, new Vector3(i * 0.55f, 0.38f, 0.055f), new Vector3(0.54f, 0.17f, 0.71f), 0.04f);
                    Box(cloth, new Vector3(0f, 0.6f, -0.33f), new Vector3(2.0f, 0.5f, 0.2f), 0.06f, 0.9f);
                    if (p.DomesticRevision)
                        for (int i = -1; i <= 1; i += 2)
                            Upholstery.Cushion(kit[FabricOf(d.Variant + (i < 0 ? 1 : 3))],
                                o + r * new Vector3(i * .61f, .659f, -.096f), r * Quaternion.Euler(-13, i * -9, -i * 8),
                                new Vector3(.372f, .411f, .222f), Color.white, d.Variant + i);
                    Box(cloth, new Vector3(-0.93f, 0.55f, 0f), new Vector3(0.2f, 0.3f, 0.85f), 0.05f, 0.92f);
                    Box(cloth, new Vector3(0.93f, 0.55f, 0f), new Vector3(0.2f, 0.3f, 0.85f), 0.05f, 0.92f);
                    break;
                }
                case "armchair":
                {
                    M cloth = FabricOf(d.Variant + 2);
                    Box(cloth, new Vector3(0f, 0.22f, 0f), new Vector3(0.85f, 0.44f, 0.8f), 0.06f);
                    Box(cloth, new Vector3(0f, 0.62f, -0.3f), new Vector3(0.85f, 0.55f, 0.2f), 0.06f, 0.9f);
                    Box(cloth, new Vector3(-0.36f, 0.55f, 0f), new Vector3(0.14f, 0.28f, 0.8f), 0.04f, 0.92f);
                    Box(cloth, new Vector3(0.36f, 0.55f, 0f), new Vector3(0.14f, 0.28f, 0.8f), 0.04f, 0.92f);
                    Upholstery.Cushion(kit[cloth], o + r * new Vector3(0, .648f, -.149f),
                        r * Quaternion.Euler(-12, 0, 0), new Vector3(.589f, .447f, .22f), Color.white, d.Variant);
                    break;
                }
                case "tv":
                    Box(Wood, new Vector3(0f, 0.25f, 0f), new Vector3(1.4f, 0.5f, 0.4f), 0.01f, 0.8f);
                    Box(Steel, new Vector3(0, .85f, 0), new Vector3(1.1f, .65f, .06f), .01f, .25f);
                    Box(Glass, new Vector3(0, .85f, .033f), new Vector3(1.034f, .583f, .009f), .003f, .52f);
                    Box(Steel, new Vector3(0, .514f, 0), new Vector3(.394f, .032f, .215f), .007f, .33f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Box(Wood, new Vector3(side * .487f, .253f, .211f), new Vector3(.384f, .397f, .026f));
                        Box(Steel, new Vector3(side * .344f, .339f, .235f), new Vector3(.039f, .039f, .032f));
                    }
                    Box(Steel, new Vector3(0, .253f, .207f), new Vector3(.548f, .395f, .016f), 0, .18f);
                    for (int row = 0; row < 2; row++)
                    {
                        float slot = .08f + row * .197f;
                        Box(Wood, new Vector3(0, slot, .222f), new Vector3(.553f, .028f, .062f));
                        Box(Trim, new Vector3(0, slot + .068f, .219f), new Vector3(.412f, .106f, .037f), .005f, .45f);
                        Box(Steel, new Vector3(-.052f, slot + .067f, .243f), new Vector3(.25f, .015f, .014f), 0, .16f);
                    }
                    break;
                case "plant":
                    PottedPlant(kit, o, r, d.Variant);
                    break;
                case "reading":
                    Box(Wood, new Vector3(0, .74f, -.28f), new Vector3(1.5f, .06f, .79f));
                    foreach (float x in new[] { -.65f, .65f })
                        Box(Steel, new Vector3(x, .36f, -.28f), new Vector3(.048f, .72f, .7f), .004f);
                    for (int n = 0; n < 2; n++)
                    {
                        float x = n == 0 ? -.36f : .36f;
                        Chair(Box, new Vector3(x, 0, .43f), 180f);
                        Box(FabricOf((n + d.Variant) % 6 + 1), new Vector3(x, .797f, -.26f), new Vector3(.29f, .054f, .36f));
                        Box(Porcelain, new Vector3(x, .826f, -.26f), new Vector3(.26f, .008f, .33f), .002f);
                    }
                    if (p.Use == Programme.Library)
                    {
                        // A pull-chain reading lamp on the back of the desk.
                        Round(Brass, new Vector3(0, .77f, -.535f), .045f, .119f, .094f);
                        Round(Brass, new Vector3(0, .815f, -.535f), .313f, .019f, .012f);
                        Box(Brass, new Vector3(0, 1.127f, -.483f), new Vector3(.029f, .028f, .132f));
                        var shade = kit[Porcelain];
                        shade.Color = new Color(.082f, .363f, .248f);
                        shade.Box(o + r * new Vector3(0, 1.144f, -.375f), new Vector3(.382f, .135f, .175f), r, .047f);
                        shade.Color = Paper;
                        shade.Box(o + r * new Vector3(0, 1.081f, -.375f), new Vector3(.348f, .022f, .14f), r, .009f);
                        shade.Color = Color.white;
                        Round(Brass, new Vector3(.146f, .936f, -.353f), .145f, .005f, .005f);
                        Round(Brass, new Vector3(.146f, .915f, -.353f), .03f, .013f, .009f);
                    }
                    else Box(Steel, new Vector3(0, .85f, -.51f), new Vector3(.12f, .16f, .12f));
                    break;
                case "display":
                    foreach (float x in new[] { -.735f, .735f })
                        Box(Steel, new Vector3(x, .66f, 0), new Vector3(.044f, 1.32f, .66f));
                    for (int level = 0; level < 4; level++)
                    {
                        float y0 = .145f + level * .31f;
                        Box(Wood, new Vector3(0, y0, 0), new Vector3(1.45f, .045f, .64f));
                        for (int n = 0; n < 6; n++)
                        {
                            if ((n * 3 + level + d.Variant) % 7 == 0) continue;
                            float height = .115f + .04f * ((n + level) % 4);
                            float x = -.58f + n * .232f;
                            Box(FabricOf((level + n / 2 + d.Variant) % 6 + 1),
                                new Vector3(x, y0 + .023f + height / 2, .045f), new Vector3(.21f, height, .39f));
                            Box(Porcelain, new Vector3(x, y0 + .085f, .244f), new Vector3(.13f, .045f, .008f), 0);
                        }
                    }
                    break;
                case "workbench":
                case "trolley":
                {
                    bool cart = d.Kind == "trolley";
                    float hx = cart ? .45f : .785f, hz = cart ? .25f : .36f;
                    foreach (float x in new[] { -hx + .05f, hx - .05f })
                        foreach (float z in new[] { -hz + .05f, hz - .05f })
                        {
                            Box(Steel, new Vector3(x, .45f, z), new Vector3(.043f, .86f, .043f));
                            if (cart) Box(Trim, new Vector3(x, .047f, z), new Vector3(.082f, .094f, .082f), .032f, .3f);
                        }
                    foreach (float top in new[] { .22f, .83f })
                        Box(cart ? Porcelain : Wood, new Vector3(0, top, 0), new Vector3(2 * hx, .055f, 2 * hz));
                    Box(cart ? Porcelain : Steel, new Vector3(-hx * .4f, .945f, 0),
                        new Vector3(hx * .74f, .17f, hz * 1.4f), .01f, cart ? .92f : .42f);
                    Box(FabricOf(d.Variant + 1), new Vector3(.44f * hx, .905f, 0), new Vector3(.31f, .09f, .22f));
                    Box(FabricOf(d.Variant + 1), new Vector3(0, .366f, 0), new Vector3(hx, .235f, hz * 1.32f));
                    break;
                }
                case "prep":
                    CabinetBase(kit, o, r, d.Variant);
                    Box(Porcelain, new Vector3(0, .89f, 0), new Vector3(1.81f, .05f, .62f));
                    for (int n = -1; n <= 1; n++)
                    {
                        float x = n * .59f;
                        Box(Porcelain, new Vector3(x * .3f - .43f, .99f, -.08f), new Vector3(.13f, .15f, .13f), .028f);
                        Box(Wood, new Vector3(x * .3f - .43f, 1.075f, -.08f), new Vector3(.14f, .026f, .14f));
                    }
                    Box(Wood, new Vector3(.35f, .932f, 0), new Vector3(.56f, .034f, .32f));
                    break;
                case "kitchen":
                    CabinetBase(kit, o, r, d.Variant);
                    Scullery(kit, o, r);
                    if (WallSpace.Over(p, d.Kind, "", d.Floor, d.X, d.Z, d.Yaw, null, out _, out float wall) != WallFitting.None)
                        CabinetDoors(kit, o - r * Vector3.forward * wall, r, 3, 1.8f, 1.4f, 2.1f, (d.Variant ^ Frontage.Style(p)) & 7);
                    break;
                case "desk":
                    Box(Wood, new Vector3(0f, 0.73f, 0f), new Vector3(1.4f, 0.04f, 0.7f), 0.005f, 0.85f + 0.03f * (d.Variant % 4));
                    Box(Wood, new Vector3(-0.62f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.66f), 0.005f, 0.8f);
                    Box(Wood, new Vector3(0.62f, 0.36f, 0f), new Vector3(0.05f, 0.72f, 0.66f), 0.005f, 0.8f);
                    break;
                case "whiteboard":
                    Box(Porcelain, new Vector3(0f, 1.5f, 0f), new Vector3(2.0f, 1.1f, 0.04f), 0.005f, 1.05f);
                    Box(Steel, new Vector3(0f, 0.93f, 0.05f), new Vector3(2.0f, 0.04f, 0.08f), 0f, 0.8f);
                    break;
                case "shower":
                    Box(Porcelain, new Vector3(0, .065f, 0), new Vector3(.9f, .13f, .9f), .035f);
                    Box(Steel, new Vector3(0, .135f, 0), new Vector3(.12f, .01f, .12f), 0);
                    Box(Porcelain, new Vector3(0, 1.06f, -.425f), new Vector3(.9f, 2.08f, .05f));
                    Box(Steel, new Vector3(.1f, 1.42f, -.34f), new Vector3(.035f, 1.1f, .035f));
                    Box(Steel, new Vector3(.1f, 1.95f, -.2f), new Vector3(.035f, .035f, .32f));
                    Box(Steel, new Vector3(.1f, 1.92f, -.05f), new Vector3(.18f, .04f, .18f));
                    Box(Steel, new Vector3(.1f, .92f, -.34f), new Vector3(.28f, .075f, .09f));
                    if (p.Hillside)
                    {
                        Box(Steel, new Vector3(-.245f, 1.25f, -.319f), new Vector3(.302f, .026f, .17f));
                        for (int i = 0; i < 2; i++)
                        {
                            float x = -.31f + .137f * i;
                            Box(FabricOf(i + d.Variant), new Vector3(x, 1.35f, -.317f), new Vector3(.088f, .175f, .072f), .018f);
                            Box(Porcelain, new Vector3(x, 1.45f, -.317f), new Vector3(.054f, .026f, .048f));
                        }
                        Box(FabricOf(d.Variant), new Vector3(0, 1.76f, -.393f), new Vector3(.895f, .123f, .022f));
                    }
                    break;
                case "bathtub":
                    if (p.Hillside)
                    {
                        Box(Porcelain, new Vector3(0, .1f, 0), new Vector3(1.65f, .2f, .72f), .06f);
                        for (int i = -1; i <= 1; i += 2)
                        {
                            Box(Porcelain, new Vector3(0, .33f, i * .326f), new Vector3(1.7f, .54f, .095f), .032f);
                            Box(Porcelain, new Vector3(i * .77f, .33f, 0), new Vector3(.15f, .54f, .636f), .045f);
                        }
                        Round(Steel, new Vector3(-.62f, .2f, 0), .01f, .042f, .042f);
                        Round(Steel, new Vector3(-.76f, .596f, 0), .155f, .019f, .019f);
                        Box(Steel, new Vector3(-.685f, .75f, 0), new Vector3(.18f, .034f, .037f));
                        Box(FabricOf(d.Variant), new Vector3(.434f, .62f, .326f), new Vector3(.39f, .046f, .169f));
                        Box(FabricOf(d.Variant), new Vector3(.434f, .46f, .393f), new Vector3(.39f, .34f, .042f));
                    }
                    else
                    {
                        Box(Porcelain, new Vector3(0f, 0.3f, 0f), new Vector3(1.7f, 0.6f, 0.75f), 0.08f);
                        Box(Steel, new Vector3(0f, 0.58f, 0f), new Vector3(1.5f, 0.03f, 0.55f), 0f, 0.55f);
                    }
                    break;
                case "pew":
                    Box(Wood, new Vector3(0f, 0.45f, 0f), new Vector3(3.4f, 0.06f, 0.45f), 0.01f, 0.8f);
                    Box(Wood, new Vector3(0f, 0.75f, -0.2f), new Vector3(3.4f, 0.55f, 0.05f), 0.01f, 0.75f);
                    Box(Wood, new Vector3(-1.68f, 0.45f, 0f), new Vector3(0.06f, 0.9f, 0.5f), 0.01f, 0.7f);
                    Box(Wood, new Vector3(1.68f, 0.45f, 0f), new Vector3(0.06f, 0.9f, 0.5f), 0.01f, 0.7f);
                    break;
                case "altar":
                    Box(Mat(Surface.Stone, new Color(0.8f, 0.78f, 0.72f)), new Vector3(0f, 0.5f, 0f), new Vector3(2.2f, 1.0f, 0.9f), 0.03f);
                    Box(Mat(Surface.Fabric, new Color(0.85f, 0.82f, 0.74f)), new Vector3(0f, 1.01f, 0f), new Vector3(2.3f, 0.02f, 1.0f), 0f);
                    break;
                case "pallet":
                    Box(Wood, new Vector3(0f, 0.07f, 0f), new Vector3(1.2f, 0.14f, 1.0f), 0.01f, 0.8f);
                    Box(Mat(Surface.Fabric, new Color(0.72f, 0.66f, 0.54f)), new Vector3(0f, 0.6f, 0f), new Vector3(1.1f, 0.92f, 0.95f), 0.05f, 0.85f + 0.05f * (d.Variant % 3));
                    break;
                case "lift":
                    // Lift doors and a call panel on the wall (the lift itself is a fast way between floors).
                    Box(Steel, new Vector3(0f, 1.1f, 0.03f), new Vector3(1.3f, 2.2f, 0.05f), 0.005f, 0.95f);
                    Box(Steel, new Vector3(0f, 1.1f, 0.06f), new Vector3(0.02f, 2.15f, 0.02f), 0f, 0.6f);
                    Box(Trim, new Vector3(0f, 2.28f, 0.03f), new Vector3(1.5f, 0.18f, 0.06f), 0f, 0.9f);
                    Box(Steel, new Vector3(0.85f, 1.2f, 0.03f), new Vector3(0.12f, 0.25f, 0.03f), 0f, 0.7f);
                    break;
                case "table":
                case "dining":
                    Box(Wood, new Vector3(0f, 0.73f, 0f), new Vector3(1.4f, 0.05f, 0.8f), 0.01f);
                    foreach (float sx in new[] { -0.62f, 0.62f })
                        foreach (float sz in new[] { -0.33f, 0.33f })
                            Box(Wood, new Vector3(sx, 0.36f, sz), new Vector3(0.06f, 0.72f, 0.06f), 0.005f, 0.85f);
                    if (d.Kind == "dining" && p.DomesticRevision)
                    {
                        float ceiling = p.FloorHeight - p.SlabThickness;
                        Box(Steel, new Vector3(0, (ceiling + 2.25f) * .5f, 0), new Vector3(.018f, ceiling - 2.25f, .018f), 0);
                        if (p.Hillside)
                        {
                            Round(Steel, Vector3.up * (ceiling - .054f), .054f, .074f, .09f);
                            Round(FabricOf(d.Variant + 2), Vector3.up * 2.055f, .22f, .26f,
                                d.Variant % 2 == 0 ? .1f : .225f);
                            Round(LampGlass, Vector3.up * 2.047f, .018f, .246f, .258f);
                            Round(Steel, Vector3.up * 2.268f, .064f, .052f, .043f);
                        }
                        else
                        {
                            Box(FabricOf(d.Variant + 2), new Vector3(0, 2.17f, 0), new Vector3(.43f, .23f, .43f), .035f);
                            Box(LampGlass, new Vector3(0, 2.055f, 0), new Vector3(.39f, .024f, .39f), .01f);
                        }
                    }
                    if (d.Kind == "dining" && p.InteriorRevision == 3)
                    {
                        for (int seat = 0; seat < 2 + (d.Variant % 3); seat++)
                        {
                            float x = seat % 2 == 0 ? -.35f : .35f, z = seat < 2 ? -.21f : .21f;
                            Box(FabricOf(d.Variant + 1), new Vector3(x, .76f, z), new Vector3(.48f, .008f, .31f), 0);
                            if (p.Hillside)
                            {
                                Round(Porcelain, new Vector3(x, .766f, z), .024f, .097f, .119f);
                                Round(Trim, new Vector3(x + .18f, .766f, z), .112f, .035f, .042f);
                                Box(Steel, new Vector3(x - .153f, .771f, z), new Vector3(.014f, .009f, .172f), 0);
                                Box(Steel, new Vector3(x - .153f, .773f, z + .064f), new Vector3(.031f, .009f, .05f), 0);
                            }
                            else
                            {
                                Box(Porcelain, new Vector3(x, .778f, z), new Vector3(.24f, .025f, .24f), .012f);
                                Box(Porcelain, new Vector3(x + .18f, .822f, z), new Vector3(.082f, .116f, .082f), .02f);
                            }
                        }
                    }
                    if (d.Kind == "dining")
                        foreach (float sz in new[] { -0.65f, 0.65f })
                            foreach (float sx in new[] { -0.35f, 0.35f })
                            {
                                Chair(Box, new Vector3(sx, 0f, sz), sz > 0f ? 180f : 0f);
                                if (p.Hillside)
                                {
                                    Box(FabricOf(d.Variant + 1), new Vector3(sx, .49f, sz), new Vector3(.408f, .04f, .35f));
                                    Box(FabricOf(d.Variant + 1), new Vector3(sx, .742f, sz * 1.25f), new Vector3(.34f, .287f, .04f));
                                }
                            }
                    break;
                case "chair":
                    Chair(Box, Vector3.zero, 0f);
                    break;
                case "toilet":
                    Box(Porcelain, new Vector3(0f, 0.2f, 0.05f), new Vector3(0.38f, 0.4f, 0.5f), 0.08f);
                    Box(Porcelain, new Vector3(0f, 0.55f, -0.22f), new Vector3(0.42f, 0.35f, 0.16f), 0.03f);
                    if (p.Hillside)
                    {
                        Box(Steel, new Vector3(.1f, .732f, -.22f), new Vector3(.085f, .02f, .055f));
                        Box(Porcelain, new Vector3(0, .424f, .062f), new Vector3(.39f, .043f, .47f), .02f);
                    }
                    break;
                case "nightstand":
                    Box(Wood, new Vector3(0f, 0.27f, 0f), new Vector3(0.45f, 0.54f, 0.4f), 0.01f);
                    if (p.InteriorRevision == 3 || p.Hillside)
                    {
                        Box(Steel, new Vector3(0, .39f, .217f), new Vector3(.095f, .025f, .035f));
                        if ((d.Variant & 1) == 0)
                        {
                            Round(Steel, Vector3.up * .54f, .022f, .094f, .084f);
                            Round(Porcelain, Vector3.up * .562f, .089f, .063f, .077f);
                            Round(Porcelain, Vector3.up * .651f, .068f, .077f, .027f);
                            Round(Steel, Vector3.up * .719f, .078f, .023f, .023f);
                            Round(LampGlass, Vector3.up * .769f, .01f, .134f, .137f);
                            Round(FabricOf(d.Variant + 1), Vector3.up * .779f, .17f, .144f, .095f);
                            Round(Trim, Vector3.up * .949f, .01f, .098f, .098f);
                        }
                        else
                        {
                            Box(FabricOf(d.Variant), new Vector3(.02f, .565f, 0), new Vector3(.22f, .05f, .25f));
                            Box(Porcelain, new Vector3(.035f, .608f, -.02f), new Vector3(.16f, .036f, .23f));
                        }
                    }
                    break;
                case "rug":
                    Weave(kit[Linen], o + Vector3.up * .016f, r, 1.1f, .75f,
                        (Frontage.Style(p) ^ d.Variant) & 0x7fffffff, false);
                    break;
                case "mailboxes":
                    // Their middle is 20 cm out of the wall (BuildingPlans): they reach back to it.
                    Box(Steel, new Vector3(0f, 1.2f, -0.025f), new Vector3(1.2f, 0.8f, 0.35f), 0.01f);
                    for (int i = 0; i < 6; i++)
                        Box(Trim, new Vector3(-0.4f + (i % 3) * 0.4f, 1.0f + (i / 3) * 0.4f, 0.16f), new Vector3(0.34f, 0.32f, 0.02f), 0f, 0.85f);
                    break;
                case "bench":
                    Box(Wood, new Vector3(0f, 0.44f, 0f), new Vector3(1.6f, 0.06f, 0.42f));
                    Box(Steel, new Vector3(-0.7f, 0.22f, 0f), new Vector3(0.05f, 0.44f, 0.38f));
                    Box(Steel, new Vector3(0.7f, 0.22f, 0f), new Vector3(0.05f, 0.44f, 0.38f));
                    break;
                case "washer":
                    Box(Porcelain, new Vector3(0f, 0.43f, 0f), new Vector3(0.6f, 0.86f, 0.6f), 0.03f);
                    if (p.Hillside)
                    {
                        var rim = kit[Steel];
                        rim.Color = Color.white;
                        rim.Cylinder(o + r * new Vector3(0, .408f, .29f), o + r * new Vector3(0, .408f, .336f), .22f, .216f, 16);
                        var door = kit[Glass];
                        door.Color = Color.white;
                        door.Cylinder(o + r * new Vector3(0, .408f, .335f), o + r * new Vector3(0, .408f, .355f), .165f, .155f, 16);
                        Box(Trim, new Vector3(0, .753f, .309f), new Vector3(.549f, .127f, .024f));
                        Box(Steel, new Vector3(.18f, .753f, .334f), new Vector3(.103f, .08f, .031f), .01f, .6f);
                        Box(Glass, new Vector3(-.124f, .756f, .33f), new Vector3(.211f, .059f, .021f));
                        for (int i = 0; i < 2; i++)
                            Box(FabricOf(d.Variant + i), new Vector3(0, .9f + i * .079f, -.07f), new Vector3(.42f, .077f, .31f));
                    }
                    else Box(Steel, new Vector3(0f, 0.5f, 0.3f), new Vector3(0.36f, 0.36f, 0.02f), 0.01f, 0.6f);
                    break;
                case "shop_rack":
                    for (int i = 0; i < 3; i++) Box(Steel, new Vector3(0f, 0.25f + i * 0.5f, 0f), new Vector3(2.4f, 0.04f, 0.7f));
                    foreach (float sx in new[] { -1.15f, 1.15f })
                        Box(Steel, new Vector3(sx, 0.75f, 0f), new Vector3(0.05f, 1.5f, 0.7f), 0f, 0.8f);
                    break;
                case "coffee_table":
                    Box(Wood, new Vector3(0f, 0.42f, 0f), new Vector3(1.0f, 0.05f, 0.55f), 0.01f, 0.9f);
                    Box(Wood, new Vector3(0f, 0.12f, 0f), new Vector3(0.9f, 0.03f, 0.45f), 0.005f, 0.8f);
                    foreach (float sx in new[] { -0.44f, 0.44f })
                        foreach (float sz in new[] { -0.22f, 0.22f })
                            Box(Wood, new Vector3(sx, 0.2f, sz), new Vector3(0.05f, 0.4f, 0.05f), 0.005f, 0.85f);
                    Box(Porcelain, new Vector3(0.22f, 0.5f, 0.05f), new Vector3(0.12f, 0.1f, 0.12f), 0.02f, 0.75f);
                    if (p.Hillside)
                    {
                        Box(FabricOf(d.Variant + 3), new Vector3(-.24f, .467f, .025f), new Vector3(.235f, .042f, .312f));
                        Box(Porcelain, new Vector3(-.226f, .49f, .04f), new Vector3(.14f, .01f, .08f), 0);
                        Box(Steel, new Vector3(.067f, .459f, -.128f), new Vector3(.069f, .026f, .188f), .006f, .3f);
                    }
                    break;
                case "sideboard":
                    Box(Wood, new Vector3(0f, 0.4f, 0f), new Vector3(1.6f, 0.8f, 0.45f), 0.01f, 0.82f);
                    foreach (float sx in new[] { -0.4f, 0.4f })
                        Box(Trim, new Vector3(sx, 0.42f, 0.23f), new Vector3(0.74f, 0.6f, 0.01f), 0f, 0.7f);
                    Box(Porcelain, new Vector3(-0.5f, 0.92f, 0f), new Vector3(0.16f, 0.24f, 0.16f), 0.04f, 0.6f + 0.05f * (d.Variant % 4));
                    Box(Wood, new Vector3(0.35f, 0.97f, -0.12f), new Vector3(0.27f, 0.34f, 0.04f), 0.005f, 0.5f);
                    break;
                case "picture":
                {
                    // A framed landscape on the wall: sky over fields, a darker band of hills between.
                    Box(Wood, new Vector3(0f, 1.55f, 0.015f), new Vector3(0.92f, 0.7f, 0.03f), 0.005f, 0.55f + 0.1f * (d.Variant % 3));
                    MeshBuilder sky = kit[FabricOf(d.Variant + 3)];
                    sky.Color = new Color(1f, 1f, 1f, 0.95f);
                    sky.Box(o + r * new Vector3(0f, 1.69f, 0.032f), new Vector3(0.78f, 0.28f, 0.006f), r, 0f);
                    Box(FabricOf(d.Variant + 7), new Vector3(0f, 1.5f, 0.033f), new Vector3(0.78f, 0.1f, 0.006f), 0f, 0.55f);
                    Box(FabricOf(d.Variant), new Vector3(0f, 1.395f, 0.032f), new Vector3(0.78f, 0.17f, 0.006f), 0f, 0.85f);
                    break;
                }
                case "lamp":
                {
                    Box(Steel, new Vector3(0f, 0.015f, 0f), new Vector3(0.3f, 0.03f, 0.3f), 0.01f, 0.4f);
                    Box(Steel, new Vector3(0f, 0.78f, 0f), new Vector3(0.03f, 1.5f, 0.03f), 0f, 0.5f);
                    MeshBuilder shade = kit[Mat(Surface.Fabric, new Color(0.93f, 0.86f, 0.7f))];
                    shade.Color = new Color(0.9f + 0.03f * (d.Variant % 4), 0.9f, 0.85f, 0.95f);
                    shade.Box(o + r * new Vector3(0f, 1.55f, 0f), new Vector3(0.42f, 0.3f, 0.42f), r, 0.06f);
                    break;
                }
                case "coat_rack":
                    Box(Wood, new Vector3(0f, 1.72f, 0.02f), new Vector3(0.9f, 0.12f, 0.03f), 0.005f, 0.8f);
                    for (int i = 0; i < 4; i++) Box(Steel, new Vector3(-0.33f + i * 0.22f, 1.68f, 0.07f), new Vector3(0.03f, 0.03f, 0.08f), 0f, 0.5f);
                    Box(FabricOf(d.Variant), new Vector3(-0.22f, 1.25f, 0.1f), new Vector3(0.36f, 0.85f, 0.14f), 0.05f, 0.8f);
                    Box(FabricOf(d.Variant + 4), new Vector3(0.2f, 1.32f, 0.1f), new Vector3(0.32f, 0.7f, 0.13f), 0.05f, 0.75f);
                    break;
                default:
                    PublicPiece(kit, p, d);
                    break;
            }
        }

        private static void Chair(Action<M, Vector3, Vector3, float, float> box, Vector3 at, float yaw)
        {
            Quaternion r = Quaternion.Euler(0f, yaw, 0f);
            box(Wood, at + r * new Vector3(0f, 0.45f, 0f), new Vector3(0.44f, 0.05f, 0.44f), 0.01f, 1f);
            box(Wood, at + r * new Vector3(0f, 0.72f, -0.2f), new Vector3(0.44f, 0.5f, 0.04f), 0.01f, 0.9f);
            foreach (float sx in new[] { -0.19f, 0.19f })
                foreach (float sz in new[] { -0.19f, 0.19f })
                    box(Wood, at + r * new Vector3(sx, 0.22f, sz), new Vector3(0.04f, 0.45f, 0.04f), 0.005f, 0.85f);
        }

        // ------------------------------------------------------------ colliders

        internal static void Colliders(Transform t, BuildingPlan p, int only)
        {
            BoxList boxes = ColliderSpecs(p, only);
            var root = new GameObject("Colliders").transform;
            root.SetParent(t, false);
            for (int i = 0; i < boxes.Count; i++) boxes.Make(root, i);
        }

        /// <summary>The colliders of a building, or of one floor (no Unity objects: safe off the main thread).</summary>
        private static BoxList ColliderSpecs(BuildingPlan p, int only, HashSet<int> gone = null)
        {
            var boxes = new BoxList();
            float hx = p.Width * 0.5f, hz = p.Depth * 0.5f;
            for (int f = 0; f <= p.Floors; f++)
            {
                if (only >= 0 && f != only && !(f == p.Floors && only == p.Floors - 1)) continue;
                float top = p.FloorY(f), bottom = f == 0 ? -0.75f : top - p.SlabThickness;
                int i = 0;
                foreach (Rect r in Subtract(Rect.MinMaxRect(-hx, -hz, hx, hz), HolesOn(p, f)))
                {
                    int slab = boxes.Add($"Slab{f}_{i++}", new Vector3(r.center.x, (top + bottom) * 0.5f, r.center.y), new Vector3(r.width, top - bottom, r.height));
                    // Nobody is placed on, or routed over, the roof.
                    if (f == p.Floors) boxes.NotWalkable(slab);
                }
            }
            int n = 0;
            foreach (PlanWall w in p.Walls)
            {
                if (only >= 0 && w.Floor != only) continue;
                foreach (Piece pc in Pieces(p, w))
                {
                    WallBox(w, pc, 0f, w.Thickness, out Vector3 c, out Vector3 s);
                    int wall = boxes.Add("Wall" + n++, c, s);
                    if (pc.V1 >= p.RoofY + 0.1f) boxes.NotWalkable(wall); // parapet tops
                }
                foreach (PlanOpening o in w.Openings)
                {
                    if (o.Kind != PlanOpeningKind.Window) continue;
                    float floor = p.FloorY(w.Floor);
                    WallBox(w, new Piece { U0 = o.Center - o.Width * 0.5f, U1 = o.Center + o.Width * 0.5f, V0 = floor + o.Bottom, V1 = floor + o.Top }, 0f, 0.1f, out Vector3 c, out Vector3 s);
                    int pane = boxes.Add("Glass" + n++, c, s);
                    if (w.Exterior && PlanWindows.Of(p, w, o) is PlanWindow window) boxes.Pane(pane, window);
                }
            }
            foreach (PlanStair s in p.Stairs)
            {
                if (only >= 0 && s.FromFloor != only) continue;
                float run = Mathf.Abs(s.ZEnd - s.ZStart), dir = Mathf.Sign(s.ZEnd - s.ZStart);
                // The sloping surface must finish flush with the landing. Extending
                // through it leaves a raised lip right across the stair mouth.
                float len = Mathf.Sqrt(run * run + p.FloorHeight * p.FloorHeight);
                float angle = Mathf.Atan2(p.FloorHeight, run) * Mathf.Rad2Deg;
                float xa = Mathf.Min(s.X0, s.X1), xb = Mathf.Max(s.X0, s.X1);
                float y0 = p.FloorY(s.FromFloor);
                // The ramp's top surface runs through the step nosings, from floor to floor.
                Quaternion rot = Quaternion.Euler(dir > 0 ? -angle : angle, 0f, 0f);
                Vector3 normal = rot * Vector3.up;
                Vector3 mid = new Vector3((xa + xb) * 0.5f, y0 + p.FloorHeight * 0.5f, (s.ZStart + s.ZEnd) * 0.5f) - normal * 0.1f;
                boxes.Rotate(boxes.Add("Stair" + s.FromFloor, mid, new Vector3(xb - xa, 0.2f, len)), rot);
                float inner = p.Width * 0.5f - 0.35f;
                foreach (float x in new[] { xa, xb })
                {
                    if (Mathf.Abs(x) > inner) continue;
                    // Rails along the open sides of the flight: upright segments stepping up with it. (One
                    // tilted box would lean past the ends and squeeze the landings shut for the NavMesh.)
                    const float margin = 0.25f, seg = 0.6f;
                    int count = Mathf.Max(1, Mathf.CeilToInt((run - 2f * margin) / seg));
                    float step = (run - 2f * margin) / count;
                    for (int k = 0; k < count; k++)
                    {
                        float d0 = margin + k * step, d1 = d0 + step;
                        float h0 = p.FloorHeight * d0 / run, h1 = p.FloorHeight * d1 / run;
                        float bottom = y0 + h0 - 0.05f, top = y0 + h1 + 1.0f;
                        float zc = s.ZStart + dir * (d0 + d1) * 0.5f;
                        boxes.Add("StairRail", new Vector3(x, (bottom + top) * 0.5f, zc), new Vector3(0.06f, top - bottom, step));
                    }
                }
            }
            foreach (PlanRail r in p.Rails)
            {
                if (only >= 0 && r.Floor != only) continue;
                Vector3 a = new Vector3(r.X0, p.FloorY(r.Floor) + 0.5f, r.Z0), b = new Vector3(r.X1, p.FloorY(r.Floor) + 0.5f, r.Z1);
                Vector3 d = b - a;
                Vector3 size = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? new Vector3(Mathf.Abs(d.x), 1f, 0.06f) : new Vector3(0.06f, 1f, Mathf.Abs(d.z));
                boxes.Add("Rail", (a + b) * 0.5f, size);
            }
            for (int i = 0; i < p.Decor.Count; i++)
            {
                PlanDecor d = p.Decor[i];
                if ((only >= 0 && d.Floor != only) || (gone != null && gone.Contains(i))) continue;
                if (!d.TryBody(out var bounds)) continue;
                Vector3 size = new Vector3(bounds.X, bounds.Y, bounds.Z);
                int index = boxes.Add("Decor_" + d.Kind, new Vector3(d.X, p.FloorY(d.Floor) + size.y * 0.5f, d.Z), size);
                boxes.Rotate(index, Quaternion.Euler(0f, d.Yaw, 0f));
                if (d.TryVolume(out _)) boxes.Fit(index, d.Kind, p.Id, i);
            }
            return boxes;
        }

        private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.AddComponent<BoxCollider>().size = size;
            return go;
        }
    }
}
