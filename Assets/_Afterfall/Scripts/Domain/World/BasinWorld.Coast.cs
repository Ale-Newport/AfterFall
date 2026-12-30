using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public static partial class WorldGenerator
    {
        internal static WorldLayout GenerateCoast(int seed, bool northbridge, bool hillside, bool furnished)
        {
            var layout = new WorldLayout
            {
                Version = 3, RegionName = "Kessel Coast", SeaLevel = BasinWorld.Sea, WaterLevel = BasinWorld.Sea
            };
            var basin = new BasinWorld(seed, layout, null);
            layout.Chunks = basin;
            layout.Height = new TiledHeightField(basin, 20, BasinWorld.MaxHeight, 64);
            basin.PlanCoast(northbridge, hillside, furnished);
            return layout;
        }
    }

    /// <summary>Passenger and freight exchange on a named coastal service.</summary>
    public sealed class TransitStop
    {
        public string Mode { get; }
        public string Name { get; }
        public Vec3 Position { get; }
        public Vec3 Approach { get; }
        public string Key { get; }
        public int Interval => Mode == "Bus" ? 10 : Mode == "Rail" ? 15 : Mode == "Ferry" ? 30 : 60;
        public int Speed => Mode == "Bus" ? 26 : Mode == "Rail" ? 50 : Mode == "Ferry" ? 19 : 140;
        public Vec3 Arrival => Vec3.Lerp(Position, Approach, 2.5f / Vec3.DistanceXZ(Position, Approach));

        internal TransitStop(string mode, string name, Vec3 position, Vec3 approach)
        {
            Mode = mode;
            Name = name;
            Key = "transit:" + mode + ":" + name;
            Position = position;
            Approach = approach;
        }
    }

    public sealed partial class BasinWorld
    {
        private CoastSurvey _coast;
        public bool HasHillside { get; private set; }
        private bool _furnished;
        public bool HasNorthbridge { get; private set; }
        public bool IsCoast => _coast != null;
        public bool HasCoastBuildings(int x, int z) => IsCoast && (uint)x < 20 && (uint)z < 20 && _coast.Lots[x + 20 * z] != null;
        private readonly List<TransitStop> _stops = new List<TransitStop>();
        public IReadOnlyList<TransitStop> Stops => _stops;

        // Immutable source data is shared between sessions. Mutable chunks and entities never are.
        private sealed partial class CoastSurvey
        {
            public static readonly Lazy<CoastSurvey> Original = new Lazy<CoastSurvey>(() => new CoastSurvey(CoastGeography.Data));
            public static readonly Lazy<CoastSurvey> Hillside = new Lazy<CoastSurvey>(() => new CoastSurvey(HillsideGeography.Data, true));
            public static readonly Lazy<CoastSurvey> Metro = new Lazy<CoastSurvey>(() => new CoastSurvey(NorthbridgeGeography.Data));
            private const int Side = 1281;
            private readonly ushort[] _samples = new ushort[Side * Side];
            public readonly List<(Vec3 Point, float Radius, float Level)> Lakes = new List<(Vec3, float, float)>();
            public readonly List<(string Name, Vec3 Point)> Places = new List<(string, Vec3)>();
            public readonly List<(string Mode, string Name, Vec3 Point, Vec3 Road)> Stops = new List<(string, string, Vec3, Vec3)>();
            public readonly int[,] Distances;
            public readonly List<(int Width, Vec3 A, Vec3 B)> Roads = new List<(int, Vec3, Vec3)>();
            // Footways can cross chunk edges. Index the whole approach with enough
            // margin to test street furniture and parked cars without loading a neighbour.
            private readonly Dictionary<long, List<int>> _walkIndex = new Dictionary<long, List<int>>();
            private readonly List<(Vec3 A, Vec3 B)> _walks = new List<(Vec3, Vec3)>();

            public bool OnApproach(Vec3 p, float radius)
            {
                long cell = ((long)(int)Math.Floor(p.X / SegCell) << 32) ^ (uint)(int)Math.Floor(p.Z / SegCell);
                if (!_walkIndex.TryGetValue(cell, out var walks)) return false;
                foreach (int i in walks)
                {
                    var w = _walks[i];
                    if (WorldLayout.DistanceToSegmentXZ(p.X, p.Z, w.A, w.B, out _) < radius) return true;
                }
                return false;
            }

            public readonly List<Lot>[] Lots = new List<Lot>[400];
            public struct Lot
            {
                public Vec3 Centre, Road;
                public int Kind, Floors, Use;
                public float Width, Depth, Yaw;
            }

            private CoastSurvey(string[] packet, bool hillside = false)
            {
                using var bytes = new MemoryStream(Convert.FromBase64String(string.Concat(packet)));
                using var gzip = new GZipStream(bytes, CompressionMode.Decompress);
                using var r = new BinaryReader(gzip);
                Vec3 Point() => new Vec3(r.ReadSingle(), 0, r.ReadSingle());
                for (int i = r.ReadInt32(); i > 0; i--) Lakes.Add((Point(), r.ReadSingle(), r.ReadSingle()));
                for (int i = r.ReadInt32(); i > 0; i--) Places.Add((r.ReadString(), Point()));
                for (int i = r.ReadInt32(); i > 0; i--) Stops.Add((r.ReadString(), r.ReadString(), Point(), Point()));
                Distances = new int[Stops.Count, Stops.Count];
                for (int i = 0; i < Stops.Count; i++)
                    for (int j = 0; j < Stops.Count; j++) Distances[i, j] = r.ReadInt32();
                for (int i = r.ReadInt32(); i > 0; i--) Roads.Add((r.ReadByte(), Point(), Point()));
                for (int i = r.ReadInt32(); i > 0; i--)
                {
                    var lot = new Lot
                    {
                        Kind = r.ReadByte(), Centre = Point(), Width = r.ReadSingle(), Depth = r.ReadSingle(),
                        Floors = r.ReadByte(), Use = r.ReadByte(), Yaw = r.ReadSingle(), Road = Point()
                    };
                    int k = WorldLayout.ChunkOf(lot.Centre.X) + 20 * WorldLayout.ChunkOf(lot.Centre.Z);
                    (Lots[k] ??= new List<Lot>()).Add(lot);
                    if (hillside)
                    {
                        Vec3 front = lot.Centre + WorldGenerator.Rotate(new Vec3(0, 0, lot.Depth / 2), lot.Yaw);
                        AddToIndex(_walkIndex, SegCell, front, lot.Road, 5f, _walks.Count);
                        _walks.Add((front, lot.Road));
                    }
                }
                byte[] field = r.ReadBytes(_samples.Length * 2);
                if (field.Length != _samples.Length * 2 || r.BaseStream.ReadByte() != -1) throw new InvalidDataException("Coastal survey length");
                for (int i = 0; i < _samples.Length; i++) _samples[i] = (ushort)(field[i * 2] | field[i * 2 + 1] << 8);
            }

            private int Cover(float x, float z) => _samples[Math.Clamp((int)(z / 8 + .5f), 0, Side - 1) * Side + Math.Clamp((int)(x / 8 + .5f), 0, Side - 1)] & 3;
            public float Urban(float x, float z) => Cover(x, z) == 3 ? .8f : 0;
            public float Height(float x, float z)
            {
                float u = Math.Clamp(x / 8, 0, Side - 1), v = Math.Clamp(z / 8, 0, Side - 1);
                int i = Math.Min((int)u, Side - 2), j = Math.Min((int)v, Side - 2), k = j * Side + i;
                float Row(int n) => (_samples[n] >> 2) * (1 - (u - i)) + (_samples[n + 1] >> 2) * (u - i);
                return (Row(k) * (1 - (v - j)) + Row(k + Side) * (v - j)) * .05f;
            }

            public BiomeSample Biome(float x, float z)
            {
                int cover = Cover(x, z);
                return new BiomeSample
                {
                    City = cover == 3 ? .8f : 0, Farm = cover == 1 && z < 6500 ? .8f : 0,
                    Forest = cover == 2 ? .84f : .05f, Mountain = z > 7800 ? .65f : 0,
                    Beach = Height(x, z) < 14.8f ? 1 : 0
                };
            }
        }

        public int ServiceMetres(TransitStop from, TransitStop to)
        {
            int i = _stops.IndexOf(from), j = _stops.IndexOf(to);
            return i < 0 || j < 0 ? 0 : _coast.Distances[i, j];
        }

        // The planned roads for the workers: the layout's list grows on the main thread as chunks arrive.
        private readonly List<RoadPath> _coastRoads = new List<RoadPath>();

        internal void PlanCoast(bool northbridge, bool hillside, bool furnished)
        {
            HasNorthbridge = northbridge;
            HasHillside = hillside;
            _furnished = furnished;
            _coast = (hillside ? CoastSurvey.Hillside : northbridge ? CoastSurvey.Metro : CoastSurvey.Original).Value;
            foreach (var lake in _coast.Lakes)
                _layout.Lakes.Add(new LakeInfo
                {
                    Name = "Hill reservoir " + (_layout.Lakes.Count + 1), Center = lake.Point,
                    Radius = lake.Radius, Level = lake.Level
                });
            foreach (var p in _coast.Places)
                _layout.Pois.Add(new PoiInfo
                {
                    Id = p.Name.Replace(" ", "").ToLowerInvariant(), Name = p.Name == "St Anne" ? "St. Anne" : p.Name, Center = G(p.Point.X, p.Point.Z),
                    Kind = (p.Name == "Kesselmouth" || p.Name == "Northbridge") ? "city" : p.Name.StartsWith("The ", StringComparison.Ordinal) ? "region" : "village",
                    Radius = p.Name == "Northbridge" ? 470 : 280, Risk = (p.Name == "Kesselmouth" || p.Name == "Northbridge") ? "High" : "Low", Description = p.Name == "Northbridge" ? "Upland metropolis · central arcade, civic square and hospital district" : "Kessel Coast"
                });
            foreach (var s in _coast.Stops)
            {
                var stop = new TransitStop(s.Mode, s.Name, G(s.Point.X, s.Point.Z), G(s.Road.X, s.Road.Z));
                _stops.Add(stop);
                _layout.Pois.Add(new PoiInfo { Id = stop.Key, Center = stop.Position, Kind = "station", Name = s.Name + " · " + s.Mode, Radius = 12, Risk = "Low", Description = "Passengers and cargo" });
            }
            FindRailEnds(_coast.Roads.Where(r => r.Width == 2).Select(r => (G(r.A.X, r.A.Z), G(r.B.X, r.B.Z))));
            PlanLines();
            _layout.PlayerSpawn = _stops[0].Arrival;
            foreach (var edge in _coast.Roads)
            {
                int w = edge.Width;
                bool avenue = northbridge && w == 10 && InCity(edge.A);
                var route = new RoadPath
                {
                    Width = w == 2 ? 3.2f : w, Paved = w >= 4, Rail = w == 2, HasPavements = avenue || (w >= 5 && w <= 8),
                    StreetClass = avenue ? "avenue" : w == 68 ? "apron" : w >= 22 ? "runway" : w >= 12 ? "taxiway" : w >= 7 ? "collector" : w == 3 ? "track" : "local"
                };
                Vec3 a = G(edge.A.X, edge.A.Z), b = G(edge.B.X, edge.B.Z);
                route.Points.Add(a);
                route.Points.Add(b);
                _layout.Roads.Add(route);
                _coastRoads.Add(route);
                AddToIndex(_segIndex, SegCell, a, b, route.Width / 2 + 12, _segs.Count);
                _segs.Add(new Seg { A = a, B = b, HA = a.Y, HB = b.Y, Half = route.Width / 2, Rail = route.Rail, Paved = route.Paved, Kerbed = route.HasPavements });
            }
            FindLaneEnds();
            PlanFinds();
        }

        /// <summary>
        /// Whether the street of the coast that runs a given way (of length 1) past a place has kerbs and pavements. The nearest one
        /// counts among those that keep to that way by <paramref name="along"/>, the cosine of the angle between them.
        /// </summary>
        internal bool KerbedAt(Vec3 at, float dx, float dz, float along)
        {
            float best = float.MaxValue;
            bool kerbed = false;
            if (!(Lookup(_segIndex, SegCell, at.X, at.Z) is List<int> near)) return false;
            foreach (int id in near)
            {
                Seg s = _segs[id];
                float edge = WorldLayout.DistanceToSegmentXZ(at.X, at.Z, s.A, s.B, out _) - s.Half;
                if (s.Rail || edge >= best || Math.Abs((s.B.X - s.A.X) * dx + (s.B.Z - s.A.Z) * dz) < along * Vec3.DistanceXZ(s.A, s.B)) continue;
                best = edge;
                kerbed = s.Kerbed;
            }
            return kerbed;
        }

        /// <summary>Adds the streets of the coast with kerbs that are near a place to the outline there.</summary>
        internal void AddKerbs(ref StreetEdge edge, float x, float z)
        {
            if (!(Lookup(_segIndex, SegCell, x, z) is List<int> near)) return;
            foreach (int id in near)
                if (_segs[id].Kerbed) edge.Add(new StreetSegment(_coastRoads[id], _segs[id].A, _segs[id].B), x, z);
        }

        // "MarketHall" as people say it: "market hall".
        private static string InWords(Programme use)
        {
            string name = use.ToString();
            var words = new System.Text.StringBuilder();
            for (int i = 0; i < name.Length; i++)
            {
                if (i > 0 && char.IsUpper(name[i])) words.Append(' ');
                words.Append(char.ToLowerInvariant(name[i]));
            }
            return words.ToString();
        }

        private static string WalkKey(int x, int z) => $"survivor:walk:{x}:{z}";

        private static readonly Dictionary<string, Vec3> WalkEnds = Sidewalks();

        private static Dictionary<string, Vec3> Sidewalks()
        {
            var ends = new Dictionary<string, Vec3>(StringComparer.Ordinal);
            foreach (var lane in NorthbridgeLanes.Pavements)
                ends.Add(WalkKey(lane.X, lane.Z), new Vec3(lane.EndX * .01f, 0, lane.EndZ * .01f));
            return ends;
        }

        public static bool WalkEnd(string key, out Vec3 end) => WalkEnds.TryGetValue(key, out end);

        /// <summary>
        /// Every house of the coast within a rectangle, for the map: where it stands and how large it is. Read from the survey: no
        /// chunk is made for it. Empty in a world without the coast.
        /// </summary>
        public IEnumerable<PropPlacement> SurveyedHouses(float x0, float z0, float x1, float z1)
        {
            if (!IsCoast) yield break;
            foreach (List<CoastSurvey.Lot> lots in _coast.Lots)
                if (lots != null)
                    foreach (CoastSurvey.Lot lot in lots)
                        if (lot.Centre.X >= x0 && lot.Centre.X <= x1 && lot.Centre.Z >= z0 && lot.Centre.Z <= z1)
                            yield return new PropPlacement { Kind = CoastKinds[lot.Kind], Position = lot.Centre, Yaw = lot.Yaw, Size = new Vec3(lot.Width, 0f, lot.Depth) };
        }

        private static readonly string[] CoastKinds = { "city_semi", "city_terrace", "city_midrise", "city_shed", "city_church", "city_tower" };

        private static bool InCity(Vec3 p) => p.X > 440 && p.X < 2220 && p.Z > 6180 && p.Z < 7960;

        private void PopulateCoast(ChunkContent c)
        {
            bool Inside(Vec3 p) => WorldLayout.ChunkOf(p.X) == c.X && WorldLayout.ChunkOf(p.Z) == c.Z;
            var rng = DeterministicRandom.Derive(_seed, $"coast:{c.X}:{c.Z}");
            var lots = _coast.Lots[c.X + 20 * c.Z];
            if (lots != null)
                foreach (var lot in lots)
                {
                    Vec3 p = G(lot.Centre.X, lot.Centre.Z);
                    string place = "";
                    float nearest = float.MaxValue;
                    foreach (var poi in _layout.Pois)
                    {
                        float d = Vec3.DistanceXZ(poi.Center, p);
                        if (poi.Kind == "station" || d >= nearest) continue;
                        nearest = d;
                        place = poi.Id;
                    }
                    c.Blocks.Add(new PropPlacement
                    {
                        Position = p, Kind = CoastKinds[lot.Kind], Yaw = lot.Yaw, InteriorRevision = _furnished ? 6 : HasHillside ? 5 : HasNorthbridge ? 4 : 3, MetreKey = true, PoiId = place,
                        Size = new Vec3(lot.Width, lot.Kind == 3 ? 6 : lot.Floors * BuildingPlans.CityFloorHeight + .9f, lot.Depth),
                        Variant = (lot.Use << 4) | rng.Range(0, 8)
                    });
                    Vec3 frontage = p + WorldGenerator.Rotate(new Vec3(0, 0, lot.Depth / 2), lot.Yaw);
                    AddStreet(c, frontage, lot.Road, 2, "entrance");
                    if (HasHillside && InCity(p) && lot.Use > 0 && lot.Use <= (int)Programme.Hotel)
                    {
                        // A recruitable survivor by the entrance, offset from the approach.
                        Vec3 meet = frontage + WorldGenerator.Rotate(new Vec3(2.4f, 0, 2f), lot.Yaw);
                        c.Survivors.Add(SurvivorSeeds.Make(_seed, $"survivor:ward:{(int)p.X}:{(int)p.Z}",
                            G(meet.X, meet.Z), place, "near the " + InWords((Programme)lot.Use) + " in Northbridge"));
                    }
                }
            LayGardens(c, 0, _coastRoads);

            foreach (var s in _stops)
            {
                if (!Inside(s.Position)) continue;
                Vec3 d = s.Approach - s.Position;
                float yaw = (float)(Math.Atan2(d.X, d.Z) * 180 / Math.PI);
                AddStreet(c, s.Position, s.Approach, 3, "footway");
                c.Fixtures.Add(new FixtureSeed { Key = s.Key, Position = s.Position, Yaw = yaw, DefId = "loot_crate", PoiId = s.Key, LootTable = HasHillside && s == _stops[0] ? "general" : "" });
                c.Props.Add(new PropPlacement { Position = s.Position, Kind = "interchange", Yaw = yaw, PoiId = s.Key, Variant = s.Mode == "Bus" ? 0 : s.Mode == "Rail" ? 1 : s.Mode == "Ferry" ? 2 : 3 });
                // Both ferry desks stand on the north bank. Extend the cargo deck south into the channel.
                if (s.Mode == "Ferry")
                {
                    Vec3 deck = s.Position + new Vec3(0, .03f, -24);
                    c.Props.Add(new PropPlacement { Position = deck, Kind = "landing", Size = new Vec3(11, .7f, 42), PoiId = s.Key });
                    AddStreet(c, s.Position, deck + new Vec3(0, 0, 21), 3, "footway");
                }
                // The trade stays in the key; the name has a stream of its own, so that nobody else is called differently for it.
                if (s.Mode == "Bus")
                    c.Survivors.Add(new SurvivorSeed { Position = s.Position + WorldGenerator.Rotate(new Vec3(3, 0, 1), yaw), Name = SurvivorSeeds.AnyName(DeterministicRandom.Derive(_seed, "porter:" + s.Key)), PoiId = s.Key, Key = s.Key + ":porter", WantsItem = "bandage", WantsCount = 1, Story = "Keeping the coastal route open." });
            }

            // Pavements in the new wards carry street encounters even on fully urban tiles.
            // Derive these independently of traffic and of the old rural spawn stream.
            if (HasNorthbridge)
            {
                foreach (var route in c.Streets)
                {
                    Vec3 a = route.Points[0], b = route.Points[1];
                    if (a.X > 2250 || a.Z < 6180 || a.Z > 7960 || route.StreetClass != "entrance") continue;
                    Vec3 street = Vec3.Lerp(a, b, .43f);
                    if (_stops.Exists(stop => Vec3.DistanceXZ(stop.Position, street) < 26f)) continue;
                    if (HasHillside && c.Survivors.Exists(s => Vec3.DistanceXZ(s.Position, street) < 36f)) continue;
                    if (c.ZombieSpawns.Exists(other => Vec3.DistanceXZ(other, street) < 44f)) continue;
                    c.ZombieSpawns.Add(G(street.X, street.Z));
                    if (c.ZombieSpawns.Count >= 32) break;
                }
            }
            if (HasNorthbridge && !HasHillside)
            {
                // Two pedestrian squares. Keep the axes and the centre of the plaza clear.
                void Grove(int x, int z, int columns, int rows, int pitch, bool square)
                {
                    if (x > c.MinX + WorldLayout.ChunkSize || z > c.MinZ + WorldLayout.ChunkSize ||
                        x + columns * pitch < c.MinX || z + rows * pitch < c.MinZ) return;
                    for (int i = 0; i < columns; i++)
                        for (int j = 0; j < rows; j++)
                        {
                            int u = x + i * pitch, v = z + j * pitch;
                            if (i == columns / 2 || j == rows / 2 || (square && Math.Abs(u - 1415) <= 18 && Math.Abs(v - 7015) <= 18)) continue;
                            var pos = G(u, v);
                            if (Inside(pos) && !NearRoad(u, v, 5)) c.StreetSides.Add((pos, (i * 67 + j * 49) % 360, ChunkContent.Kerb.Tree));
                        }
                }
                Grove(1375, 6985, 9, 7, 10, true);
                Grove(800, 7095, 11, 9, 19, false);
            }
            if (HasHillside)
            {
                // Two pocket parks on reserved ground. The benches face the
                // paved ring. Leave the axial walks and the centre unobstructed.
                void Common(int x, int z, int count, float radius)
                {
                    if (!Inside(new Vec3(x, 0, z))) return;
                    for (int i = 0; i < count; i++)
                    {
                        float yaw = (i + .5f) * 360 / count;
                        void Place(float distance, ChunkContent.Kerb kind)
                        {
                            var offset = WorldGenerator.Rotate(new Vec3(0, 0, distance), yaw);
                            c.StreetSides.Add((G(x + offset.X, z + offset.Z), yaw + 180, kind));
                        }
                        Place(radius + 6 + i % 3, ChunkContent.Kerb.Tree);
                        Place(radius + 2.7f, i % 2 == 0 ? ChunkContent.Kerb.Bench :
                            i % 4 == 1 ? ChunkContent.Kerb.Lamp : ChunkContent.Kerb.Planter);
                    }
                }
                Common(1465, 7069, 16, 22);
                Common(857, 7063, 12, 19);

                // Keep the ring paths and the cross between the stalls open.
                void Stall(int x, int z, int facing, string ward, ChunkContent.Kerb trade, string table)
                {
                    if (!Inside(new Vec3(x, 0, z))) return;
                    var at = G(x, z);
                    string id = $"market:{x}:{z}";
                    float yaw = facing > 0 ? 0 : 180;
                    c.StreetSides.Add((at, yaw, trade));
                    c.Fixtures.Add(new FixtureSeed
                    {
                        Key = id, Position = at, Yaw = yaw, PoiId = ward, DefId = "loot_counter", LootTable = table
                    });
                    var start = G(x - 2.4f, z + facing * 2.3f);
                    c.Survivors.Add(SurvivorSeeds.Make(_seed, "survivor:" + id, start, ward,
                        "at the market in Northbridge"));
                }

                void Market(int x, int z, string ward)
                {
                    Stall(x - 6, z - 9, 1, ward, ChunkContent.Kerb.Books, "study");
                    Stall(x + 6, z - 9, 1, ward, ChunkContent.Kerb.Repairs, "toolbox");
                    Stall(x - 6, z + 9, -1, ward, ChunkContent.Kerb.Grocer, "kitchen");
                    Stall(x + 6, z + 9, -1, ward, ChunkContent.Kerb.Cloth, "wardrobe");
                }

                Market(1465, 7069, "northbridge");
                Market(857, 7063, "westcommon");
                Stall(1383, 6965, -1, "northbridge", ChunkContent.Kerb.Books, "study");
                Stall(1340, 6950, -1, "northbridge", ChunkContent.Kerb.Grocer, "kitchen");

                for (int arm = 0; arm < 4; arm++)
                {
                    Vec3 kerb = NorthbridgeJunction.Pavement(arm, false);
                    if (Inside(kerb))
                        c.Survivors.Add(SurvivorSeeds.Make(_seed, NorthbridgeJunction.Walker(arm), G(kerb.X, kerb.Z),
                            "northbridge", "in Northbridge"));
                }

                foreach (var lane in NorthbridgeLanes.Pavements)
                {
                    var start = new Vec3(lane.X * .01f, 0, lane.Z * .01f);
                    if (!Inside(start)) continue;
                    c.Survivors.Add(SurvivorSeeds.Make(_seed, WalkKey(lane.X, lane.Z), G(start.X, start.Z),
                        "northbridge", "in Northbridge"));
                }
            }
            int parked = 0;
            var stalls = DeterministicRandom.Derive(_seed, $"kerb:{c.X}:{c.Z}");
            foreach (Seg seg in SegsInChunk(c))
            {
                Vec3 p = Vec3.Lerp(seg.A, seg.B, .5f);
                if (!Inside(p)) continue;
                float length = Vec3.DistanceXZ(seg.A, seg.B);
                float yaw = (float)(Math.Atan2(seg.B.X - seg.A.X, seg.B.Z - seg.A.Z) * 180 / Math.PI);
                if (HasHillside && seg.Half == 5 && length > 15)
                {
                    // Signal poles at the four approaches to the central interchange.
                    var centre = new Vec3(1360, 0, 6970);
                    bool start = Vec3.DistanceXZ(centre, seg.A) < .1f;
                    if (start || Vec3.DistanceXZ(centre, seg.B) < .1f)
                    {
                        float heading = start ? yaw : yaw + 180;
                        var pole = centre + WorldGenerator.Rotate(new Vec3(-6.62f, 0, 10), heading);
                        c.StreetSides.Add((G(pole.X, pole.Z), heading, ChunkContent.Kerb.Signal));
                    }
                }
                if (HasNorthbridge && InCity(p) && !seg.Rail && length >= 24 && seg.Half >= 2.5f)
                {
                    // The road network already owns the segment. Its midpoint owns both
                    // verges. Keep a clear strip for paths, platforms and corner turns.
                    // Use the original packet endpoints. Rounding an intermediate float midpoint
                    // before truncation can switch kerb sides on Mono versus CoreCLR.
                    int cell = HasHillside
                        ? (int)(((double)seg.A.X + seg.B.X) * 2.5 + ((double)seg.A.Z + seg.B.Z) * 3.5)
                        : (int)(p.X * 5 + p.Z * 7);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        bool tree = side == ((cell & 1) == 0 ? 1 : -1);
                        if (!tree && seg.Half < 3.5f && cell % 3 != 0) continue;
                        Vec3 kerb = p + WorldGenerator.Rotate(new Vec3(side * (seg.Half + (tree ? 2.25f : .7f)), 0, 0), yaw);
                        if (_stops.Exists(s => Vec3.DistanceXZ(s.Position, kerb) < 9f)) continue;
                        if (HasHillside && (NearRoad(kerb.X, kerb.Z, tree ? 1.12f : .35f) ||
                            _coast.OnApproach(kerb, 2.8f))) continue;
                        bool clear = true;
                        foreach (RoadPath path in c.Streets)
                            if (WorldLayout.DistanceToSegmentXZ(kerb.X, kerb.Z, path.Points[0], path.Points[1], out _) < 2.8f)
                            {
                                clear = false;
                                break;
                            }
                        if (!clear) continue;
                        var type = tree ? ChunkContent.Kerb.Tree : ChunkContent.Kerb.Lamp;
                        if (HasHillside && tree)
                        {
                            int choice = (cell / 2) % 15;
                            if (choice < 3) type = ChunkContent.Kerb.Bench;
                            else if (choice < 5) type = ChunkContent.Kerb.Planter;
                            else if (choice == 5) type = ChunkContent.Kerb.Telephone;
                            else if (choice == 6) type = ChunkContent.Kerb.Bin;
                            else if (choice == 7) type = ChunkContent.Kerb.Sign;
                        }
                        c.StreetSides.Add((G(kerb.X, kerb.Z), yaw - side * 90, type));
                    }
                }
                if (seg.Rail && length > .1f)
                    c.Props.Add(new PropPlacement { Position = p, Kind = "rail", Size = new Vec3(3.2f, .4f, length), Yaw = yaw, Pitch = WorldGenerator.Climb(seg.A, seg.B) });
                else if (HasHillside && InCity(p))
                {
                    // Only use the outer lane on wide streets. Keep intersections,
                    // the centreline bus path, footways and station aprons clear.
                    if (length < 24 || seg.Half < 4 || stalls.NextFloat() > .34f) continue;
                    bool ClearBay(Vec3 point)
                    {
                        if (!Inside(point) || _stops.Exists(s => Vec3.DistanceXZ(s.Position, point) < 15)) return false;
                        if (_coast.OnApproach(point, 4.2f)) return false;
                        long cellKey = ((long)(int)Math.Floor(point.X / SegCell) << 32) ^ (uint)(int)Math.Floor(point.Z / SegCell);
                        if (!_segIndex.TryGetValue(cellKey, out List<int> near)) return false;
                        foreach (int index in near)
                        {
                            Seg other = _segs[index];
                            if (other.A.Equals(seg.A) && other.B.Equals(seg.B)) continue;
                            if (WorldLayout.DistanceToSegmentXZ(point.X, point.Z, other.A, other.B, out _) < other.Half + 3.5f)
                                return false;
                        }
                        return true;
                    }

                    Vec3 offset = WorldGenerator.Rotate(new Vec3(seg.Half - 1.05f, 0, 0), yaw);
                    Vec3 bay = p + offset;
                    if (!ClearBay(bay)) continue;
                    // Draw the original seed before testing the moving lanes. A lost bay must
                    // not reroll the contents, paint or keys of subsequent parked vehicles.
                    var vehicle = WorldGenerator.ParkedVehicle(stalls, $"vehicle:ward:{(int)p.X}:{(int)p.Z}",
                        G(bay.X, bay.Z), yaw, "Northbridge", true, true);
                    if (StreetTraffic.Reserved(bay))
                    {
                        bay = p - offset;
                        if (!ClearBay(bay) || StreetTraffic.Reserved(bay)) continue;
                        vehicle.Position = G(bay.X, bay.Z);
                        vehicle.Yaw += 180;
                    }
                    c.Vehicles.Add(vehicle);
                }
                else if (length > 19 && seg.Half >= 3 && seg.Half <= 5 && rng.NextFloat() < .04f)
                {
                    Vec3 spot = p + WorldGenerator.Rotate(new Vec3(seg.Half - 1.3f, 0, 0), yaw);
                    c.Vehicles.Add(WorldGenerator.ParkedVehicle(rng, $"vehicle:coast:{c.X}:{c.Z}:{parked++}", spot, yaw, "Coast", true, true));
                }
            }

            for (int i = 0; i < 1600; i++)
            {
                float x = c.MinX + (i % 40 + rng.NextFloat()) * 12.8f, z = c.MinZ + (i / 40 + rng.NextFloat()) * 12.8f;
                Vec3 p = G(x, z);
                if (p.Y < Sea + 1 || _layout.CoarseWaterAt(x, z, out _) || _coast.Urban(x, z) > 0 || NearRoad(x, z, 5)) continue;
                bool blocked = false;
                foreach (var s in _stops)
                    if (Vec3.DistanceXZ(s.Position, p) < 18 || WorldLayout.DistanceToSegmentXZ(x, z, s.Position, s.Approach, out _) < 4) { blocked = true; break; }
                if (blocked) continue;
                if (c.ZombieSpawns.Count < 3 && Vec3.DistanceXZ(p, _layout.PlayerSpawn) > 100) { c.ZombieSpawns.Add(p); continue; }
                if (c.Animals.Count < 2 && z > 5000 && rng.NextFloat() < .01f)
                {
                    c.Animals.Add(new AnimalSeed { Key = $"sheep:coast:{c.X}:{c.Z}:{i}", Position = p, Name = "Hill sheep" });
                    continue;
                }
                float roll = rng.NextFloat();
                string def = roll < .007f ? "ore_iron" : roll < .02f ? "rock_small" : roll < .04f ? "plant_fiber" :
                    roll < .05f ? "bush_berry" : roll < .05f + _coast.Biome(x, z).Forest * .55f ? (i % 3 == 0 ? "tree_birch" : "tree_pine") : null;
                if (def != null) c.Nodes.Add(new NodeSeed { Key = $"coast:{c.X}:{c.Z}:{i}", Position = p, DefId = def, Yaw = rng.Range(0, 360f), Scale = rng.Range(.8f, 1.3f) });
            }
            if (HasHillside && c.Survivors.Count != 0)
                c.ZombieSpawns.RemoveAll(spawn => c.Survivors.Exists(s =>
                    (s.Key.StartsWith("survivor:market:", StringComparison.Ordinal) || WalkEnds.ContainsKey(s.Key) || NorthbridgeJunction.Crossing(s.Key) >= 0) &&
                    Vec3.DistanceXZ(spawn, s.Position) < 24));
            PopulateFinds(c);
            if (HasHillside) PlaceTownLamps(c);
            MixVehicles(c);
            if (HasHillside) PlaceServices(c);
            LayWaysIn(c);
            PlaceRailEnds(c);
            PlaceLaneEnds(c);
            PlantsOffThePaving(c);
        }
    }
}
