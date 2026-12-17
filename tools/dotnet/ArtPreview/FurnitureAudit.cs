using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Afterfall.Domain.World;

internal static class FurnitureAudit
{
    // Shells and authored plans have no city room programme. Inspect them separately.
    internal static int OtherBuildings(string directory, int seed, int revision, bool regionOnly)
    {
        var world = WorldGenerator.Generate(seed, 3, revision);
        var results = new ConcurrentBag<string>();
        var issues = new ConcurrentBag<string>();
        var bathrooms = new ConcurrentDictionary<string, byte>();
        var regional = new ConcurrentBag<ContainerSeed>();
        var shells = new ConcurrentBag<PropPlacement>();
        int side = regionOnly ? WorldLayout.ChunkOf(BasinWorld.BlockSize) : world.ChunksAcross;
        int completed = 0;
        Parallel.For(0, side, new ParallelOptions { MaxDegreeOfParallelism = 4 }, z =>
        {
            for (int x = 0; x < side; x++)
            {
                var owner = new ChunkContent(x, z);
                world.Chunks.Populate(world, owner);
                foreach (var placed in owner.Plans)
                {
                    var problems = BuildingPlanValidator.Check(placed.Plan);
                    foreach (string issue in problems) issues.Add($"{placed.Plan.Id}\t{issue}");
                    results.Add("Regional plans");
                }
                // Greater Millbrook assigns seeds and props to owners by their individual centres.
                foreach (var seedItem in owner.Containers)
                    if (seedItem.Key.StartsWith("r:c", StringComparison.Ordinal)) regional.Add(seedItem);
                foreach (var b in owner.Props.Where(b => BasinCensus.Standalone(b.Kind)))
                {
                    if (revision >= 3 && b.Kind == "house")
                    {
                        string key = CottageBathroom.Key(b);
                        if (!bathrooms.TryAdd(key, 0)) issues.Add($"{key}\tduplicate cottage key");
                        InspectBath(b, owner, key, issues);
                    }
                    if (b.Position.X < BasinWorld.BlockSize && b.Position.Z < BasinWorld.BlockSize)
                        shells.Add(b);
                    else
                        InspectShell(b, owner.Containers, results, issues);
                }
            }
            int done = Interlocked.Increment(ref completed);
            if (done % 8 == 0)
                Console.Error.WriteLine($"{done}/{side} rows, {issues.Count} issues so far");
        });
        var original = regional.ToArray();
        foreach (var b in shells) InspectShell(b, original, results, issues);
        var lines = results.GroupBy(s => s).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Key}\t{g.Count()}").ToArray();
        File.WriteAllLines(Path.Combine(directory, "other-buildings.tsv"), lines);
        File.WriteAllLines(Path.Combine(directory, "other-issues.tsv"), issues.OrderBy(s => s, StringComparer.Ordinal));
        Console.WriteLine($"Seed {seed}, revision {revision}, {results.Count} buildings, {issues.Count} issues");
        Console.WriteLine($"Cottages checked for bathroom fittings: {bathrooms.Count}");
        foreach (string line in lines) Console.WriteLine(line);
        return issues.IsEmpty ? 0 : 1;
    }

    private static void InspectBath(PropPlacement b, ChunkContent owner, string key, ConcurrentBag<string> issues)
    {
        if (b.InteriorRevision != 3 || b.Size.X != 8 || b.Size.Z != 6)
            issues.Add($"{key}\tunexpected cottage shell");
        Check("door", "door_interior", CottageBathroom.WallX, CottageBathroom.DoorZ);
        Check("basin", "loot_sink", CottageBathroom.SinkX, CottageBathroom.SinkZ);
        void Check(string slot, string id, float x, float z)
        {
            int count = 0;
            string identity = key + ":" + slot;
            foreach (var seed in owner.Fixtures)
            {
                if (seed.Key != identity) continue;
                count++;
                var local = WorldGenerator.Rotate(seed.Position - b.Position, -b.Yaw);
                if (seed.DefId != id || seed.Yaw != b.Yaw + 90 || seed.PoiId != b.PoiId ||
                    (slot == "basin" && seed.LootTable != "bathroom") ||
                    Math.Abs(local.X - x) > .01f || Math.Abs(local.Z - z) > .01f)
                    issues.Add($"{identity}\tincorrect bathroom fixture");
            }
            if (count != 1) issues.Add($"{identity}\tfound {count} fixtures");
        }
    }

    private static void InspectShell(PropPlacement b, IEnumerable<ContainerSeed> candidates,
        ConcurrentBag<string> results, ConcurrentBag<string> issues)
    {
        string address = FormattableString.Invariant($"{b.Kind} at {b.Position.X:F2},{b.Position.Z:F2}");
        var ids = new HashSet<string>();
        var fitted = new List<(string Id, FurnitureBox Body, FurnitureBox Use)>();
        foreach (var seed in candidates)
        {
            var local = WorldGenerator.Rotate(seed.Position - b.Position, -b.Yaw);
            if (Math.Abs(local.X) > b.Size.X * .5f || Math.Abs(local.Z) > b.Size.Z * .5f) continue;
            string id = seed.DefId;
            ids.Add(id);
            int side = (int)Math.Round((seed.Yaw - b.Yaw) / 90) & 3;
            var (w, d) = FurnitureBox.Dimensions(id);
            var body = FurnitureBox.Body(local.X, local.Z, w, d, side);
            var use = body.Approach(side);
            // A centimetre of tolerance covers float projection at 65 km.
            if (Math.Abs(body.X) + body.HalfX > b.Size.X * .5f + .01f ||
                Math.Abs(body.Z) + body.HalfZ > b.Size.Z * .5f + .01f)
                issues.Add($"{address}\t{id} outside envelope");
            foreach (var previous in fitted)
            {
                if (body.Hits(previous.Body, -.01f)) issues.Add($"{address}\t{id} overlaps {previous.Id}");
                if (body.Hits(previous.Use, -.01f) || previous.Body.Hits(use, -.01f))
                    issues.Add($"{address}\t{id} and {previous.Id} obstruct use");
            }
            fitted.Add((id, body, use));
        }
        if (fitted.Count == 0) issues.Add($"{address}\tno inventory seed");
        if (b.Kind == "house" && b.InteriorRevision == 3)
        {
            // These bodies use the collider footprints of the single shared cottage kit.
            // Protect the full swing towards the lounge, including 5 degrees past square.
            var swing = new FurnitureBox(CottageBathroom.WallX + .8f, CottageBathroom.DoorZ + .07f, 1.6f, 1.74f);
            var threshold = new FurnitureBox(CottageBathroom.WallX, CottageBathroom.DoorZ, 1.65f, .8f);
            var (width, depth) = FurnitureBox.Dimensions("loot_sink");
            Check("basin", FurnitureBox.Body(CottageBathroom.SinkX, CottageBathroom.SinkZ, width, depth, 1), 1);
            Check("toilet", new FurnitureBox(CottageBathroom.ToiletX, CottageBathroom.ToiletZ, .66f, .44f), 1);
            Check("shower", new FurnitureBox(CottageBathroom.ShowerX, CottageBathroom.ShowerZ, CottageBathroom.Tray, CottageBathroom.Tray), 1);
            Check("settee", new FurnitureBox(-.74f, 2.32f, 1.72f, .79f), 2);
            foreach (var item in fitted)
                if (item.Body.Hits(swing) || item.Body.Hits(threshold))
                    issues.Add($"{address}\t{item.Id} obstructs bathroom swing or threshold");

            void Check(string id, FurnitureBox body, int side)
            {
                var use = body.Approach(side);
                foreach (var previous in fitted)
                    if (body.Hits(previous.Body, -.01f) || body.Hits(previous.Use, -.01f) || previous.Body.Hits(use, -.01f))
                        issues.Add($"{address}\t{id} conflicts with {previous.Id}");
                fitted.Add((id, body, use));
            }
        }
        string scope = "Shell";
        if (b.Kind == "house")
            scope = ids.IsSupersetOf(new[] { "loot_fridge", "loot_sink", "loot_cabinet", "stove", "loot_wardrobe" })
                ? "Fitted" : "Earlier kit";
        if (b.Kind == "shop")
            scope = ids.IsSupersetOf(new[] { "loot_shelf", "loot_counter", "loot_crate" }) ? "Fitted" : "Earlier kit";
        if (b.Kind == "clinic")
            scope = ids.IsSupersetOf(new[] { "loot_medcab", "loot_desk", "loot_sink" }) ? "Fitted" : "Earlier kit";
        results.Add($"{scope} {b.Kind}");
    }

    internal static int Write(string directory, int seed, int revision, string scope)
    {
        if (scope != "centres" && scope != "sample" && scope != "full")
        {
            Console.Error.WriteLine("Furniture scope must be centres, sample or full.");
            return 2;
        }
        var layout = WorldGenerator.Generate(seed, 3, revision);
        var counts = new ConcurrentDictionary<string, int>();
        var errors = new ConcurrentBag<string>();
        var sites = layout.Pois.Where(p => p.Id.StartsWith("centre_", StringComparison.Ordinal) || p.Id.StartsWith("atlas_", StringComparison.Ordinal))
            .Select(p => (X: WorldLayout.ChunkOf(p.Center.X), Z: WorldLayout.ChunkOf(p.Center.Z))).ToHashSet();
        int start = scope == "full" ? 0 : 1;
        int step = scope == "full" ? 1 : 6;
        if (scope != "centres")
            for (int z = start; z < layout.ChunksAcross; z += step)
                for (int x = start; x < layout.ChunksAcross; x += step) sites.Add((x, z));
        int completed = 0;
        var clock = System.Diagnostics.Stopwatch.StartNew();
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
                else
                {
                    Count("Without fitted rooms " + b.Kind);
                    errors.Add($"{plan.Id}\t-\t-\t-\t-\tno fitted room");
                }
            }
            int done = Interlocked.Increment(ref completed);
            if (scope == "full" && done % 512 == 0)
                Console.Error.WriteLine($"{done}/{sites.Count} sectors, {errors.Count} issues, {clock.Elapsed.TotalSeconds:F1} s");
        });
        Console.WriteLine($"Seed {seed}, revision {revision}, scope {scope}, {completed} sectors, {errors.Count} issues");
        File.WriteAllLines(Path.Combine(directory, "furniture-errors.tsv"), errors.OrderBy(s => s, StringComparer.Ordinal));
        var lines = counts.OrderBy(e => e.Key, StringComparer.Ordinal).Select(e => e.Key + "\t" + e.Value).ToList();
        File.WriteAllLines(Path.Combine(directory, "furniture.tsv"), lines);
        foreach (string line in lines) Console.WriteLine(line);
        return errors.IsEmpty ? 0 : 1;
    }
}
