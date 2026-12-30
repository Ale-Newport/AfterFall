// Renders AFTERFALL's procedural art to PNG without Unity, so textures and icons can be reviewed headlessly.
//
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- census <outdir> [basin seed] [parcel revision]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- survey <outdir> [basin seed] [parcel revision]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- textures <outdir> [filter]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- icons <outdir> [filter]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- all <outdir>
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- map <outdir> [seed]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- items <outdir> [filter: parts of shape or item ids, comma-separated, or family:<name>]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- catalog <outdir>
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- street-surface <outdir> [seed]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- blood <outdir>
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- woods <outdir> [leaves | bark | trees | shrubs | away | track | standins, comma-separated]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- cars <outdir> [bodies and views, comma-separated: sedan, front, side, rear, wheel, door, seat, open, l1, clay, ...]
//   dotnet run -c Release --project tools/dotnet/ArtPreview -- audio <outdir> [sheets | beginnings of sound names, comma-separated]
//
// textures: for every Surface declared in the Art sources, <key>_lit.png (2x2 tiles, lit, mid-grey tint: check
//           seams and relief), <key>_albedo.png and <key>_normal.png.
// icons:    every item in Resources/Content/items.json at 128 px (<id>.png), plus icons_sheet.png
//           showing all icons on slot-coloured tiles at 128 px and at the 56 px they get in the HUD.
// items:    the item model kit: shapes_<group>.png with every shape archetype at its default parameters, and
//           catalog_<family>.png with the icon of every catalogue item rendered from its model (order printed).
// catalog:  item_visuals.json (per item: shape, stand-in or not, the shape it awaits, triangle count, problems) for
//           the coverage report; exits 1 if a registered shape builds a malformed model or an empty icon.
// street-surface: the sheet of road paint, kerbs, repairs and litter, and Northbridge's streets seen from above.
// blood:    the sheet of splashes, runs, pools and drops, as it looks fresh, dry and with the pools only begun.
// signs:    the lettering of signs, plain and bold, from across the street and along the wall, sampled as the game does.
// cars:     every vehicle from several sides, in the sun with a sky to mirror, and what it costs
// woods:    the sheet of leaf and needle sprays, the bark of every kind of tree, every tree at each level of detail
//           with its triangle count, and the stand-ins for far away next to the trees they replace.
// audio:    every sound as a WAV file, and audio.txt with its measures and what is out of bounds (exits 1 if anything is);
//           "sheets" adds pictures of the spectra over time.
using Afterfall.Domain.World;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.Art.Items;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Persistence;

internal static class Program
{
    private static int Main(string[] args)
    {
        if (args.Length < 2)
        {
            Console.Error.WriteLine("usage: ArtPreview <textures|icons|conditions|items|catalog|map|survey|census|diversity|furniture|plan-cost|atlas|hillside|streets|street-surface|blood|signs|woods|cars|audio|all> <outdir> [filter | seed] [revision or world version] [furniture scope: sample|centres|full|other|region]");
            return 2;
        }
        string mode = args[0], outDir = Path.GetFullPath(args[1]);
        string filter = args.Length > 2 ? args[2] : null;
        Directory.CreateDirectory(outDir);
        if (mode == "street-surface") return StreetPreview.Write(outDir, filter == null ? 20261107 : int.Parse(filter));
        if (mode == "blood") return Blood(outDir);
        if (mode == "signs") return SignPreview.Write(outDir);
        if (mode == "woods") return WoodsPreview.Write(outDir, filter);
        if (mode == "cars") return CarPreview.Write(outDir, filter);
        if (mode == "audio") return AudioPreview.Write(outDir, filter);
        if (mode == "streets") return StreetSurvey.Write(outDir, filter == null ? 20261107 : int.Parse(filter));
        if (mode == "coast" || mode == "northbridge" || mode == "hillside" || mode == "furnished") return CoastSurvey.Write(outDir, filter == null ? 20261107 : int.Parse(filter), mode != "coast", mode == "hillside" || mode == "furnished", mode == "furnished");
        if (mode == "plan-cost") return PlanCost.Write(outDir);
        if (mode == "textures" || mode == "all") Textures(outDir, filter);
        if (mode == "icons" || mode == "all") Icons(outDir, filter);
        if (mode == "conditions" || mode == "all") ConditionGlyphs(outDir);
        if (mode == "map" || mode == "all") Map(outDir, filter, args.Length > 3 ? args[3] : null);
        if (mode == "items" || mode == "all") ItemModels(outDir, filter);
        if (mode == "furniture" || mode == "survey" || mode == "census" || mode == "diversity" || mode == "atlas")
        {
            int seed = filter == null ? 20261107 : int.Parse(filter, System.Globalization.CultureInfo.InvariantCulture);
            int revision = args.Length > 3 ? int.Parse(args[3], System.Globalization.CultureInfo.InvariantCulture) : WorldGenerator.CurrentBasinParcelRevision;
            if (revision < 0 || revision > WorldGenerator.CurrentBasinParcelRevision)
            {
                Console.Error.WriteLine("Unsupported basin parcel revision.");
                return 2;
            }
            if (mode == "furniture" && args.Length > 4 && (args[4] == "other" || args[4] == "region"))
                return FurnitureAudit.OtherBuildings(outDir, seed, revision, args[4] == "region");
            if (mode == "furniture") return FurnitureAudit.Write(outDir, seed, revision, args.Length > 4 ? args[4] : "sample");
            if (mode == "atlas") return AtlasInspection.Write(outDir, seed, revision);
            if (mode == "diversity") return Diversity.Write(outDir, seed, revision);
            return mode == "survey" ? BasinSurvey.Write(outDir, seed, revision) : BasinCensus.Write(outDir, seed, revision);
        }
        if (mode == "catalog") return Catalog(outDir);
        Console.WriteLine("Wrote previews to " + outDir);
        return 0;
    }

