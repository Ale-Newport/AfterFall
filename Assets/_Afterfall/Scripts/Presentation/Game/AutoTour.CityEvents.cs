using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation
{
    // Each event of the city as it is seen and heard, the smoke over the fallen districts, and the evacuation.
    public sealed partial class AutoTour
    {
        partial void RegisterCityEventsScenes()
        {
            _scenes["events"] = CityEventsScene;
            _scenes["fallensky"] = FallenSkyScene;
            _scenes["evacuation"] = EvacuationScene; // the last one: it ends the run
        }

        /// <summary>Begins an event, trying again where the first draw finds no place for it.</summary>
        private bool Make(GameController gc, CityEventKind kind)
        {
            OpResult r = default;
            for (int i = 0; i < 12; i++)
            {
                gc.Session.World.Clock.Advance(.4);
                r = gc.Session.Creative.MakeCityEvent(kind);
                if (r.Ok) break;
            }
            Check(r.Ok, $"{kind}: {r.Message}");
            return r.Ok;
        }

        private IEnumerator Over(GameController gc)
        {
            CityEvent e = gc.Session.World.CityEvents.Active;
            if (e != null && e.Kind != CityEventKind.Sirens) e.Until = gc.Session.Now;
            yield return Watch(gc, () => gc.Session.World.CityEvents.Active == null, 90);
            Check(gc.Session.World.CityEvents.Active == null, "It is over");
            RemoveZombies(gc);
        }

        private IEnumerator CityEventsScene(GameController gc)
        {
            GameSession game = gc.Session;
            if (!FreshOutbreak(gc)) yield break;
            SkipTo(gc, 13);
            game.Creative.SetOutbreakDay(1);
            Vec3 Here() => Avenue(game, 3, 14f, 5f);
            Vector3 Down() => Avenue(game, 1, 60f, 0f).ToUnity() + Vector3.up * 2f;
            yield return gc.TeleportTo(Here().ToUnity(), "Northbridge", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady, 30);
            StandAndLook(gc, Here().ToUnity(), Down());
            yield return Seconds(2f);

            // ---- the buttons that make all of this
            gc.Ui.ToggleCreativePanel();
            yield return Seconds(.4f);
            if (gc.Ui.CurrentWindow is CreativePanel panel)
            {
                panel.ShowWorld();
                yield return Seconds(1f);
                VisualElement last = panel.Root.Query<Button>().Where(b => b.text == "Last bus").First();
                Check(last != null, "The panel can make the city fail");
                for (VisualElement up = last; up != null; up = up.parent)
                    if (up is ScrollView list) list.ScrollTo(last);
                yield return Seconds(.4f);
                Check(last != null && last.worldBound.yMax <= panel.Root.worldBound.yMax, "The last row of the panel lies inside it");
                yield return Capture("events_creative_panel");
            }
            gc.Ui.CloseWindow();

            // ---- a helicopter by day
            if (Make(gc, CityEventKind.Helicopter))
            {
                CityEvent e = game.World.CityEvents.Active;
                yield return Watch(gc, () => gc.CityEvents.Craft != null && Vector3.Distance(gc.CityEvents.Craft.position, gc.Player.transform.position) < 170f, 60);
                Transform craft = gc.CityEvents.Craft;
                Check(craft != null, $"The helicopter is here ({e.Height:0} m)");
                if (craft != null)
                {
                    yield return InSight(gc, "the helicopter", () => craft != null ? craft.position : (Vector3?)null, 170f, .75f, 45f);
                    yield return Capture("events_helicopter_hud");
                    Film(gc, true);
                    Vector3 eye = Lookout(gc, Here().ToUnity(), craft.position, 26f, 2.5f);
                    for (int i = 0; i < 40 && !Sees(eye, craft.position); i++) yield return Seconds(.4f);
                    PlaceCamera(gc, eye, craft.position, 30);
                    yield return Capture("events_helicopter_day");
                    PlaceCamera(gc, craft.position + craft.forward * 9f + craft.right * 5f + Vector3.up * 1.5f, craft.position, 50);
                    yield return Capture("events_helicopter_close");
                    yield return MeasureFrames("the avenue with a helicopter", 5);
                    Film(gc, false);
                }
                yield return Over(gc);
            }

            // ---- a house on fire by day, from the street, from afar, and by night
            CityFire fire = null;
            if (Make(gc, CityEventKind.Fire))
            {
                fire = game.World.CityEvents.Fires.Last();
                yield return Watch(gc, () => game.Now - fire.Start > 55 && gc.CityEvents.Burning > 0, 90);
                Check(gc.CityEvents.Burning > 0, $"The house burns, {Vec3.DistanceXZ(fire.At, game.Player.Position):0} m away, {fire.Size.Y:0} m high");
                Film(gc, true);
                foreach (float far in new[] { 26f, 75f })
                {
                    FireView(gc, fire, far, out Vector3 eye, out Vector3 at);
                    PlaceCamera(gc, eye, at, 60);
                    yield return Seconds(1.2f);
                    yield return Capture(far < 30f ? "events_fire_day" : "events_fire_day_street");
                }
                yield return MeasureFrames("before a burning house", 5);
                Vector3 over = fire.At.ToUnity() + Vector3.up * (fire.Size.Y + 22f), from = Lookout(gc, fire.At.ToUnity(), over, 210f, 2f, 120f);
                PlaceCamera(gc, from, over - Vector3.up * 12f, 60);
                yield return Seconds(1f);
                yield return Capture("events_fire_day_from_afar");
                Film(gc, false);
                yield return Over(gc);
            }

            // ---- what is only heard
            foreach (CityEventKind kind in new[] { CityEventKind.Gunfire, CityEventKind.Scream })
            {
                StandAndLook(gc, Here().ToUnity(), Down());
                if (!Make(gc, kind)) continue;
                yield return Seconds(.8f);
                yield return Capture("events_" + kind.ToString().ToLowerInvariant() + "_hud");
                yield return Over(gc);
            }

            // ---- by night
            SkipTo(gc, 22);
            game.Creative.SetOutbreakDay(1);
            yield return Seconds(2f);
            if (fire != null)
            {
                fire.Start = game.Now - 120;
                fire.Until = game.Now + 600;
                if (!game.World.CityEvents.Fires.Contains(fire)) game.World.CityEvents.Fires.Add(fire);
                yield return Seconds(1f);
                Film(gc, true);
                FireView(gc, fire, 26f, out Vector3 eye, out Vector3 at);
                PlaceCamera(gc, eye, at, 60);
                yield return Seconds(1f);
                yield return Capture("events_fire_night");
                Vector3 over = fire.At.ToUnity() + Vector3.up * (fire.Size.Y + 22f), from = Lookout(gc, fire.At.ToUnity(), over, 210f, 2f, 120f);
                PlaceCamera(gc, from, over - Vector3.up * 12f, 60);
                yield return Seconds(1f);
                yield return Capture("events_fire_night_from_afar");
                Film(gc, false);
                game.World.CityEvents.Fires.Clear();
            }

            StandAndLook(gc, Here().ToUnity(), Down());
            if (Make(gc, CityEventKind.Transformer))
            {
                CityEvent e = game.World.CityEvents.Active;
                Film(gc, true);
                // Once more for the camera: the pole stands where it went up.
                gc.CityEvents.Blast(e.At.ToUnity());
                yield return null;
                Vector3 at = gc.CityEvents.Can - Vector3.up * .6f;
                Vector3 eye = EyeFor(gc, at, 15f, 1.8f, float.NaN, 58f);
                PlaceCamera(gc, eye, at, 58);
                yield return Seconds(.4f);
                int thrown = gc.Fires.Sparks.Thrown;
                gc.CityEvents.Blast(e.At.ToUnity());
                yield return null;
                yield return Capture("events_transformer_1");
                yield return Seconds(.35f);
                yield return Capture("events_transformer_2");
                Check(Sees(eye, gc.CityEvents.Can) && gc.Fires.Sparks.Thrown > thrown, "The transformer on its pole throws sparks in plain sight");
                yield return Seconds(4f);
                yield return Capture("events_transformer_3_burns");
                Film(gc, false);
                yield return Over(gc);
            }

            if (Make(gc, CityEventKind.Sirens))
            {
                StreetTraffic.Car Lead() => game.Traffic.Sirens.Count > 0 ? game.Traffic.Sirens[0] : null;
                float nearest = float.MaxValue;
                yield return Watch(gc, () =>
                {
                    if (Lead() == null) return true;
                    float d = Vec3.DistanceXZ(Lead().Vehicle.Position, game.Player.Position);
                    bool past = d > nearest + 3f || d < 45f;
                    nearest = Mathf.Min(nearest, d);
                    return past;
                }, 90);
                Check(Lead() != null, $"Emergency vehicles on the road, {nearest:0} m away at the nearest");
                if (Lead() != null)
                {
                    // Over its roof: a line to its middle ends in its own bodywork.
                    Vector3 Roof() => Lead().Vehicle.Position.ToUnity() + Vector3.up * (game.Content.Vehicle(Lead().Vehicle.DefId).SizeY + .25f);
                    // On the sidewalk down the road it comes along: where the survivor stood there may be a house between.
                    void Await()
                    {
                        Quaternion way = Quaternion.Euler(0f, Lead().Vehicle.Yaw, 0f);
                        Vector3 roof = Roof();
                        StandAndLook(gc, Ground(gc, roof + way * new Vector3(5.5f, 0f, 32f)), roof - Vector3.up, 12f);
                    }
                    yield return InSight(gc, "the emergency vehicle", () => Lead() != null ? Roof() : (Vector3?)null, 75f, 1f, 30f, Await);
                    yield return Capture("events_sirens_hud");
                    Film(gc, true);
                    for (int i = 1; i <= 2 && Lead() != null; i++)
                    {
                        // From before it, past the posts and the cars that have pulled over.
                        Vector3 roof = Roof();
                        PlaceCamera(gc, EyeFor(gc, roof, 15f, 1.9f, Lead().Vehicle.Yaw + 20f, 55f), roof - Vector3.up * .7f, 55);
                        yield return Capture("events_sirens_" + i);
                        yield return Seconds(1.5f);
                    }
                    Film(gc, false);
                }
                yield return Over(gc);
            }

            StandAndLook(gc, Here().ToUnity(), Down());
            if (Make(gc, CityEventKind.Helicopter))
            {
                yield return Watch(gc, () => gc.CityEvents.Craft != null && Vector3.Distance(gc.CityEvents.Craft.position, gc.Player.transform.position) < 150f, 60);
                Film(gc, true);
                Transform craft = gc.CityEvents.Craft;
                if (craft != null)
                {
                    Vector3 eye = Lookout(gc, Here().ToUnity(), craft.position, 40f, 2.5f);
                    for (int i = 0; i < 40 && !Sees(eye, craft.position); i++) yield return Seconds(.4f);
                    PlaceCamera(gc, eye, Vector3.Lerp(craft.position, gc.CityEvents.Spot, .3f), 62);
                    yield return Capture("events_searchlight_street");
                    // From a street near the light on the ground, once it falls on one.
                    bool Lit(out Vector3 p)
                    {
                        Vector3 spot = gc.CityEvents.Spot + Vector3.up * .6f;
                        for (int a = 0; a < 16; a++)
                        {
                            p = Ground(gc, spot + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * 34f) + Vector3.up * 1.7f;
                            if (!Physics.CheckSphere(p, .5f, ViewMask, QueryTriggerInteraction.Ignore) && Sees(p, spot) && Sees(p, craft.position)) return true;
                        }
                        p = default;
                        return false;
                    }
                    Vector3 near = default;
                    for (int i = 0; i < 60 && !Lit(out near); i++) yield return Seconds(.35f);
                    Check(near != default, "The searchlight falls on a street");
                    if (near != default)
                    {
                        PlaceCamera(gc, near, Vector3.Lerp(gc.CityEvents.Spot, craft.position, .22f), 75);
                        yield return Capture("events_searchlight_ground");
                    }
                    PlaceCamera(gc, craft.position + Vector3.up * 14f - craft.forward * 26f, Vector3.Lerp(craft.position, gc.CityEvents.Spot, .5f), 62);
                    yield return Capture("events_searchlight_above");
                }
                Film(gc, false);
                yield return Over(gc);
            }

            // ---- a bell, where there is a church
            SkipTo(gc, 13);
            game.Creative.SetOutbreakDay(1);
            yield return gc.TeleportTo(new Vec3(977f, 0f, 3617f).ToUnity(), "Gullhaven", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady, 30);
            if (Make(gc, CityEventKind.Bell))
            {
                CityEvent e = game.World.CityEvents.Active;
                Vector3 way = e.At.ToUnity() - gc.Player.transform.position;
                gc.CameraRig.Look(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 2f);
                yield return Seconds(.8f);
                yield return Capture("events_bell_hud");
                yield return Over(gc);
            }
        }

        /// <summary>
        /// Turns the survivor's view after something that moves until it can be seen from there, or for <paramref name="seconds"/>;
        /// what it finds then is said, so that a picture without its subject is not taken for a fault of the game. With
        /// <paramref name="stand"/> the survivor goes to meet it first, and once more every few seconds while it stays out of sight.
        /// </summary>
        private IEnumerator InSight(GameController gc, string what, System.Func<Vector3?> subject, float within, float lift, float seconds, System.Action stand = null)
        {
            float end = Time.realtimeSinceStartup + P(seconds), seen = 0f, moves = 0f;
            float far = 0f;
            while (Time.realtimeSinceStartup < end && seen < .5f)
            {
                if (!(subject() is Vector3 at)) break;
                if (stand != null && seen <= 0f && Time.realtimeSinceStartup >= moves)
                {
                    stand();
                    moves = Time.realtimeSinceStartup + P(4f);
                }
                Vector3 d = at - gc.Player.transform.position;
                gc.CameraRig.Look(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg * lift);
                gc.Session.Player.Vitals.Health = 100;
                yield return null;
                Transform eye = gc.CameraRig.Camera.transform;
                far = d.magnitude;
                Vector3 inView = gc.CameraRig.Camera.WorldToViewportPoint(at);
                bool shown = far < within && inView.z > 0f && inView.x > .1f && inView.x < .9f && inView.y > .1f && inView.y < .95f && Sees(eye.position, at);
                seen = shown ? seen + Time.unscaledDeltaTime : 0f;
            }
            Line(seen >= .5f ? $"In sight: {what}, {far:0} m away" : $"NOT IN SIGHT within {seconds:0} s: {what}; the next picture shows the street without it");
        }

        /// <summary>Someone's eyes within a few steps of a place, where nothing for <paramref name="room"/> metres around the line hides a point in the sky.</summary>
        private static Vector3 Lookout(GameController gc, Vector3 near, Vector3 point, float within, float room, float from = 0f)
        {
            Vector3 best = near + Vector3.up * 1.7f;
            float most = float.MinValue;
            for (float r = from; r <= within; r += from > 0f ? 18f : 6f)
                for (int a = 0; a < (r > 0f ? 16 : 1); a++)
                {
                    Vector3 p = Ground(gc, near + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r) + Vector3.up * 1.7f, way = point - p;
                    if (Physics.CheckSphere(p, .5f, ViewMask, QueryTriggerInteraction.Ignore)) continue;
                    Vector3 to = way.normalized;
                    float free = Physics.SphereCast(p + to * (room + .5f), room, to, out RaycastHit hit, way.magnitude, ViewMask, QueryTriggerInteraction.Ignore) ? hit.distance / way.magnitude : 1f;
                    float worth = free + .3f * Openness(p, point, 55f) - r * .002f + (Sees(p, point) ? 1f : 0f);
                    if (worth <= most) continue;
                    most = worth;
                    best = p;
                }
            return best;
        }

        /// <summary>A place in the street before a burning house from which its front can be seen.</summary>
        private static void FireView(GameController gc, CityFire fire, float far, out Vector3 eye, out Vector3 at)
        {
            Quaternion front = Quaternion.Euler(0f, fire.Yaw, 0f);
            Vector3 middle = fire.At.ToUnity();
            at = middle + Vector3.up * (fire.Size.Y * (far < 30f ? .62f : .8f));
            eye = Ground(gc, middle + front * new Vector3(6f, 0f, fire.Size.Z * .5f + far)) + Vector3.up * 1.7f;
            float best = -1f;
            Vector3 face = middle + front * new Vector3(0f, fire.Size.Y - 2f, fire.Size.Z * .5f + .6f);
            for (int side = -4; side <= 4; side++)
                foreach (float k in new[] { 1f, .8f, .6f })
                {
                    Vector3 p = Ground(gc, middle + front * new Vector3(side * far * .22f, 0f, fire.Size.Z * .5f + far * k)) + Vector3.up * 1.7f;
                    if (Physics.CheckSphere(p, .5f, ViewMask, QueryTriggerInteraction.Ignore) || !Sees(p, face)) continue;
                    float worth = k + Openness(p, at, 60f) - .04f * Mathf.Abs(side - 1);
                    if (worth <= best) continue;
                    best = worth;
                    eye = p;
                }
        }

        // ------------------------------------------------------------------ the sky over what has fallen

        private IEnumerator FallenSkyScene(GameController gc)
        {
            GameSession game = gc.Session;
            if (!FreshOutbreak(gc)) yield break;
            // From a port that still stands towards the city that has gone.
            yield return gc.TeleportTo(new Vec3(980f, 0f, 3617f).ToUnity(), "Gullhaven", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady, 30);
            SkipTo(gc, 14);
            game.Creative.SetOutbreakDay(3);
            yield return Seconds(2.5f);
            Vector3 north = new Vector3(.11f, 0f, 1f).normalized, eye = Overlook(gc, new Vec3(980f, 0f, 3720f), north, 260f);
            Film(gc, true);
            void Look() => PlaceCamera(gc, eye, eye + north * 100f + Vector3.up * 7f, 60);
            Look();
            yield return Seconds(1.5f);
            Line($"{gc.CityEvents.Columns} columns of smoke, haze {FallenSky.Haze:0.00}");
            Check(gc.CityEvents.Columns > 0, "Smoke stands over the fallen districts");
            yield return Capture("sky_smoke_day");
            yield return MeasureFrames("columns of smoke on the horizon", 5);
            Film(gc, false);
            SkipTo(gc, 22);
            game.Creative.SetOutbreakDay(3);
            yield return Seconds(2f);
            Film(gc, true);
            Look();
            yield return Seconds(1f);
            yield return Capture("sky_glow_night");
            Film(gc, false);

            // In the streets of the place itself, before and after.
            SkipTo(gc, 14);
            game.Creative.SetOutbreakDay(1);
            Vec3 Here() => Avenue(game, 3, 14f, 5f);
            yield return gc.TeleportTo(Here().ToUnity(), "Northbridge", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady, 30);
            void Street() => PlaceCamera(gc, Here().ToUnity() + Vector3.up * 4f, Avenue(game, 1, 60f, 0f).ToUnity() + Vector3.up * 5f, 62);
            foreach ((string name, double hour, int day) in new[] { ("sky_street_day_1_calm", 14.0, 1), ("sky_street_day_2_fallen", 14.0, 4), ("sky_street_night_fallen", 22.0, 4) })
            {
                SkipTo(gc, hour);
                game.Creative.SetOutbreakDay(day);
                RemoveZombies(gc);
                float settle = Time.realtimeSinceStartup;
                yield return Watch(gc, () => Time.realtimeSinceStartup - settle > P(11f), 14);
                Film(gc, true);
                Street();
                yield return Seconds(.6f);
                Line($"{name}: haze {FallenSky.Haze:0.00}, {gc.CityEvents.Columns} columns, fog {RenderSettings.fogDensity:0.0000}");
                yield return Capture(name);
                Film(gc, false);
            }
        }

        /// <summary>Somewhere near a place, at the height of someone's eyes, from where one sees far in a direction.</summary>
        private static Vector3 Overlook(GameController gc, Vec3 near, Vector3 way, float reach)
        {
            Vector3 middle = near.ToUnity(), best = Ground(gc, middle) + Vector3.up * 1.7f;
            float most = -1f;
            for (int x = -6; x <= 6; x++)
                for (int z = -6; z <= 6; z++)
                {
                    Vector3 p = Ground(gc, middle + new Vector3(x * 18f, 0f, z * 18f)) + Vector3.up * 1.7f;
                    if (Physics.CheckSphere(p, .6f, ViewMask, QueryTriggerInteraction.Ignore)) continue;
                    float open = 0f;
                    for (int a = -4; a <= 4; a++)
                    {
                        Vector3 d = Quaternion.Euler(0f, a * 7f, 0f) * way + Vector3.up * .035f;
                        open += Physics.Raycast(p, d, out RaycastHit hit, reach, ViewMask, QueryTriggerInteraction.Ignore) ? hit.distance / reach : 1f;
                    }
                    open += 5f * Openness(p, p + way * 60f, 60f);
                    if (open <= most) continue;
                    most = open;
                    best = p;
                }
            return best;
        }

        // ------------------------------------------------------------------ the evacuation

        private IEnumerator EvacuationScene(GameController gc)
        {
            GameSession game = gc.Session;
            if (!FreshOutbreak(gc)) yield break;
            EvacuationPost post = game.EvacuationPosts.FirstOrDefault(p => p.Name == "Northbridge");
            Check(post != null, $"{game.EvacuationPosts.Count} posts: " + string.Join(", ", game.EvacuationPosts.Select(p => $"{p.Name} {p.OpensAt:0.0}-{p.LeavesAt:0.0}")));
            if (post == null) yield break;
            SkipTo(gc, 13);
            game.Creative.SetOutbreakDay(1);
            // Another scene may have been past it.
            EvacuationState known = game.World.Evacuation;
            foreach (Structure old in game.World.Structures.Values.Where(x => x.SeedKey.StartsWith("evac:", System.StringComparison.Ordinal)).ToList()) game.World.RemoveStructure(old.Id);
            known.Built.Clear();
            known.Overrun.Clear();
            known.Told.Clear();
            Vector3 Front(float far, float side = 0f) => Ground(gc, post.At.ToUnity() + Quaternion.Euler(0f, post.Yaw, 0f) * new Vector3(side, 0f, far));
            // Before the table, beside whoever waits, and in no house.
            Vector3 Before()
            {
                Vector3 best = Front(9f, 4f) + Vector3.up * 1.75f, sign = Front(3.4f) + Vector3.up * 2.5f, bus = Front(-5.4f) + Vector3.up * 2.4f;
                float most = float.MinValue;
                for (float far = 8f; far <= 14f; far += 1f)
                    for (float side = -7f; side <= 7f; side += 1f)
                    {
                        Vector3 p = Front(far, side) + Vector3.up * 1.75f;
                        if (Physics.CheckSphere(p, .6f, ViewMask, QueryTriggerInteraction.Ignore) || Physics.Raycast(p, Vector3.up, 4f, ViewMask, QueryTriggerInteraction.Ignore)) continue;
                        if (!Sees(p, sign + (p - sign).normalized * .3f)) continue;
                        float worth = far * .1f + 2f * Openness(p, sign, 60f) + (Sees(p, bus) ? .4f : 0f) - Mathf.Abs(Mathf.Abs(side) - 4f) * .06f;
                        if (worth <= most) continue;
                        most = worth;
                        best = p;
                    }
                return best;
            }
            yield return gc.TeleportTo(post.At.ToUnity() + Quaternion.Euler(0f, post.Yaw, 0f) * new Vector3(0f, 0f, 42f), "the evacuation post", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady, 30);
            Structure Table() => game.World.StructureAtKey(post.Key + EvacuationRules.Table);
            Check(Table() == null, "Nothing is there before it opens");
            Vector3 away = gc.Player.transform.position + (gc.Player.transform.position - post.At.ToUnity());
            StandAndLook(gc, gc.Player.transform.position, away);
            OpResult opens = game.Creative.EvacuationHere(false);
            Check(opens.Ok, opens.Message);
            yield return Watch(gc, () => Table() != null && gc.Evacuation.Root != null, 40);
            Check(Table() != null, $"The post is up ({game.World.Structures.Values.Count(s => s.SeedKey.StartsWith(post.Key, System.StringComparison.Ordinal))} things)");
            if (Table() == null) yield break;
            yield return gc.TeleportTo(Front(11f, 1.5f), "the queue", false, P(60));
            RemoveZombies(gc);
            StandAndLook(gc, Front(11f, 1.5f), post.At.ToUnity());
            yield return Seconds(3f);
            Film(gc, true);
            PlaceCamera(gc, Before(), Front(1f) + Vector3.up * 1.3f, 62);
            yield return Seconds(1f);
            yield return Capture("evacuation_1_open");
            HumanoidRig[] people = gc.Evacuation.Root.GetComponentsInChildren<HumanoidRig>();
            Check(people.Length == 5 && !people.Any(r => InTheSurvivorsClothes(gc, r) || r.ModelName == gc.Player.Rig.ModelName),
                $"{people.Length} people at the post, none of them in the survivor's clothes: " + string.Join(", ", people.Select(r => r.ModelName)));
            PlaceCamera(gc, Front(-9f, 13f) + Vector3.up * 5f, Front(0f) + Vector3.up, 58);
            yield return Seconds(.5f);
            yield return Capture("evacuation_2_behind");
            yield return MeasureFrames("the evacuation post", 5);
            Film(gc, false);
            yield return StaffPictures(gc, post, "evacuation_1b_staff");

            // To the table, and a name on the list.
            Vector3 table = Table().Position.ToUnity(), ahead = Quaternion.Euler(0f, post.Yaw, 0f) * Vector3.forward;
            yield return Regard(gc, Ground(gc, table + ahead * 1.35f + Vector3.Cross(Vector3.up, ahead) * .5f).ToSim(), (table + Vector3.up * .7f).ToSim());
            yield return Seconds(1f);
            Line("Prompt: " + gc.CurrentPrompt);
            Check(gc.CurrentPrompt != null && gc.CurrentPrompt.Contains("Evacuation post"), "The table can be used");
            yield return Capture("evacuation_3_prompt");
            gc.Ui.OpenWindow(new EvacuationWindow(gc.Ui, gc, post));
            yield return Seconds(.6f);
            yield return Capture("evacuation_4_window");
            OpResult name = game.Register(post);
            Check(name.Ok, name.Message);
            yield return Seconds(.6f);
            yield return Capture("evacuation_5_listed");
            gc.Ui.CloseWindow();
            yield return HeldCanPicture(gc, "evacuation_5b_can_in_hand");

            // The same at night.
            double opened = game.Outbreak.Hours(game.Now);
            SkipTo(gc, 21.5);
            game.Creative.EvacuationHere(false);
            yield return Seconds(4f);
            RemoveZombies(gc);
            Film(gc, true);
            PlaceCamera(gc, Before(), Front(1f) + Vector3.up * 1.3f, 62);
            yield return Seconds(1f);
            Check(game.StageOf(post) == PostStage.Open, $"Open at night as well (hour {opened:0.0})");
            yield return Capture("evacuation_6_night");
            // From where it was measured by day: here the floodlight casts shadows as well, on High and Ultra.
            PlaceCamera(gc, Front(-9f, 13f) + Vector3.up * 5f, Front(0f) + Vector3.up, 58);
            yield return Seconds(.5f);
            yield return MeasureFrames("the evacuation post at night", 5);
            Film(gc, false);
            yield return StaffPictures(gc, post, "evacuation_6b_staff_night");

            // A bus out of every post, in the dark, in the rain and at dawn; the run goes on after these.
            yield return LeaveFrom(gc, "Northbridge", 21.5, WeatherKind.Rain, "departure_northbridge_night_rain");
            yield return LeaveFrom(gc, "Gullhaven", 6.8, WeatherKind.Overcast, "departure_gullhaven_dawn", true);
            yield return LeaveFrom(gc, "Greater Millbrook", 23, WeatherKind.Clear, "departure_millbrook_night");

            // What is left when the city has gone.
            SkipTo(gc, 13);
            game.Creative.SetOutbreakDay(3);
            yield return gc.TeleportTo(Front(80f), "the way there", false, P(60));
            RemoveZombies(gc);
            StandAndLook(gc, gc.Player.transform.position, gc.Player.transform.position + ahead * 20f);
            yield return Watch(gc, () => game.World.StructureAtKey(post.Key + "medicine") != null, 30);
            Structure medicine = game.World.StructureAtKey(post.Key + "medicine");
            Check(medicine != null && medicine.Storage.Count("medkit") >= 2, "The stores were left behind");
            yield return gc.TeleportTo(Front(16f, 3f), "the abandoned post", false, P(60));
            RemoveZombies(gc);
            yield return Seconds(3f);
            Film(gc, true);
            PlaceCamera(gc, Before(), Front(1f) + Vector3.up * 1.3f, 62);
            yield return Seconds(1f);
            yield return Capture("evacuation_7_abandoned");
            Film(gc, false);

            // And the way out, on a bus that still runs.
            SkipTo(gc, 13);
            game.Creative.SetOutbreakDay(1);
            game.Creative.EvacuationHere(false);
            yield return Seconds(5f);
            // The world's origin may have moved on the way to the other posts.
            if (Table() != null) table = Table().Position.ToUnity();
            StandAndLook(gc, table + ahead * 1.35f + Vector3.Cross(Vector3.up, ahead) * .5f, table);
            RemoveZombies(gc);
            yield return Seconds(1f);
            OpResult out_ = game.LeaveRegion(post);
            Check(out_.Ok && game.GameOver && gc.IsDead, out_.Message);
            yield return LastPicture(gc, "evacuation_8_departure");
            yield return Seconds(1.5f);
            yield return Capture("evacuation_9_got_out");
            Check(gc.Ui.DeathPage.resolvedStyle.display != DisplayStyle.None && Time.timeScale == 0f, "The page of the run is there, and the world stands still");
            // Seen enough: a key cuts it short.
            gc.BeginDeparture(post);
            yield return Until(() => gc.Departure == null || gc.Departure.Run.Metres > 1f, 15f);
            float from = Time.realtimeSinceStartup;
            bool skipped = gc.Departure != null && gc.Departure.Run.Skip();
            yield return Until(() => !gc.Departing, 5f);
            Check(skipped && !gc.Departing, $"Skipped, the page is there after {Time.realtimeSinceStartup - from:0.0} s");
            Check(!Saves(gc), "The finished run is not saved over");
        }

        private static bool Saves(GameController gc) => gc.App.Saves.Save(gc.Session, "tour_evacuated", 1, out _);
    }
}
