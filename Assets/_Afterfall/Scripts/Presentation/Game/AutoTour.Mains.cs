using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The city's power and water failing: one street from one place before, during and after the cut, and one tap before and after.
    public sealed partial class AutoTour
    {
        partial void RegisterMainsScenes() => _scenes["blackout"] = BlackoutScene;

        /// <summary>An outbreak at its first hour, with the creative tools at hand.</summary>
        private bool FreshOutbreak(GameController gc)
        {
            GameSession game = gc.Session;
            Unhurt(gc);
            if (game.Outbreak == null) Line(game.StartOutbreak(OutbreakMode.FirstDays).Message);
            Check(game.Outbreak != null, "There is an outbreak");
            if (game.Outbreak == null) return false;
            game.World.Settings.CityEvents = CityEventRate.Off;
            game.World.Outbreak.IncidentDone = true;
            game.Creative.EnableDeveloperTools();
            game.Creative.SetOutbreakDay(1);
            RemoveZombies(gc);
            return true;
        }

        private IEnumerator BlackoutScene(GameController gc)
        {
            GameSession game = gc.Session;
            if (!FreshOutbreak(gc)) yield break;
            SkipTo(gc, 21.7);
            game.Creative.SetOutbreakDay(1);
            Vec3 here = Avenue(game, 3, 30f, 5f);
            yield return gc.TeleportTo(here.ToUnity(), "Northbridge", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady, 30);
            Vec3 Here() => Avenue(game, 3, 30f, 5f);
            Vector3 Down() => Avenue(game, 1, 60f, 0f).ToUnity() + Vector3.up * 3f;
            StandAndLook(gc, Here().ToUnity(), Down());
            yield return Seconds(4f);
            Check(game.MainsAt(Here()) >= 1f && CityLights.Night > .8f, $"Night (dark {CityLights.Night:0.00}) and the power is on in {game.Outbreak.PlaceAt(here.X, here.Z).Name}");
            yield return Capture("blackout_street_hud");
            Film(gc, true);
            void Shot() => PlaceCamera(gc, Here().ToUnity() + Vector3.up * 4.2f, Down(), 62);
            Shot();
            yield return Seconds(1.5f);
            yield return Capture("blackout_1_before");
            yield return MeasureFrames("the avenue at night, power on", 6);

            // ---- a cut that passes
            var heard = new List<MainsChanged>();
            System.Action drop = game.Events.Subscribe<MainsChanged>(heard.Add).Dispose;
            OpResult cut = game.Creative.CutPowerHere();
            Check(cut.Ok, cut.Message);
            yield return Watch(gc, () => game.MainsAt(Here()) <= 0f, 20);
            double off = game.Now;
            Check(game.MainsAt(Here()) <= 0f, "The power went out");
            yield return Watch(gc, () => game.Now - off > 8, 25);
            Shot();
            yield return null;
            yield return Capture("blackout_2_during");
            int crossing = game.Traffic.Nearby.Count(d => Vec3.DistanceXZ(d.A, Here()) < 90);
            Line($"{crossing} crossings around stand without signals; {game.Traffic.NearbyCars.Count(c => c.OnDuty)} cars about");
            double hour = game.World.Clock.SecondsPerGameHour;
            yield return Watch(gc, () => game.MainsAt(Here()) >= 1f, (float)(hour * 1.2));
            Check(game.MainsAt(Here()) >= 1f, $"It came back after {(game.Now - off) / hour * 60:0} minutes of the clock");
            yield return Seconds(1f);
            Shot();
            yield return null;
            yield return Capture("blackout_3_back");

            // ---- and one that does not
            OpResult fail = game.Creative.FailPowerHere();
            Check(fail.Ok, fail.Message);
            yield return Watch(gc, () => game.MainsAt(Here()) <= 0f, 20);
            off = game.Now;
            yield return Watch(gc, () => game.Now - off > 6, 20);
            RemoveZombies(gc);
            SkipTo(gc, 22);
            yield return Watch(gc, () => false, 3);
            Shot();
            yield return null;
            Check(game.MainsAt(Here()) <= 0f, "A day later it is still dark");
            yield return Capture("blackout_4_after");
            yield return MeasureFrames("the avenue at night, power gone", 6);
            Line($"{heard.Count(e => !e.On && !e.Water)} cuts and {heard.Count(e => e.On)} returns were told");
            drop();
            Film(gc, false);
            StandAndLook(gc, Here().ToUnity(), Down());
            yield return Seconds(1.5f);
            yield return Capture("blackout_4_after_hud");

            yield return TapScene(gc);
        }

        /// <summary>A sink in a town house: what its tap gives while the water runs, and once it has stopped.</summary>
        private IEnumerator TapScene(GameController gc)
        {
            GameSession game = gc.Session;
            game.Creative.SetOutbreakDay(1);
            SkipTo(gc, 12);
            game.Creative.SetOutbreakDay(1);
            yield return gc.TeleportTo(new Vec3(980f, 0f, 3617f).ToUnity(), "Gullhaven", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady, 30);
            yield return Seconds(3f);
            Vector3 stand = default, tap = default;
            string found = null;
            bool Free(Vector3 at, out Vector3 floor)
            {
                floor = at;
                if (!Physics.Raycast(at + Vector3.up * .6f, Vector3.down, out RaycastHit hit, 1.2f, ViewMask, QueryTriggerInteraction.Ignore)) return false;
                floor = hit.point;
                return !Physics.CheckCapsule(floor + Vector3.up * .35f, floor + Vector3.up * 1.6f, .24f, ViewMask, QueryTriggerInteraction.Ignore);
            }
            var sinks = new List<(Vector3 At, float Yaw, string Name)>();
            foreach (var f in FindObjectsByType<FittingView>(FindObjectsSortMode.None))
                if (f.Kind == "sink") sinks.Add((f.FocusPoint, f.transform.eulerAngles.y, "a fitted sink"));
            foreach (var s in game.World.Structures.Values)
                if (s.DefId == "loot_sink" && Vec3.DistanceXZ(s.Position, game.Player.Position) < 160) sinks.Add((s.Position.ToUnity() + Vector3.up * .8f, s.Yaw, "a kitchen sink"));
            foreach ((Vector3 at, float yaw, string name) in sinks.OrderBy(s => (s.At - gc.Player.transform.position).sqrMagnitude))
            {
                // Right before it, or a little to one side.
                foreach (float turn in new[] { 0f, 20f, -20f, 40f, -40f })
                {
                    if (found != null) break;
                    Vector3 p = at + Quaternion.Euler(0f, yaw + turn, 0f) * Vector3.forward * 1.05f - Vector3.up * .8f;
                    if (!Free(p, out Vector3 floor) || Physics.Linecast(floor + Vector3.up * 1.5f, at + Vector3.up * .25f, out RaycastHit wall, ViewMask, QueryTriggerInteraction.Ignore) && wall.distance < .5f) continue;
                    stand = floor;
                    tap = at;
                    found = name;
                }
                if (found != null) break;
            }
            Check(found != null, $"{sinks.Count} sinks near; one can be used ({found})");
            if (found == null) yield break;
            Vec3 standing = (stand + Vector3.up * .05f).ToSim(), sink = tap.ToSim();
            yield return Regard(gc, standing, sink);
            yield return Seconds(1f);
            game.Player.Vitals.Thirst = 40f;
            yield return Watch(gc, () => gc.CurrentPrompt != null && gc.CurrentPrompt.Contains("tap"), 6);
            Line("Prompt with water: " + gc.CurrentPrompt);
            Check(game.UseOfTap(sink) == TapUse.Drink, $"The tap runs ({game.UseOfTap(sink)})");
            yield return Capture("blackout_tap_1_runs");
            OpResult drink = game.UseTap(sink);
            Check(drink.Ok && game.Player.Vitals.Thirst > 60f, $"{drink.Message} (thirst {game.Player.Vitals.Thirst:0})");
            OpResult dry = game.Creative.DrainTapsHere();
            Check(dry.Ok, dry.Message);
            yield return Watch(gc, () => game.TapsDry(sink), 20);
            RemoveZombies(gc);
            game.Player.Vitals.Thirst = 40f;
            SkipTo(gc, 12);
            yield return Regard(gc, standing, sink);
            yield return Seconds(1f);
            Line("Prompt without: " + gc.CurrentPrompt);
            Check(game.TapsDry(sink) && game.UseOfTap(sink) != TapUse.Drink, "The tap is dry");
            yield return Capture("blackout_tap_2_dry");
        }

        /// <summary>Stands somewhere and turns until a thing is in the middle of the picture: the camera looks over a shoulder.</summary>
        private static IEnumerator Regard(GameController gc, Vec3 standing, Vec3 thing)
        {
            gc.Player.Teleport(standing.ToUnity());
            Vector3 way = thing.ToUnity() - standing.ToUnity();
            gc.CameraRig.Look(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 35f);
            yield return Seconds(1f);
            for (int i = 0; i < 12; i++)
            {
                Vector3 d = thing.ToUnity() - gc.CameraRig.Camera.transform.position;
                gc.CameraRig.Look(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
                yield return Seconds(.12f);
            }
        }
    }
}
