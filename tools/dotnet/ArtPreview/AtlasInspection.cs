using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using Afterfall.Domain.World;

internal static class AtlasInspection
{
    // Emit the actual placed envelopes and authored rooms for local review. No second layout generator.
    public static int Write(string directory, int seed, int revision)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        var l = WorldGenerator.Generate(seed, 3, revision);
        var areas = l.Pois.Where(p => p.Id.StartsWith("atlas_", StringComparison.Ordinal) ||
            p.Id.StartsWith("centre_", StringComparison.Ordinal)).Select(p =>
        {
            var c = l.EnsureChunk(WorldLayout.ChunkOf(p.Center.X), WorldLayout.ChunkOf(p.Center.Z));
            var roads = c.Streets.Select(r => new
            {
                w = r.Width, type = r.StreetClass, path = r.Points.Select(v => new[] { v.X - c.MinX, c.MinZ + 512 - v.Z })
            });
            var buildings = c.Blocks.Where(b => b.PoiId == p.Id).Select(b =>
            {
                var placed = BuildingPlans.PlaceCityBlock(b);
                var plan = placed.Plan;
                var graph = BuildingPlanValidator.Graph(plan);
                var doors = plan.Fixtures.Where(f => f.Key.EndsWith("door:entrance", StringComparison.Ordinal))
                    .Select(f => placed.ToWorld(f.X, f.Z + 2, 0)).Select(v => new[] { v.X, v.Z });
                return new
                {
                    id = plan.Id, name = plan.Name, kind = plan.Use == Programme.Standard ? b.Kind.Substring(5) : plan.Use.ToString(),
                    source = b.Parcel?.SourceBuildings, block = b.Parcel?.Block, way = b.Parcel?.FrontageWay,
                    x = placed.Origin.X - c.MinX, z = c.MinZ + 512 - placed.Origin.Z, angle = b.Yaw, doors,
                    w = plan.Width, d = plan.Depth, floors = plan.Floors,
                    rooms = plan.Rooms.Select((r, i) => new
                    {
                        f = r.Floor, label = r.Name, profile = r.Household, purpose = r.Function, x = r.X0, y = -r.Z1,
                        w = r.X1 - r.X0, h = r.Z1 - r.Z0, links = graph.Links[i].Select(n => n.To == graph.Outside ? "Street" : graph.Rooms[n.To].Name)
                    }),
                    walls = plan.Walls.Select(r => new
                    {
                        f = r.Floor, x = r.X0, y = -r.Z0, xx = r.X1, yy = -r.Z1, w = r.Thickness,
                        openings = r.Openings.Select(o =>
                        {
                            BuildingPlanValidator.OpeningCentre(r, o, out float x, out float z);
                            return new { x, y = -z, len = o.Width, horizontal = r.AlongX, door = o.Kind == PlanOpeningKind.Door };
                        })
                    }),
                    clearance = plan.Decor.Where(o => o.TryVolume(out _)).Select(o =>
                    {
                        o.TryVolume(out var size);
                        var point = o.UsePoint();
                        return new { f = o.Floor, x = o.X, y = -o.Z, a = o.Yaw, w = size.X, h = size.Z, ux = point.X, uy = -point.Z };
                    }).Concat(plan.Fixtures.Where(o => !o.DefId.StartsWith("door", StringComparison.Ordinal)).Select(o =>
                    {
                        var size = FurnitureBox.Dimensions(o.DefId);
                        int side = (int)Math.Round(o.Yaw / 90) & 3;
                        var point = FurnitureBox.Body(o.X, o.Z, size.Width, size.Depth, side).Approach(side);
                        return new { f = o.Floor, x = o.X, y = -o.Z, a = o.Yaw, w = size.Width, h = size.Depth, ux = point.X, uy = -point.Z };
                    })),
                    objects = plan.Fixtures.Select(o => new { f = o.Floor, x = o.X, y = -o.Z, label = o.DefId, key = o.Key })
                        .Concat(plan.Decor.Select(o => new { f = o.Floor, x = o.X, y = -o.Z, label = o.Kind, key = "" })),
                    stairs = plan.Stairs.Select(t => new { f = t.FromFloor, x = t.X0, w = t.X1 - t.X0, y = -Math.Max(t.ZStart, t.ZEnd), h = Math.Abs(t.ZEnd - t.ZStart) })
                };
            });
            return new { name = p.Name, cx = c.X, cz = c.Z, roads, buildings };
        }).ToArray();
        var index = areas.SelectMany(a => a.buildings.Select(b => new
        {
            b.id, b.name, b.kind, x = b.x + a.cx * 512, y = b.z + (127 - a.cz) * 512
        }));
        File.WriteAllText(Path.Combine(directory, "addresses.json"), JsonSerializer.Serialize(index));
        string html = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Atlas.html"));
        File.WriteAllText(Path.Combine(directory, "atlas.html"), html.Replace("/*ATLAS*/", JsonSerializer.Serialize(new { seed, revision, areas })));
        return 0;
    }
}
