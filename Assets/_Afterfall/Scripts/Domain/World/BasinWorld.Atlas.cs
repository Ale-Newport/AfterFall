using System;
using System.Collections.Generic;
using System.Globalization;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>Inferred frontage, separate from the observed envelope and the designed interior.</summary>
    public sealed class FrontageParcel
    {
        public string SourceBuildings;
        public int Block;
        public long FrontageWay;
        public Vec3 Access;
    }

    public sealed partial class BasinWorld
    {
        private sealed class District
        {
            public string Id;
            public Vec3 Centre;
            public string[] Records;
        }

        private const float Perimeter = 207f;
        private readonly List<District> _districts = new List<District>();

        private void DefineAtlas()
        {
            Place("market", "Minster Gate", BasinAtlas.Market, 39800, 32000);
            Place("row", "Copper Row", BasinAtlas.Row, 33300, 33900);
            Place("garden", "Willow Gardens", BasinAtlas.Garden, 28100, 22900);
            Place("green", "Holly Green", BasinAtlas.Green, 34500, 37500);
            Place("works", "Kiln Works", BasinAtlas.Works, 47900, 29700);
            Place("quay", "Beacon Terrace", BasinAtlas.Quay, 51700, 32100);
            Place("fields", "Mill Pastures", BasinAtlas.Fields, 30100, 17500);

            Place("cross", "Weavers Cross", null, 36700, 32500);
            Place("civic", "Westford Civic Square", null, 34300, 29300);
            Place("depot", "Briar Depot", null, 47900, 31800);
            Place("air", "Kessel Regional Airfield", null, 31600, 20000);

            void Place(string key, string name, string[] records, int x, int z)
            {
                // Choose one owner, independently of the order in which the player discovers districts.
                for (int r = 0; r <= 9; r++)
                    for (int i = -r; i <= r; i++)
                        for (int j = -r; j <= r; j++)
                        {
                            if (Math.Max(Math.Abs(i), Math.Abs(j)) != r) continue;
                            float px = (WorldLayout.ChunkOf(x) + i + 0.5f) * WorldLayout.ChunkSize;
                            float pz = (WorldLayout.ChunkOf(z) + j + 0.5f) * WorldLayout.ChunkSize;
                            if (CityMask(px, pz) < 0.98f || Reserved(new Vec3(px, 0, pz), 800)) continue;
                            if (!ClearSite(px, pz)) continue;
                            var area = new District { Id = (records == null ? "centre_" : "atlas_") + key, Centre = G(px, pz), Records = records };
                            _districts.Add(area);
                            // Arrivals stand on the perimeter pavement, clear of the fitted envelopes.
                            _layout.Pois.Add(new PoiInfo
                            {
                                Id = area.Id, Kind = "district", Name = name,
                                Center = G(px, pz - Perimeter + 5f), Radius = 240, Risk = "Medium",
                                Description = "A neighbourhood of Kesselmouth."
                            });
                            return;
                        }
            }

            bool ClearSite(float x, float z)
            {
                for (int i = -4; i <= 4; i++)
                    for (int j = -4; j <= 4; j++)
                    {
                        float px = x + i * 59f, pz = z + j * 59f;
                        if (NearRoad(px, pz, 48f) || OverWater(px, pz, 52f) || CoarseHeight(px, pz) < Sea + 1f) return false;
                    }
                return true;
            }
        }

        private static float RadiusOf(Vec3 delta) => Math.Max(Math.Abs(delta.X), Math.Abs(delta.Z));

        private bool Reserved(Vec3 point, float radius)
        {
            foreach (District d in _districts)
                if (RadiusOf(d.Centre - point) <= radius) return true;
            return false;
        }

        // Clip each half of a warped street at the collector. Keep both outside tails.
        private bool ClipAtAtlas(ChunkContent c, RoadPath street)
        {
            foreach (District d in _districts)
            {
                if (RadiusOf(d.Centre - street.Points[1]) > 420f) continue;
                for (int i = 1; i < street.Points.Count; i++)
                {
                    Vec3 a = street.Points[i - 1], b = street.Points[i];
                    float low = 0, high = 1;
                    bool Slab(float start, float delta)
                    {
                        if (Math.Abs(delta) < 0.0001f) return Math.Abs(start) <= Perimeter;
                        float lo = (-Perimeter - start) / delta, hi = (Perimeter - start) / delta;
                        low = Math.Max(low, Math.Min(lo, hi));
                        high = Math.Min(high, Math.Max(lo, hi));
                        return low <= high;
                    }
                    if (!Slab(a.X - d.Centre.X, b.X - a.X) || !Slab(a.Z - d.Centre.Z, b.Z - a.Z))
                        AddStreet(c, a, b, street.Width, "collector");
                    else
                    {
                        if (low > 0) AddStreet(c, a, Vec3.Lerp(a, b, low), street.Width, "collector");
                        if (high < 1) AddStreet(c, Vec3.Lerp(a, b, high), b, street.Width, "collector");
                    }
                }
                return true;
            }
            return false;
        }

        private void AddStreet(ChunkContent c, Vec3 a, Vec3 b, float width, string type, long way = 0, bool forward = false)
        {
            if (Vec3.DistanceXZ(a, b) < 0.09f) return;
            var street = new RoadPath
            {
                Width = width, StreetClass = type, HasPavements = width >= 5f && (type == "collector" || way != 0),
                SourceWay = way, OneWay = forward, Paved = type != "track"
            };
            street.Points.Add(G(a.X, a.Z));
            street.Points.Add(G(b.X, b.Z));
            c.Streets.Add(street);
        }

        private void PopulateAtlas(ChunkContent c)
        {
            foreach (District d in _districts)
            {
                if (WorldLayout.ChunkOf(d.Centre.X) != c.X || WorldLayout.ChunkOf(d.Centre.Z) != c.Z) continue;
                Vec3 At(float x, float z) => G(d.Centre.X + x, d.Centre.Z + z);
                foreach (int side in new[] { -1, 1 })
                {
                    float rim = side * Perimeter;
                    AddStreet(c, At(-Perimeter, rim), At(Perimeter, rim), 8, "collector");
                    AddStreet(c, At(rim, -Perimeter), At(rim, Perimeter), 8, "collector");
                }
                if (d.Records == null)
                {
                    PopulateCentre(c, d);
                    continue;
                }
                foreach (string row in d.Records)
                {
                    string[] parts = row.Split('|');
                    float V(int index) => float.Parse(parts[index], CultureInfo.InvariantCulture);
                    long Id(int index) => long.Parse(parts[index], CultureInfo.InvariantCulture);
                    if (parts[0] == "R")
                    {
                        Vec3 a = At(V(5), V(6)), b = At(V(7), V(8));
                        AddStreet(c, a, b, V(3), parts[2], Id(1), parts[4] == "1");
                        Connect(a, true);
                        Connect(b, false);
                        void Connect(Vec3 v, bool start)
                        {
                            Vec3 offset = v - d.Centre;
                            if (RadiusOf(offset) < 185.99f) return;
                            Vec3 edge = Math.Abs(offset.X) > Math.Abs(offset.Z)
                                ? At(Math.Sign(offset.X) * Perimeter, offset.Z)
                                : At(offset.X, Math.Sign(offset.Z) * Perimeter);
                            AddStreet(c, start ? edge : v, start ? v : edge, V(3), parts[2], 0, parts[4] == "1");
                        }
                        continue;
                    }
                    Vec3 centre = At(V(5), V(6)), access = At(V(11), V(12));
                    float yaw = V(7);
                    var rng = DeterministicRandom.Derive(_seed, d.Id + "/" + parts[1]);
                    bool shop = d.Id == "atlas_market" && rng.NextFloat() < 0.65f;
                    float height = parts[2] == "shed" ? 8f : V(10) * BuildingPlans.CityFloorHeight + 0.8f;
                    var bld = new PropPlacement
                    {
                        Position = centre, Size = new Vec3(V(8), height, V(9)), Yaw = yaw, Kind = "city_" + parts[2],
                        Variant = rng.Range(0, 8) | (shop ? 8 : 0), PoiId = d.Id,
                        Parcel = new FrontageParcel { SourceBuildings = parts[1], Block = (int)V(3), FrontageWay = Id(4), Access = access }
                    };
                    c.Blocks.Add(bld);
                    Vec3 doorstep = centre + WorldGenerator.Rotate(new Vec3(0, 0, V(9) * 0.5f), yaw);
                    long way = Id(4);
                    RoadPath road = c.Streets.Find(r => r.SourceWay == way);
                    bld.Garden = Math.Max(0f, Vec3.DistanceXZ(doorstep, access) - (road == null ? 4f + Pavement : road.Width * 0.5f + (road.HasPavements ? Pavement : 0f)));
                    // A round path cap needs clearance along the facade normal even when
                    // its road connection runs at a shallow angle to the wall.
                    if (_parcelRevision >= 3) doorstep += WorldGenerator.Rotate(new Vec3(0, 0, .96f), yaw);
                    AddStreet(c, doorstep, access, 1.8f, "entrance");
                }
                if (!_districtLinks) continue;

                // Authored infill in the local frame of the frozen Yorkshire extract. Each pair
                // joins two existing centrelines. Keep the source ways and their directions intact.
                void Link(float ax, float az, float bx, float bz) =>
                    AddStreet(c, At(ax, az), At(bx, bz), 2f, "footway");

                if (d.Id == "atlas_market")
                {
                    Link(51.035f, 133.371f, 52.969f, 135.968f);
                    Link(152.250f, 160.352f, 149.922f, 163.617f);
                    Link(-8.527f, -93.406f, -5.469f, -88.004f);
                    Link(100.305f, -130.266f, 105.105f, -124.500f);
                    Link(52.004f, -47.910f, 44.305f, -52.082f);
                    Link(94.859f, -79.137f, 89.316f, -72.188f);
                    Link(-81.457f, 59.617f, -88.047f, 66.621f);
                    Link(16.536f, -44.814f, 7.840f, -49.359f);
                    Link(79.430f, -55.555f, 85.590f, -64.781f);
                    Link(29.898f, 40.070f, 29.758f, 26.633f);
                    Link(112.215f, -78.668f, 97.305f, -82.164f);
                    Link(-159.887f, 166.117f, -149.177f, 179.508f);
                    Link(184.703f, 113.148f, Perimeter, 113.148f);
                    Link(180.965f, -87.609f, Perimeter, -87.609f);
                }
                else if (d.Id == "atlas_quay") Link(-94.855f, 94.125f, -78.728f, 94.259f);
            }
        }
    }
}
