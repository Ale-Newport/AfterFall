using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using Afterfall.Domain.World;

internal static class PlanCost
{
    // Compare a single pass through distinct, placed plans in fresh processes. Keep I/O and hashing
    // out of the measured region. The digest includes ordered fixtures, loot, locks and key assignment.
    internal static int Write(string directory)
    {
        var ids = File.ReadLines(Path.Combine(directory, "signatures.tsv")).Skip(1)
            .Select(line => line.Split('\t')).Where(r => r[0].StartsWith("cb|city_tower|", StringComparison.Ordinal))
            .OrderByDescending(r => int.Parse(r[5])).ThenBy(r => r[0], StringComparer.Ordinal).Take(25)
            .Select(r => r[0]).ToArray();
        if (ids.Length < 2) throw new InvalidDataException("Run diversity on a seed containing towers first.");
        var options = new JsonSerializerOptions { IncludeFields = true };
        BuildingPlans.Get(ids[0]);
        var times = new double[ids.Length - 1];
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long allocated = 0;
        int rooms = 0, fixtures = 0;
        for (int i = 1; i < ids.Length; i++)
        {
            long bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            var p = BuildingPlans.Get(ids[i]);
            times[i - 1] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            allocated += GC.GetAllocatedBytesForCurrentThread() - bytes;
            rooms += p.Rooms.Count;
            fixtures += p.Fixtures.Count;
            hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(new { p.Id, p.Rooms, p.Fixtures, p.Decor }, options));
        }
        Array.Sort(times);
        Console.WriteLine($"{times.Length} towers, {rooms} rooms, {fixtures} fixtures, {allocated} managed bytes, " +
            $"median {times[(times.Length - 1) / 2]:F2} ms, p95 {times[(int)Math.Ceiling(times.Length * .95) - 1]:F2} ms");
        Console.WriteLine(Convert.ToHexString(hash.GetHashAndReset()));
        return 0;
    }
}
