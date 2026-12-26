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
        if (Wanted("floor")) Floor(outDir, leaves, bark);
        if (Wanted("shrubs")) Shrubs(outDir, leaves, bark);
        if (Wanted("crops")) Crops(outDir, leaves, bark);
        if (Wanted("standins")) StandIns(outDir, leaves, bark);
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

    private static void StandIns(string outDir, byte[][] leaves, BarkSheet bark)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        StandInSheet sheet = StandInSheet.Draw(leaves, bark);
        Console.WriteLine($"stand-ins drawn in {watch.ElapsedMilliseconds} ms");
        for (int level = 0; level < 5; level += 2)
        {
            int w = StandInSheet.Width >> level, h = StandInSheet.Height >> level;
            var image = new byte[w * h * 4];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int i = (y * w + x) * 4, o = ((h - 1 - y) * w + x) * 4, shape = (y * 4 / h * 16 + x * 16 / w) / 4;
                    byte[] b = sheet.Levels[level];
                    float nx = b[i + 1] / 127.5f - 1f, light = 0.5f + 0.9f * Math.Clamp(-nx * 0.6f + 0.55f, 0f, 1f);
                    Vector3 c = Vector3.Lerp(sheet.Leaf[shape], sheet.Wood[shape], b[i + 2] / 255f) * (b[i] / 255f * 2f) * light * 1.6f;
                    bool on = b[i + 3] / 255f >= LeafAtlas.Cutoff;
                    image[o] = on ? Tone(c.X) : (byte)196;
                    image[o + 1] = on ? Tone(c.Y) : (byte)204;
                    image[o + 2] = on ? Tone(c.Z) : (byte)212;
                    image[o + 3] = 255;
                }
            Png.Write(Path.Combine(outDir, $"standins_{level}.png"), w, h, image);
        }
    }

    // The floor of a wood as somebody who walks in it sees it, bare of plants: litter, moss and a clearing.
    private static GroundPicture ForestGround() => new GroundPicture(new[] { TerrainSurfaces.ForestFloor, TerrainSurfaces.Meadow, TerrainSurfaces.Dirt }, (x, z) =>
    {
        float n1 = TextureSynth.Fbm(x / 160f + 0.31f, z / 160f, 4, 2, 71), n2 = TextureSynth.Fbm(x / 64f, z / 64f, 4, 2, 72), n3 = TextureSynth.Fbm(x / 26f, z / 26f, 4, 3, 73);
        float grass = TextureSynth.SmoothStep(0.08f, 0.42f, n1 * 0.5f + n2 * 0.7f + n3 * 0.35f) * 0.62f, soil = TextureSynth.SmoothStep(0.1f, 0.5f, n3 * 0.3f - n1 * 0.7f - n2 * 0.5f) * 0.42f;
        return new[] { (TerrainSurfaces.ForestFloor, (1f - grass) * (1f - soil)), (TerrainSurfaces.Meadow, grass * (1f - soil)), (TerrainSurfaces.Dirt, soil) };
    });

    private static GroundPicture StonyGround() => new GroundPicture(new[] { TerrainSurfaces.DryGrass, TerrainSurfaces.Rock, TerrainSurfaces.Gravel }, (x, z) =>
    {
        float n2 = TextureSynth.Fbm(x / 64f + 0.2f, z / 64f, 4, 3, 72), n3 = TextureSynth.Fbm(x / 26f, z / 26f, 4, 3, 73);
        float rock = TextureSynth.SmoothStep(-0.12f, 0.12f, n2 + n3 * 0.5f + 0.08f), scree = TextureSynth.SmoothStep(0.05f, 0.35f, n3 - n2) * (1f - rock);
        return new[] { (TerrainSurfaces.DryGrass, (1f - rock) * (1f - scree)), (TerrainSurfaces.Rock, rock), (TerrainSurfaces.Gravel, scree) };
    });

    private static void Floor(string outDir, byte[][] leaves, BarkSheet bark)
    {
        var stony = new WoodsPicture(1600, 900, leaves, bark) { Ground = StonyGround() };
        for (int v = 0; v < TreeForge.ShrubVariants; v++) stony.Add(TreeForge.Grow(ShrubKind.Stones, v, 0), new Vector3(-3f + 3.1f * v, 0f, 3f + v), v * 70f, 1f);
        Png.Write(Path.Combine(outDir, "stony.png"), 1600, 900, stony.Render(new Vector3(0f, 2.6f, -5f), new Vector3(0f, 0.2f, 2.5f), 58f));
        var picture = new WoodsPicture(1600, 900, leaves, bark) { Ground = ForestGround() };
        picture.Add(TreeForge.Grow(TreeKind.Pine, 0, 0), new Vector3(-2.2f, 0f, 4.5f), 0f, 1f);
        picture.Add(TreeForge.Grow(TreeKind.Birch, 0, 0), new Vector3(3f, 0f, 7f), 0f, 1f);
        Png.Write(Path.Combine(outDir, "floor.png"), 1600, 900, picture.Render(new Vector3(0f, 1.7f, -4f), new Vector3(0f, 0.2f, 2f), 58f));
        Png.Write(Path.Combine(outDir, "floor_near.png"), 1600, 900, picture.Render(new Vector3(0f, 1.6f, -4f), new Vector3(0f, 0f, -2.6f), 58f));
    }

    private static void Shrubs(string outDir, byte[][] leaves, BarkSheet bark)
    {
        for (int level = 0; level < TreeForge.ShrubLevels; level++)
        {
            var picture = new WoodsPicture(1600, 900, leaves, bark);
            for (int k = 0; k < TreeForge.ShrubKinds; k++)
            {
                string counts = "";
                for (int v = 0; v < TreeForge.ShrubVariants; v++)
                {
                    TreeModel t = TreeForge.Grow((ShrubKind)k, v, level);
                    counts += $" {t.Bark.Triangles.Count / 3}+{t.Crown.Triangles.Count / 3} ({t.Height:0.0} m, {t.Radius:0.0} m)";
                    if (k >= (int)ShrubKind.Ferns) continue;
                    bool low = k >= (int)ShrubKind.Log;
                    picture.Add(t, low ? new Vector3(k == 8 ? 2.5f : k == 9 ? 4.8f : k == 10 ? 7.6f : (k - 7f) * 5f, 0f, -3f + v * 2.1f) : new Vector3((k - 2.5f) * 3.4f, 0f, 3f + v * 4f), v, 1f);
                }
                Console.WriteLine($"{(ShrubKind)k} level {level}:{counts}");
            }
            if (level == 0)
                for (int k = 0; k < 5; k++) picture.Add(TreeForge.CutStump((TreeKind)k, 0), new Vector3(-3f + k * 1.1f, 0f, -5.4f), k, 1f);
            Png.Write(Path.Combine(outDir, $"shrubs_{level}.png"), 1600, 900, picture.Render(new Vector3(0f, 3.2f, -9f), new Vector3(0f, 0.6f, 3f), 55f));
            var patches = new WoodsPicture(1600, 900, leaves, bark) { Ground = ForestGround() };
            for (int k = (int)ShrubKind.Ferns; k <= (int)ShrubKind.Stones; k++)
                for (int v = 0; v < TreeForge.ShrubVariants; v++) patches.Add(TreeForge.Grow((ShrubKind)k, v, level), new Vector3((k - 12.5f) * 2.7f, 0f, v * 2.7f), v, 1f);
            patches.Add(TreeForge.Grow(ShrubKind.Stump, 0, level), new Vector3(-1.2f, 0f, -1.9f), 0f, 1f);
            patches.Add(TreeForge.Grow(ShrubKind.Stump, 1, level), new Vector3(0f, 0f, -1.8f), 0f, 1f);
            patches.Add(TreeForge.Grow(ShrubKind.Boulder, 0, level), new Vector3(2.2f, 0f, -1.6f), 0f, 1f);
            var stones = new WoodsPicture(1600, 900, leaves, bark) { Ground = ForestGround() };
            for (int k = (int)ShrubKind.Rock; k < TreeForge.ShrubKinds; k++)
                for (int v = 0; v < TreeForge.ShrubVariants; v++) stones.Add(TreeForge.Grow((ShrubKind)k, v, level), new Vector3((k - 16.5f) * 2.3f, 0f, v * 2.6f), v, 1f);
            stones.Add(TreeForge.Grow(ShrubKind.Heath, 0, level), new Vector3(-1.2f, 0f, -2.6f), 0f, 1f);
            stones.Add(TreeForge.Grow(ShrubKind.Heath, 2, level), new Vector3(1.6f, 0f, -2.7f), 2f, 1f);
            Png.Write(Path.Combine(outDir, $"stones_{level}.png"), 1600, 900, stones.Render(new Vector3(0f, 1.7f, -5.2f), new Vector3(0f, 0.2f, 0f), 60f));
            Png.Write(Path.Combine(outDir, $"stones_above_{level}.png"), 1600, 900, stones.Render(new Vector3(0.6f, 2.9f, -1.6f), new Vector3(0.6f, 0.3f, 0.5f), 70f));
            Png.Write(Path.Combine(outDir, $"low_{level}.png"), 1600, 900, patches.Render(new Vector3(0f, 1.7f, -4.6f), new Vector3(0f, 0.2f, 0.4f), 62f));
            // A picker's view of the bushes with and without their berries.
            var bushes = new WoodsPicture(1600, 900, leaves, bark);
            for (int v = 0; v < TreeForge.ShrubVariants; v++)
                for (int k = 0; k < 2; k++) bushes.Add(TreeForge.Grow(k == 0 ? ShrubKind.Berries : ShrubKind.BerriesPicked, v, level), new Vector3((v - 1f) * 2.3f, 0f, k * 2.4f), v, 1f);
            Png.Write(Path.Combine(outDir, $"bushes_{level}.png"), 1600, 900, bushes.Render(new Vector3(0f, 1.7f, -3.6f), new Vector3(0f, 0.6f, 0.4f), 60f));
        }
    }

    private static void Crops(string outDir, byte[][] leaves, BarkSheet bark)
    {
        // Every form through its stages, from left to right.
        for (int k = 0; k < 5; k++)
        {
            var row = new WoodsPicture(1600, 900, leaves, bark);
            string counts = "";
            for (int stage = 0; stage < TreeForge.CropStages; stage++)
            {
                TreeModel plot = TreeForge.Grow((CropKind)k, 2.1f, 1.2f, (CropStage)stage);
                counts += $" {plot.Crown.Triangles.Count / 3}/{TreeForge.Grow((CropKind)k, 2.1f, 1.2f, (CropStage)stage, 1).Crown.Triangles.Count / 3} ({plot.Height:0.00} m)";
                row.Add(plot, new Vector3((stage - 2f) * 2.35f, 0f, 0f), 0f, 1f);
                row.Add(TreeForge.Grow((CropKind)k, 2.1f, 1.2f, (CropStage)stage, 1), new Vector3((stage - 2f) * 2.35f, 0f, 3f), 0f, 1f);
            }
            Console.WriteLine($"{(CropKind)k}:{counts}");
            var near = new WoodsPicture(1600, 900, leaves, bark);
            near.Add(TreeForge.Grow((CropKind)k, 2.1f, 1.2f), Vector3.Zero, 0f, 1f);
            Png.Write(Path.Combine(outDir, $"crop_{(CropKind)k}_near.png".ToLowerInvariant()), 1600, 900, near.Render(new Vector3(0.7f, 1.35f, -1.9f), new Vector3(0f, 0.35f, 0f), 50f));
            Png.Write(Path.Combine(outDir, $"crop_{(CropKind)k}.png".ToLowerInvariant()), 1600, 900, row.Render(new Vector3(0f, 2.6f, -5.6f), new Vector3(0f, 0.4f, 0.6f), 58f));
        }
        // Ripe ones as close as whoever harvests them, and in pots.
        var picture = new WoodsPicture(1600, 900, leaves, bark);
        for (int k = 0; k < 5; k++)
        {
            picture.Add(TreeForge.Grow((CropKind)k, 2.1f, 1.2f), new Vector3((k % 3 - 1f) * 2.4f + k / 3 * 1.3f, 0f, k / 3 * 2.2f), 0f, 1f);
            picture.Add(TreeForge.Grow((CropKind)k, 0.5f, 0.5f), new Vector3((k - 2f) * 0.8f, 0f, -1.4f), 0f, 1f);
        }
        Png.Write(Path.Combine(outDir, "crops.png"), 1600, 900, picture.Render(new Vector3(0f, 1.7f, -4.2f), new Vector3(0f, 0.3f, 0.4f), 50f));
    }

    private static void Forest(string outDir, byte[][] leaves, BarkSheet bark)
    {
        var picture = new WoodsPicture(1600, 900, leaves, bark) { Ground = ForestGround() };
        var models = new TreeModel[TreeForge.Shapes, TreeForge.Levels];
        // Bushes in patches, and what covers the ground between them, much as the woodland is planted.
        var low = new TreeModel[TreeForge.ShrubKinds, TreeForge.ShrubVariants, TreeForge.ShrubLevels];
        for (int k = 0; k < TreeForge.ShrubKinds; k++)
            for (int v = 0; v < TreeForge.ShrubVariants; v++)
                for (int l = 0; l < TreeForge.ShrubLevels; l++) low[k, v, l] = TreeForge.Grow((ShrubKind)k, v, l);
        for (int z = 0; z < 26; z++)
            for (int x = -13; x < 13; x++)
            {
                float Roll(int k) => TextureSynth.Hash01(z * 631 + (x + 50) * 17 + k, 79);
                var at = new Vector3((x + Roll(1)) * 3.2f, 0f, (z + Roll(2)) * 3.2f - 8f);
                float away = new Vector2(at.X, at.Z + 4f).Length(), fern = TextureSynth.Fbm(at.X / 90f + 0.5f, at.Z / 90f, 4, 2, 81), heath = TextureSynth.Fbm(at.X / 100f + 0.5f, at.Z / 100f, 4, 2, 82);
                if (away > 60f || away < 1.6f) continue;
                int level = away < 16f ? 0 : 1, v = (int)(Roll(4) * 2.99f);
                float some = Roll(3);
                ShrubKind? kind = some < 0.1f ? ShrubKind.Bramble : some < 0.13f ? ShrubKind.Hazel : some < 0.17f ? ShrubKind.YoungSpruce : heath > 0f && some < 0.9f ? ShrubKind.Heath : fern > 0.02f && some < 0.85f ? ShrubKind.Ferns : some < 0.42f ? ShrubKind.Grasses : some < 0.47f ? ShrubKind.Stones : null;
                if (kind != null) picture.Add(low[(int)kind.Value, v, level], at, Roll(5) * 6.28f, 0.8f + 0.45f * Roll(6));
            }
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
                        4 or 5 => new[] { 0.09f, 0.14f, 0.055f },
                        6 => new[] { 0.11f, 0.15f, 0.065f },
                        10 => new[] { 0.2f, 0.17f, 0.14f },
                        _ => new[] { 0.12f, 0.17f, 0.045f }
                    };
                    for (int c = 0; c < 3; c++) image[o + c] = inside ? (byte)(255f * Math.Clamp(MathF.Pow(tint[c] * tone * light * 1.8f, 1f / 2.2f), 0f, 1f)) : (byte)(196 + c * 8);
                    image[o + 3] = 255;
                }
            Png.Write(Path.Combine(outDir, $"leaves_{level}.png"), w, h, image);
        }
    }
}
