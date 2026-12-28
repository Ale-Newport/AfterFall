using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Vehicles;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Which vehicles stand where. The old draw still says where an ordinary one stands, how it is painted and what state it is
    /// in; its kind follows from what is round it once the chunk is finished, out of a stream of its own, and only a kind that
    /// has room there is taken. Stations, hospitals, workshops, stores and farms have vehicles of their own beside them.
    /// </summary>
    public sealed partial class BasinWorld
    {
        /// <summary>What the keys of the vehicles that belong to a building or a station start with.</summary>
        public const string ServicePrefix = "vehicle:service:";

        /// <summary>The prop that is the asphalt under a waiting taxi. The ground is painted there; nothing stands on it.</summary>
        public const string RankKind = "taxi_rank";

        private void MixVehicles(ChunkContent c)
        {
            foreach (VehicleSeed v in c.Vehicles)
            {
                if (!v.Common) continue;
                var rng = DeterministicRandom.Derive(_seed, "fleet:" + v.Key);
                FleetQuarter quarter = QuarterAt(v.Position);
                for (int i = 0; i < 4; i++)
                {
                    string kind = FleetRules.Parked(quarter, rng.NextFloat());
                    if (kind != v.DefId && !HasRoom(c, v, kind)) continue;
                    Become(v, kind, rng);
                    break;
                }
                v.LootTable = FleetRules.Load(v.DefId, quarter, rng.NextFloat());
            }
        }

        /// <summary>Makes a seed another kind: the tank keeps its share, and what a quad bike has no place for goes.</summary>
        private static void Become(VehicleSeed v, string kind, DeterministicRandom rng)
        {
            float lockRoll = rng.NextFloat();
            string was = v.DefId;
            if (kind != was)
            {
                v.LockId = v.LockId.Replace(FleetRules.Word(was), FleetRules.Word(kind));
                v.Fuel = Math.Min(1f, v.Fuel / FleetRules.Tank(was)) * FleetRules.Tank(kind);
                v.DefId = kind;
                v.Drawn = was;
            }
            if (kind == FleetRules.Quad) v.Locked = v.KeyInGlovebox = false;
            // A quad bike was never locked, and a van full of tools is shut up more often than a car.
            else if (!v.Locked && lockRoll < (was == FleetRules.Quad ? 0.45f : kind == FleetRules.Van ? 0.35f : 0f))
            {
                v.Locked = true;
                v.KeyInIgnition = v.KeyInGlovebox = false;
            }
        }

        // ------------------------------------------------------------------ places

        /// <summary>What a place is like. Reads the survey and the plans only, so every chunk gives the same answer.</summary>
        public FleetQuarter QuarterAt(Vec3 p)
        {
            if (IsCoast) return CoastQuarter(p);
            foreach (Village v in _villages)
                if (Vec3.DistanceXZ(v.Center, p) < v.Radius + 40f) return FleetQuarter.Town;
            float density = CityDensity(p.X, p.Z);
            if (density < 0.08f) return FleetQuarter.Country;
            if (p.X > 48500f && NearRiver(p.X, p.Z, 1400f)) return FleetQuarter.Works;
            return density > 0.6f && Vec3.DistanceXZ(p, new Vec3(40000, 0, 30600)) < 2600f ? FleetQuarter.Centre : FleetQuarter.Homes;
        }

        private FleetQuarter CoastQuarter(Vec3 p)
        {
            foreach (TransitStop s in _stops)
                if (Vec3.DistanceXZ(s.Position, p) < 70f) return FleetQuarter.Station;
            int homes = 0, busy = 0, works = 0;
            foreach (CoastSurvey.Lot lot in LotsNear(p, 70f))
                if (lot.Kind == 3 || lot.Use == (int)Programme.Works) works++;
                else if (lot.Kind == 5 || lot.Kind == 2 && lot.Use != (int)Programme.Flats) busy++;
                else homes++;
            // A shed with hardly a building round it is a barn in the fields, not a workshop.
            if (works > 0 && works * 6 >= homes + busy && LotsWithin(p, 150f) > 4) return FleetQuarter.Works;
            if (busy >= 2 && busy * 2 >= homes) return FleetQuarter.Centre;
            if (homes + busy < 3) return FleetQuarter.Country;
            return HasNorthbridge && InCity(p) ? FleetQuarter.Homes : FleetQuarter.Town;
        }

        /// <summary>The surveyed buildings with their middle within a radius, whichever chunk they are in.</summary>
        private IEnumerable<CoastSurvey.Lot> LotsNear(Vec3 p, float radius)
        {
            for (int j = Math.Max(0, WorldLayout.ChunkOf(p.Z - radius)); j <= Math.Min(19, WorldLayout.ChunkOf(p.Z + radius)); j++)
                for (int i = Math.Max(0, WorldLayout.ChunkOf(p.X - radius)); i <= Math.Min(19, WorldLayout.ChunkOf(p.X + radius)); i++)
                {
                    List<CoastSurvey.Lot> lots = _coast.Lots[i + 20 * j];
                    if (lots == null) continue;
                    foreach (CoastSurvey.Lot lot in lots)
                        if (Vec3.DistanceXZ(lot.Centre, p) < radius) yield return lot;
                }
        }

        private int LotsWithin(Vec3 p, float radius)
        {
            int n = 0;
            foreach (CoastSurvey.Lot _ in LotsNear(p, radius)) n++;
            return n;
        }

        // ------------------------------------------------------------------ room

        /// <summary>Whether a kind fits where a seed stands: clear of walls, trees, lamps, paths to doors and other vehicles.</summary>
        private bool HasRoom(ChunkContent c, VehicleSeed v, string kind)
        {
            // A neighbour's things are unknown at the edge of a chunk: nothing longer than what stood there already.
            float edge = Math.Min(Math.Min(v.Position.X - c.MinX, c.MinX + WorldLayout.ChunkSize - v.Position.X), Math.Min(v.Position.Z - c.MinZ, c.MinZ + WorldLayout.ChunkSize - v.Position.Z));
            if (edge < FleetRules.LongestHalf + 1f && FleetRules.HalfLength(kind) > FleetRules.HalfLength(v.DefId)) return false;
            return Clear(c, v, v.Position, v.Yaw, FleetRules.HalfWidth(kind), FleetRules.HalfLength(kind));
        }

        private bool Clear(ChunkContent c, VehicleSeed self, Vec3 at, float yaw, float wide, float half)
        {
            const float gap = 0.35f;
            float reach = half + 1f;
            bool Hits(Vec3 p, float radius)
            {
                if (Math.Abs(p.X - at.X) > reach + radius || Math.Abs(p.Z - at.Z) > reach + radius) return false;
                Vec3 local = WorldGenerator.Rotate(p - at, -yaw);
                float x = Math.Max(0f, Math.Abs(local.X) - wide), z = Math.Max(0f, Math.Abs(local.Z) - half);
                return x * x + z * z < radius * radius;
            }
            bool HitsBox(PropPlacement b) => FleetRules.Touch(at, yaw, wide + gap, half + gap, b.Position, b.Yaw, b.Size.X * 0.5f, b.Size.Z * 0.5f);

            foreach (PropPlacement b in c.Blocks)
                if (HitsBox(b) || BeforeADoor(b, at, yaw, wide, half)) return false;
            foreach (PropPlacement b in c.Props)
                if (b.Kind != "rail" && b.Size.Y > 0.5f && HitsBox(b)) return false;
            foreach ((Vec3 point, float _, ChunkContent.Kerb detail) in c.StreetSides)
                if (Hits(point, detail >= ChunkContent.Kerb.Books ? 1.8f : 0.55f)) return false;
            foreach ((Vec3 point, float _) in c.TownLamps)
                if (Hits(point, 0.45f)) return false;
            foreach (NodeSeed n in c.Nodes)
                if (n.DefId != "plant_fiber" && Hits(n.Position, n.DefId == "wreck_car" ? 2.6f : 0.6f)) return false;
            foreach (FixtureSeed f in c.Fixtures)
                if (Hits(f.Position, 0.8f)) return false;
            foreach (VehicleSeed o in c.Vehicles)
                if (o != self && FleetRules.Touch(at, yaw, wide + gap, half + 0.7f, o.Position, o.Yaw, FleetRules.HalfWidth(o.DefId), FleetRules.HalfLength(o.DefId))) return false;
            // The way from a door to the street stays open to walk.
            foreach (RoadPath path in c.Streets)
            {
                if (!path.FootOnly) continue;
                for (int i = 1; i < path.Points.Count; i++)
                    if (Crosses(at, yaw, wide, half + 0.9f, path.Points[i - 1], path.Points[i])) return false;
            }
            if (!IsCoast) return true;
            foreach (CoastSurvey.Lot lot in LotsNear(at, 60f))
            {
                if (FleetRules.Touch(at, yaw, wide + gap, half + gap, lot.Centre, lot.Yaw, lot.Width * 0.5f, lot.Depth * 0.5f)) return false;
                Vec3 door = lot.Centre + WorldGenerator.Rotate(new Vec3(0, 0, lot.Depth * 0.5f), lot.Yaw);
                if (Crosses(at, yaw, wide, half + 0.9f, door, lot.Road)) return false;
            }
            return true;
        }

        /// <summary>Whether a box stands in the way of somebody who comes out of one of a building's own doors, wherever its front has them.</summary>
        private static bool BeforeADoor(PropPlacement b, Vec3 at, float yaw, float wide, float half)
        {
            const float way = 5f;
            if (!BuildingPlans.IsCityBlock(b.Kind) || Vec3.DistanceXZ(b.Position, at) > (b.Size.X + b.Size.Z) * 0.5f + way + half) return false;
            foreach (float door in BuildingPlans.FrontOf(b).Doors)
            {
                Vec3 step = b.Position + WorldGenerator.Rotate(new Vec3(door, 0, b.Size.Z * 0.5f), b.Yaw), out5 = b.Position + WorldGenerator.Rotate(new Vec3(door, 0, b.Size.Z * 0.5f + way), b.Yaw);
                if (Crosses(at, yaw, wide + 0.3f, half + 0.3f, step, out5)) return true;
            }
            return false;
        }

        /// <summary>Whether a line on the ground runs through a box.</summary>
        private static bool Crosses(Vec3 at, float yaw, float wide, float half, Vec3 a, Vec3 b)
        {
            if (WorldLayout.DistanceToSegmentXZ(at.X, at.Z, a, b, out _) > wide + half) return false;
            Vec3 middle = Vec3.Lerp(a, b, 0.5f);
            float length = Vec3.DistanceXZ(a, b), way = (float)(Math.Atan2(b.X - a.X, b.Z - a.Z) * 180 / Math.PI);
            return FleetRules.Touch(at, yaw, wide, half, middle, way, 0.3f, length * 0.5f);
        }

        // ------------------------------------------------------------------ those that belong somewhere

        /// <summary>The vehicles of police stations, hospitals, stations, workshops, stores, barracks and farms, after everything else in the chunk.</summary>
        private void PlaceServices(ChunkContent c)
        {
            List<CoastSurvey.Lot> own = _coast.Lots[c.X + 20 * c.Z];
            if (own != null)
                foreach (CoastSurvey.Lot lot in own)
                {
                    string site = $"{(int)lot.Centre.X}:{(int)lot.Centre.Z}";
                    var rng = DeterministicRandom.Derive(_seed, ServicePrefix + site);
                    foreach (string kind in KindsAt(lot, rng.NextFloat(), rng.NextFloat())) Beside(c, lot, site, kind, rng);
                }
            foreach (TransitStop s in _stops)
            {
                if (WorldLayout.ChunkOf(s.Position.X) != c.X || WorldLayout.ChunkOf(s.Position.Z) != c.Z) continue;
                var rng = DeterministicRandom.Derive(_seed, ServicePrefix + s.Key);
                // At railway stations and airfields, and where a bus or a ferry comes into a town of some size.
                int cabs = s.Mode == "Rail" || s.Mode == "Air" ? 2 : LotsWithin(s.Position, 130f) >= 12 ? 1 : 0;
                if (cabs > 0) Rank(c, s, cabs, rng);
            }
        }

        private string[] KindsAt(CoastSurvey.Lot lot, float roll, float pick)
        {
            switch ((Programme)lot.Use)
            {
                case Programme.PoliceStation: return new[] { FleetRules.Police, FleetRules.Police, FleetRules.Police };
                case Programme.Hospital: return new[] { FleetRules.Ambulance, FleetRules.Ambulance };
                case Programme.Clinic: return roll < 0.6f ? new[] { FleetRules.Ambulance } : Array.Empty<string>();
                case Programme.Works: return new[] { FleetRules.Van, pick < 0.5f ? FleetRules.Pickup : FleetRules.Van };
                case Programme.Barracks: return new[] { FleetRules.Suv };
                case Programme.Terminal:
                case Programme.Hotel: return new[] { FleetRules.Taxi };
                case Programme.MarketHall: return new[] { FleetRules.Van };
                case Programme.Store: return roll < 0.14f ? new[] { FleetRules.Van } : Array.Empty<string>();
            }
            if (lot.Kind != 3) return Array.Empty<string>();
            // A shed among others is a workshop, one in the fields a barn.
            if (QuarterAt(lot.Centre) != FleetQuarter.Country) return roll < 0.2f ? new[] { pick < 0.7f ? FleetRules.Van : FleetRules.Pickup } : Array.Empty<string>();
            return roll < 0.45f ? new[] { pick < 0.5f ? FleetRules.Pickup : pick < 0.85f ? FleetRules.Suv : FleetRules.Quad } : Array.Empty<string>();
        }

        /// <summary>Stands a vehicle on a building's own ground: along its front, or beside it.</summary>
        private void Beside(ChunkContent c, CoastSurvey.Lot lot, string site, string kind, DeterministicRandom rng)
        {
            float wide = FleetRules.HalfWidth(kind), half = FleetRules.HalfLength(kind), w = lot.Width * 0.5f, d = lot.Depth * 0.5f;
            int side = rng.Chance(0.5f) ? 1 : -1;
            var places = new List<(float X, float Z, float Turn)>();
            foreach (int s in new[] { side, -side })
            {
                // Along the front, from the corner inwards.
                for (float x = w - half; x > half + 1.4f; x -= half + 1f) places.Add((s * x, d + 0.75f + wide, 90f * s));
                // Beside the house, nose or tail to the street.
                for (float z = d - half; z > -d; z -= half * 2f + 1.2f) places.Add((s * (w + 0.75f + wide), z, 0f));
            }
            foreach ((float x, float z, float turn) in places)
            {
                Vec3 at = lot.Centre + WorldGenerator.Rotate(new Vec3(x, 0, z), lot.Yaw);
                if (Stand(c, at, lot.Yaw + turn + (rng.Chance(0.5f) ? 180f : 0f), kind, site, rng)) return;
            }
        }

        /// <summary>Stands taxis at the roadside near a stop, off the carriageway: one behind the other, as they wait for a fare.</summary>
        private void Rank(ChunkContent c, TransitStop stop, int cabs, DeterministicRandom rng)
        {
            float wide = FleetRules.HalfWidth(FleetRules.Taxi);
            int nearest = -1;
            float best = float.MaxValue;
            for (int i = 0; i < _segs.Count; i++)
            {
                if (_segs[i].Rail) continue;
                float d = WorldLayout.DistanceToSegmentXZ(stop.Approach.X, stop.Approach.Z, _segs[i].A, _segs[i].B, out _);
                if (d >= best) continue;
                best = d;
                nearest = i;
            }
            if (nearest < 0) return;
            Seg seg = _segs[nearest];
            float yaw = (float)(Math.Atan2(seg.B.X - seg.A.X, seg.B.Z - seg.A.Z) * 180 / Math.PI);
            // Never in a street corner, where the lights and the people waiting at them are.
            Vec3 ahead = (seg.B - seg.A).Normalized;
            var across = new List<Seg>();
            foreach (Seg o in _segs)
            {
                Vec3 other = (o.B - o.A).Normalized;
                if (!o.Rail && Math.Abs(ahead.X * other.Z - ahead.Z * other.X) > 0.4f && WorldLayout.DistanceToSegmentXZ(stop.Approach.X, stop.Approach.Z, o.A, o.B, out _) < 60f) across.Add(o);
            }
            bool Corner(Vec3 p)
            {
                if (HasNorthbridge && Vec3.DistanceXZ(p, NorthbridgeJunction.Centre) < 38f) return true;
                foreach (Seg o in across)
                    if (WorldLayout.DistanceToSegmentXZ(p.X, p.Z, o.A, o.B, out _) < o.Half + FleetRules.HalfLength(FleetRules.Taxi) + 6f) return true;
                return false;
            }
            Vec3 local = WorldGenerator.Rotate(stop.Position - stop.Approach, -yaw);
            int side = local.X < 0f ? -1 : 1;
            bool Cab(int s, float aside, float along)
            {
                Vec3 at = stop.Approach + WorldGenerator.Rotate(new Vec3(s * (seg.Half + aside + wide), 0, along), yaw);
                // The road may end or bend away before the place is reached: what lies there is a lawn.
                if (Corner(at) || !Roadside(at, out float edge) || !Stand(c, at, yaw + (s > 0 ? 0f : 180f), FleetRules.Taxi, $"{stop.Mode}:{stop.Name}", rng)) return false;
                // Asphalt under it, from the road, or the back of its pavement, to its far side. Two behind one another share theirs.
                float near = edge + 0.3f, far = wide + 0.35f;
                if (near + far < 0.5f) return true;
                Vec3 middle = at + WorldGenerator.Rotate(new Vec3(s * (far - near) * 0.5f, 0, 0), yaw);
                c.Props.Add(new PropPlacement { Kind = RankKind, Position = G(middle.X, middle.Z), Yaw = yaw, Size = new Vec3(near + far, 0f, 6f), PoiId = stop.Key });
                return true;
            }
            // Further than 22 m from a bus stop it would stand in front of somebody's house, not at the stop.
            int tries = stop.Mode == "Bus" ? 6 : 14;
            // A street of this width has a pavement: behind it if there is room, so that people need not walk round the taxi.
            foreach (float aside in seg.Paved && seg.Half >= 2.5f ? new[] { 2.8f, 0.6f } : new[] { 0.6f })
                foreach (int s in new[] { side, -side })
                    for (int i = 0; i < tries; i++)
                    {
                        float away = i % 2 == 0 ? 1f : -1f, along = away * (10f + i / 2 * 6f);
                        if (!Cab(s, aside, along)) continue;
                        if (--cabs == 0) return;
                        // The next one behind it, or in front of it if there is no room.
                        foreach (float next in new[] { 6f, 12f, -6f })
                            if (Cab(s, aside, along + away * next) && --cabs == 0) return;
                    }
        }

        /// <summary>Whether a taxi may wait here: close enough to a road to have come from it. How far its middle is from the road's edge, or from the back of its pavement.</summary>
        private bool Roadside(Vec3 p, out float edge)
        {
            const float most = 7.1f;
            edge = float.MaxValue;
            if (!(Lookup(_segIndex, SegCell, p.X, p.Z) is List<int> near)) return false;
            foreach (int id in near)
            {
                Seg o = _segs[id];
                if (o.Rail) continue;
                float d = WorldLayout.DistanceToSegmentXZ(p.X, p.Z, o.A, o.B, out _) - o.Half;
                if (d < most) edge = Math.Min(edge, d - new StreetSegment(_coastRoads[id], o.A, o.B).Pavement);
            }
            return edge < most;
        }

        private bool Stand(ChunkContent c, Vec3 at, float yaw, string kind, string site, DeterministicRandom rng)
        {
            float wide = FleetRules.HalfWidth(kind), half = FleetRules.HalfLength(kind);
            if (at.X < c.MinX + half + 1f || at.X > c.MinX + WorldLayout.ChunkSize - half - 1f || at.Z < c.MinZ + half + 1f || at.Z > c.MinZ + WorldLayout.ChunkSize - half - 1f) return false;
            for (int i = 0; i < 9; i++)
            {
                Vec3 p = at + WorldGenerator.Rotate(new Vec3((i % 3 - 1) * wide, 0, (i / 3 - 1) * half), yaw);
                if (NearRoad(p.X, p.Z, 0.3f) || _layout.CoarseWaterAt(p.X, p.Z, out _) || CoarseHeight(p.X, p.Z) < Sea + 1f) return false;
            }
            Vec3 front = at + WorldGenerator.Rotate(new Vec3(0, 0, half), yaw), back = at - WorldGenerator.Rotate(new Vec3(0, 0, half), yaw);
            if (Math.Abs(CoarseHeight(front.X, front.Z) - CoarseHeight(back.X, back.Z)) > half * 0.3f) return false;
            if (Vec3.DistanceXZ(at, _layout.PlayerSpawn) < 9f || StreetTraffic.Reserved(at)) return false;
            foreach (TransitStop s in _stops)
                // Not where passengers arrive either: what is made late is not made beside them (VehicleLoot.SpotIsFree).
                if (Vec3.DistanceXZ(s.Position, at) < 6f || Vec3.DistanceXZ(s.Arrival, at) < half + FleetRules.ClearOfSurvivor + 1f || Crosses(at, yaw, wide + 1f, half + 1f, s.Position, s.Approach)) return false;
            foreach (var lane in NorthbridgeLanes.Pavements)
            {
                var a = new Vec3(lane.X * .01f, 0, lane.Z * .01f);
                if (Math.Abs(a.X - at.X) < 260f && Math.Abs(a.Z - at.Z) < 260f && Crosses(at, yaw, wide + 0.4f, half + 0.4f, a, new Vec3(lane.EndX * .01f, 0, lane.EndZ * .01f))) return false;
            }
            foreach (SurvivorSeed s in c.Survivors)
                if (Vec3.DistanceXZ(s.Position, at) < half + 0.8f) return false;
            if (!Clear(c, null, at, yaw, wide, half)) return false;

            int number = 0;
            foreach (VehicleSeed v in c.Vehicles)
                if (v.Key.StartsWith(ServicePrefix + site + ":", StringComparison.Ordinal)) number++;
            bool guarded = kind == FleetRules.Police || kind == FleetRules.Ambulance;
            bool locked = kind != FleetRules.Quad && rng.NextFloat() < (guarded ? 0.8f : kind == FleetRules.Van ? 0.6f : 0.45f);
            float key = rng.NextFloat();
            string plate = $"{(char)('A' + rng.Range(0, 26))}{(char)('A' + rng.Range(0, 26))}-{rng.Range(1000, 9999)}", word = FleetRules.Word(kind);
            c.Vehicles.Add(new VehicleSeed
            {
                Key = $"{ServicePrefix}{site}:{number}", DefId = kind, Position = G(at.X, at.Z), Yaw = ((yaw % 360f) + 360f) % 360f, Paint = rng.Range(0, 4),
                Fuel = FleetRules.Tank(kind) * rng.Range(0.08f, guarded ? 0.6f : 0.4f), Engine = rng.Range(guarded ? 60f : 35f, 95f), Body = rng.Range(guarded ? 60f : 40f, 95f),
                Tyres = rng.Range(35f, 95f), Battery = rng.Range(guarded ? 35f : 10f, 90f), Locked = locked, LockId = $"{char.ToUpperInvariant(word[0])}{word.Substring(1)} · {plate}",
                KeyInIgnition = !locked && key < 0.3f, KeyInGlovebox = !locked && kind != FleetRules.Quad && key >= 0.3f && key < 0.6f,
                LootTable = FleetRules.Load(kind, QuarterAt(at), rng.NextFloat())
            });
            return true;
        }
    }
}
