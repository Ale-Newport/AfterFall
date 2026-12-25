using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Builds the static scene for a world layout: Unity Terrain (heights + splat painting),
    /// lake, map boundary and procedural point-of-interest buildings. Everything is derived
    /// from the deterministic domain layout, so a save only needs the seed to rebuild it.
    /// <para>The ground uses shared full-colour layers with normal maps (<see cref="TerrainSurfaces"/>).
    /// The splat is painted at 0.5 m from noise, slope, height, roads, points of interest and the
    /// objects standing on the ground (needle skirts under trees and trodden dirt around buildings).</para>
    /// </summary>
    public static class WorldBuilder
    {
        /// <summary>Splat map resolution (texels across the whole map).</summary>
        public const int SplatResolution = 1024;

        private static TerrainLayer[] _layers, _basinLayers, _cityLayers, _regionCityLayers;
        private const int PavingLayer = TerrainSurfaces.Count, RoadPaintLayer = PavingLayer + 1;
        private static Task<LayerPixels[]> _pendingLayers;

        internal static Task FinishWarmup()
        {
            Task running = _pendingLayers;
            _pendingLayers = null;
            return running ?? Task.CompletedTask;
        }
        private static Material _terrainMaterial, _waterMaterial;
        private static Texture2D _ripples;

        /// <summary>
        /// A ground layer from an authored material. No mask map: without the shader's mask keyword its mere
        /// presence makes a layer half metal and half mirror, which turned the city's asphalt into blue water.
        /// </summary>
        private static TerrainLayer AuthoredLayer(string material, float metres, float relief, float smoothness, float sealedness)
        {
            string path = $"Materials/{material}/{material}_";
            return new TerrainLayer
            {
                name = material,
                diffuseTexture = Resources.Load<Texture2D>(path + "albedo"),
                normalMapTexture = Resources.Load<Texture2D>(path + "normal"),
                normalScale = relief,
                smoothness = smoothness,
                smoothnessSource = TerrainLayerSmoothnessSource.Constant,
                metallic = sealedness,
                tileSize = Vector2.one * metres
            };
        }

        // The ground shader reads a layer's metallic value as how sealed it is: whether rain stands on it or soaks in.
        private static float Sealedness(int layer) =>
            layer == TerrainSurfaces.Asphalt ? 1f : layer == TerrainSurfaces.Dirt ? 0.35f : layer == TerrainSurfaces.Gravel ? 0.2f : 0f;

        /// <summary>Side of one terrain tile in metres (heights at 1 m, splat at 0.5 m).</summary>
        public const float TileSize = 512f;

        /// <summary>Tiles across a layout (a 512 m valley is one tile).</summary>
        public static int TilesAcross(WorldLayout layout) => Mathf.Max(1, Mathf.CeilToInt(layout.Size / TileSize - 0.001f));

        /// <summary>Starts generating the terrain layer textures (call early; <see cref="BuildTile"/> waits for them).</summary>
        public static void PrepareLayers()
        {
            bool fresh = _layers == null || _layers[0] == null || _layers[0].diffuseTexture == null;
            if (fresh && _pendingLayers == null) _pendingLayers = Task.Run(GenerateLayerPixels);
        }

        /// <summary>
        /// Samples the same height field as the physics tile, including shared boundary samples.
        /// This touches only the managed layout. Do it on the paint worker before publishing.
        /// </summary>
        internal static float[,] HeightSamples(HeightSource hf, int tx, int tz, float[,] reuse)
        {
            int res = Mathf.RoundToInt(TileSize / hf.CellSize) + 1;
            int gx0 = Mathf.RoundToInt(tx * TileSize / hf.CellSize), gz0 = Mathf.RoundToInt(tz * TileSize / hf.CellSize);
            var heights = reuse != null && reuse.GetLength(0) == res ? reuse : new float[res, res];
            if (hf is TiledHeightField tiles && res == TiledHeightField.TileCells + 1)
            {
                // The interior is contiguous. Keep the canonical shared-edge
                // samples without switching tile cache keys twice on every row.
                var source = tiles.Tile(tx, tz);
                for (int z = 0; z < res - 1; z++)
                {
                    for (int x = 0; x < res - 1; x++)
                        heights[z, x] = source[z * res + x] / hf.MaxHeight;
                    heights[z, res - 1] = hf.Get(gx0 + res - 1, gz0 + z) / hf.MaxHeight;
                }
                for (int x = 0; x < res; x++)
                    heights[res - 1, x] = hf.Get(gx0 + x, gz0 + res - 1) / hf.MaxHeight;
                return heights;
            }
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                    heights[z, x] = hf.Get(gx0 + x, gz0 + z) / hf.MaxHeight;
            return heights;
        }

        internal static TerrainData StartTile(WorldLayout layout, GroundWeights weights)
        {
            var data = new TerrainData
            {
                heightmapResolution = weights.Heights.GetLength(0),
                alphamapResolution = weights.Resolution,
                baseMapResolution = Mathf.Min(1024, weights.Resolution)
            };
            data.size = new Vector3(TileSize, layout.Height.MaxHeight, TileSize);
            return data;
        }

        internal static bool TrySetTileLayers(TerrainData data, WorldLayout layout, int tx, int tz, GroundWeights weights)
        {
            if (_layers == null || _layers[0] == null || _layers[0].diffuseTexture == null)
            {
                Task<LayerPixels[]> pixels = _pendingLayers ??= Task.Run(GenerateLayerPixels);
                if (!pixels.IsCompleted) return false;
                _pendingLayers = null;
                UploadLayers(pixels.Result);
            }
            bool inBasin = layout.Version == 3 && (tx >= 4 || tz >= 4 || layout.Chunks is BasinWorld coast && coast.IsCoast);
            if (inBasin && (_basinLayers == null || _basinLayers[0] != _layers[0]))
            {
                _basinLayers = (TerrainLayer[])_layers.Clone();
                _basinLayers[TerrainSurfaces.Dirt] = AuthoredLayer("BasinEarth", 2.7f, 0.28f, 0.12f, Sealedness(TerrainSurfaces.Dirt));
            }
            var baseLayers = inBasin ? _basinLayers : _layers;
            // Retain both variants when crossing the legacy region boundary repeatedly.
            ref TerrainLayer[] city = ref (inBasin ? ref _cityLayers : ref _regionCityLayers);
            if (weights.Layers > TerrainSurfaces.Count && (city == null || city[0] != baseLayers[0]))
            {
                city = new TerrainLayer[RoadPaintLayer + 1];
                Array.Copy(baseLayers, city, baseLayers.Length);
                city[PavingLayer] = AuthoredLayer("KesselPaving", 2.4f, 0.55f, 0.18f, 1f);
                city[RoadPaintLayer] = new TerrainLayer
                {
                    name = "Worn road paint", diffuseTexture = Texture2D.whiteTexture,
                    diffuseRemapMax = new Vector4(0.72f, 0.69f, 0.58f, 1f),
                    smoothness = 0.2f, smoothnessSource = TerrainLayerSmoothnessSource.Constant, metallic = 1f,
                    tileSize = Vector2.one
                };
            }
            data.terrainLayers = weights.Layers > TerrainSurfaces.Count ? city : baseLayers;
            return true;
        }

        // Publish visuals and the collider together, only when all control maps are resident.
        internal static Terrain ActivateTile(TerrainData data, int tx, int tz, Transform parent)
        {
            data.SetBaseMapDirty();
            GameObject go = Terrain.CreateTerrainGameObject(data);
            go.name = $"Terrain {tx},{tz}";
            go.AddComponent<RuntimeTerrainTile>().Initialize(data);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(tx * TileSize, 0f, tz * TileSize);
            go.layer = Layers.Terrain;
            Terrain t = go.GetComponent<Terrain>();
            t.allowAutoConnect = false; // Neighbours are managed by TerrainStreamer.
            t.materialTemplate = TerrainMaterial();
            t.heightmapPixelError = 3f;
            // City pavement and paint add another terrain lighting pass. Sample the
            // baked colour farther down the street while keeping the near markings.
            t.basemapDistance = data.alphamapLayers > TerrainSurfaces.Count ? 128f : 240f;
            // Instanced terrain needs a hidden normal-map shader that player builds strip, leaving the
            // ground unlit; the regular path lights it from mesh normals.
            t.drawInstanced = false;
            return t;
        }


        // ------------------------------------------------------------------ layers

        private sealed class LayerPixels
        {
            public byte[] Color;
            public byte[] Normal;
            public Color Mean;
        }

        /// <summary>Starts generating the ground textures in the background as soon as the game launches.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void PrewarmLayers()
        {
            if (_layers == null && _pendingLayers == null) _pendingLayers = Task.Run(GenerateLayerPixels);
        }

        private static LayerPixels[] GenerateLayerPixels()
        {
            TerrainLayerArt[] art = TerrainSurfaces.Layers;
            var result = new LayerPixels[art.Length];
            Parallel.For(0, art.Length, i =>
            {
                TerrainMaps m = art[i].Generate(TerrainSurfaces.Resolution);
                int count = m.Size * m.Size;
                var color = new byte[count * 4];
                var normal = new byte[count * 4];
                for (int p = 0; p < count; p++)
                {
                    int o = p * 4;
                    color[o] = ToByte(Mathf.LinearToGammaSpace(m.Color[o]));
                    color[o + 1] = ToByte(Mathf.LinearToGammaSpace(m.Color[o + 1]));
                    color[o + 2] = ToByte(Mathf.LinearToGammaSpace(m.Color[o + 2]));
                    color[o + 3] = ToByte(m.Color[o + 3]);
                    // RGB holds the normal and A is 1, which the AG and RGB unpack paths both read correctly.
                    normal[o] = ToByte(m.Normal[o] * 0.5f + 0.5f);
                    normal[o + 1] = ToByte(m.Normal[o + 1] * 0.5f + 0.5f);
                    normal[o + 2] = ToByte(m.Normal[o + 2] * 0.5f + 0.5f);
                    normal[o + 3] = 255;
                }
                m.Mean(out float r, out float g, out float b);
                result[i] = new LayerPixels { Color = color, Normal = normal, Mean = new Color(r, g, b, 1f) };
            });
            return result;
        }

        private static void UploadLayers(LayerPixels[] pixels)
        {
            TerrainLayerArt[] art = TerrainSurfaces.Layers;
            int size = TerrainSurfaces.Resolution;
            _layers = new TerrainLayer[art.Length];
            for (int i = 0; i < art.Length; i++)
            {
                Texture2D diffuse = Upload(art[i].Name + " diffuse", size, pixels[i].Color, false);
                Texture2D normal = Upload(art[i].Name + " normal", size, pixels[i].Normal, true);
                // Offset every layer differently so their repeats never line up.
                var offset = new Vector2(TextureSynth.Hash01(i, 0, 811) * art[i].TileMeters, TextureSynth.Hash01(i, 1, 811) * art[i].TileMeters);
                _layers[i] = new TerrainLayer
                {
                    name = art[i].Name,
                    diffuseTexture = diffuse,
                    normalMapTexture = normal,
                    normalScale = art[i].NormalScale,
                    tileSize = new Vector2(art[i].TileMeters, art[i].TileMeters),
                    tileOffset = offset,
                    smoothness = 1f, // the diffuse alpha carries smoothness
                    smoothnessSource = TerrainLayerSmoothnessSource.DiffuseAlphaChannel,
                    metallic = Sealedness(i)
                };
            }
        }

        private static Texture2D Upload(string name, int size, byte[] rgba, bool linear)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 8
            };
            tex.SetPixelData(rgba, 0);
            tex.Apply(true, true);
            return tex;
        }

        private static byte ToByte(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255);

        private static Material TerrainMaterial()
        {
            if (_terrainMaterial != null) return _terrainMaterial;
            // A copy: the terrain engine writes each tile's layers into its material.
            _terrainMaterial = new Material(MaterialLibrary.Terrain()) { name = "Afterfall Terrain" };
            return _terrainMaterial;
        }

        // ------------------------------------------------------------------ splat painting

        public struct Segment
        {
            public float Ax, Az, Bx, Bz, HalfWidth;
            public bool Paved, Rail, HasPavements, Marked;
            public string StreetClass;
            public float StartDistance, Length, StreetLength;
        }

        /// <summary>Soft masks stamped around objects on the ground, at splat resolution.</summary>
        private sealed class Stamps : IDisposable
        {
            // Pack 64 x 64 texels in each page. Most masks cover only a few
            // parcels. An untouched page represents all zeroes without an array.
            public sealed class Mask
            {
                private readonly float[][] _pages;
                private readonly GroundWeights.Pool _pool;

                public Mask(int count, GroundWeights.Pool pool)
                {
                    _pages = new float[count][];
                    _pool = pool;
                }

                public float this[int i]
                {
                    get => _pages[i >> 12]?[i & 4095] ?? 0;
                    set
                    {
                        var page = _pages[i >> 12] ??= _pool?.RentMask() ?? new float[4096];
                        page[i & 4095] = value;
                    }
                }

                public void Release()
                {
                    if (_pool == null) return;
                    foreach (var page in _pages)
                        if (page != null) _pool.ReturnMask(page);
                }
            }

            public readonly int Res;
            public readonly float Cell, X0, Z0;
            public readonly Mask Forest, Dirt, Gravel, Rock, Asphalt, Grass;

            public Stamps(int res, float x0, float z0, float size, GroundWeights.Pool pool)
            {
                Res = res;
                X0 = x0;
                Z0 = z0;
                Cell = size / (res - 1);
                int count = (res >> 6) * (res >> 6);
                Forest = new Mask(count, pool);
                Dirt = new Mask(count, pool);
                Gravel = new Mask(count, pool);
                Rock = new Mask(count, pool);
                Asphalt = new Mask(count, pool);
                Grass = new Mask(count, pool);
            }

            public int Index(int x, int z) =>
                (((z >> 6) * (Res >> 6) + (x >> 6)) << 12) | ((z & 63) << 6) | (x & 63);

            public void Dispose()
            {
                Forest.Release();
                Dirt.Release();
                Gravel.Release();
                Rock.Release();
                Asphalt.Release();
                Grass.Release();
            }

            /// <summary>Max-blends a soft disc: full inside <paramref name="inner"/>, fading out to <paramref name="outer"/>.</summary>
            public void Disc(Mask mask, float cx, float cz, float inner, float outer, float strength, int seed)
            {
                Rect(mask, cx, cz, 0f, 0f, 0f, inner, outer, strength, seed);
            }

            /// <summary>Like <see cref="Rect"/> with a crisper, less ragged edge (paving).</summary>
            public void Paved(Mask mask, float cx, float cz, float hx, float hz, float yaw, float inner, float outer, float strength, int seed)
            {
                Rect(mask, cx, cz, hx, hz, yaw, inner, outer, strength, seed, 0.06f);
            }

            /// <summary>Max-blends a soft rounded rectangle (half extents, yaw in degrees) widened by <paramref name="inner"/> and fading to <paramref name="outer"/>.</summary>
            public void Rect(Mask mask, float cx, float cz, float hx, float hz, float yaw, float inner, float outer, float strength, int seed, float rough = 0.25f)
            {
                float reach = Mathf.Sqrt(hx * hx + hz * hz) + outer + 1f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((cx - reach - X0) / Cell)), x1 = Mathf.Min(Res - 1, Mathf.CeilToInt((cx + reach - X0) / Cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((cz - reach - Z0) / Cell)), z1 = Mathf.Min(Res - 1, Mathf.CeilToInt((cz + reach - Z0) / Cell));
                // World offset to the prop's local frame (inverse of Unity's yaw rotation).
                float rad = yaw * Mathf.Deg2Rad, cs = Mathf.Cos(rad), sn = Mathf.Sin(rad);
                for (int z = z0; z <= z1; z++)
                {
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = X0 + x * Cell - cx, dz = Z0 + z * Cell - cz;
                        float lx = Mathf.Abs(dx * cs - dz * sn) - hx, lz = Mathf.Abs(dx * sn + dz * cs) - hz;
                        float d = Mathf.Sqrt(Mathf.Max(lx, 0f) * Mathf.Max(lx, 0f) + Mathf.Max(lz, 0f) * Mathf.Max(lz, 0f));
                        d += Noise.Value(seed, x * Cell * 0.9f, z * Cell * 0.9f) * outer * rough;
                        float w = Mathf.Clamp01((outer - d) / Mathf.Max(0.01f, outer - inner)) * strength;
                        int i = Index(x, z);
                        if (w > mask[i]) mask[i] = w;
                    }
                }
            }
        }

        private static bool Near(float x, float z, float x0, float z0, float size, float margin) =>
            x >= x0 - margin && z >= z0 - margin && x <= x0 + size + margin && z <= z0 + size + margin;

        private static Stamps BuildStamps(TileFeatures f, int seed, float ox, float oz, float size, int resolution, GroundWeights.Pool pool)
        {
            var s = new Stamps(resolution, ox, oz, size, pool);
            foreach (NodeSeed n in f.Nodes)
            {
                float x = n.Position.X, z = n.Position.Z, k = n.Scale;
                switch (n.DefId)
                {
                    case "tree_pine": s.Disc(s.Forest, x, z, 1.4f * k, 3.6f * k, 0.95f, seed + 11); break;
                    case "tree_birch": s.Disc(s.Forest, x, z, 0.9f * k, 2.8f * k, 0.8f, seed + 11); break;
                    case "bush_berry": s.Disc(s.Forest, x, z, 0.5f * k, 1.6f * k, 0.7f, seed + 11); break;
                    case "branch_pile": s.Disc(s.Forest, x, z, 0.6f, 1.8f, 0.8f, seed + 11); break;
                    case "rock_small":
                    case "ore_iron":
                        s.Disc(s.Gravel, x, z, 0.3f * k, 1f * k, 0.45f, seed + 12);
                        s.Disc(s.Dirt, x, z, 0.6f * k, 1.8f * k, 0.45f, seed + 13);
                        break;
                    case "wreck_car": s.Rect(s.Dirt, x, z, 0.9f, 2.1f, n.Yaw, 0.6f, 2.4f, 0.8f, seed + 13); break;
                    case "scrap_pile": s.Disc(s.Dirt, x, z, 1.2f, 3f, 0.85f, seed + 13); break;
                    case "transformer_wreck": s.Disc(s.Gravel, x, z, 1f, 2.6f, 0.8f, seed + 12); break;
                }
            }
            foreach (Vec3 at in f.Freight)
                s.Rect(s.Asphalt, at.X, at.Z, 3.5f, 3.5f, 0f, .05f, .65f, 1f, seed + 17);
            foreach (PropPlacement p in f.Props)
            {
                float x = p.Position.X, z = p.Position.Z, hx = p.Size.X * 0.5f, hz = p.Size.Z * 0.5f;
                switch (p.Kind)
                {
                    case "canopy":
                        // The gas station forecourt reaches out to the road.
                        s.Paved(s.Asphalt, x, z, hx, hz, p.Yaw, 5f, 6.2f, 1f, seed + 15);
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 6.5f, 10f, 0.85f, seed + 12);
                        break;
                    case "shop":
                        // Wide enough to join the canopy's forecourt into one lot.
                        s.Paved(s.Asphalt, x, z, hx, hz, p.Yaw, 4f, 5.2f, 0.95f, seed + 15);
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 4f, 7.5f, 0.8f, seed + 12);
                        break;
                    case "garage":
                    case "warehouse":
                        // A worn concrete apron and a gravel yard around the workshop buildings.
                        s.Paved(s.Asphalt, x, z, hx, hz, p.Yaw, 4f, 5.2f, 0.85f, seed + 15);
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 6f, 10f, 0.85f, seed + 12);
                        s.Rect(s.Dirt, x, z, hx, hz, p.Yaw, 8f, 13f, 0.6f, seed + 13);
                        break;
                    case "house":
                    case "clinic":
                    case "barn":
                    case "shack":
                        s.Rect(s.Dirt, x, z, hx, hz, p.Yaw, 0.8f, 2.8f, 0.85f, seed + 13);
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 0.2f, 1.1f, 0.6f, seed + 12);
                        break;
                    case "tent": s.Rect(s.Dirt, x, z, hx, hz, p.Yaw, 0.4f, 1.6f, 0.8f, seed + 13); break;
                    case "firepit": s.Disc(s.Dirt, x, z, 1.6f, 3.4f, 1f, seed + 13); break;
                    case "log_seat": s.Disc(s.Dirt, x, z, 0.8f, 1.8f, 0.7f, seed + 13); break;
                    case "silo":
                    case "transformer":
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 0.6f, 1.8f, 0.9f, seed + 12);
                        break;
                    case "pylon": s.Disc(s.Gravel, x, z, 1.2f, 2.2f, 0.8f, seed + 12); break;
                    case "cliff":
                        s.Rect(s.Rock, x, z, hx, hz, p.Yaw, 0.5f, 2f, 1f, seed + 14);
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 1.5f, 5f, 0.85f, seed + 12);
                        break;
                    case "power_pole_old":
                    case "sign":
                        s.Disc(s.Dirt, x, z, 0.3f, 1f, 0.6f, seed + 13);
                        break;
                    // Kesselmouth: pavements in front of terraces, mansion blocks and towers, gardens round
                    // the semis, yards round the docks' sheds, lawns and paths in the parks.
                    case "city_terrace":
                    case "city_midrise":
                    case "city_tower":
                    case "city_church":
                        if (p.InteriorRevision >= 4 && (p.Kind == "city_midrise" || p.Kind == "city_tower"))
                        {
                            s.Paved(s.Asphalt, x, z, hx, hz, p.Yaw, 6f, 7.25f, .91f, seed + 15);
                            s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 6.7f, 9f, .62f, seed + 12);
                            break;
                        }
                        s.Paved(s.Asphalt, x, z, hx, hz, p.Yaw, 0.5f, 3.2f, 0.9f, seed + 15);
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 1f, 5f, 0.5f, seed + 12);
                        break;
                    case "apartment":
                    case "platform":
                        // Enterable city buildings and station platforms: paved under and round them (no grass through the floor).
                        s.Paved(s.Asphalt, x, z, hx, hz, p.Yaw, 0.5f, 3.2f, 1f, seed + 15);
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 1f, 5f, 0.5f, seed + 12);
                        break;
                    case "city_semi":
                        s.Rect(s.Grass, x, z, hx, hz, p.Yaw, 1f, 7f, 0.9f, seed + 16);
                        s.Paved(s.Gravel, x, z, hx, hz, p.Yaw, 0.2f, 1.2f, 0.7f, seed + 12);
                        break;
                    case "city_shed":
                        s.Paved(s.Asphalt, x, z, hx, hz, p.Yaw, 2f, 6f, 0.85f, seed + 15);
                        s.Rect(s.Gravel, x, z, hx, hz, p.Yaw, 4f, 12f, 0.8f, seed + 12);
                        break;
                    case "city_park":
                        s.Rect(s.Grass, x, z, hx, hz, p.Yaw, -6f, 0f, 1f, seed + 16);
                        break;
                }
            }
            return s;
        }

        /// <summary>Replaces <paramref name="amount"/> of every layer with <paramref name="layer"/> (keeps the sum at 1).</summary>
        private static void Over(float[] w, int layer, float amount)
        {
            amount = Mathf.Clamp01(amount);
            if (amount <= 0f) return;
            for (int i = 0; i < w.Length; i++) w[i] *= 1f - amount;
            w[layer] += amount;
        }

        private static float Smooth(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        /// <summary>What lies on and near one terrain tile, gathered on the main thread so painting can run on a worker.</summary>
        public sealed class TileFeatures
        {
            public Segment[] Segments;
            public readonly List<NodeSeed> Nodes = new List<NodeSeed>();
            public readonly List<Vec3> Freight = new List<Vec3>();
            public readonly List<PropPlacement> Props = new List<PropPlacement>();
        }

        /// <summary>Collects the roads, nodes and props reaching a tile (main thread: chunked layouts grow while playing).</summary>
        public static TileFeatures CollectFeatures(WorldLayout layout, float ox, float oz, float size)
        {
            var f = new TileFeatures();
            var segments = new List<Segment>();
            foreach (RoadPath r in layout.Roads)
            {
                float streetLength = 0f, along = 0f;
                bool marked = r.Airside || r.StreetClass == "parking" || r.StreetClass == "loading";
                bool measure = marked || r.HasPavements;
                if (measure)
                    for (int i = 1; i < r.Points.Count; i++) streetLength += Vec3.DistanceXZ(r.Points[i - 1], r.Points[i]);
                for (int i = 0; i + 1 < r.Points.Count; i++)
                {
                    Vec3 a = r.Points[i], b = r.Points[i + 1];
                    float start = along;
                    float length = measure ? Vec3.DistanceXZ(a, b) : 0f;
                    along += length;
                    // Only segments that reach this tile matter.
                    float m = r.Width * 0.5f + 12f;
                    if (Mathf.Max(a.X, b.X) < ox - m || Mathf.Min(a.X, b.X) > ox + size + m || Mathf.Max(a.Z, b.Z) < oz - m || Mathf.Min(a.Z, b.Z) > oz + size + m) continue;
                    segments.Add(new Segment { Ax = a.X, Az = a.Z, Bx = b.X, Bz = b.Z, HalfWidth = r.Width * 0.5f, Paved = r.Paved && !r.Rail, Rail = r.Rail, HasPavements = r.HasPavements, StreetClass = r.StreetClass, Marked = marked, StartDistance = start, Length = length, StreetLength = streetLength });
                }
            }
            f.Segments = segments.ToArray();
            if (layout.IsChunked)
            {
                // The tile is a chunk: its own content and its neighbours' near the edges.
                int cx = WorldLayout.ChunkOf(ox + 1f), cz = WorldLayout.ChunkOf(oz + 1f);
                for (int z = cz - 1; z <= cz + 1; z++)
                    for (int x = cx - 1; x <= cx + 1; x++)
                    {
                        ChunkContent c = layout.GetChunk(x, z);
                        if (c == null) continue;
                        foreach (FixtureSeed site in c.Fixtures)
                            if (site.Key.StartsWith("freight:centre_", StringComparison.Ordinal) && Near(site.Position.X, site.Position.Z, ox, oz, size, 6f))
                                f.Freight.Add(site.Position);
                        foreach (NodeSeed n in c.Nodes)
                            if (Near(n.Position.X, n.Position.Z, ox, oz, size, 8f)) f.Nodes.Add(n);
                        foreach (PropPlacement p in c.Props)
                            if (Near(p.Position.X, p.Position.Z, ox, oz, size, 40f)) f.Props.Add(p);
                        foreach (PropPlacement p in c.Blocks)
                            if (Near(p.Position.X, p.Position.Z, ox, oz, size, 40f)) f.Props.Add(p);
                    }
            }
            else
            {
                foreach (NodeSeed n in layout.Nodes)
                    if (Near(n.Position.X, n.Position.Z, ox, oz, size, 8f)) f.Nodes.Add(n);
                foreach (PropPlacement p in layout.Props)
                    if (Near(p.Position.X, p.Position.Z, ox, oz, size, 40f)) f.Props.Add(p);
            }
            return f;
        }

        /// <summary>Paints the splat of one terrain tile from gathered features (pure C#, safe on a worker thread).</summary>
        public static GroundWeights PaintSplat(WorldLayout layout, int seed, float ox, float oz, float size, TileFeatures features,
            bool priority = true, GroundWeights.Pool pool = null, Func<bool> abandoned = null)
        {
            if (abandoned?.Invoke() == true) return null;
            bool hasPavements = Array.Exists(features.Segments, s => s.HasPavements || s.Marked);
            bool ruralBasin = layout.Version == 3 && (ox >= BasinWorld.BlockSize || oz >= BasinWorld.BlockSize) && !hasPavements;
            // Rural ground blends can span a metre. Pavement edges and crossing stripes need finer sampling.
            bool coastal = layout.Chunks is BasinWorld coast && coast.IsCoast;
            int res = ruralBasin || coastal ? SplatResolution / 2 : SplatResolution;
            int layers = hasPavements ? RoadPaintLayer + 1 : TerrainSurfaces.Count;
            var map = new GroundWeights(res, layers, ox, oz, size, pool);
            float cell = size / (res - 1);
            using Stamps stamps = BuildStamps(features, seed, ox, oz, size, res, pool);
            // Bucket by each road's influence. A wide airport apron must not enlarge every lane's bucket.
            const int block = 16;
            int across = (res + block - 1) / block;
            var candidates = new List<Segment>[across * across];
            foreach (Segment seg in features.Segments)
            {
                float reach = seg.HalfWidth + 6f;
                int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(seg.Ax, seg.Bx) - reach - ox) / (cell * block)));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(seg.Az, seg.Bz) - reach - oz) / (cell * block)));
                int x1 = Mathf.Min(across - 1, Mathf.FloorToInt((Mathf.Max(seg.Ax, seg.Bx) + reach - ox) / (cell * block)));
                int z1 = Mathf.Min(across - 1, Mathf.FloorToInt((Mathf.Max(seg.Az, seg.Bz) + reach - oz) / (cell * block)));
                for (int bz = z0; bz <= z1; bz++)
                    for (int bx = x0; bx <= x1; bx++)
                        (candidates[bz * across + bx] ??= new List<Segment>()).Add(seg);
            }
            var roads = Array.ConvertAll(candidates, list => list?.ToArray() ?? Array.Empty<Segment>());

            // Background tiles already have a worker. Keep their paint serial to avoid
            // nested thread-pool work. Split the initial load or a requested destination.
            void Rows(int start, int end)
            {
                var w = new float[layers];
                // Each writer owns two rows. The coast has its own discrete land-cover cells.
                var fields = layout.Chunks is BasinWorld basin && !basin.IsCoast &&
                    (ox >= BasinWorld.BlockSize || oz >= BasinWorld.BlockSize) && size == TileSize
                    ? new PaintBiomes(basin, ox, oz) : null;
                for (int z = start; z < end; z++)
                {
                    if (abandoned?.Invoke() == true) return;
                    float wz = oz + z * cell;
                    fields?.BeginRow(wz);
                    for (int x = 0; x < res; x++)
                    {
                        float wx = ox + x * cell;
                        Array.Clear(w, 0, layers);
                        PaintTexel(layout, seed, roads[(z / block) * across + x / block], stamps, x, z, wx, wz, w, fields);
                        map.Set(x, z, w);
                    }
                }
            }
            if (priority) Parallel.Invoke(() => Rows(0, res / 2), () => Rows(res / 2, res));
            else Rows(0, res);
            // Both writers have finished. A subsequent paint overwrites every texel.
            if (abandoned?.Invoke() == true)
            {
                pool?.Return(map);
                return null;
            }
            return map;
        }

        /// <summary>
        /// Interpolate the broad biome colours only. Relief, road edges, snow slope,
        /// water, noise and surface stamps still use the original texel positions.
        /// The 4 m lattice aligns on tile edges. Scratch stays on the paint worker.
        /// </summary>
        public sealed class PaintBiomes
        {
            private const int Step = 4, Cells = (int)TileSize / Step;
            private readonly BasinWorld _basin;
            private readonly float _x, _z;
            private BiomeSample[] _lo = new BiomeSample[Cells + 1], _hi = new BiomeSample[Cells + 1];
            private int _row = -2;
            private float _tz;

            public PaintBiomes(BasinWorld basin, float x, float z)
            {
                _basin = basin;
                _x = x;
                _z = z;
            }

            private void Fill(BiomeSample[] target, int row)
            {
                float z = _z + row * Step;
                for (int i = 0; i <= Cells; i++) target[i] = _basin.Biome(_x + i * Step, z);
            }

            public void BeginRow(float z)
            {
                float f = Mathf.Clamp((z - _z) / Step, 0, Cells);
                int row = Mathf.Min((int)f, Cells - 1);
                _tz = f - row;
                if (row == _row) return;
                if (row == _row + 1) (_lo, _hi) = (_hi, _lo);
                else Fill(_lo, row);
                Fill(_hi, row + 1);
                _row = row;
            }

            public BiomeSample Sample(float x)
            {
                float f = Mathf.Clamp((x - _x) / Step, 0, Cells);
                int i = Mathf.Min((int)f, Cells - 1);
                float tx = f - i, tz = _tz;
                ref BiomeSample a = ref _lo[i], b = ref _lo[i + 1], c = ref _hi[i], d = ref _hi[i + 1];
                float Blend(float p, float q, float r, float s)
                {
                    float lo = p + tx * (q - p);
                    return lo + tz * (r + tx * (s - r) - lo);
                }
                return new BiomeSample
                {
                    Forest = Blend(a.Forest, b.Forest, c.Forest, d.Forest),
                    Farm = Blend(a.Farm, b.Farm, c.Farm, d.Farm),
                    Moor = Blend(a.Moor, b.Moor, c.Moor, d.Moor),
                    Marsh = Blend(a.Marsh, b.Marsh, c.Marsh, d.Marsh),
                    Mountain = Blend(a.Mountain, b.Mountain, c.Mountain, d.Mountain),
                    Badlands = Blend(a.Badlands, b.Badlands, c.Badlands, d.Badlands),
                    Beach = Blend(a.Beach, b.Beach, c.Beach, d.Beach),
                    City = Blend(a.City, b.City, c.City, d.City),
                    Snow = Blend(a.Snow, b.Snow, c.Snow, d.Snow),
                    Lakes = Blend(a.Lakes, b.Lakes, c.Lakes, d.Lakes)
                };
            }
        }

        private static void PaintTexel(WorldLayout layout, int seed, Segment[] segs, Stamps stamps, int sx, int sz, float x, float z, float[] w, PaintBiomes biomes)
        {
            float h = layout.HeightAt(x, z);
            float slope = layout.Height.SlopeDegrees(x, z);
            var terrain = layout.Chunks as BasinWorld;
            var fields = terrain?.SurfaceNoise;
            bool basinGround = fields != null && (terrain.IsCoast || x > BasinWorld.BlockSize || z > BasinWorld.BlockSize);
            float n1 = basinGround ? fields.Soil(x, z) : Noise.Fbm(seed + 501, x * 0.016f, z * 0.016f, 4);
            float n2 = basinGround ? fields.Outcrops(x, z) : Noise.Fbm(seed + 502, x * 0.06f, z * 0.06f, 3);
            float n3 = Noise.Fbm(seed + 503, x * 0.28f, z * 0.28f, 2);
            float n4 = Noise.Value(seed + 504, x * 1.3f, z * 1.3f);
            // Shores follow the nearest river or lake; the valley lake uses the water line.
            layout.WaterNear(x, z, 8f, out float water);
            bool region = layout.Version >= 2;
            int si = stamps.Index(sx, sz);

            // Natural ground: meadow, drying out in broad patches, higher up and on the slopes.
            w[TerrainSurfaces.Meadow] = 1f;
            float lakeLush = Smooth(water + 6f, water + 2f, h);
            float dry = Smooth(0.12f, 0.45f, n1 * 0.8f + n2 * 0.45f + n3 * 0.12f + (region ? Smooth(70f, 130f, h) : Smooth(32f, 60f, h)) * 0.35f + Smooth(8f, 22f, slope) * 0.2f - lakeLush * 0.4f);
            Over(w, TerrainSurfaces.DryGrass, dry * 0.8f);

            // Forest floor where the generator plants the forest, and needle skirts under every tree.
            // The basin paints its woodland by biome (PaintBiome); the region and the valley by their own formulas.
            float forestNoise = layout.IsChunked ? -1f : region ? WorldGenerator.RegionForest(seed, x, z) : Noise.Fbm(seed + 77, x * 0.011f, z * 0.011f, 3) + (256f - x) / 256f * 0.25f;
            float forest = Smooth(-0.1f, 0.18f, forestNoise + n3 * 0.08f) * 0.6f;
            forest = Mathf.Max(forest, stamps.Forest[si]);
            Over(w, TerrainSurfaces.ForestFloor, forest);

            // Bare, trampled patches in the open.
            float bare = Smooth(0.4f, 0.62f, n2 + n3 * 0.35f) * 0.55f * (1f - forest);
            Over(w, TerrainSurfaces.Dirt, bare);

            // Rock on steep ground and outcrops along the northern ridge.
            float rock = Smooth(24f, 34f, slope + n3 * 6f + n4 * 2f);
            float rockLine = region ? 125f : 52f;
            rock = Mathf.Max(rock, Smooth(rockLine, rockLine + 10f, h + n2 * 8f) * Smooth(0.05f, 0.35f, n2 + n3 * 0.3f));
            // Snow-dusted scree on the highest peaks of the region.
            if (region) rock = Mathf.Max(rock, Smooth(170f, 190f, h + n2 * 10f));
            Over(w, TerrainSurfaces.Gravel, Smooth(16f, 26f, slope + n3 * 6f) * 0.35f * (1f - rock));
            Over(w, TerrainSurfaces.Rock, Mathf.Max(rock, stamps.Rock[si]));

            // Lake shore: silt below and around the waterline, a pebble band right at it.
            float shore = Smooth(water + 1.4f + n3 * 0.6f, water + 0.35f, h);
            Over(w, TerrainSurfaces.Shore, shore);
            float band = Smooth(0.45f, 0.1f, Mathf.Abs(h - (water + 0.05f)) + n4 * 0.12f);
            Over(w, TerrainSurfaces.Gravel, band * 0.55f);

            // Only the valley and Greater Millbrook use these local ground stamps.
            if (!basinGround) PaintPoi(layout, x, z, n2, n3, n4, w);
            float snow = layout.Chunks is BasinWorld basin ? PaintBiome(biomes?.Sample(x) ?? basin.Biome(x, z), x, z, h, slope, water, n1, n2, n3, n4, w) : 0f;

            // Objects standing on the ground.
            Over(w, TerrainSurfaces.Meadow, stamps.Grass[si]);
            Over(w, TerrainSurfaces.Gravel, stamps.Gravel[si]);
            Over(w, TerrainSurfaces.Dirt, stamps.Dirt[si] * (0.75f + n4 * 0.25f));
            Over(w, TerrainSurfaces.Asphalt, stamps.Asphalt[si] * (0.9f + n4 * 0.1f));
            if (snow > 0.01f) Over(w, TerrainSurfaces.Snow, snow);

            if (terrain != null && terrain.HasHillside && w.Length > PavingLayer &&
                z > 7007 && z < 7131 && x > 813 && x < 1527)
            {
                bool common = x < 1000;
                float east = x - (common ? 857 : 1465), north = z - (common ? 7063 : 7069);
                float r = Mathf.Sqrt(east * east + north * north);
                float path = Mathf.Abs(r - (common ? 19 : 22));
                float axis = Mathf.Min(Mathf.Abs(east), Mathf.Abs(north));
                float walk = Mathf.Max(Smooth(2.5f, 1.4f, path),
                    Smooth(2.6f, 1.4f, axis) * (common ? Smooth(40, 36, r) : Smooth(39, 36, r)));
                Over(w, PavingLayer, Mathf.Max(walk, Smooth(common ? 5 : 10, common ? 4 : 9, r)));
            }
            if (terrain != null && terrain.HasNorthbridge && !terrain.HasHillside && w.Length > PavingLayer &&
                x > 1360 && x < 1470 && z > 6970 && z < 7060)
            {
                // Cross paths, civic apron and a lawn in the block east of the bus stop.
                float dx = Mathf.Abs(x - 1415), dz = Mathf.Abs(z - 7015);
                float walk = Mathf.Min(Mathf.Min(dx, dz), Mathf.Min(53 - dx, 43 - dz));
                Over(w, PavingLayer, Mathf.Max(Smooth(3.5f, 2.5f, walk), Smooth(16, 15, Mathf.Max(dx, dz))));
            }
            PaintRoad(segs, x, z, n3, n4, w, terrain != null && terrain.HasHillside);
        }

        private static void PaintRoad(Segment[] segs, float x, float z, float n3, float n4, float[] w, bool hillside)
        {
            float best = float.MaxValue;
            int bi = -1;
            float nearestT = 0f;
            for (int i = 0; i < segs.Length; i++)
            {
                Segment s = segs[i];
                float abx = s.Bx - s.Ax, abz = s.Bz - s.Az;
                float len2 = abx * abx + abz * abz;
                float t = len2 < 1e-6f ? 0f : Mathf.Clamp01(((x - s.Ax) * abx + (z - s.Az) * abz) / len2);
                float cx = s.Ax + abx * t - x, cz = s.Az + abz * t - z;
                float d = cx * cx + cz * cz;
                // Apply the same cut-off at each texel, independent of the containing bucket.
                float reach = s.HalfWidth + 6f;
                if (d <= reach * reach && d < best)
                {
                    best = d;
                    bi = i;
                    nearestT = t;
                }
            }
            if (bi < 0) return;
            float dist = Mathf.Sqrt(best);
            Segment r = segs[bi];
            float half = r.HalfWidth;
            if (dist > half + 6f) return;

            if (r.HasPavements)
            {
                bool avenue = r.StreetClass == "avenue";
                float width = avenue ? 3.6f : r.HalfWidth >= 5.5f ? 2.8f : 1.8f;
                Over(w, PavingLayer, Smooth(half + width + 0.25f, half + width - 0.2f, dist));
                Over(w, TerrainSurfaces.Asphalt, Smooth(half + 0.18f, half - 0.18f, dist));
                if (avenue && dist < half && nearestT > 0 && nearestT < 1)
                {
                    float along = Mathf.Abs(r.Ax - r.Bx) > Mathf.Abs(r.Az - r.Bz) ? x : z;
                    float crossing = Mathf.Max(Mathf.Abs(x - 1360), Mathf.Abs(z - 6970));
                    float paint = Smooth(.4f, .07f, Mathf.Abs(dist - (half - .5f)));
                    if (hillside)
                    {
                        // Four crossings use mesh stripes at the boulevard. Keep edge
                        // paint off the intersection and soften it on the curving lanes.
                        paint *= crossing < 13 ? 0 : .48f;
                        if (crossing > 14 && Mathf.Repeat(along, 10) < 5)
                            paint = Mathf.Max(paint, .65f * Smooth(.41f, .05f, dist));
                    }
                    else if (crossing > 8 && crossing < 12)
                        paint = Smooth(.59f, .23f, Mathf.Abs(Mathf.Repeat(dist + .75f, 1.5f) - .75f));
                    else if (crossing > 14 && Mathf.Repeat(along, 10) < 5)
                        paint = Mathf.Max(paint, Smooth(.47f, .1f, dist));
                    Over(w, RoadPaintLayer, paint * (.77f + n4 * .14f));
                }
                else if (half >= 5.5f && dist < half - 0.5f)
                {
                    float along = r.StartDistance + nearestT * r.Length;
                    float fromJunction = Mathf.Min(along, r.StreetLength - along);
                    float wear = 0.70f + n4 * 0.22f;
                    // Zebra crossings stop at the kerb. Leave junctions clear and carry the dash phase
                    // across the curved midpoint of the street, including when it spans two terrain tiles.
                    if (fromJunction > 9f && fromJunction < 11.8f)
                        Over(w, RoadPaintLayer, wear * Smooth(0.48f, 0.12f, Mathf.Abs(Mathf.Repeat(dist + 0.6f, 1.2f) - 0.6f)));
                    else if (fromJunction > 14f && Mathf.Repeat(along, 9f) < 3f)
                        Over(w, RoadPaintLayer, wear * 0.57f * Smooth(0.46f, 0.03f, dist));
                }
                return;
            }

            // The terminal, depot and emergency approach use the city's existing paint layer.
            // Mark distances along the whole route, including segments split across a tile edge.
            if (r.Marked)
            {
                Over(w, TerrainSurfaces.Asphalt, Smooth(half + .25f, half - .25f, dist));
                if (dist >= half || nearestT <= 0 || nearestT >= 1) return;
                float along = r.StartDistance + nearestT * r.Length;
                float end = Mathf.Min(along, r.StreetLength - along);
                float paint = 0;
                if (r.StreetClass == "runway")
                {
                    paint = Smooth(.65f, .1f, Mathf.Abs(dist - half + .9f));
                    if (end > 4 && end < 12 && dist > 1 && dist < half - 2)
                        paint = Smooth(.75f, .3f, Mathf.Abs(Mathf.Repeat(dist, 2f) - 1f));
                    if (end > 16 && Mathf.Repeat(along, 14f) < 7) paint = Mathf.Max(paint, Smooth(.8f, .18f, dist));
                }
                else if (r.StreetClass == "taxiway") paint = Smooth(.55f, .06f, dist);
                else if (end > 5)
                {
                    float pitch = r.StreetClass == "parking" ? 3 : r.StreetClass == "apron" ? 26 : 4;
                    float bay = Mathf.Abs(Mathf.Repeat(along, pitch) - pitch * .5f);
                    if (r.StreetClass == "loading") bay = Mathf.Abs(Mathf.Repeat(along + dist, pitch) - pitch * .5f);
                    if (dist > half * .35f || r.StreetClass == "loading") paint = Smooth(.44f, .04f, bay);
                    paint = Mathf.Max(paint, Smooth(.5f, .04f, Mathf.Abs(dist - half + .65f)));
                }
                if (paint > 0) Over(w, RoadPaintLayer, paint * (.72f + .2f * n4));
                return;
            }

            // Unkempt verge of dry grass along every road.
            Over(w, TerrainSurfaces.DryGrass, Smooth(half + 5.5f + n3, half + 2f, dist) * 0.55f);
            if (r.Paved)
            {
                // Gravel shoulder, then old asphalt crumbling at the edge.
                Over(w, TerrainSurfaces.Gravel, Smooth(half + 1.9f + n3 * 0.6f, half + 0.7f, dist) * 0.85f);
                Over(w, TerrainSurfaces.Dirt, Smooth(half + 1.2f, half + 0.3f, dist) * Smooth(0.1f, 0.6f, n4) * 0.5f);
                Over(w, TerrainSurfaces.Asphalt, Smooth(half + 0.2f + n4 * 0.35f, half - 0.3f, dist));
            }
            else
            {
                // A dirt track: two wheel ruts with a grassy strip down the middle.
                float track = Smooth(half + 0.8f + n3 * 0.5f, half - 0.3f, dist);
                float rut = Smooth(0.6f, 0.2f, Mathf.Abs(dist - 1.05f));
                float centre = Smooth(0.5f, 0.15f, dist + n4 * 0.1f);
                Over(w, TerrainSurfaces.Dirt, track * (0.6f + rut * 0.4f) * (1f - centre * 0.7f));
                Over(w, TerrainSurfaces.Gravel, track * rut * Smooth(0f, 0.5f, n4) * 0.35f);
            }
        }

        /// <summary>
        /// The Kessel Basin's ground by biome: snow on the high Greyspine, sand on beaches and red sand
        /// and bare rock in the Scar, heather and peat on the moor, mud and reeds in the marsh, a patchwork
        /// of ploughed, ripe and grazed fields on the farmland, and worn urban ground in Kesselmouth.
        /// </summary>
        private static float PaintBiome(BiomeSample b, float x, float z, float h, float slope, float water, float n1, float n2, float n3, float n4, float[] w)
        {
            if (b.Forest > 0.05f) Over(w, TerrainSurfaces.ForestFloor, Smooth(0.05f, 0.5f, b.Forest) * 0.6f);
            if (b.Farm > 0.05f)
            {
                float wx = x + Noise.Fbm(401, x * 0.004f, z * 0.004f, 2) * 40f, wz = z + Noise.Fbm(402, x * 0.004f, z * 0.004f, 2) * 40f;
                int fx = Mathf.FloorToInt(wx / 260f), fz = Mathf.FloorToInt(wz / 210f);
                float kind = Noise.Hash01(403, fx, fz);
                float edge = Mathf.Min(Mathf.Min(Mathf.Repeat(wx, 260f), 260f - Mathf.Repeat(wx, 260f)), Mathf.Min(Mathf.Repeat(wz, 210f), 210f - Mathf.Repeat(wz, 210f)));
                float inField = Smooth(3f, 7f, edge) * b.Farm;
                if (kind < 0.35f)
                {
                    float furrow = 0.5f + 0.5f * Mathf.Sin(((kind < 0.17f ? wx : wz) * Mathf.PI * 2f / 1.6f) + n4 * 0.5f);
                    Over(w, TerrainSurfaces.Dirt, inField * (0.7f + furrow * 0.3f));
                }
                else if (kind < 0.7f) Over(w, TerrainSurfaces.DryGrass, inField * 0.9f);
                else Over(w, TerrainSurfaces.Meadow, inField * 0.8f);
            }
            if (b.Moor > 0.05f)
            {
                Over(w, TerrainSurfaces.DryGrass, b.Moor * 0.65f);
                Over(w, TerrainSurfaces.ForestFloor, b.Moor * Smooth(0.1f, 0.4f, n2 + n3 * 0.4f) * 0.5f); // heather
                Over(w, TerrainSurfaces.Dirt, b.Moor * Smooth(0.35f, 0.6f, n1 + n4 * 0.2f) * 0.5f); // peat
            }
            if (b.Marsh > 0.05f)
            {
                Over(w, TerrainSurfaces.Shore, b.Marsh * Smooth(water + 2.2f, water + 0.6f, h));
                Over(w, TerrainSurfaces.Meadow, b.Marsh * Smooth(water + 1f, water + 2.5f, h) * 0.5f);
            }
            if (b.Badlands > 0.05f)
            {
                Over(w, TerrainSurfaces.Sand, b.Badlands * 0.8f);
                Over(w, TerrainSurfaces.Rock, b.Badlands * Smooth(14f, 26f, slope + n3 * 6f));
                Over(w, TerrainSurfaces.Gravel, b.Badlands * Smooth(0.25f, 0.55f, n2) * 0.4f);
            }
            if (b.Beach > 0.05f) Over(w, TerrainSurfaces.Sand, b.Beach * Smooth(water + 6f, water + 2f, h));
            if (b.City > 0.05f)
            {
                // Vacant lots and verges between the stamped pavements.
                Over(w, TerrainSurfaces.DryGrass, b.City * 0.45f);
                Over(w, TerrainSurfaces.Gravel, b.City * Smooth(0.2f, 0.45f, n2 + n4 * 0.2f) * 0.5f);
            }
            if (b.Mountain > 0.05f) Over(w, TerrainSurfaces.Rock, b.Mountain * Smooth(380f, 460f, h + n2 * 30f) * Smooth(0.2f, 0.4f, n3 + 0.3f));
            // Snow is laid last (after the rings stamped round rocks), except on cliffs.
            return b.Snow * (1f - Smooth(38f, 52f, slope) * 0.7f);
        }

        private static void PaintPoi(WorldLayout layout, float x, float z, float n2, float n3, float n4, float[] w)
        {
            PoiInfo poi = layout.PoiAt(x, z);
            if (poi == null) return;
            float dx = x - poi.Center.X, dz = z - poi.Center.Z;
            float d = Mathf.Sqrt(dx * dx + dz * dz) / poi.Radius;
            float rag = n3 * 0.08f + n4 * 0.03f;
            switch (poi.Kind)
            {
                case "camp":
                    // The clearing: open meadow, trodden around the fire (stamped from the props).
                    Over(w, TerrainSurfaces.Meadow, Smooth(1.1f, 0.6f, d) * 0.85f);
                    break;
                case "residential":
                    // Overgrown lawns and worn ground between the houses.
                    Over(w, TerrainSurfaces.DryGrass, Smooth(1f, 0.7f, d) * 0.35f);
                    Over(w, TerrainSurfaces.Dirt, Smooth(1f, 0.6f, d) * Smooth(0.2f, 0.5f, n2 + n3 * 0.3f) * 0.5f);
                    break;
                case "fuel":
                case "workshop":
                    // Paved aprons are stamped around the buildings; the rest is neglected verge.
                    Over(w, TerrainSurfaces.DryGrass, Smooth(1f, 0.6f, d) * 0.35f);
                    Over(w, TerrainSurfaces.Dirt, Smooth(1f, 0.5f, d) * Smooth(0.15f, 0.45f, n2 + n3 * 0.3f) * 0.45f);
                    break;
                case "substation":
                    // A crisp gravel bed inside the fence.
                    float inside = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz));
                    Over(w, TerrainSurfaces.Gravel, Smooth(11.8f, 11.2f, inside + n4 * 0.15f));
                    Over(w, TerrainSurfaces.DryGrass, Smooth(1f, 0.8f, d) * Smooth(11.2f, 12.5f, inside) * 0.5f);
                    break;
                case "quarry":
                    Over(w, TerrainSurfaces.Gravel, Smooth(0.95f + rag, 0.7f, d) * 0.8f);
                    Over(w, TerrainSurfaces.Dirt, Smooth(0.9f + rag, 0.6f, d) * Smooth(-0.2f, 0.25f, n2) * 0.5f);
                    Over(w, TerrainSurfaces.Rock, Smooth(0.85f + rag, 0.6f, d) * Smooth(0.1f, 0.4f, n2 + n3 * 0.4f) * 0.8f);
                    break;
                case "farm":
                    // Ploughed rows in the fibre field and a trodden yard.
                    if (x > 234f && x < 264f && z > 90f && z < 114f)
                    {
                        float edge = Mathf.Min(Mathf.Min(x - 234f, 264f - x), Mathf.Min(z - 90f, 114f - z));
                        float furrow = 0.5f + 0.5f * Mathf.Sin(z * Mathf.PI * 2f / 1.5f + n4 * 0.6f);
                        Over(w, TerrainSurfaces.Dirt, Smooth(0f, 1.5f, edge + n3) * (0.45f + Smooth(0.35f, 0.75f, furrow) * 0.5f));
                    }
                    Over(w, TerrainSurfaces.Dirt, Smooth(0.5f + rag, 0.3f, d) * 0.55f);
                    Over(w, TerrainSurfaces.DryGrass, Smooth(1f, 0.6f, d) * 0.25f);
                    break;
            }
        }

        // ------------------------------------------------------------------ water

        /// <summary>
        /// The world's water surfaces: the valley lake, a ribbon along each river at its (falling)
        /// level, in chunks so they cull, and a disc for each lake. Edges run under the banks.
        /// </summary>
        public static GameObject BuildWater(WorldLayout layout, Transform parent)
        {
            var root = new GameObject("Water");
            root.transform.SetParent(parent, false);
            root.layer = 4; // built-in Water layer
            float size = layout.LakeRadius * 3f;
            if (size > 0f)
                Shapes.Part(root.transform, "Lake", MeshFactory.Quad, WaterMaterial(),
                    new Vector3(layout.LakeCenter.X, layout.WaterLevel, layout.LakeCenter.Z), new Vector3(size, size, 1f), Quaternion.Euler(90f, 0f, 0f), false).layer = 4;
            if (layout.Chunks is BasinWorld basin)
            {
                // The sea: strips along the coast from just inland of the shore to the map's edge, at sea level.
                const float strip = 2048f;
                for (float z = 0f; z < layout.Size; z += strip)
                {
                    float coast = basin.IsCoast ? -1000f : Mathf.Min(basin.CoastX(z), basin.CoastX(z + strip)) - 3000f;
                    float w = layout.Size + 4000f - coast;
                    Shapes.Part(root.transform, "Sea", MeshFactory.Quad, WaterMaterial(),
                        new Vector3(coast + w * 0.5f, layout.SeaLevel, z + strip * 0.5f), new Vector3(w, strip, 1f), Quaternion.Euler(90f, 0f, 0f), false).layer = 4;
                }
            }
            foreach (RiverPath river in layout.Rivers)
            {
                const int chunk = 16;
                for (int start = 0; start + 1 < river.Points.Count; start += chunk)
                {
                    int end = Mathf.Min(river.Points.Count - 1, start + chunk);
                    var mb = new MeshBuilder();
                    int prev = -1;
                    for (int i = start; i <= end; i++)
                    {
                        Vec3 a = river.Points[Mathf.Max(0, i - 1)], b = river.Points[Mathf.Min(river.Points.Count - 1, i + 1)];
                        var dir = new Vector3(b.X - a.X, 0f, b.Z - a.Z).normalized;
                        var side = new Vector3(-dir.z, 0f, dir.x) * (river.Width * 0.5f + 4f);
                        var c = new Vector3(river.Points[i].X, river.Points[i].Y, river.Points[i].Z);
                        int l0 = mb.Vertex(c - side, Vector3.up), r0 = mb.Vertex(c + side, Vector3.up);
                        if (prev >= 0)
                        {
                            mb.Triangle(prev, r0, l0);
                            mb.Triangle(prev, prev + 1, r0);
                        }
                        prev = l0;
                    }
                    Shapes.Mesh(root.transform, river.Name + " " + start, mb.Build(river.Name), WaterMaterial(), Vector3.zero, null, false).layer = 4;
                }
            }
            foreach (LakeInfo lake in layout.Lakes)
            {
                var mb = new MeshBuilder();
                const int sides = 72;
                float r = lake.Radius * 1.12f;
                int centre = mb.Vertex(Vector3.zero, Vector3.up);
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides;
                    mb.Vertex(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), Vector3.up);
                    if (i > 0) mb.Triangle(centre, centre + i + 1, centre + i);
                }
                Shapes.Mesh(root.transform, lake.Name, mb.Build(lake.Name), WaterMaterial(), new Vector3(lake.Center.X, lake.Level, lake.Center.Z), null, false).layer = 4;
            }
            return root;
        }

        /// <summary>The lake material (Afterfall/Water) with its procedural ripple normal map.</summary>
        private static Material WaterMaterial()
        {
            if (_waterMaterial != null) return _waterMaterial;
            _waterMaterial = new Material(MaterialLibrary.Water()) { name = "Afterfall Lake" };
            if (_ripples == null)
            {
                TerrainMaps m = TerrainSurfaces.WaterRipples(256);
                var px = new byte[m.Size * m.Size * 4];
                for (int p = 0; p < m.Size * m.Size; p++)
                {
                    int o = p * 4;
                    px[o] = ToByte(m.Normal[o] * 0.5f + 0.5f);
                    px[o + 1] = ToByte(m.Normal[o + 1] * 0.5f + 0.5f);
                    px[o + 2] = ToByte(m.Normal[o + 2] * 0.5f + 0.5f);
                    px[o + 3] = ToByte(m.Normal[o + 3]);
                }
                _ripples = Upload("Lake ripples", m.Size, px, true);
            }
            if (_waterMaterial.HasProperty("_RippleMap"))
            {
                _waterMaterial.SetTexture("_RippleMap", _ripples);
                _waterMaterial.SetFloat("_RippleTile", 1f / TerrainSurfaces.RippleTileMeters);
            }
            return _waterMaterial;
        }

        /// <summary>Invisible walls at the map edge so the player cannot leave the playable region.</summary>
        public static void BuildBoundary(WorldLayout layout, Transform parent)
        {
            float s = layout.Size;
            var root = new GameObject("Boundary").transform;
            root.SetParent(parent, false);
            void Wall(Vector3 c, Vector3 size)
            {
                var go = new GameObject("Edge");
                go.transform.SetParent(root, false);
                go.transform.localPosition = c;
                go.AddComponent<BoxCollider>().size = size;
                go.layer = Layers.Prop;
            }
            Wall(new Vector3(s * 0.5f, 50, -1), new Vector3(s + 4, 200, 2));
            Wall(new Vector3(s * 0.5f, 50, s + 1), new Vector3(s + 4, 200, 2));
            Wall(new Vector3(-1, 50, s * 0.5f), new Vector3(2, 200, s + 4));
            Wall(new Vector3(s + 1, 50, s * 0.5f), new Vector3(2, 200, s + 4));
        }

        public static Transform BuildProps(WorldLayout layout, Transform parent)
        {
            var root = new GameObject("Props").transform;
            root.SetParent(parent, false);
            foreach (PropPlacement p in layout.Props)
            {
                GameObject go = PropBuilder.Build(p);
                if (go == null) continue;
                go.transform.SetParent(root, false); // built in world coordinates: they become local ones under the anchor
                Shapes.SetLayerRecursive(go, Layers.Prop);
            }
            return root;
        }
    }

    /// <summary>
    /// Temporary splat weights for one terrain upload (layer-interleaved, row 0 at z = 0).
    /// </summary>
    public sealed class GroundWeights
    {
        public readonly int Resolution;
        public readonly int Layers;
        // Match Unity control textures in groups of four. No per-pixel float expansion
        // or repeated SetAlphamaps updates on the main thread.
        private readonly Color32[][] _maps;
        internal float[,] Heights;
        public int MapCount => _maps.Length;
        /// <summary>World metres between texel centres.</summary>
        public readonly float Texel;
        /// <summary>The tile's south-west corner and side in world metres.</summary>
        public readonly float OriginX, OriginZ, Size;

        // Local to one game. Two complete buffers cover the normal background queue.
        // Workers overwrite every channel, every height and every texel before publication.
        public sealed class Pool
        {
            // Scratch belongs to this world. Keep at most 16 MiB of idle pages,
            // and never hand another worker an uncleared mask.
            private readonly Stack<float[]> _masks = new Stack<float[]>();

            internal float[] RentMask()
            {
                float[] page;
                lock (_masks)
                {
                    if (_masks.Count == 0) return null;
                    page = _masks.Pop();
                }
                Array.Clear(page, 0, page.Length);
                return page;
            }

            internal void ReturnMask(float[] page)
            {
                lock (_masks)
                    if (_masks.Count < 1024) _masks.Push(page);
            }

            private readonly List<GroundWeights> _spares = new List<GroundWeights>(2);

            internal GroundWeights Rent(int resolution, int layers)
            {
                lock (_spares)
                    for (int i = 0; i < _spares.Count; i++)
                    {
                        GroundWeights spare = _spares[i];
                        if (spare.Resolution != resolution || spare.Layers != layers) continue;
                        _spares.RemoveAt(i);
                        return spare;
                    }
                return null;
            }

            internal void Return(GroundWeights weights)
            {
                lock (_spares)
                {
                    if (_spares.Count == 2) _spares.RemoveAt(0);
                    _spares.Add(weights);
                }
            }
        }

        public GroundWeights(int resolution, int layers, float originX, float originZ, float size, Pool pool = null)
        {
            Resolution = resolution;
            Layers = layers;
            var spare = pool?.Rent(resolution, layers);
            Heights = spare?.Heights;
            _maps = spare?._maps ?? new Color32[(layers + 3) / 4][];
            if (spare == null)
                for (int i = 0; i < _maps.Length; i++) _maps[i] = new Color32[resolution * resolution];
            OriginX = originX;
            OriginZ = originZ;
            Size = size;
            Texel = size / (resolution - 1);
        }

        /// <summary>Stores normalised weights for one texel.</summary>
        public void Set(int x, int z, float[] w)
        {
            float sum = 0f;
            for (int l = 0; l < Layers; l++) sum += w[l];
            float k = sum > 1e-5f ? 255f / sum : 0f;
            int index = z * Resolution + x;
            byte Value(int channel) => channel < Layers ? (byte)Mathf.Clamp(Mathf.RoundToInt(w[channel] * k), 0, 255) : (byte)0;
            for (int i = 0; i < _maps.Length; i++)
            {
                int l = i * 4;
                _maps[i][index] = new Color32(Value(l), Value(l + 1), Value(l + 2), Value(l + 3));
            }
        }

        /// <summary>Bilinear weights (0..1) at a world position.</summary>
        public void Sample(float x, float z, float[] w)
        {
            float fx = Mathf.Clamp((x - OriginX) / Texel, 0f, Resolution - 1.001f), fz = Mathf.Clamp((z - OriginZ) / Texel, 0f, Resolution - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            int o = iz * Resolution + ix;
            for (int l = 0; l < Layers && l < w.Length; l++)
            {
                Color32[] pixels = _maps[l / 4];
                int c = l % 4;
                float lo = Mathf.Lerp(pixels[o][c], pixels[o + 1][c], tx);
                float hi = Mathf.Lerp(pixels[o + Resolution][c], pixels[o + Resolution + 1][c], tx);
                w[l] = Mathf.Lerp(lo, hi, tz) / 255f;
            }
        }

        /// <summary>Upload a single control texture on the main thread.</summary>
        public void Upload(TerrainData data, int index)
        {
            Texture2D control = data.GetAlphamapTexture(index);
            // Color32 is RGBA in memory. Bypass conversion only for that exact texture format.
            if (control.format == TextureFormat.RGBA32) control.SetPixelData(_maps[index], 0);
            else control.SetPixels32(_maps[index]);
            control.Apply(true, false);
        }
    }
}
