using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public sealed partial class BasinWorld
    {
        // Keep the shared shell geometry and the RNG draw of the older loot programme.
        // Leave the central 1.8 m approach open in shops and the doorway clear in cottages.
        private static IEnumerable<WorldGenerator.ContainerSpec> SmallFittings(string kind, int variant, DeterministicRandom rng)
        {
            var original = WorldGenerator.ContainersFor(kind, rng);
            if (kind == "house")
            {
                yield return new WorldGenerator.ContainerSpec("loot_cabinet", "kitchen", -3.1f, -2.29f, 0);
                yield return new WorldGenerator.ContainerSpec("loot_fridge", "fridge", -2.1f, -2.29f, 0);
                yield return new WorldGenerator.ContainerSpec("loot_sink", "kitchen", -1.25f, -2.29f, 0);
                yield return new WorldGenerator.ContainerSpec("stove", "", -.55f, -2.29f, 0);
                yield return new WorldGenerator.ContainerSpec("loot_wardrobe", "wardrobe", 3.18f, -1.36f, -90);
                if (variant == 1 || variant == 3)
                    yield return new WorldGenerator.ContainerSpec("loot_toolbox", "toolbox", 3.0f, 1.8f, -90);
                yield break;
            }
            foreach (var item in original) yield return item;
            if (kind == "clinic")
            {
                yield return new WorldGenerator.ContainerSpec("loot_sink", "bathroom", .42f, -3.18f, 0);
                // The crate faces left. Keep its use area (x >= 2.56) free of the desk.
                yield return new WorldGenerator.ContainerSpec("loot_desk", "office", 1.69f, -3.15f, 0);
            }
            if (kind == "shop")
            {
                string stock = variant == 0 ? "kitchen" : variant == 1 ? "study" : variant == 2 ? "workshop" : "wardrobe";
                string display = variant == 0 ? "loot_fridge" : variant == 1 ? "loot_bookshelf" :
                    variant == 2 ? "loot_toolbox" : "loot_wardrobe";
                yield return new WorldGenerator.ContainerSpec(display, stock, 3.04f, -2.42f, 0);
                yield return new WorldGenerator.ContainerSpec("loot_crate", stock, -4.04f, -.39f, 90);
            }
        }

        // Keep each original item at its index so its r:c key and loot survive. New fittings
        // have a separate key anchored to the first inventory item in the same building.
        private List<ContainerSeed> RegionalFittings()
        {
            var supplies = new List<ContainerSeed>(_region.Containers);
            foreach (var b in _region.Props)
            {
                if (b.Kind != "house" && b.Kind != "shop" && b.Kind != "clinic") continue;
                int anchor = -1;
                var existing = new Dictionary<string, int>();
                for (int i = 0; i < _region.Containers.Count; i++)
                {
                    var item = _region.Containers[i];
                    if (item.PoiId != b.PoiId) continue;
                    Vec3 p = WorldGenerator.Rotate(item.Position - b.Position, -b.Yaw);
                    if (Math.Abs(p.X) > b.Size.X * .5f || Math.Abs(p.Z) > b.Size.Z * .5f) continue;
                    if (anchor == -1) anchor = i;
                    existing[item.DefId] = i;
                }
                if (anchor == -1) continue;
                var random = DeterministicRandom.Derive(_seed, $"regional-fittings:{anchor}");
                foreach (var spec in SmallFittings(b.Kind, b.Variant, random))
                {
                    // Regional clinics and shops have hand-placed pairs of cabinets and shelves.
                    // Only the cottages need a new service wall to make space for appliances.
                    bool replace = existing.TryGetValue(spec.Def, out int index);
                    if (replace && b.Kind != "house") continue;
                    float x = spec.X, z = spec.Z, yaw = spec.Yaw;
                    if (b.PoiId == "gas" && spec.Def == "loot_counter")
                    {
                        // The original toolbox occupies the right wall.
                        x = -3.6f;
                        z = 1.5f;
                        yaw = 90f;
                    }
                    Vec3 at = b.Position + WorldGenerator.Rotate(new Vec3(x, 0f, z), b.Yaw);
                    var fitted = new ContainerSeed
                    {
                        Key = $"r:c3:{anchor}:{spec.Def}", Position = _region.Ground(at.X, at.Z),
                        Yaw = b.Yaw + yaw, DefId = spec.Def, PoiId = b.PoiId,
                        LootTable = replace ? supplies[index].LootTable : spec.Table
                    };
                    if (replace) supplies[index] = fitted;
                    else supplies.Add(fitted);
                }
            }
            return supplies;
        }

        // Small shops and workshops retain their own legacy loot and persistence model.
        // Take a strict subset of a reserved site, keeping the street edge fixed.
        private void LocalServices(ChunkContent c, ref int index)
        {
            var random = DeterministicRandom.Derive(_seed, $"shops:{c.X}:{c.Z}");
            for (int i = c.Blocks.Count - 1; i >= 0; i--)
            {
                PropPlacement b = c.Blocks[i];
                if (b.Variant >= 16 || b.Kind == "city_church" || b.Kind == "city_terrace" ||
                    random.NextFloat() >= (b.Kind == "city_tower" ? .12f : .07f)) continue;
                string kind = b.Kind == "city_shed" ? (random.NextFloat() < .6f ? "warehouse" : "garage") :
                    b.Kind == "city_semi" && random.NextFloat() < .6f ? "house" :
                    random.NextFloat() < .85f ? "shop" : "clinic";
                Vec3 size = SizeOf(kind);
                var shape = BuildingPlans.ShapeOf(b);
                if (size.X > shape.Width || size.Z > shape.Depth) continue;
                Vec3 at = b.Position + WorldGenerator.Rotate(new Vec3(0, 0, (b.Size.Z - size.Z) * .5f), b.Yaw);
                c.Blocks.RemoveAt(i);
                int variant = random.Range(0, 4);
                c.Props.Add(new PropPlacement
                {
                    Kind = kind, Position = G(at.X, at.Z), Yaw = b.Yaw, Size = size,
                    Variant = variant, PoiId = b.PoiId
                });
                foreach (var spec in SmallFittings(kind, variant, random))
                {
                    Vec3 p = at + WorldGenerator.Rotate(new Vec3(spec.X, 0, spec.Z), b.Yaw);
                    c.Containers.Add(new ContainerSeed
                    {
                        Key = $"c{c.X}_{c.Z}:k{index++}", Position = G(p.X, p.Z), Yaw = b.Yaw + spec.Yaw,
                        DefId = spec.Def, LootTable = spec.Table, PoiId = b.PoiId
                    });
                }
            }
        }

        // Horizontal support of an oriented rectangle. X and Z are unit vectors in the world frame.
        private readonly struct Plot
        {
            internal readonly Vec3 Centre, X, Z;
            internal readonly float HalfX, HalfZ;

            internal Plot(Vec3 centre, Vec3 along, float width, float depth)
            {
                Centre = centre;
                X = along;
                Z = new Vec3(-along.Z, 0, along.X);
                HalfX = width * .5f;
                HalfZ = depth * .5f;
            }

            internal static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Z * b.Z;
            internal float Support(Vec3 axis) => Math.Abs(Dot(axis, X)) * HalfX + Math.Abs(Dot(axis, Z)) * HalfZ;

            private bool Separate(Plot other, Vec3 axis, float gap) =>
                Math.Abs(Dot(Centre - other.Centre, axis)) >= Support(axis) + other.Support(axis) + gap;

            internal bool Clear(Plot other, float gap) =>
                Separate(other, X, gap) || Separate(other, Z, gap) || Separate(other, other.X, gap) || Separate(other, other.Z, gap);
        }

        private readonly struct Setback
        {
            private readonly Vec3 _normal, _at;
            private readonly float _distance;

            internal Setback(Vec3 a, Vec3 b, Vec3 inside, float distance)
            {
                Vec3 axis = new Vec3(a.Z - b.Z, 0, b.X - a.X).Normalized;
                _normal = Plot.Dot(inside - a, axis) > 0 ? axis : axis * -1;
                _at = a;
                _distance = distance;
            }

            internal bool Contains(Plot plot) => Plot.Dot(plot.Centre - _at, _normal) - plot.Support(_normal) >= _distance;
        }

        // Fit only to the inside of both segments of every warped road. Adjacent owners use
        // opposite half-planes at exactly the same junctions. No live chunk lookup is needed.
        private void DivideFrontages(ChunkContent c, int u, int v, Vec3 centre, Vec3 sw, Vec3 se, Vec3 ne, Vec3 nw,
            float density, DeterministicRandom rng, ref int nodeIndex)
        {
            Vec3 south = Solve(u + .5f, v, centre), east = Solve(u + 1, v + .5f, centre);
            Vec3 north = Solve(u + .5f, v + 1, centre), west = Solve(u, v + .5f, centre);
            var limits = new List<Setback>(10);
            var plots = new List<Plot>(20);
            float Verge(int i) => Mod(i, 6) == 0 ? 8.9f : 6f;
            void Edge(Vec3 a, Vec3 b, Vec3 mid, float distance)
            {
                limits.Add(new Setback(a, mid, centre, distance));
                limits.Add(new Setback(mid, b, centre, distance));
            }
            Edge(sw, se, south, Verge(v));
            Edge(se, ne, east, Verge(u + 1));
            Edge(ne, nw, north, Verge(v + 1));
            Edge(nw, sw, west, Verge(u));

            bool Fits(Plot plot)
            {
                foreach (Setback edge in limits)
                    if (!edge.Contains(plot)) return false;
                foreach (Plot prior in plots)
                    if (!plot.Clear(prior, 1.15f)) return false;
                float radius = (float)Math.Sqrt(plot.HalfX * plot.HalfX + plot.HalfZ * plot.HalfZ) + 1f;
                return !NearRoad(plot.Centre.X, plot.Centre.Z, radius) && !OverWater(plot.Centre.X, plot.Centre.Z, radius);
            }

            bool mainU = Mod(u, 6) == 0, mainV = Mod(v, 6) == 0;
            if (density > .18f && density < .6f && (mainU || mainV) && Mod(u * 7 + v * 13, 4) == 1)
            {
                int start = c.Blocks.Count, props = c.Props.Count;
                if (MixedFrontage(c, sw, mainV ? se : nw, mainV ? nw : se, centre, u, v))
                {
                    for (int i = start; i < c.Blocks.Count; i++)
                    {
                        PropPlacement b = c.Blocks[i];
                        var shape = BuildingPlans.ShapeOf(b);
                        var plot = new Plot(BuildingPlans.CityOrigin(b, shape), WorldGenerator.Rotate(new Vec3(1, 0, 0), b.Yaw), shape.Width, shape.Depth);
                        if (!Fits(plot)) break;
                        plots.Add(plot);
                    }
                    if (plots.Count == 3) return;
                    // This was a proposed street, before any persistent fixtures were seeded.
                    c.Blocks.RemoveRange(start, c.Blocks.Count - start);
                    c.Props.RemoveRange(props, c.Props.Count - props);
                    plots.Clear();
                }
            }

            bool dense = density > .6f;
            bool towers = dense && Vec3.DistanceXZ(centre, new Vec3(40000, 0, 30600)) < 2600f;
            bool docks = !towers && centre.X > 48500 && NearRiver(centre.X, centre.Z, 1400);
            bool split = dense && !towers && !docks;
            bool alongV = Mod(u + v, 2) == 0;
            Vec3 m0 = alongV ? south : west, m1 = alongV ? north : east;
            if (split)
            {
                // A passenger station owns the parcel before the secondary lane is proposed.
                foreach (StationSite station in _stations)
                {
                    Vec3 at = station.Centre;
                    if (Math.Abs(at.X - centre.X) > 115 || Math.Abs(at.Z - centre.Z) > 115) continue;
                    if (WorldLayout.DistanceToSegmentXZ(at.X, at.Z, m0, centre, out _) < 21f ||
                        WorldLayout.DistanceToSegmentXZ(at.X, at.Z, centre, m1, out _) < 21f)
                    {
                        split = false;
                        break;
                    }
                }
            }
            if (split)
            {
                var lane = new RoadPath { Width = 7, Paved = true };
                lane.Points.Add(G(m0.X, m0.Z));
                lane.Points.Add(G(centre.X, centre.Z));
                lane.Points.Add(G(m1.X, m1.Z));
                c.Streets.Add(lane);
            }

            int ni = nodeIndex;
            void Develop(Vec3 a, Vec3 b, Vec3 d, Vec3 e, float ab, float bd, float de, float ea)
            {
                Vec3 mid = (a + b + d + e) * .25f;
                if (split)
                {
                    limits.Add(new Setback(m0, centre, mid, 5.1f));
                    limits.Add(new Setback(centre, m1, mid, 5.1f));
                }
                float green = Noise.Fbm(_seed + 520, mid.X * .0011f, mid.Z * .0011f, 3);
                if (green > .42f || Vec3.DistanceXZ(mid, new Vec3(44500, 0, 41000)) < 2200f || (density < .5f && rng.NextFloat() < .04f))
                {
                    var q = new[] { a, b, d, e };
                    int trees = rng.Range(10, 26);
                    for (int i = 0; i < trees; i++)
                    {
                        Vec3 p = Inside(q, rng.Range(.1f, .9f), rng.Range(.1f, .9f));
                        c.Nodes.Add(new NodeSeed
                        {
                            Key = $"c{c.X}_{c.Z}:n{ni++}", DefId = rng.NextFloat() < .55f ? "tree_birch" : "tree_pine",
                            Position = G(p.X, p.Z), Yaw = rng.Range(0f, 360f), Scale = rng.Range(.9f, 1.4f)
                        });
                    }
                    c.Props.Add(new PropPlacement
                    {
                        Kind = "city_park", Position = G(mid.X, mid.Z),
                        Size = new Vec3(Vec3.DistanceXZ(a, b), 0, Vec3.DistanceXZ(a, e)), Yaw = EdgeYaw(a, b)
                    });
                }
                else
                {
                    string kind = towers ? "city_tower" : docks ? "city_shed" : density > .66f ? "city_midrise" :
                        density > .36f ? "city_terrace" : "city_semi";
                    bool church = !towers && !docks && density > .36f && rng.NextFloat() < .055f;
                    // Give frontage priority to the main street or the longer edge. Start each
                    // lot at the previous lot's end. Never place a centre at the corner offset.
                    bool horizontal = ab > 8 || de > 8 || (bd < 8 && ea < 8 && Vec3.DistanceXZ(a, b) >= Vec3.DistanceXZ(b, d));
                    void Row(Vec3 from, Vec3 to, float verge, bool first)
                    {
                        Vec3 axis = (to - from).Normalized;
                        Vec3 inward = new Vec3(-axis.Z, 0, axis.X);
                        if (Plot.Dot(inward, mid - from) < 0) inward *= -1;
                        float yaw = (float)(Math.Atan2(-inward.X, -inward.Z) * 180 / Math.PI);
                        float length = Vec3.DistanceXZ(from, to);
                        float end = length - 6.4f;
                        float cursor = 6.4f;
                        bool retail = verge > 8 && rng.NextFloat() < .65f;
                        if (first && church)
                        {
                            float w = rng.Range(7, 11) * 1.8f, depth = rng.Range(12, 18) * 1.8f;
                            Vec3 p = (from + to) * .5f + inward * (verge + 4f + depth * .5f);
                            var parcel = new Plot(p, axis, w, depth);
                            if (Fits(parcel))
                            {
                                plots.Add(parcel);
                                c.Blocks.Add(new PropPlacement
                                {
                                    Kind = "city_church", Position = G(p.X, p.Z), Yaw = yaw,
                                    Size = new Vec3(w, 13, depth), Variant = rng.Range(0, 8), PoiId = "kesselmouth"
                                });
                                return;
                            }
                        }
                        bool suburban = kind == "city_semi", terrace = kind == "city_terrace";
                        float gap = suburban ? rng.Range(3f, 6f) : towers ? 7f : docks ? 5f : 1.4f;
                        int minBays = suburban ? 6 : towers ? 12 : docks ? 11 : 8;
                        while (cursor + minBays * 1.8f <= end)
                        {
                            int bays = suburban ? rng.Range(6, 13) : terrace ? rng.Range(10, 23) :
                                towers ? rng.Range(14, 22) : docks ? rng.Range(15, 27) : rng.Range(10, 19);
                            int depthBays = suburban ? rng.Range(6, 10) : terrace ? rng.Range(6, 9) :
                                towers ? rng.Range(12, 19) : docks ? rng.Range(10, 16) : rng.Range(7, 11);
                            int capacity = (int)((end - cursor) / 1.8f);
                            bays = Math.Min(bays, capacity);
                            float front = verge + (suburban ? rng.Range(3f, 6f) : towers ? 3f : 1.5f);
                            float used = 0;
                            for (int trial = 0; trial < 3; trial++)
                            {
                                float w = Math.Max(minBays, bays - trial * 2) * 1.8f;
                                float depth = Math.Max(towers ? 10 : docks ? 9 : 6, depthBays - trial) * 1.8f;
                                Vec3 p = from + axis * (cursor + w * .5f) + inward * (front + trial * .65f + depth * .5f);
                                var parcel = new Plot(p, axis, w, depth);
                                if (!Fits(parcel)) continue;
                                int floors = towers ? rng.Range(16, 61) : docks ? 1 : suburban ? 2 :
                                    terrace ? rng.Range(2, 5) : rng.Range(3, 9);
                                float height = docks ? rng.Range(6f, 10f) : floors * BuildingPlans.CityFloorHeight + (suburban || terrace ? .6f : 1f);
                                int variant = rng.Range(0, 8) | (retail && !suburban ? 8 : 0);
                                plots.Add(parcel);
                                c.Blocks.Add(new PropPlacement
                                {
                                    Kind = kind, Position = G(p.X, p.Z), Yaw = yaw,
                                    Size = new Vec3(w, height, depth), Variant = variant, PoiId = "kesselmouth",
                                    // Lanes (5.1 m) are 7 m wide and have no pavement, streets 8 m and main streets 12 m.
                                    Garden = Math.Max(0f, front + trial * .65f - (verge > 8f ? 6f + Pavement : verge > 5.5f ? 4f + Pavement : 3.5f))
                                });
                                used = w + gap;
                                break;
                            }
                            cursor += used > 0 ? used : 3.6f;
                        }
                    }
                    if (horizontal) { Row(a, b, ab, true); Row(d, e, de, false); }
                    Row(b, d, bd, !horizontal);
                    Row(e, a, ea, false);
                    if (!horizontal) { Row(a, b, ab, false); Row(d, e, de, false); }
                    if (rng.NextFloat() < .3f) c.ZombieSpawns.Add(G(mid.X, mid.Z));
                }
                if (split) limits.RemoveRange(limits.Count - 2, 2);
            }
            if (!split) Develop(sw, se, ne, nw, Verge(v), Verge(u + 1), Verge(v + 1), Verge(u));
            else if (alongV)
            {
                Develop(sw, south, north, nw, Verge(v), 5.1f, Verge(v + 1), Verge(u));
                Develop(south, se, ne, north, Verge(v), Verge(u + 1), Verge(v + 1), 5.1f);
            }
            else
            {
                Develop(sw, se, east, west, Verge(v), Verge(u + 1), 5.1f, Verge(u));
                Develop(west, east, ne, nw, 5.1f, Verge(u + 1), Verge(v + 1), Verge(u));
            }
            nodeIndex = ni;
        }
    }
}
