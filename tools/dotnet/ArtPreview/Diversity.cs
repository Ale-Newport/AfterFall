using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Afterfall.Domain.World;

internal static class Diversity
{
    private static int Grid(float x) => (int)Math.Round(x / 1.8, MidpointRounding.AwayFromZero);
    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).Substring(0, 24);
    private static string Sorted(IEnumerable<string> values) => string.Join(";", values.OrderBy(v => v, StringComparer.Ordinal));

    // Geometry labels the vertices. Sort labelled edges, including the street node, independently of creation order.
    private static (string Footprint, string Interior, string Facade, string Combined) Signatures(BuildingPlan plan)
    {
        RoomGraph graph = BuildingPlanValidator.Graph(plan);
        string footprint = $"{Grid(Math.Min(plan.Width, plan.Depth))}×{Grid(Math.Max(plan.Width, plan.Depth))}";
        string volume = $"{footprint}/{plan.Floors}/{Grid(plan.FloorHeight)}/{plan.PitchedRoof}/{plan.HippedRoof}";
        var layouts = new List<string>();
        var faces = new List<string>();
        var full = new List<string>();
        for (int turn = 0; turn < 4; turn++)
        {
            (int X, int Z) Rotate(float x, float z)
            {
                for (int i = 0; i < turn; i++) (x, z) = (-z, x);
                return (Grid(x), Grid(z));
            }
            string Box(int f, float x, float z, float u, float v)
            {
                var a = Rotate(x, z);
                var b = Rotate(u, v);
                return $"{f}:{Math.Min(a.X, b.X)},{Math.Min(a.Z, b.Z)},{Math.Max(a.X, b.X)},{Math.Max(a.Z, b.Z)}";
            }
            var rooms = graph.Rooms.Select(r => Box(r.Floor, r.X0, r.Z0, r.X1, r.Z1)).Append("street").ToArray();
            var links = new List<string>();
            for (int i = 0; i < graph.Links.Count; i++)
                foreach (var link in graph.Links[i])
                {
                    if (link.To <= i) continue;
                    string a = rooms[i], b = rooms[link.To];
                    if (string.CompareOrdinal(a, b) > 0) (a, b) = (b, a);
                    links.Add(a + "/" + link.Via + "/" + b);
                }
            string core = plan.Lift + "/" + Sorted(plan.Stairs.Select(s =>
                Box(s.FromFloor, s.X0, s.ZStart, s.X1, s.ZEnd) + Rotate(s.X0, s.ZStart)));
            string layout = Hash(Sorted(rooms) + "|" + Sorted(links) + "|" + core);
            string face = Hash(Sorted(plan.Walls.Where(w => w.Exterior).SelectMany(w => w.Openings.Select(o =>
            {
                BuildingPlanValidator.OpeningCentre(w, o, out float x, out float z);
                return $"{w.Floor}/{o.Kind}/{Rotate(x, z)}/{Grid(o.Width)}";
            }))));
            layouts.Add(layout);
            faces.Add(face);
            full.Add(Hash(volume + "|" + layout + "|" + face));
        }
        string First(List<string> list) => list.OrderBy(s => s, StringComparer.Ordinal).First();
        return (footprint, First(layouts), First(faces), First(full));
    }

    public static int Write(string directory, int seed, int revision)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var world = WorldGenerator.Generate(seed, 3, revision);
        var rows = new ConcurrentBag<(string Id, string Footprint, string Interior, string Facade, string Combined, int Rooms, string Errors)>();
        // A full spatial lattice, plus every imported district. Never integrate the world into the session.
        var sectors = new HashSet<(int X, int Z)>();
        for (int z = 1; z < world.ChunksAcross; z += 6)
            for (int x = 1; x < world.ChunksAcross; x += 6) sectors.Add((x, z));
        foreach (var p in world.Pois.Where(p => p.Id.StartsWith("atlas_", StringComparison.Ordinal) || p.Id.StartsWith("centre_", StringComparison.Ordinal)))
            sectors.Add((WorldLayout.ChunkOf(p.Center.X), WorldLayout.ChunkOf(p.Center.Z)));
        Parallel.ForEach(sectors, new ParallelOptions { MaxDegreeOfParallelism = 4 }, sector =>
        {
            var c = new ChunkContent(sector.X, sector.Z);
            world.Chunks.Populate(world, c);
            foreach (var p in c.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)).Select(b =>
                BuildingPlans.PlaceCityBlock(b).Plan).Concat(c.Plans.Select(q => q.Plan)))
            {
                var errors = BuildingPlanValidator.Check(p);
                var sig = Signatures(p);
                rows.Add((p.Id, sig.Footprint, sig.Interior, sig.Facade, sig.Combined, p.Rooms.Count, string.Join(" / ", errors)));
            }
        });
        var sorted = rows.OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
        var valid = sorted.Where(r => r.Errors.Length == 0).ToList();
        if (sorted.Select(r => r.Id).Distinct().Count() != sorted.Count) throw new InvalidDataException("Duplicate placed plan");
        using var csv = new StreamWriter(Path.Combine(directory, "signatures.tsv"));
        csv.WriteLine("plan\tfootprint\tlayout\tfacade\tcombined\trooms\tissues");
        foreach (var r in sorted) csv.WriteLine($"{r.Id}\t{r.Footprint}\t{r.Interior}\t{r.Facade}\t{r.Combined}\t{r.Rooms}\t{r.Errors}");
        using var output = new StreamWriter(Path.Combine(directory, "DIVERSITY.md"));
        void Log(string line) { Console.WriteLine(line); output.WriteLine(line); }
        var groups = valid.GroupBy(r => r.Combined).OrderByDescending(g => g.Count()).ToList();
        Log($"# Placed plans, seed {seed}, parcel revision {revision}\n");
        Log($"Sampled {sectors.Count} sectors at stride six from (1,1), plus imported and civic districts included in that total. " +
            $"Validated {valid.Count} of {rows.Count} plans. Excluded {rows.Count - valid.Count} failures from all signature counts. " +
            "The legacy prop shells are outside this sample. Each placement counts once regardless of the number of dwellings.\n");
        Log($"Distinct footprints {valid.Select(v => v.Footprint).Distinct().Count()}, interiors {valid.Select(v => v.Interior).Distinct().Count()}, " +
            $"facades {valid.Select(v => v.Facade).Distinct().Count()}, combined {groups.Count}.\n");
        Log("Geometry uses 1.8 m bins in the local frame. Room bounds and floor label graph vertices. Sorted links distinguish street, door, open and stair connections. " +
            "Include lift, stair runs, height, floors, roof form and exterior openings. Choose the least digest over all quarter turns. " +
            "Exclude IDs, labels, materials, furnishings, seeds and global poses. These are lower bounds on placed designs in the sample. They do not certify physical traversal.\n");
        if (valid.Count != 0)
        {
            var largest = valid.OrderByDescending(r => r.Rooms).First();
            Log($"Largest sampled building has {largest.Rooms} rooms, `{largest.Id}`.\n");
        }
        Log("## Most common combined designs\n");
        foreach (var group in groups.Take(10)) Log($"- {group.Count()} placements including `{group.First().Id}`");
        foreach (var r in sorted.Where(r => r.Errors.Length > 0).Take(6)) Log($"- Rejected `{r.Id}` {r.Errors}");
        return valid.Count == rows.Count ? 0 : 1;
    }
}