    private static int Blood(string outDir)
    {
        byte[] sheet = BloodAtlas.Generate();
        const int n = BloodAtlas.Size;
        foreach ((string name, float limit, float dry) in new[] { ("fresh", 0.5f, 0f), ("dry", 0.5f, 1f), ("begun", 0.82f, 0f) })
        {
            var image = new byte[n * n * 4];
            for (int i = 0; i < n * n; i++)
            {
                float inside = sheet[i * 4 + 3] / 255f, thick = sheet[i * 4 + 2] / 255f, light = 0.75f + 0.9f * (sheet[i * 4] / 255f - 0.5f) + 0.9f * (sheet[i * 4 + 1] / 255f - 0.5f);
                float a = Math.Clamp((inside - limit) / 0.06f + 0.5f, 0f, 1f) * (0.72f + 0.25f * thick);
                float r = 0.42f - 0.2f * thick - 0.12f * dry, g = 0.05f + 0.05f * dry, b = 0.04f + 0.02f * dry;
                for (int c = 0; c < 3; c++) image[i * 4 + c] = (byte)(255f * Math.Clamp((c == 0 ? r : c == 1 ? g : b) * light * a + (0.46f - 0.02f * c) * (1f - a), 0f, 1f));
                image[i * 4 + 3] = 255;
            }
            Png.Write(Path.Combine(outDir, "blood_" + name + ".png"), n, n, image);
        }
        return 0;
    }

