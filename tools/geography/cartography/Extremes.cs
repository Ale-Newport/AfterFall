using Afterfall.Domain.World;

// Coordinates on disk are in metres, north at the top. The storage row gives the owner Z.
// The same centre bin can receive buildings from two different owner sectors.
internal static class Extremes
{
    internal static void Write(WorldLayout world)
    {
        var counts = new int[128, 128];
        var candidates = new HashSet<(int X, int Z)>();
        int total = 0, towers = 0, nonTowerCap = 0;
        // The diversity sample supplies a verified lower bound. Check it again before publishing.
        const int threshold = 1100;
        // A residential strip can contribute three rooms per 6.65 m unit on either side,
        // with a hall, a corridor and a conservative allowance for partially filled ends.
        static int Bound(int floors, float width, float depth) =>
            floors * (6 + 2 * (int)Math.Ceiling(Math.Max(width, depth) / 2.1f));
        for (int row = 0; row < 128; row++)
        {
            using var r = new BinaryReader(File.OpenRead($"houses{row:D3}"));
            while (r.BaseStream.Position < r.BaseStream.Length)
            {
                int x = WorldLayout.ChunkOf(r.ReadSingle()), z = WorldLayout.ChunkOf(65536 - r.ReadSingle());
                float width = r.ReadSingle(), depth = r.ReadSingle();
                r.ReadSingle(); // yaw
                int kind = r.ReadInt32(), floors = r.ReadInt32();
                if (kind >= 17) continue;
                total++;
                counts[x, z]++;
                int cap = Bound(floors, width, depth);
                if (kind != 11)
                {
                    if (kind >= 7 && kind <= 12) nonTowerCap = Math.Max(nonTowerCap, cap);
                    continue;
                }
                towers++;
                if (cap < threshold) continue;
                for (int i = Math.Max(0, x - 1); i <= Math.Min(127, x + 1); i++) candidates.Add((i, row));
            }
        }
        using var manifest = System.Text.Json.JsonDocument.Parse(File.ReadAllText("export.json"));
        if (total != manifest.RootElement.GetProperty("buildings").GetInt32() || towers == 0 || nonTowerCap >= threshold)
            throw new InvalidDataException($"Census mismatch {total} {towers} {nonTowerCap}.");
        int dx = 0, dz = 0;
        for (int z = 0; z < 128; z++)
            for (int x = 0; x < 128; x++)
                if (counts[x, z] > counts[dx, dz]) (dx, dz) = (x, z);
        var dense = new ChunkContent(dx, dz);
        world.Chunks.Populate(world, dense);
        var target = dense.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind))
            .OrderBy(b => Math.Abs(b.Position.X - dx * 512 - 256) + Math.Abs(b.Position.Z - dz * 512 - 256)).First();
        Console.WriteLine($"Most placements per 512 m square {dx},{dz} = {counts[dx, dz]}. {BuildingPlans.CityBlockPlanId(target)}");
        var results = new System.Collections.Concurrent.ConcurrentBag<(int Rooms, string Id)>();
        Parallel.ForEach(candidates, new ParallelOptions { MaxDegreeOfParallelism = 2 }, sector =>
        {
            var c = new ChunkContent(sector.X, sector.Z);
            world.Chunks.Populate(world, c);
            foreach (var b in c.Blocks.Where(b => b.Kind == "city_tower"))
            {
                var shape = BuildingPlans.ShapeOf(b);
                if (Bound(shape.Floors, shape.Width, shape.Depth) < threshold) continue;
                var plan = BuildingPlans.PlaceCityBlock(b).Plan;
                results.Add((plan.Rooms.Count, plan.Id));
            }
        });
        var largest = results.OrderByDescending(p => p.Rooms).ThenBy(p => p.Id, StringComparer.Ordinal).First();
        if (largest.Rooms < threshold) throw new InvalidDataException("Missing sampled tower.");
        Console.WriteLine($"Inspected {results.Count} tower plans in {candidates.Count} sectors. Largest {largest.Rooms} rooms. {largest.Id}");
        File.WriteAllLines("extremes.txt", new[] { largest.Id, BuildingPlans.CityBlockPlanId(target) });
    }
}
