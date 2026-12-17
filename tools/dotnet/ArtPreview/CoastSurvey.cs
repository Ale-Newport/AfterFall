using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Afterfall.Domain.World;
using Afterfall.Services;

internal static class CoastSurvey
{
    internal static int Write(string dir, int seed)
    {
        var world = WorldGenerator.Generate(seed, 3, coast: true);
        var basin = (BasinWorld)world.Chunks;
        var issues = new List<string>();
        var buildings = new List<object>();
        var ids = new HashSet<string>();
        var kinds = new SortedDictionary<string, int>();
        var fittings = new SortedDictionary<string, int>();
        var paths = new List<float[]>();
        var keys = new HashSet<string>();
        int floors = 0, rooms = 0, usable = 0, fixtures = 0, cars = 0, dressing = 0;
        foreach (var r in world.Roads)
        {
            var a = r.Points[0];
            var b = r.Points[1];
            paths.Add(new[] { a.X, a.Z, b.X, b.Z, r.Rail ? -1 : r.Width });
        }
        for (int z = 0; z < world.ChunksAcross; z++)
            for (int x = 0; x < world.ChunksAcross; x++)
            {
                var owner = new ChunkContent(x, z);
                basin.Populate(world, owner);
                cars += owner.Vehicles.Count;
                foreach (var deck in owner.Props.Where(o => o.Kind == "landing"))
                {
                    var p = deck.Position;
                    if (!world.CoarseWaterAt(p.X, p.Z - 16, out _) || world.CoarseWaterAt(p.X, p.Z + 21, out _)) issues.Add("Deck " + p);
                    paths.Add(new[] { p.X, p.Z - 21, p.X, p.Z + 21, 11f });
                }
                foreach (var f in owner.Fixtures)
                    if (!keys.Add(f.Key)) issues.Add(f.Key);
                foreach (var r in owner.Streets)
                    paths.Add(new[] { r.Points[0].X, r.Points[0].Z, r.Points[1].X, r.Points[1].Z, 1.8f });
                foreach (var b in owner.Blocks)
                {
                    var plan = BuildingPlans.PlaceCityBlock(b).Plan;
                    if (!ids.Add(plan.Id)) issues.Add("duplicate " + plan.Id);
                    void Issue(string text) => issues.Add(plan.Id + "\t" + text);
                    foreach (var issue in BuildingPlanValidator.Check(plan)) Issue(issue);
                    foreach (var r in plan.Rooms)
                        if (r.Function.Length > 0)
                            foreach (var issue in RoomInspection.Check(plan, r)) Issue(r.Name + " " + issue);
                    floors += plan.Floors;
                    rooms += plan.Rooms.Count;
                    int n = 0;
                    foreach (var d in plan.Decor)
                    {
                        if (!d.TryVolume(out _)) { dressing++; continue; }
                        if (GameSession.ActionFor(d.Kind) == FittingAction.None) Issue(d.Kind);
                        kinds[d.Kind] = kinds.GetValueOrDefault(d.Kind) + 1;
                        n++;
                    }
                    foreach (var f in plan.Fixtures) fittings[f.DefId] = fittings.GetValueOrDefault(f.DefId) + 1;
                    usable += n;
                    fixtures += plan.Fixtures.Count;
                    var s = BuildingPlans.ShapeOf(b);
                    buildings.Add(new object[] { b.Position.X, b.Position.Z, s.Width, s.Depth, b.Yaw, b.Kind.Substring(5),
                        ((Programme)(b.Variant >> 4)).ToString(), plan.Floors, plan.Rooms.Count, n, plan.Fixtures.Count, plan.Id });
                }
            }
        foreach (var stop in basin.Stops)
            if (!keys.Contains(stop.Key) || world.CoarseWaterAt(stop.Arrival.X, stop.Arrival.Z, out _)) issues.Add(stop.Key);
        var stops = basin.Stops.Select(s => new object[] { s.Mode, s.Name, s.Position.X, s.Position.Z });
        var places = world.Pois.Where(p => p.Kind != "station").Select(p => new object[] { p.Name, p.Center.X, p.Center.Z });
        var field = new byte[1281 * 1281];
        for (int z = 0; z <= 1280; z++)
            for (int x = 0; x <= 1280; x++)
            {
                float h = basin.MapHeight(x * 8, z * 8);
                var b = basin.MapBiome(x * 8, z * 8);
                field[z * 1281 + x] = (byte)(world.CoarseWaterAt(x * 8, z * 8, out _) ? 0 : b.Forest > .5f ? 1 : b.City > 0 ? 2 : 3 + h);
            }
        // Sample production motion once per second for the self-contained viewer.
        // The return leg traverses these positions in the opposite order.
        var traffic = basin.Lines.Select(line =>
        {
            var vehicle = line.CreateVehicle();
            var points = new List<int[]>();
            for (int t = 0; t <= line.HalfPeriod; t++)
            {
                line.Locate(2 * line.HalfPeriod - line.Phase + t, vehicle);
                points.Add(new[] { (int)Math.Round(vehicle.Position.X * 10), (int)Math.Round(vehicle.Position.Z * 10) });
            }
            return new { mode = line.From.Mode, from = line.From.Name, to = line.To.Name, phase = line.Phase, points };
        }).ToList();
        var totals = new { seed, shuttles = traffic.Count, buildings = buildings.Count, floors, rooms, usable, fixtures, dressing, cars, stops = keys.Count, issues = issues.Count, kinds, fittings };
        File.WriteAllText(Path.Combine(dir, "coast.json"), JsonSerializer.Serialize(new { totals, stops, places, buildings, paths, field, traffic }));
        File.WriteAllLines(Path.Combine(dir, "issues.tsv"), issues);
        string counts = JsonSerializer.Serialize(totals, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(dir, "counts.json"), counts);
        Console.WriteLine(counts);
        return issues.Count == 0 ? 0 : 1;
    }
}
