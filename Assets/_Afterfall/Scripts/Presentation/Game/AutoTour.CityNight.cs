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

        // Of the last picture: its mean, its darkest tenth, and what lies to the left, to the right and at one's feet.
        private float _bright, _darkest, _sides;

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
            float worst = 1f, palest = 0f;
            // Beside the towers, where nothing stands before the sky.
            foreach (var (from, to) in new[] { (.04f, .12f), (.88f, .96f) })
            {
                float low = float.MaxValue, high = 0f, above = 0f;
                int rows = 0;
                for (int row = Mathf.RoundToInt(Row(-.7f)); row <= Row(0f); row++)
                {
                    float shown = Shown(row, from, to);
                    low = Mathf.Min(low, shown);
                    high = Mathf.Max(high, shown);
                }
                for (int row = Mathf.RoundToInt(Row(1f)); row <= Row(4f); row++, rows++) above += Shown(row, from, to);
                above = Mathf.Max(1f, above / Mathf.Max(1, rows));
                worst = Mathf.Min(worst, low / above);
                palest = Mathf.Max(palest, high / above);
            }
            Check(worst > .75f, $"The glow in the sky reaches down to the land, {name}: along the horizon {worst:0%} of what is above it");
            // The towers stand far within the haze, before the brightest of the sky: a little darker than it, no black cut-out.
            float towers = float.MaxValue, behind = 0f;
            int over = 0;
            for (int row = Mathf.RoundToInt(Row(.8f)); row <= Row(1.2f); row++) towers = Mathf.Min(towers, Shown(row, .42f, .53f));
            for (int row = Mathf.RoundToInt(Row(2.5f)); row <= Row(4f); row++, over++) behind += Shown(row, .42f, .53f);
            towers /= Mathf.Max(1f, behind / Mathf.Max(1, over));
            Check(towers > .85f, $"The towers of the city do not stand before its glow like a cut-out, {name}: {towers:0%} of the sky over them");
            Check(palest < 1.4f, $"The land does not lie before it as a pale slab, {name}: at most {palest:0%} of what is above it");
        }

        // The picture as it is shown: 0 black to 100 white, the mean and the darkest and brightest tenth of it.
        private IEnumerator Brightness(string name)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            var share = new int[256];
            Color32[] pixels = picture.GetPixels32();
            int width = picture.width, height = picture.height;
            Destroy(picture);
            double sides = 0;
            int beside = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 p = pixels[i];
                int light = (p.r * 54 + p.g * 183 + p.b * 19) >> 8, x = i % width, y = i / width;
                share[light]++;
                // The way ahead does not count: an alley ends in a bright street.
                if (y > height * 3 / 5 || (y > height / 4 && x > width / 4 && x < width * 3 / 4)) continue;
                sides += light;
                beside++;
            }
            _sides = (float)(sides / beside / 2.55);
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
            Line($"Brightness of {name}: mean {_bright:0.0}, darkest tenth {_darkest:0.0}, brightest tenth {Tenth(255, -1):0.0} of 100, ground and sides {_sides:0.0}; the street {CityNight.Light:0.000}, around {CityNight.Around:0.00}, the eye {SkyRig.Adaptation:+0.00;-0.00} stops, sky {CityNight.Overhead:0.00}");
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

        /// <summary>What the lit haze and the mirrored lamps cost each by itself where the camera stands.</summary>
        private IEnumerator WhatItCosts(string label)
        {
            var gpu = new[] { new List<float>(2048), new List<float>(2048), new List<float>(2048) };
            var timing = new FrameTiming[1];
            for (int turn = 0; turn < 18; turn++)
            {
                int part = turn % 3;
                CityNight.AirShown = part != 1;
                CityNight.WetShown = part != 2;
                yield return Seconds(0.4f);
                float end = Time.realtimeSinceStartup + 0.6f;
                while (Time.realtimeSinceStartup < end)
                {
                    yield return null;
                    FrameTimingManager.CaptureFrameTimings();
                    if (FrameTimingManager.GetLatestTimings(1, timing) == 1 && timing[0].gpuFrameTime > 0) gpu[part].Add((float)timing[0].gpuFrameTime);
                }
            }
            CityNight.AirShown = CityNight.WetShown = true;
            foreach (List<float> values in gpu) values.Sort();
            float Median(int part) => gpu[part].Count > 0 ? gpu[part][gpu[part].Count / 2] : 0f;
            Line($"GPU at {label}: {Median(0):0.00} ms, {Median(1):0.00} without the lit haze, {Median(2):0.00} without the mirrored lamps");
        }

        /// <summary>What the processor does for it each frame: two seconds of its work, without the pictures between.</summary>
        private void ProcessorCost(GameController gc, string label)
        {
            const int frames = 600;
            Camera view = gc.CameraRig.Camera;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int i = 0; i < frames; i++) gc.CityNight.Update(view.transform.position, view, 1f / 300f);
            Line($"The processor spends {watch.Elapsed.TotalMilliseconds / frames:0.000} ms a frame on it at {label}");
        }

        /// <summary>The same picture on the lowest quality, what else is to be looked at there, and back.</summary>
        private IEnumerator OnLow(GameController gc, string name, Action aim, Func<IEnumerator> more = null)
        {
            int before = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(0, true);
            QualitySettings.vSyncCount = 0;
            yield return Seconds(1.5f);
            yield return NightShot(gc, name + "_on_low", aim, 1.5f);
            if (more != null) yield return more();
            QualitySettings.SetQualityLevel(before, true);
            QualitySettings.vSyncCount = 0;
            yield return Seconds(1.5f);
        }

        /// <summary>The pavement of the city's middle from which most lit shops line the street; the lobbies of flats and hotels count little.</summary>
        private static bool FindShops(GameController gc, out NightView along)
        {
            StreetLightMap map = gc.CityNight.Streets.Map;
            var shops = new List<(Vector3 At, Vector3 Out, float Worth)>();
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null) continue;
                Vector3 chunk = field.transform.position.ToWorld();
                foreach (StreetLamp lamp in field.Lamps)
                    if (lamp.Kind == LampKind.Shop && lamp.Code >= .45f && Mathf.Abs(chunk.x + lamp.Position.x - 1360f) < 460f && Mathf.Abs(chunk.z + lamp.Position.z - 6970f) < 460f)
                        shops.Add((chunk + lamp.Position, lamp.Towards, lamp.Colour == Shopfront.LobbyLight ? .2f : 1f));
            }
            float best = 0f;
            Vector3 from = Vector3.zero, to = Vector3.zero;
            foreach (var (at, outward, _) in shops)
                foreach (float side in new[] { -1f, 1f })
                {
                    // The lamp hangs 2.3 m behind the glass.
                    Vector3 eye = at + outward * 6.2f, way = new Vector3(-outward.z, 0f, outward.x) * side;
                    if (map.Inside(eye.x, eye.z) || !map.Open(eye.x, eye.z, eye.x + way.x * 45f, eye.z + way.z * 45f, 0f)) continue;
                    float worth = 0f;
                    foreach (var (shop, front, kind) in shops)
                    {
                        Vector3 there = shop - eye;
                        float ahead = there.x * way.x + there.z * way.z, aside = Mathf.Abs(there.x * way.z - there.z * way.x);
                        if (ahead < 4f || ahead > 75f || aside > 22f) continue;
                        // Turned to whoever stands here, and nothing in between.
                        float turned = -(there.x * front.x + there.z * front.z) / Mathf.Max(1f, new Vector2(there.x, there.z).magnitude);
                        if (turned < .08f || !map.Open(eye.x, eye.z, shop.x + front.x * 3.4f, shop.z + front.z * 3.4f, 1f)) continue;
                        worth += kind * (.3f + turned) / (1f + ahead / 25f);
                    }
                    if (worth <= best) continue;
                    best = worth;
                    from = eye;
                    to = eye + way * 32f + outward * 5f;
                }
            along = new NightView("shops", new Vec3(from.x, 0f, from.z), 1.7f, new Vec3(to.x, 0f, to.z), 2.6f, 64f);
            return best > 0f;
        }

        /// <summary>
        /// A signal over the wet road from its own arm of the crossing, on red and on green. The road below it must turn from the one to
        /// the other.
        /// </summary>
        private IEnumerator SignalsInTheWet(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vector3 On(int arm, float along, float across, float up)
            {
                Vec3 p = NorthbridgeJunction.Point(arm, along, across);
                return layout.Ground(p.X, p.Z).ToUnity() + Vector3.up * up;
            }
            int best = 0;
            float most = -1f;
            for (int arm = 0; arm < 4; arm++)
            {
                Vector3 from = On(arm, 31f, -3.2f, 1.6f), head = On(arm, 10.6f, -6.62f, 3.4f);
                float worth = Openness(from, head, 50f) + (Sees(from, head) ? 2f : 0f);
                if (worth <= most) continue;
                most = worth;
                best = arm;
            }
            void Look() => Aim(gc, On(best, 31f, -3.2f, 1.6f), On(best, 10f, -5.4f, 1f), 50f);
            float red = 0f, green = 0f;
            foreach (NorthbridgeJunction.Light light in new[] { NorthbridgeJunction.Light.Red, NorthbridgeJunction.Light.Green })
            {
                NorthbridgeJunction.Light Now() => NorthbridgeJunction.Signal(best, gc.Session.World.Clock.ElapsedSeconds);
                Look();
                yield return Until(() => Now() != light, 60f);
                yield return Until(() => Now() == light, 60f);
                yield return NightShot(gc, light == NorthbridgeJunction.Light.Red ? "signal_red_rain" : "signal_green_rain", Look, .5f);
                yield return new WaitForEndOfFrame();
                Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
                // Where a still pool would show the head, and the road between there and the eye.
                Vector3 mirrored = On(best, 10.5f, -6.62f, light == NorthbridgeJunction.Light.Red ? -3.67f : -2.81f), at = gc.CameraRig.Camera.WorldToViewportPoint(mirrored);
                float sum = 0f;
                int count = 0;
                for (int y = Mathf.Max(0, (int)((at.y - .1f) * picture.height)); y < (at.y + .06f) * picture.height; y++)
                    for (int x = (int)((at.x - .012f) * picture.width); x < (at.x + .012f) * picture.width; x++, count++)
                    {
                        Color32 p = picture.GetPixel(x, y);
                        sum += p.r - p.g;
                    }
                Destroy(picture);
                if (light == NorthbridgeJunction.Light.Red) red = sum / Mathf.Max(1, count);
                else green = sum / Mathf.Max(1, count);
            }
            Check(red > green + 8f, $"The wet road takes the colour of its signal: red over green by {red:0} of 255 on red, by {green:0} on green");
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
            _sceneEnd += P(900f);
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

            float moonlit = 0f;
            var evening = new Dictionary<string, float>();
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
                float dimmest = float.MaxValue;
                foreach (NightView v in middle)
                {
                    RemoveZombies(gc);
                    yield return NightShot(gc, v.Name + "_" + sky, () => Aim(gc, v), 2f);
                    dimmest = Mathf.Min(dimmest, _sides);
                    if (sky == "dry") evening[v.Name] = _bright;
                    yield return NightCost($"the {v.Name}, {sky}");
                    yield return MeasureFrames($"the {v.Name} by night, {sky}", 3f);
                }
                if (sky == "rain")
                {
                    Check(gc.CityNight.Mirrors.Shown > 0, $"{gc.CityNight.Mirrors.Shown} lights are mirrored by the wet street");
                    yield return WhatItCosts("the boulevard in the rain");
                    ProcessorCost(gc, "the boulevard in the rain");
                    // The dearest place of all: the lamps of a whole avenue in the wet road right before the eye.
                    NightView kerb = AtJunction("kerb", new Vector3(-3.4f, 1.1f, 13.5f), new Vector3(-7.4f, .1f, 19f), 55f);
                    yield return NightShot(gc, "kerb_rain", () => Aim(gc, kerb), 2f);
                    yield return NightCost("a kerb, the wet road before the eye");
                    yield return WhatItCosts("a kerb in the rain");
                    yield return SignalsInTheWet(gc);
                }
                else yield return OnLow(gc, "avenue_dry", () => Aim(gc, middle[0]));
                if (alley)
                {
                    yield return NightShot(gc, "alley_" + sky, () => Aim(gc, outwards), 2f);
                    yield return GroundBeforeShops(gc, "alley", sky == "rain");
                    Check(_sides < dimmest * .85f, $"The walls and the ground of an alley ({_sides:0.0}) are darker than those of the dimmest lit street ({dimmest:0.0})");
                    if (sky == "dry")
                    {
                        moonlit = _sides;
                        Check(_darkest > 0f, $"but not black: its darkest tenth shows {_darkest:0.0}");
                        gc.Session.Weather.Hold(WeatherKind.Overcast);
                        yield return Until(() => gc.Session.WeatherNow.Cloud > .75f, 60f);
                        SkipTo(gc, 21.0);
                        yield return NightShot(gc, "alley_overcast", () => Aim(gc, outwards), 2f);
                        Check(_sides < moonlit * .93f && _sides > 1f, $"Without the moon one sees less of it ({_sides:0.0} against {moonlit:0.0}), but something");
                        gc.Session.Weather.Hold(WeatherKind.Clear);
                        yield return Until(() => gc.Session.WeatherNow.Cloud < .3f, 60f);
                        SkipTo(gc, 21.0);
                    }
                    yield return NightShot(gc, "alley_from_the_street_" + sky, () => Aim(gc, inwards), 2f);
                }
                // Before the stalls close.
                SkipTo(gc, 21.0);
                yield return Visit(gc, layout.Ground(1465, 7069).ToUnity(), "Northbridge market");
                var market = new NightView("market", new Vec3(1457f, 0f, 7064.1f), 1.8f, new Vec3(1464.5f, 0f, 7077.5f), 1.5f, 64f);
                yield return NightShot(gc, "market_" + sky, () => Aim(gc, market), 2f);
                yield return GroundBeforeShops(gc, "market", sky == "rain");
                // The common in Westcommon: benches and three lamps on a ring of trees.
                Vec3 Common(float yaw, float far) => new Vec3(857f, 0f, 7063f) + WorldGenerator.Rotate(new Vec3(0f, 0f, far), yaw);
                yield return Visit(gc, layout.Ground(Common(110f, 15f).X, Common(110f, 15f).Z).ToUnity(), "the park");
                var park = new NightView("park", Common(112f, 17.5f), 1.7f, Common(42f, 21.5f), 2.4f, 61f);
                yield return NightShot(gc, "park_" + sky, () => Aim(gc, park), 2f);
                // While the shops are open.
                SkipTo(gc, 19.85);
                yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
                yield return Until(() => gc.CityNight.Streets.Settled, 20f);
                if (FindShops(gc, out NightView shops))
                {
                    yield return Visit(gc, layout.Ground(shops.From.X, shops.From.Z).ToUnity(), "the shops");
                    SkipTo(gc, 19.9);
                    yield return NightShot(gc, "shops_" + sky, () => Aim(gc, shops), 2f);
                    yield return GroundBeforeShops(gc, "shops", sky == "rain");
                    if (FindShopBefore(gc, shops.From, out NightView close))
                    {
                        yield return NightShot(gc, "shop_close_" + sky, () => Aim(gc, close), 2f);
                        yield return GroundBeforeShops(gc, "shop_close", sky == "rain");
                        Aim(gc, shops);
                    }
                    yield return MeasureFrames($"the shops by night, {sky}", 3f);
                }
                else Check(false, "There is a street of shops");
                SkipTo(gc, 21.0);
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
            Vector3 strike = layout.Ground(1348f, 7110f).ToUnity();
            Aim(gc, middle[0]);
            Time.captureDeltaTime = 0.0125f;
            yield return null;
            gc.Session.Events.Publish(new LightningStruck(strike.ToSim(), Core.EntityId.None, false, 0f));
            yield return null;
            yield return null;
            Aim(gc, middle[0]);
            yield return Moment("citynight_avenue_lightning");
            Time.captureDeltaTime = 0f;
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
            // The moon stands high at one in the morning: the lamps still make the street, and it looks no more like day than in the evening.
            SkipTo(gc, 1.0);
            gc.Wet.Settle();
            gc.Mist.Settle();
            foreach (NightView v in middle)
            {
                yield return NightShot(gc, v.Name + "_late", () => Aim(gc, v), 2f);
                float before = evening[v.Name];
                Check(_bright < before * 1.03f && _bright > before * 0.45f, $"The {v.Name} at one in the morning ({_bright:0.0}) is no brighter than in the evening ({before:0.0}), and one still sees it");
            }
            SkipTo(gc, 5.45);
            gc.Wet.Settle();
            gc.Mist.Settle();
            yield return NightShot(gc, "avenue_before_dawn", () => Aim(gc, middle[0]), 2f);
            Line($"The hour {gc.Session.World.Clock.TimeOfDay01 * 24:0.00}, lamps {CityLights.Night:0.00}");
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
            // At the glass, and along the street to where it is brightest.
            Vec3 down = flat.At(0f, 0f, 14f);
            float light = -1f;
            foreach (float along in new[] { -26f, -20f, -14f, 14f, 20f, 26f })
                foreach (float outward in new[] { 7f, 11f, 15f })
                {
                    Vec3 p = flat.At(along, 0f, outward), glass = flat.At(0f, 0f, 1.5f);
                    if (!gc.CityNight.Streets.Map.Open(glass.X, glass.Z, p.X, p.Z, 0f)) continue;
                    float here = gc.CityNight.Streets.At(layout.Ground(p.X, p.Z).ToUnity().ToWorld());
                    if (here <= light) continue;
                    light = here;
                    down = p;
                }
            float middle = (flat.Window.Opening.Bottom + flat.Window.Opening.Top) * .5f;
            yield return NightShot(gc, "street_from_the_flat_" + sky, () => Aim(gc, flat.At(0f, middle + .25f, -.32f).ToUnity(), layout.Ground(down.X, down.Z).ToUnity() + Vector3.up, 62f), 1f);
            Line($"The flat: {of} of {flat.Building.Plan.Name}");
        }

        /// <summary>The boulevard in the rain on every quality, and back on the one before.</summary>
        private IEnumerator NightQualities(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            _sceneEnd += P(180f);
            int before = QualitySettings.GetQualityLevel();
            Film(gc, true);
            gc.Session.Weather.Hold(WeatherKind.Rain);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.4f, 60f);
            SkipTo(gc, 21.0);
            gc.Wet.Settle();
            gc.Mist.Settle();
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            NightView v = AtJunction("boulevard", new Vector3(3f, 1.72f, -12f), new Vector3(-18f, 7f, 52f));
            for (int level = 0; level < QualitySettings.names.Length; level++)
            {
                QualitySettings.SetQualityLevel(level, true);
                QualitySettings.vSyncCount = 0;
                yield return Seconds(2f);
                string name = QualitySettings.names[level].ToLowerInvariant();
                yield return NightShot(gc, "boulevard_rain_on_" + name, () => Aim(gc, v), 2f);
                if (level == 0) yield return RoadOnLow(gc, true);
                Line($"{name}: {gc.CityNight.Mirrors.Shown} lights in the wet street, {gc.StreetLightsShining} real lamps");
                yield return MeasureFrames("the boulevard in the rain on " + name, 3f);
            }
            QualitySettings.SetQualityLevel(before, true);
            QualitySettings.vSyncCount = 0;
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
            SkipTo(gc, 21.0);
            gc.Wet.Settle();
            gc.Mist.Settle();
            yield return OnLow(gc, "boulevard_dry", () => Aim(gc, v), () => RoadOnLow(gc, false));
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
            _sceneEnd += P(300f);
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
                    if (sky == "overcast") yield return OnLow(gc, name + "_overcast", Look, name == "hill" ? () => SkyMeetsLand(gc, "hill overcast on low") : (Func<IEnumerator>)null);
                }
                gc.Session.Weather.Hold(WeatherKind.Overcast);
                yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
                gc.Wet.Settle();
                gc.Mist.Settle();
                // Whoever begins a game out here has no map of any street yet, and sees the same far fronts.
                gc.CityNight.Streets.Forget();
                yield return null;
                Check(gc.CityNight.Streets.Map == null && Shader.GetGlobalVector("_AfterfallStreetBurning").x > 0f, "The foot of the far fronts is lit before any street here has been worked out");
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

        /// <summary>A place down the street of a burning house from which its flames and the fronts they light can be seen.</summary>
        private static void FireStreet(GameController gc, CityFire fire, out Vector3 eye, out Vector3 at)
        {
            Quaternion front = Quaternion.Euler(0f, fire.Yaw, 0f);
            Vector3 middle = fire.At.ToUnity(), before = middle + front * new Vector3(0f, fire.Size.Y - 3f, fire.Size.Z * .5f + 1f);
            at = middle + front * new Vector3(0f, fire.Size.Y * .55f, fire.Size.Z * .5f + 4f);
            eye = Ground(gc, middle + front * new Vector3(8f, 0f, fire.Size.Z * .5f + 26f)) + Vector3.up * 1.7f;
            float best = float.MinValue;
            for (float aside = -60f; aside <= 60f; aside += 5f)
                for (float far = 3f; far <= 42f; far += 3f)
                {
                    Vector3 p = Ground(gc, middle + front * new Vector3(aside, 0f, fire.Size.Z * .5f + far)) + Vector3.up * 1.7f;
                    float away = Flat(p - before).magnitude;
                    if (away < 30f || Physics.CheckSphere(p, 1.2f, ViewMask & ~(1 << Layers.Terrain), QueryTriggerInteraction.Ignore)) continue;
                    int seen = 0;
                    for (int k = -1; k <= 1; k++)
                        for (int up = 0; up < 2; up++)
                            if (Sees(p, before + front * new Vector3(k * fire.Size.X * .3f, -up * fire.Size.Y * .45f, 0f))) seen++;
                    // From the side, so that the street with its lit fronts runs past it.
                    float worth = seen + 2f * Openness(p, at, 60f) - Mathf.Abs(away - 44f) * .03f + Mathf.Min(1f, Mathf.Abs(aside) / 30f);
                    if (worth <= best) continue;
                    best = worth;
                    eye = p;
                }
        }

        private IEnumerator NightWithoutPower(GameController gc)
        {
            GameSession game = gc.Session;
            WorldLayout layout = game.World.Layout;
            if (!FreshOutbreak(gc)) yield break;
            _sceneEnd += P(480f);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            SkipTo(gc, 21.7);
            game.Creative.SetOutbreakDay(1);
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            Film(gc, true);
            NightView avenue = AtJunction("avenue", new Vector3(0f, 2.1f, -16f), new Vector3(0f, 16f, 78f)),
                boulevard = AtJunction("boulevard", new Vector3(3f, 1.72f, -12f), new Vector3(-18f, 7f, 52f)),
                junction = AtJunction("junction", new Vector3(-5.2f, 4.4f, -7f), new Vector3(4f, 1.2f, 4f));
            Vec3 here = new Vec3(1366f, 0f, 6950f);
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

            // ---- the last cut of the fall: the lamps go, come up once more half as bright, and stay out
            OpResult cut = game.Creative.CutPowerHere();
            Check(cut.Ok, cut.Message);
            // Once for whoever flees and what lies about by then, and once for the pictures: the sky is the same in all of them.
            RemoveZombies(gc);
            Aim(gc, avenue);
            yield return Watch(gc, () => game.MainsAt(here) <= 0f, 30f);
            yield return Seconds(8f);
            RemoveZombies(gc);
            game.Creative.CutPowerHere();
            Aim(gc, avenue);
            yield return Watch(gc, () => CityLights.Power(avenue.From.ToUnity().ToWorld()) > .99f, 5f);
            yield return Seconds(1.2f);
            gc.CityNight.Settle(gc.CameraRig.Camera.transform.position);
            Aim(gc, avenue);
            yield return Capture("citynight_outage_1_before");
            yield return Brightness("outage_1_before");
            float with = _bright;
            yield return Watch(gc, () => game.MainsAt(here) <= 0f, 30f);
            yield return Watch(gc, () => game.MainsAt(here) > 0f, 30f);
            yield return Seconds(1f);
            Aim(gc, avenue);
            yield return Capture("citynight_outage_2_going");
            yield return Brightness("outage_2_going");
            float going = _bright;
            yield return Watch(gc, () => game.MainsAt(here) <= 0f, 30f);
            yield return Seconds(1.2f);
            Aim(gc, avenue);
            yield return Capture("citynight_outage_3_gone");
            yield return Brightness("outage_3_gone");
            Check(game.MainsAt(here) <= 0f && _bright < going && going < with, $"The power of the district goes: the avenue shows {with:0.0}, {going:0.0} while the lamps flicker, then {_bright:0.0}");
            Line($"{gc.CityNight.Sky.Share:0%} of the coast's light still burns");
            yield return Seconds(8f);
            yield return NightShot(gc, "outage_4_a_while_later", () => Aim(gc, avenue), 1f);
            yield return OnLow(gc, "outage_4_a_while_later", () => Aim(gc, avenue));
            OpResult fail = game.Creative.FailPowerHere();
            Check(fail.Ok, fail.Message);
            yield return Watch(gc, () => game.MainsAt(here) <= 0f, 30f);
            Check(game.MainsAt(here) <= 0f, "Some hours later the power has failed for good");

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
                if (sky == "clear") yield return OnLow(gc, "avenue_fallen_clear", () => Aim(gc, avenue));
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
                    if (far > 30f) FireStreet(gc, fire, out eye, out at);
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
