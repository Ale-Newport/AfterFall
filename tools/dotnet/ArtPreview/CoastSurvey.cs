using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Text.Json;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Services;

internal static class CoastSurvey
{
    // Record each district in a normal simulation window, without a Unity scene.
    // The survey camera stays above the road and never obstructs traffic.
    private static object RecordTowns(WorldLayout world, int seed, StreetTraffic reference, int hz)
    {
        if (reference.Districts.Count == 0) return null;
        var areas = new List<object>();
        var vehicles = new List<object>();
        var seen = new HashSet<string>();
        const int seconds = NorthbridgeJunction.Cycle * 4;
        int n = seconds * hz + 1;
        var points = reference.Districts.Select(d => d.A).Concat(reference.LocalCars.Select(c => c.Vehicle.Position));
        // Sample all actors in one cell from the same clock, including the
        // neighbouring streets in the streaming margin.
        (int, int) Cell(Vec3 p) => ((int)(p.X / 320), (int)(p.Z / 320));
        foreach (var cell in points.Select(Cell).Distinct())
        {
            var settings = new GameSettings();
            var state = new WorldState(seed, settings, new SimulationClock(2880), new IdAllocator(), world.Size)
            {
                Layout = world,
                Player = new PlayerState { Position = new Vec3(cell.Item1 * 320 + 160, 400, cell.Item2 * 320 + 160) }
            };
            var system = new StreetTraffic(state);
            var zones = system.Districts.Where(d => Cell(d.A) == cell).Select(d => (d, samples: new byte[n])).ToArray();
            var cars = system.LocalCars.Where(c => Cell(c.Vehicle.Position) == cell)
                .Select(c => (c, start: c.Vehicle.Position, samples: new byte[n * 5])).ToArray();
            for (int i = 0; i < n; i++)
            {
                if (i > 0) { state.Clock.Advance(1d / hz); system.Step(1d / hz); }
                foreach (var (zone, samples) in zones) samples[i] = (byte)Math.Round(zone.Progress * 255);
                foreach (var (car, start, samples) in cars)
                {
                    var v = car.Vehicle;
                    short x = checked((short)Math.Round((v.Position.X - start.X) * 10));
                    short z = checked((short)Math.Round((v.Position.Z - start.Z) * 10));
                    int at = i * 5;
                    samples[at] = (byte)x;
                    samples[at + 1] = (byte)(x >> 8);
                    samples[at + 2] = (byte)z;
                    samples[at + 3] = (byte)(z >> 8);
                    samples[at + 4] = (byte)Math.Round((v.Yaw + 180) * 255 / 360);
                }
            }
            foreach (var (zone, samples) in zones)
            {
                if (!seen.Add(zone.Key)) throw new InvalidDataException(zone.Key);
                areas.Add(new
                {
                    a = new[] { zone.A.X, zone.A.Z, zone.B.X, zone.B.Z },
                    nodes = zone.Nodes.Select(p => new[] { p.X, p.Z }),
                    phase = zone.Offset,
                    heads = zone.Approaches.Select(h => new[] { h.Pole.X, h.Pole.Z, h.Phase, h.Bar.X, h.Bar.Z, h.Width }),
                    samples
                });
            }
            foreach (var (car, start, samples) in cars)
            {
                if (!seen.Add(car.Vehicle.SeedKey)) throw new InvalidDataException(car.Vehicle.SeedKey);
                vehicles.Add(new { x = start.X, z = start.Z, model = car.Vehicle.DefId, paint = car.Vehicle.Paint, samples });
            }
        }
        return new { areas, vehicles };
    }

    // One packet per plot lets the offline viewer open a floor without decoding
    // tens of thousands of other rooms. Local horizontal coordinates are centimetres.
    private static string FloorPacket(BuildingPlan p)
    {
        int Cm(float n) => (int)Math.Round(n * 100);
        var groups = Enumerable.Range(0, p.Floors).Select(f => new List<object[]>()).ToArray();
        foreach (var r in p.Rooms)
            groups[r.Floor].Add(new object[] { "r", Cm(r.X0), Cm(r.Z0), Cm(r.X1), Cm(r.Z1),
                r.Function == "" || r.Function == "suite" ? r.Name.Split('·').Last().Trim() : r.Function, r.Finish });
        foreach (var s in p.Stairs)
            groups[s.FromFloor].Add(new object[] { "s", Cm(s.X0), Cm(s.ZStart), Cm(s.X1), Cm(s.ZEnd) });
        foreach (var h in p.Holes)
            groups[h.Floor].Add(new object[] { "h", Cm(h.X0), Cm(h.Z0), Cm(h.X1), Cm(h.Z1) });
        foreach (var w in p.Walls)
        {
            groups[w.Floor].Add(new object[] { "w", Cm(w.X0), Cm(w.Z0), Cm(w.X1), Cm(w.Z1), Cm(w.Thickness) });
            foreach (var o in w.Openings)
            {
                BuildingPlanValidator.OpeningCentre(w, o, out float x, out float z);
                float dx = w.AlongX ? o.Width / 2 : 0, dz = w.AlongX ? 0 : o.Width / 2;
                groups[w.Floor].Add(new object[] { o.Kind == PlanOpeningKind.Window ? "g" : "d",
                    Cm(x - dx), Cm(z - dz), Cm(x + dx), Cm(z + dz), Cm(w.Thickness) });
            }
        }
        void Fitting(int floor, string id, float x, float z, float yaw)
        {
            var (width, depth) = FurnitureBox.Dimensions(id);
            groups[floor].Add(new object[] { "f", Cm(x), Cm(z), Cm(width), Cm(depth), id, (int)Math.Round(yaw) });
        }
        foreach (var f in p.Fixtures)
            if (!f.DefId.StartsWith("door", StringComparison.Ordinal)) Fitting(f.Floor, f.DefId, f.X, f.Z, f.Yaw);
        foreach (var d in p.Decor)
            if (d.TryVolume(out _)) Fitting(d.Floor, d.Kind, d.X, d.Z, d.Yaw);
        using var bytes = new MemoryStream();
        using (var zip = new GZipStream(bytes, CompressionLevel.Fastest, true))
            JsonSerializer.Serialize(zip, new { name = p.Name, levels = groups });
        return Convert.ToBase64String(bytes.ToArray());
    }

