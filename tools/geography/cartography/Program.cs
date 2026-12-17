using Afterfall.Domain.World;
using Afterfall.Core;
using System.Text.Json;
using System.Collections.Concurrent;
const int seed = 20261107;
const int revision = WorldGenerator.CurrentBasinParcelRevision;
var w = WorldGenerator.Generate(seed, 3, revision);
if (args.Length == 1 && args[0] == "extremes")
{
    Extremes.Write(w);
    return;
}
if (args.Length == 1 && args[0] == "retention")
{
    Retention.Check(w);
    return;
}
if (args.Length == 1 && args[0] == "freight")
{
    var sites = new List<object>();
    void Visit(int x, int z, string name)
    {
        var chunk = w.EnsureChunk(x, z);
        foreach (var f in chunk.Fixtures.Where(o => o.Key.StartsWith("freight:", StringComparison.Ordinal)))
        {
            bool dock = f.Key.StartsWith("freight:landing:", StringComparison.Ordinal);
            string suffix = f.Key.EndsWith(":west") ? " oeste" : f.Key.EndsWith(":east") ? " este" : "";
            Vec3 p = dock ? chunk.Props.Single(o => o.Kind == "landing").Position : f.Position;
            sites.Add(new { kind = dock ? "landing" : "freight", n = name + suffix, x = p.X, y = 65536 - p.Z, r = 4f });
        }
    }
    foreach (var station in ((BasinWorld)w.Chunks).Stations)
        Visit(WorldLayout.ChunkOf(station.Centre.X), WorldLayout.ChunkOf(station.Centre.Z), "Consigna · " + station.Name);
    foreach (var poi in w.Pois.Where(p => p.Id.StartsWith("centre_", StringComparison.Ordinal)))
        Visit(WorldLayout.ChunkOf(poi.Center.X), WorldLayout.ChunkOf(poi.Center.Z), "Carga · " + poi.Name);
    Visit(101, 52, "Muelle oeste del Aldwater");
    Visit(103, 52, "Muelle este del Aldwater");
    File.WriteAllText("freight.json", JsonSerializer.Serialize(sites));
    Console.WriteLine($"{sites.Count} freight stops");
    return;
}
bool parcelsOnly = args.Length == 1 && args[0] == "parcels";
if (!parcelsOnly && args.Length != 0) throw new ArgumentException("Use no arguments for a full export, or parcels, extremes, freight or retention.");
var basin = (BasinWorld)w.Chunks;
var kinds = new[] { "house", "clinic", "shop", "garage", "warehouse", "shack", "barn", "city_semi", "city_midrise", "city_terrace", "city_shed", "city_tower", "city_church", "flats", "supermarket", "station", "apartments", "city_park", "canopy", "tent", "silo", "transformer", "platform", "bridge", "townhouse", "store", "office", "school", "hall", "church" };
static void road(BinaryWriter f, List<Vec3> line, float width, int type)
{
    f.Write(type); f.Write(width); f.Write(line.Count);
    foreach (var pt in line) { f.Write(pt.X); f.Write(65536 - pt.Z); }
}
using (var f = new BinaryWriter(File.Create("network")))
{
    foreach (var r in w.Rivers) road(f, r.Points, r.Width, 0);
    foreach (var r in w.Roads) road(f, r.Points, r.Width, r.Rail ? 5 : r.Paved ? 4 : 2);
}
var labels = w.Pois.Select(p => new { kind = p.Kind, n = p.Name, x = p.Center.X, y = 65536 - p.Center.Z, r = p.Radius }).ToList();
labels.Add(new { kind = "spawn", n = "Inicio", x = w.PlayerSpawn.X, y = 65536 - w.PlayerSpawn.Z, r = 1f });
File.WriteAllText("labels.json", JsonSerializer.Serialize(labels));
File.WriteAllText("lakes.json", JsonSerializer.Serialize(w.Lakes.Select(l => new { n = l.Name, x = l.Center.X, y = 65536 - l.Center.Z, r = l.Radius })));
File.WriteAllText("kinds.json", JsonSerializer.Serialize(kinds));
int n = 0, builds = 0;
var stats = new ConcurrentDictionary<string, int>();
var forests = new int[4096 * 4096];
var opts = new ParallelOptions { MaxDegreeOfParallelism = 3 };
{
    Parallel.For(0, w.ChunksAcross, opts, z =>
    {
        using var f = new BinaryWriter(File.Create($"houses{z:D3}"));
        using var s = new BinaryWriter(File.Create($"streets{z:D3}"));
        for (int x = 0; x < w.ChunksAcross; x++)
        {
            var c = new ChunkContent(x, z);
            basin.Populate(w, c);
            void rect(string type, Vec3 p, float a, float b, float yaw, int floors)
            {
                int i = Array.IndexOf(kinds, type);
                if (i < 0) throw new Exception(type);
                f.Write(p.X); f.Write(65536 - p.Z); f.Write(a); f.Write(b); f.Write(yaw); f.Write(i); f.Write(floors);
                if (i < 17) Interlocked.Increment(ref builds);
            }
            foreach (var b in c.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)))
            {
                var h = BuildingPlans.ShapeOf(b); rect(b.Kind, BuildingPlans.CityOrigin(b, h), h.Width, h.Depth, b.Yaw, h.Floors);
            }
            foreach (var b in c.Plans)
            {
                var k = b.Plan.Id.Split('|')[0]; rect(k.EndsWith("_apartments") ? "apartments" : k, b.Origin, b.Plan.Width, b.Plan.Depth, b.Yaw, b.Plan.Floors);
            }
            foreach (var p in c.Props)
            {
                stats.AddOrUpdate(p.Kind, 1, (_, v) => v + 1);
                if (p.Kind == "apartment" || p.PlanId.Length > 0 || Array.IndexOf(kinds, p.Kind) < 0) continue;
                rect(p.Kind, p.Position, p.Size.X, p.Size.Z, p.Yaw, 1);
            }
            foreach (var r in c.Streets) road(s, r.Points, r.Width, r.Rail ? 5 : r.Paved ? 3 : 1);
            foreach (var t in c.Nodes) if (t.DefId.StartsWith("tree_"))
            {
                int a = Math.Clamp((int)(t.Position.X / 16), 0, 4095), b = Math.Clamp((int)((65536 - t.Position.Z) / 16), 0, 4095);
                Interlocked.Increment(ref forests[b * 4096 + a]);
            }
        }
        if (Interlocked.Increment(ref n) % 8 == 0) Console.WriteLine($"{n}/128, {builds} buildings");
    });
    File.WriteAllBytes("trees", forests.Select(v => (byte)Math.Min(v, 255)).ToArray());
    File.WriteAllText("props.json", JsonSerializer.Serialize(stats)); Console.WriteLine($"Finished: {builds} buildings");
}
File.WriteAllText("export.json", JsonSerializer.Serialize(new { seed, revision, buildings = builds, sectors = w.ChunksAcross * w.ChunksAcross }));
if (parcelsOnly) return;
const int width = 4096;
var data = new byte[width * width * 12];
_ = basin.MapBiome(0, 0); _ = w.MapHeightAt(0, 0);
Parallel.For(0, width, opts, j =>
{
    for (int i = 0; i < width; i++)
    {
        float x = 16 * i + 8, z = 65536 - 16 * j - 8; int o = 12 * (j * width + i);
        var b = basin.Biome(x, z); float h = w.MapHeightAt(x, z);
        int v = Math.Clamp((int)(h * 50), 0, 65535); data[o] = (byte)v; data[o + 1] = (byte)(v >> 8);
        static byte B(float f) => (byte)Math.Clamp((int)(255 * f), 0, 255);
        data[o + 2] = B(b.Forest); data[o + 3] = B(b.Farm); data[o + 4] = B(b.City); data[o + 5] = B(b.Snow); data[o + 6] = B(b.Marsh); data[o + 7] = B(b.Badlands); data[o + 8] = B(b.Beach); data[o + 9] = B(b.Moor); data[o + 10] = B(b.Mountain); data[o + 11] = B(b.Lakes);
    }
});
File.WriteAllBytes("terrain", data);
