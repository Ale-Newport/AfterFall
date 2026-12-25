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
        private static Material Brick, Render, Stone, Slate, Tiles, Glass, Metal, Wood, Skyline, Paint, Lit, Glow, Display;
        private static Material FacadeBrick, FacadeRender, FacadeConcrete, FacadeStone, PlainStone, Roofing;

        /// <summary>Makes the shared materials (main thread, before any preparation on workers).</summary>
        public static void Prepare()
        {
            if (Skyline != null) return;
            Brick = MaterialLibrary.Surface(Surface.Brick, Color.white);
            Render = MaterialLibrary.Surface(Surface.Plaster, Color.white);
            Stone = MaterialLibrary.Surface(Surface.Concrete, Color.white);
            Slate = MaterialLibrary.Surface(Surface.Shingles, new Color(0.42f, 0.44f, 0.48f));
            Tiles = MaterialLibrary.Surface(Surface.Shingles, new Color(0.55f, 0.32f, 0.24f));
            Glass = MaterialLibrary.Surface(Surface.Glass, new Color(0.2f, 0.24f, 0.27f), 0.9f);
            Metal = MaterialLibrary.Surface(Surface.Corrugated, Color.white);
            Wood = MaterialLibrary.Surface(Surface.Plain, Color.white, 0.2f);
            Skyline = MaterialLibrary.City(CitySurfaces.FacadeRender, CityLook.Windows);
            Paint = MaterialLibrary.Surface(Surface.PaintedMetal, Color.white, 0.35f, 0.3f);
            FacadeBrick = MaterialLibrary.City(CitySurfaces.FacadeBrick, CityLook.Windows);
            FacadeRender = MaterialLibrary.City(CitySurfaces.FacadeRender, CityLook.Windows);
            FacadeConcrete = MaterialLibrary.City(CitySurfaces.FacadeConcrete, CityLook.Windows);
            FacadeStone = MaterialLibrary.City(CitySurfaces.FacadeStone, CityLook.Windows);
            PlainStone = MaterialLibrary.Surface(Surface.Stone, new Color(0.78f, 0.75f, 0.68f));
            Roofing = MaterialLibrary.Surface(Surface.Concrete, new Color(0.5f, 0.5f, 0.5f));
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
            internal readonly List<(Vector3 Pos, Quaternion Rot, Vector3 Size, bool Enabled)> Colliders = new List<(Vector3, Quaternion, Vector3, bool)>();
            internal Vector3 Origin;
            internal string Name;
        }

        internal sealed class Kit
        {
            private readonly Dictionary<Material, MeshBuilder> _parts = new Dictionary<Material, MeshBuilder>();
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
                if (!_trim.TryGetValue(key, out var cell)) _trim[key] = cell = new Cell();
                cell.Close.Matrix = cell.Far.Matrix = cell.Posts.Matrix = cell.Lenses.Matrix = cell.Signs.Matrix = Matrix;
                return cell;
            }

            // The matrix translation is in chunk space, just like the authoring point
            // of a placed kerb object. Keep the physics positions in Seats unchanged.
            internal Cell StreetCell => At(Matrix.GetColumn(3));

            internal void Front(Vector3 position, BuildingPlans.CityShape s, int style, Programme use)
            {
                Cell pair = At(position);
                Frontage.Accents(pair.Close, style, s.Width, s.Depth, s.TotalHeight, s.Floors, s.PitchedRoof, metro: true);
                HillsideArchitecture.Build(pair.Close, style, s.Width, s.Depth, s.TotalHeight, s.Floors, s.PitchedRoof, use);
                Frontage.Accents(pair.Far, style, s.Width, s.Depth, s.TotalHeight, s.Floors, s.PitchedRoof, skyline: true, metro: true);
                HillsideArchitecture.Build(pair.Far, style, s.Width, s.Depth, s.TotalHeight, s.Floors, s.PitchedRoof, use, far: true);
            }

            /// <summary>The lamps a real light can stand in for, and where the chunk is (their state follows from their place).</summary>
            internal readonly List<StreetLamp> Lamps = new List<StreetLamp>();
            internal Vector3 Origin;

            internal readonly List<(Vector3 Center, Quaternion Rotation, Vector3 Size)> Seats = new List<(Vector3, Quaternion, Vector3)>();
            public Matrix4x4 Matrix = Matrix4x4.identity;

            public MeshBuilder this[Material m]
            {
                get
                {
                    if (!_parts.TryGetValue(m, out MeshBuilder b)) _parts[m] = b = new MeshBuilder();
                    b.Matrix = Matrix;
                    return b;
                }
            }

            internal void Recycle()
            {
                int remaining = 8 * 1024 * 1024;
                foreach (var b in _parts.Values) b.Recycle(ref remaining);
                foreach (var pair in _trim.Values)
                {
                    pair.Close.Recycle(ref remaining);
                    pair.Far.Recycle(ref remaining);
                    pair.Posts.Recycle(ref remaining);
                    pair.Lenses.Recycle(ref remaining);
                    pair.Signs.Recycle(ref remaining);
                }
                Seats.Clear();
                Lamps.Clear();
                Matrix = Matrix4x4.identity;
            }

            public void Spawn(Transform parent, string name, bool shadows)
            {
                foreach (var pair in _trim.Values)
                {
                    if (pair.Close.VertexCount == 0 && pair.Posts.VertexCount == 0) continue;
                    var cell = new GameObject("Street frontage");
                    cell.transform.SetParent(parent, false);
                    // A crossing can be the only object in a cell. Include its posts
                    // when locating the group, independent of the building mix.
                    var near = new Renderer[(pair.Close.VertexCount > 0 ? 1 : 0) +
                        (pair.Posts.VertexCount > 0 ? 1 : 0) + (pair.Lenses.VertexCount > 0 ? 1 : 0) + (pair.Signs.VertexCount > 0 ? 1 : 0)];
                    int count = 0;
                    Bounds bounds = default;
                    void Add(MeshBuilder builder, Material material, string label)
                    {
                        if (builder.VertexCount == 0) return;
                        var mesh = builder.Build(label);
                        if (count == 0) bounds = mesh.bounds;
                        else bounds.Encapsulate(mesh.bounds);
                        near[count++] = Shapes.Mesh(cell.transform, label, mesh, material, Vector3.zero, null, material != Lit).GetComponent<Renderer>();
                    }
                    Add(pair.Close, Wood, "Facade details");
                    Add(pair.Posts, Paint, "Street posts");
                    Add(pair.Lenses, Glass, "Shelter glass");
                    Add(pair.Signs, Lit, "Signs");
                    var group = cell.AddComponent<LODGroup>();
                    // Do not draw the full street furniture of a distant 512 m chunk
                    // just because one building intersects the shadow frustum.
                    var high = new LOD(.98f, near);
                    if (pair.Far.VertexCount > 0)
                    {
                        var far = Shapes.Mesh(cell.transform, "Rooflines and awnings", pair.Far.Build("Distant trim"),
                            Wood, Vector3.zero, null, false).GetComponent<Renderer>();
                        group.SetLODs(new[] { high, new LOD(0, new Renderer[] { far }) });
                    }
                    else group.SetLODs(new[] { high });
                    group.localReferencePoint = bounds.center;
                    group.size = CellSize;
                }
                foreach (var kv in _parts)
                    if (kv.Value.VertexCount > 0) Shapes.Mesh(parent, name + " " + kv.Key.name, kv.Value.Build(name), kv.Key, Vector3.zero, null, shadows && kv.Key != Lit && kv.Key != Glow);
            }
        }

        private static Color Tone(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
        private static float Hash(int seed, int i) => PropGeo.Hash(seed, i);

        /// <summary>
        /// The detailed buildings of a chunk (with colliders): every block drawn as the outside of its
        /// real building (BuildingPlans.ShapeOf: the same size, floors and facade, the facade texture's
        /// windows on the real windows' bay grid, a flat roof with a parapet and plant). Buildings in
        /// <paramref name="exclude"/> (plan ids) are left out: they stand there for real, built with their
        /// insides. Geometry only, safe on a worker thread.
        /// </summary>
        public static Prepared PrepareDetailed(ChunkContent c, HashSet<string> exclude = null) =>
            PrepareDetailed(c, exclude, new Kit());

        internal static Prepared PrepareDetailed(ChunkContent c, HashSet<string> exclude, Kit kit)
        {
            var prep = new Prepared { Kit = kit, Origin = new Vector3(c.MinX, 0f, c.MinZ), Name = $"City {c.X},{c.Z}" };
            kit.Origin = prep.Origin;
            foreach (PropPlacement p in c.Blocks)
            {
                if (!BuildingPlans.IsCityBlock(p.Kind)) continue;
                // Retain the slot even when a real building replaces this proxy. The chunk's
                // deterministic block order lets subsequent rebuilds reuse all physics objects.
                bool draw = exclude == null || exclude.Count == 0 || !exclude.Contains(BuildingPlans.CityBlockPlanId(p));
                BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(p);
                Afterfall.Core.Vec3 o = BuildingPlans.CityOrigin(p, shape);
                var pos = new Vector3(o.X, o.Y, o.Z) - prep.Origin;
                Quaternion rot = Quaternion.Euler(0f, p.Yaw, 0f);
                prep.Colliders.Add((pos + rot * new Vector3(0f, shape.TotalHeight * 0.5f - 0.75f, 0f), rot, new Vector3(shape.Width, shape.TotalHeight + 1.5f, shape.Depth), draw));
                kit.Matrix = Matrix4x4.TRS(pos, rot, Vector3.one);
                int style = Frontage.Style(p);
                var use = (Programme)(p.Variant >> 4);
                StreetFront front = BuildingPlans.FrontOf(p);
                // The shop lights its pavement whether or not the real building has taken over.
                if (Shopfront.Displays(front.Trade)) Shopfront.Spill(kit[Glow], kit.Lamps, front, style, shape.Depth);
                if (!draw) continue;
                Exterior(kit, shape, style, use, front, p.Position.X * 7.1f + p.Position.Z * 3.3f, p.InteriorRevision >= 3);
                Kit.Cell cell = kit.At(pos);
                Shopfront.Build(cell.Close, cell.Signs, kit[Display], front, style, use, shape.Width, shape.Depth, p.InteriorRevision == 5, true);
                Shopfront.Panes(kit[Display], front, style, shape.Width, shape.Depth);
                Shopfront.Far(cell.Far, front, style, use, shape.Depth, p.InteriorRevision == 5);
                if (p.InteriorRevision == 5) kit.Front(pos, shape, style, use);
                else Frontage.Accents(kit[Wood], style, shape.Width, shape.Depth, shape.TotalHeight,
                    shape.Floors, shape.PitchedRoof, metro: p.InteriorRevision >= 4);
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
                    case ChunkContent.Kerb.Tree:
                    {
                        var cell = kit.At(at);
                        AvenueTree(cell.Close, seed, false);
                        AvenueTree(cell.Far, seed, true);
                        break;
                    }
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
                        if (c.Blocks.Count > 0 && c.Blocks[0].InteriorRevision == 5 && seed % 3 == 0)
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

        /// <summary>A city building's outside in its own frame (origin at the middle of its base, front +Z).</summary>
        private static void Exterior(Kit kit, BuildingPlans.CityShape s, int style, Programme use, StreetFront ground, float seedF, bool revised)
        {
            int seed = Mathf.Abs((int)seedF);
            float hx = s.Width * 0.5f, hz = s.Depth * 0.5f, top = s.TotalHeight;
            Material face = FacadeFor(s.Facade);
            if (face != null)
            {
                Facades.Walls(kit[face], Frontage.Finish(s.Facade, style), style, Facades.Office(s.Kind, use),
                    revised && (use == Programme.Standard || use == Programme.Flats), s.Width, s.Depth, -0.75f, top, ground);
            }
            else
            {
                // A shed's corrugated cladding, a church's stone.
                MeshBuilder w = kit[s.Facade == "corrugated" ? Metal : PlainStone];
                w.Color = s.Facade == "corrugated" ? Tone(new Color(0.75f, 0.78f, 0.76f), 0.9f + Hash(seed, 1) * 0.15f) : Color.white;
                w.Box(new Vector3(0f, top * 0.5f - 0.375f, 0f), new Vector3(s.Width, top + 0.75f, s.Depth));
                if (s.Facade != "corrugated")
                {
                    // Tall church windows.
                    MeshBuilder g = kit[Glass];
                    g.Color = Color.white;
                    for (float z = -hz + 2.5f; z < hz - 2f; z += 3.6f)
                    {
                        g.Box(new Vector3(hx + 0.01f, 4.5f, z), new Vector3(0.04f, 4.2f, 1.4f));
                        g.Box(new Vector3(-hx - 0.01f, 4.5f, z), new Vector3(0.04f, 4.2f, 1.4f));
                    }
                }
            }
            if (s.PitchedRoof)
            {
                HouseRoof.Build(kit[s.HippedRoof ? Tiles : Slate], kit[Brick], kit[Wood], s.Width, s.Depth, top, s.HippedRoof, style & 7, true);
                return;
            }
            // The roof: membrane, coping on the parapet, and some plant.
            MeshBuilder roof = kit[Roofing];
            roof.Color = Color.white;
            roof.Box(new Vector3(0f, s.RoofY + 0.02f, 0f), new Vector3(s.Width - 0.4f, 0.06f, s.Depth - 0.4f));
            MeshBuilder coping = kit[Stone];
            coping.Color = Tone(Color.white, 0.92f);
            coping.Box(new Vector3(0f, top + 0.03f, hz - 0.15f), new Vector3(s.Width + 0.04f, 0.06f, 0.36f));
            coping.Box(new Vector3(0f, top + 0.03f, -hz + 0.15f), new Vector3(s.Width + 0.04f, 0.06f, 0.36f));
            coping.Box(new Vector3(hx - 0.15f, top + 0.03f, 0f), new Vector3(0.36f, 0.06f, s.Depth));
            coping.Box(new Vector3(-hx + 0.15f, top + 0.03f, 0f), new Vector3(0.36f, 0.06f, s.Depth));
            if (s.Floors >= 3 && s.Floors < 10)
            {
                MeshBuilder m = kit[Paint];
                m.Color = Tone(new Color(0.7f, 0.72f, 0.72f), 0.9f);
                m.Box(new Vector3(hx * 0.4f, s.RoofY + 0.65f, -hz * 0.3f), new Vector3(2.2f, 1.3f, 1.5f));
                m.Box(new Vector3(-hx * 0.35f, s.RoofY + 1.2f, hz * 0.25f), new Vector3(2.4f, 2.4f, 2.4f));
            }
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
        /// shelters and telephone boxes. Render-only (people walk round them; nothing paths through them).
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

        // Preserve the trunk, colour and silhouette across both levels.
        private static void AvenueTree(MeshBuilder m, int seed, bool distant)
        {
            float h = 4.3f + 2f * Hash(seed, 4);
            float w = 1.8f + Hash(seed, 6);
            m.Color = new Color(.15f, .096f, .063f);
            m.Cylinder(Vector3.down * .3f, Vector3.up * h, .22f, .11f, 6);
            var leaf = Color.Lerp(new Color(.045f, .112f, .037f), new Color(.24f, .26f, .055f), Hash(seed, 2));
            m.Color = leaf;
            m.Sphere(new Vector3(0, h, 0), new Vector3(w, w * 1.25f, w), distant ? 0 : 1, false);
            if (distant) return;
            m.Color = Tone(leaf, 1.26f);
            m.Sphere(new Vector3(w * .48f, h + .96f, .32f), new Vector3(w * .77f, w * .91f, w * .74f), 0, false);
            m.Color = Tone(leaf, .83f);
            m.Sphere(new Vector3(-w * .62f, h - .62f, -.6f), new Vector3(w * .72f, w * .82f, w * .73f), 0, false);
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
            RoadMarkings(m);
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
            RoadMarkings(m);
        }

        private static void RoadMarkings(MeshBuilder m)
        {
            m.Color = new Color(.91f, .88f, .76f);
            m.Box(new Vector3(4.2f, .021f, 2.22f), new Vector3(4.32f, .08f, .34f));
            m.Color = new Color(.73f, .71f, .59f);
            for (int i = -3; i <= 3; i++)
                m.Box(new Vector3(6.62f + i * 1.27f, .02f, .2f), new Vector3(.65f, .08f, 2.71f));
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
            for (int n = -1; n <= 1; n++)
            {
                m.Color = Color.Lerp(new Color(.088f, .16f, .042f), new Color(.29f, .33f, .09f), Hash(seed, n + 3));
                m.Sphere(new Vector3(n * .5f, .58f, 0), new Vector3(.48f, .24f + .33f * Hash(seed, n + 2), .37f), 0, false);
            }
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
            g.Color = new Color(0.55f, 0.6f, 0.62f);
            g.Box(new Vector3(0f, 1.3f, -0.7f), new Vector3(3.5f, 2.2f, 0.03f));
            g.Box(new Vector3(-1.8f, 1.3f, 0f), new Vector3(0.03f, 2.2f, 1.3f));
            g.Box(new Vector3(1.8f, 1.3f, 0f), new Vector3(0.03f, 2.2f, 1.3f));
        }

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
            MeshBuilder g = cell.Lenses;
            g.Color = new Color(0.5f, 0.52f, 0.5f);
            g.Box(new Vector3(0f, 1.3f, 0f), new Vector3(0.84f, 2.2f, 0.84f));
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
                    Facades.Walls(mb, Frontage.Finish(shape.Facade, style), style, Facades.Office(shape.Kind, use), false, shape.Width, shape.Depth, -2f, h, null);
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
                if (shape.PitchedRoof) HouseRoof.Build(mb, mb, mb, shape.Width, shape.Depth, h, shape.HippedRoof, style & 7, false);
                else if (shape.Floors >= 10)
                    Frontage.Accents(mb, style, shape.Width, shape.Depth, h, shape.Floors, false, true, p.InteriorRevision >= 4);
                if (p.InteriorRevision == 5)
                    HillsideArchitecture.Build(mb, style, shape.Width, shape.Depth, h, shape.Floors,
                        shape.PitchedRoof, use, true);
            }
            prep.SkyGlow = FarLamps(c, prep.Origin);
            return prep;
        }

        // Separate lifetime from the meshes. Only the exclusions can change until this
        // descriptor leaves the detail radius. Never detach the modifier from its children.
        internal sealed class Obstacles
        {
            private readonly GameObject _root;
            private readonly BoxCollider[] _boxes;

            public Obstacles(Prepared prep, Transform parent)
            {
                _root = new GameObject("Block colliders");
                _root.transform.SetParent(parent, false);
                _root.transform.localPosition = prep.Origin;
                Shapes.NotWalkable(_root);
                _boxes = new BoxCollider[prep.Colliders.Count];
                for (int i = 0; i < _boxes.Length; i++)
                {
                    var spec = prep.Colliders[i];
                    var block = new GameObject("B");
                    block.transform.SetParent(_root.transform, false);
                    block.transform.SetLocalPositionAndRotation(spec.Pos, spec.Rot);
                    var box = block.AddComponent<BoxCollider>();
                    box.size = spec.Size;
                    box.enabled = spec.Enabled;
                    _boxes[i] = box;
                }
                Shapes.SetLayerRecursive(_root, Layers.Prop);
                foreach (var seat in prep.Kit.Seats)
                    FittingView.Seat(_root.transform, seat.Center, seat.Rotation, seat.Size);
            }

            public void Apply(Prepared prep)
            {
                for (int i = 0; i < _boxes.Length; i++)
                {
                    bool active = prep.Colliders[i].Enabled;
                    if (_boxes[i].enabled != active) _boxes[i].enabled = active;
                }
            }

            public void Release() => Object.Destroy(_root);
        }

        /// <summary>Turns prepared geometry into meshes, renderers and colliders under <paramref name="parent"/> (main thread).</summary>
        public static GameObject Finish(Prepared prep, Transform parent)
        {
            var root = new GameObject(prep.Name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = prep.Origin; // under the world anchor
            prep.Kit?.Spawn(root.transform, "City", true);
            if (prep.Sky != null && prep.Sky.VertexCount > 0) Shapes.Mesh(root.transform, "Skyline", prep.Sky.Build("skyline"), Skyline, Vector3.zero, null, false);
            Transform glow = null;
            if (prep.SkyGlow != null && prep.SkyGlow.VertexCount > 0) glow = Shapes.Mesh(root.transform, "Street lamps", prep.SkyGlow.Build("street lamps"), Glow, Vector3.zero, null, false).transform;
            else if (prep.Kit != null && prep.Kit.Lamps.Count > 0) glow = root.transform.Find("City " + Glow.name);
            if (glow != null)
            {
                root.SetActive(false); // the field announces itself complete
                var field = root.AddComponent<LampField>();
                field.Lamps = prep.Kit?.Lamps.ToArray();
                field.Glow = glow.GetComponent<Renderer>();
                root.SetActive(true);
            }
            StreamedMeshes.TakeOwnership(root);
            Shapes.SetLayerRecursive(root, Layers.Prop);
            return root;
        }

    }
}