    private static void Textures(string outDir, string filter)
    {
        // The shared catalogue plus any Surface declared in other Art classes (custom recipes).
        IEnumerable<Surface> surfaces = typeof(Surface).Assembly.GetTypes()
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static))
            .Where(f => f.FieldType == typeof(Surface)).Select(f => (Surface)f.GetValue(null))
            .Where(s => s != null).GroupBy(s => s.Key).Select(g => g.First());
        foreach (Surface s in surfaces)
        {
            if (filter != null && !s.Key.Contains(filter)) continue;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            SurfaceMaps m = s.Generate(s.Resolution);
            sw.Stop();
            int n = m.Size;
            var albedo = new byte[n * n * 4];
            var normal = new byte[n * n * 4];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    int src = (y * n + x) * 4, dst = ((n - 1 - y) * n + x) * 4;
                    for (int c = 0; c < 3; c++) albedo[dst + c] = ToByte(LinearToSrgb(m.Albedo[src + c]));
                    albedo[dst + 3] = 255;
                    normal[dst] = ToByte(m.Detail[src]);
                    normal[dst + 1] = ToByte(m.Detail[src + 1]);
                    normal[dst + 2] = ToByte(m.Detail[src + 2]);
                    normal[dst + 3] = 255;
                }
            Png.Write(Path.Combine(outDir, s.Key + "_albedo.png"), n, n, albedo);
            Png.Write(Path.Combine(outDir, s.Key + "_normal.png"), n, n, normal);
            Png.Write(Path.Combine(outDir, s.Key + "_lit.png"), n * 2, n * 2, Lit(m, s));
            Console.WriteLine($"{s.Key,-16} {n}px  {sw.ElapsedMilliseconds,4} ms  tile {s.TileMeters} m");
        }
    }

    /// <summary>2x2 tiles shaded like the surface shader with a mid-grey tint and a low sun from the top left.</summary>
    private static byte[] Lit(SurfaceMaps m, Surface s)
    {
        int n = m.Size, w = n * 2;
        var px = new byte[w * w * 4];
        float lx = -0.45f, ly = 0.55f, lz = 0.7f;
        float ll = MathF.Sqrt(lx * lx + ly * ly + lz * lz);
        lx /= ll; ly /= ll; lz /= ll;
        for (int y = 0; y < w; y++)
            for (int x = 0; x < w; x++)
            {
                int src = ((y % n) * n + (x % n)) * 4;
                float nx = (m.Detail[src] * 2f - 1f) * s.NormalStrength, ny = (m.Detail[src + 1] * 2f - 1f) * s.NormalStrength;
                float nz = MathF.Sqrt(MathF.Max(0f, 1f - nx * nx - ny * ny));
                float ndl = MathF.Max(0f, nx * lx + ny * ly + nz * lz);
                float cav = 1f + (m.Detail[src + 2] - 1f) * s.CavityStrength;
                int dst = ((w - 1 - y) * w + x) * 4;
                for (int c = 0; c < 3; c++)
                {
                    float albedo = m.Albedo[src + c] / SurfaceMaps.AlbedoMean * 0.35f;
                    float lin = albedo * (ndl * 1.6f + 0.35f * cav);
                    px[dst + c] = ToByte(LinearToSrgb(lin));
                }
                px[dst + 3] = 255;
            }
        return px;
    }

    private static void Icons(string outDir, string filter)
    {
        string root = FindRepoRoot();
        string json = File.ReadAllText(Path.Combine(root, "Assets/_Afterfall/Resources/Content/items.json"));
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement items = doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement : doc.RootElement.GetProperty("items");
        var list = new List<(string id, IconCanvas icon)>();
        foreach (JsonElement it in items.EnumerateArray())
        {
            string id = it.GetProperty("id").GetString();
            if (filter != null && !id.Contains(filter)) continue;
            string category = it.TryGetProperty("category", out JsonElement c) ? c.GetString() : "";
            string color = it.TryGetProperty("color", out JsonElement col) ? col.GetString() : "#888888";
            IconCanvas icon = ItemIconArt.Render(id, category, color, ItemIconArt.DefaultSize);
            Png.Write(Path.Combine(outDir, id + ".png"), icon.Size, icon.Size, icon.ToRgba32(false));
            list.Add((id, icon));
            Console.WriteLine($"{id,-22} {(ItemIconArt.HasDrawing(id) ? "drawing" : "category symbol (" + category + ")")}");
        }
        Sheet(Path.Combine(outDir, "icons_sheet.png"), list);
    }

    /// <summary>The survivor's condition icons (ConditionIcons).</summary>
    private static void ConditionGlyphs(string outDir)
    {
        var list = new List<(string id, IconCanvas icon)>();
        for (int i = 0; i < Afterfall.Domain.Survival.ConditionIcons.Count; i++)
        {
            string glyph = Afterfall.Domain.Survival.ConditionIcons.Glyph((Afterfall.Domain.Survival.ConditionIcon)i);
            list.Add((glyph, ItemIconArt.RenderGlyph(glyph, 128)));
        }
        Sheet(Path.Combine(outDir, "condition_sheet.png"), list);
    }

    /// <summary>All icons on slot-coloured tiles: a row of 128 px tiles, then the same icons at 56 px.</summary>
    private static void Sheet(string path, List<(string id, IconCanvas icon)> icons)
    {
        const int cols = 8, big = 136, small = 64;
        int rows = (icons.Count + cols - 1) / cols;
        int w = cols * big, h = rows * (big + small);
        var px = new float[w * h * 4];
        for (int i = 0; i < w * h; i++)
        {
            px[i * 4] = 40 / 255f; px[i * 4 + 1] = 42 / 255f; px[i * 4 + 2] = 38 / 255f; px[i * 4 + 3] = 1f;
        }
        for (int k = 0; k < icons.Count; k++)
        {
            int cx = (k % cols) * big, cy = (k / cols) * (big + small);
            Paste(px, w, icons[k].icon, cx + 4, cy + 4, 128);
            Paste(px, w, icons[k].icon, cx + 40, cy + big + 4, 56);
        }
        var bytes = new byte[w * h * 4];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = ToByte(px[i]);
        Png.Write(path, w, h, bytes);
    }

    /// <summary>Box-filtered paste of a premultiplied icon onto an opaque sheet.</summary>
    private static void Paste(float[] dst, int w, IconCanvas icon, int ox, int oy, int size)
    {
        float k = (float)icon.Size / size;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                int n = 0;
                for (int sy = (int)(y * k); sy < (int)((y + 1) * k) && sy < icon.Size; sy++)
                    for (int sx = (int)(x * k); sx < (int)((x + 1) * k) && sx < icon.Size; sx++)
                    {
                        int s = (sy * icon.Size + sx) * 4;
                        r += icon.Px[s]; g += icon.Px[s + 1]; b += icon.Px[s + 2]; a += icon.Px[s + 3];
                        n++;
                    }
                if (n == 0) continue;
                r /= n; g /= n; b /= n; a /= n;
                int d = ((oy + y) * w + ox + x) * 4;
                dst[d] = r + dst[d] * (1 - a);
                dst[d + 1] = g + dst[d + 1] * (1 - a);
                dst[d + 2] = b + dst[d + 2] * (1 - a);
            }
    }

    private static ContentDatabase LoadContent()
    {
        string dir = Path.Combine(FindRepoRoot(), "Assets/_Afterfall/Resources/Content");
        return ContentJson.Load(ContentJson.FromLookup(name =>
        {
            string path = Path.Combine(dir, name + ".json");
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }));
    }

    private static void ItemModels(string outDir, string filter)
    {
        foreach (IGrouping<string, ShapeInfo> group in ItemShapes.All.GroupBy(s => s.Group).OrderBy(g => g.Key))
        {
            var list = new List<(string id, IconCanvas icon)>();
            foreach (ShapeInfo shape in group.OrderBy(s => s.Name))
            {
                if (!Matches(filter, shape.Name)) continue;
                ItemModel model = ItemShapes.Build(new ItemArt { Shape = shape.Name });
                list.Add((shape.Name, ItemIconRenderer.Render(model)));
                Console.WriteLine($"shape {group.Key,-12} {shape.Name,-18} {model.Mesh.TriangleCount,6} tris{(model.Fallback ? "  BUILD FAILED" : "")}");
            }
            if (list.Count > 0) Sheet(Path.Combine(outDir, "shapes_" + group.Key + ".png"), list);
        }
        ContentDatabase db = LoadContent();
        foreach (IGrouping<string, ItemDefinition> family in db.Items.All.Where(i => i.Art != null).GroupBy(i => string.IsNullOrEmpty(i.Family) ? "other" : i.Family).OrderBy(g => g.Key))
        {
            var list = new List<(string id, IconCanvas icon)>();
            foreach (ItemDefinition item in family.OrderBy(i => i.Id))
            {
                if (!Matches(filter, item.Id) && !Matches(filter, "family:" + item.Family)) continue;
                ItemModel model = ItemShapes.Build(item);
                IconCanvas icon = ItemIconRenderer.Render(model);
                list.Add((item.Id, icon));
                Console.WriteLine($"item  {family.Key,-14} {list.Count - 1,4} {item.Id,-28} {model.Shape,-16}{(model.Fallback ? " STAND-IN" : "")}");
            }
            for (int page = 0; page * 64 < list.Count; page++)
                Sheet(Path.Combine(outDir, $"catalog_{family.Key}{(page > 0 ? "_" + page : "")}.png"), list.Skip(page * 64).Take(64).ToList());
        }
    }

    /// <summary>
    /// True when there is no filter or <paramref name="name"/> contains one of its comma-separated parts
    /// ("chair,table", or "family:furniture" for a whole family).
    /// </summary>
    private static bool Matches(string filter, string name)
    {
        if (string.IsNullOrEmpty(filter)) return true;
        foreach (string part in filter.Split(','))
            if (part.Length > 0 && name.Contains(part)) return true;
        return false;
    }

    /// <summary>
    /// How far an icon is, on the whole, from the ground of a filled slot (0 to 1), at the size it has there: the mean
    /// difference in lightness over all it covers.
    /// </summary>
    private static float Contrast(IconCanvas icon)
    {
        const int size = 64;
        const float ground = 0.2f;
        var px = new float[size * size * 4];
        for (int i = 0; i < px.Length; i++) px[i] = ground;
        Paste(px, size, icon, 0, 0, size);
        float sum = 0f, area = 0f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int d = (y * size + x) * 4, s = (y * (icon.Size / size) * icon.Size + x * (icon.Size / size)) * 4;
                if (icon.Px[s + 3] < 0.6f) continue;
                sum += Math.Abs(px[d] * 0.3f + px[d + 1] * 0.59f + px[d + 2] * 0.11f - ground);
                area += 1f;
            }
        return area > 0f ? sum / area : 0f;
    }

    /// <summary>Checks every catalogue item's model and writes item_visuals.json; returns 1 when any is broken.</summary>
    private static int Catalog(string outDir)
    {
        ContentDatabase db = LoadContent();
        var rows = new SortedDictionary<string, object>(StringComparer.Ordinal);
        int bad = 0;
        foreach (ItemDefinition item in db.Items.All)
        {
            string problem = null;
            bool hasArt = item.Art != null && !string.IsNullOrEmpty(item.Art.Shape);
            // A shape with no model yet is a stand-in, not an error: the catalogue names the object's own shape
            // rather than borrowing an unrelated one, and the report keeps such items below VISUALIZED.
            string awaiting = hasArt && !ItemShapes.Has(item.Art.Shape) ? item.Art.Shape : null;
            if (awaiting != null) hasArt = false;
            ItemModel model = ItemShapes.Build(item);
            if (problem == null && hasArt && model.Fallback) problem = "model failed to build";
            if (problem == null && !model.Mesh.IsWellFormed(out string why)) problem = why;
            if (problem == null && hasArt && item.Furniture != null)
            {
                // A piece of furniture stands at its own size: the model must fill the box the survivor walks round.
                model.Mesh.Bounds(out P3 lo, out P3 hi);
                FurnitureStats f = item.Furniture;
                float mw = hi.X - lo.X, md = hi.Z - lo.Z, mh = hi.Y - lo.Y;
                if (Math.Abs(mh - f.Height) > 0.25f * f.Height + 0.05f || mw > f.Width * 1.3f + 0.05f || md > f.Depth * 1.3f + 0.05f || mw < f.Width * 0.6f || md < f.Depth * 0.6f)
                    problem = $"the model is {mw:0.00} × {md:0.00} × {mh:0.00} m, the piece {f.Width:0.00} × {f.Depth:0.00} × {f.Height:0.00} m";
            }
            IconCanvas icon = ItemIconRenderer.Render(model, 64);
            float coverage = 0f;
            for (int i = 3; i < icon.Px.Length; i += 4) coverage += icon.Px[i];
            coverage /= icon.Size * icon.Size;
            if (problem == null && coverage < 0.02f) problem = "icon is empty";
            float contrast = Contrast(ItemIconRenderer.IconFor(item));
            if (problem == null && contrast < 0.1f) problem = $"icon hardly stands out from its slot ({contrast:0.000})";
            if (problem != null && hasArt)
            {
                bad++;
                Console.Error.WriteLine($"{item.Id}: {problem}");
            }
            rows[item.Id] = new { shape = model.Shape, standIn = model.Fallback || awaiting != null, awaiting, handDrawn = ItemIconArt.HasDrawing(item.Id), triangles = model.Mesh.TriangleCount, iconCoverage = Math.Round(coverage, 3), iconContrast = Math.Round(contrast, 3), problem };
        }
        File.WriteAllText(Path.Combine(outDir, "item_visuals.json"), JsonSerializer.Serialize(new { shapes = ItemShapes.All.Select(s => s.Name).OrderBy(n => n).ToArray(), items = rows }, new JsonSerializerOptions { WriteIndented = true }));
        int own = rows.Values.Count(r => !(bool)r.GetType().GetProperty("standIn").GetValue(r));
        Console.WriteLine($"{rows.Count} items, {own} with their own model, {rows.Count - own} stand-ins, {bad} broken");
        return bad > 0 ? 1 : 0;
    }

    private static string FindRepoRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (dir != null && !Directory.Exists(Path.Combine(dir, "Assets/_Afterfall"))) dir = Path.GetDirectoryName(dir);
        return dir ?? Directory.GetCurrentDirectory();
    }

    /// <summary>The world map as the game draws it (map.png, north up) for a seed.</summary>
    private static void Map(string outDir, string seedText, string versionText = null)
    {
        int seed = int.TryParse(seedText, out int s) ? s : 20261107;
        int version = int.TryParse(versionText, out int v) ? v : 1;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        // "coast": the Kessel Coast as a new game has it.
        var layout = versionText == "coast" ? Afterfall.Domain.World.WorldGenerator.Generate(seed, 3, coast: true, northbridge: true, hillside: true, furnished: true) : Afterfall.Domain.World.WorldGenerator.Generate(seed, version);
        var features = Afterfall.Domain.World.MapFeatures.Build(layout);
        long gen = sw.ElapsedMilliseconds;
        int res = layout.Size > 1000f ? 2048 : 1024;
        byte[] px = Afterfall.Domain.World.MapRasterizer.Render(layout, features, 0f, 0f, layout.Size, layout.Size, res, res);
        long draw = sw.ElapsedMilliseconds - gen;
        var flipped = new byte[px.Length];
        for (int y = 0; y < res; y++) Array.Copy(px, y * res * 4, flipped, (res - 1 - y) * res * 4, res * 4);
        Png.Write(Path.Combine(outDir, "map.png"), res, res, flipped);
        Console.WriteLine($"map: seed {seed}, {layout.Size:0} m, layout {gen} ms, raster {res}x{res} in {draw} ms");
    }

    private static float LinearToSrgb(float v) => v <= 0.0031308f ? v * 12.92f : 1.055f * MathF.Pow(v, 1f / 2.4f) - 0.055f;
    private static byte ToByte(float v) => (byte)Math.Clamp((int)MathF.Round(v * 255f), 0, 255);
}

