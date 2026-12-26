using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public sealed partial class BasinWorld
    {
        private void Front(ChunkContent c, string district, Vec3 frontage, float yaw, string kind,
            float width, float depth, int floors, Programme use, string key)
        {
            Vec3 centre = frontage + WorldGenerator.Rotate(new Vec3(0, 0, -depth / 2), yaw);
            var style = DeterministicRandom.Derive(_seed, "frontage:" + district + ":" + key);
            c.Blocks.Add(new PropPlacement
            {
                Position = G(centre.X, centre.Z), Yaw = yaw, Kind = "city_" + kind, PoiId = district,
                Size = new Vec3(width, floors * BuildingPlans.CityFloorHeight + .9f, depth),
                Variant = ((int)use << 4) | style.Range(0, 8),
                Garden = 1f // the houses round a centre stand this close to the pavement
            });
        }

        private bool MixedFrontage(ChunkContent c, Vec3 start, Vec3 end, Vec3 back, Vec3 centre, int u, int v)
        {
            Vec3 along = (end - start).Normalized;
            Vec3 inside = new Vec3(-along.Z, 0, along.X);
            if ((back.X - start.X) * inside.X + (back.Z - start.Z) * inside.Z < 0) inside = inside * -1f;
            if (Vec3.DistanceXZ(start, end) < 87f || Vec3.DistanceXZ(start, back) < 82f ||
                Vec3.DistanceXZ(centre, back) < 48f || Vec3.DistanceXZ(centre, end) < 48f) return false;
            float yaw = (float)(Math.Atan2(-inside.X, -inside.Z) * 180 / Math.PI);
            Vec3 mid = Vec3.Lerp(start, end, 0.5f) + inside * 10f;
            for (int i = -2; i <= 2; i++)
            {
                Vec3 p = mid + along * (15 * i) + inside * 8;
                if (NearRoad(p.X, p.Z, 15) || OverWater(p.X, p.Z, 17)) return false;
            }
            string key = $"{u}:{v}:";
            Front(c, "kesselmouth", mid - along * 21, yaw, "terrace", 18, 12.6f, 2, Programme.Standard, key + "homes");
            Front(c, "kesselmouth", mid, yaw, "midrise", 18, 14.4f, 3, Programme.Store, key + "store");
            Front(c, "kesselmouth", mid + along * 22, yaw, "midrise", 21.6f, 16.2f, 4, Programme.Flats, key + "flats");
            // The opposite side stays open as a communal green.
            Vec3 green = centre + inside * 7;
            c.Props.Add(new PropPlacement
            {
                Kind = "city_park", Position = G(green.X, green.Z),
                Size = new Vec3(36, 0, 22), Yaw = yaw
            });
            return true;
        }

        private void PopulateCentre(ChunkContent c, District d)
        {
            Vec3 At(float x, float z) => G(d.Centre.X + x, d.Centre.Z + z);
            void Road(float ax, float az, float bx, float bz, float width, string type = "collector") =>
                AddStreet(c, At(ax, az), At(bx, bz), width, type);
            void Site(float x, float z, float yaw, Programme use, int floors = 3)
            {
                Front(c, d.Id, At(x, z), yaw, "midrise", 28.8f, 21.6f, floors, use, $"{x}:{z}");
            }
            void Shed(float x, float z, float yaw) =>
                Front(c, d.Id, At(x, z), yaw, "shed", 36, 27, 2, Programme.Standard, $"{x}:{z}");
            // Keep deposits outside the loading lane and use normal per-fixture persistence.
            void Freight(string bay, float x, float z, float yaw, string stock) =>
                c.Fixtures.Add(new FixtureSeed
                {
                    Key = "freight:" + d.Id + ":" + bay, Position = At(x, z), Yaw = yaw,
                    DefId = "loot_crate", PoiId = d.Id, LootTable = stock
                });

            if (d.Id == "centre_air")
            {
                // Compact general aviation site. Surface geometry only, no flight simulation.
                Road(-175, 105, 175, 105, 24, "runway");
                Road(-157, 105, -157, 40, 10, "taxiway");
                Road(157, 105, 157, 40, 10, "taxiway");
                Road(-157, 40, 157, 40, 10, "taxiway");
                Road(-105, 4, 105, 4, 38, "apron");
                Road(0, 4, 0, 40, 14, "taxiway");
                Road(-Perimeter, -64, Perimeter, -64, 9);
                Road(0, -Perimeter, 0, -64, 10);
                Site(0, -55, 180, Programme.Terminal);
                Shed(-72, -18, 0);
                Shed(72, -18, 0);
                Site(-78, -74, 0, Programme.Works);
                Site(78, -74, 0, Programme.Hotel, 5);
                Road(-56, -120, 56, -120, 7, "service");
                if (_districtLinks)
                {
                    // Access at the south edge of the apron. Keep aircraft surfaces outside
                    // the public driving graph and freight clear of the terminal frontage.
                    Road(-34, -64, -34, 4, 7, "service");
                    Road(34, -64, 34, 4, 7, "service");
                    Road(-120, -64, -120, -120, 7, "service");
                    Road(-120, -120, -56, -120, 7, "service");
                    Road(56, -120, 120, -120, 7, "service");
                    Road(120, -120, 120, -64, 7, "service");
                    Road(-120, -145, -24, -145, 8, "parking");
                    Road(-120, -120, -120, -145, 7, "service");
                    Road(-24, -120, -24, -145, 7, "service");
                    Road(-24, -145, 0, -145, 2, "footway");
                    Road(-96, -120, -96, -98, 5, "loading");
                    Road(96, -120, 96, -98, 5, "loading");
                    Freight("west", -100, -106, 90, "workshop");
                    Freight("east", 100, -106, -90, "general");
                }
                return;
            }

            Road(0, -Perimeter, 0, Perimeter, 12);
            for (int z = -144; z <= 144; z += 72) Road(-Perimeter, z, Perimeter, z, z == 0 ? 12 : 8);
            foreach (int x in new[] { -120, 120 }) Road(x, -Perimeter, x, Perimeter, 7);
            if (d.Id == "centre_cross")
            {
                Site(-60, 10, 180, Programme.MarketHall, 5);
                Site(-60, 64, 0, Programme.Hotel, 6);
                Site(45, 10, 180, Programme.Pub);
                Site(88, 10, 180, Programme.Hostel);
                float lane = _parcelRevision >= 3 ? 36.8f : 41;
                Road(-98, lane, -22, lane, 6, "service");
                Road(-98, lane, -98, 0, 6, "service");
            }
            else if (d.Id == "centre_civic")
            {
                Site(-75, 10, 180, Programme.Hospital, 6);
                Site(-35, 10, 180, Programme.Clinic);
                Site(36, 10, 180, Programme.TownHall);
                Site(80, 10, 180, Programme.Library);
                Site(62, 64, 0, Programme.School);
                Site(-62, 64, 0, Programme.PoliceStation);
            }
            else
            {
                Site(-40, 10, 180, Programme.FireStation);
                Shed(-84, 10, 180);
                Site(40, 10, 180, Programme.Works);
                Shed(84, 10, 180);
                Site(62, 64, 0, Programme.Barracks);
                Road(-120, 44, 0, 44, 7, "service");
            }
            if (_districtLinks)
            {
                if (d.Id == "centre_cross")
                {
                    Road(-22, 36.8f, -22, 0, 6, "service");
                    Road(-190, 36, -120, 36, 8, "parking");
                    Road(-190, 0, -190, 36, 6, "service");
                    Road(-120, 36, -98, 36.8f, 2, "footway");
                    Freight("market", -81, 32, 0, "kitchen");
                }
                else if (d.Id == "centre_civic")
                {
                    // Ambulance loop behind the hospital. Separate walk to the school.
                    Road(-120, 37, 0, 37, 6, "service");
                    Road(-55, 0, -55, 37, 5, "loading");
                    Road(0, 37, 120, 37, 2, "footway");
                    Road(100, 37, 100, 72, 2, "footway");
                    Road(-190, 37, -120, 37, 8, "parking");
                    Road(-190, 37, -190, 72, 6, "service");
                    Freight("hospital", -51, 27, -90, "medical");
                }
                else
                {
                    Road(0, 36.8f, 60, 36.8f, 6, "service");
                    Road(60, 0, 60, 36.8f, 6, "loading");
                    Road(-60, 0, -60, 44, 6, "loading");
                    Road(-120, 44, -188, 44, 8, "parking");
                    Road(-188, 0, -188, 44, 6, "service");
                    Freight("works", 55.5f, 25, 90, "workshop");
                }
            }
            // Access from both sides of the boulevard. Shared gardens occupy the rear of each plot.
            for (int row = -2; row <= 2; row++)
                for (int side = -1; side <= 1; side += 2)
                    for (int face = -1; face <= 1; face += 2)
                    {
                        if ((row == 0 && face == 1) || (row == 1 && face == -1)) continue;
                        float yaw = face == 1 ? 180 : 0;
                        float z = row * 72 + face * (row == 0 ? 10 : 8);
                        string id = $"{row}:{side}:{face}:";
                        Front(c, d.Id, At(side * 28, z), yaw, "terrace", 21.6f, 12.6f, 2, Programme.Standard, id + "houses");
                        Front(c, d.Id, At(side * 58, z), yaw, "midrise", 21.6f, 14.4f, 3, Programme.Store, id + "shops");
                        Front(c, d.Id, At(side * 90, z), yaw, "midrise", 25.2f, 18, 4, Programme.Flats, id + "flats");
                        Front(c, d.Id, At(side * 164, z), yaw, "semi", 18, 14.4f, 2, Programme.Standard, id + "pair");
                    }
        }
    }
}
