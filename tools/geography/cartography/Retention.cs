using Afterfall.Core;
using Afterfall.Domain.World;
using System.Security.Cryptography;
using System.Text;

// Reproduce the player stops against the descriptor cache without relying on render timing.
internal static class Retention
{
    internal static void Check(WorldLayout world)
    {
        var ids = File.ReadAllLines("extremes.txt");
        var destinations = new[] {
            ids[0], "cb|city_midrise|31488_20179.8|28.8|11.7|21.6|134|3",
            ids[1], "cb|city_midrise|37060_32532.8|28.8|18.9|21.6|16|3"
        };
        var expected = new Dictionary<string, string>();
        var owners = new HashSet<(int X, int Z)>();
        var remote = new Vec3(15.5f * WorldLayout.ChunkSize, 0, 15.5f * WorldLayout.ChunkSize);
        using var report = new StreamWriter("retention.csv");
        report.WriteLine("cycle,live_before,bytes_before,trimmed,live_after,bytes_after,owners_absent");
        for (int pass = 1; pass <= 4; pass++)
        {
            foreach (var id in destinations)
            {
                var target = BuildingPlans.LocateCityBlock(world, id) ?? throw new InvalidDataException(id);
                var point = target.ToWorld(0, 0, 0);
                int cx = WorldLayout.ChunkOf(point.X), cz = WorldLayout.ChunkOf(point.Z);
                int matches = 0;
                for (int x = cx - 1; x <= cx + 1; x++)
                    for (int z = cz - 1; z <= cz + 1; z++)
                        foreach (var b in world.EnsureChunk(x, z).Blocks)
                        {
                            if (!BuildingPlans.IsCityBlock(b.Kind) || BuildingPlans.CityBlockPlanId(b) != id) continue;
                            owners.Add((x, z));
                            matches++;
                            var p = BuildingPlans.PlaceCityBlock(b).Plan;
                            string keys = string.Join("\n", p.Fixtures.Select(f => f.Key));
                            string fingerprint = p.Rooms.Count + "/" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(keys)));
                            if (pass == 1) expected.Add(id, fingerprint);
                            else if (expected[id] != fingerprint) throw new InvalidDataException("Changed furniture or rooms " + id);
                        }
                if (matches != 1) throw new InvalidDataException($"Found {matches} owners for {id}");
            }
            // Load a full square away from the four destinations. Trim only at the end of the
            // batch, using the shipped protection distance and both default soft thresholds.
            for (int x = 8; x <= 22; x++)
                for (int z = 8; z <= 22; z++) world.EnsureChunk(x, z);
            int count = world.GeneratedChunkCount;
            long bytes = world.DescriptorBytes;
            int removed = world.TrimDescriptors(remote, remote);
            int absent = owners.Count(pair => !world.HasChunk(pair.X, pair.Z));
            report.WriteLine($"{pass},{count},{bytes},{removed},{world.GeneratedChunkCount},{world.DescriptorBytes},{absent}");
            if (absent != 4 || owners.Count != 4 || count - removed != world.GeneratedChunkCount ||
                world.GeneratedChunkCount > WorldLayout.DefaultDescriptorLimit || world.DescriptorBytes > WorldLayout.DefaultDescriptorBytes)
                throw new InvalidDataException("Unexpected residency after leaving the four stops");
        }
        foreach (var pair in expected) Console.WriteLine($"{pair.Key} {pair.Value}");
    }
}
