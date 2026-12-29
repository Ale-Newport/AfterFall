using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// What can be gathered by hand along the coast: fallen branches under trees and in gardens, scrap behind sheds and on
    /// verges, burnt-out wrecks and a few fuel pumps. Every find comes from its own random streams and from the survey alone,
    /// so nothing generated before it moves, and its key brings it once to chunks an older save has already visited.
    /// </summary>
    public sealed partial class BasinWorld
    {
        /// <summary>What the keys of the finds start with.</summary>
        public const string FindsPrefix = "finds:";

        /// <summary>Hand-gathered basics always lie this near to where a survivor arrives.</summary>
        public const float StartFindsRadius = 90f;

        private static readonly string[] StartFinds =
        {
            "branch_pile", "rock_small", "plant_fiber", "branch_pile", "scrap_pile", "rock_small", "branch_pile", "plant_fiber", "branch_pile", "scrap_pile"
        };

        private readonly List<NodeSeed> _startFinds = new List<NodeSeed>();
        private readonly List<NodeSeed> _pumps = new List<NodeSeed>();

        /// <summary>The finds placed for the whole coast at once: the basics around the arrival point and the pumps.</summary>
        private void PlanFinds()
        {
            var rng = DeterministicRandom.Derive(_seed, FindsPrefix + "start");
            Vec3 start = _layout.PlayerSpawn;
            int made = 0;
            for (int i = 0; i < 400 && made < StartFinds.Length; i++)
            {
                // A widening spiral, so the first things lie within sight and the rest a short walk away.
                float r = 12f + (StartFindsRadius - 12f) * (made + rng.NextFloat()) / StartFinds.Length;
                Vec3 at = start + WorldGenerator.Rotate(new Vec3(0, 0, r), rng.Range(0, 360f));
                if (!OpenGround(at.X, at.Z, .9f) || _startFinds.Exists(n => Vec3.DistanceXZ(n.Position, at) < 6f)) continue;
                _startFinds.Add(Find(FindsPrefix + "start:" + made, StartFinds[made], at, rng));
                made++;
            }

            // One pair of pumps by a shed in each of three towns, never at the arrival stop itself.
            foreach (string town in new[] { "", "Northbridge", "Kesselmouth" })
            {
                Vec3 centre = start;
                if (town.Length > 0)
                {
                    int place = _coast.Places.FindIndex(p => p.Name == town);
                    if (place < 0) continue;
                    centre = _coast.Places[place].Point;
                }
                PlacePump(town.Length > 0 ? town.ToLowerInvariant() : "arrival", centre, start);
            }
        }

        private void PlacePump(string town, Vec3 centre, Vec3 start)
        {
            var sheds = new List<(float Distance, CoastSurvey.Lot Lot)>();
            foreach (List<CoastSurvey.Lot> lots in _coast.Lots)
                if (lots != null)
                    foreach (CoastSurvey.Lot lot in lots)
                        if (lot.Kind == 3 && Vec3.DistanceXZ(lot.Centre, start) > 80f && !_pumps.Exists(p => Vec3.DistanceXZ(p.Position, lot.Centre) < 200f))
                            sheds.Add((Vec3.DistanceXZ(lot.Centre, centre), lot));
            sheds.Sort((a, b) => a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance)
                : a.Lot.Centre.X != b.Lot.Centre.X ? a.Lot.Centre.X.CompareTo(b.Lot.Centre.X) : a.Lot.Centre.Z.CompareTo(b.Lot.Centre.Z));
            foreach ((float distance, CoastSurvey.Lot lot) in sheds)
            {
                if (distance > 1600f) return;
                foreach (int side in new[] { 1, -1 })
                {
                    Vec3 At(float along) => lot.Centre + WorldGenerator.Rotate(new Vec3(side * (lot.Width / 2 - along), 0, lot.Depth / 2 + 1.7f), lot.Yaw);
                    Vec3 a = At(.8f), b = At(2.6f);
                    if (!OpenGround(a.X, a.Z, .5f) || !OpenGround(b.X, b.Z, .5f)) continue;
                    _pumps.Add(new NodeSeed { Key = $"{FindsPrefix}pump:{town}:0", DefId = "fuel_pump", Position = G(a.X, a.Z), Yaw = lot.Yaw });
                    _pumps.Add(new NodeSeed { Key = $"{FindsPrefix}pump:{town}:1", DefId = "fuel_pump", Position = G(b.X, b.Z), Yaw = lot.Yaw });
                    return;
                }
            }
        }

        private NodeSeed Find(string key, string def, Vec3 at, DeterministicRandom rng) => new NodeSeed
        {
            Key = key, DefId = def, Position = G(at.X, at.Z), Yaw = rng.Range(0, 360f), Scale = def == "wreck_car" ? 1f : rng.Range(.85f, 1.2f)
        };

        /// <summary>Adds a chunk's finds after everything else in it.</summary>
        private void PopulateFinds(ChunkContent c)
        {
            bool Inside(Vec3 p) => WorldLayout.ChunkOf(p.X) == c.X && WorldLayout.ChunkOf(p.Z) == c.Z;
            var made = new List<NodeSeed>();
            var rng = DeterministicRandom.Derive(_seed, $"{FindsPrefix}{c.X}:{c.Z}");
            int index = 0;
            bool Add(string def, Vec3 at, float clearance)
            {
                if (!Inside(at) || !OpenGround(at.X, at.Z, clearance) || Crowded(c, at, def == "wreck_car" ? 6f : 2.2f)) return false;
                if (made.Exists(n => Vec3.DistanceXZ(n.Position, at) < 4f)) return false;
                made.Add(Find($"{FindsPrefix}{c.X}:{c.Z}:{index++}", def, at, rng));
                return true;
            }

            foreach (NodeSeed n in _startFinds)
                if (Inside(n.Position)) made.Add(n);
            foreach (NodeSeed n in _pumps)
                if (Inside(n.Position)) made.Add(n);

            // Woods: branches lie a step or two from a trunk.
            var trees = c.Nodes.FindAll(n => n.DefId.StartsWith("tree_", StringComparison.Ordinal));
            int piles = Math.Min(trees.Count / 3, rng.Range(10, 17));
            for (int i = 0; i < piles; i++)
            {
                NodeSeed tree = trees[(int)((i + rng.NextFloat()) * trees.Count / piles)];
                Add("branch_pile", tree.Position + WorldGenerator.Rotate(new Vec3(0, 0, rng.Range(1.5f, 2.8f)), rng.Range(0, 360f)), 1f);
            }

            // Parks and tree-lined streets.
            foreach ((Vec3 point, float yaw, ChunkContent.Kerb detail) in c.StreetSides)
            {
                if (detail != ChunkContent.Kerb.Tree) continue;
                bool park = !NearRoad(point.X, point.Z, 6f);
                bool fallen = rng.Chance(park ? .36f : .12f);
                float turn = rng.Range(60f, 120f) * (rng.Chance(.5f) ? 1f : -1f);
                if (fallen) Add("branch_pile", point + WorldGenerator.Rotate(new Vec3(0, 0, 1.2f), yaw + turn), .45f);
            }

            // Back gardens, and the yards of sheds and works.
            List<CoastSurvey.Lot> own = _coast.Lots[c.X + 20 * c.Z];
            if (own != null)
                foreach (CoastSurvey.Lot lot in own)
                {
                    float roll = rng.NextFloat(), along = rng.Range(-.36f, .36f), out_ = rng.Range(2f, 3.6f), kind = rng.NextFloat();
                    if (lot.Kind == 3 || lot.Use == (int)Programme.Works)
                    {
                        if (roll < .55f) Add("scrap_pile", lot.Centre + WorldGenerator.Rotate(new Vec3(lot.Width / 2 + out_ - .6f, 0, along * lot.Depth), lot.Yaw), .6f);
                    }
                    else if (lot.Kind <= 1 && roll < .18f)
                        Add(kind < .8f ? "branch_pile" : "scrap_pile", lot.Centre + WorldGenerator.Rotate(new Vec3(along * lot.Width, 0, -(lot.Depth / 2 + out_)), lot.Yaw), .6f);
                }

            // Country verges: a wreck or a heap of scrap where the road leaves the houses behind.
            var roads = new List<Seg>();
            foreach (Seg seg in SegsInChunk(c))
            {
                Vec3 mid = Vec3.Lerp(seg.A, seg.B, .5f);
                if (seg.Paved && !seg.Rail && seg.Half >= 2f && seg.Half <= 5f && Vec3.DistanceXZ(seg.A, seg.B) >= 12f && Inside(mid) && !(HasNorthbridge && InCity(mid))) roads.Add(seg);
            }
            int wrecks = 0, scrap = 0;
            for (int i = 0; i < roads.Count && (wrecks < 3 || scrap < 3); i++)
            {
                // Drawn without repeats, so the finds spread over the chunk's roads.
                int pick = rng.Range(i, roads.Count);
                Seg seg = roads[pick];
                roads[pick] = roads[i];
                float t = rng.Range(.25f, .75f), side = rng.Chance(.5f) ? 1f : -1f, roll = rng.NextFloat(), askew = rng.Range(-24f, 24f);
                bool wreck = roll < .5f;
                if (roll > .8f || (wreck ? wrecks : scrap) >= 3) continue;
                float yaw = (float)(Math.Atan2(seg.B.X - seg.A.X, seg.B.Z - seg.A.Z) * 180 / Math.PI);
                float off = seg.Half + (wreck ? 2.6f : 1.7f);
                Vec3 at = Vec3.Lerp(seg.A, seg.B, t) + WorldGenerator.Rotate(new Vec3(side * off, 0, 0), yaw);
                if (Vec3.DistanceXZ(at, _layout.PlayerSpawn) < 22f || StreetTraffic.Reserved(at)) continue;
                if (!Add(wreck ? "wreck_car" : "scrap_pile", at, wreck ? 1.6f : 1.2f)) continue;
                made[made.Count - 1].Yaw = yaw + askew;
                if (wreck) wrecks++;
                else scrap++;
            }
            c.Nodes.AddRange(made);
        }

        /// <summary>
        /// Branches and stones may lie on paving, but nothing grows out of it: a plant among the first finds that came to stand on
        /// a street's paving stands on the nearest green instead. Last of all in a chunk and without a draw, so everything else
        /// stays where it was.
        /// </summary>
        private void PlantsOffThePaving(ChunkContent c)
        {
            for (int k = 0; k < c.Nodes.Count; k++)
            {
                NodeSeed n = c.Nodes[k];
                if (n.DefId != "plant_fiber" || !n.Key.StartsWith(FindsPrefix, StringComparison.Ordinal) || !NearPaving(n.Position.X, n.Position.Z, .6f)) continue;
                for (int i = 1; i <= 160; i++)
                {
                    // Outwards in a spiral, a step at a time.
                    double turn = i * 2.39996, r = 1.3 * Math.Sqrt(i);
                    float x = n.Position.X + (float)(Math.Sin(turn) * r), z = n.Position.Z + (float)(Math.Cos(turn) * r);
                    if (WorldLayout.ChunkOf(x) != c.X || WorldLayout.ChunkOf(z) != c.Z || NearPaving(x, z, .6f)) continue;
                    if (!OpenGround(x, z, .9f) || Crowded(c, new Vec3(x, 0, z), 2.2f)) continue;
                    c.Nodes[k] = new NodeSeed { Key = n.Key, DefId = n.DefId, Position = G(x, z), Yaw = n.Yaw, Scale = n.Scale };
                    break;
                }
            }
        }

        /// <summary>On the carriageway of a paved street or on the paving behind its kerbs, or within a margin of either.</summary>
        private bool NearPaving(float x, float z, float margin)
        {
            long k = ((long)(int)Math.Floor(x / SegCell) << 32) ^ (uint)(int)Math.Floor(z / SegCell);
            if (!_segIndex.TryGetValue(k, out List<int> list)) return false;
            foreach (int id in list)
            {
                Seg s = _segs[id];
                if (s.Paved && !s.Rail && WorldLayout.DistanceToSegmentXZ(x, z, s.A, s.B, out _) < s.Half + (s.Kerbed ? StreetSegment.WidestPavement : 0f) + margin) return true;
            }
            return false;
        }

        /// <summary>Something of the chunk already stands within <paramref name="room"/> of a point.</summary>
        private static bool Crowded(ChunkContent c, Vec3 p, float room)
        {
            foreach ((Vec3 point, float _, ChunkContent.Kerb detail) in c.StreetSides)
                if (Vec3.DistanceXZ(point, p) < (detail == ChunkContent.Kerb.Tree ? 1f : room)) return true;
            return c.Vehicles.Exists(v => Vec3.DistanceXZ(v.Position, p) < room + 2f) ||
                   c.Fixtures.Exists(f => Vec3.DistanceXZ(f.Position, p) < room + .6f) ||
                   c.Survivors.Exists(s => Vec3.DistanceXZ(s.Position, p) < room) ||
                   c.Nodes.Exists(n => Vec3.DistanceXZ(n.Position, p) < 1.2f);
        }

        /// <summary>
        /// Dry, fairly level ground clear of roads, buildings, their front paths and the transit stops. Reads the survey
        /// only, so the answer is the same whichever chunk asks.
        /// </summary>
        private bool OpenGround(float x, float z, float clearance)
        {
            Vec3 p = G(x, z);
            if (x < 8 || z < 8 || x > _layout.Size - 8 || z > _layout.Size - 8) return false;
            if (p.Y < Sea + 1 || _layout.CoarseWaterAt(x, z, out _) || NearRoad(x, z, clearance)) return false;
            if (Math.Abs(CoarseHeight(x + 1.5f, z) - CoarseHeight(x - 1.5f, z)) > .9f || Math.Abs(CoarseHeight(x, z + 1.5f) - CoarseHeight(x, z - 1.5f)) > .9f) return false;
            foreach (TransitStop s in _stops)
                if (Vec3.DistanceXZ(s.Position, p) < 9f || WorldLayout.DistanceToSegmentXZ(x, z, s.Position, s.Approach, out _) < 2.5f + clearance) return false;
            int cx = WorldLayout.ChunkOf(x), cz = WorldLayout.ChunkOf(z);
            for (int j = Math.Max(0, cz - 1); j <= Math.Min(19, cz + 1); j++)
                for (int i = Math.Max(0, cx - 1); i <= Math.Min(19, cx + 1); i++)
                {
                    List<CoastSurvey.Lot> lots = _coast.Lots[i + 20 * j];
                    if (lots == null) continue;
                    foreach (CoastSurvey.Lot lot in lots)
                    {
                        float reach = lot.Width + lot.Depth + 40f;
                        if (Math.Abs(lot.Centre.X - x) > reach || Math.Abs(lot.Centre.Z - z) > reach) continue;
                        Vec3 local = WorldGenerator.Rotate(new Vec3(x - lot.Centre.X, 0, z - lot.Centre.Z), -lot.Yaw);
                        if (Math.Abs(local.X) < lot.Width / 2 + clearance + .3f && Math.Abs(local.Z) < lot.Depth / 2 + clearance + .3f) return false;
                        Vec3 front = lot.Centre + WorldGenerator.Rotate(new Vec3(0, 0, lot.Depth / 2), lot.Yaw);
                        if (WorldLayout.DistanceToSegmentXZ(x, z, front, lot.Road, out _) < 1f + clearance) return false;
                    }
                }
            return true;
        }
    }
}
