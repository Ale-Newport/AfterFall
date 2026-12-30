using System.Collections.Generic;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Kesselmouth's buildings, merged per chunk: one mesh per material for every building of a chunk
    /// (terraces of brick houses with sash windows, chimneys and slate roofs; mansion blocks; glass
    /// towers; rendered semi-detached houses; corrugated dock sheds; churches with spires), plus one box
    /// collider per building under a single Not Walkable modifier (no NavMesh on roofs). Far away a
    /// chunk is drawn as a skyline of coloured boxes in one mesh. Colours vary by vertex colour, never by material.
    /// </summary>
    public static partial class CityMesher
    {
        private static Material Brick, Render, Stone, Casing, Slate, Tiles, Metal, Wood, Skyline, Paint, Lit, Glow, Display, Clear;
        private static Material FacadeBrick, FacadeRender, FacadeConcrete, FacadeStone;

        /// <summary>Makes the shared materials (main thread, before any preparation on workers).</summary>
        public static void Prepare()
        {
            if (Skyline != null) return;
            Brick = MaterialLibrary.Surface(Surface.Brick, Color.white);
            Render = MaterialLibrary.Surface(Surface.Plaster, Color.white);
            Stone = FlatRoof.Stone.Resolve();
            Casing = FlatRoof.Casing.Resolve();
            Slate = MaterialLibrary.Surface(Surface.Shingles, new Color(0.42f, 0.44f, 0.48f));
            Tiles = MaterialLibrary.Surface(Surface.Shingles, new Color(0.55f, 0.32f, 0.24f));
            Clear = MaterialLibrary.WindowGlass();
            Metal = PlanBuilder.Sheeting.Resolve();
            Wood = MaterialLibrary.Surface(Surface.Plain, Color.white, 0.2f);
            Skyline = MaterialLibrary.City(CitySurfaces.FacadeRender, CityLook.Windows);
            Paint = MaterialLibrary.Surface(Surface.PaintedMetal, Color.white, 0.35f, 0.3f);
            FacadeBrick = MaterialLibrary.City(CitySurfaces.FacadeBrick, CityLook.Windows);
            FacadeRender = MaterialLibrary.City(CitySurfaces.FacadeRender, CityLook.Windows);
            FacadeConcrete = MaterialLibrary.City(CitySurfaces.FacadeConcrete, CityLook.Windows);
            FacadeStone = MaterialLibrary.City(CitySurfaces.FacadeStone, CityLook.Windows);
            Lit = CityLights.Lamp;
            Display = MaterialLibrary.City(Surface.Plain, CityLook.Display);
            Glow = CityLights.StreetGlow;
        }

        private static Material FacadeFor(string facade)
        {
            switch (facade)
            {
                case "brick": return FacadeBrick;
                case "render": return FacadeRender;
                case "concrete": return FacadeConcrete;
                case "stone": return FacadeStone;
                default: return null;
            }
        }

        /// <summary>A chunk's buildings computed off the main thread, waiting to become meshes and colliders.</summary>
        public sealed class Prepared
        {
            internal Kit Kit;
            internal MeshBuilder Sky, SkyGlow;
            internal readonly List<(int Block, Vector3 Pos, Quaternion Rot, Vector3 Size)> Colliders = new List<(int, Vector3, Quaternion, Vector3)>();
            internal Vector3 Origin;
            internal string Name;

            /// <summary>The burnt-out cars of its streets, for the soot under them.</summary>
            internal List<Domain.Outbreak.DecorPiece> Burnt;
        }

        internal sealed class Kit
        {
            private readonly Dictionary<Material, MeshBuilder> _parts = new Dictionary<Material, MeshBuilder>();
            private readonly List<MeshBuilder> _all = new List<MeshBuilder>();

            /// <summary>Which triangles are a building's, mesh by mesh: they go while it stands for real (<see cref="Drawn"/>).</summary>
            internal readonly List<Run> Runs = new List<Run>();

            // Keep shells, colliders and entrances independent of the screen size of small trim.
            // One LOD group covers several buildings, with meshes prepared entirely on the worker.
            internal sealed class Cell
            {
                internal readonly MeshBuilder Close = new MeshBuilder(), Far = new MeshBuilder();
                internal readonly MeshBuilder Posts = new MeshBuilder(), Lenses = new MeshBuilder(), Signs = new MeshBuilder();
            }

            private const int CellSize = 128;
            private readonly Dictionary<(int, int), Cell> _trim = new Dictionary<(int, int), Cell>();

            internal Cell At(Vector3 position)
            {
                var key = (Mathf.FloorToInt(position.x / CellSize), Mathf.FloorToInt(position.z / CellSize));
                if (!_trim.TryGetValue(key, out var cell))
                {
                    _trim[key] = cell = new Cell();
                    _all.Add(cell.Close);
                    _all.Add(cell.Far);
                    _all.Add(cell.Posts);
                    _all.Add(cell.Lenses);
                    _all.Add(cell.Signs);
                }
                cell.Close.Matrix = cell.Far.Matrix = cell.Posts.Matrix = cell.Lenses.Matrix = cell.Signs.Matrix = Matrix;
                return cell;
            }

            // The matrix translation is in chunk space, just like the authoring point
            // of a placed kerb object. Keep the physics positions in Seats unchanged.
            internal Cell StreetCell => At(Matrix.GetColumn(3));

            internal void Front(Vector3 position, BuildingPlans.CityShape s, int style, Programme use, WallWindows windows)
            {
                Cell pair = At(position);
                Frontage.Accents(pair.Close, style, s.Width, s.Depth, s.TotalHeight, s.Floors, s.PitchedRoof, metro: true, hillside: true);
                HillsideArchitecture.Build(pair.Close, style, s.Width, s.Depth, s.TotalHeight, s.Floors, s.PitchedRoof, use, windows);
                // On the lowest quality this is what stands a block away: a house keeps its corners, bands, balconies and awning, a tower
                // its ribs, or a whole street would change its look as one walks towards it.
                Color wall = Frontage.Wall(s.Facade, style);
                Frontage.Accents(pair.Far, style, s.Width, s.Depth, s.TotalHeight, s.Floors, s.PitchedRoof, skyline: s.Floors < 9, metro: true, wall: wall, hillside: true);
                HillsideArchitecture.FromAfar(pair.Far, style, s.Width, s.Depth, s.TotalHeight, s.Floors, s.PitchedRoof, use, windows, wall);
            }

            /// <summary>The lamps a real light can stand in for, and where the chunk is (their state follows from their place).</summary>
            internal readonly List<StreetLamp> Lamps = new List<StreetLamp>();
            internal Vector3 Origin;

            internal readonly List<(Vector3 Center, Quaternion Rotation, Vector3 Size)> Seats = new List<(Vector3, Quaternion, Vector3)>();

            /// <summary>What of the street furniture stops people and the camera: the roof and the panes of the bus shelters.</summary>
            internal readonly List<(Vector3 Center, Quaternion Rotation, Vector3 Size)> Solids = new List<(Vector3, Quaternion, Vector3)>();
            public Matrix4x4 Matrix = Matrix4x4.identity;

            public MeshBuilder this[Material m]
            {
                get
                {
                    if (!_parts.TryGetValue(m, out MeshBuilder b))
                    {
                        _parts[m] = b = new MeshBuilder();
                        _all.Add(b);
                    }
                    b.Matrix = Matrix;
                    return b;
                }
            }

            /// <summary>What is drawn from here to <see cref="EndBlock"/> belongs to one building.</summary>
            internal void BeginBlock()
            {
                foreach (MeshBuilder b in _all) b.Mark = b.IndexCount;
            }

            internal void EndBlock(int block)
            {
                foreach (MeshBuilder b in _all)
                    if (b.IndexCount > b.Mark) Runs.Add(new Run { Block = block, In = b, From = b.Mark, Count = b.IndexCount - b.Mark });
            }

            /// <summary>The last of the work that needs no main thread.</summary>
            internal void Pack()
            {
                foreach (MeshBuilder b in _all) b.Pack();
            }

            internal void Recycle()
            {
                foreach (MeshBuilder b in _all) b.Recycle();
                Runs.Clear();
                Seats.Clear();
                Solids.Clear();
                Lamps.Clear();
                Matrix = Matrix4x4.identity;
            }

            /// <summary>Makes the renderers under <paramref name="parent"/>, one mesh at each step; <paramref name="drawn"/> gets the buildings in them.</summary>
            public IEnumerable<MeshBuilder> Spawn(Transform parent, string name, bool shadows, Drawn drawn)
            {
                foreach (var pair in _trim.Values)
                {
                    if (pair.Close.VertexCount == 0 && pair.Posts.VertexCount == 0) continue;
                    var cell = new GameObject("Street frontage") { layer = parent.gameObject.layer };
                    cell.transform.SetParent(parent, false);
                    // A crossing can be the only object in a cell. Include its posts
                    // when locating the group, independent of the building mix.
                    var near = new Renderer[(pair.Close.VertexCount > 0 ? 1 : 0) +
                        (pair.Posts.VertexCount > 0 ? 1 : 0) + (pair.Lenses.VertexCount > 0 ? 1 : 0) + (pair.Signs.VertexCount > 0 ? 1 : 0)];
                    int count = 0;
                    Bounds bounds = default;
                    for (int i = 0; i < 4; i++)
                    {
                        MeshBuilder builder = i == 0 ? pair.Close : i == 1 ? pair.Posts : i == 2 ? pair.Lenses : pair.Signs;
                        if (builder.VertexCount == 0) continue;
                        Material material = i == 0 ? Wood : i == 1 ? Paint : i == 2 ? Clear : Lit;
                        near[count] = Draw(cell.transform, i == 0 ? "Facade details" : i == 1 ? "Street posts" : i == 2 ? "Shelter glass" : "Signs", builder, material, i < 2, out Mesh mesh);
                        drawn.Add(this, builder, mesh);
                        if (count++ == 0) bounds = mesh.bounds;
                        else bounds.Encapsulate(mesh.bounds);
                        yield return builder;
                    }
                    var group = cell.AddComponent<LODGroup>();
                    // Do not draw the full street furniture of a distant 512 m chunk
                    // just because one building intersects the shadow frustum.
                    var high = new LOD(.98f, near);
                    if (pair.Far.VertexCount > 0)
                    {
                        Renderer far = Draw(cell.transform, "Rooflines and awnings", pair.Far, Wood, false, out Mesh mesh);
                        drawn.Add(this, pair.Far, mesh);
                        group.SetLODs(new[] { high, new LOD(0, new[] { far }) });
                    }
                    else group.SetLODs(new[] { high });
                    group.localReferencePoint = bounds.center;
                    group.size = CellSize;
                    if (pair.Far.VertexCount > 0) yield return pair.Far;
                }
                foreach (var kv in _parts)
                {
                    if (kv.Value.VertexCount == 0) continue;
                    Draw(parent, name + " " + kv.Key.name, kv.Value, kv.Key, shadows && kv.Key != Lit && kv.Key != Glow, out Mesh mesh);
                    drawn.Add(this, kv.Value, mesh);
                    yield return kv.Value;
                }
            }
        }

        /// <summary>A stretch of a mesh's triangles that belong to a building of the chunk, by its place in <see cref="ChunkContent.Blocks"/>.</summary>
        internal struct Run
        {
            public int Block, From, Count;
            public MeshBuilder In;
        }

        // The mesh leaves main memory at once: nothing reads it, and an upload put off would come all in one frame.
        private static Renderer Draw(Transform parent, string name, MeshBuilder builder, Material material, bool shadows, out Mesh mesh)
        {
            mesh = builder.Build(name);
            mesh.UploadMeshData(true);
            GameObject go = Shapes.Mesh(parent, name, mesh, material, Vector3.zero, null, shadows);
            go.layer = parent.gameObject.layer;
            return go.GetComponent<Renderer>();
        }

        private static Color Tone(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        private static float Hash(int seed, int i) => PropGeo.Hash(seed, i);

        /// <summary>
        /// The detailed buildings of a chunk (with colliders): every block drawn as the outside of its
        /// real building (BuildingPlans.ShapeOf: the same size, floors and facade, the facade texture's
        /// windows on the real windows' bay grid, a flat roof with a parapet and plant). Where one stands for
        /// real, built with its insides, <see cref="Drawn"/> takes it out. Geometry only, safe on a worker thread.
        /// </summary>
        internal static Prepared PrepareDetailed(ChunkContent c, Kit kit = null)
        {
            kit ??= new Kit();
            var prep = new Prepared { Kit = kit, Origin = new Vector3(c.MinX, 0f, c.MinZ), Name = $"City {c.X},{c.Z}" };
            kit.Origin = prep.Origin;
            for (int block = 0; block < c.Blocks.Count; block++)
            {
                PropPlacement p = c.Blocks[block];
                if (!BuildingPlans.IsCityBlock(p.Kind)) continue;
                BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(p);
                Afterfall.Core.Vec3 o = BuildingPlans.CityOrigin(p, shape);
                var pos = new Vector3(o.X, o.Y, o.Z) - prep.Origin;
                Quaternion rot = Quaternion.Euler(0f, p.Yaw, 0f);
                prep.Colliders.Add((block, pos + rot * new Vector3(0f, shape.TotalHeight * 0.5f - 0.75f, 0f), rot, new Vector3(shape.Width, shape.TotalHeight + 1.5f, shape.Depth)));
                kit.Matrix = Matrix4x4.TRS(pos, rot, Vector3.one);
                int style = Frontage.Style(p);
                var use = (Programme)(p.Variant >> 4);
                StreetFront front = BuildingPlans.FrontOf(p);
                // The shop and its sign light the pavement whether or not the real building has taken over.
                Shopfront.Spill(kit[Glow], kit.Lamps, front, style, shape.Depth);
                WallWindows windows = BuildingPlans.WindowsOf(p);
                kit.BeginBlock();
                Exterior(kit, shape, style, use, front, windows, p.Position.X * 7.1f + p.Position.Z * 3.3f, p.InteriorRevision >= 3);
                Kit.Cell cell = kit.At(pos);
                Shopfront.Build(cell.Close, cell.Signs, kit[Display], front, style, use, shape.Width, shape.Depth, p.InteriorRevision >= 5);
                bool dressed = Dressed(shape, use, p.InteriorRevision >= 3);
                int Leaf(float x) => StructureVisuals.VariantAt(Doorstep.Hinges(p, shape, x));
                Doorstep.FromAfar(cell.Close, front, style, shape.Width, shape.Depth, dressed, shape.HippedRoof ? p.GardenAt : (System.Func<float, float>)null, Leaf,
                    kit[FacadeFor(shape.Facade) ?? FacadeRender], x => WindowLamps.OfDoor(windows, front, style, WindowLamps.Office(shape.Kind, use), shape.Width, shape.Depth, x));
                HillsideArchitecture.DoorsFromAfar(cell.Far, front, style, shape.Width, shape.Depth, dressed, Leaf, Frontage.Wall(shape.Facade, style));
                Shopfront.Panes(kit[Display], front, style, shape.Width, shape.Depth);
                Shopfront.Far(cell.Far, front, style, use, shape.Width, shape.Depth, p.InteriorRevision >= 5);
                if (p.InteriorRevision >= 5) kit.Front(pos, shape, style, use, windows);
                else Frontage.Accents(kit[Wood], style, shape.Width, shape.Depth, shape.TotalHeight,
                    shape.Floors, shape.PitchedRoof, metro: p.InteriorRevision >= 4);
                kit.EndBlock(block);
            }
            foreach (RoadPath r in c.Streets) StreetFurniture(kit, r, prep.Origin);
            foreach (var side in c.StreetSides)
            {
                var p = side.Point;
                var at = new Vector3(p.X, p.Y, p.Z) - prep.Origin;
                kit.Matrix = Matrix4x4.TRS(at, Quaternion.Euler(0, side.Yaw, 0), Vector3.one);
                int seed = (int)(p.X * 29 + p.Z * 11);
                switch (side.Detail)
                {
                    case ChunkContent.Kerb.Tree: break; // drawn by StreetTrees
                    case ChunkContent.Kerb.Bin: Bin(kit.StreetCell.Posts, Hash(seed, 1)); break;
                    case ChunkContent.Kerb.Telephone: PhoneBox(kit.StreetCell); break;
                    case ChunkContent.Kerb.Bench:
                        Bench(kit.StreetCell, Hash(seed, 0));
                        kit.Seats.Add((kit.Matrix.MultiplyPoint3x4(new Vector3(0, .5f, 0)), kit.Matrix.rotation, new Vector3(1.6f, .45f, .46f)));
                        break;
                    case ChunkContent.Kerb.Planter: Planter(kit.At(at).Close, seed); break;
                    case ChunkContent.Kerb.Sign: Fingerpost(kit.At(at).Posts); break;
                    case ChunkContent.Kerb.Books:
                    case ChunkContent.Kerb.Repairs:
                    case ChunkContent.Kerb.Grocer:
                    case ChunkContent.Kerb.Cloth:
                    {
                        var cell = kit.At(at);
                        MarketStall.Build(cell.Close, side.Detail);
                        MarketStall.Build(cell.Far, side.Detail, distant: true);
                        StallLight(kit);
                        // Link only the matched pair in a square. Corner stalls stand alone.
                        if (side.Detail == ChunkContent.Kerb.Books || side.Detail == ChunkContent.Kerb.Grocer)
                        {
                            foreach (var next in c.StreetSides)
                            {
                                if (next.Point.X != p.X + 12 || next.Point.Z != p.Z || next.Yaw != side.Yaw) continue;
                                if (next.Detail != ChunkContent.Kerb.Repairs && next.Detail != ChunkContent.Kerb.Cloth) continue;
                                cell.Close.Matrix = Matrix4x4.identity;
                                var tie = new Vector3(1.58f, 0, side.Yaw == 0 ? .33f : -.33f);
                                var far = new Vector3(next.Point.X, next.Point.Y, next.Point.Z) - prep.Origin;
                                MarketStall.Garland(cell.Close, at + tie, far + new Vector3(-tie.x, 0, tie.z));
                                kit.Matrix = Matrix4x4.identity;
                                MarketStall.Bulbs(kit[Lit], at + tie, far + new Vector3(-tie.x, 0, tie.z));
                                break;
                            }
                        }
                        break;
                    }
                    case ChunkContent.Kerb.Signal:
                    {
                        var cell = kit.At(at);
                        Crossing(cell.Posts);
                        DistantCrossing(cell.Far);
                        break;
                    }
                    default:
                    {
                        var cell = kit.At(at);
                        Lamp(kit, cell);
                        if (c.Blocks.Count > 0 && c.Blocks[0].InteriorRevision >= 5 && seed % 3 == 0)
                            Pennant(cell.Posts, seed);
                        break;
                    }
                }
            }
            foreach (var (point, yaw) in c.TownLamps)
            {
                var at = new Vector3(point.X, point.Y, point.Z) - prep.Origin;
                kit.Matrix = Matrix4x4.TRS(at, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
                Lamp(kit, kit.At(at));
            }
            kit.Matrix = Matrix4x4.identity;
            return prep;
        }

        // Homes have painted heads and shutters at the windows of the front, and surrounds at their doors (PlanBuilder.Dressed).
        private static bool Dressed(BuildingPlans.CityShape s, Programme use, bool revised) =>
            FacadeFor(s.Facade) != null && revised && (use == Programme.Standard || use == Programme.Flats);

        /// <summary>A city building's outside in its own frame (origin at the middle of its base, front +Z).</summary>
        private static void Exterior(Kit kit, BuildingPlans.CityShape s, int style, Programme use, StreetFront ground, WallWindows windows, float seedF, bool revised)
        {
            int seed = Mathf.Abs((int)seedF);
            float top = s.TotalHeight;
            Material face = FacadeFor(s.Facade);
            if (face != null)
            {
                Facades.Walls(kit[face], Frontage.Finish(s.Facade, style), style, WindowLamps.Office(s.Kind, use), Dressed(s, use, revised), s.Width, s.Depth, -0.75f, top, ground, windows);
            }
            else
            {
                // A shed's corrugated cladding.
                MeshBuilder w = kit[Metal];
                w.Color = Color.white;
                w.Box(new Vector3(0f, top * 0.5f - 0.375f, 0f), new Vector3(s.Width, top + 0.75f, s.Depth));
            }
            if (windows != null && windows.Laid.Count > 0) LaidWindows(kit[face ?? FacadeRender], kit[Wood], kit.Matrix, s.Width, s.Depth, windows, -0.75f, top);
            if (s.PitchedRoof)
            {
                MeshBuilder gables = kit[s.Facade == "brick" ? Brick : Render];
                gables.Color = Frontage.Gable(s.Facade, style);
                HouseRoof.Build(kit[s.HippedRoof ? Tiles : Slate], kit[Brick], gables, kit[Wood], s.Width, s.Depth, top, s.HippedRoof, style & 7, true);
                return;
            }
            FlatRoof.Masonry(kit[Stone], s.Width, s.Depth, s.RoofY, top, Frontage.Finish(s.Facade, style));
            if (BuildingPlans.HasRoofPlant(s.Floors)) FlatRoof.Machinery(kit[Casing], s.Width, s.Depth, s.RoofY);
        }

        // A lamp post on the kerb of a street: the frame faces the road, Side is 1 on the right of the street's direction.
        private struct LampPost
        {
            public Matrix4x4 Frame;
            public Vector3 Kerb, Along, Right;
            public float Yaw, Side;
            public int Number, Seed;
        }

        private static IEnumerable<LampPost> LampPosts(RoadPath r, Vector3 origin)
        {
            if (r.Airside || r.FootOnly || (r.SourceWay != 0 && !r.HasPavements)) yield break;
            if (r.StreetClass == "loading" || r.StreetClass == "service") yield break;
            int n = 0;
            for (int s = 0; s + 1 < r.Points.Count; s++)
            {
                Vector3 a = new Vector3(r.Points[s].X, r.Points[s].Y, r.Points[s].Z) - origin, b = new Vector3(r.Points[s + 1].X, r.Points[s + 1].Y, r.Points[s + 1].Z) - origin;
                Vector3 dir = b - a;
                dir.y = 0f;
                float len = dir.magnitude;
                if (len < 24f) continue;
                dir /= len;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                int seed = Mathf.Abs(Mathf.RoundToInt(a.x * 5.3f + origin.x) * 17 + Mathf.RoundToInt(a.z * 2.9f + origin.z));
                // Clear of the junctions at both ends.
                for (float t = 12f; t < len - 12f; t += r.Width >= 11f ? 24f : 28f, n++)
                {
                    float side = (n & 1) == 0 ? 1f : -1f;
                    Vector3 kerb = Vector3.Lerp(a, b, t / len) + right * side * (r.Width * 0.5f + 0.5f);
                    float yaw = Mathf.Atan2(-right.x * side, -right.z * side) * Mathf.Rad2Deg; // facing the road
                    yield return new LampPost { Frame = Matrix4x4.TRS(kerb, Quaternion.Euler(0f, yaw, 0f), Vector3.one), Kerb = kerb, Along = dir, Right = right, Yaw = yaw, Side = side, Number = n, Seed = seed };
                }
            }
        }

        // The street lamps of a chunk too far off for its posts: at night they are what shows of its streets.
        private static MeshBuilder FarLamps(ChunkContent c, Vector3 origin)
        {
            var glow = new MeshBuilder();
            void Add(Matrix4x4 frame)
            {
                glow.Matrix = frame;
                LampLight(glow, origin, true);
            }
            foreach (RoadPath r in c.Streets)
                foreach (LampPost post in LampPosts(r, origin)) Add(post.Frame);
            foreach (var side in c.StreetSides)
                if (side.Detail == ChunkContent.Kerb.Lamp) Add(Matrix4x4.TRS(new Vector3(side.Point.X, side.Point.Y, side.Point.Z) - origin, Quaternion.Euler(0, side.Yaw, 0), Vector3.one));
            foreach (var (point, yaw) in c.TownLamps)
                Add(Matrix4x4.TRS(new Vector3(point.X, point.Y, point.Z) - origin, Quaternion.Euler(0f, yaw, 0f), Vector3.one));
            return glow;
        }

        /// <summary>
        /// Lamp posts along both pavements of a street, with bins, benches, and on the main roads bus
        /// shelters and telephone boxes. Render-only (people walk round them; nothing paths through them) but for the
        /// shelters, whose roofs would hang before the camera.
        /// </summary>
        private static void StreetFurniture(Kit kit, RoadPath r, Vector3 origin)
        {
            bool main = r.Width >= 11f;
            foreach (LampPost post in LampPosts(r, origin))
            {
                int n = post.Number;
                float side = post.Side, yaw = post.Yaw;
                Vector3 kerb = post.Kerb, right = post.Right;
                kit.Matrix = post.Frame;
                Lamp(kit, kit.At(kerb));
                float roll = Hash(post.Seed, n);
                Vector3 along = post.Along * (roll < 0.5f ? 3f : -3f);
                if (r.StreetClass == "parking") continue;
                if (main && n % 9 == 4)
                {
                    kit.Matrix = Matrix4x4.TRS(kerb + right * side * 1.3f + post.Along * 6f, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
                    Shelter(kit.StreetCell);
                    foreach (var (at, size) in ShelterSolids) kit.Solids.Add((kit.Matrix.MultiplyPoint3x4(at), kit.Matrix.rotation, size));
                    kit.Seats.Add((kit.Matrix.MultiplyPoint3x4(new Vector3(0, .5f, -.5f)), kit.Matrix.rotation, new Vector3(2.8f, .42f, .35f)));
                }
                else if (main && n % 13 == 7)
                {
                    kit.Matrix = Matrix4x4.TRS(kerb + right * side * 1.4f + along, Quaternion.Euler(0f, yaw + 180f, 0f), Vector3.one);
                    PhoneBox(kit.StreetCell);
                }
                else if (n % 4 == 2)
                {
                    kit.Matrix = Matrix4x4.TRS(kerb + right * side * 1.1f + along, Quaternion.Euler(0f, yaw, 0f), Vector3.one);
                    Bench(kit.StreetCell, roll);
                    kit.Seats.Add((kit.Matrix.MultiplyPoint3x4(new Vector3(0, .5f, 0)), kit.Matrix.rotation, new Vector3(1.6f, .45f, .46f)));
                }
                else if (n % 3 == 1)
                {
                    kit.Matrix = Matrix4x4.TRS(kerb + right * side * 0.2f + along * 0.6f, Quaternion.Euler(0f, yaw + roll * 90f, 0f), Vector3.one);
                    Bin(kit.StreetCell.Posts, roll);
                }
            }
            kit.Matrix = Matrix4x4.identity;
        }

        private static readonly Color LampGreen = new Color(0.03f, 0.06f, 0.045f), BinGreen = new Color(0.025f, 0.07f, 0.04f), Grey = new Color(0.22f, 0.23f, 0.23f);

        /// <summary>A street lamp, local +Z towards the road: a tapered post and an arm with its lantern over the kerb.</summary>
        private static void Lamp(Kit kit, Kit.Cell cell)
        {
            cell.Far.Color = LampGreen;
            cell.Far.Box(new Vector3(0, 3.1f, 0), new Vector3(.14f, 6.2f, .14f));
            cell.Far.Box(new Vector3(0, 6.15f, .72f), new Vector3(.22f, .16f, 1.53f));
            MeshBuilder p = cell.Posts;
            p.Color = LampGreen;
            p.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.5f, 0f), 0.16f, 0.12f, 8);
            p.Cylinder(new Vector3(0f, 0.5f, 0f), new Vector3(0f, 6.2f, 0f), 0.08f, 0.055f, 6);
            p.Cylinder(new Vector3(0f, 6.1f, 0f), new Vector3(0f, 6.25f, 1.1f), 0.04f, 0.035f, 5);
            p.Box(new Vector3(0f, 6.18f, 1.25f), new Vector3(0.36f, 0.12f, 0.55f));
            // The lens and its light are drawn whatever the distance: at night the lamps are the street.
            float code = LampLight(kit[Glow], kit.Origin);
            MeshBuilder lens = kit[Lit];
            lens.Color = new Color(1f, 0.78f, 0.5f, code);
            lens.Box(new Vector3(0f, 6.08f, 1.25f), new Vector3(0.28f, 0.08f, 0.45f));
            kit.Lamps.Add(new StreetLamp
            {
                Position = kit.Matrix.MultiplyPoint3x4(new Vector3(0f, 6f, 1.25f)), Towards = kit.Matrix.MultiplyVector(Vector3.forward),
                Colour = Sodium, Code = code, Kind = LampKind.Post
            });
        }

        // The two lanterns of a market stall, burning while the market is open, and the light they give.
        private static void StallLight(Kit kit)
        {
            MeshBuilder lens = kit[Lit], glow = kit[Glow];
            for (int side = -1; side <= 1; side += 2)
            {
                lens.Color = new Color(1f, 0.74f, 0.42f, CityLights.Evening);
                lens.Box(new Vector3(side * 1.29f, 1.95f, 0.31f), new Vector3(0.155f, 0.12f, 0.155f));
                glow.Color = new Color(1f, 0.6f, 0.26f, CityLights.Evening);
                glow.Halo(new Vector3(side * 1.29f, 1.95f, 0.31f), Vector3.down, 0.5f);
            }
            glow.Color = new Color(0.9f, 0.55f, 0.25f, CityLights.Evening);
            glow.LightPool(new Vector3(0f, 0.08f, 1f), Vector3.right * 3.4f, Vector3.forward * 2.6f);
            kit.Lamps.Add(new StreetLamp
            {
                Position = kit.Matrix.MultiplyPoint3x4(new Vector3(0f, 2.3f, 0.1f)), Towards = kit.Matrix.MultiplyVector(Vector3.forward),
                Colour = new Color(1f, 0.74f, 0.44f), Code = CityLights.Evening, Kind = LampKind.Stall
            });
        }

        private static readonly Color Sodium = new Color(1f, 0.7f, 0.4f);

        // The halo and the light on the road of the lamp at the builder's matrix. Returns the lamp's code.
        private static float LampLight(MeshBuilder glow, Vector3 origin, bool far = false)
        {
            Vector4 at = glow.Matrix.GetColumn(3);
            int seed = Mathf.RoundToInt((at.x + origin.x) * 2f) * 7919 + Mathf.RoundToInt((at.z + origin.z) * 2f);
            float code = CityLights.StreetLampCode(Hash(seed, 11), Hash(seed, 12));
            glow.Color = new Color(Sodium.r, Sodium.g * 0.94f, Sodium.b * 0.85f, code);
            glow.Halo(new Vector3(0f, 6f, 1.25f), Vector3.down, 0.95f);
            if (!far) glow.LightPool(new Vector3(0f, 0.06f, 2.6f), Vector3.right * 9f, Vector3.forward * 7.5f);
            return code;
        }

        private static void Crossing(MeshBuilder m)
        {
            // Active lenses and pedestrian aspects are attached by JunctionLights on the main thread.
            // The crossing slopes with the graded city centre. Keep the road surface clear.
            m.Color = new Color(.094f, .105f, .095f);
            m.Cylinder(Vector3.down * .22f, Vector3.up * 5.55f, .13f, .092f, 8);
            m.Cylinder(Vector3.up * 5.48f, new Vector3(5.27f, 5.48f, 0), .11f, .073f, 8);
            m.Cylinder(Vector3.up * 4.34f, new Vector3(2.34f, 5.48f, 0), .064f, .045f, 6);
            void Lights(float x, float y)
            {
                m.Color = new Color(.32f, .19f, .045f);
                m.Box(new Vector3(x, y, .17f), new Vector3(.52f, 1.31f, .38f), bevel: .035f);
                for (int i = 0; i < 3; i++)
                {
                    var lens = new Vector3(x, y + (1 - i) * .39f, .37f);
                    m.Color = new Color(.038f, .04f, .038f);
                    m.Box(lens + new Vector3(0, .17f, .06f), new Vector3(.36f, .047f, .26f));
                    m.Color = new Color(.045f, .05f, .043f);
                    m.Cylinder(lens, lens + Vector3.forward * .035f, .14f, .14f, 10);
                }
            }
            Lights(0, 3.13f);
            Lights(4.95f, 5.25f);
            m.Color = new Color(.09f, .095f, .09f);
            m.Cylinder(new Vector3(13.24f, -.15f, 0), new Vector3(13.24f, 2.35f, 0), .075f, .06f, 8);
            foreach (float x in new[] { 0f, 13.24f })
                m.Box(new Vector3(x, 2.05f, 0), new Vector3(.3f, .49f, .49f), bevel: .024f);
        }

        // Keep the traffic controller, signal aspects and walk phase independent
        // of the render LOD. At distance the posts need only silhouette geometry.
        private static void DistantCrossing(MeshBuilder m)
        {
            m.Color = new Color(.094f, .105f, .095f);
            m.Box(new Vector3(0, 2.67f, 0), new Vector3(.2f, 5.78f, .2f));
            m.Box(new Vector3(2.64f, 5.48f, 0), new Vector3(5.28f, .18f, .18f));
            m.Box(new Vector3(13.24f, 1.1f, 0), new Vector3(.15f, 2.5f, .15f));
            m.Color = new Color(.32f, .19f, .045f);
            m.Box(new Vector3(0, 3.13f, .17f), new Vector3(.52f, 1.31f, .38f));
            m.Box(new Vector3(4.95f, 5.25f, .17f), new Vector3(.52f, 1.31f, .38f));
        }

        private static void Pennant(MeshBuilder m, int seed)
        {
            m.Color = LampGreen;
            m.Box(new Vector3(-.52f, 4.96f, 0), new Vector3(1.2f, .06f, .06f));
            m.Color = (seed & 1) == 1 ? new Color(.018f, .18f, .17f) : new Color(.41f, .08f, .036f);
            m.Box(new Vector3(-.6f, 4.04f, 0), new Vector3(.84f, 1.82f, .035f));
            m.Color = new Color(.83f, .72f, .53f);
            m.Box(new Vector3(-.6f, 4.2f, 0), new Vector3(.45f, .45f, .046f), Quaternion.Euler(0, 0, 45));
            m.Box(new Vector3(-.6f, 3.44f, 0), new Vector3(.85f, .09f, .045f));
        }

        private static void Planter(MeshBuilder m, int seed)
        {
            m.Color = new Color(.4f, .33f, .25f);
            m.Box(new Vector3(0, .21f, 0), new Vector3(1.7f, .54f, .73f), bevel: .053f);
            m.Color = new Color(.18f, .11f, .076f);
            m.Box(new Vector3(0, .48f, 0), new Vector3(1.58f, .08f, .61f));
            MeshFactory.PlanterPlants(m, seed, .5f);
        }

        private static void Fingerpost(MeshBuilder m)
        {
            m.Color = LampGreen;
            m.Cylinder(Vector3.down * .1f, Vector3.up * 3, .07f, .045f, 6);
            for (int n = 0; n < 2; n++)
            {
                Quaternion rot = Quaternion.Euler(0, 90 * n, 0);
                var centre = new Vector3(0, 2.48f + n * .32f, 0);
                m.Color = new Color(.78f, .72f, .57f);
                m.Box(centre, new Vector3(1.42f, .29f, .104f), rot);
                m.Color = new Color(.062f, .18f, .14f);
                m.Box(centre, new Vector3(1.37f, .24f, .112f), rot);
                m.Color = new Color(.78f, .72f, .57f);
                m.Box(centre, new Vector3(.68f, .046f, .12f), rot);
                m.Box(centre + rot * Vector3.right * .45f, new Vector3(.14f, .14f, .12f), rot * Quaternion.Euler(0, 0, 45));
            }
        }

        private static void Bin(MeshBuilder p, float roll)
        {
            p.Color = Tone(BinGreen, 0.85f + roll * 0.3f);
            p.Cylinder(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.85f, 0f), 0.27f, 0.3f, 10);
            p.Color = Grey;
            p.Cylinder(new Vector3(0f, 0.85f, 0f), new Vector3(0f, 0.95f, 0f), 0.32f, 0.26f, 10);
        }

        /// <summary>A park bench facing the road (+Z): two cast frames and timber slats.</summary>
        private static void Bench(Kit.Cell cell, float roll)
        {
            MeshBuilder p = cell.Posts;
            p.Color = LampGreen;
            for (int s = -1; s <= 1; s += 2)
            {
                p.Box(new Vector3(s * 0.72f, 0.22f, 0.05f), new Vector3(0.06f, 0.44f, 0.5f));
                p.Box(new Vector3(s * 0.72f, 0.62f, -0.2f), new Vector3(0.06f, 0.5f, 0.06f), Quaternion.Euler(-12f, 0f, 0f));
            }
            MeshBuilder w = cell.Close;
            w.Color = Tone(new Color(0.26f, 0.16f, 0.09f), 0.85f + roll * 0.3f);
            for (int i = 0; i < 3; i++) w.Box(new Vector3(0f, 0.45f, -0.12f + i * 0.14f), new Vector3(1.6f, 0.04f, 0.11f));
            for (int i = 0; i < 2; i++) w.Box(new Vector3(0f, 0.62f + i * 0.17f, -0.24f - i * 0.035f), new Vector3(1.6f, 0.11f, 0.035f), Quaternion.Euler(-12f, 0f, 0f));
        }

        /// <summary>Roof, back and sides of a bus shelter, which is open to the road (+Z) over its whole width.</summary>
        private static readonly (Vector3 At, Vector3 Size)[] ShelterSolids =
        {
            (new Vector3(0f, 2.55f, 0f), new Vector3(3.9f, 0.12f, 1.7f)), (new Vector3(0f, 1.25f, -0.7f), new Vector3(3.68f, 2.5f, 0.1f)),
            (new Vector3(-1.8f, 1.25f, 0f), new Vector3(0.1f, 2.5f, 1.48f)), (new Vector3(1.8f, 1.25f, 0f), new Vector3(0.1f, 2.5f, 1.48f))
        };

        /// <summary>A bus shelter, open towards the road (+Z): a steel frame, glass back and sides, a flat roof and a seat.</summary>
        private static void Shelter(Kit.Cell cell)
        {
            MeshBuilder p = cell.Posts;
            p.Color = Grey;
            foreach (float x in new[] { -1.8f, 1.8f })
                foreach (float z in new[] { -0.7f, 0.7f })
                    p.Box(new Vector3(x, 1.25f, z), new Vector3(0.08f, 2.5f, 0.08f));
            p.Box(new Vector3(0f, 2.55f, 0f), new Vector3(3.9f, 0.1f, 1.7f));
            p.Box(new Vector3(0f, 0.5f, -0.5f), new Vector3(2.8f, 0.05f, 0.35f));
            MeshBuilder g = cell.Lenses;
            g.Color = Dusty;
            ClearPane(g, new Vector3(0f, 1.3f, -0.7f), new Vector3(1.76f, 0f, 0f), 1.1f);
            ClearPane(g, new Vector3(-1.8f, 1.3f, 0f), new Vector3(0f, 0f, 0.66f), 1.1f);
            ClearPane(g, new Vector3(1.8f, 1.3f, 0f), new Vector3(0f, 0f, 0.66f), 1.1f);
        }

        /// <summary>Red says how clean a pane is (HousePane.shader): dust on it keeps clear glass from looking like none.</summary>
        private static readonly Color Dusty = new Color(0.8f, 0.8f, 0.8f);

        /// <summary>Clear glass seen from both sides: its middle, from there to one of its upright edges, and half its height.</summary>
        private static void ClearPane(MeshBuilder g, Vector3 middle, Vector3 aside, float half)
        {
            Vector3 up = Vector3.up * half, through = Vector3.Cross(aside, Vector3.up);
            for (int s = -1; s <= 1; s += 2) g.Face(middle - through * s, middle - aside - up, middle + aside - up, middle + aside + up, middle - aside + up);
        }

        /// <summary>A telephone box, its door on +Z: a red frame glazed on all sides, and the telephone on a board at the back.</summary>
        private static void PhoneBox(Kit.Cell cell)
        {
            MeshBuilder p = cell.Posts;
            p.Color = new Color(0.42f, 0.02f, 0.015f);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    p.Box(new Vector3(sx * 0.45f, 1.25f, sz * 0.45f), new Vector3(0.1f, 2.5f, 0.1f));
            p.Box(new Vector3(0f, 2.55f, 0f), new Vector3(1.05f, 0.2f, 1.05f));
            p.Box(new Vector3(0f, 2.72f, 0f), new Vector3(0.9f, 0.14f, 0.9f));
            p.Box(new Vector3(0f, 0.05f, 0f), new Vector3(1.05f, 0.1f, 1.05f));
            p.Color = new Color(0.2f, 0.2f, 0.19f);
            p.Box(new Vector3(0f, 1.3f, -0.42f), new Vector3(0.42f, 1f, 0.03f));
            p.Box(new Vector3(0f, 0.88f, -0.32f), new Vector3(0.56f, 0.03f, 0.2f));
            // The telephone with the receiver on its hook beside it.
            p.Color = new Color(0.015f, 0.015f, 0.016f);
            p.Box(new Vector3(0.05f, 1.42f, -0.35f), new Vector3(0.21f, 0.32f, 0.11f));
            p.Box(new Vector3(-0.12f, 1.44f, -0.35f), new Vector3(0.055f, 0.24f, 0.07f));
            MeshBuilder g = cell.Lenses;
            g.Color = Dusty;
            for (int s = -1; s <= 1; s += 2)
            {
                ClearPane(g, new Vector3(0f, 1.275f, s * 0.45f), new Vector3(0.4f, 0f, 0f), 1.175f);
                ClearPane(g, new Vector3(s * 0.45f, 1.275f, 0f), new Vector3(0f, 0f, 0.4f), 1.175f);
            }
        }

        /// <summary>The chunk's buildings as plain boxes in one mesh, for the skyline far away (worker thread): the real buildings' sizes.</summary>
        public static Prepared PrepareSkyline(ChunkContent c) => PrepareSkyline(c, new MeshBuilder());

        internal static Prepared PrepareSkyline(ChunkContent c, MeshBuilder mb)
        {
            var prep = new Prepared { Sky = mb, Origin = new Vector3(c.MinX, 0f, c.MinZ), Name = $"Skyline {c.X},{c.Z}" };
            foreach (PropPlacement p in c.Blocks)
            {
                if (!BuildingPlans.IsCityBlock(p.Kind)) continue;
                BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(p);
                Afterfall.Core.Vec3 o = BuildingPlans.CityOrigin(p, shape);
                var pos = new Vector3(o.X, o.Y, o.Z) - prep.Origin;
                mb.Matrix = Matrix4x4.TRS(pos, Quaternion.Euler(0f, p.Yaw, 0f), Vector3.one);
                int style = Frontage.Style(p);
                var use = (Programme)(p.Variant >> 4);
                float h = shape.TotalHeight;
                if (FacadeFor(shape.Facade) != null)
                {
                    Facades.FarWalls(mb, Frontage.Finish(shape.Facade, style), style, WindowLamps.Office(shape.Kind, use), shape.Width, shape.Depth, -2f, h, shape.PaintedWindows);
                    if (!shape.PitchedRoof)
                    {
                        float x = shape.Width * 0.5f, z = shape.Depth * 0.5f;
                        mb.Color = new Color(0.22f, 0.22f, 0.22f);
                        mb.Quad(new Vector3(-x, h, -z), new Vector3(-x, h, z), new Vector3(x, h, z), new Vector3(x, h, -z));
                    }
                }
                else
                {
                    mb.Color = Tone(Frontage.Finish(shape.Facade, style), 0.72f);
                    mb.Box(new Vector3(0f, h * 0.5f - 1f, 0f), new Vector3(shape.Width, h + 2f, shape.Depth));
                }
                if (shape.PitchedRoof) HouseRoof.Build(mb, mb, mb, mb, shape.Width, shape.Depth, h, shape.HippedRoof, style & 7, false);
                else if (shape.Floors >= 10)
                    Frontage.Accents(mb, style, shape.Width, shape.Depth, h, shape.Floors, false, true, p.InteriorRevision >= 4);
                if (p.InteriorRevision >= 5)
                    HillsideArchitecture.Build(mb, style, shape.Width, shape.Depth, h, shape.Floors,
                        shape.PitchedRoof, use, null, true);
            }
            prep.SkyGlow = FarLamps(c, prep.Origin);
            mb.Pack();
            prep.SkyGlow.Pack();
            return prep;
        }

        // Separate lifetime from the meshes. Only what stands for real can change until this
        // descriptor leaves the detail radius. Never detach the modifier from its children.
        internal sealed class Obstacles
        {
            private readonly GameObject _root;
            private readonly Dictionary<int, BoxCollider> _boxes = new Dictionary<int, BoxCollider>();

            public Obstacles(Prepared prep, Transform parent)
            {
                _root = new GameObject("Block colliders");
                _root.transform.SetParent(parent, false);
                _root.transform.localPosition = prep.Origin;
                Shapes.NotWalkable(_root);
                foreach (var spec in prep.Colliders)
                {
                    var block = new GameObject("B");
                    block.transform.SetParent(_root.transform, false);
                    block.transform.SetLocalPositionAndRotation(spec.Pos, spec.Rot);
                    var box = block.AddComponent<BoxCollider>();
                    box.size = spec.Size;
                    _boxes[spec.Block] = box;
                }
                foreach (var (center, rotation, size) in prep.Kit.Solids)
                {
                    var solid = new GameObject("Shelter");
                    solid.transform.SetParent(_root.transform, false);
                    solid.transform.SetLocalPositionAndRotation(center, rotation);
                    solid.AddComponent<BoxCollider>().size = size;
                }
                Shapes.SetLayerRecursive(_root, Layers.Prop);
                foreach (var seat in prep.Kit.Seats)
                    FittingView.Seat(_root.transform, seat.Center, seat.Rotation, seat.Size);
            }

            /// <summary>Whether a building's stand-in is in the way; false while the building stands for real.</summary>
            public void Show(int block, bool shown)
            {
                if (_boxes.TryGetValue(block, out BoxCollider box) && box.enabled != shown) box.enabled = shown;
            }

            public void Release() => Object.Destroy(_root);
        }

        /// <summary>
        /// A chunk's detailed meshes as they are drawn. A building that stands for real is taken out by blanking its triangles in
        /// the index buffers, and put back by writing them there again: neither works out or uploads anything else.
        /// </summary>
        internal sealed class Drawn
        {
            private struct Part
            {
                public Mesh Mesh;

                /// <summary>The index buffer as it is on the graphics card; one of the two is empty.</summary>
                public ushort[] Narrow;
                public int[] Wide;
                public int Count;

                /// <summary>The frame it was made in.</summary>
                public int Made;
            }

            private struct Stretch
            {
                public int Block, Part, From, Count;

                /// <summary>What belongs there, while it is blank.</summary>
                public int[] Hidden;

                /// <summary>The graphics card does not know yet.</summary>
                public bool Late;
            }

            /// <summary>
            /// Frames until the index buffer of a new mesh may be written to: before the first upload has gone through, Metal copies
            /// from memory that is not there, and the game is gone.
            /// </summary>
            private const int Settling = 3;

            private readonly List<Part> _parts = new List<Part>();
            private readonly List<Stretch> _stretches = new List<Stretch>();
            private bool _late;

            /// <summary>Whether all of its meshes may be written to.</summary>
            internal bool Settled => _parts.Count == 0 || Time.frameCount - _parts[_parts.Count - 1].Made >= Settling;

            /// <summary>Keeps the index buffer of a mesh just built, if buildings of the chunk are in it.</summary>
            internal void Add(Kit kit, MeshBuilder builder, Mesh mesh)
            {
                int count = builder.IndexCount, before = _stretches.Count;
                foreach (Run r in kit.Runs)
                    if (ReferenceEquals(r.In, builder)) _stretches.Add(new Stretch { Block = r.Block, Part = _parts.Count, From = r.From, Count = r.Count });
                if (_stretches.Count == before) return;
                builder.HandOver(out ushort[] narrow, out int[] wide);
                _parts.Add(new Part { Mesh = mesh, Narrow = narrow, Wide = wide, Count = count, Made = Time.frameCount });
            }

            /// <summary>Shows or hides a building, in this frame unless its mesh is brand new (<see cref="CatchUp"/>).</summary>
            public void Show(int block, bool shown)
            {
                for (int i = 0; i < _stretches.Count; i++)
                {
                    Stretch s = _stretches[i];
                    if (s.Block != block || s.Hidden == null == shown) continue;
                    Part p = _parts[s.Part];
                    bool wide = p.Wide.Length > 0;
                    if (shown)
                    {
                        for (int k = 0; k < s.Count; k++)
                            if (wide) p.Wide[s.From + k] = s.Hidden[k];
                            else p.Narrow[s.From + k] = (ushort)s.Hidden[k];
                        MeshBuffers.Return(ref s.Hidden);
                        s.Hidden = null;
                    }
                    else
                    {
                        s.Hidden = MeshBuffers.Rent<int>(s.Count);
                        for (int k = 0; k < s.Count; k++) s.Hidden[k] = wide ? p.Wide[s.From + k] : p.Narrow[s.From + k];
                        if (wide) System.Array.Clear(p.Wide, s.From, s.Count);
                        else System.Array.Clear(p.Narrow, s.From, s.Count);
                    }
                    s.Late = Time.frameCount - p.Made < Settling;
                    _late |= s.Late;
                    _stretches[i] = s;
                    if (!s.Late) Write(s);
                }
            }

            /// <summary>Does what <see cref="Show"/> had to put off (every frame).</summary>
            public void CatchUp()
            {
                if (!_late || !Settled) return;
                _late = false;
                for (int i = 0; i < _stretches.Count; i++)
                {
                    Stretch s = _stretches[i];
                    if (!s.Late) continue;
                    s.Late = false;
                    _stretches[i] = s;
                    Write(s);
                }
            }

            // Graphics cards take whole words: two narrow indices at a time.
            private void Write(in Stretch s)
            {
                Part p = _parts[s.Part];
                int from = s.From & ~1, count = Mathf.Min(p.Count, (s.From + s.Count + 1) & ~1) - from;
                using GraphicsBuffer buffer = p.Mesh.GetIndexBuffer();
                if (p.Wide.Length > 0) buffer.SetData(p.Wide, from, from, count);
                else buffer.SetData(p.Narrow, from, from, count);
            }

            /// <summary>Gives its arrays back. The meshes belong to the chunk's object.</summary>
            public void Release()
            {
                foreach (Part part in _parts)
                {
                    Part p = part;
                    MeshBuffers.Return(ref p.Narrow);
                    MeshBuffers.Return(ref p.Wide);
                }
                for (int i = 0; i < _stretches.Count; i++)
                {
                    int[] hidden = _stretches[i].Hidden;
                    if (hidden != null) MeshBuffers.Return(ref hidden);
                }
                _parts.Clear();
                _stretches.Clear();
            }
        }

        /// <summary>
        /// Prepared geometry on its way to becoming a chunk's meshes and renderers, one mesh at a time (main thread). Nothing of it is
        /// seen until all of it is there.
        /// </summary>
        internal sealed class Raising
        {
            private readonly Prepared _prep;
            private readonly IEnumerator<MeshBuilder> _parts;

            public readonly GameObject Root;

            /// <summary>The buildings in it (null for a skyline).</summary>
            public readonly Drawn Drawn;

            public Raising(Prepared prep, Transform parent)
            {
                _prep = prep;
                Root = new GameObject(prep.Name) { layer = Layers.Prop };
                Root.SetActive(false);
                Root.transform.SetParent(parent, false);
                Root.transform.localPosition = prep.Origin; // under the world anchor
                if (prep.Kit == null) return;
                Drawn = new Drawn();
                _parts = prep.Kit.Spawn(Root.transform, "City", true, Drawn).GetEnumerator();
            }

            /// <summary>All of it is there: <see cref="Root"/> can be shown.</summary>
            public bool Whole { get; private set; }

            /// <summary>Makes one more mesh. False once they are all there.</summary>
            public bool Step()
            {
                if (_parts != null && _parts.MoveNext()) return true;
                Renderer glow = null;
                if (_prep.Sky != null && _prep.Sky.VertexCount > 0) Draw(Root.transform, "Skyline", _prep.Sky, Skyline, false, out _);
                if (_prep.SkyGlow != null && _prep.SkyGlow.VertexCount > 0) glow = Draw(Root.transform, "Street lamps", _prep.SkyGlow, Glow, false, out _);
                else if (_prep.Kit != null && _prep.Kit.Lamps.Count > 0) glow = Root.transform.Find("City " + Glow.name).GetComponent<Renderer>();
                if (glow != null)
                {
                    var field = Root.AddComponent<LampField>(); // announces itself when the chunk is shown
                    field.Lamps = _prep.Kit?.Lamps.ToArray();
                    field.Glow = glow;
                }
                StreamedMeshes.TakeOwnership(Root);
                Whole = true;
                return false;
            }

            /// <summary>Throws away what there is of it.</summary>
            public void Abandon()
            {
                Drawn?.Release();
                // What was never active is not told that it goes, so its meshes are not either.
                foreach (MeshFilter f in Root.GetComponentsInChildren<MeshFilter>(true)) Object.Destroy(f.sharedMesh);
                Object.Destroy(Root);
            }
        }
    }
}