/// <summary>Minimal RGBA8 PNG writer.</summary>
internal static class Png
{
    private static readonly uint[] Crc = BuildCrc();

    public static void Write(string path, int w, int h, byte[] rgba)
    {
        using var fs = File.Create(path);
        fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var ihdr = new byte[13];
        Be(ihdr, 0, (uint)w);
        Be(ihdr, 4, (uint)h);
        ihdr[8] = 8; ihdr[9] = 6;
        Chunk(fs, "IHDR", ihdr);
        using var raw = new MemoryStream();
        using (var z = new ZLibStream(raw, CompressionLevel.Optimal, true))
        {
            for (int y = 0; y < h; y++)
            {
                z.WriteByte(0);
                z.Write(rgba, y * w * 4, w * 4);
            }
        }
        Chunk(fs, "IDAT", raw.ToArray());
        Chunk(fs, "IEND", Array.Empty<byte>());
    }

    private static void Chunk(Stream s, string type, byte[] data)
    {
        var len = new byte[4];
        Be(len, 0, (uint)data.Length);
        s.Write(len);
        byte[] t = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(t);
        s.Write(data);
        uint c = 0xffffffffu;
        foreach (byte b in t) c = Crc[(c ^ b) & 0xff] ^ (c >> 8);
        foreach (byte b in data) c = Crc[(c ^ b) & 0xff] ^ (c >> 8);
        var crc = new byte[4];
        Be(crc, 0, c ^ 0xffffffffu);
        s.Write(crc);
    }

    private static void Be(byte[] b, int o, uint v)
    {
        b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v;
    }

    private static uint[] BuildCrc()
    {
        var t = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            uint c = n;
            for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320u ^ (c >> 1) : c >> 1;
            t[n] = c;
        }
        return t;
    }
}
