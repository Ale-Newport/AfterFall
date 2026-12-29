using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.AI;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // The woodland as something solid: trunks to walk round near the survivor, ground the infected cannot take, places
    // where nothing can be built.
    public sealed partial class Woods
    {
        /// <summary>
        /// How far from the survivor the woodland has bodies, and how far from the middle of the NavMesh to each side its trunks
        /// are cut out of the walkable ground. The window reaches 256 m and follows the survivor once they are 80 m from its
        /// middle: in its outer 56 m walkers pass through trunks, but never within some 110 m of the survivor.
        /// </summary>
        public const float SolidRadius = 70f, NavRadius = 200f;
        private const int MostMoved = 40;

        private sealed class Body
        {
            public GameObject Object;
            public CapsuleCollider Trunk;
            public BoxCollider Block, Hitbox;
            public GrowthView View;
            public Tile Tile;
            public int Index;
        }

        private readonly Dictionary<(Tile, int), Body> _bodies = new Dictionary<(Tile, int), Body>();
        private readonly Stack<Body> _spare = new Stack<Body>();
        private readonly List<(Tile, int)> _gone = new List<(Tile, int)>();
        private readonly HashSet<EntityId> _built = new HashSet<EntityId>();
        private readonly Dictionary<EntityId, List<(Tile Tile, int Index)>> _cleared = new Dictionary<EntityId, List<(Tile, int)>>();
        private readonly List<EntityId> _torn = new List<EntityId>();
        private Transform _bodyRoot;
        private Vector3 _bodiesAt = Vector3.one * float.MaxValue;
        private float _bodyScan;
        private bool _bodiesDone;

        /// <summary>Trees, trunks and boulders of the woodland that have a body now (diagnostics, the tour).</summary>
        public int Bodies => _bodies.Count;

        /// <summary>Gives the woodland round the survivor its bodies, a few in each frame; all at once where they have just arrived.</summary>
        private void WatchBodies()
        {
            if (_gc.Player == null) return;
            Vector3 p = _gc.Player.transform.position.ToWorld();
            _bodyScan -= Time.unscaledDeltaTime;
            Vector2 moved = new Vector2(p.x - _bodiesAt.x, p.z - _bodiesAt.z);
            if (_bodiesDone && _bodyScan > 0f && moved.sqrMagnitude < 25f) return;
            bool jumped = moved.sqrMagnitude > 900f;
            _bodyScan = 1f;
            _bodiesAt = p;
            if (_bodyRoot == null)
            {
                _bodyRoot = new GameObject("Woodland").transform;
                _bodyRoot.SetParent(_root, false);
            }
            _gone.Clear();
            foreach (KeyValuePair<(Tile, int), Body> kv in _bodies)
            {
                Tile tile = kv.Key.Item1;
                ref Stand s = ref tile.Grove.Stands[kv.Key.Item2];
                float dx = s.X - p.x, dz = s.Z - p.z;
                if (s.Gone || s.Plant < 0 || dx * dx + dz * dz > (SolidRadius + 8f) * (SolidRadius + 8f) || !_tiles.ContainsKey(ChunkContent.ChunkKey(tile.X, tile.Z))) _gone.Add(kv.Key);
            }
            foreach ((Tile, int) key in _gone) Release(key);

            // The nearest first: what the survivor could run into in the next second is always there.
            int left = jumped ? int.MaxValue : MostMoved;
            _bodiesDone = true;
            for (int ring = 0; ring < 2 && left > 0; ring++)
            {
                float radius = ring == 0 ? 18f : SolidRadius;
                foreach (Tile tile in _near)
                {
                    if (TileDistance(p, tile.X, tile.Z) > radius) continue;
                    Grove g = tile.Grove;
                    float lx = p.x - tile.X * WorldLayout.ChunkSize, lz = p.z - tile.Z * WorldLayout.ChunkSize;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt((lx - radius) / CellSize)), x1 = Mathf.Min(Cells - 1, Mathf.FloorToInt((lx + radius) / CellSize));
                    int z0 = Mathf.Max(0, Mathf.FloorToInt((lz - radius) / CellSize)), z1 = Mathf.Min(Cells - 1, Mathf.FloorToInt((lz + radius) / CellSize));
                    for (int cz = z0; cz <= z1; cz++)
                        for (int cx = x0; cx <= x1; cx++)
                            for (int i = g.First[cz * Cells + cx]; i < g.First[cz * Cells + cx + 1]; i++)
                            {
                                ref Stand s = ref g.Stands[i];
                                if (s.Plant < 0 || s.Gone || !IsSolid(s.Model)) continue;
                                float dx = s.X - p.x, dz = s.Z - p.z;
                                if (dx * dx + dz * dz > radius * radius || _bodies.ContainsKey((tile, i))) continue;
                                if (left-- <= 0)
                                {
                                    _bodiesDone = false;
                                    return;
                                }
                                Embody(tile, i, ref s);
                            }
                }
            }
        }

        /// <summary>Young trees and bushes give way.</summary>
        private static bool IsSolid(int model)
        {
            if (model < WoodsKit.Trees) return true;
            var kind = (ShrubKind)((model - WoodsKit.Trees) / TreeForge.ShrubVariants);
            return kind == ShrubKind.Log || kind == ShrubKind.Boulder || kind == ShrubKind.Stump;
        }

        private void Release((Tile, int) key)
        {
            Body b = _bodies[key];
            _bodies.Remove(key);
            b.Object.SetActive(false);
            b.Tile = null;
            _spare.Push(b);
        }

        private void Embody(Tile tile, int index, ref Stand s)
        {
            ResourceNodeDefinition def = _gc.Session.Content.Node(NodeOf(s.Model));
            if (def == null) return;
            Body b;
            if (_spare.Count > 0) b = _spare.Pop();
            else
            {
                b = new Body { Object = new GameObject("Woodland tree") { layer = Layers.Resource } };
                b.Object.SetActive(false);
                b.Object.transform.SetParent(_bodyRoot, false);
                b.Trunk = b.Object.AddComponent<CapsuleCollider>();
                b.Block = b.Object.AddComponent<BoxCollider>();
                b.Hitbox = b.Object.AddComponent<BoxCollider>();
                b.Hitbox.isTrigger = true;
                b.View = b.Object.AddComponent<GrowthView>();
            }
            Transform t = b.Object.transform;
            float size = Mathf.Sqrt(s.Cos * s.Cos + s.Sin * s.Sin);
            t.localPosition = new Vector3(s.X, s.Y, s.Z);
            t.localRotation = Quaternion.Euler(0f, Mathf.Atan2(s.Sin, s.Cos) * Mathf.Rad2Deg, 0f);
            t.localScale = Vector3.one * size;
            Shape(s.Model, out bool tree, out Vector3 centre, out Vector3 extent);
            b.Trunk.enabled = tree;
            b.Block.enabled = !tree;
            if (tree)
            {
                b.Trunk.radius = extent.x * 0.5f;
                b.Trunk.height = extent.y;
                b.Trunk.center = centre;
            }
            else
            {
                b.Block.center = centre;
                b.Block.size = extent;
            }
            // Something to aim at that is a little wider than the trunk, as on every node.
            b.Hitbox.center = tree ? new Vector3(0f, 2.5f, 0f) : centre;
            b.Hitbox.size = tree ? new Vector3(1.2f, 4f, 1.2f) : extent + new Vector3(0.3f, 0.3f, 0.3f);
            b.View.Def = def;
            b.View.X = s.X;
            b.View.Z = s.Z;
            b.View.Slot = s.Plant;
            b.Tile = tile;
            b.Index = index;
            b.Object.SetActive(true);
            _bodies[(tile, index)] = b;
        }

        private static string NodeOf(int model)
        {
            if (model < WoodsKit.Trees)
            {
                TreeForge.ShapeAt(model, out TreeKind kind, out _);
                return kind == TreeKind.Spruce ? "tree_spruce" : kind == TreeKind.Pine ? "tree_pine" : kind == TreeKind.Birch ? "tree_birch" : kind == TreeKind.Oak ? "tree_oak" : "tree_dead";
            }
            var shrub = (ShrubKind)((model - WoodsKit.Trees) / TreeForge.ShrubVariants);
            return shrub == ShrubKind.Log ? "log_fallen" : shrub == ShrubKind.Boulder ? "boulder_mossy" : shrub == ShrubKind.Stump ? "stump_old" : null;
        }

        /// <summary>What a model is to somebody walking into it: an upright trunk, or a block (centre and size, unscaled).</summary>
        internal static void Shape(int model, out bool tree, out Vector3 centre, out Vector3 extent)
        {
            tree = model < WoodsKit.Trees;
            if (tree)
            {
                TreeForge.ShapeAt(model, out TreeKind kind, out _);
                float wide = 2f * NodeVisuals.TrunkRadius(kind);
                extent = new Vector3(wide, 2.6f, wide);
                centre = new Vector3(0f, 1.3f, 0f);
                return;
            }
            int k = model - WoodsKit.Trees, v = k % TreeForge.ShrubVariants;
            switch ((ShrubKind)(k / TreeForge.ShrubVariants))
            {
                case ShrubKind.Log: extent = new Vector3(v == 0 ? 5f : v == 1 ? 6.5f : 3.7f, 0.44f, 0.44f); break;
                case ShrubKind.Boulder: extent = v == 0 ? new Vector3(1.5f, 0.95f, 1.25f) : v == 1 ? new Vector3(2f, 0.7f, 1.5f) : new Vector3(1.1f, 1.1f, 1.15f); break;
                default: extent = new Vector3(0.55f, 0.38f, 0.55f); break;
            }
            centre = new Vector3(0f, extent.y * 0.5f, 0f);
        }

        /// <summary>
        /// Adds the leaves round a place, up to a height, as balls: the middle of each spray in Unity's coordinates, with how far it
        /// reaches in w. Leaves have no colliders; this is how the tour finds a place for its camera that is not behind them.
        /// </summary>
        internal void AddSprays(List<Vector4> into, Vector3 centre, float radius, float top)
        {
            Vector3 at = centre.ToWorld();
            var crowns = new Dictionary<int, TreeMesh>();
            foreach (Tile tile in _tiles.Values)
            {
                if (tile.Grove == null || TileDistance(at, tile.X, tile.Z) > radius + 10f) continue;
                foreach (Stand s in tile.Grove.Stands)
                {
                    float dx = s.X - at.x, dz = s.Z - at.z, near = radius + s.Reach, size = Mathf.Sqrt(s.Cos * s.Cos + s.Sin * s.Sin);
                    if (s.Gone || dx * dx + dz * dz > near * near) continue;
                    if (!crowns.TryGetValue(s.Model, out TreeMesh crown)) crowns[s.Model] = crown = CrownOf(s.Model);
                    Vector3 foot = new Vector3(s.X, s.Y, s.Z).FromWorld();
                    int last = -1;
                    for (int i = 0; i < crown.Points.Count; i++)
                    {
                        // The corners of one spray follow each other and share its foot and its way.
                        if (crown.Uvs[i].Z < 0f || (last >= 0 && crown.Feet[i] == crown.Feet[last] && crown.Ways[i] == crown.Ways[last])) continue;
                        last = i;
                        System.Numerics.Vector4 f = crown.Feet[i];
                        System.Numerics.Vector3 way = crown.Ways[i];
                        float x = f.X + way.X * f.W, y = f.Y + way.Y * f.W, z = f.Z + way.Z * f.W, reach = f.W * size * 0.8f;
                        var middle = new Vector3(foot.x + s.Cos * x + s.Sin * z, foot.y + s.Tall * y, foot.z - s.Sin * x + s.Cos * z);
                        if (middle.y - reach < top && Mathf.Abs(middle.x - centre.x) < radius && Mathf.Abs(middle.z - centre.z) < radius) into.Add(new Vector4(middle.x, middle.y, middle.z, reach));
                    }
                }
            }
        }

        private static TreeMesh CrownOf(int model)
        {
            if (model >= WoodsKit.Trees) return TreeForge.Grow((ShrubKind)((model - WoodsKit.Trees) / TreeForge.ShrubVariants), (model - WoodsKit.Trees) % TreeForge.ShrubVariants, 0).Crown;
            TreeForge.ShapeAt(model, out TreeKind kind, out int variant);
            return TreeForge.Grow(kind, variant, 0).Crown;
        }

        // ---------------------------------------------------------------- navigation and building

        /// <summary>
        /// Adds the solid part of the woodland in a square round a place to what the NavMesh is built from. Farther off it is
        /// left out: nobody sees there that somebody walks through a trunk, and the bake stays short.
        /// </summary>
        public void AddNavSources(List<NavMeshBuildSource> into, Vector3 centre, float radius)
        {
            foreach (KeyValuePair<long, Tile> kv in _tiles)
            {
                Tile tile = kv.Value;
                if (tile.Grove == null) continue;
                float lx = centre.x - tile.X * WorldLayout.ChunkSize, lz = centre.z - tile.Z * WorldLayout.ChunkSize;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((lx - radius) / CellSize)), x1 = Mathf.Min(Cells - 1, Mathf.FloorToInt((lx + radius) / CellSize));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((lz - radius) / CellSize)), z1 = Mathf.Min(Cells - 1, Mathf.FloorToInt((lz + radius) / CellSize));
                Stand[] stands = tile.Grove.Stands;
                for (int cz = z0; cz <= z1; cz++)
                    for (int cx = x0; cx <= x1; cx++)
                        for (int i = tile.Grove.First[cz * Cells + cx]; i < tile.Grove.First[cz * Cells + cx + 1]; i++)
                        {
                            ref Stand s = ref stands[i];
                            if (s.Plant < 0 || s.Gone || !IsSolid(s.Model) || Mathf.Abs(s.X - centre.x) > radius || Mathf.Abs(s.Z - centre.z) > radius) continue;
                            Shape(s.Model, out _, out Vector3 middle, out Vector3 extent);
                            float size = Mathf.Sqrt(s.Cos * s.Cos + s.Sin * s.Sin);
                            Quaternion turn = Quaternion.Euler(0f, Mathf.Atan2(s.Sin, s.Cos) * Mathf.Rad2Deg, 0f);
                            Vector3 at = new Vector3(s.X, s.Y, s.Z).FromWorld() + turn * middle * size;
                            into.Add(new NavMeshBuildSource { shape = NavMeshBuildSourceShape.Box, size = extent * size, transform = Matrix4x4.TRS(at, turn, Vector3.one), area = extent.y * size > GameController.StepsOver ? GameController.NotWalkable : 0 });
                        }
            }
        }

        /// <summary>What of the woodland stands in a box somebody wants to build in (its middle in Unity's coordinates, half its size, its turn), by name; null if nothing.</summary>
        public string InTheWay(Vector3 centre, Vector3 half, float yaw)
        {
            Vector3 at = centre.ToWorld();
            float reach = Mathf.Sqrt(half.x * half.x + half.z * half.z) + 0.6f;
            for (int corner = 0; corner < 4; corner++)
            {
                float cx = at.x + ((corner & 1) == 0 ? -reach : reach), cz = at.z + (corner < 2 ? -reach : reach);
                if (!_tiles.TryGetValue(ChunkContent.ChunkKey(WorldLayout.ChunkOf(cx), WorldLayout.ChunkOf(cz)), out Tile tile) || tile.Grove == null) continue;
                int c = Mathf.Clamp((int)((cz - tile.Z * WorldLayout.ChunkSize) / CellSize), 0, Cells - 1) * Cells + Mathf.Clamp((int)((cx - tile.X * WorldLayout.ChunkSize) / CellSize), 0, Cells - 1);
                for (int i = tile.Grove.First[c]; i < tile.Grove.First[c + 1]; i++)
                {
                    ref Stand s = ref tile.Grove.Stands[i];
                    if (s.Plant < 0 || s.Gone || !IsSolid(s.Model) || !Within(s, at, half, yaw, 0.35f)) continue;
                    return _gc.Session.Content.Node(NodeOf(s.Model))?.Name;
                }
            }
            return null;
        }

        private static bool Within(in Stand s, Vector3 centre, Vector3 half, float yaw, float margin)
        {
            float a = yaw * Mathf.Deg2Rad, cs = Mathf.Cos(a), sn = Mathf.Sin(a), dx = s.X - centre.x, dz = s.Z - centre.z;
            return Mathf.Abs(dx * cs - dz * sn) < half.x + margin && Mathf.Abs(dx * sn + dz * cs) < half.z + margin;
        }

        /// <summary>Whatever a survivor builds clears the bushes under it, and a tree if it was put there without asking the ground.</summary>
        private void ClearUnder(WorldState w)
        {
            Uncover(w);
            foreach (Structure s in w.Structures.Values)
            {
                if (!s.PlayerBuilt || _built.Contains(s.Id)) continue;
                BuildingDefinition def = _gc.Session.Content.Building(s.DefId);
                int tx = WorldLayout.ChunkOf(s.Position.X), tz = WorldLayout.ChunkOf(s.Position.Z);
                if (!_tiles.TryGetValue(ChunkContent.ChunkKey(tx, tz), out Tile home) || home.Grove == null) continue;
                _built.Add(s.Id);
                if (def == null) continue;
                var at = new Vector3(s.Position.X, s.Position.Y, s.Position.Z);
                var half = new Vector3(def.SizeX * 0.5f, 0f, def.SizeZ * 0.5f);
                float reach = half.x + half.z + 1f;
                foreach (Tile tile in _tiles.Values)
                {
                    if (tile.Grove == null || TileDistance(at, tile.X, tile.Z) > reach) continue;
                    Cover(tile, s, at, half, reach);
                }
            }
        }

        private void Cover(Tile tile, Structure s, Vector3 at, Vector3 half, float reach)
        {
            Grove g = tile.Grove;
            int x0 = Mathf.Clamp(Mathf.FloorToInt((at.x - reach - tile.X * WorldLayout.ChunkSize) / CellSize), 0, Cells - 1), x1 = Mathf.Clamp(Mathf.FloorToInt((at.x + reach - tile.X * WorldLayout.ChunkSize) / CellSize), 0, Cells - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt((at.z - reach - tile.Z * WorldLayout.ChunkSize) / CellSize), 0, Cells - 1), z1 = Mathf.Clamp(Mathf.FloorToInt((at.z + reach - tile.Z * WorldLayout.ChunkSize) / CellSize), 0, Cells - 1);
            for (int cz = z0; cz <= z1; cz++)
                for (int cx = x0; cx <= x1; cx++)
                    for (int i = g.First[cz * Cells + cx]; i < g.First[cz * Cells + cx + 1]; i++)
                    {
                        ref Stand stand = ref g.Stands[i];
                        if (stand.Plant < 0 || stand.Gone || Mathf.Abs(stand.Y - at.y) > 4f || !Within(stand, at, half, s.Yaw, stand.Model < WoodsKit.Trees ? 0.3f : Mathf.Min(0.8f, stand.Reach * 0.6f))) continue;
                        stand.Gone = true;
                        Spoil(tile, stand);
                        if (!_cleared.TryGetValue(s.Id, out List<(Tile, int)> under)) _cleared[s.Id] = under = new List<(Tile, int)>();
                        under.Add((tile, i));
                    }
        }

        /// <summary>
        /// A tile that is dropped is let go for good, also when buildings stand in it. If it grows again, they clear what is
        /// under them once more (<see cref="Arrived"/>).
        /// </summary>
        private void Forget(Tile tile)
        {
            _torn.Clear();
            foreach (KeyValuePair<EntityId, List<(Tile Tile, int Index)>> kv in _cleared)
            {
                List<(Tile Tile, int Index)> under = kv.Value;
                for (int i = under.Count - 1; i >= 0; i--)
                    if (under[i].Tile == tile) under.RemoveAt(i);
                if (under.Count == 0) _torn.Add(kv.Key);
            }
            foreach (EntityId id in _torn) _cleared.Remove(id);
        }

        /// <summary>What stood where a building was taken down comes back, as it does when the game is loaded; unless it was cut meanwhile.</summary>
        private void Uncover(WorldState w)
        {
            _torn.Clear();
            foreach (EntityId id in _cleared.Keys)
                if (!w.Structures.ContainsKey(id)) _torn.Add(id);
            if (_torn.Count == 0) return;
            foreach (EntityId id in _torn)
            {
                foreach ((Tile tile, int i) in _cleared[id])
                {
                    if (!_tiles.TryGetValue(ChunkContent.ChunkKey(tile.X, tile.Z), out Tile now) || now != tile) continue;
                    tile.Grove.Stands[i].Gone = false;
                    Spoil(tile, tile.Grove.Stands[i]);
                }
                _cleared.Remove(id);
            }
            foreach (EntityId id in _felled)
                if (w.ResourceNodes.TryGetValue(id, out ResourceNodeState n) && n.Depleted) Set(n, true);
            // Another building may stand on some of it.
            _built.Clear();
        }
    }
}
