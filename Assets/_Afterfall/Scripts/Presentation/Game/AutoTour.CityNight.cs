using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's city after dark (<c>-afterfall-tour-scene citynight</c>): its streets dry and in the rain, a flat's window from
    /// both sides, the sky over it from a hill and from the coast, a district that loses its power, the same places after the fall and a
    /// burning house. Every picture with its brightness, the streets with the cost of a frame with and without the light of the lamps.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterCityNightScenes()
        {
            _scenes["citynight"] = gc => WithoutInterface(gc, CityNightAll(gc));
            _scenes["citynight_streets"] = gc => WithoutInterface(gc, NightStreetsScene(gc));
            _scenes["citynight_sky"] = gc => WithoutInterface(gc, NightSkyline(gc));
            _scenes["citynight_fall"] = gc => WithoutInterface(gc, NightWithoutPower(gc));
            _scenes["citynight_quality"] = gc => WithoutInterface(gc, NightQualities(gc));
        }

        private IEnumerator CityNightAll(GameController gc)
        {
            yield return NightStreetsScene(gc);
            yield return NightQualities(gc);
            yield return NightSkyline(gc);
            yield return NightWithoutPower(gc);
        }

        private readonly struct NightView
        {
            public NightView(string name, Vec3 from, float up, Vec3 to, float toUp, float fov)
            {
                Name = name;
                From = from;
                Up = up;
                To = to;
                ToUp = toUp;
                Fov = fov;
            }

            // World points and heights above the ground there: the origin moves with the survivor.
            public readonly string Name;
            public readonly Vec3 From, To;
            public readonly float Up, ToUp, Fov;
        }

        private static void Aim(GameController gc, in NightView v)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Aim(gc, layout.Ground(v.From.X, v.From.Z).ToUnity() + Vector3.up * v.Up, layout.Ground(v.To.X, v.To.Z).ToUnity() + Vector3.up * v.ToUp, v.Fov);
        }

        private static NightView AtJunction(string name, Vector3 from, Vector3 to, float fov = 61f)
        {
            Vec3 c = NorthbridgeJunction.Centre;
            return new NightView(name, new Vec3(1360f + from.x, 0f, 6970f + from.z), from.y, new Vec3(1360f + to.x, 0f, 6970f + to.z), to.y, fov);
        }

        /// <summary>A picture of the night as somebody sees it who has stood there for a while, and how bright it is.</summary>
        private IEnumerator NightShot(GameController gc, string name, Action aim, float settle = 1.2f)
        {
            aim();
            yield return Until(() => gc.CityNight.Streets.Settled, 10f);
            yield return Seconds(settle);
            aim();
            gc.CityNight.Settle(gc.CameraRig.Camera.transform.position);
            yield return null;
            yield return null;
            yield return Capture("citynight_" + name);
            yield return Brightness(name);
        }

        private float _bright, _darkest;

        /// <summary>
        /// How dark the strip of sky right along the horizon is against the sky above it, 0 to 1, on the darker side of the picture: the
        /// haze and the mist before the sky must have the city's glow like the sky itself.
        /// </summary>
        private IEnumerator SkyMeetsLand(GameController gc, string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            Color32[] pixels = picture.GetPixels32();
            int width = picture.width, height = picture.height;
            Destroy(picture);
            Transform eye = gc.CameraRig.Camera.transform;
            Vector3 ahead = Vector3.ProjectOnPlane(eye.forward, Vector3.up).normalized;
            float Row(float degrees) => gc.CameraRig.Camera.WorldToViewportPoint(eye.position + Quaternion.AngleAxis(-degrees, eye.right) * ahead * 1000f).y * height;
            var line = new List<float>(width);
            float Shown(int row, float from, float to)
            {
                line.Clear();
                for (int x = (int)(from * width); x < (int)(to * width); x++)
                {
                    Color32 p = pixels[Mathf.Clamp(row, 0, height - 1) * width + x];
                    line.Add(p.r * .211f + p.g * .715f + p.b * .074f);
                }
                line.Sort();
                return line[line.Count / 2];
            }
            float worst = 1f;
            // Beside the towers, where nothing stands before the sky.
            foreach (var (from, to) in new[] { (.04f, .12f), (.88f, .96f) })
            {
                float low = float.MaxValue, above = 0f;
                int rows = 0;
                for (int row = Mathf.RoundToInt(Row(-.7f)); row <= Row(0f); row++) low = Mathf.Min(low, Shown(row, from, to));
                for (int row = Mathf.RoundToInt(Row(1f)); row <= Row(4f); row++, rows++) above += Shown(row, from, to);
                worst = Mathf.Min(worst, low / Mathf.Max(1f, above / Mathf.Max(1, rows)));
            }
            Check(worst > .75f, $"The glow in the sky reaches down to the land, {name}: along the horizon {worst:0%} of what is above it");
        }

        // The picture as it is shown: 0 black to 100 white, the mean and the darkest and brightest tenth of it.
        private IEnumerator Brightness(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            var share = new int[256];
            Color32[] pixels = picture.GetPixels32();
            Destroy(picture);
            foreach (Color32 p in pixels) share[(p.r * 54 + p.g * 183 + p.b * 19) >> 8]++;
            float Tenth(int from, int step)
            {
                int left = pixels.Length / 10;
                double sum = 0;
                for (int i = from; left > 0; i += step)
                {
                    int n = Mathf.Min(left, share[i]);
                    sum += (double)n * i;
                    left -= n;
                }
                return (float)(sum / (pixels.Length / 10) / 2.55);
            }
            double all = 0;
            for (int i = 0; i < 256; i++) all += (double)share[i] * i;
            _bright = (float)(all / pixels.Length / 2.55);
            _darkest = Tenth(0, 1);
            Line($"Brightness of {name}: mean {_bright:0.0}, darkest tenth {_darkest:0.0}, brightest tenth {Tenth(255, -1):0.0} of 100; the street {CityNight.Light:0.000}, around {CityNight.Around:0.00}, the eye {SkyRig.Adaptation:+0.00;-0.00} stops, sky {CityNight.Overhead:0.00}");
        }

        /// <summary>
        /// The cost of the light of the lamps in the streets, the sky and the wet: the same picture with and without it by turns, so that
        /// the traffic and the rest of the machine weigh on both alike.
        /// </summary>
        private IEnumerator NightCost(string label)
        {
            var wall = new[] { new List<float>(4096), new List<float>(4096) };
            var gpu = new[] { new List<float>(4096), new List<float>(4096) };
            var timing = new FrameTiming[1];
            for (int turn = 0; turn < 20; turn++)
            {
                int side = turn & 1;
                CityNight.Shown = side == 1;
                yield return Seconds(0.4f);
                float end = Time.realtimeSinceStartup + 0.6f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    wall[side].Add(Time.unscaledDeltaTime * 1000f);
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) == 1 && timing[0].gpuFrameTime > 0) gpu[side].Add((float)timing[0].gpuFrameTime);
                }
            }
            CityNight.Shown = true;
            float Median(List<float> values)
            {
                values.Sort();
                return values.Count > 0 ? values[values.Count / 2] : 0f;
            }
            float without = Median(wall[0]), with = Median(wall[1]);
            Line($"Light of the lamps at {label}: median frame {with:0.00} ms with it, {without:0.00} ms without, {with - without:+0.00;-0.00} ms; GPU {Median(gpu[1]):0.00} ms with it, {Median(gpu[0]):0.00} ms without ({wall[1].Count} and {wall[0].Count} frames)");
        }

        // Places in the streets around the junction: a dark gap between houses that opens on a lit street, and a flat over one.
        private static bool FindAlley(GameController gc, out NightView outwards, out NightView inwards)
        {
            const float Out = 32f;
            StreetLightMap map = gc.CityNight.Streets.Map;
            float best = 0f, bx = 0f, bz = 0f, dx = 0f, dz = 0f;
            for (float x = 1160f; x < 1560f; x += 3f)
                for (float z = 6770f; z < 7170f; z += 3f)
                {
                    if (map.Inside(x, z)) continue;
                    float dark = gc.CityNight.Streets.At(gc.Session.World.Layout.Ground(x, z).ToUnity().ToWorld());
                    if (dark > 0.03f) continue;
                    for (int a = 0; a < 16; a++)
                    {
                        float ux = Mathf.Cos(a * Mathf.PI / 8f), uz = Mathf.Sin(a * Mathf.PI / 8f);
                        // Walls on both sides, and a way out ahead.
                        if (map.Open(x, z, x - uz * 7f, z + ux * 7f, 0f) || map.Open(x, z, x + uz * 7f, z - ux * 7f, 0f) || !map.Open(x, z, x + ux * Out, z + uz * Out, 0f)) continue;
                        float light = gc.CityNight.Streets.At(gc.Session.World.Layout.Ground(x + ux * Out, z + uz * Out).ToUnity().ToWorld()), worth = light / (0.01f + dark);
                        if (light < 0.1f || worth <= best) continue;
                        best = worth;
                        (bx, bz, dx, dz) = (x, z, ux, uz);
                    }
                }
            Vec3 On(float along) => new Vec3(bx + dx * along, 0f, bz + dz * along);
            outwards = new NightView("alley", On(0f), 1.7f, On(Out), 2.2f, 61f);
            inwards = new NightView("alley_from_the_street", On(Out - 6f), 1.7f, On(0f), 1.6f, 61f);
            return best > 0f;
        }

        private static WindowSite FindFlat(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            StreetLightMap map = gc.CityNight.Streets.Map;
            WindowSite found = default;
            float best = 0f;
            for (int cx = WorldLayout.ChunkOf(1360) - 1; cx <= WorldLayout.ChunkOf(1360) + 1; cx++)
                for (int cz = WorldLayout.ChunkOf(6970) - 1; cz <= WorldLayout.ChunkOf(6970) + 1; cz++)
                    foreach (PropPlacement b in layout.EnsureChunk(cx, cz).Blocks)
                    {
                        if (!BuildingPlans.IsCityBlock(b.Kind) || Mathf.Abs(b.Position.X - 1360f) > 160f || Mathf.Abs(b.Position.Z - 6970f) > 160f || BuildingPlans.ShapeOf(b).Floors < 4) continue;
                        PlacedPlan placed = BuildingPlans.PlaceCityBlock(b);
                        foreach (PlanWindow w in PlanWindows.On(placed.Plan, 2))
                        {
                            if (w.Fixed || w.Dress == WindowDress.BlindDown) continue;
                            PlanRoom room = placed.Plan.RoomAt(w.Floor, w.X - w.OutX * 0.6f, w.Z - w.OutZ * 0.6f);
                            if (room == null || !(room.Name.Contains("living") || room.Name.Contains("bedroom") || room.Name.Contains("kitchen"))) continue;
                            var site = new WindowSite(placed, w);
                            Vec3 wall = site.At(0f, 0f, 1.5f), street = site.At(0f, 0f, 14f);
                            if (!map.Open(wall.X, wall.Z, site.At(0f, 0f, 22f).X, site.At(0f, 0f, 22f).Z, 0f)) continue;
                            float light = gc.CityNight.Streets.At(layout.Ground(street.X, street.Z).ToUnity().ToWorld());
                            if (light <= best) continue;
                            best = light;
                            found = site;
                        }
                    }
            return found;
        }

        private IEnumerator NightStreetsScene(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            _sceneEnd += P(700f);
            LogRendering();
            Film(gc, true);
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            SkipTo(gc, 12.5);
            var middle = new List<NightView>
            {
                AtJunction("avenue", new Vector3(0f, 2.1f, -16f), new Vector3(0f, 16f, 78f)),
                AtJunction("junction", new Vector3(-5.2f, 4.4f, -7f), new Vector3(4f, 1.2f, 4f)),
                AtJunction("boulevard", new Vector3(3f, 1.72f, -12f), new Vector3(-18f, 7f, 52f))
            };
            foreach (NightView v in middle) yield return NightShot(gc, v.Name + "_noon", () => Aim(gc, v));
            Aim(gc, middle[0]);
            yield return MeasureFrames("the avenue at noon", 3f);

            SkipTo(gc, 21.0);
            yield return Until(() => gc.CityNight.Streets.Settled && CityNight.Overhead > 0f, 20f);
            Check(gc.CityNight.Streets.Settled, $"The light of {(gc.CityNight.Streets.Map != null ? gc.CityNight.Streets.Map.Lamps : 0)} lamps is worked out");
            if (!gc.CityNight.Streets.Settled) yield break;
            bool alley = FindAlley(gc, out NightView outwards, out NightView inwards);
            Check(alley, "There is a dark alley off a lit street");
            WindowSite flat = FindFlat(gc);
            Check(flat.Valid, "There is a flat over a lit street");

            foreach (string sky in new[] { "dry", "rain" })
            {
                if (sky == "rain")
                {
                    gc.Session.Weather.Hold(WeatherKind.Rain);
                    yield return Until(() => gc.Session.WeatherNow.Rain > 0.4f, 60f);
                    SkipTo(gc, 21.0);
                    gc.Wet.Settle();
                    gc.Mist.Settle();
                    yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
                }
                float lit = 0f;
                foreach (NightView v in middle)
                {
                    RemoveZombies(gc);
                    yield return NightShot(gc, v.Name + "_" + sky, () => Aim(gc, v), 2f);
                    lit = Mathf.Max(lit, _bright);
                    yield return NightCost($"the {v.Name}, {sky}");
                    yield return MeasureFrames($"the {v.Name} by night, {sky}", 3f);
                }
                if (sky == "rain") Check(gc.CityNight.Mirrors.Shown > 0, $"{gc.CityNight.Mirrors.Shown} lights are mirrored by the wet street");
                if (alley)
                {
                    yield return NightShot(gc, "alley_" + sky, () => Aim(gc, outwards), 2f);
                    Check(_bright < lit, $"An alley ({_bright:0.0}) is darker than a lit street ({lit:0.0})");
                    Check(_darkest > 0f || sky == "rain", $"but not black: its darkest tenth shows {_darkest:0.0}");
                    yield return NightShot(gc, "alley_from_the_street_" + sky, () => Aim(gc, inwards), 2f);
                }
                yield return Visit(gc, layout.Ground(1465, 7069).ToUnity(), "Northbridge market");
                var shops = new NightView("shops", new Vec3(1457f, 0f, 7064.1f), 1.8f, new Vec3(1464.5f, 0f, 7077.5f), 1.5f, 64f);
                yield return NightShot(gc, "shops_" + sky, () => Aim(gc, shops), 2f);
                yield return MeasureFrames($"the shops by night, {sky}", 3f);
                // The green with the most trees between the streets has no lamps of its own.
                yield return Visit(gc, layout.Ground(1252f, 6566f).ToUnity(), "the park");
                var green = new NightView("park", new Vec3(1246f, 0f, 6556f), 1.8f, new Vec3(1266f, 0f, 6608f), 4f, 61f);
                yield return NightShot(gc, "park_" + sky, () => Aim(gc, green), 2f);
                if (flat.Valid) yield return AtFlat(gc, flat, sky);
            }
            gc.Session.Weather.Hold(WeatherKind.Storm);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.95f, 60f);
            SkipTo(gc, 21.0);
            gc.Wet.Settle();
            gc.Mist.Settle();
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            yield return NightShot(gc, "avenue_storm", () => Aim(gc, middle[0]), 2f);
            yield return MeasureFrames("the avenue in a storm by night", 3f);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
            SkipTo(gc, 5.2);
            gc.Wet.Settle();
            gc.Mist.Settle();
            yield return NightShot(gc, "avenue_before_dawn", () => Aim(gc, middle[0]), 2f);
            Line($"Mist {gc.Mist.Thickness:0.0000} a metre");
            Film(gc, false);
        }

        private IEnumerator AtFlat(GameController gc, WindowSite flat, string sky)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vec3 room = flat.At(0f, 0.05f, -1.4f), below = flat.At(4f, 0f, 15f);
            string of = flat.Building.Plan.RoomAt(flat.Window.Floor, flat.Window.X - flat.Window.OutX * 0.6f, flat.Window.Z - flat.Window.OutZ * 0.6f)?.Name;
            yield return Visit(gc, layout.Ground(below.X, below.Z).ToUnity(), flat.Building.Plan.Name);
            yield return NightShot(gc, "flat_from_the_street_" + sky, () => Aim(gc, layout.Ground(below.X, below.Z).ToUnity() + Vector3.up * 1.7f, flat.At(0f, 1f, 0f).ToUnity(), 50f), 2f);
            gc.Player.Teleport(room.ToUnity());
            yield return Until(() => RoomLighting.Shows(flat.At(0f, 1.6f, -1.2f).ToUnity()), 20f);
            yield return Seconds(4f);
            Vec3 down = flat.At(-7f, 0f, 24f);
            yield return NightShot(gc, "street_from_the_flat_" + sky, () => Aim(gc, flat.At(0.25f, 1.55f, -1.2f).ToUnity(), layout.Ground(down.X, down.Z).ToUnity() + Vector3.up * 2f, 62f), 1f);
            Line($"The flat: {of} of {flat.Building.Plan.Name}");
        }

        /// <summary>The boulevard on every quality, and back on the one before.</summary>
        private IEnumerator NightQualities(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            _sceneEnd += P(120f);
            int before = QualitySettings.GetQualityLevel();
            Film(gc, true);
            gc.Session.Weather.Hold(WeatherKind.Rain);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.4f, 60f);
            SkipTo(gc, 21.0);
            gc.Wet.Settle();
            gc.Mist.Settle();
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            NightView v = AtJunction("boulevard", new Vector3(3f, 1.72f, -12f), new Vector3(-18f, 7f, 52f));
            for (int level = 0; level < 3; level++)
            {
                QualitySettings.SetQualityLevel(level, true);
                QualitySettings.vSyncCount = 0;
                yield return Seconds(2f);
                string name = QualitySettings.names[level].ToLowerInvariant();
                yield return NightShot(gc, "boulevard_rain_on_" + name, () => Aim(gc, v), 2f);
                Line($"{name}: {gc.CityNight.Mirrors.Shown} lights in the wet street, {gc.StreetLightsShining} real lamps");
                yield return MeasureFrames("the boulevard in the rain on " + name, 3f);
            }
            QualitySettings.SetQualityLevel(before, true);
            QualitySettings.vSyncCount = 0;
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
            gc.Wet.Settle();
            Film(gc, false);
        }

        /// <summary>The best hill around Northbridge to see it from.</summary>
        private static Vec3 NightHill(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vec3 centre = NorthbridgeJunction.Centre, hill = centre;
            float best = float.MinValue;
            for (int i = 0; i < 72; i++)
                for (float r = 1000f; r <= 1700f; r += 100f)
                {
                    float x = centre.X + Mathf.Sin(i * 5f * Mathf.Deg2Rad) * r, z = centre.Z + Mathf.Cos(i * 5f * Mathf.Deg2Rad) * r;
                    if (x < 200f || z < 200f || x > layout.Size - 200f || z > layout.Size - 200f || ((BasinWorld)layout.Chunks).Biome(x, z).City > 0.2f) continue;
                    float score = layout.MapHeightAt(x, z) - (r - 1000f) * 0.02f;
                    if (score <= best) continue;
                    best = score;
                    hill = new Vec3(x, 0f, z);
                }
            return hill;
        }

        private IEnumerator NightSkyline(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            _sceneEnd += P(240f);
            Film(gc, true);
            Vec3 centre = NorthbridgeJunction.Centre, hill = NightHill(gc);
            Vec3 coast = new Vec3(2296f, 0f, 2090f);
            foreach (var (name, at, up, look) in new[] { ("hill", hill, 14f, 45f), ("coast", coast, 1.8f, 120f) })
            {
                SkipTo(gc, 12.5);
                gc.Session.Weather.Hold(WeatherKind.Clear);
                yield return Visit(gc, layout.Ground(at.X, at.Z).ToUnity(), "the " + name);
                Line($"From the {name}: {Vec3.DistanceXZ(at, centre):0} m from the middle of Northbridge");
                SkipTo(gc, 21.5);
                void Look() => Aim(gc, layout.Ground(at.X, at.Z).ToUnity() + Vector3.up * up, layout.Ground(centre.X, centre.Z).ToUnity() + Vector3.up * look, 55f);
                foreach (var (sky, kind) in new[] { ("clear", WeatherKind.Clear), ("overcast", WeatherKind.Overcast), ("rain", WeatherKind.Rain) })
                {
                    gc.Session.Weather.Hold(kind);
                    yield return Until(() => kind == WeatherKind.Clear ? gc.Session.WeatherNow.Cloud < 0.3f : kind == WeatherKind.Rain ? gc.Session.WeatherNow.Rain > 0.4f : gc.Session.WeatherNow.Cloud > 0.75f, 60f);
                    SkipTo(gc, 21.5);
                    gc.Wet.Settle();
                    gc.Mist.Settle();
                    yield return NightShot(gc, name + "_" + sky, Look, 2.5f);
                    Line($"The sky from the {name}, {sky}: {gc.CityNight.Sky.Strongest:0.000} over the land, {gc.CityNight.Sky.Overhead:0.000} overhead; {gc.CityNight.Sky.Share:0%} of the light burns");
                    if (name == "hill") yield return SkyMeetsLand(gc, sky);
                }
                gc.Session.Weather.Hold(WeatherKind.Overcast);
                yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
                gc.Wet.Settle();
                gc.Mist.Settle();
                Func<Vector3, float> mains = CityLights.PowerAt;
                CityLights.PowerAt = _ => 0f;
                yield return NightShot(gc, name + "_overcast_without_power", Look, 4f);
                Check(gc.CityNight.Sky.Strongest < 0.002f, "Without power there is no light in the sky");
                CityLights.PowerAt = mains;
            }
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
            SkipTo(gc, 12.5);
            Film(gc, false);
        }

        private IEnumerator NightWithoutPower(GameController gc)
        {
            GameSession game = gc.Session;
            WorldLayout layout = game.World.Layout;
            if (!FreshOutbreak(gc)) yield break;
            _sceneEnd += P(420f);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            SkipTo(gc, 21.7);
            game.Creative.SetOutbreakDay(1);
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            Film(gc, true);
            NightView avenue = AtJunction("avenue", new Vector3(0f, 2.1f, -16f), new Vector3(0f, 16f, 78f)),
                boulevard = AtJunction("boulevard", new Vector3(3f, 1.72f, -12f), new Vector3(-18f, 7f, 52f)),
                junction = AtJunction("junction", new Vector3(-5.2f, 4.4f, -7f), new Vector3(4f, 1.2f, 4f));
            Vec3 here = new Vec3(1366f, 0f, 6950f);
            yield return NightShot(gc, "outage_1_before", () => Aim(gc, avenue), 2f);
            float with = _bright;

            // ---- a burning house while the power is on
            CityFire fire = null;
            if (Make(gc, CityEventKind.Fire))
            {
                fire = game.World.CityEvents.Fires.Last();
                void Burn()
                {
                    fire.Start = game.Now - 120;
                    fire.Until = game.Now + 600;
                    if (!game.World.CityEvents.Fires.Contains(fire)) game.World.CityEvents.Fires.Add(fire);
                }
                Burn();
                yield return Watch(gc, () => gc.CityEvents.Burning > 0, 30f);
                yield return Seconds(3f);
                FireView(gc, fire, 26f, out Vector3 eye, out Vector3 at);
                yield return NightShot(gc, "fire_with_power", () => Aim(gc, eye, at, 60f), 2f);
                yield return Over(gc);
                game.World.CityEvents.Fires.Clear();
            }

            // The kerbs of the avenue come back when the eye does.
            Aim(gc, avenue);
            yield return Seconds(2.5f);
            OpResult fail = game.Creative.FailPowerHere();
            Check(fail.Ok, fail.Message);
            yield return Watch(gc, () => game.MainsAt(here) < 0.7f, 30f);
            Aim(gc, avenue);
            yield return null;
            yield return Capture("citynight_outage_2_going");
            yield return Brightness("outage_2_going");
            yield return Watch(gc, () => game.MainsAt(here) <= 0f, 30f);
            yield return Seconds(1f);
            Aim(gc, avenue);
            yield return null;
            yield return Capture("citynight_outage_3_gone");
            yield return Brightness("outage_3_gone");
            Check(game.MainsAt(here) <= 0f && _bright < with, $"The power of the district is gone: the avenue shows {_bright:0.0} of {with:0.0}");
            Line($"{gc.CityNight.Sky.Share:0%} of the coast's light still burns");
            yield return Seconds(8f);
            yield return NightShot(gc, "outage_4_a_while_later", () => Aim(gc, avenue), 1f);

            // ---- all of it has fallen
            game.Creative.SetOutbreakDay(30);
            SkipTo(gc, 22);
            RemoveZombies(gc);
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            Check(gc.StreetLightsShining == 0, "Not a street lamp shines after the fall");
            foreach (var (sky, kind) in new[] { ("clear", WeatherKind.Clear), ("overcast", WeatherKind.Overcast) })
            {
                gc.Session.Weather.Hold(kind);
                yield return Until(() => kind == WeatherKind.Clear ? gc.Session.WeatherNow.Cloud < 0.3f : gc.Session.WeatherNow.Cloud > 0.75f, 60f);
                foreach (NightView v in new[] { avenue, junction, boulevard })
                {
                    RemoveZombies(gc);
                    yield return NightShot(gc, $"{v.Name}_fallen_{sky}", () => Aim(gc, v), 3f);
                }
            }
            yield return MeasureFrames("the boulevard after the fall", 3f);
            if (fire != null)
            {
                fire.Start = game.Now - 120;
                fire.Until = game.Now + 600;
                game.World.CityEvents.Fires.Add(fire);
                yield return Watch(gc, () => gc.CityEvents.Burning > 0, 30f);
                yield return Seconds(3f);
                foreach (float far in new[] { 26f, 60f })
                {
                    FireView(gc, fire, far, out Vector3 eye, out Vector3 at);
                    yield return NightShot(gc, far < 30f ? "fire_fallen" : "fire_fallen_street", () => Aim(gc, eye, at, 60f), 1.5f);
                }
                yield return MeasureFrames("a burning house after the fall", 3f);
                game.World.CityEvents.Fires.Clear();
            }
            gc.Session.Weather.Hold(WeatherKind.Clear);
            Film(gc, false);
        }
    }
}
