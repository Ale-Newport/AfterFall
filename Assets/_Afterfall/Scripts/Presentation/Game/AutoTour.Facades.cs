using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The city by day and by night: the same viewpoints at midday, dusk, 21:00 and 03:00, the exchange of a
    /// stand-in for the real building, the shopfronts, and the frame cost of each.
    /// <c>facades_wilds</c> checks that places without mains lighting stay dark.
    /// </summary>
    public sealed partial class AutoTour
    {
        private static readonly (string Name, double Hour)[] CityHours = { ("day", 12.5), ("dusk", 19.4), ("night", 21.0), ("late", 3.0) };

        partial void RegisterFacadesScenes()
        {
            _scenes["facades"] = FacadesScene;
            _scenes["facades_shops"] = gc => WithoutInterface(gc, ShopfrontViews(gc));
            _scenes["facades_approach"] = gc => WithoutInterface(gc, WalkUp(gc));
            _scenes["facades_wilds"] = gc => WithoutInterface(gc, DarkCountry(gc));
            _scenes["facades_blackout"] = gc => WithoutInterface(gc, Blackout(gc));
            _scenes["facades_low"] = gc => WithoutInterface(gc, WithoutRealLights(gc));
            _scenes["facades_old"] = gc => WithoutInterface(gc, OldCity(gc));
            _scenes["fronts"] = gc => WithoutInterface(gc, FrontsScene(gc));
        }

        private IEnumerator FacadesScene(GameController gc) => WithoutInterface(gc, CityByTheHour(gc));

        /// <summary>Runs a scene with a free camera, no interface and no frame cap, and puts them back afterwards.</summary>
        private IEnumerator WithoutInterface(GameController gc, IEnumerator scene)
        {
            Camera camera = gc.CameraRig.Camera;
            var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            float fov = camera.fieldOfView;
            int sync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            Canvas[] overlays = FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace).ToArray();
            var documents = FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)
                .Select(d => d.rootVisualElement).Where(r => r != null).Select(r => (Root: r, r.style.opacity)).ToArray();
            foreach (Canvas c in overlays) c.enabled = false;
            foreach (var d in documents) d.Root.style.opacity = 0f;
            brain.enabled = false;
            // Frame costs only compare without the display's cap.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return scene;
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = target;
            camera.fieldOfView = fov;
            brain.enabled = true;
            foreach (var d in documents) d.Root.style.opacity = d.opacity;
            foreach (Canvas c in overlays) if (c != null) c.enabled = true;
        }

        private IEnumerator Visit(GameController gc, Vector3 at, string label)
        {
            yield return gc.TeleportTo(at, label, false, P(60f));
            RemoveZombies(gc);
            yield return Until(() => !gc.Teleporting && gc.IsWorldReadyAt(gc.Player.transform.position), 40f);
            yield return Until(() => gc.NavReady && !gc.NavBaking, 15f);
            yield return Seconds(2f);
        }

        private static void Aim(GameController gc, Vector3 from, Vector3 at, float fov)
        {
            Camera camera = gc.CameraRig.Camera;
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.fieldOfView = fov;
        }

        private IEnumerator CityByTheHour(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (!(layout.Chunks is BasinWorld basin) || !basin.Stops.Any(s => s.Name == "Northbridge"))
            {
                Check(false, "This world has no Northbridge");
                yield break;
            }
            Vector3 centre = layout.Ground(1360, 6970).ToUnity();
            yield return Visit(gc, basin.Stops.Single(s => s.Name == "Northbridge").Arrival.ToUnity(), "Northbridge");
            Check(gc.CityBuildings.Count > 0, $"Downtown stands with {gc.CityBuildings.Count} detailed buildings");
            LogRendering();
            foreach (var (name, hour) in CityHours)
            {
                SkipTo(gc, hour);
                RemoveZombies(gc);
                centre = layout.Ground(1360, 6970).ToUnity();
                Aim(gc, centre + new Vector3(3f, 1.72f, -12f), centre + new Vector3(-18f, 7f, 52f), 61f);
                yield return Seconds(2f);
                yield return Capture("boulevard_" + name);
                if (name != "day") Line($"{name}: {gc.StreetLightsShining} street lights shine, night {CityLights.Night:0.00}");
                if (name == "day" || name == "night") yield return MeasureFrames("boulevard " + name, 5f);
                Aim(gc, centre + new Vector3(-5.2f, 4.4f, -7f), centre + new Vector3(4f, 1.2f, 4f), 61f);
                yield return Seconds(0.8f);
                yield return Capture("junction_" + name);
                Aim(gc, centre + new Vector3(0f, 2.1f, -16f), centre + new Vector3(0f, 16f, 78f), 61f);
                yield return Seconds(0.8f);
                yield return Capture("avenue_" + name);
                Aim(gc, centre + new Vector3(98f, 103f, -113f), centre + Vector3.up * 15f, 61f);
                yield return Seconds(1f);
                yield return Capture("aerial_" + name);
            }

            SkipTo(gc, 12.5);
            yield return Visit(gc, layout.Ground(1465, 7069).ToUnity(), "Northbridge market");
            foreach (var (name, hour) in CityHours)
            {
                SkipTo(gc, hour);
                RemoveZombies(gc);
                Vector3 plaza = layout.Ground(1465, 7069).ToUnity();
                Aim(gc, plaza + new Vector3(-8f, 4.1f, -4.9f), plaza + new Vector3(-0.5f, 1.5f, 8.5f), 64f);
                yield return Seconds(2f);
                yield return Capture("market_" + name);
                if (name == "day" || name == "night") yield return MeasureFrames("market " + name, 5f);
            }

            SkipTo(gc, 12.5);
            PropPlacement home = layout.EnsureChunk(WorldLayout.ChunkOf(952), WorldLayout.ChunkOf(3657)).Blocks
                .OrderBy(b => (b.Position.X - 952f) * (b.Position.X - 952f) + (b.Position.Z - 3657f) * (b.Position.Z - 3657f)).First();
            PlacedPlan house = BuildingPlans.PlaceCityBlock(home);
            float hx = house.Plan.Width * 0.5f, hz = house.Plan.Depth * 0.5f;
            Vector3 On(float x, float z, float h)
            {
                Afterfall.Core.Vec3 p = house.ToWorld(x, z, 0);
                return layout.Ground(p.X, p.Z).ToUnity() + Vector3.up * h;
            }
            yield return Visit(gc, On(hx + 11f, hz + 5f, 0f), "a residential street");
            foreach (var (name, hour) in CityHours)
            {
                SkipTo(gc, hour);
                RemoveZombies(gc);
                Aim(gc, On(hx + 8f, hz + 9f, 1.75f), On(-hx - 16f, hz + 1f, 3.2f), 61f);
                yield return Seconds(2f);
                yield return Capture("residential_" + name);
            }

            // Along a row of the town's own lamps, from eye height.
            ChunkContent town = layout.EnsureChunk(WorldLayout.ChunkOf(952), WorldLayout.ChunkOf(3657));
            var (lamp, facing) = town.TownLamps.OrderByDescending(l => town.TownLamps.Count(o => Afterfall.Core.Vec3.DistanceXZ(o.Point, l.Point) < 70f)).First();
            Vector3 toRoad = Quaternion.Euler(0f, facing, 0f) * Vector3.forward, down = Vector3.Cross(Vector3.up, toRoad);
            SkipTo(gc, 21.0);
            foreach (int way in new[] { 1, -1 })
            {
                Vector3 post = layout.Ground(lamp.X, lamp.Z).ToUnity();
                Aim(gc, post + toRoad * 3f - down * (way * 16f) + Vector3.up * 1.75f, post + toRoad * 3f + down * (way * 30f) + Vector3.up * 2.4f, 61f);
                RemoveZombies(gc);
                yield return Seconds(2f);
                yield return Capture("town_street_" + (way > 0 ? "a" : "b"));
            }
        }

        /// <summary>The nearest building of each kind of shop, and one building before and after its stand-in is exchanged.</summary>
        private IEnumerator ShopfrontViews(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            var blocks = new List<PropPlacement>();
            for (int cx = WorldLayout.ChunkOf(1360) - 1; cx <= WorldLayout.ChunkOf(1360) + 1; cx++)
                for (int cz = WorldLayout.ChunkOf(6970) - 1; cz <= WorldLayout.ChunkOf(6970) + 1; cz++)
                    blocks.AddRange(layout.EnsureChunk(cx, cz).Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)));
            float Far(PropPlacement b) => (b.Position.X - 1360f) * (b.Position.X - 1360f) + (b.Position.Z - 6970f) * (b.Position.Z - 6970f);
            blocks.Sort((a, b) => Far(a).CompareTo(Far(b)));
            SkipTo(gc, 12.5);
            foreach (Programme use in new[] { Programme.Store, Programme.Pub, Programme.MarketHall, Programme.Hotel, Programme.Standard })
            {
                PropPlacement block = blocks.FirstOrDefault(b => (Programme)(b.Variant >> 4) == use && !BuildingPlans.ShapeOf(b).PitchedRoof && BuildingPlans.ShapeOf(b).Floors >= 3);
                if (block == null)
                {
                    Line($"No {use} in the middle of Northbridge");
                    continue;
                }
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(block);
                float hz = placed.Plan.Depth * 0.5f;
                Vector3 At(float x, float z, float h) => placed.ToWorld(x, z, 0).ToUnity() + Vector3.up * h;
                Afterfall.Core.Vec3 street = placed.ToWorld(5f, hz + 15f, 0); // behind the camera
                yield return Visit(gc, layout.Ground(street.X, street.Z).ToUnity(), placed.Plan.Name);
                Line($"{use}: {placed.Plan.Name}, {placed.Plan.Id}, {placed.Plan.Width:0.0} x {placed.Plan.Depth:0.0} m, facade {placed.Plan.Facade}, built {gc.CityBuildings.Count}");
                Aim(gc, At(4f, hz + 11f, 1.7f), At(-1f, hz, 2.6f), 61f);
                yield return Seconds(1f);
                yield return Capture($"shop_{use}_day");
                SkipTo(gc, 21.0);
                yield return Seconds(2f);
                yield return Capture($"shop_{use}_night");
                if (use == Programme.MarketHall)
                {
                    // Behind the stalls' front a market has no room as deep as a shop: down its concourse instead.
                    PlanRoom hall = placed.Plan.Rooms.Where(r => r.Floor == 0).OrderByDescending(r => r.X1 - r.X0).First();
                    float middle = (hall.Z0 + hall.Z1) * 0.5f;
                    Aim(gc, At(hall.X0 + 2f, middle - 0.6f, 1.85f), At(hall.X0 + 12f, middle + 0.4f, 1.5f), 66f);
                }
                else Aim(gc, At(-3f, hz - 9f, 1.85f), At(3f, hz, 1.5f), 66f);
                yield return Seconds(1f);
                yield return Capture($"shop_{use}_inside_night");
                SkipTo(gc, 12.5);
            }

            // A shop with flats over it and nothing between it and the camera.
            bool Open(PropPlacement b)
            {
                PlacedPlan plan = BuildingPlans.PlaceCityBlock(b);
                Afterfall.Core.Vec3 eye = plan.ToWorld(plan.Plan.Width * 0.5f, plan.Plan.Depth * 0.5f + 16f, 0);
                return blocks.All(o => o == b || Afterfall.Core.Vec3.DistanceXZ(o.Position, eye) > 0.6f * Mathf.Max(o.Size.X, o.Size.Z) + 6f);
            }
            PropPlacement pair = blocks.FirstOrDefault(b => !BuildingPlans.ShapeOf(b).PitchedRoof && BuildingPlans.ShapeOf(b).Floors >= 4 && ((Programme)(b.Variant >> 4) == Programme.Store || (Programme)(b.Variant >> 4) == Programme.Pub) && Open(b));
            Check(pair != null, "A shop stands clear for the exchange");
            if (pair == null) yield break;
            PlacedPlan swap = BuildingPlans.PlaceCityBlock(pair);
            float front = swap.Plan.Depth * 0.5f;
            Vector3 Spot(float x, float z, float h) => swap.ToWorld(x, z, 0).ToUnity() + Vector3.up * h;
            foreach (var (label, distance) in new[] { ("standin", 110f), ("real", 9f) })
            {
                Afterfall.Core.Vec3 spot = swap.ToWorld(2f, front + distance, 0);
                yield return Visit(gc, layout.Ground(spot.X, spot.Z).ToUnity(), "the exchange of " + swap.Plan.Name);
                bool built = gc.CityBuildings.BuildingAt(Spot(0f, 0f, 1f), out _) != null;
                Line($"Exchange {label}: {swap.Plan.Id}, real building present {built}");
                foreach (var (name, hour) in CityHours)
                {
                    if (name == "late") continue;
                    SkipTo(gc, hour);
                    Aim(gc, Spot(swap.Plan.Width * 0.5f, front + 16f, 2f), Spot(0f, front, 5.5f), 61f);
                    yield return Seconds(1.6f);
                    yield return Capture($"exchange_{label}_{name}");
                }
                SkipTo(gc, 12.5);
            }
        }

        /// <summary>
        /// A home and a shop from the end of the street up to their windows, the picture always as wide as the house: painted panes from
        /// afar, then half and half, then the rooms behind them. By day, at dusk, at night and in a power cut no step may show the
        /// windows much brighter or darker than the one before it, and in none of them a lamp may go on or out.
        /// </summary>
        private IEnumerator WalkUp(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            List<PropPlacement> Near(float x, float z)
            {
                var found = new List<PropPlacement>();
                for (int cx = WorldLayout.ChunkOf(x) - 1; cx <= WorldLayout.ChunkOf(x) + 1; cx++)
                    for (int cz = WorldLayout.ChunkOf(z) - 1; cz <= WorldLayout.ChunkOf(z) + 1; cz++)
                        found.AddRange(layout.EnsureChunk(cx, cz).Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)));
                return found;
            }
            // Nothing else stands on the way to it.
            bool Clear(PropPlacement b, List<PropPlacement> all)
            {
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(b);
                return new[] { 6f, 14f, 22f, 30f }.All(away =>
                {
                    Afterfall.Core.Vec3 at = placed.ToWorld(0f, placed.Plan.Depth * 0.5f + away, 0);
                    return all.All(o => o == b || Afterfall.Core.Vec3.DistanceXZ(o.Position, at) > 0.55f * Mathf.Max(o.Size.X, o.Size.Z) + 1.5f);
                });
            }
            List<PropPlacement> town = Near(952f, 3657f), city = Near(1360f, 6970f);
            bool Trades(PropPlacement b) => (Programme)(b.Variant >> 4) is Programme.Store or Programme.Pub;
            PropPlacement home = town.FirstOrDefault(b => (b.Kind == "city_terrace" || b.Kind == "city_semi") && !Trades(b) && BuildingPlans.ShapeOf(b).Floors >= 2 && Clear(b, town));
            PropPlacement shop = city.FirstOrDefault(b => Trades(b) && BuildingPlans.ShapeOf(b).Floors >= 3 && Clear(b, city));
            System.Func<Vector3, float> mains = CityLights.PowerAt;
            foreach (var (name, block) in new[] { ("home", home), ("shop", shop) })
            {
                Check(block != null, $"A {name} stands clear of the others across the street");
                if (block == null) continue;
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(block);
                BuildingPlan plan = placed.Plan;
                float hz = plan.Depth * 0.5f, wide = Mathf.Min(plan.Width, 15f);
                Vector3 On(float x, float z, float h) => placed.ToWorld(x, z, 0).ToUnity() + Vector3.up * h;
                List<PlanWindow> panes = Enumerable.Range(0, 2).SelectMany(f => PlanWindows.On(plan, f)).Where(w => w.OutZ > 0f && WallWindows.Paints(w.Opening) && Mathf.Abs(w.X) < wide * 0.5f && !Shopfront.ShutterDown(w)).ToList();
                Line($"{name}: {plan.Name}, {plan.Id}, {panes.Count} windows");
                var last = new Dictionary<string, float>();
                var each = new Dictionary<string, float[]>();
                foreach (float away in new[] { 26f, 18.5f, 15f, 12f, 8f })
                {
                    Afterfall.Core.Vec3 spot = placed.ToWorld(0f, hz + away + 1.5f, 0);
                    yield return Visit(gc, layout.Ground(spot.X, spot.Z).ToUnity(), plan.Name);
                    foreach (var (time, hour) in new[] { ("day", 12.5), ("dusk", 19.4), ("night", 21.0), ("dark", 21.0) })
                    {
                        CityLights.PowerAt = time == "dark" ? _ => 0f : mains;
                        SkipTo(gc, hour);
                        RemoveZombies(gc);
                        Aim(gc, On(0f, hz + away, 2.6f), On(0f, hz, 3.4f), 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Max(4.2f, wide * 0.5f / gc.CameraRig.Camera.aspect + 0.5f) / away));
                        yield return Seconds(2f);
                        yield return Capture($"approach_{name}_{time}_{away:0}m");
                        yield return new WaitForEndOfFrame();
                        float[] lights = OfPanes(gc.CameraRig.Camera, panes, placed, out float light);
                        if (last.TryGetValue(time, out float before))
                            Check(light < before * 1.6f + 0.004f && before < light * 1.6f + 0.004f, $"The windows of the {name} keep their brightness at {away:0} m, {time}: {light:0.0000} after {before:0.0000}");
                        last[time] = light;
                        // A wide margin, for the real furniture stands elsewhere than the painted: a lamp makes much more of a difference.
                        if (each.TryGetValue(time, out float[] then))
                        {
                            List<string> changed = Enumerable.Range(0, panes.Count).Where(i => lights[i] >= 0f && then[i] >= 0f && (lights[i] > then[i] * 3f + 0.01f || then[i] > lights[i] * 3f + 0.01f)).Select(i => $"{panes[i].Key} {then[i]:0.000} to {lights[i]:0.000}").ToList();
                            Check(changed.Count == 0, $"No lamp goes on or out behind the {panes.Count} windows of the {name} on the way to {away:0} m, {time}{(changed.Count > 0 ? ": " + string.Join(", ", changed) : "")}");
                        }
                        each[time] = lights;
                    }
                    CityLights.PowerAt = mains;
                    SkipTo(gc, 12.5);
                }
            }
        }

        // The mean light of some windows in the picture, without their frames (linear, 0 to 1): of each, below 0 where it is not whole in the picture, and of all.
        private static float[] OfPanes(Camera camera, List<PlanWindow> panes, PlacedPlan placed, out float mean)
        {
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            Color32[] pixels = picture.GetPixels32();
            int width = picture.width, height = picture.height;
            Destroy(picture);
            var lights = new float[panes.Count];
            double all = 0;
            int seen = 0;
            for (int n = 0; n < panes.Count; n++)
            {
                PlanWindow w = panes[n];
                double sum = 0;
                int own = 0;
                for (int i = 0; i < 24; i++)
                    for (int j = 0; j < 24; j++)
                    {
                        float across = (i + 0.5f) / 24f - 0.5f, up = (j + 0.5f) / 24f;
                        Vector3 at = camera.WorldToViewportPoint(placed.ToWorld(w.X + across * w.Width * 0.86f, w.Z + w.OutZ * 0.13f, w.Floor).ToUnity() + Vector3.up * Mathf.Lerp(w.Opening.Bottom + 0.1f, w.Opening.Top - 0.1f, up));
                        if (at.z <= 0f || at.x <= 0f || at.x >= 1f || at.y <= 0f || at.y >= 1f) continue;
                        Color c = ((Color)pixels[(int)(at.y * height) * width + (int)(at.x * width)]).linear;
                        sum += c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;
                        own++;
                    }
                lights[n] = own == 24 * 24 ? (float)(sum / own) : -1f;
                all += sum;
                seen += own;
            }
            mean = seen > 0 ? (float)(all / seen) : 0f;
            return lights;
        }

        /// <summary>The mains fail in the eastern half of Northbridge, then everywhere, and come back.</summary>
        private IEnumerator Blackout(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            SkipTo(gc, 21.0);
            Vector3 centre = layout.Ground(1360, 6970).ToUnity();
            var stages = new (string Name, System.Func<Vector3, float> Power)[]
            {
                ("on", null), ("half", at => at.x > 1360f ? 0f : 1f), ("off", _ => 0f), ("back", null)
            };
            System.Func<Vector3, float> mains = CityLights.PowerAt;
            foreach (var (name, power) in stages)
            {
                CityLights.PowerAt = power;
                yield return Seconds(2.5f);
                Aim(gc, centre + new Vector3(0f, 2.1f, -16f), centre + new Vector3(0f, 16f, 78f), 61f);
                yield return Seconds(1f);
                yield return Capture("blackout_" + name);
                Line($"Mains {name}: {gc.StreetLightsShining} street lights shine");
                if (name == "off") Check(gc.StreetLightsShining == 0, "A blackout puts every street light out");
                else Check(gc.StreetLightsShining > 0, $"Street lights shine with the mains {name}");
                Aim(gc, centre + new Vector3(98f, 103f, -113f), centre + Vector3.up * 15f, 61f);
                yield return Seconds(1f);
                yield return Capture("blackout_above_" + name);
            }
            CityLights.PowerAt = mains;
            SkipTo(gc, 12.5);
        }

        /// <summary>The same streets on the Low profile, where every pool of light is drawn, and back on the profile before.</summary>
        private IEnumerator WithoutRealLights(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            SkipTo(gc, 21.0);
            Vector3 centre = layout.Ground(1360, 6970).ToUnity();
            int level = QualitySettings.GetQualityLevel();
            foreach (var (name, use) in new[] { ("low", 0), ("restored", level) })
            {
                QualitySettings.SetQualityLevel(use, true);
                yield return Seconds(2.5f);
                Aim(gc, centre + new Vector3(0f, 2.1f, -16f), centre + new Vector3(0f, 16f, 78f), 61f);
                yield return Seconds(1f);
                yield return Capture("lamps_" + name);
                yield return MeasureFrames("Northbridge facades on " + QualitySettings.names[use], 5f);
                Aim(gc, centre + new Vector3(-5.2f, 4.4f, -7f), centre + new Vector3(4f, 1.2f, 4f), 61f);
                yield return Seconds(1f);
                yield return Capture("lamps_junction_" + name);
                yield return MeasureFrames("Northbridge junction on " + QualitySettings.names[use], 5f);
                Check(use == 0 ? gc.StreetLightsShining == 0 : gc.StreetLightsShining > 0, $"{gc.StreetLightsShining} real street lights on the {QualitySettings.names[use]} profile");
            }
            SkipTo(gc, 12.5);
        }

        /// <summary>Kesselmouth, which nobody has lit for years, by day and by night (run with the basin world).</summary>
        private IEnumerator OldCity(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (!(layout.Chunks is BasinWorld basin) || basin.IsCoast)
            {
                Check(false, "This world has no Kesselmouth");
                yield break;
            }
            // The two places have a street on the border of a chunk, which the chunk beyond it makes.
            foreach (var (name, x, z) in new[] { ("quarter", 39980f, 30250f), ("border", 33300f, 33900f) })
            {
                SkipTo(gc, 12.5);
                yield return Visit(gc, layout.Ground(x, z).ToUnity(), "Kesselmouth");
                yield return StreetsArePainted(gc, x, z, name);
                foreach (var (time, hour) in CityHours)
                {
                    if (time == "late" || time != "day" && name == "border") continue;
                    SkipTo(gc, hour);
                    RemoveZombies(gc);
                    Vector3 p = layout.Ground(x, z).ToUnity();
                    Aim(gc, p + new Vector3(0f, 6f, -10f), p + new Vector3(8f, 8f, 40f), 61f);
                    yield return Seconds(2f);
                    yield return Capture($"kesselmouth_{name}_{time}");
                }
                Check(gc.StreetLightsShining == 0, $"{gc.StreetLightsShining} street lights shine in Kesselmouth");
            }

            // The nearest row of houses with nothing between it and the other side of the street.
            var blocks = new List<PropPlacement>();
            for (int cx = WorldLayout.ChunkOf(33300f) - 2; cx <= WorldLayout.ChunkOf(33300f) + 2; cx++)
                for (int cz = WorldLayout.ChunkOf(33900f) - 2; cz <= WorldLayout.ChunkOf(33900f) + 2; cz++)
                {
                    blocks.AddRange(layout.EnsureChunk(cx, cz).Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)));
                    yield return null;
                }
            var middle = new Afterfall.Core.Vec3(33300f, 0f, 33900f);
            StreetMap map = gc.Session.Streets;
            float Shown(PlacedPlan plan) => Mathf.Min(plan.Plan.Width, 34f);
            PropPlacement row = blocks.Where(b => b.Kind == "city_terrace").OrderBy(b => Afterfall.Core.Vec3.DistanceXZ(b.Position, middle)).FirstOrDefault(b =>
            {
                PlacedPlan plan = BuildingPlans.PlaceCityBlock(b);
                float before = plan.Plan.Depth * 0.5f, side = Shown(plan);
                Afterfall.Core.Vec3 eye = plan.ToWorld(side * 0.3f, before + 18f, 0), door = plan.ToWorld(-side * 0.08f, before + 1f, 0);
                Afterfall.Core.Vec3 way = (door - eye).Normalized;
                return !map.Inside(eye, 1.5f) && !map.Blocked(eye, plan.ToWorld(-side * 0.45f, before + 1f, 0)) && !map.Blocked(eye, plan.ToWorld(side * 0.45f, before + 1f, 0)) && !map.PostIn(eye, way, 1f, 17f, 1.5f);
            });
            Check(row != null, "A row of houses stands clear in Kesselmouth");
            if (row != null)
            {
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(row);
                float hz = placed.Plan.Depth * 0.5f, wide = Shown(placed);
                Vector3 On(float along, float away, float up) => placed.ToWorld(along, away, 0).ToUnity() + Vector3.up * up;
                Afterfall.Core.Vec3 street = placed.ToWorld(wide * 0.25f, hz + 21f, 0);
                yield return Visit(gc, layout.Ground(street.X, street.Z).ToUnity(), placed.Plan.Name);
                Line($"Row of houses: {placed.Plan.Name}, {placed.Plan.Id}, {placed.Plan.Width:0.0} m wide");
                yield return StreetsArePainted(gc, street.X, street.Z, "terraces");
                foreach (var (time, hour) in CityHours)
                {
                    if (time == "late") continue;
                    SkipTo(gc, hour);
                    RemoveZombies(gc);
                    Aim(gc, On(wide * 0.3f, hz + 18f, 2.4f), On(-wide * 0.08f, hz, 3.6f), 61f);
                    yield return Seconds(2f);
                    yield return Capture($"kesselmouth_terraces_{time}");
                }
            }
            SkipTo(gc, 12.5);
        }

        /// <summary>
        /// Waits until the buildings and the streets around a place stand, and checks that the ground under every street there is
        /// painted as one: a tile painted before its neighbours are known lacks the streets on its border.
        /// </summary>
        private IEnumerator StreetsArePainted(GameController gc, float x, float z, string name)
        {
            const float around = 110f;
            WorldLayout layout = gc.Session.World.Layout;
            Afterfall.Core.Vec3 place = layout.Ground(x, z);
            yield return Until(() => gc.TerrainTiles.EarlyAround(place.ToUnity(), around) == 0 && gc.Chunks.CompleteAround(new Vector3(x, 0f, z), around) && gc.Streets.LaidAround(new Vector3(x, 0f, z), around), 30f);
            int early = gc.TerrainTiles.EarlyAround(place.ToUnity(), around), points = 0, hard = 0;
            foreach (RoadPath road in layout.Roads)
            {
                if (!road.HasPavements || !road.Paved || road.Rail) continue;
                for (int i = 0; i + 1 < road.Points.Count; i++)
                {
                    Afterfall.Core.Vec3 a = road.Points[i], b = road.Points[i + 1];
                    if (WorldLayout.DistanceToSegmentXZ(x, z, a, b, out _) > around) continue;
                    float length = Afterfall.Core.Vec3.DistanceXZ(a, b);
                    for (float along = 1f; along < length; along += 3f)
                    {
                        float px = Mathf.Lerp(a.X, b.X, along / length), pz = Mathf.Lerp(a.Z, b.Z, along / length);
                        if (Afterfall.Core.Vec3.DistanceXZ(new Afterfall.Core.Vec3(px, 0f, pz), new Afterfall.Core.Vec3(x, 0f, z)) > around) continue;
                        points++;
                        if (gc.TerrainTiles.SurfaceAt(layout.Ground(px, pz).ToUnity()) == Afterfall.Domain.Vehicles.RoadSurface.Asphalt) hard++;
                    }
                }
            }
            Check(early == 0 && points > 0 && hard >= points * 0.95f, $"The streets around {name} are painted as streets at {hard} of {points} places ({early} tiles still lack something, {gc.TerrainTiles.RepaintedTiles} painted twice so far)");
        }

        /// <summary>The start of the game and open country at night: only the sky and what the survivor lights.</summary>
        private IEnumerator DarkCountry(GameController gc)
        {
            // The nearest stretch of the coast without a street or a house; other worlds start in the country.
            WorldLayout layout = gc.Session.World.Layout;
            Afterfall.Core.Vec3 from = gc.Session.Player.Position;
            if (layout.Chunks is BasinWorld basin && basin.IsCoast)
            {
                float nearest = float.MaxValue;
                Afterfall.Core.Vec3 wild = from;
                for (int x = 1; x < 19; x++)
                    for (int z = 1; z < 19; z++)
                    {
                        Afterfall.Core.Vec3 at = layout.Ground((x + 0.5f) * WorldLayout.ChunkSize, (z + 0.5f) * WorldLayout.ChunkSize);
                        float d = Afterfall.Core.Vec3.DistanceXZ(at, from);
                        if (d > nearest || at.Y < 8f) continue;
                        ChunkContent chunk = layout.EnsureChunk(x, z);
                        if (chunk.Blocks.Count > 0 || chunk.Streets.Count > 0 || chunk.StreetSides.Count > 0) continue;
                        nearest = d;
                        wild = at;
                    }
                Check(nearest < float.MaxValue, $"Open country {nearest:0} m from the start");
                yield return Visit(gc, wild.ToUnity(), "open country");
            }
            SkipTo(gc, 23.0);
            RemoveZombies(gc);
            Vector3 p = gc.Player.transform.position;
            Aim(gc, p + new Vector3(9f, 3.2f, -9f), p + Vector3.up * 1.5f, 61f);
            yield return Seconds(2f);
            yield return Capture("wilds_night");
            Check(gc.StreetLightsShining == 0, $"{gc.StreetLightsShining} street lights shine out in the country");
            Aim(gc, p + new Vector3(0f, 46f, -60f), p + new Vector3(0f, 0f, 70f), 61f);
            yield return Seconds(2f);
            yield return Capture("wilds_above_night");
        }
    }
}
