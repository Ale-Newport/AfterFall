using System;
using System.IO;
using System.Numerics;
using Afterfall.Presentation.Art;

/// <summary>Pictures of the forest's art: sprays, bark, trees and their stand-ins.</summary>
internal static class WoodsPreview
{
    public static int Write(string outDir, string filter)
    {
        bool Wanted(string what) => filter == null || Array.IndexOf(filter.Split(','), what) >= 0;
        if (Wanted("leaves")) Leaves(outDir);
        if (filter == "leaves") return 0;
        var watch = System.Diagnostics.Stopwatch.StartNew();
        byte[][] leaves = LeafAtlas.Generate();
        BarkSheet bark = BarkSheet.Paint();
        Console.WriteLine($"leaves and bark painted in {watch.ElapsedMilliseconds} ms");
        if (Wanted("bark")) Bark(outDir, bark);
        if (Wanted("trees")) Trees(outDir, leaves, bark);
        if (Wanted("forest")) Forest(outDir, leaves, bark);
        return 0;
    }

    private static void Bark(string outDir, BarkSheet bark)
    {
        const int w = 400, h = 800;
        var image = new byte[w * BarkSheet.Slices * h * 4];
        for (int s = 0; s < BarkSheet.Slices; s++)
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    // Half a round trunk.
                    float a = (x + 0.5f) / w * 2f - 1f, nz = MathF.Sqrt(MathF.Max(0f, 1f - a * a)), turn = MathF.Asin(a) / 6.2831853f;
                    bark.Sample(s, turn * 2f, (h - y) / (float)h * 1.4f, 900f, out Vector3 albedo, out Vector2 slope);
                    var n = Vector3.Normalize(new Vector3(a, 0f, nz) + new Vector3(nz, 0f, -a) * slope.X + Vector3.UnitY * slope.Y);
                    float light = 0.35f + 2f * MathF.Max(0f, Vector3.Dot(n, Vector3.Normalize(new Vector3(-0.7f, 0.5f, 0.6f))));
                    int o = (y * w * BarkSheet.Slices + s * w + x) * 4;
                    image[o] = Tone(albedo.X * light);
                    image[o + 1] = Tone(albedo.Y * light);
                    image[o + 2] = Tone(albedo.Z * light);
                    image[o + 3] = 255;
                }
        Png.Write(Path.Combine(outDir, "bark.png"), w * BarkSheet.Slices, h, image);
    }

    private static byte Tone(float x) => (byte)(255f * MathF.Pow(Math.Clamp(x, 0f, 1f), 1f / 2.2f));

    private static void Trees(string outDir, byte[][] leaves, BarkSheet bark)
    {
        foreach (TreeKind kind in (TreeKind[])Enum.GetValues(typeof(TreeKind)))
        {
            int many = TreeForge.Variants(kind);
            for (int level = 0; level < TreeForge.Levels; level++)
            {
                var picture = new WoodsPicture(1600, 900, leaves, bark);
                string counts = "";
                for (int v = 0; v < many; v++)
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    TreeModel t = TreeForge.Grow(kind, v, level);
                    counts += $" {t.Bark.Triangles.Count / 3}+{t.Crown.Triangles.Count / 3} ({t.Height:0.0} m, {t.Radius:0.0} m, {watch.ElapsedMilliseconds} ms)";
                    picture.Add(t, new Vector3((v - (many - 1) * 0.5f) * (kind == TreeKind.Oak ? 11f : 6.6f), 0f, 0f), v * 1.3f, 1f);
                }
                Console.WriteLine($"{kind} level {level}:{counts}");
                Png.Write(Path.Combine(outDir, $"tree_{kind}_{level}.png".ToLowerInvariant()), 1600, 900, picture.Render(new Vector3(0f, 1.7f, -24f), new Vector3(0f, 7f, 0f), 45f));
            }
            var close = new WoodsPicture(1600, 900, leaves, bark);
            close.Add(TreeForge.Grow(kind, 0, 0), Vector3.Zero, 0.4f, 1f);
            Png.Write(Path.Combine(outDir, $"close_{kind}.png".ToLowerInvariant()), 1600, 900, close.Render(new Vector3(1.5f, 1.65f, -4.6f), new Vector3(0f, 3f, 0f), 60f));
        }
    }

    private static void Forest(string outDir, byte[][] leaves, BarkSheet bark)
    {
        var picture = new WoodsPicture(1600, 900, leaves, bark);
        var models = new TreeModel[TreeForge.Shapes, TreeForge.Levels];
        for (int s = 0; s < TreeForge.Shapes; s++)
            for (int l = 0; l < TreeForge.Levels; l++)
            {
                TreeForge.ShapeAt(s, out TreeKind kind, out int variant);
                models[s, l] = TreeForge.Grow(kind, variant, l);
            }
        int n = 0;
        for (int z = 0; z < 24; z++)
            for (int x = -12; x < 12; x++, n++)
            {
                float Roll(int k) => TextureSynth.Hash01(n * 13 + k, 77);
                var at = new Vector3((x + Roll(1)) * 5.2f, 0f, (z + Roll(2)) * 5.2f - 6f);
                if (new Vector2(at.X, at.Z + 4f).Length() < 3.5f) continue;
                float pick = Roll(3);
                TreeKind kind = pick < 0.42f ? TreeKind.Spruce : pick < 0.72f ? TreeKind.Pine : pick < 0.9f ? TreeKind.Birch : pick < 0.96f ? TreeKind.Oak : TreeKind.Dead;
                float away = (at - new Vector3(0f, 0f, -4f)).Length();
                picture.Add(models[TreeForge.ShapeIndex(kind, (int)(Roll(4) * TreeForge.Variants(kind))), away < 24f ? 0 : away < 55f ? 1 : 2], at, Roll(5) * 6.28f, 0.8f + 0.4f * Roll(6));
            }
        Png.Write(Path.Combine(outDir, "forest.png"), 1600, 900, picture.Render(new Vector3(0f, 1.7f, -4f), new Vector3(0f, 3.4f, 16f), 58f));
    }

    private static void Leaves(string outDir)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        byte[][] levels = LeafAtlas.Generate();
        Console.WriteLine($"leaves painted in {watch.ElapsedMilliseconds} ms");
        for (int level = 0; level < 4; level += 3)
        {
            int w = LeafAtlas.Size >> level, h = LeafAtlas.High >> level;
            byte[] from = levels[level];
            var image = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4, o = ((h - 1 - y) * w + x) * 4;
                    bool inside = from[i + 3] / 255f >= LeafAtlas.Cutoff;
                    float nx = from[i + 1] / 127.5f - 1f, ny = from[i + 2] / 127.5f - 1f, tone = from[i] / 255f * 2f;
                    float light = 0.45f + 0.75f * Math.Clamp(-0.4f * nx + 0.5f * ny + 0.75f * MathF.Sqrt(MathF.Max(0f, 1f - nx * nx - ny * ny)), 0f, 1f);
                    float[] tint = (x * LeafAtlas.Across / w + y * LeafAtlas.Down / h * LeafAtlas.Across) switch
                    {
                        4 or 5 => new[] { 0.09f, 0.14f, 0.055f }, 6 => new[] { 0.11f, 0.15f, 0.065f }, 10 => new[] { 0.2f, 0.17f, 0.14f }, _ => new[] { 0.12f, 0.17f, 0.045f }
                    };
                    for (int c = 0; c < 3; c++) image[o + c] = inside ? (byte)(255f * Math.Clamp(MathF.Pow(tint[c] * tone * light * 1.8f, 1f / 2.2f), 0f, 1f)) : (byte)(196 + c * 8);
                    image[o + 3] = 255;
                }
            Png.Write(Path.Combine(outDir, $"leaves_{level}.png"), w, h, image);
        }
    }
}
