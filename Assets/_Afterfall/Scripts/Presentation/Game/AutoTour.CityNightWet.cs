using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What wet ground may show at night: no more light than the shop before which it lies.</summary>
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
                    for (float x = -2.8f; x <= 2.8f; x += .7f)
                    {
                        // From the sill to the top of the letters.
                        for (float y = -2f; y <= .85f; y += .25f)
                        {
                            float shown = ShownAt(view, glass + along * x + Vector3.up * y);
                            if (shown >= 0f) front.Add(shown);
                        }
                        for (float t = 1.4f; t < Mathf.Min(16f, far - 2f); t += .5f)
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

        private static Vector2 Level(Vector3 v) => new Vector2(v.x, v.z);
    }
}
