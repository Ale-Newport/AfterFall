using System.Collections;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AutoTour
    {
        partial void RegisterStreetsScenes()
        {
            _scenes["streets"] = StreetsScene;
            _scenes["street_edges"] = gc => WithoutInterface(gc, StreetEdgesScene(gc));
        }

        /// <summary>
        /// Northbridge's streets on foot: the boulevard, its junction, a side street, the market and a car at the
        /// wheel, by day, at dusk and in heavy rain, with the avenue's frame time dry and wet.
        /// </summary>
        private IEnumerator StreetsScene(GameController gc)
        {
            var world = gc.Session.World;
            if (!world.Settings.HasHillside())
            {
                yield return RoadsInTheRain(gc);
                yield break;
            }
            SkipTo(gc, 15.5);
            var layout = world.Layout;
            var stop = ((BasinWorld)layout.Chunks).Stops.Single(t => t.Name == "Northbridge");
            yield return gc.TeleportTo(stop.Arrival.ToUnity(), stop.Name, false, P(60));
            RemoveZombies(gc);
            yield return Until(() => gc.IsWorldReadyAt(gc.Player.transform.position) && gc.CityBuildings.Count > 0, P(40f));
            yield return Until(() => gc.Streets.Settled, P(60f));
            Check(gc.Streets.Settled && gc.Streets.VisibleCells > 0, $"The street surface is laid: {gc.Streets.ReadyChunks} chunks, {gc.Streets.VisibleCells} parts in sight");
            Check(gc.Wet.Film < 0.01f, "The streets are dry in dry weather");
            yield return Seconds(3f);
            LogRendering();

            Camera camera = gc.CameraRig.Camera;
            var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            float fov = camera.fieldOfView;
            var canvases = UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace).ToArray();
            var documents = UnityEngine.Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)
                .Select(d => d.rootVisualElement).Where(r => r != null).Select(r => (root: r, opacity: r.style.opacity)).ToArray();
            void Overlays(bool on)
            {
                foreach (var d in documents) d.root.style.opacity = on ? d.opacity : 0f;
                foreach (Canvas c in canvases) if (c != null) c.enabled = on;
                brain.enabled = on;
                if (on) camera.fieldOfView = fov;
            }

            Vector3 centre = layout.Ground(1360, 6970).ToUnity();
            VehicleView car = null;
            IEnumerator View(string name, Vector3 from, Vector3 to, float angle = 61f, float settle = 1.5f)
            {
                camera.fieldOfView = angle;
                camera.transform.position = centre + from;
                camera.transform.LookAt(centre + to);
                yield return Seconds(settle);
                yield return Capture(name);
            }
            IEnumerator Street(string light)
            {
                yield return View(light + "_boulevard", new Vector3(3f, 1.72f, -12f), new Vector3(-18f, 7f, 52f));
                yield return View(light + "_junction", new Vector3(-5.2f, 4.4f, -7f), new Vector3(4f, 1.2f, 4f));
                yield return View(light + "_pavement", new Vector3(3.7f, 1.68f, 14.6f), new Vector3(-2f, 1.8f, 28f));
                yield return View(light + "_kerb", new Vector3(-3.4f, 1.1f, 13.5f), new Vector3(-7.4f, 0.1f, 19f), 55f);
                yield return View(light + "_high_street", new Vector3(0f, 2.1f, -16f), new Vector3(0f, 16f, 78f));
            }
            // Beside the commuter's car, then from behind it as the driver sees the road.
            IEnumerator Wheel(string light)
            {
                if (car == null) yield break;
                StandAndLook(gc, Ground(gc, car.transform.position - car.transform.right * 2.4f), car.transform.position);
                yield return Seconds(1f);
                gc.EnterVehicle(car);
                yield return Until(() => gc.Player.Vehicle == car, P(8f));
                Check(gc.Player.Vehicle == car, "Back at the wheel: " + light);
                Vector3 At(float x, float y, float z) => car.transform.TransformPoint(new Vector3(x, y, z)) - centre;
                yield return Seconds(1.5f);
                yield return View(light + "_at_wheel", At(-4.3f, 1.6f, 5f), At(0f, 1f, 0f), 54f, 0.1f);
                yield return View(light + "_driving", At(0f, 2.3f, -6.8f), At(0f, 0.9f, 14f), 64f, 0.1f);
                gc.ExitVehicle(true);
                yield return Seconds(0.5f);
            }
            // The room behind the front door nearest the junction stays dry.
            IEnumerator Indoors(string name)
            {
                PlacedPlan home = null;
                PlanFixture door = null;
                float nearest = float.MaxValue;
                foreach (PropPlacement b in layout.EnsureChunk(WorldLayout.ChunkOf(1360f), WorldLayout.ChunkOf(6970f)).Blocks)
                {
                    float d = (b.Position.X - 1360f) * (b.Position.X - 1360f) + (b.Position.Z - 6970f) * (b.Position.Z - 6970f);
                    if (d >= nearest) continue;
                    PlacedPlan placed = BuildingPlans.PlaceCityBlock(b);
                    PlanFixture entrance = placed.Plan?.Fixtures.FirstOrDefault(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
                    if (entrance == null) continue;
                    nearest = d;
                    home = placed;
                    door = entrance;
                }
                Check(home != null, "Found a building to shelter in");
                if (home == null) yield break;
                Vector3 In(float ahead, float up) => home.ToWorld(door.X, door.Z + ahead, 0).ToUnity() + Vector3.up * up - centre;
                gc.Player.Teleport(Ground(gc, In(2.5f, 0f) + centre));
                yield return Seconds(3f);
                yield return View(name + "_doorway", In(6.5f, 1.7f), In(-3f, 0.7f), 60f);
                gc.Player.Teleport(In(-3f, 0.3f) + centre);
                yield return Seconds(2f);
                yield return View(name + "_indoors", In(-3.6f, 1.6f), In(1.5f, 0.6f), 72f);
            }

            Overlays(false);
            yield return Street("day");
            yield return MeasureFrames("Northbridge central avenue", 4f);
            yield return View("day_northbridge", new Vector3(98f, 103f, -113f), new Vector3(0f, 15f, 0f), 61f, 2f);
            yield return View("day_skyline", new Vector3(-131f, 62f, 89f), new Vector3(26f, 18f, -21f), 61f, 2f);
            yield return View("day_trees", new Vector3(-6.5f, 1.7f, 11f), new Vector3(1.5f, 4.4f, 19.5f), 62f);
            yield return View("day_crown", new Vector3(-1.2f, 1.7f, 16.6f), new Vector3(1.5f, 4.6f, 19.5f), 62f);
            yield return View("day_avenue", new Vector3(-9.4f, 2.2f, 26f), new Vector3(-40.4f, 5f, 121f), 34f);
            yield return Intersection(gc, camera);
            car = world.Vehicles.Values.Select(v => gc.Sync.VehicleViewOf(v.Id)).Where(v => v != null)
                .OrderBy(v => (v.transform.position - gc.Player.transform.position).sqrMagnitude).FirstOrDefault();
            yield return Wheel("day");

            SkipTo(gc, 19.2);
            gc.Wet.Settle();
            gc.Mist.Settle();
            yield return Seconds(1f);
            yield return Street("dusk");
            yield return Wheel("dusk");

            SkipTo(gc, 6.4);
            gc.Mist.Settle();
            yield return Seconds(1f);
            Check(gc.Mist.Thickness > 0.0015f, $"Mist lies on the low ground at dawn: {gc.Mist.Thickness * 1000f:0.0} per kilometre");
            yield return View("dawn_boulevard", new Vector3(3f, 1.72f, -12f), new Vector3(-18f, 7f, 52f));
            yield return View("dawn_northbridge", new Vector3(98f, 103f, -113f), new Vector3(0f, 15f, 0f), 61f, 2f);

            SkipTo(gc, 14.0);
            gc.Session.Weather.Hold(WeatherKind.Storm);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.95f, P(60f));
            gc.Wet.Settle();
            Check(gc.Wet.Film > 0.95f && gc.Wet.Puddles > 0.9f, $"A storm soaks the streets: film {gc.Wet.Film:0.00}, puddles {gc.Wet.Puddles:0.00}");
            yield return Seconds(2f);
            yield return Street("rain");
            yield return MeasureFrames("Northbridge central avenue in heavy rain", 4f);
            yield return Wheel("rain");
            yield return Indoors("rain");
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, P(60f));
            yield return Seconds(3f);
            yield return View("after_rain_boulevard", new Vector3(3f, 1.72f, -12f), new Vector3(-18f, 7f, 52f));
            yield return View("after_rain_kerb", new Vector3(-3.4f, 1.1f, 13.5f), new Vector3(-7.4f, 0.1f, 19f), 55f);
            Overlays(true);
            gc.Wet.Settle();

            Vector3 plaza = layout.Ground(1465, 7069).ToUnity();
            yield return gc.TeleportTo(plaza, "Northbridge market", false, P(60));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady && !gc.NavBaking, P(25f));
            yield return Until(() => gc.Streets.Settled, P(60f));
            yield return Seconds(2f);
            Overlays(false);
            centre = plaza;
            yield return View("day_market", new Vector3(-8f, 4.1f, -4.9f), new Vector3(-0.5f, 1.5f, 8.5f), 64f);
            yield return MeasureFrames("Northbridge market", 4f);
            Overlays(true);
        }

        /// <summary>The worlds without Northbridge: the main road (or wherever the survivor starts) dry, in the morning mist, in a storm and drying in the sun.</summary>
        private IEnumerator RoadsInTheRain(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            RoadPath road = layout.Roads.Where(r => r.Paved && !r.Rail && r.Points.Count > 2)
                .OrderByDescending(r => r.Width).ThenByDescending(r => r.Points.Count).FirstOrDefault();
            if (road != null)
            {
                Vec3 at = road.Points[road.Points.Count / 2], on = road.Points[road.Points.Count / 2 - 1];
                yield return gc.TeleportTo(layout.Ground(at.X, at.Z).ToUnity(), "the road", false, P(60f));
                StandAndLook(gc, Ground(gc, gc.Player.transform.position), layout.Ground(on.X, on.Z).ToUnity());
            }
            RemoveZombies(gc);
            SkipTo(gc, 14.0);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, P(60f));
            gc.Wet.Settle();
            Check(gc.Wet.Film < 0.01f, "The road is dry in dry weather");
            yield return Seconds(3f);
            yield return Capture("road_day");
            yield return MeasureFrames("the road", 4f);
            SkipTo(gc, 6.4);
            gc.Mist.Settle();
            yield return Seconds(2f);
            Check(gc.Mist.Thickness > 0.0015f, $"Mist lies on the low ground at dawn: {gc.Mist.Thickness * 1000f:0.0} per kilometre");
            yield return Capture("road_dawn");
            SkipTo(gc, 14.0);
            gc.Session.Weather.Hold(WeatherKind.Storm);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.95f, P(60f));
            gc.Wet.Settle();
            Check(gc.Wet.Film > 0.95f && gc.Wet.Puddles > 0.9f, $"A storm soaks the road: film {gc.Wet.Film:0.00}, puddles {gc.Wet.Puddles:0.00}");
            yield return Seconds(3f);
            yield return Capture("road_rain");
            yield return MeasureFrames("the road in heavy rain", 4f);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, P(60f));
            yield return Seconds(3f);
            yield return Capture("road_after_rain");
        }
    }
}
