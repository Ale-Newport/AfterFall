using System;
using System.Collections.Generic;
using System.Numerics;
using System.Threading.Tasks;
using Afterfall.Presentation.Art;

/// <summary>The ground's layers as the shader of the terrain blends them, for pictures without a graphics card.</summary>
internal sealed class GroundPicture
{
    private sealed class Layer
    {
        public float Repeat, Slope;
        public Vector3 Mean;
        public readonly List<(int Size, Vector4[] Colour, Vector4[] Relief)> Levels = new();
    }

    private readonly Dictionary<int, Layer> _layers = new();
    private readonly Func<float, float, (int Layer, float Weight)[]> _weights;

    /// <param name="layers">Slices of <see cref="TerrainSurfaces"/>.</param>
    /// <param name="weights">How much of which layer lies at a place, at most three of them.</param>
    public GroundPicture(int[] layers, Func<float, float, (int Layer, float Weight)[]> weights)
    {
        _weights = weights;
        var made = new Layer[layers.Length];
        Parallel.For(0, layers.Length, i => made[i] = Make(TerrainSurfaces.Layers[layers[i]]));
        for (int i = 0; i < layers.Length; i++) _layers[layers[i]] = made[i];
    }

    private static Layer Make(TerrainLayerArt art)
    {
        TerrainMaps m = art.Generate(TerrainSurfaces.Resolution);
        m.LevelOut(0.8f);
        int size = m.Size;
        var colour = new Vector4[size * size];
        var relief = new Vector4[size * size];
        float low = float.MaxValue, high = float.MinValue;
        for (int i = 0; i < colour.Length; i++)
        {
            low = MathF.Min(low, m.Normal[i * 4 + 3]);
            high = MathF.Max(high, m.Normal[i * 4 + 3]);
        }
        for (int i = 0; i < colour.Length; i++)
        {
            colour[i] = new Vector4(m.Color[i * 4], m.Color[i * 4 + 1], m.Color[i * 4 + 2], m.Color[i * 4 + 3]);
            relief[i] = new Vector4(m.Normal[i * 4], m.Normal[i * 4 + 1], (m.Normal[i * 4 + 3] - low) / MathF.Max(1e-4f, high - low), 0f);
        }
        m.Mean(out float r, out float g, out float b);
        var layer = new Layer { Repeat = 512f / MathF.Round(512f / art.TileMeters), Slope = art.NormalScale, Mean = new Vector3(r, g, b) };
        while (true)
        {
            layer.Levels.Add((size, colour, relief));
            if (size <= 4) return layer;
            int half = size / 2;
            Vector4[] Halve(Vector4[] from)
            {
                var to = new Vector4[half * half];
                for (int y = 0; y < half; y++)
                    for (int x = 0; x < half; x++) to[y * half + x] = (from[2 * y * size + 2 * x] + from[2 * y * size + 2 * x + 1] + from[(2 * y + 1) * size + 2 * x] + from[(2 * y + 1) * size + 2 * x + 1]) * 0.25f;
                return to;
            }
            colour = Halve(colour);
            relief = Halve(relief);
            size = half;
        }
    }

    private static Vector4 Read(Vector4[] map, int size, float u, float v)
    {
        float x = u * size - 0.5f, y = v * size - 0.5f;
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        Vector4 At(int i, int j) => map[((j % size + size) % size) * size + (i % size + size) % size];
        return Vector4.Lerp(Vector4.Lerp(At(x0, y0), At(x0 + 1, y0), x - x0), Vector4.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), x - x0), y - y0);
    }

    /// <summary>Colour, the way it faces and its hollows at a place; <paramref name="pixel"/> is the size of a screen pixel on the ground (m).</summary>
    public void Sample(float x, float z, float pixel, out Vector3 colour, out Vector3 normal, out float hollow)
    {
        (int Layer, float Weight)[] lie = _weights(x, z);
        float total = 0f, highest = 0f;
        var share = new float[lie.Length];
        var looks = new (Vector3 Colour, Vector2 Slope, float Height)[lie.Length];
        foreach ((int _, float weight) in lie) total += weight;
        for (int i = 0; i < lie.Length; i++)
        {
            float part = lie[i].Weight / MathF.Max(1e-4f, total);
            if (part < 0.004f) continue;
            Layer l = _layers[lie[i].Layer];
            int level = Math.Clamp((int)MathF.Round(MathF.Log2(MathF.Max(1f, pixel * 512f / l.Repeat))), 0, l.Levels.Count - 1);
            (int size, Vector4[] c, Vector4[] r) = l.Levels[level];
            Vector4 grain = Read(c, size, x / l.Repeat, z / l.Repeat), relief = Read(r, size, x / l.Repeat, z / l.Repeat);
            (int wideSize, Vector4[] wideColour, _) = l.Levels[Math.Min(3, l.Levels.Count - 1)];
            Vector4 broad = Read(wideColour, wideSize, z / (l.Repeat * 3.7f), -x / (l.Repeat * 3.7f));
            var vary = new Vector3(Math.Clamp(broad.X / l.Mean.X, 0.45f, 1.9f), Math.Clamp(broad.Y / l.Mean.Y, 0.45f, 1.9f), Math.Clamp(broad.Z / l.Mean.Z, 0.45f, 1.9f));
            vary = Vector3.Lerp(new Vector3((vary.X + vary.Y + vary.Z) / 3f), vary, 0.35f);
            looks[i] = (new Vector3(grain.X, grain.Y, grain.Z) * Vector3.Lerp(Vector3.One, vary, 0.8f), new Vector2(relief.X, relief.Y) * l.Slope, relief.Z);
            share[i] = part + (relief.Z - 0.5f) * 0.7f * Math.Clamp(part * 5f, 0f, 1f);
            highest = MathF.Max(highest, share[i]);
        }
        float sum = 0f;
        for (int i = 0; i < share.Length; i++) sum += share[i] = MathF.Max(0f, share[i] - highest + 0.22f);
        colour = Vector3.Zero;
        var slope = Vector2.Zero;
        float height = 0f;
        for (int i = 0; i < share.Length; i++)
        {
            float part = share[i] / MathF.Max(1e-4f, sum);
            colour += looks[i].Colour * part;
            slope += looks[i].Slope * part;
            height += looks[i].Height * part;
        }
        normal = Vector3.Normalize(new Vector3(slope.X, 1f, slope.Y));
        hollow = Math.Clamp(0.55f + height * 0.65f, 0f, 1f);
    }
}
