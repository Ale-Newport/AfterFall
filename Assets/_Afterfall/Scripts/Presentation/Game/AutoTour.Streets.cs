using System.Collections;
using System.Linq;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AutoTour
    {
        partial void RegisterStreetsScenes() => _scenes["streets"] = StreetsScene;

        /// <summary>
        /// Northbridge's streets on foot: the boulevard, its junction, a side street, the market and a car at the
        /// kerb, by day, at dusk and in heavy rain, with the avenue's frame time dry and wet.
        /// </summary>
        private IEnumerator StreetsScene(GameController gc)
        {
            var world = gc.Session.World;
            if (!world.Settings.HasHillside())
            {
                Check(false, "The streets scene needs the coast world with its hillside boulevard");
                yield break;
            }
            SkipTo(gc, 15.5);
            var layout = world.Layout;
            var stop = ((BasinWorld)layout.Chunks).Stops.Single(t => t.Name == "Northbridge");
            yield return gc.TeleportTo(stop.Arrival.ToUnity(), stop.Name, false, P(60));
            RemoveZombies(gc);
            yield return Until(() => gc.IsWorldReadyAt(gc.Player.transform.position) && gc.CityBuildings.Count > 0, P(40f));
            yield return Seconds(4f);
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

            Overlays(false);
            yield return Street("day");
            yield return MeasureFrames("Northbridge central avenue", 4f);
            yield return View("day_northbridge", new Vector3(98f, 103f, -113f), new Vector3(0f, 15f, 0f), 61f, 2f);
            yield return View("day_skyline", new Vector3(-131f, 62f, 89f), new Vector3(26f, 18f, -21f), 61f, 2f);
            yield return Intersection(gc, camera);

            SkipTo(gc, 19.2);
            yield return Seconds(1f);
            yield return Street("dusk");

            SkipTo(gc, 14.0);
            gc.Session.Weather.Hold(WeatherKind.Storm);
            yield return Seconds(2f);
            yield return Street("rain");
            yield return MeasureFrames("Northbridge central avenue in heavy rain", 4f);
            Overlays(true);
            gc.Session.Weather.Hold(WeatherKind.Clear);

            Vector3 plaza = layout.Ground(1465, 7069).ToUnity();
            yield return gc.TeleportTo(plaza, "Northbridge market", false, P(60));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady && !gc.NavBaking, P(25f));
            yield return Seconds(2f);
            Overlays(false);
            centre = plaza;
            yield return View("day_market", new Vector3(-8f, 4.1f, -4.9f), new Vector3(-0.5f, 1.5f, 8.5f), 64f);
            yield return MeasureFrames("Northbridge market", 4f);
            Overlays(true);
        }
    }
}