    internal static int Write(string dir, int seed, bool northbridge = false, bool hillside = false, bool furnished = false)
    {
        var world = WorldGenerator.Generate(seed, 3, coast: true, northbridge: northbridge, hillside: hillside, furnished: furnished);
        var basin = (BasinWorld)world.Chunks;
        var issues = new List<string>();
        var buildings = new List<object>();
        var plans = new List<string>();
        var ids = new HashSet<string>();
        var kinds = new SortedDictionary<string, int>();
        var fittings = new SortedDictionary<string, int>();
        var paths = new List<float[]>();
        var streets = new List<object[]>();
        var neighbours = new List<object[]>();
        var bays = new List<object[]>();
        var walks = new List<object[]>();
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
                foreach (var v in owner.Vehicles)
                    bays.Add(new object[] { v.Position.X, v.Position.Z, v.Yaw, v.Key });
                if (hillside)
                {
                    foreach (var side in owner.StreetSides) streets.Add(new object[] { side.Point.X, side.Point.Z, side.Detail.ToString() });
                    foreach (var survivor in owner.Survivors)
                    {
                        var p = survivor.Position;
                        neighbours.Add(new object[] { p.X, p.Z, survivor.Key });
                        if (BasinWorld.WalkEnd(survivor.Key, out var end))
                            walks.Add(new object[] { p.X, p.Z, end.X, end.Z });
                    }
                }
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
                    if (northbridge) plans.Add(FloorPacket(plan));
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
        // Export the same traffic simulation used by the game. Keep the shared curves for geometry checks.
        var settings = new GameSettings();
        var state = new WorldState(seed, settings, new SimulationClock(settings.DayLengthMinutes * 60.0),
            new IdAllocator(), world.Size)
        { Layout = world };
        state.Player = new PlayerState { Position = new Vec3(1465, 0, 7069) };
        var fleet = new StreetTraffic(state);
        var commuters = fleet.Cars;
        var local = commuters.GroupBy(car => car.Route).Select(group =>
        {
            var period = group.Key.Period;
            int n = (int)Math.Ceiling(period * 4);
            var samples = Enumerable.Range(0, n).Select(i =>
            {
                var p = group.Key.Sample(i * period / n, out _, out _);
                return new[] { (int)Math.Round(p.X * 10), (int)Math.Round(p.Z * 10) };
            });
            return new { period, points = samples, cars = group.Select(c => new object[] { c.Phase, c.Vehicle.DefId, c.Vehicle.Paint }) };
        });
        var crossings = new List<float[]>();
        var clocks = new List<int[]>();
        var frames = new List<int[]>();
        const int hz = 4;
        if (commuters.Count > 0)
        {
            for (int arm = 0; arm < 4; arm++)
            {
                var pole = NorthbridgeJunction.Point(arm, 10, -6.62f);
                var a = NorthbridgeJunction.Pavement(arm, false);
                var b = NorthbridgeJunction.Pavement(arm, true);
                crossings.Add(new[] { pole.X, pole.Z, a.X, a.Z, b.X, b.Z });
            }
            for (int t = 0; t <= NorthbridgeJunction.Cycle * 4 * hz; t++)
            {
                double now = state.Clock.ElapsedSeconds;
                clocks.Add(new[] { (int)NorthbridgeJunction.Signal(0, now), (int)NorthbridgeJunction.Signal(1, now),
                    NorthbridgeJunction.Walk(now) ? 1 : NorthbridgeJunction.Clearing(now) ? 2 : 0 });
                var sample = new int[commuters.Count * 3];
                foreach (var car in commuters)
                {
                    int i = car.Slot * 3;
                    var vehicle = car.Vehicle;
                    sample[i] = (int)Math.Round(vehicle.Position.X * 100);
                    sample[i + 1] = (int)Math.Round(vehicle.Position.Z * 100);
                    sample[i + 2] = (int)Math.Round(vehicle.Yaw);
                }
                frames.Add(sample);
                state.Clock.Advance(1d / hz);
                fleet.Step(1d / hz);
            }
        }
        var playback = new { hz, crossings, clocks, frames, cycle = NorthbridgeJunction.Cycle };
        var districts = RecordTowns(world, seed, fleet, hz);
        var junctions = fleet.Districts.Sum(d => d.Nodes.Length) + (hillside ? 1 : 0);
        var totals = new { seed, junctions, commuters = commuters.Count + fleet.LocalCars.Count, walkers = walks.Count + crossings.Count + fleet.Districts.Count, shuttles = traffic.Count, buildings = buildings.Count, floors, rooms, usable, fixtures, dressing, cars, stops = basin.Stops.Count, issues = issues.Count, kinds, fittings };
        File.WriteAllText(Path.Combine(dir, "coast.json"), JsonSerializer.Serialize(new { totals, stops, places, buildings, paths, field, traffic, plans, streets, neighbours, local, walks, bays, playback, districts }));
        File.WriteAllLines(Path.Combine(dir, "issues.tsv"), issues);
        string counts = JsonSerializer.Serialize(totals, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(dir, "counts.json"), counts);
        Console.WriteLine(counts);
        return issues.Count == 0 ? 0 : 1;
    }
}
