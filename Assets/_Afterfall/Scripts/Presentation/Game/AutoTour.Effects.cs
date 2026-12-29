using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What the eye has to do with: unexplored land in the strategic view, crowns between the camera and the survivor, and how much
    /// one sees from dusk to night at a settlement and in a wood, under a clear sky and in a storm, at every brightness setting.
    /// For the valley.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterEffectsScenes() => _scenes["effects"] = EffectsScene;

        private IEnumerator EffectsScene(GameController gc)
        {
            GameSession s = gc.Session;
            _sceneEnd += P(180f);
            SteadyBody(gc);
            RemoveZombies(gc);
            SkipTo(gc, 12.0);

            // ---- land nobody has seen
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(gc.Player.transform.position + new Vector3(140f, 0f, 60f), 0f);
            yield return Seconds(2f);
            float brightest = 0f;
            yield return BrightestPatch(v => brightest = v);
            Check(brightest < 0.05f, $"Nothing stands out of unexplored land in the strategic view (brightest patch {brightest:0.000})");
            yield return Capture("effects_01_strategic_unexplored");
            gc.CameraRig.Tactical.Focus(gc.Player.transform.position, 0f);
            yield return Seconds(1.5f);
            yield return Capture("effects_02_strategic_at_home");
            gc.SetTactical(false);
            yield return Seconds(1f);

            // ---- a tree between the camera and the survivor, and one the camera stands in
            Vec3 here = gc.Player.transform.position.ToSim();
            ResourceNodeState[] trees = s.World.ResourceNodes.Values.Where(n => n.DefId.StartsWith("tree_") && !n.Depleted)
                .OrderBy(n => Vec3.DistanceXZ(n.Position, here)).Take(3).ToArray();
            Check(trees.Length == 3, $"{trees.Length} trees near the start");
            for (int i = 0; i < trees.Length; i++)
            {
                Vector3 tree = trees[i].Position.ToUnity(), way = Quaternion.Euler(0f, i * 75f, 0f) * Vector3.forward;
                foreach (float before in new[] { 1.8f, 3.6f })
                {
                    Vector3 at = Ground(gc, tree + way * before);
                    StandAndLook(gc, at, at + way * 5f);
                    yield return Seconds(1.5f);
                    yield return Capture($"effects_{10 + i}_{(before < 2f ? "a_tree_behind_the_survivor" : "the_camera_in_a_crown")}");
                }
            }

            Settlement town = null;
            SkipTo(gc, 9.0);
            RemoveZombies(gc);
            yield return BuildSettlement(gc, t => town = t);
            if (town == null) yield break;
            RemoveZombies(gc);
            Check(!s.Player.Vitals.IsDead, "The survivor lived to see the settlement built");

            // ---- places in the wood by the settlement where the boughs hang down to the camera
            SkipTo(gc, 12.0);
            foreach ((Vector3 at, Vector3 look, string name) in new[]
            {
                (new Vector3(224f, 0f, 78.6f), new Vector3(227f, 0f, 86f), "pine"), (new Vector3(221f, 0f, 109f), new Vector3(227f, 0f, 133f), "birches"),
                (new Vector3(246f, 0f, 86f), new Vector3(245f, 0f, 95f), "at_the_edge"),
            })
            {
                StandAndLook(gc, Ground(gc, at), look);
                yield return Seconds(1.5f);
                yield return Capture($"effects_13_under_boughs_{name}");
            }

            // ---- how much one sees from dusk to night
            var ground = new Dictionary<(string Place, int Hour, WeatherKind Sky), float>();
            string[] places = { "settlement", "by_the_trees" };
            string[] hours = { "dusk_", "evening_", "" };
            for (int h = 0; h < hours.Length; h++)
            {
                SkipTo(gc, h == 0 ? 19.4 : h == 1 ? 20.0 : 22.0);
                foreach (WeatherKind sky in new[] { WeatherKind.Clear, WeatherKind.Overcast, WeatherKind.Storm })
                {
                    if (sky == WeatherKind.Overcast && h < 2) continue;
                    s.Weather.Hold(sky);
                    gc.Wet.Settle();
                    foreach (string place in places)
                    {
                        RemoveZombies(gc);
                        Vector3 tree = trees[0].Position.ToUnity();
                        if (place == places[0]) StandAndLook(gc, town.Site + new Vector3(-9f, 0f, -7f), town.Site);
                        else StandAndLook(gc, tree + new Vector3(-3f, 0f, -6f), tree);
                        yield return Seconds(place == places[0] ? 6f : 2f);
                        yield return Until(() => WeatherView.Flash < 0.01f, 5f);
                        float seen = 0f;
                        yield return GroundAhead(v => seen = v);
                        ground[(place, h, sky)] = seen;
                        string name = $"effects_{(place == places[0] ? 20 : 21)}_{place}_{hours[h]}{sky.ToString().ToLowerInvariant()}";
                        Check(seen >= 6.5f, $"{name}: the ground beside the survivor is not black (median {seen:0.0} of 255, at least 6.5)");
                        yield return Capture(name);
                        if (sky == WeatherKind.Clear && h == 2) Check(CloudShadows.Leave(gc.Player.transform.position) > 0.99f, $"{name}: no cloud shadow under the stars ({CloudShadows.Leave(gc.Player.transform.position):0.00} of the moon is left)");
                    }
                }
            }
            foreach (string place in places)
            {
                foreach (WeatherKind sky in new[] { WeatherKind.Clear, WeatherKind.Storm })
                {
                    float dusk = ground[(place, 0, sky)], evening = ground[(place, 1, sky)], night = ground[(place, 2, sky)];
                    // The moon that rises lights open ground; a storm has nothing that could make it lighter.
                    Check(dusk > evening * 0.8f && dusk > night * (sky == WeatherKind.Storm ? 0.9f : 0.6f), $"{place}, {sky}: dusk is no dark gap before the night ({dusk:0.0}, {evening:0.0}, {night:0.0} of 255)");
                }
                for (int h = 0; h < hours.Length; h++)
                    Check(ground[(place, h, WeatherKind.Storm)] < ground[(place, h, WeatherKind.Clear)] * 1.1f, $"{place}: a storm is no lighter than a clear sky at {(h == 0 ? "dusk" : h == 1 ? "eight" : "night")} ({ground[(place, h, WeatherKind.Storm)]:0.0} against {ground[(place, h, WeatherKind.Clear)]:0.0})");
                Check(ground[(place, 2, WeatherKind.Overcast)] < ground[(place, 2, WeatherKind.Clear)] * 1.1f, $"{place}: nor is an overcast one ({ground[(place, 2, WeatherKind.Overcast)]:0.0})");
            }
            // ---- the storm of that night is over, and the earth still wet
            RemoveZombies(gc);
            s.Weather.Hold(WeatherKind.Overcast);
            StandAndLook(gc, town.Site + new Vector3(-9f, 0f, -7f), town.Site);
            yield return Seconds(6f);
            float after = 0f;
            yield return GroundAhead(v => after = v);
            Check(gc.Wet.Film > 0.9f && after >= 6.5f, $"The ground does not go black when the rain is over ({after:0.0} of 255, {gc.Wet.Film:0.00} wet)");
            yield return Capture("effects_20_settlement_after_the_rain");

            RemoveZombies(gc);
            s.Weather.Hold(WeatherKind.Clear);
            gc.Wet.Settle();
            StandAndLook(gc, town.Site + new Vector3(-9f, 0f, -7f), town.Site);
            float chosen = gc.Settings.Brightness, last = 0f;
            foreach ((float value, string name) in new[] { (AppSettings.Darkest, "darkest"), (1f, "as_it_is"), (AppSettings.Brightest, "brightest") })
            {
                gc.Settings.Brightness = value;
                _boot.ApplySettings();
                yield return Seconds(value == AppSettings.Darkest ? 8f : 1.5f);
                float light = 0f;
                yield return LightOfTheMiddle(v => light = v);
                Check(light > last * 1.15f, $"Brightness {value:0.0} shows the settlement at night at {light:0.0000}");
                last = light;
                yield return Capture($"effects_22_brightness_{name}");
            }
            gc.Settings.Brightness = chosen;
            _boot.ApplySettings();

            // ---- the lamp's own post, a hand's breadth from its light
            Vector3 post = town.Lamp.Position.ToUnity(), arm = Quaternion.Euler(0f, town.Lamp.Yaw, 0f) * Vector3.forward;
            gc.Player.Rig.SetVisible(false);
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = false;
            Aim(gc, post + arm * 3.4f + Vector3.Cross(Vector3.up, arm) * 1.6f + Vector3.up * 1.6f, post + Vector3.up * 1.2f, 50f);
            yield return Seconds(1f);
            StructureView lamp = gc.Sync.StructureViewOf(town.Lamp.Id);
            Check(lamp != null && town.Lamp.Power.Powered, $"The lamp is lit ({town.Lamp.Power.Reason})");
            Light hung = lamp != null ? lamp.GetComponentsInChildren<Light>().OrderByDescending(l => l.range).First() : null;
            Check(hung != null && hung.type == LightType.Spot && hung.transform.forward.y < -0.99f, "Its hood lets the light out downwards only: the crowns above it stay dark");
            // Up to where the bulb begins to shine for itself.
            if (lamp != null) yield return NotBurntOut(gc, lamp, 1.8f, 0.05f, "effects_23_lamp_post", "The post of the electric lamp");
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = true;
            gc.Player.Rig.SetVisible(true);

            // The lamps, and what is set down by the settlement at night.
            yield return LampScene(gc, town);
            yield return FridgeScene(gc, town);
            yield return CookerScene(gc, town);
            yield return AmusementScene(gc, town);
            yield return SickbayScene(gc, town);
            yield return WorkshopScene(gc, town);
            yield return RaisedBedScene(gc, town);
        }

        /// <summary>How light the ground to the right of the survivor's legs is in the picture: the median of its pixels, 0 to 255. Drops and lit leaves do not count.</summary>
        private static IEnumerator GroundAhead(System.Action<float> take)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            int w = picture.width, h = picture.height;
            float[] light = picture.GetPixels(w * 48 / 100, h * 14 / 100, w * 14 / 100, h * 26 / 100).Select(c => (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) * 255f).OrderBy(v => v).ToArray();
            Destroy(picture);
            take(light[light.Length / 2]);
        }

        /// <summary>The lightest patch, a thirty-second of the picture wide, between the panels of the picture (linear, 0 to 1).</summary>
        private static IEnumerator BrightestPatch(System.Action<float> take)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            float most = 0f;
            int w = picture.width / 32, h = picture.height / 18;
            for (int y = 2; y < 15; y++)
                for (int x = 6; x < 25; x++)
                    most = Mathf.Max(most, picture.GetPixels(x * w, y * h, w, h).Average(c => c.linear.g));
            Destroy(picture);
            take(most);
        }
    }
}
