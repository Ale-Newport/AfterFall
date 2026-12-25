using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Air, light and ground: the coast at dawn, a wood, a mountain, the city from a hill, a room by day and by night, wet
    // streets by night; and what the avenue costs before and after a walk through its buildings, dry and in the rain.
    public sealed partial class AutoTour
    {
        partial void RegisterAtmosphereScenes()
        {
            _scenes["atmosphere"] = gc => WithoutInterface(gc, AtmosphereScene(gc));
            _scenes["atmosphere_draws"] = gc => WithoutInterface(gc, AvenueDraws(gc));
        }

        private IEnumerator AtmosphereScene(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (!(layout.Chunks is BasinWorld basin) || !gc.Session.World.Settings.HasHillside())
            {
                Check(false, "The scene needs the coast");
                yield break;
            }
            SteadyBody(gc);
            LogRendering();
            float began = Time.realtimeSinceStartup;
            // Seven places to load, each with its captures.
            _sceneEnd += P(300f);
            gc.Player.Rig.SetVisible(false);
            Vector3 At(float x, float z, float up) => layout.Ground(x, z).ToUnity() + Vector3.up * up;

            IEnumerator Hour(double hour)
            {
                SkipTo(gc, hour);
                gc.Wet.Settle();
                gc.Mist.Settle();
                yield return Seconds(1.5f);
            }

            IEnumerator Shot(string name, Vector3 from, Vector3 to, float fov, float settle = 1.5f)
            {
                Aim(gc, from, to, fov);
                yield return Seconds(settle);
                yield return Capture("atmosphere_" + name);
            }

            // The coast: a beach that looks out to the open sea in the east.
            SkipTo(gc, 6.5);
            yield return Visit(gc, At(2292f, 2088f, 0.1f), "the beach");
            yield return Hour(6.5);
            Line($"Dawn: mist {gc.Mist.Thickness * 1000f:0.00} and haze {gc.Mist.Haze * 1000f:0.00} per kilometre");
            yield return Shot("01_coast_dawn", At(2296f, 2090f, 2.1f), At(2296f, 2090f, 2.1f) + new Vector3(8.2f, -0.6f, 5.7f), 60f, 3f);
            yield return Shot("02_surf_dawn", At(2306f, 2092f, 1.5f), At(2306f, 2092f, 0f) + new Vector3(3f, 0f, 12f), 60f);
            yield return MeasureFrames("the coast at dawn", 4f);
            yield return Hour(13.0);
            yield return Shot("03_coast_noon", At(2296f, 2090f, 2.1f), At(2296f, 2090f, 2.1f) + new Vector3(8.2f, -0.9f, 5.7f), 60f);
            yield return Shot("04_shore_from_above", At(2280f, 2080f, 34f), At(2330f, 2130f, 0f), 60f);

            // A wood with the low sun behind it.
            Vec3 wood = Place(basin, 6200f, 6940f, 700f, (x, z) => Wooded(basin, x, z));
            SkipTo(gc, 7.6);
            yield return Visit(gc, At(wood.X, wood.Z, 0.1f), "the wood");
            yield return Hour(7.6);
            Vector3 sun = Flat(-DayNightCycle.Shining.transform.forward).normalized;
            Vector3 glade = ClearStand(gc, At(wood.X, wood.Z, 0f), At(wood.X, wood.Z, 1.7f) + sun * 20f, 1f) + Vector3.up * 1.7f;
            yield return Shot("05_forest_morning", glade, glade + sun * 20f + Vector3.up * 1.5f, 62f, 3f);
            yield return MeasureFrames("the wood in the morning", 4f);
            yield return Hour(12.5);
            yield return Shot("06_forest_floor", glade, glade + Quaternion.Euler(0f, 130f, 0f) * sun * 8f - Vector3.up * 2.4f, 62f);

            // A steep slope close by, then the land from the highest hill.
            yield return Visit(gc, At(5860f, 8470f, 0.1f), "the mountain");
            yield return Hour(15.5);
            yield return Shot("07_mountain_slope", At(5866f, 8508f, 1.7f), At(5884f, 8538f, 1f), 62f, 3f);
            yield return Visit(gc, At(3020f, 9320f, 0.1f), "the summit");
            yield return Hour(16.5);
            yield return Shot("08_from_the_summit", At(3020f, 9320f, 16f), At(1360f, 6970f, 40f), 55f, 3f);
            yield return MeasureFrames("the land from the summit", 4f);

            // The city from the best hill around it.
            Vec3 centre = NorthbridgeJunction.Centre;
            Vec3 hill = centre;
            float best = float.MinValue;
            for (int i = 0; i < 72; i++)
                for (float r = 1000f; r <= 1700f; r += 100f)
                {
                    float x = centre.X + Mathf.Sin(i * 5f * Mathf.Deg2Rad) * r, z = centre.Z + Mathf.Cos(i * 5f * Mathf.Deg2Rad) * r;
                    if (x < 200f || z < 200f || x > layout.Size - 200f || z > layout.Size - 200f || basin.Biome(x, z).City > 0.2f) continue;
                    float score = layout.MapHeightAt(x, z) - (r - 1000f) * 0.02f;
                    if (score <= best) continue;
                    best = score;
                    hill = new Vec3(x, 0f, z);
                }
            yield return Visit(gc, At(hill.X, hill.Z, 0.1f), "the hill");
            yield return Hour(10.0);
            Vector3 lookout = At(hill.X, hill.Z, 16f), city = At(centre.X, centre.Z, 20f);
            Line($"The hill stands {Vec3.DistanceXZ(hill, centre):0} m from the city, {layout.MapHeightAt(hill.X, hill.Z) - layout.MapHeightAt(centre.X, centre.Z):0} m over it");
            yield return Shot("09_city_from_a_hill", lookout, city, 45f, 3f);
            yield return MeasureFrames("the city from a hill", 4f);
            yield return Shot("10_ground_from_a_hill", lookout, At(hill.X, hill.Z, 0f) + Flat(city - lookout).normalized * 120f, 62f);
            yield return Hour(18.6);
            yield return Shot("11_city_from_a_hill_dusk", lookout, city, 45f, 2f);

            // A room by day and by night, and the eye on the way in and out.
            yield return AtmosphereRoom(gc);

            // Wet streets by night: puddles, panes and cars mirror the lamps.
            var stop = basin.Stops.Single(t => t.Name == "Northbridge");
            SkipTo(gc, 21.0);
            yield return Visit(gc, stop.Arrival.ToUnity(), stop.Name);
            yield return Until(() => gc.Streets.Settled, 60f);
            Vector3 mid = layout.Ground(1360, 6970).ToUnity();
            yield return Hour(18.4);
            yield return Shot("15_avenue_low_sun", mid + new Vector3(3f, 1.72f, -12f), mid + new Vector3(-18f, 7f, 52f), 61f, 2f);
            gc.Session.Weather.Hold(WeatherKind.Rain);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.4f, 60f);
            yield return Hour(21.0);
            yield return Shot("16_puddles_night", mid + new Vector3(3f, 1.4f, -12f), mid + new Vector3(-6f, 0.6f, 30f), 61f, 3f);
            yield return Shot("17_kerb_night", mid + new Vector3(-3.4f, 1.1f, 13.5f), mid + new Vector3(-7.4f, 0.1f, 19f), 55f);
            yield return MeasureFrames("wet streets by night", 4f);
            // By day, right after the rain: what has not dried yet mirrors a clear sky.
            yield return Hour(14.0);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
            yield return Shot("18_puddles_day", mid + new Vector3(3f, 1.4f, -12f), mid + new Vector3(-6f, 0.6f, 30f), 61f, 3f);

            // The same street at two thirds of the size, scaled up.
            float scale = gc.Settings.SceneScale;
            SceneResolution.Apply(1f);
            yield return Shot("19_full_size", mid + new Vector3(3f, 1.72f, -12f), mid + new Vector3(-18f, 7f, 52f), 61f);
            yield return MeasureFrames("the avenue at full size", 4f);
            SceneResolution.Apply(0.67f);
            yield return Seconds(0.5f);
            yield return Shot("20_two_thirds", mid + new Vector3(3f, 1.72f, -12f), mid + new Vector3(-18f, 7f, 52f), 61f);
            yield return MeasureFrames("the avenue at two thirds", 4f);
            SceneResolution.Apply(scale);
            gc.Wet.Settle();
            gc.Player.Rig.SetVisible(true);
            Line($"The scene took {Time.realtimeSinceStartup - began:0} s");
        }

        private static bool Wooded(BasinWorld world, float x, float z)
        {
            for (int i = -2; i <= 2; i++)
                for (int k = -2; k <= 2; k++)
                    if (world.Biome(x + i * 20f, z + k * 20f).Forest < 0.8f) return false;
            return true;
        }

        /// <summary>The nearest place to a point that suits, on a grid of 20 m; the point itself when there is none.</summary>
        private static Vec3 Place(BasinWorld world, float x, float z, float within, System.Func<float, float, bool> suits)
        {
            Vec3 best = new Vec3(x, 0f, z);
            float nearest = float.MaxValue;
            for (float dz = -within; dz <= within; dz += 20f)
                for (float dx = -within; dx <= within; dx += 20f)
                {
                    float d = dx * dx + dz * dz;
                    if (d >= nearest || !suits(x + dx, z + dz)) continue;
                    nearest = d;
                    best = new Vec3(x + dx, 0f, z + dz);
                }
            return best;
        }

        private IEnumerator AtmosphereRoom(GameController gc)
        {
            GameSession s = gc.Session;
            StartingHome home = s.World.Home;
            PlacedPlan house = home != null ? NearbyBuildings(s.World, home).FirstOrDefault(b => b.Plan.Id == home.Plan) : null;
            PlanRoom room = house?.Plan.Rooms.Where(r => r.Floor == 0 && !r.Name.Contains("hall")).OrderByDescending(r => Mathf.Abs((r.X1 - r.X0) * (r.Z1 - r.Z0))).FirstOrDefault();
            Check(room != null, "Found a room for the light of the day");
            if (room == null) yield break;
            SkipTo(gc, 9.5);
            yield return Visit(gc, home.Door.ToUnity(), home.Name);
            Vector3 street = gc.Player.transform.position;
            yield return Seconds(4f);
            float outside = SkyRig.Adaptation;
            Vector3 middle = house.ToWorld((room.X0 + room.X1) * 0.5f, (room.Z0 + room.Z1) * 0.5f, 0).ToUnity();
            yield return Until(() => Physics.Raycast(middle + Vector3.up, Vector3.down, 1.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore), 30f);
            Vector3 stand = StandsIn(house, room).OrderBy(p => Flat(p - middle).sqrMagnitude).DefaultIfEmpty(middle).First();
            // Two corners of the room at eye height, to look across it.
            Vector3 Corner(float a, float b) => house.ToWorld(Mathf.Lerp(room.X0, room.X1, a), Mathf.Lerp(room.Z0, room.Z1, b), 0).ToUnity() + Vector3.up * 1.6f;
            gc.Player.Teleport(stand + Vector3.up * 0.05f);
            Aim(gc, Corner(0.12f, 0.12f), Corner(0.9f, 0.9f) - Vector3.up * 0.5f, 74f);
            yield return Until(() => RoomLighting.Shows(middle + Vector3.up), 20f);
            float[] steps = new float[4];
            for (int i = 0; i < steps.Length; i++)
            {
                yield return Seconds(1f);
                steps[i] = SkyRig.Adaptation;
            }
            Line($"The eye by day: {outside:0.00} stops outside, inside after one to four seconds {string.Join(", ", steps.Select(v => v.ToString("0.00")))}");
            yield return Capture("atmosphere_12_room_day");
            yield return MeasureFrames("a room by day", 3f);
            Aim(gc, Corner(0.9f, 0.9f), Corner(0.12f, 0.12f) - Vector3.up * 0.5f, 74f);
            yield return Seconds(1f);
            yield return Capture("atmosphere_13_room_day_back");
            SkipTo(gc, 22.0);
            yield return Seconds(5f);
            Line($"The eye by night: {SkyRig.Adaptation:0.00} stops");
            yield return Capture("atmosphere_14_room_night");
            gc.Player.Teleport(street);
        }

        /// <summary>
        /// The avenue's draw calls from one place: dry on arrival, dry again after a walk through the buildings around it, and in the
        /// rain; each time also with all doors and furniture drawn, as they were before.
        /// </summary>
        private IEnumerator AvenueDraws(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (!(layout.Chunks is BasinWorld basin) || !gc.Session.World.Settings.HasHillside())
            {
                Check(false, "The scene needs the coast");
                yield break;
            }
            SteadyBody(gc);
            var stop = basin.Stops.Single(t => t.Name == "Northbridge");
            SkipTo(gc, 15.5);
            yield return Visit(gc, stop.Arrival.ToUnity(), stop.Name);
            yield return Until(() => gc.Streets.Settled && gc.CityBuildings.Count > 0, 60f);
            yield return Seconds(4f);
            LogRendering();
            Vector3 centre = layout.Ground(1360, 6970).ToUnity(), home = gc.Player.transform.position;

            IEnumerator Measure(string label)
            {
                Aim(gc, centre + new Vector3(0f, 2.1f, -16f), centre + new Vector3(0f, 16f, 78f), 61f);
                yield return Seconds(1.5f);
                Line($"{label}: {gc.CityBuildings.Count} buildings with {gc.CityBuildings.BuiltFloors} storeys stand; {InThePicture()}");
                yield return MeasureFrames(label, 4f);
            }

            yield return Measure("avenue dry on arrival");
            yield return Capture("atmosphere_30_avenue_on_arrival");
            int seen = 0;
            foreach (PropPlacement b in layout.EnsureChunk(WorldLayout.ChunkOf(1360f), WorldLayout.ChunkOf(6970f)).Blocks
                         .OrderBy(b => Vec3.DistanceXZ(b.Position, new Vec3(1360f, 0f, 6970f))).Take(5).ToList())
            {
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(b);
                PlanFixture door = placed?.Plan.Fixtures.FirstOrDefault(f => f.DefId == "door_entrance");
                if (door == null) continue;
                gc.Player.Teleport(Ground(gc, placed.ToWorld(door.X, door.Z + 2.5f, 0).ToUnity()));
                yield return Seconds(3f);
                gc.Player.Teleport(placed.ToWorld(door.X, door.Z - 2.5f, 0).ToUnity() + Vector3.up * 0.3f);
                yield return Seconds(2.5f);
                seen++;
            }
            gc.Player.Teleport(home);
            yield return Seconds(4f);
            Check(seen > 2, $"Walked through {seen} buildings");
            yield return Measure("avenue dry after the visits");
            yield return Capture("atmosphere_31_avenue_after_visits");
            gc.Sync.DrawAllFittings = true;
            yield return Measure("avenue dry after the visits, all fittings drawn");
            yield return Capture("atmosphere_32_avenue_all_fittings");
            gc.Sync.DrawAllFittings = false;

            gc.Session.Weather.Hold(WeatherKind.Storm);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.95f, 60f);
            gc.Wet.Settle();
            yield return Seconds(2f);
            yield return Measure("avenue in heavy rain after the visits");
            yield return Capture("atmosphere_33_avenue_rain");
            gc.Sync.DrawAllFittings = true;
            yield return Measure("avenue in heavy rain after the visits, all fittings drawn");
            gc.Sync.DrawAllFittings = false;

            // Beside four buildings whose lower storeys stand: only what is behind the windows on this side is drawn, and
            // the two pictures of the front show the same things in them.
            gc.Player.Teleport(Ground(gc, layout.Ground(1352f, 7005f).ToUnity()));
            yield return Seconds(8f);
            yield return Measure("avenue in heavy rain beside four buildings");
            gc.Sync.DrawAllFittings = true;
            yield return Measure("avenue in heavy rain beside four buildings, all fittings drawn");
            gc.Sync.DrawAllFittings = false;
            Vector3 beside = gc.Player.transform.position + Vector3.up * 1.6f;
            PropPlacement front = layout.EnsureChunk(WorldLayout.ChunkOf(1352f), WorldLayout.ChunkOf(7005f)).Blocks
                .OrderBy(b => (Flat(b.Position.ToUnity()) - Flat(beside)).sqrMagnitude).First();
            Vector3 facade = front.Position.ToUnity();
            Aim(gc, beside, new Vector3(facade.x, beside.y + 0.6f, facade.z), 66f);
            yield return Seconds(1.5f);
            yield return Capture("atmosphere_34_windows_beside");
            gc.Sync.DrawAllFittings = true;
            yield return Seconds(0.3f);
            yield return Capture("atmosphere_35_windows_all_fittings");
            gc.Sync.DrawAllFittings = false;
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
            gc.Wet.Settle();
        }

        /// <summary>What some camera or light draws now, by the group it belongs to: renderers, their materials, and those that cast shadows.</summary>
        private static string InThePicture()
        {
            var groups = new Dictionary<string, Vector3Int>();
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || r.forceRenderingOff || !r.isVisible) continue;
                string name = r.name;
                var path = new List<string>();
                for (Transform t = r.transform; t != null; t = t.parent) path.Insert(0, t.name);
                if (path.Count > 1) name = string.Join("/", path.Take(Mathf.Min(3, path.Count - 1)));
                groups.TryGetValue(name, out Vector3Int n);
                groups[name] = n + new Vector3Int(1, r.sharedMaterials.Length, r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off ? r.sharedMaterials.Length : 0);
            }
            return string.Join("; ", groups.OrderByDescending(g => g.Value.y).Take(12).Select(g => $"{g.Key} {g.Value.x} renderers, {g.Value.y} materials, {g.Value.z} cast"));
        }
    }
}
