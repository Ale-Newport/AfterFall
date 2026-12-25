// Draws Northbridge's street surface from above without Unity: the texture sheet, a whole chunk and a close-up.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;

internal static class StreetPreview
{
    internal static int Write(string folder, int seed)
    {
        var clock = Stopwatch.StartNew();
        StreetAtlas.Sheet sheet = StreetAtlas.Generate();
        Console.WriteLine($"sheet {clock.ElapsedMilliseconds} ms");
        Png.Write(Path.Combine(folder, "street_colour.png"), StreetAtlas.Width, StreetAtlas.Height, Flat(sheet.Color[0]));
        Png.Write(Path.Combine(folder, "street_detail.png"), StreetAtlas.Width / 2, StreetAtlas.Height / 2, Opaque(sheet.Detail[0]));

        WorldLayout coast = WorldGenerator.Generate(seed, 3, coast: true, northbridge: true, hillside: true);
        var world = new WorldState(seed, new GameSettings(), new SimulationClock(6000000), new IdAllocator(), coast.Size) { Layout = coast, Player = new PlayerState() };
        var traffic = new StreetTraffic(world);
        Survey(folder, "northbridge", coast, traffic, sheet, 1360f, 6970f, new[] { (1360f, 6970f), (1330f, 7030f), (1465f, 7069f) });
        Survey(folder, "suburb", coast, traffic, sheet, 900f, 6700f, new[] { (900f, 6700f) });
        WorldLayout basin = WorldGenerator.Generate(seed, 3);
        foreach (PoiInfo poi in basin.Pois)
            if (poi.Kind == "city")
            {
                Survey(folder, "basin", basin, null, sheet, poi.Center.X, poi.Center.Z, new[] { (poi.Center.X, poi.Center.Z) });
                break;
            }
        return 0;
    }

    internal static StreetPlan Plan(WorldLayout layout, StreetTraffic traffic, int cx, int cz)
    {
        var source = new StreetPlan.Source(cx, cz);
        for (int i = 0; i < layout.FixedRoadCount; i++) source.Add(layout.Roads[i]);
        for (int z = cz - 1; z <= cz + 1; z++)
            for (int x = cx - 1; x <= cx + 1; x++)
            {
                ChunkContent c = layout.EnsureChunk(x, z);
                foreach (RoadPath r in c.Streets) source.Add(r);
                if (x != cx || z != cz) continue;
                foreach (var side in c.StreetSides)
                    if (side.Detail == ChunkContent.Kerb.Tree) source.Trees.Add(side.Point);
            }
        if (traffic != null)
        {
            foreach (StreetTraffic.District d in traffic.Districts) source.Add(d);
            source.Central = true;
            source.Reserved = StreetTraffic.OnRoute;
        }
        return StreetPlan.Build(source);
    }

    private static void Survey(string folder, string name, WorldLayout layout, StreetTraffic traffic, StreetAtlas.Sheet sheet, float x, float z, (float X, float Z)[] close)
    {
        int cx = WorldLayout.ChunkOf(x), cz = WorldLayout.ChunkOf(z);
        Plan(layout, traffic, cx, cz);
        var clock = Stopwatch.StartNew();
        StreetPlan plan = Plan(layout, traffic, cx, cz);
        var count = new int[(int)StreetArt.Bag + 1];
        foreach (StreetMark m in plan.Marks) count[(int)m.Art]++;
        float metres = 0f;
        foreach (List<KerbPoint> run in plan.Kerbs) metres += run[run.Count - 1].Along;
        Console.WriteLine($"{name}: {clock.ElapsedMilliseconds} ms, {plan.Kerbs.Count} kerbs {metres:0} m, {plan.Drifts.Count} drifts, {plan.Marks.Count} marks");
        for (int i = 0; i < count.Length; i++) Console.Write($" {(StreetArt)i} {count[i]}");
        Console.WriteLine();
        Draw(Path.Combine(folder, $"street_{name}.png"), plan, sheet, cx * 512f, cz * 512f, 512f, 4f);
        for (int i = 0; i < close.Length; i++) Draw(Path.Combine(folder, $"street_{name}_{i}.png"), plan, sheet, close[i].X - 32f, close[i].Z - 32f, 64f, 24f);
    }

