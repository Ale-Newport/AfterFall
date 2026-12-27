using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Afterfall.Core;
using Afterfall.Domain.World;

internal static class StreetSurvey
{
    // Five ordinary 48-second cycles per window. Extend daylight so the
    // opening hour of each visit cannot prevent the pedestrians from walking.
    internal static int Write(string folder, int seed)
    {
        var layout = WorldGenerator.Generate(seed, 3, coast: true, northbridge: true, hillside: true);
        var world = new WorldState(seed, new GameSettings(), new SimulationClock(6000000), new IdAllocator(), layout.Size)
        { Layout = layout, Player = new PlayerState() };
        var traffic = new StreetTraffic(world);
        var sites = new List<Vec3>();
        foreach (var zone in traffic.Districts)
            if (!sites.Exists(p => Vec3.DistanceXZ(p, zone.A) < 186)) sites.Add(zone.A);
        var walking = new HashSet<string>();
        var reds = new HashSet<int>();
        var passed = new HashSet<int>();
        var moving = new HashSet<int>();
        int visits = 0, turns = 0, failed = 0, closePairs = 0, ticks = 0;
        var before = new float[StreetTraffic.Capacity + traffic.LocalCars.Count];
        var distance = new float[before.Length];
        var near = new List<StreetTraffic.Car>();
        foreach (var p in sites)
        {
            world.Player.Position = p + new Vec3(0, 400, 0);
            for (int tick = 0; tick < NorthbridgeJunction.Cycle * 4 * 5; tick++)
            {
                foreach (var car in near) before[car.Slot] = car.Metres;
                world.Clock.Advance(.25);
                traffic.Step(.25);
                ticks++;
                if (tick == 0)
                {
                    near.Clear();
                    near.AddRange(traffic.NearbyCars);
                    near.AddRange(traffic.Cars.Where(c => Vec3.DistanceXZ(c.Vehicle.Position, p) < 500));
                    continue;
                }
                foreach (var zone in traffic.Nearby)
                    if (zone.Walking) walking.Add(zone.Key);
                foreach (var car in near)
                {
                    float last = before[car.Slot], length = car.Route.Length;
                    float advanced = (car.Metres - last + length) % length;
                    distance[car.Slot] += advanced;
                    if (distance[car.Slot] > 6 && car.Slot >= StreetTraffic.Capacity) moving.Add(car.Slot);
                    foreach (var mark in car.Stops)
                    {
                        var zone = traffic.Districts[mark.Head.Group];
                        float gap = (mark.Metres - last + length) % length;
                        var phase = zone.Light(mark.Head, world.Clock.ElapsedSeconds);
                        if (zone.Lit && gap < .2f && car.Speed < .1f && phase == NorthbridgeJunction.Light.Red) reds.Add(mark.Head.Group);
                        if (gap >= advanced || advanced < .001f) continue;
                        // Where no light stands they stop at the line and take turns.
                        if (zone.Lit ? phase != NorthbridgeJunction.Light.Green : gap > .13f) failed++;
                        if (!zone.Lit) turns++;
                        passed.Add(mark.Head.Group);
                        visits++;
                    }
                    if (car.Slot < StreetTraffic.Capacity) continue;
                    foreach (var other in traffic.NearbyCars)
                        if (car.Slot < other.Slot && Vec3.DistanceXZ(car.Vehicle.Position, other.Vehicle.Position) < 2.05f)
                            closePairs++;
                }
            }
        }
        var totals = new
        {
            seed, sites = sites.Count, ticks, groups = traffic.Districts.Count, lit = traffic.Districts.Count(d => d.Lit), walking = walking.Count,
            cars = traffic.LocalCars.Count, moving = moving.Count, visits, turns, passed = passed.Count,
            observedStops = reds.Count, wrongEntries = failed, centresCloserThan205cm = closePairs
        };
        string report = JsonSerializer.Serialize(totals, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(folder, "street-survey.json"), report);
        Console.WriteLine(report);
        bool complete = passed.Count == traffic.Districts.Count && walking.Count == traffic.Districts.Count
            && moving.Count == traffic.LocalCars.Count;
        return complete && failed == 0 && closePairs == 0 ? 0 : 1;
    }
}
