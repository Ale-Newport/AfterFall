using System.Threading.Tasks;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What the ground is made of: every layer of <see cref="TerrainSurfaces"/>, the city's paving, road paint and the
    /// basin's earth as slices of two texture arrays, which the ground shader (AfterfallTerrain.shader) blends in one
    /// pass. Colour with smoothness in alpha; and the slope in red and green with the height, which decides what shows
    /// where two layers meet, in blue. Made once on workers when the game starts and shared by every tile.
    /// </summary>
    internal static class GroundSurfaces
    {
        internal const int Paving = TerrainSurfaces.Count, RoadPaint = Paving + 1, BasinEarth = RoadPaint + 1, Count = BasinEarth + 1;

        private static readonly int ColorId = Shader.PropertyToID("_AfterfallGroundColor"), ReliefId = Shader.PropertyToID("_AfterfallGroundRelief"),
            ShapeId = Shader.PropertyToID("_AfterfallGroundShape"), ToneId = Shader.PropertyToID("_AfterfallGroundTone");

        private sealed class Pixels
        {
            public byte[] Color, Relief;
            public Vector4 Mean;
        }

        private static Task<Pixels[]> _pending;
        private static Texture2DArray _color, _relief;

        // Mean linear colours. The two authored materials are in compressed textures nobody can read back: measured once.
        private static readonly Vector4[] Tones = new Vector4[Count];
        private static readonly Vector4 PavingTone = new Vector4(0.393f, 0.375f, 0.323f), EarthTone = new Vector4(0.129f, 0.09f, 0.047f), PaintTone = new Vector4(0.72f, 0.69f, 0.58f);

        /// <summary>The mean linear colour of a layer (the far land and the shader's own distance use it).</summary>
        internal static Color Tone(int layer) => new Color(Tones[layer].x, Tones[layer].y, Tones[layer].z, 1f);

        internal static Task FinishWarmup()
        {
            Task running = _pending;
            _pending = null;
            return running ?? Task.CompletedTask;
        }

        /// <summary>Starts making the textures in the background as soon as the game launches.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Prepare()
        {
            if (_color == null && _pending == null) _pending = Task.Run(Generate);
        }

        /// <summary>Whether the ground can be drawn; uploads the textures on the first call after they are finished.</summary>
        internal static bool Ready()
        {
            if (_color != null) return true;
            _pending ??= Task.Run(Generate);
            if (!_pending.IsCompleted) return false;
            Pixels[] pixels = _pending.Result;
            _pending = null;
            Upload(pixels);
            return true;
        }

        // How sealed a layer is: whether rain stands on it or soaks in.
        private static float Sealedness(int layer) =>
            layer == TerrainSurfaces.Asphalt || layer == Paving || layer == RoadPaint ? 1f : layer == TerrainSurfaces.Dirt || layer == BasinEarth ? 0.35f : layer == TerrainSurfaces.Gravel ? 0.2f : 0f;

        // How much a layer's own height decides where it gives way to another: stones stand out of the grass, a slab ends in a line.
        private static float Relief(int layer) =>
            layer == Paving || layer == RoadPaint ? 0.1f : layer == TerrainSurfaces.Asphalt ? 0.35f : layer == TerrainSurfaces.Snow || layer == TerrainSurfaces.Sand ? 0.5f : 1f;

        private static Pixels[] Generate()
        {
            TerrainLayerArt[] art = TerrainSurfaces.Layers;
            var result = new Pixels[art.Length];
            Parallel.For(0, art.Length, i =>
            {
                TerrainMaps m = art[i].Generate(TerrainSurfaces.Resolution);
                m.LevelOut(0.8f);
                int count = m.Size * m.Size;
                float low = float.MaxValue, high = float.MinValue;
                for (int p = 0; p < count; p++)
                {
                    low = Mathf.Min(low, m.Normal[p * 4 + 3]);
                    high = Mathf.Max(high, m.Normal[p * 4 + 3]);
                }
                float span = 1f / Mathf.Max(high - low, 1e-4f);
                byte[] color = new byte[count * 4], relief = new byte[count * 4];
                for (int p = 0; p < count; p++)
                {
                    int o = p * 4;
                    color[o] = WorldBuilder.ToByte(Mathf.LinearToGammaSpace(m.Color[o]));
                    color[o + 1] = WorldBuilder.ToByte(Mathf.LinearToGammaSpace(m.Color[o + 1]));
                    color[o + 2] = WorldBuilder.ToByte(Mathf.LinearToGammaSpace(m.Color[o + 2]));
                    color[o + 3] = WorldBuilder.ToByte(m.Color[o + 3]);
                    relief[o] = WorldBuilder.ToByte(m.Normal[o] * 0.5f + 0.5f);
                    relief[o + 1] = WorldBuilder.ToByte(m.Normal[o + 1] * 0.5f + 0.5f);
                    relief[o + 2] = WorldBuilder.ToByte((m.Normal[o + 3] - low) * span);
                    relief[o + 3] = 255;
                }
                m.Mean(out float r, out float g, out float b);
                result[i] = new Pixels { Color = color, Relief = relief, Mean = new Vector4(r, g, b) };
            });
            return result;
        }

        private static void Upload(Pixels[] pixels)
        {
            int size = TerrainSurfaces.Resolution;
            Texture2DArray Slices(string name, bool linear) => new Texture2DArray(size, size, Count, TextureFormat.RGBA32, true, linear)
            {
                name = name, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8
            };
            _color = Slices("Ground colours", false);
            _relief = Slices("Ground relief", true);
            var shape = new Vector4[Count];
            TerrainLayerArt[] art = TerrainSurfaces.Layers;
            for (int i = 0; i < art.Length; i++)
            {
                _color.SetPixelData(pixels[i].Color, 0, i);
                _relief.SetPixelData(pixels[i].Relief, 0, i);
                Tones[i] = pixels[i].Mean;
                shape[i] = Shape(art[i].TileMeters, art[i].NormalScale, i);
            }
            var paint = new Color32[size * size];
            var flat = new Color32[size * size];
            var worn = (Color32)new Color(PaintTone.x, PaintTone.y, PaintTone.z).gamma;
            worn.a = 51;
            for (int i = 0; i < paint.Length; i++)
            {
                paint[i] = worn;
                flat[i] = new Color32(128, 128, 200, 255);
            }
            _color.SetPixelData(paint, 0, RoadPaint);
            _relief.SetPixelData(flat, 0, RoadPaint);
            Tones[RoadPaint] = PaintTone;
            shape[RoadPaint] = Shape(4f, 0f, RoadPaint);
            _color.Apply(true, true);
            _relief.Apply(true, true);
            // After Apply, which would write over them.
            Authored("KesselPaving", Paving, 0.18f, 0f);
            Authored("BasinEarth", BasinEarth, 0.12f, 0.7f);
            Tones[Paving] = PavingTone;
            Tones[BasinEarth] = EarthTone;
            shape[Paving] = Shape(2.4f, 0.55f, Paving);
            shape[BasinEarth] = Shape(2.7f, 0.28f, BasinEarth);
            Shader.SetGlobalTexture(ColorId, _color);
            Shader.SetGlobalTexture(ReliefId, _relief);
            Shader.SetGlobalVectorArray(ShapeId, shape);
            Shader.SetGlobalVectorArray(ToneId, Tones);
        }

        // Repeats across a tile (a whole number, so that the pattern goes on across its edge), slope, sealedness, relief.
        private static Vector4 Shape(float metres, float slope, int layer) =>
            new Vector4(Mathf.Round(WorldBuilder.TileSize / metres), slope, Sealedness(layer), Relief(layer));

        // Copies an authored material into its slice on the graphics card, with the brightness of the stone as its height.
        private static void Authored(string material, int slice, float smoothness, float level)
        {
            int size = TerrainSurfaces.Resolution;
            string path = $"Materials/{material}/{material}_";
            Texture2D albedo = Resources.Load<Texture2D>(path + "albedo"), normal = Resources.Load<Texture2D>(path + "normal");
            var shader = Resources.Load<Shader>("GroundSlice");
            if (albedo == null || normal == null || shader == null || !shader.isSupported)
            {
                Debug.LogWarning($"[Afterfall] The ground material {material} is missing.");
                return;
            }
            var pack = new Material(shader);
            RenderTexture previous = RenderTexture.active;
            try
            {
                pack.SetTexture("_Bump", normal);
                pack.SetFloat("_Smoothness", smoothness);
                pack.SetFloat("_Level", level);
                for (int pass = 0; pass < 2; pass++)
                {
                    var target = new RenderTexture(new RenderTextureDescriptor(size, size, RenderTextureFormat.ARGB32, 0)
                    {
                        graphicsFormat = pass == 0 ? _color.graphicsFormat : _relief.graphicsFormat, useMipMap = true, autoGenerateMips = false
                    });
                    try
                    {
                        Graphics.Blit(albedo, target, pack, pass);
                        target.GenerateMips();
                        for (int mip = 0; mip < _color.mipmapCount; mip++) Graphics.CopyTexture(target, 0, mip, pass == 0 ? _color : _relief, slice, mip);
                    }
                    finally
                    {
                        // Blit leaves its destination bound. Restore the caller's target before releasing the slice.
                        RenderTexture.active = previous;
                        target.Release();
                        Object.Destroy(target);
                    }
                }
            }
            finally
            {
                Object.Destroy(pack);
            }
        }
    }

    /// <summary>The painted ground of one terrain tile: a material of its own with the weights of the layers.</summary>
    internal sealed class GroundTile
    {
        private static readonly int[] MapIds = { Shader.PropertyToID("_Weights0"), Shader.PropertyToID("_Weights1"), Shader.PropertyToID("_Weights2") };
        private static readonly int GridId = Shader.PropertyToID("_WeightsGrid"), EarthId = Shader.PropertyToID("_Earth");

        internal readonly Material Material;
        private readonly Texture2D[] _maps;

        internal GroundTile(GroundWeights weights, bool basinEarth)
        {
            int side = weights.Resolution;
            Material = new Material(MaterialLibrary.Terrain()) { name = "Ground (tile)" };
            _maps = new Texture2D[weights.MapCount];
            for (int i = 0; i < _maps.Length; i++)
            {
                _maps[i] = new Texture2D(side, side, TextureFormat.RGBA32, true, true) { name = "Ground weights", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
                Material.SetTexture(MapIds[i], _maps[i]);
            }
            // The first and the last texel lie on the tile's edges, where its neighbours have the same.
            Material.SetVector(GridId, new Vector4((side - 1f) / side, 0.5f / side, 0f, 0f));
            Material.SetFloat(EarthId, basinEarth ? GroundSurfaces.BasinEarth : TerrainSurfaces.Dirt);
        }

        internal void Upload(GroundWeights weights, int map) => weights.Upload(_maps[map], map, true);

        internal void Release()
        {
            Object.Destroy(Material);
            foreach (Texture2D map in _maps) Object.Destroy(map);
        }
    }
}
