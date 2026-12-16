using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Afterfall.Domain.World;

internal static class BasinCensus
{
    private sealed class Row
    {
        public readonly Dictionary<string, int> Buildings = new Dictionary<string, int>();
        public readonly Dictionary<(string Kind, float Width, float Depth, int Floors), int> Massing =
            new Dictionary<(string, float, float, int), int>();
        public int Floors, Props, Nodes, Containers, Fixtures, Cars, EmptyLand, Multistorey, Land, BuiltSectors;
        public int Plans, ValidPlans, ValidMultistorey, AccessibleRooms, Rooms, Furnished;
        public readonly List<string> InvalidExamples = new List<string>();
    }

    private static readonly HashSet<string> CottageKinds = new HashSet<string>
        { "house", "clinic", "shop", "garage", "warehouse", "shack", "barn" };

    internal static bool Standalone(string kind) => CottageKinds.Contains(kind);

    public static int Write(string directory, int seed, int revision)
    {
        var world = WorldGenerator.Generate(seed, 3, revision);
        var basin = (BasinWorld)world.Chunks;
        int side = world.ChunksAcross;
        var rows = new Row[side];
        var pixels = new byte[side * side * 4];
        var timer = Stopwatch.StartNew();
        Parallel.For(0, side, new ParallelOptions { MaxDegreeOfParallelism = 4 }, z =>
        {
            var row = rows[z] = new Row();
            for (int x = 0; x < side; x++)
            {
                var chunk = new ChunkContent(x, z);
                basin.Populate(world, chunk);
                int buildings = 0;
                void Count(string kind, float width, float depth, int floors)
                {
                    buildings++;
                    row.Buildings[kind] = row.Buildings.GetValueOrDefault(kind) + 1;
                    var key = (kind, width, depth, floors);
                    row.Massing[key] = row.Massing.GetValueOrDefault(key) + 1;
                    row.Floors += floors;
                    if (floors > 1) row.Multistorey++;
                }
                foreach (var b in chunk.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)))
                {
                    var shape = BuildingPlans.ShapeOf(b);
                    Count(b.Kind, shape.Width, shape.Depth, shape.Floors);
                }
                foreach (var p in chunk.Plans)
                {
                    var plan = p.Plan;
                    string kind = plan.Id.Split('|')[0];
                    Count(kind.EndsWith("_apartments", StringComparison.Ordinal) ? "apartments" : kind, plan.Width, plan.Depth, plan.Floors);
                }
                foreach (var p in chunk.Props.Where(p => Standalone(p.Kind))) Count(p.Kind, p.Size.X, p.Size.Z, 1);
                row.Props += chunk.Props.Count;
                row.Nodes += chunk.Nodes.Count;
                row.Containers += chunk.Containers.Count;
                row.Fixtures += chunk.Fixtures.Count;
                row.Cars += chunk.Vehicles.Count;
                bool water = world.CoarseWaterAt(chunk.MinX + 256, chunk.MinZ + 256, out _);
                if (!water && buildings + chunk.Props.Count + chunk.Nodes.Count + chunk.Fixtures.Count + chunk.Vehicles.Count + chunk.Containers.Count + chunk.Streets.Count == 0) row.EmptyLand++;
                if (!water) row.Land++;
                if (buildings > 0) row.BuiltSectors++;
                if (x % 8 == 4 && z % 8 == 4)
                {
                    var plans = chunk.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)).GroupBy(b => b.Kind)
                        .Select(g => BuildingPlans.PlaceCityBlock(g.First()).Plan).Concat(chunk.Plans.Select(p => p.Plan));
                    foreach (var plan in plans)
                    {
                        var issues = BuildingPlanValidator.Check(plan);
                        row.Plans++;
                        if (issues.Count == 0)
                        {
                            row.ValidPlans++;
                            if (plan.Floors > 1) row.ValidMultistorey++;
                        }
                        else if (row.InvalidExamples.Count < 3) row.InvalidExamples.Add($"{plan.Id} — {issues[0]}");
                        var graph = BuildingPlanValidator.Graph(plan);
                        row.Rooms += graph.Rooms.Count;
                        row.AccessibleRooms += graph.Reachable(graph.Outside).Count - 1;
                        if (plan.Fixtures.Count + plan.Decor.Count > 0) row.Furnished++;
                    }
                }
                int index = ((side - 1 - z) * side + x) * 4;
                pixels[index] = buildings > 0 ? (byte)Math.Min(255, 110 + buildings) : (byte)31;
                pixels[index + 1] = buildings > 0 ? (byte)130 : (byte)Math.Min(175, 48 + chunk.Nodes.Count / 3);
                pixels[index + 2] = water ? (byte)163 : (byte)52;
                pixels[index + 3] = 255;
            }
            Console.Error.WriteLine($"Finished basin row {z + 1}/{side} after {timer.Elapsed.TotalMinutes:F1} min");
        });
        Png.Write(Path.Combine(directory, "population.png"), side, side, pixels);
        using var report = File.CreateText(Path.Combine(directory, "CENSUS.md"));
        report.WriteLine($"# Whole-basin generation census\n\nSeed {seed}, world version 3, parcel revision {revision}. The production chunk source generated all {side * side:N0} sectors offline. Four workers read the same regional plan. Sector contents were counted and discarded. The player continues to stream only its surroundings.");
        report.WriteLine("\n| Building family | Placements |\n|---|---:|");
        var totals = rows.SelectMany(r => r.Buildings).GroupBy(k => k.Key).OrderByDescending(g => g.Sum(k => k.Value));
        foreach (var group in totals) report.WriteLine($"| {group.Key} | {group.Sum(k => k.Value):N0} |");
        var massing = rows.SelectMany(r => r.Massing).GroupBy(k => k.Key).OrderByDescending(g => g.Sum(k => k.Value)).ToArray();
        var common = massing.First();
        report.WriteLine($"\nThe generator placed {totals.Sum(g => g.Sum(k => k.Value)):N0} building placements, including {rows.Sum(r => r.Multistorey):N0} multi-storey placements and {rows.Sum(r => r.Floors):N0} floors. Each placement counts once, including terraces containing several units. Footprint, family and floor count distinguish {massing.Length:N0} combinations. The commonest is {common.Key.Kind}, {common.Key.Width:F1} × {common.Key.Depth:F1} m, {common.Key.Floors} floors, repeated {common.Sum(k => k.Value):N0} times. Colours, names and seeds do not contribute to this measure.");
        report.WriteLine("\n| Suburban footprint (width × depth) | Placements |\n|---|---:|");
        foreach (var group in massing.Where(g => g.Key.Kind == "city_semi"))
            report.WriteLine($"| {group.Key.Width:0.0} × {group.Key.Depth:0.0} m | {group.Sum(k => k.Value):N0} |");
        report.WriteLine($"\nGenerated sectors contain {rows.Sum(r => r.Nodes):N0} harvestable nodes, {rows.Sum(r => r.Cars):N0} vehicle seeds, {rows.Sum(r => r.Containers):N0} container seeds and {rows.Sum(r => r.Fixtures):N0} fixture seeds. City-block interiors materialize on approach and are excluded from those seed counts. {rows.Sum(r => r.EmptyLand):N0} land-centred sectors contained no local props, nodes, fixtures, vehicles, containers or streets. Fixed highways, waterways and terrain are global features excluded from that last count.");
        int land = rows.Sum(r => r.Land), empty = rows.Sum(r => r.EmptyLand);
        int placed = rows.Sum(r => r.Buildings.Values.Sum());
        report.WriteLine($"\n{rows.Sum(r => r.BuiltSectors):N0} sectors contain at least one building. Of {land:N0} land-centred sectors, {100.0 * empty / land:F1}% lack the local contents counted above. The dominant massing accounts for {100.0 * common.Sum(k => k.Value) / placed:F1}% of all placements. This coarse grouping excludes interiors. Run the diversity survey for room graphs and openings.");
        report.WriteLine($"\n## Spatial sample of interiors\n\nWithin each 8 × 8 sector square, the census checks the first city block of every family and every authored plan in the sector at offset (4, 4). Of {rows.Sum(r => r.Plans):N0} actual placed plans, {rows.Sum(r => r.ValidPlans):N0} passed the validator, including {rows.Sum(r => r.ValidMultistorey):N0} multi-storey plans. The room graphs connect {rows.Sum(r => r.AccessibleRooms):N0} of {rows.Sum(r => r.Rooms):N0} rooms to an entrance. {rows.Sum(r => r.Furnished):N0} plans contain fixtures or dressing. This systematic sample complements the named-POI survey.");
        foreach (string issue in rows.SelectMany(r => r.InvalidExamples).Take(12)) report.WriteLine($"\n- {issue}");
        report.WriteLine("\n![Population by 512 m sector](population.png)\n\nNorth is up. Ochre pixels contain buildings, with red intensity increasing with their count. Green increases with harvestable-node density. Blue marks water at the sector centre. The accompanying coverage survey tests routes and a bounded sample of interior room graphs. This census measures generation and repetition; it does not certify navigation or visibility in every placement.");
        return 0;
    }
}
