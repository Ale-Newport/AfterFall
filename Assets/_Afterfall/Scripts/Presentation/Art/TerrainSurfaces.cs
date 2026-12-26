using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Full-colour maps for one Unity terrain layer (or the lake's ripples). Unlike
    /// <see cref="SurfaceMaps"/> the albedo is absolute: URP's terrain shader uses the layer texture
    /// directly, so <see cref="Color"/> holds the final linear colour with crevice shading baked in.
    /// Plain C# so tools/dotnet can preview it.
    /// </summary>
    public sealed class TerrainMaps
    {
        public readonly int Size;
        /// <summary>RGBA, row-major, row 0 at v = 0: linear colour and smoothness (0..1).</summary>
        public readonly float[] Color;
        /// <summary>RGBA: tangent-space normal x, y, z (−1..1) and height (0..1).</summary>
        public readonly float[] Normal;

        public TerrainMaps(int size)
        {
            Size = size;
            Color = new float[size * size * 4];
            Normal = new float[size * size * 4];
        }

        /// <summary>Mean linear colour of the map (r, g, b).</summary>
        public void Mean(out float r, out float g, out float b)
        {
            double sr = 0, sg = 0, sb = 0;
            int n = Size * Size;
            for (int i = 0; i < n; i++)
            {
                sr += Color[i * 4];
                sg += Color[i * 4 + 1];
                sb += Color[i * 4 + 2];
            }
            r = (float)(sr / n);
            g = (float)(sg / n);
            b = (float)(sb / n);
        }

        /// <summary>
        /// Takes the broad light and dark patches out of the colour, by a share of them: seen from a hill they are what gives the
        /// repeats away. The grain, the leaves and the stones stay, and so does most of what makes a patch greener than the next:
        /// evening out every colour for itself paints the ground round moss red.
        /// </summary>
        public void LevelOut(float share)
        {
            const int Cells = 64, Reach = 3;
            const float Hue = 0.25f;
            int block = Size / Cells;
            Mean(out float r, out float g, out float b);
            float[] mean = { r, g, b, 0.2126f * r + 0.7152f * g + 0.0722f * b };
            var broad = new float[4][];
            for (int c = 0; c < 4; c++) broad[c] = new float[Cells * Cells];
            for (int y = 0; y < Cells * block; y++)
                for (int x = 0; x < Cells * block; x++)
                    for (int c = 0; c < 3; c++) broad[c][y / block * Cells + x / block] += Color[(y * Size + x) * 4 + c] / (block * block);
            var next = new float[Cells * Cells];
            for (int c = 0; c < 3; c++)
                for (int pass = 0; pass < 4; pass++)
                {
                    int dx = pass % 2, dy = 1 - dx;
                    for (int y = 0; y < Cells; y++)
                        for (int x = 0; x < Cells; x++)
                        {
                            float sum = 0f;
                            for (int k = -Reach; k <= Reach; k++) sum += broad[c][(y + k * dy + Cells) % Cells * Cells + (x + k * dx + Cells) % Cells];
                            next[y * Cells + x] = sum / (2 * Reach + 1);
                        }
                    (broad[c], next) = (next, broad[c]);
                }
            for (int i = 0; i < Cells * Cells; i++) broad[3][i] = 0.2126f * broad[0][i] + 0.7152f * broad[1][i] + 0.0722f * broad[2][i];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    float u = (x + 0.5f) / block - 0.5f + Cells, v = (y + 0.5f) / block - 0.5f + Cells;
                    int i = (int)u, j = (int)v;
                    float fu = u - i, fv = v - j;
                    int x0 = i % Cells, x1 = (i + 1) % Cells, y0 = j % Cells * Cells, y1 = (j + 1) % Cells * Cells;
                    float Even(int c)
                    {
                        float[] m = broad[c];
                        return mean[c] / Math.Max((m[y0 + x0] * (1f - fu) + m[y0 + x1] * fu) * (1f - fv) + (m[y1 + x0] * (1f - fu) + m[y1 + x1] * fu) * fv, 1e-4f) - 1f;
                    }
                    float light = Even(3);
                    for (int c = 0; c < 3; c++) Color[(y * Size + x) * 4 + c] *= 1f + share * (light + Hue * (Even(c) - light));
                }
        }
    }

    /// <summary>One ground layer: its recipe, the size of one repeat and the normal strength.</summary>
    public sealed class TerrainLayerArt
    {
        public readonly string Name;
        public readonly float TileMeters;
        public readonly float NormalScale;
        public readonly Func<int, TerrainMaps> Generate;

        public TerrainLayerArt(string name, float tileMeters, float normalScale, Func<int, TerrainMaps> generate)
        {
            Name = name;
            TileMeters = tileMeters;
            NormalScale = normalScale;
            Generate = generate;
        }
    }

    /// <summary>
    /// The terrain's ground layers in splat order. URP draws terrain four layers per pass, so the
    /// layers whose relief matters most (meadow, forest floor, dirt, rock) come first.
    /// </summary>
    public static class TerrainSurfaces
    {
        public const int Meadow = 0;
        public const int ForestFloor = 1;
        public const int Dirt = 2;
        public const int Rock = 3;
        public const int DryGrass = 4;
        public const int Asphalt = 5;
        public const int Gravel = 6;
        public const int Shore = 7;
        public const int Snow = 8;
        public const int Sand = 9;
        public const int Count = 10;

        /// <summary>Texture resolution of every layer.</summary>
        public const int Resolution = 512;

        public static readonly TerrainLayerArt[] Layers =
        {
            new TerrainLayerArt("Meadow", 4.3f, 0.65f, TextureSynth.TerrainMeadow),
            new TerrainLayerArt("ForestFloor", 3.1f, 1.1f, TextureSynth.TerrainForestFloor),
            new TerrainLayerArt("Dirt", 5f, 1f, TextureSynth.TerrainDirt),
            new TerrainLayerArt("Rock", 9f, 1.2f, TextureSynth.TerrainRock),
            new TerrainLayerArt("DryGrass", 5.1f, 0.75f, TextureSynth.TerrainDryGrass),
            new TerrainLayerArt("Asphalt", 6f, 0.5f, TextureSynth.TerrainAsphalt),
            new TerrainLayerArt("Gravel", 3f, 1.1f, TextureSynth.TerrainGravel),
            new TerrainLayerArt("Shore", 5f, 1f, TextureSynth.TerrainShore),
            new TerrainLayerArt("Snow", 8f, 0.6f, TextureSynth.TerrainSnow),
            new TerrainLayerArt("Sand", 6f, 0.45f, TextureSynth.TerrainSand)
        };

        /// <summary>World size of one repeat of the lake ripple normal map.</summary>
        public const float RippleTileMeters = 6f;

        /// <summary>Tileable ripple normals for the lake (two scrolling copies are layered in the shader).</summary>
        public static TerrainMaps WaterRipples(int n) => TextureSynth.TerrainWaterRipples(n);
    }
}
