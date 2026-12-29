using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The service buses (-afterfall-tour-scene buses): at the stop, on the road, turning round and among the cars, by day, by night and
    // in heavy rain, and what becomes of somebody who stands in the way of one.
    public sealed partial class AutoTour
    {
        partial void RegisterBusesScenes() => _scenes["buses"] = BusesScene;

        private IEnumerator BusesScene(GameController gc)
        {
            GameSession game = gc.Session;
            if (!FreshOutbreak(gc)) yield break;
            IReadOnlyList<TransitLine> lines = ((BasinWorld)game.World.Layout.Chunks).Lines;
            int i = 0;
            while (i < lines.Count && !(lines[i].IsBus && lines[i].From.Name == "Northbridge")) i++;
            Check(i < lines.Count, "There is a bus from Northbridge");
            if (i == lines.Count) yield break;
            TransitLine line = lines[i];
            StreetTraffic.Bus bus = gc.Fleet.BusOf(i);
            bool there = false;
            foreach (string sky in new[] { "day", "night", "rain" })
            {
                game.Weather.Hold(sky == "rain" ? WeatherKind.Rain : WeatherKind.Clear);
                SkipTo(gc, sky == "day" ? 13 : 21);
                game.Creative.SetOutbreakDay(1);
                if (!there) yield return gc.TeleportTo(line.From.Arrival.ToUnity(), line.From.Name, false, P(90));
                there = true;
                RemoveZombies(gc);
                yield return Until(() => gc.NavReady && (sky != "rain" || game.WeatherNow.Rain > .4f), 60);
                gc.Wet.Settle();
                yield return Seconds(1.5f);
                Film(gc, true);

                // ---- at its stop, a few seconds before it leaves
                game.World.Clock.Advance(Wait(line, game.Now, 1.5));
                yield return Until(() => Body(gc, i) != null, 20);
                Transform body = Body(gc, i);
                Check(body != null, $"The bus to {line.To.Name} stands at its stop");
                if (body == null) break;
                bool dark = CityLights.Night > .02f;
                Check(bus.Pose.AtStop && bus.Pose.Braking && gc.Fleet.LightsOf(i).Braking, "It waits there with its foot on the brake");
                Check(gc.Fleet.LightsOf(i).Lit == dark, $"Its lamps are {(dark ? "lit" : "off")} (dark {CityLights.Night:0.00})");
                Check(gc.Fleet.LightsOf(i).Manned, "Somebody sits at its wheel");
                yield return Chase(gc, body, new Vector3(6.5f, 1.9f, 8f), new Vector3(0f, 1.5f, 1f), .6f);
                yield return Capture("bus_stop_" + sky);
                yield return Chase(gc, body, new Vector3(-3.5f, 1.8f, -10f), new Vector3(0f, 1.4f, 0f), .3f);
                yield return Capture("bus_brakes_" + sky);

                // ---- under way: from before, from behind, from above
                int touched = 0;
                float until = Time.realtimeSinceStartup + P(30);
                while ((bus.Pose.AtStop || bus.Pose.Turning || bus.Pose.Speed < 6f) && Time.realtimeSinceStartup < until)
                {
                    Hang(gc, body, new Vector3(-7f, 3f, 11f), Vector3.up * 1.4f);
                    touched += Touching(game, bus);
                    yield return null;
                }
                Check(bus.Pose.Speed >= 6f, $"It drives at {bus.Pose.Speed * 3.6f:0} km/h");
                foreach (var (name, from, at) in new[]
                {
                    ("front", new Vector3(-3.4f, 1.8f, 17f), new Vector3(.4f, 1.4f, 0f)), ("side", new Vector3(-9f, 2.2f, 4f), new Vector3(0f, 1.5f, 0f)),
                    ("back", new Vector3(-2.6f, 2.4f, -13f), new Vector3(.6f, 1.2f, 6f)), ("above", new Vector3(-1.5f, 26f, -16f), new Vector3(0f, 0f, 5f))
                })
                {
                    yield return Chase(gc, body, from, at, .8f);
                    touched += Touching(game, bus);
                    yield return Capture($"bus_{name}_{sky}");
                }
                if (sky == "rain") yield return StreaksPastABus(gc, body);
                yield return MeasureFrames("behind a bus, " + sky, 4, () =>
                {
                    Hang(gc, body, new Vector3(-2.6f, 2.4f, -13f), new Vector3(.6f, 1.2f, 6f));
                    touched += Touching(game, bus);
                });
                Check(touched == 0, $"No car was in the bus on its way ({touched} frames)");

                // ---- turning round at the end of its line
                double turns = NextTurn(line, game.Now, gc.Player.transform.position.ToSim());
                if (turns >= 0)
                {
                    game.World.Clock.Advance(turns);
                    yield return Seconds(.4f);
                    body = Body(gc, i);
                    for (int k = 1; k <= 3 && body != null; k++)
                    {
                        Vector3 middle = body.position;
                        PlaceCamera(gc, middle + Quaternion.Euler(0f, k == 1 ? 35f : 90f, 0f) * new Vector3(0f, 13f, -15f), middle, 58);
                        yield return Capture($"bus_turn_{sky}_{k}");
                        yield return Seconds(2.4f);
                    }
                }
                Film(gc, false);
            }
            game.Weather.Hold(WeatherKind.Clear);
            SkipTo(gc, 13);
            game.Creative.SetOutbreakDay(1);
            yield return InTheWayOfABus(gc, line, bus, i);
            yield return ParkedBeforeABus(gc, line, bus);
        }

        /// <summary>Behind it on the wet road: no signal that it hides is mirrored in the road before it, once the streak has had time to fade.</summary>
        private IEnumerator StreaksPastABus(GameController gc, Transform body)
        {
            var since = new Dictionary<Glint, float>();
            var tall = new StreakShade.Box[TallVehicles.Most];
            float strongest = 0f, until = Time.realtimeSinceStartup + P(5f);
            int hidden = 0;
            while (body != null && Time.realtimeSinceStartup < until)
            {
                Hang(gc, body, new Vector3(-2.6f, 2.4f, -13f), new Vector3(.6f, 1.2f, 6f));
                yield return null;
                Vector3 eye = gc.CameraRig.Camera.transform.position, world = eye.ToWorld();
                int standing = TallVehicles.Around(eye, tall);
                foreach (Glint g in WetMirrors.Others)
                {
                    if (g.Light.maxColorComponent <= .01f || StreakShade.Left(world.x, world.y, world.z, g.World.x, g.World.y, g.World.z, tall, standing) > 0f) since.Remove(g);
                    else if (!since.TryGetValue(g, out float at)) since[g] = Time.time;
                    else if (Time.time - at > 1.4f)
                    {
                        hidden++;
                        strongest = Mathf.Max(strongest, g.Seen);
                    }
                }
            }
            if (hidden == 0) Line("No signal was behind the bus for long enough to see whether the wet road mirrors it");
            else Check(strongest < .1f, $"The wet road mirrors no signal through the bus ({since.Count} behind it at the end, {hidden} times looked at, the strongest shows {strongest:0.00})");
        }

        /// <summary>Somebody stands in its lane: it is heard in time, and it does not end with them under it.</summary>
        private IEnumerator InTheWayOfABus(GameController gc, TransitLine line, StreetTraffic.Bus bus, int i)
        {
            GameSession game = gc.Session;
            game.World.Clock.Advance(Wait(line, game.Now, 2));
            // Some seconds down its lane.
            double leaves = 2;
            while (leaves < 90 && !(line.Pose(game.Now + leaves).Speed > 7f && !line.Pose(game.Now + leaves).Turning)) leaves += .5;
            BusPose there = line.Pose(game.Now + leaves + 4);
            Vec3 lane = game.World.Layout.Ground(there.At.X, there.At.Z);
            StandAndLook(gc, lane.ToUnity(), lane.ToUnity() - new Vector3(there.Ahead.X, 0f, there.Ahead.Z) * 20f);
            var told = new List<string>();
            int horns = 0;
            System.IDisposable words = game.Events.Subscribe<Notification>(n => told.Add(n.Message)), sounds = game.Events.Subscribe<StreetSound>(s => horns += s.Clip == StreetSound.Horn ? 1 : 0);
            float nearest = float.MaxValue, warned = -1f, until = Time.realtimeSinceStartup + P(60);
            bool shot = false;
            // Something else may be heard at the same time and take the line for a while.
            var heard = new List<string>();
            gc.Session.Player.Vitals.Health = 100f;
            while (Time.realtimeSinceStartup < until)
            {
                if (horns > 0 && !string.IsNullOrEmpty(gc.Audio.Caption) && !heard.Contains(gc.Audio.Caption)) heard.Add(gc.Audio.Caption);
                float d = Vec3.DistanceXZ(bus.Pose.At, gc.Player.transform.position.ToSim());
                if (warned < 0f && horns > 0 && game.Traffic.BusComing < float.PositiveInfinity) warned = game.Traffic.BusComing;
                nearest = Mathf.Min(nearest, d);
                if (!shot && d < 14f)
                {
                    shot = true;
                    yield return Capture("bus_in_the_way_hud");
                }
                if (nearest < 6f && d > 12f) break;
                yield return null;
            }
            words.Dispose();
            sounds.Dispose();
            yield return Capture("bus_in_the_way_after_hud");
            Check(warned > 2f && told.Exists(t => t.Contains("bus")), $"The horn and the message come {warned:0.0} s before the bus");
            Check(!gc.Settings.Captions || heard.Contains(GameController.HornCaption), $"Its horn is written out as one that a bus may have: {string.Join(" ", heard)}");
            Check(nearest < 6f, $"It came as near as {nearest:0.0} m");
            float health = game.Player.Vitals.Health;
            Check(health > 0f && health < 100f && !gc.IsDead, $"Whoever stays is hurt ({health:0} left), but lives");
            yield return UpAgain(gc);
        }

        /// <summary>A car that stands in its lane with somebody at the wheel is warned, takes the blow and is pushed out of its way.</summary>
        private IEnumerator ParkedBeforeABus(GameController gc, TransitLine line, StreetTraffic.Bus bus)
        {
            GameSession game = gc.Session;
            game.World.Clock.Advance(Wait(line, game.Now, 2));
            double leaves = 2;
            while (leaves < 90 && !(line.Pose(game.Now + leaves).Speed > 7f && !line.Pose(game.Now + leaves).Turning)) leaves += .5;
            BusPose there = line.Pose(game.Now + leaves + 6);
            Vector3 lane = game.World.Layout.Ground(there.At.X, there.At.Z).ToUnity();
            VehicleView car = null;
            yield return DrivingCar(gc, "sedan", lane, there.Yaw + 180f, null, v => car = v);
            if (car == null) yield break;
            gc.EnterVehicle(car);
            yield return UntilSeated(gc);
            // The time that took is made up: it is on its way again, some seconds from here.
            game.World.Clock.Advance((Wait(line, game.Now, 2) + leaves) % (line.HalfPeriod * 2));
            VehicleState state = game.Vehicles.Current;
            Check(state != null, "The survivor sits in the car");
            if (state == null) yield break;
            float body = state.Body, warned = -1f, until = Time.realtimeSinceStartup + P(60);
            bool shot = false;
            while (state.Body > body - 1f && Time.realtimeSinceStartup < until)
            {
                if (warned < 0f && game.Traffic.BusComing < float.PositiveInfinity) warned = game.Traffic.BusComing;
                if (!shot && Vec3.DistanceXZ(bus.Pose.At, car.transform.position.ToSim()) < 16f)
                {
                    shot = true;
                    yield return Capture("bus_before_a_car_hud");
                }
                yield return null;
            }
            yield return Seconds(1.5f);
            yield return Capture("bus_has_struck_a_car_hud");
            Check(warned > 1.5f, $"Whoever sits there is told {warned:0.0} s before the bus");
            Check(state.Body < body - 1f, $"The car takes the blow (body {body:0} to {state.Body:0})");
            gc.ExitVehicle(true);
            yield return UpAgain(gc);
        }

        private static Transform Body(GameController gc, int line)
        {
            Transform body = gc.Fleet.Body(line);
            return body != null && body.gameObject.activeInHierarchy ? body : null;
        }

        /// <summary>Seconds until the bus stands at the first stop of its line with <paramref name="left"/> seconds to go.</summary>
        private static double Wait(TransitLine line, double now, double left)
        {
            double round = line.HalfPeriod * 2;
            return ((8 - left - (now + line.Phase)) % round + round) % round;
        }

        /// <summary>Seconds until it is in the middle of turning round near a place; below 0 if it never does.</summary>
        private static double NextTurn(TransitLine line, double now, Vec3 near)
        {
            for (double t = 1; t < line.HalfPeriod * 2; t += .5)
                if (line.Pose(now + t).Turning && Vec3.DistanceXZ(line.Pose(now + t).At, near) < 120f) return t + 1;
            return -1;
        }

        private static int Touching(GameSession game, StreetTraffic.Bus bus)
        {
            int n = 0;
            foreach (IReadOnlyList<StreetTraffic.Car> cars in new[] { game.Traffic.NearbyCars, game.Traffic.Cars })
                foreach (StreetTraffic.Car car in cars)
                    if (Vec3.DistanceXZ(car.Vehicle.Position, bus.Pose.At) < 9f && FleetRules.Touch(car.Vehicle.Position, car.Vehicle.Yaw, FleetRules.HalfWidth(car.Vehicle.DefId),
                        FleetRules.HalfLength(car.Vehicle.DefId), bus.Pose.At, bus.Pose.Yaw, 1.13f, 3.65f)) n++;
            return n;
        }

        private static void Hang(GameController gc, Transform body, Vector3 from, Vector3 at) => PlaceCamera(gc, body.TransformPoint(from), body.TransformPoint(at), 55);

        /// <summary>Flies beside something that moves for a while, and stays there for the picture.</summary>
        private IEnumerator Chase(GameController gc, Transform body, Vector3 from, Vector3 at, float seconds)
        {
            float end = Time.realtimeSinceStartup + P(seconds);
            do
            {
                Hang(gc, body, from, at);
                yield return null;
            }
            while (body != null && Time.realtimeSinceStartup < end);
        }
    }
}
