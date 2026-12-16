using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Afterfall.Domain.World;

internal static class FurnitureAudit
{
    internal static int Write(string directory, int seed, int revision, bool centresOnly)
    {
        var layout = WorldGenerator.Generate(seed, 3, revision);
        var counts = new ConcurrentDictionary<string, int>();
        var errors = new ConcurrentBag<string>();
        var sites = layout.Pois.Where(p => p.Id.StartsWith("centre_", StringComparison.Ordinal) || p.Id.StartsWith("atlas_", StringComparison.Ordinal))
            .Select(p => (X: WorldLayout.ChunkOf(p.Center.X), Z: WorldLayout.ChunkOf(p.Center.Z))).ToHashSet();
        if (!centresOnly)
            for (int z = 1; z < layout.ChunksAcross; z += 6)
                for (int x = 1; x < layout.ChunksAcross; x += 6) sites.Add((x, z));
        void Count(string key) => counts.AddOrUpdate(key, 1, (_, n) => n + 1);
        Parallel.ForEach(sites, new ParallelOptions { MaxDegreeOfParallelism = 4 }, site =>
        {
            var owner = new ChunkContent(site.X, site.Z);
            layout.Chunks.Populate(layout, owner);
            foreach (var b in owner.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)))
            {
                var plan = BuildingPlans.PlaceCityBlock(b).Plan;
                bool fitted = false;
                foreach (var r in plan.Rooms)
                {
                    if (r.Function.Length == 0)
                    {
                        string label = r.Name.ToLowerInvariant();
                        Count("Circulation " + new[] { "hall", "landing", "corridor", "concourse" }.FirstOrDefault(label.Contains));
                        continue;
                    }
                    fitted = true;
                    Count(r.Function);
                    foreach (string problem in RoomInspection.Check(plan, r))
                    {
                        Count("FAIL " + r.Function + " " + problem);
                        errors.Add($"{plan.Id}\t{r.Floor}\t{r.Name}\t{r.X1 - r.X0:F2}\t{r.Z1 - r.Z0:F2}\t{problem}");
                    }
                }
                if (fitted) Count("Buildings with fitted rooms");
                else Count("Without fitted rooms " + b.Kind);
            }
        });
        File.WriteAllLines(Path.Combine(directory, "furniture-errors.tsv"), errors.OrderBy(s => s, StringComparer.Ordinal));
        var lines = counts.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key + "\t" + e.Value).ToList();
        File.WriteAllLines(Path.Combine(directory, "furniture.tsv"), lines);
        foreach (string line in lines) Console.WriteLine(line);
        return errors.IsEmpty ? 0 : 1;
    }
}
