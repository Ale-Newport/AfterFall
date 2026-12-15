using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Afterfall.Domain.World;

internal static class BasinSurvey
{
    // One coarse sample per chunk, plus detailed generation of the chunk containing each named POI.
    // No state or entity IDs from a live game are loaded or changed.
    public static int Write(string directory, int seed, int revision)
    {
        var layout = WorldGenerator.Generate(seed, 3, revision);
        var basin = (BasinWorld)layout.Chunks;
        using var report = File.CreateText(Path.Combine(directory, "COVERAGE.md"));
        report.WriteLine($"# Kessel Basin coverage, seed {seed}");
        report.WriteLine($"\nWorld version 3, parcel revision {revision}, spans 65,536 m on each side, or 4,294.97 km² across 16,384 chunks. Each coarse land class below uses the strongest biome weight at a chunk centre, with priority for water and the legacy region. Weights below 0.35 count as open land. Area estimates have 512 m spatial resolution.");
        var cells = new SortedDictionary<string, int>();
        for (int z = 0; z < 128; z++)
            for (int x = 0; x < 128; x++)
            {
                float wx = (x + 0.5f) * WorldLayout.ChunkSize, wz = (z + 0.5f) * WorldLayout.ChunkSize;
                var b = basin.Biome(wx, wz);
                var dominant = new[] { ("Mountains", b.Mountain), ("Snow", b.Snow), ("Moor", b.Moor), ("Badlands", b.Badlands),
                    ("Marsh", b.Marsh), ("Beach", b.Beach), ("Urban influence", b.City), ("Farms", b.Farm), ("Forest", b.Forest), ("Lake district", b.Lakes) };
                string kind = "Open land";
                float weight = 0.35f;
                foreach (var field in dominant)
                    if (field.Item2 > weight) { kind = field.Item1; weight = field.Item2; }
                if (wx < BasinWorld.BlockSize && wz < BasinWorld.BlockSize) kind = "Greater Millbrook";
                if (layout.CoarseWaterAt(wx, wz, out _)) kind = "Water";
                cells[kind] = cells.GetValueOrDefault(kind) + 1;
            }
        report.WriteLine("\n| Dominant class | Centre samples | Approx. km² |\n|---|---:|---:|");
        foreach (var c in cells) report.WriteLine($"| {c.Key} | {c.Value} | {c.Value * 0.262144:F1} |");

        var network = RoadNetwork.Build(layout.Roads);
        report.WriteLine($"\nThe fixed road graph has {network.NodeCount} nodes and {network.EdgeCount} edges before local street streaming. Routes below start at the player spawn. Off-road distance includes endpoint connectors. A routed path still needs road-surface and bridge collision testing in the player.");
        report.WriteLine("\n| POI type | Count |\n|---|---:|");
        foreach (var g in layout.Pois.GroupBy(p => p.Kind).OrderBy(g => g.Key)) report.WriteLine($"| {g.Key} | {g.Count()} |");
        report.WriteLine("\n| Settlement | Route km | Off-road km | Direct fallback |\n|---|---:|---:|---|");
        foreach (var poi in layout.Pois.Where(p => new[] { "town", "village", "city", "hamlet", "outpost" }.Contains(p.Kind)))
        {
            var r = network.Route(layout.PlayerSpawn, poi.Center);
            report.WriteLine($"| {poi.Name} | {r.Length / 1000:F2} | {r.OffRoad / 1000:F2} | {r.Direct} |");
        }

        var chunks = layout.Pois.GroupBy(p => ((int)(p.Center.X / WorldLayout.ChunkSize), (int)(p.Center.Z / WorldLayout.ChunkSize)));
        var shapes = new SortedDictionary<string, int>();
        var structures = new HashSet<(string, float, float, int)>();
        int checkedPlans = 0, valid = 0, multi = 0, connectedRooms = 0, rooms = 0, furnished = 0, blocks = 0;
        var examples = new List<string>();
        report.WriteLine("\n## Detailed POI chunks\n\nEach distinct POI-centre chunk is generated once. Props include infrastructure and scenery. Every city block contributes to the structural counts. To bound validation cost, the first block of each archetype per chunk and every authored plan in the chunk receive room-graph and fixture checks.");
        report.WriteLine("\n| Chunk | POIs | Props | City buildings | Authored plans | Seeded containers |\n|---|---|---:|---:|---:|---:|");
        foreach (var group in chunks)
        {
            var c = new ChunkContent(group.Key.Item1, group.Key.Item2);
            basin.Populate(layout, c);
            var city = c.Blocks.Where(p => BuildingPlans.IsCityBlock(p.Kind)).ToArray();
            foreach (var prop in city)
            {
                var shape = BuildingPlans.ShapeOf(prop);
                shapes[prop.Kind] = shapes.GetValueOrDefault(prop.Kind) + 1;
                structures.Add((prop.Kind, shape.Width, shape.Depth, shape.Floors));
            }
            blocks += city.Length;
            foreach (var plan in city.GroupBy(p => p.Kind).Select(g => BuildingPlans.PlaceCityBlock(g.First()).Plan).Concat(c.Plans.Select(p => p.Plan)))
            {
                checkedPlans++;
                var issues = BuildingPlanValidator.Check(plan);
                if (issues.Count == 0) { valid++; if (plan.Floors > 1) multi++; }
                else if (examples.Count < 12) examples.Add(plan.Id + " — " + issues[0]);
                var graph = BuildingPlanValidator.Graph(plan);
                rooms += graph.Rooms.Count;
                connectedRooms += graph.Reachable(graph.Outside).Count - 1;
                if (plan.Fixtures.Count + plan.Decor.Count > 0) furnished++;
            }
            report.WriteLine($"| {c.X}, {c.Z} | {string.Join(", ", group.Select(p => p.Name))} | {c.Props.Count} | {city.Length} | {c.Plans.Count} | {c.Containers.Count} |");
        }
        report.WriteLine($"\nThe sampled chunks contain {blocks} city-block buildings across {shapes.Count} structural families and {structures.Count} distinct family/footprint/floor-count combinations. Colour is excluded. This metric counts repeated massing and cannot establish visual variety on its own.");
        foreach (var shape in shapes) report.WriteLine($"\n- {shape.Key} — {shape.Value} buildings");
        report.WriteLine($"\nOf {checkedPlans} inspected plans, {valid} passed all domain checks, including {multi} multi-storey plans. {connectedRooms} of {rooms} rooms connect to the outside in the plan graph. {furnished} inspected plans include fixtures or decoration. Physics, dynamic locks, NavMesh clearance, and chunks outside these POIs require independent checks.");
        foreach (string example in examples) report.WriteLine("\n- " + example);
        return 0;
    }
}