    private static void Draw(string path, StreetPlan plan, StreetAtlas.Sheet sheet, float x0, float z0, float size, float scale)
    {
        int n = (int)(size * scale);
        var image = new float[n * n * 3];
        for (int py = 0; py < n; py++)
            for (int px = 0; px < n; px++)
            {
                float x = x0 + (px + 0.5f) / scale, z = z0 + size - (py + 0.5f) / scale, edge = plan.EdgeAt(x, z);
                float tone = edge < 0f ? 78f : edge < 2.8f ? 150f : 96f;
                Blend(image, py * n + px, tone, tone, edge >= 2.8f ? 62f : tone * 0.94f, 1f);
            }
        foreach (List<KerbPoint> run in plan.Kerbs)
            for (int i = 1; i < run.Count; i++)
            {
                KerbPoint a = run[i - 1], b = run[i];
                if (a.Height < 0f || b.Height < 0f) continue;
                Ribbon(image, n, x0, z0, size, scale, a, b, -0.36f, 0.6f, (along, across) =>
                {
                    StreetAtlas.Tile t = StreetAtlas.Kerb;
                    float high = a.Height + (b.Height - a.Height) * across;
                    Sample(sheet, t, along / t.Repeat, across, out float r, out float g, out float bl, out _);
                    float k = high > 0.5f ? 1f : 0.86f;
                    return (r * k, g * k, bl * k, 1f);
                });
            }
        foreach (StreetMark m in plan.Marks)
        {
            StreetAtlas.Tile t = StreetAtlas.Of(m.Art);
            float reach = m.HalfLength + m.HalfWidth, rx = m.Dz, rz = -m.Dx;
            Box(n, x0, z0, size, scale, m.X, m.Z, reach, (i, x, z) =>
            {
                float px = x - m.X, pz = z - m.Z, u = (px * m.Dx + pz * m.Dz) / m.HalfLength, v = (px * rx + pz * rz) / m.HalfWidth;
                if (Math.Abs(u) > 1f || Math.Abs(v) > 1f) return;
                if (m.Mirrored) v = -v;
                float tu = t.Repeat > 0f ? m.Shift + (u + 1f) * m.HalfLength / t.Repeat : u * 0.5f + 0.5f;
                Sample(sheet, t, tu, v * 0.5f + 0.5f, out float r, out float g, out float b, out float a);
                bool paint = m.Art <= StreetArt.Band || m.Art >= StreetArt.ArrowAhead && m.Art <= StreetArt.ArrowBoth;
                a = paint ? Math.Clamp((a + m.Strength - 1f) * 3.5f, 0f, 1f) : a * m.Strength;
                Blend(image, i, r, g, b, a);
            });
        }
        foreach (KerbDrift d in plan.Drifts)
        {
            List<KerbPoint> run = plan.Kerbs[d.Run];
            for (int i = d.First + 1; i < d.First + d.Count; i++)
                Ribbon(image, n, x0, z0, size, scale, run[i - 1], run[i], -d.Width, 0f, (along, across) =>
                {
                    StreetAtlas.Tile t = StreetAtlas.Of(StreetArt.Drift);
                    Sample(sheet, t, d.Shift + along / t.Repeat, across, out float r, out float g, out float b, out float a);
                    return (r, g, b, a * d.Strength);
                });
        }
        var rgba = new byte[n * n * 4];
        for (int i = 0; i < n * n; i++)
        {
            for (int c = 0; c < 3; c++) rgba[i * 4 + c] = (byte)Math.Clamp(image[i * 3 + c], 0f, 255f);
            rgba[i * 4 + 3] = 255;
        }
        Png.Write(path, n, n, rgba);
    }

    private static void Box(int n, float x0, float z0, float size, float scale, float cx, float cz, float reach, Action<int, float, float> paint)
    {
        int ax = Math.Max(0, (int)((cx - reach - x0) * scale)), bx = Math.Min(n - 1, (int)((cx + reach - x0) * scale) + 1);
        int ay = Math.Max(0, (int)((z0 + size - cz - reach) * scale)), by = Math.Min(n - 1, (int)((z0 + size - cz + reach) * scale) + 1);
        for (int y = ay; y <= by; y++)
            for (int x = ax; x <= bx; x++) paint(y * n + x, x0 + (x + 0.5f) / scale, z0 + size - (y + 0.5f) / scale);
    }

    private static void Ribbon(float[] image, int n, float x0, float z0, float size, float scale, KerbPoint a, KerbPoint b, float inner, float outer, Func<float, float, (float, float, float, float)> colour)
    {
        float length = Math.Max(1e-3f, b.Along - a.Along), dx = (b.X - a.X) / length, dz = (b.Z - a.Z) / length;
        float nx = a.Nx + b.Nx, nz = a.Nz + b.Nz, l = MathF.Sqrt(nx * nx + nz * nz);
        nx /= l;
        nz /= l;
        Box(n, x0, z0, size, scale, (a.X + b.X) * 0.5f, (a.Z + b.Z) * 0.5f, length * 0.5f + 1f, (i, x, z) =>
        {
            float px = x - a.X, pz = z - a.Z, along = px * dx + pz * dz, across = px * nx + pz * nz;
            if (along < 0f || along > length || across < inner || across > outer) return;
            var c = colour(a.Along + along, (across - inner) / (outer - inner));
            Blend(image, i, c.Item1, c.Item2, c.Item3, c.Item4);
        });
    }

    private static void Sample(StreetAtlas.Sheet sheet, StreetAtlas.Tile t, float u, float v, out float r, out float g, out float b, out float a)
    {
        int x = t.X + Math.Clamp((int)((t.Repeat > 0f ? u - MathF.Floor(u) : u) * t.W), 0, t.W - 1), y = t.Y + Math.Clamp((int)(v * t.H), 0, t.H - 1);
        int o = (y * StreetAtlas.Width + x) * 4;
        byte[] c = sheet.Color[0];
        r = c[o];
        g = c[o + 1];
        b = c[o + 2];
        a = c[o + 3] / 255f;
    }

    private static void Blend(float[] image, int i, float r, float g, float b, float a)
    {
        image[i * 3] += (r - image[i * 3]) * a;
        image[i * 3 + 1] += (g - image[i * 3 + 1]) * a;
        image[i * 3 + 2] += (b - image[i * 3 + 2]) * a;
    }

    private static byte[] Flat(byte[] rgba)
    {
        var o = new byte[rgba.Length];
        for (int i = 0; i < o.Length; i += 4)
        {
            float a = rgba[i + 3] / 255f;
            for (int c = 0; c < 3; c++) o[i + c] = (byte)(rgba[i + c] * a + 78f * (1f - a));
            o[i + 3] = 255;
        }
        return o;
    }

    private static byte[] Opaque(byte[] rgba)
    {
        var o = (byte[])rgba.Clone();
        for (int i = 3; i < o.Length; i += 4) o[i] = 255;
        return o;
    }
}
