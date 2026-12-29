using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What wet ground may show at night: no more light than the shop before which it lies, and no window that is not there.</summary>
    public sealed partial class AutoTour
    {
        // The last picture, to ask it for the brightness of a place in the world: 0 to 255, below 0 where the place is out of sight.
        private Color32[] _pixels;
        private int _pixelsWide, _pixelsHigh;

        private IEnumerator TakePixels()
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            _pixels = picture.GetPixels32();
            _pixelsWide = picture.width;
            _pixelsHigh = picture.height;
            Destroy(picture);
        }

        private float ShownAt(Camera view, Vector3 at, bool hidden = false)
        {
            Vector3 p = view.WorldToViewportPoint(at);
            if (p.z < 1f || p.x < .01f || p.x > .99f || p.y < .01f || p.y > .99f || (!hidden && !Sees(view.transform.position, at))) return -1f;
            Color32 c = _pixels[(int)(p.y * _pixelsHigh) * _pixelsWide + (int)(p.x * _pixelsWide)];
            return c.r * .2126f + c.g * .7152f + c.b * .0722f;
        }

        // What one stands on there: the road, a kerb or the pavement, whichever lies on the land.
        private static Vector3 Trodden(WorldLayout layout, Vector3 at)
        {
            Vec3 world = at.ToSim();
            at.y = layout.Ground(world.X, world.Z).ToUnity().y;
            bool found = Physics.Raycast(at + Vector3.up * .6f, Vector3.down, out RaycastHit hit, 1f, ViewMask, QueryTriggerInteraction.Ignore);
            return (found ? hit.point : at) + Vector3.up * .04f;
        }

        // The mean of the brightest quarter: a streak or a lit shelf counts, a single letter does not.
        private static float BrightQuarter(List<float> values)
        {
            values.Sort();
            int n = Mathf.Max(1, values.Count / 4);
            float sum = 0f;
            for (int i = values.Count - n; i < values.Count; i++) sum += values[i];
            return sum / n;
        }

        // By the view and the shop: how bright the ground before it was while it was dry.
        private readonly Dictionary<(string, int, int), float> _dryGround = new Dictionary<(string, int, int), float>();

        /// <summary>
        /// The ground before each lit shop of the picture, on the way from its windows to the eye, against the windows themselves. A dry
        /// pavement under the lamps can be brighter than a dim shop; the rain must not make more of it.
        /// </summary>
        private IEnumerator GroundBeforeShops(GameController gc, string picture, bool wet)
        {
            yield return TakePixels();
            Camera view = gc.CameraRig.Camera;
            WorldLayout layout = gc.Session.World.Layout;
            Vector3 eye = view.transform.position;
            // The streaks of lamps, signals and fires lie over it and are brighter than any window.
            var streaks = new List<Vector2>();
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null) continue;
                foreach (StreetLamp lamp in field.Lamps)
                    if (lamp.Kind == LampKind.Post || lamp.Kind == LampKind.Stall) streaks.Add(Level(field.transform.position + lamp.Position - eye));
            }
            foreach (Glint g in WetMirrors.Others)
                if (g.Light.maxColorComponent > .01f) streaks.Add(Level(g.World.FromWorld() - eye));
            streaks.RemoveAll(s => s.magnitude > 90f);
            bool Streaked(Vector3 at)
            {
                Vector2 to = Level(at - eye);
                foreach (Vector2 s in streaks)
                    if (Vector2.Dot(s, to) > to.sqrMagnitude && Mathf.Abs(s.x * to.y - s.y * to.x) < .06f * s.magnitude * to.magnitude) return true;
                return false;
            }
            var front = new List<float>();
            var ground = new List<float>();
            float worst = 0f;
            string which = "";
            int shops = 0;
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null) continue;
                foreach (StreetLamp lamp in field.Lamps)
                {
                    if (lamp.Kind != LampKind.Shop || CityLights.LampStrength(lamp.Code) < .5f) continue;
                    // Its lamp hangs 2.3 m behind the glass, 2.95 m up.
                    Vector3 glass = field.transform.position + lamp.Position + lamp.Towards * 2.33f, along = Vector3.Cross(Vector3.up, lamp.Towards), way = Vector3.ProjectOnPlane(eye - glass, Vector3.up);
                    float far = way.magnitude;
                    if (far < 5f || far > 75f || Vector3.Dot(way, lamp.Towards) < .12f * far) continue;
                    way /= far;
                    front.Clear();
                    ground.Clear();
                    for (float x = .3f - lamp.Half; x <= lamp.Half - .29f; x += .7f)
                    {
                        // From the sill to the top of the letters.
                        for (float y = -2f; y <= .85f; y += .25f)
                        {
                            float shown = ShownAt(view, glass + along * x + Vector3.up * y);
                            if (shown >= 0f) front.Add(shown);
                        }
                        for (float t = 1.4f; t < Mathf.Min(24f, far - 2f); t += .5f)
                        {
                            Vector3 at = Trodden(layout, glass + along * x + way * t);
                            float shown = Streaked(at) ? -1f : ShownAt(view, at);
                            if (shown >= 0f) ground.Add(shown);
                        }
                    }
                    if (front.Count < 16 || ground.Count < 12) continue;
                    shops++;
                    Vector3 place = glass.ToWorld();
                    var key = (picture, Mathf.RoundToInt(place.x), Mathf.RoundToInt(place.z));
                    float windows = BrightQuarter(front), before = BrightQuarter(ground);
                    if (!wet) _dryGround[key] = before;
                    float dry = _dryGround.TryGetValue(key, out float d) ? d : 0f, share = before / Mathf.Max(1f, Mathf.Max(windows, dry));
                    if (share <= worst) continue;
                    worst = share;
                    which = $"at {key.Item2}, {key.Item3} the ground shows {before:0} of 255, the windows {windows:0}, the dry ground {dry:0}";
                }
            }
            if (shops == 0) Line($"No lit shop to compare with its ground in {picture}");
            else if (wet) Check(worst < 1.25f, $"The wet ground before none of the {shops} lit shops of {picture} outshines its windows: {which}");
            else Line($"The dry ground before {shops} lit shops of {picture}: {which}");
        }

        /// <summary>The lit shop nearest to a place, from across the street and as high as the camera behind a survivor: there its lamps shine back from the wet pavement.</summary>
        private static bool FindShopBefore(GameController gc, Vec3 near, out NightView close)
        {
            StreetLightMap map = gc.CityNight.Streets.Map;
            float best = 45f;
            close = default;
            foreach (LampField field in LampField.Loaded)
            {
                if (field.Lamps == null) continue;
                Vector3 chunk = field.transform.position.ToWorld();
                foreach (StreetLamp lamp in field.Lamps)
                {
                    if (lamp.Kind != LampKind.Shop || lamp.Colour == Shopfront.LobbyLight || CityLights.LampStrength(lamp.Code) < .5f) continue;
                    // Its lamp hangs 2.3 m behind the glass.
                    Vector3 glass = chunk + lamp.Position + lamp.Towards * 2.33f, eye = glass + lamp.Towards * 7.5f, foot = glass + lamp.Towards * 2.5f;
                    float far = Vec3.DistanceXZ(new Vec3(glass.x, 0f, glass.z), near);
                    if (far >= best || map.Inside(eye.x, eye.z) || !map.Open(eye.x, eye.z, glass.x, glass.z)) continue;
                    best = far;
                    close = new NightView("shop_close", new Vec3(eye.x, 0f, eye.z), 2.6f, new Vec3(foot.x, 0f, foot.z), .9f, 64f);
                }
            }
            return best < 45f;
        }

        private static Vector2 Level(Vector3 v) => new Vector2(v.x, v.z);

        // Of the road before the camera, place by place, how bright it is.
        private float[] _wetRoad;

        /// <summary>
        /// The road before the camera on the lowest quality, which mirrors no lamp: in the rain (first) and then dry. Its puddles may show
        /// sky and walls, but no place may be much brighter than the dry road: that would be the light of a window nobody has lit.
        /// </summary>
        private IEnumerator RoadOnLow(GameController gc, bool wet)
        {
            yield return TakePixels();
            Camera view = gc.CameraRig.Camera;
            WorldLayout layout = gc.Session.World.Layout;
            Vector3 eye = view.transform.position, ahead = Vector3.ProjectOnPlane(view.transform.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, ahead);
            const int rows = 116, columns = 151;
            const float step = .2f;
            var road = new float[rows * columns];
            Vector3 Place(int i) => Trodden(layout, eye + ahead * (3f + i / columns * step) + right * ((i % columns - columns / 2) * step));
            for (int i = 0; i < road.Length; i++)
            {
                Vector3 at = Place(i);
                Vec3 world = at.ToSim();
                // A car's lamps light the road and shine in it.
                bool car = false;
                foreach (StreetTraffic.Car near in gc.Session.Traffic.NearbyCars) car |= Vec3.DistanceXZ(near.Vehicle.Position, world) < 16f;
                road[i] = car ? -1f : ShownAt(view, at, hidden: true);
            }
            if (wet)
            {
                _wetRoad = road;
                yield break;
            }
            if (_wetRoad == null) yield break;
            int seen = 0, bright = 0;
            float most = 0f;
            for (int i = 0; i < road.Length; i++)
            {
                if (road[i] < 0f || _wetRoad[i] < 0f) continue;
                seen++;
                float more = _wetRoad[i] - road[i];
                // A lit window in the water shows 170 to 180 of 255; the film on a kerb and on white paint gleams with less.
                if (more < 50f || _wetRoad[i] < 150f || !Sees(eye, Place(i))) continue;
                bright++;
                most = Mathf.Max(most, more);
            }
            _wetRoad = null;
            if (seen < road.Length / 5) Line($"Cars stand on the road: only {seen} of its {road.Length} places could be compared on low");
            else Check(bright < seen * .001f, $"No puddle on low mirrors a lit window that is not there: {bright} of {seen} places of the road are much brighter in the rain, by at most {most:0} of 255");
        }
    }
}
