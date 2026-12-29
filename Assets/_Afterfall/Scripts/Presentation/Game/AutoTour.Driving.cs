using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's driving (<c>-afterfall-tour-scene driving</c>): a country road up through the gears, brakes, the
    /// verge and the handbrake; infected hit slowly, at a trot and fast, and a crowd; a crash and what it leaves; a wet city
    /// street at dusk, and a car alarm that calls the infected.
    /// </summary>
    public sealed partial class AutoTour
    {
        /// <summary>One side of a straight stretch of road, in the world's own places (the scene's origin moves while driving).</summary>
        private readonly struct Lane
        {
            private readonly Vec3 _from;
            private readonly float _x, _z, _right;

            public readonly float Length;

            public Lane(float ax, float az, float bx, float bz, float right)
            {
                Length = Mathf.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                _from = new Vec3(ax, 0f, az);
                _x = (bx - ax) / Length;
                _z = (bz - az) / Length;
                _right = right;
            }

            public Vector3 Way => new Vector3(_x, 0f, _z);
            public Vector3 Right => new Vector3(_z, 0f, -_x);
            public float Yaw => Mathf.Atan2(_x, _z) * Mathf.Rad2Deg;

            /// <summary>A place <paramref name="along"/> the lane and <paramref name="aside"/> of its middle (to the right).</summary>
            public Vector3 At(GameController gc, float along, float aside = 0f)
            {
                float side = _right + aside;
                return Ground(gc, new Vec3(_from.X + _x * along + _z * side, 0f, _from.Z + _z * along - _x * side).ToUnity());
            }

            public float Along(Vector3 p)
            {
                Vec3 at = p.ToSim();
                return (at.X - _from.X) * _x + (at.Z - _from.Z) * _z;
            }
        }

        /// <summary>A straight and level road between the fields east of Northbridge, and three quiet streets of the city.</summary>
        private static readonly Lane CountryLane = new Lane(3605.8f, 8241f, 3899.1f, 8526.6f, 2.1f);

        private static readonly Lane[] CityLanes =
        {
            new Lane(1140f, 6830f, 1252.1f, 7093.9f, 1.7f), new Lane(1767.9f, 6758.4f, 1903.8f, 7002.3f, 1.7f), new Lane(1645.2f, 7348.2f, 1840f, 7500f, 1.7f)
        };

        partial void RegisterDrivingScenes() => _scenes["driving"] = DrivingScene;

        private IEnumerator DrivingScene(GameController gc)
        {
            GameSession s = gc.Session;
            if (s.World.Layout.Size < 10000f)
            {
                Line("FAIL: the driving scene needs the coast's roads (the default world of the scenes)");
                yield break;
            }
            SteadyBody(gc);
            RemoveZombies(gc);
            SkipTo(gc, 10.5);
            s.Weather.Hold(WeatherKind.Clear);
            try
            {
                yield return DrivingTo(gc, CountryLane, "a country road");
                yield return DrivingCountry(gc);
                yield return DrivingTo(gc, CountryLane, "the start of the country road");
                yield return DrivingBodies(gc);
                yield return DrivingCrash(gc);
                yield return DrivingCity(gc);
            }
            finally
            {
                Time.timeScale = 1f;
                gc.ScriptedDriving = null;
                gc.ScriptedHorn = false;
                Film(gc, false);
                if (gc.Player.Vehicle != null) gc.ExitVehicle(true);
                RemoveZombies(gc);
                s.Player.Vitals.Wounds.Clear();
                s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
                s.Weather.Hold(WeatherKind.Clear);
            }
        }

        // ------------------------------------------------------------------ the country road

        private IEnumerator DrivingCountry(GameController gc)
        {
            Lane lane = CountryLane;
            VehicleView car = null;
            yield return DrivingCar(gc, "sedan", lane.At(gc, 6f), lane.Yaw, null, v => car = v);
            if (car == null) yield break;
            yield return DrivingPicture(gc, "driving_01_sedan", car, new Vector3(3.6f, 1.5f, 5.2f), new Vector3(0f, 0.7f, 0.2f), 42f);
            yield return DrivingTakeWheel(gc, car);
            if (gc.Player.Vehicle != car) yield break;

            float began = Time.time, fifty = 0f, top = 0f;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 95f);
                if (fifty <= 0f && car.ForwardSpeed * 3.6f >= 50f) fifty = Time.time - began;
                top = Mathf.Max(top, car.Rpm);
                return car.ForwardSpeed * 3.6f >= 80f || lane.Along(car.transform.position) > 250f;
            }, 25f);
            float kmh = car.ForwardSpeed * 3.6f;
            Check(kmh >= 75f && car.Gear >= 3 && top > 3000f, $"Up through the gears to {kmh:0} km/h in {Time.time - began:0.0} s (50 km/h after {fifty:0.0} s): gear {car.Gear}, {car.Rpm:0} rpm, {top:0} at most");
            Check(gc.Ui.Hud.InstrumentsShown && gc.CameraRig.SpeedView > 1f, $"The instruments are shown and the view widens with speed (+{gc.CameraRig.SpeedView:0.0} degrees)");
            Check(car.Surface == RoadSurface.Asphalt && car.Wet < 0.05f, $"The wheels stand on dry {car.Surface}");
            DrivingGuide(gc, car, "On the country road");
            yield return Capture("driving_02_country_road");
            yield return MeasureFrames("the wheel on a country road", 3f, () => DrivingSteer(gc, car, lane, 80f));
            Check(string.IsNullOrEmpty(gc.CurrentPrompt), "The keys at the wheel have given way to the road");
            yield return DrivingStop(gc, car, lane, "a dry road");
            yield return Seconds(0.3f);
            Check(!string.IsNullOrEmpty(gc.CurrentPrompt), "Once the car stands they are back");

            // The world moves back to the middle under the car: nobody has driven anywhere.
            VehicleState state = gc.Session.World.Vehicles[car.Id];
            double driven = state.OdometerMetres;
            float tank = state.Fuel;
            Vec3 stood = state.Position;
            gc.ShiftOrigin(new Vector3(512f, 0f, -512f));
            yield return Seconds(0.5f);
            Check(state.OdometerMetres - driven < 5.0 && tank - state.Fuel < 0.02f && Vec3.DistanceXZ(stood, state.Position) < 5f,
                $"The world moved under the standing car: {state.OdometerMetres - driven:0.0} m on the odometer, {tank - state.Fuel:0.000} L burnt, {Vec3.DistanceXZ(stood, state.Position):0.0} m from where it stood");

            // Over the verge and back.
            float ground = 0f;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 32f, 6.5f);
                if (car.Surface != RoadSurface.Asphalt) ground += Time.deltaTime;
                return ground > 1.2f || lane.Along(car.transform.position) > lane.Length - 60f;
            }, 14f);
            Check(ground > 1.2f, $"Off the road the wheels stand on {car.Surface} (grip {SurfaceRules.Grip(car.Surface, 0f):0.00}, on the road {SurfaceRules.Grip(RoadSurface.Asphalt, 0f):0.00}), at {car.Speed * 3.6f:0} km/h");
            yield return Capture("driving_03_off_the_road");
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 45f);
                return (car.Surface == RoadSurface.Asphalt && car.ForwardSpeed * 3.6f > 42f) || lane.Along(car.transform.position) > lane.Length - 20f;
            }, 12f);

            // The handbrake turns it round.
            float yaw = car.transform.eulerAngles.y, sliding = 0f;
            float speed = car.Speed * 3.6f;
            gc.ScriptedDriving = new Vector3(-1f, 0f, 1f);
            bool shot = false;
            float until = Time.time + 2.5f;
            while (Time.time < until && car.Speed > 1f)
            {
                sliding = Mathf.Max(sliding, Mathf.Abs(car.SideSpeed));
                if (!shot && Mathf.Abs(car.SideSpeed) > 3f)
                {
                    shot = true;
                    yield return Capture("driving_04_handbrake");
                }
                yield return null;
            }
            float turned = Mathf.Abs(Mathf.DeltaAngle(yaw, car.transform.eulerAngles.y));
            Check(turned > 45f && sliding > 3f, $"The handbrake at {speed:0} km/h turns it {turned:0} degrees, sliding sideways at {sliding * 3.6f:0} km/h");
            if (!shot) yield return Capture("driving_04_handbrake");
            yield return DrivingLeave(gc, car, true);
        }

        /// <summary>What the route says fits the way the car goes: who leaves the way behind is told to turn around, and nobody else is.</summary>
        private void DrivingGuide(GameController gc, VehicleView car, string when)
        {
            RoutePlanner routes = gc.Session.Routes;
            if (routes.Route == null)
            {
                Line($"{when}: no waypoint, so the route says nothing");
                return;
            }
            Vec3 here = car.transform.position.ToSim(), there = routes.Route.At(routes.Along + routes.OffRoute + 30f);
            Vector3 way = new Vector3(there.X - here.X, 0f, there.Z - here.Z).normalized;
            float with = Vector3.Dot(way, Vector3.ProjectOnPlane(car.transform.forward, Vector3.up).normalized);
            routes.Guide(out string turn, out string left);
            bool back = turn == RoutePlanner.Back;
            Check(Mathf.Abs(with) < 0.3f || back == with < 0f, $"{when} the way {(with < 0f ? "leads back" : "leads on")} ({with:0.00} with the car): \"{turn}\" \"{left}\"");
        }

        // ------------------------------------------------------------------ bodies on the bumper

        private IEnumerator DrivingBodies(GameController gc)
        {
            GameSession s = gc.Session;
            Lane lane = CountryLane;
            VehicleView car = null;
            yield return DrivingCar(gc, "sedan", lane.At(gc, 6f), lane.Yaw, null, v => car = v);
            if (car == null) yield break;
            yield return DrivingTakeWheel(gc, car);
            if (gc.Player.Vehicle != car) yield break;

            // The horn turns heads.
            RemoveZombies(gc);
            ZombieState heard = s.Zombies.Spawn(lane.At(gc, lane.Along(car.transform.position) + 32f).ToSim(), "wanderer", s.Rng);
            heard.Yaw = lane.Yaw;
            yield return Seconds(1f);
            ZombieMode before = heard.Mode;
            gc.ScriptedHorn = true;
            yield return Until(() => heard.Mode == ZombieMode.Investigate || heard.Mode == ZombieMode.Chase, 5f);
            Check(car.HornSounding && heard.Mode != before && heard.Mode != ZombieMode.Wander, $"The horn is heard 32 m away: the infected goes from {before} to {heard.Mode}");
            gc.ScriptedHorn = false;

            var names = new[] { "shoved", "knocked_down", "thrown" };
            var speeds = new[] { 7f, 19f, 55f };
            var room = new[] { 14f, 22f, 75f };
            for (int i = 0; i < speeds.Length; i++)
            {
                RemoveZombies(gc);
                // The last body counts for a second.
                yield return Until(() => car.BodiesOnBumper == 0, 3f);
                float along = lane.Along(car.transform.position), aside = i == 0 ? 0.35f : -0.2f;
                ZombieState z = s.Zombies.Spawn(lane.At(gc, along + room[i], aside).ToSim(), "wanderer", s.Rng);
                z.Yaw = lane.Yaw + 180f;
                s.Zombies.Hold(z.Id, 60f);
                float health = z.Health, body = s.World.Vehicles[car.Id].Body;
                Vec3 stood = z.Position;
                int struck = car.BodiesStruck, splats = gc.Blood.SplatsShown;
                float speed = 0f;
                yield return Until(() =>
                {
                    DrivingSteer(gc, car, lane, speeds[i]);
                    if (car.BodiesOnBumper == 0) speed = car.ForwardSpeed;
                    return car.BodiesOnBumper > 0 || lane.Along(car.transform.position) > along + room[i] + 5f;
                }, 25f);
                bool met = car.BodiesOnBumper > 0;
                Film(gc, true);
                float hold = Time.time + (i == 2 ? 0.16f : 0.25f);
                while (Time.time < hold)
                {
                    DrivingSteer(gc, car, lane, speeds[i]);
                    DrivingFilm(gc, car, new Vector3(-5.2f, 1.5f, 3.4f), new Vector3(0f, 1f, 2.6f), 52f);
                    yield return null;
                }
                yield return Still($"driving_{10 + i}_{names[i]}");
                Film(gc, false);
                float after = car.ForwardSpeed, upright = 1f;
                yield return Until(() =>
                {
                    DrivingSteer(gc, car, lane, speeds[i] * 0.6f);
                    ZombieView view = gc.Sync.ZombieViewOf(z.Id);
                    if (view != null && view.Thrown) upright = Mathf.Min(upright, view.Rig.Upright);
                    return view == null || !view.Thrown;
                }, 2.5f);
                if (i == 2) Check(upright < -0.3f, $"Thrown this hard the whole body goes over in the air, its legs with it (feet to head {upright:0.00}, 1 is upright)");
                float far = Vec3.DistanceXZ(stood, z.Position), hurt = health - z.Health;
                string told = $"at {speed * 3.6f:0} km/h: moved {far:0.0} m, lost {hurt:0} health, {(z.IsDead ? "dead" : z.IsDown ? "down" : "on its feet")}; the car goes on at {after * 3.6f:0} km/h, body {body:0} -> {s.World.Vehicles[car.Id].Body:0}";
                if (i == 0) Check(met && !z.IsDead && !z.IsDown && hurt < 1f && car.BodiesStruck == struck, "Pushed aside " + told);
                else if (i == 1) Check(met && (z.IsDown || z.IsDead) && car.BodiesStruck == struck + 1 && after > speed * 0.6f, "Knocked down " + told);
                else Check(met && (z.IsDown || z.IsDead) && far > 4f && after > speed * 0.7f && (gc.Blood.SplatsShown > splats || gc.Settings.Gore == Gore.Off), $"Thrown {told}; {gc.Blood.SplatsShown - splats} new splats");
                yield return DrivingHalt(gc, car, lane);
            }

            // A crowd takes the way out of it.
            RemoveZombies(gc);
            yield return Until(() => car.BodiesOnBumper == 0, 3f);
            float start = lane.Along(car.transform.position), most = 0f, least = float.MaxValue;
            int onIt = 0;
            for (int i = 0; i < 18; i++)
            {
                ZombieState z = s.Zombies.Spawn(lane.At(gc, start + 48f + i / 3 * 0.95f, (i % 3 - 1) * 0.75f).ToSim(), "wanderer", s.Rng);
                z.Yaw = lane.Yaw + 180f;
                s.Zombies.Hold(z.Id, 60f);
            }
            bool taken = false;
            int first = car.BodiesStruck;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 42f);
                if (car.BodiesOnBumper == 0 && onIt == 0) most = Mathf.Max(most, car.ForwardSpeed);
                onIt = Mathf.Max(onIt, car.BodiesOnBumper);
                return onIt >= 4 || lane.Along(car.transform.position) > start + 60f;
            }, 20f);
            float end = Time.time + 1.6f;
            Film(gc, true);
            while (Time.time < end)
            {
                DrivingSteer(gc, car, lane, 42f);
                DrivingFilm(gc, car, new Vector3(-5.8f, 2.2f, 4.2f), new Vector3(0f, 0.9f, 2f), 55f);
                least = Mathf.Min(least, car.ForwardSpeed);
                onIt = Mathf.Max(onIt, car.BodiesOnBumper);
                if (!taken && Time.time > end - 1.35f)
                {
                    taken = true;
                    yield return Still("driving_13_crowd");
                }
                yield return null;
            }
            Film(gc, false);
            Check(onIt >= 4 && least < most * 0.75f, $"A crowd bogs it down: from {most * 3.6f:0} to {least * 3.6f:0} km/h with {onIt} bodies on the bumper, {car.BodiesStruck - first} struck down");
            yield return DrivingHalt(gc, car, lane);
            RemoveZombies(gc);
            yield return DrivingLeave(gc, car, true);
        }

        // ------------------------------------------------------------------ a crash and what it leaves

        private IEnumerator DrivingCrash(GameController gc)
        {
            GameSession s = gc.Session;
            Lane lane = CountryLane;
            RemoveZombies(gc);
            yield return DrivingTo(gc, lane, "the country road again");
            VehicleView car = null, other = null;
            yield return DrivingCar(gc, "sedan", lane.At(gc, 6f), lane.Yaw, null, v => car = v);
            yield return DrivingCar(gc, "pickup", lane.At(gc, 72f, 1.2f), lane.Yaw, null, v => other = v);
            if (car == null || other == null) yield break;
            VehicleState v1 = s.World.Vehicles[car.Id], v2 = s.World.Vehicles[other.Id];
            yield return DrivingTakeWheel(gc, car);
            if (gc.Player.Vehicle != car) yield break;
            float speed = 0f;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 52f);
                if (v1.Dents.Count == 0) speed = car.ForwardSpeed;
                return v1.Dents.Count > 0 || lane.Along(car.transform.position) > 90f;
            }, 20f);
            gc.ScriptedDriving = new Vector3(0f, 0f, 1f);
            yield return Until(() => car.Speed < 0.3f, 6f);
            yield return Seconds(0.5f);
            Check(v1.Dents.Count > 0 && v2.Dents.Count > 0 && car.BentPanels > 0 && other.BentPanels > 0 && car.BrokenLamps == CarLamps.HeadRight,
                $"Into a parked pickup at {speed * 3.6f:0} km/h: {v1.Dents.Count} and {v2.Dents.Count} marks, {car.BentPanels} and {other.BentPanels} bent panels, body {v1.Body:0} and {v2.Body:0}, broken lamps {car.BrokenLamps} and {other.BrokenLamps}");
            yield return DrivingPicture(gc, "driving_20_crash", car, new Vector3(-5.6f, 2f, 4.6f), new Vector3(0.4f, 0.7f, 2.4f), 50f);
            yield return DrivingLeave(gc, car, false);
            yield return DrivingLeave(gc, other, true);

            // The rest of a hard life: hits along the side and behind, the window, the engine.
            s.Vehicles.ReportCrash(car.Id, 9f, new Vec3(-0.9f, 0.65f, -0.7f));
            s.Vehicles.ReportCrash(car.Id, 11f, new Vec3(0.75f, 0.7f, -2.25f));
            v1.Locked = true;
            OpResult smashed = s.Vehicles.SmashWindow(car.Id);
            v1.Body = 18f;
            v1.Engine = 12f;
            v1.EngineOn = true;
            yield return Seconds(2f);
            Check(smashed.Ok && car.Smoking && v1.Dents.Count >= 3, $"A wreck that still runs: {v1.Dents.Count} marks, {car.BentPanels} bent panels, broken lamps {car.BrokenLamps}, smoke {car.Smoking} ({smashed.Message})");
            yield return DrivingPicture(gc, "driving_21_damaged_front", car, new Vector3(-2.4f, 1.6f, 4.6f), new Vector3(0f, 0.8f, 1.2f), 46f);
            yield return DrivingPicture(gc, "driving_22_damaged_side", car, new Vector3(-4.4f, 1.5f, -0.2f), new Vector3(0f, 0.8f, 0f), 50f);
            yield return DrivingPicture(gc, "driving_23_damaged_back", car, new Vector3(3f, 1.5f, -4.6f), new Vector3(0f, 0.7f, -1.4f), 46f);
            SkipTo(gc, 21.0);
            yield return Seconds(1.5f);
            yield return DrivingPicture(gc, "driving_24_one_lamp", car, new Vector3(1.8f, 1.5f, 7f), new Vector3(0f, 0.7f, 1.5f), 46f);
            Check(car.HeadlightsOn == ((car.BrokenLamps & (CarLamps.HeadLeft | CarLamps.HeadRight)) != (CarLamps.HeadLeft | CarLamps.HeadRight)), $"In the dark the lamps that are left shine (broken: {car.BrokenLamps}, lit: {car.HeadlightsOn})");
            v1.EngineOn = false;

            // The body shop: hammered out, with new glass.
            SkipTo(gc, 10.5);
            v1.Body = 100f;
            DentRules.Hammer(v1);
            v1.WindowBroken = false;
            yield return Seconds(1.5f);
            Check(v1.Dents.Count == 0 && car.BentPanels == 0 && car.BrokenLamps == CarLamps.None && !car.Smoking, $"Repaired it is as good as new: {v1.Dents.Count} marks, {car.BentPanels} bent panels, broken lamps {car.BrokenLamps}");
            yield return DrivingPicture(gc, "driving_25_repaired", car, new Vector3(-2.4f, 1.6f, 4.6f), new Vector3(0f, 0.8f, 1.2f), 46f);
            yield return DrivingLeave(gc, car, true);
        }

        // ------------------------------------------------------------------ the city in the rain, and the alarm

        private IEnumerator DrivingCity(GameController gc)
        {
            GameSession s = gc.Session;
            SkipTo(gc, 19.0);
            s.Weather.Hold(WeatherKind.Storm);
            // The first of the streets with nothing standing in the lane.
            Lane lane = CityLanes[0];
            bool clear = false;
            for (int i = 0; i < CityLanes.Length && !clear; i++)
            {
                lane = CityLanes[i];
                yield return DrivingTo(gc, lane, "a street of the city");
                yield return Until(() => gc.CityBuildings.Count > 0, 40f);
                yield return Seconds(2f);
                clear = !Physics.CapsuleCast(lane.At(gc, 4f) + Vector3.up * 1.3f - lane.Right * 0.4f, lane.At(gc, 4f) + Vector3.up * 1.3f + lane.Right * 0.4f, 0.75f, lane.Way, out RaycastHit hit, 170f,
                    Layers.Mask(Layers.Vehicle, Layers.Structure, Layers.Prop), QueryTriggerInteraction.Ignore);
                Line(clear ? $"The lane of street {i + 1} is clear" : $"Street {i + 1}: {hit.collider.name} stands {hit.distance:0} m down the lane");
            }
            RemoveZombies(gc);
            yield return Until(() => gc.Streets.Settled, 60f);
            yield return Until(() => s.WeatherNow.Rain > 0.95f, 60f);
            gc.Wet.Settle();
            VehicleView car = null;
            yield return DrivingCar(gc, "sedan", lane.At(gc, 6f), lane.Yaw, null, v => car = v);
            if (car == null) yield break;
            yield return DrivingTakeWheel(gc, car);
            if (gc.Player.Vehicle != car) yield break;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 46f);
                return car.ForwardSpeed * 3.6f > 43f || lane.Along(car.transform.position) > 110f;
            }, 20f);
            Check(car.Wet > 0.9f && car.HeadlightsOn, $"Through the rain at {car.ForwardSpeed * 3.6f:0} km/h with the lights on: {car.Surface}, wet {car.Wet:0.00}, grip {SurfaceRules.Grip(car.Surface, car.Wet):0.00} (dry {SurfaceRules.Grip(car.Surface, 0f):0.00})");
            DrivingGuide(gc, car, "In the city street");
            yield return Capture("driving_30_wet_street");
            yield return MeasureFrames("the wheel on a wet city street", 3f, () => DrivingSteer(gc, car, lane, 44f));
            gc.ScriptedDriving = new Vector3(0f, -0.4f, 0f);
            yield return null;
            yield return DrivingPicture(gc, "driving_31_wet_street_behind", car, new Vector3(2.6f, 1.3f, -6.4f), new Vector3(0f, 0.8f, 2f), 50f);
            yield return DrivingStop(gc, car, lane, "a wet street");
            float along = lane.Along(car.transform.position);
            yield return DrivingLeave(gc, car, true);

            // A locked car with an alarm, and somebody to hear it.
            s.Weather.Hold(WeatherKind.Clear);
            VehicleDefinition def = s.Content.Vehicle("sedan");
            var probe = new VehicleState();
            int n = 0;
            do probe.SeedKey = "tour:alarm:" + n++;
            while (!CarAlarmRules.Has(s.World.Seed, probe, def));
            VehicleView parked = null;
            yield return DrivingCar(gc, "sedan", lane.At(gc, along + 3f), lane.Yaw, probe.SeedKey, v => parked = v);
            if (parked == null) yield break;
            VehicleState locked = s.World.Vehicles[parked.Id];
            locked.KeyInIgnition = false;
            locked.Locked = true;
            locked.Battery = 90f;
            Vector3 door = parked.transform.position - parked.transform.right * 1.9f;
            StandAndLook(gc, Ground(gc, door), parked.transform.position);
            RemoveZombies(gc);
            var near = new List<ZombieState>();
            for (int i = 0; i < 4; i++)
            {
                ZombieState z = s.Zombies.Spawn(lane.At(gc, along + 34f + i * 2f, i % 2 * 1.4f - 2.4f).ToSim(), "wanderer", s.Rng);
                z.Yaw = lane.Yaw;
                near.Add(z);
            }
            yield return Seconds(1.5f);
            OpResult broke = s.Vehicles.SmashWindow(parked.Id);
            yield return Until(() => parked.AlarmRinging && near.Any(z => z.Mode == ZombieMode.Investigate || z.Mode == ZombieMode.Chase), 8f);
            int come = near.Count(z => z.Mode == ZombieMode.Investigate || z.Mode == ZombieMode.Chase);
            Check(broke.Ok && parked.AlarmRinging && come > 0, $"The smashed window sets off the alarm ({CarAlarmRules.Loudness:0} m): {come} of {near.Count} infected 34 to 40 m away turn towards it");
            foreach (ZombieState z in near) s.Zombies.Hold(z.Id, 60f);
            yield return Until(() => parked.IndicatorsLit, 3f);
            yield return DrivingPicture(gc, "driving_32_car_alarm", parked, new Vector3(-3.2f, 1.6f, 5f), new Vector3(0f, 0.8f, 0.6f), 50f);
            RemoveZombies(gc);
            locked.Battery = CarAlarmRules.FlatBattery;
            yield return Until(() => !parked.AlarmRinging, 5f);
            Check(!parked.AlarmRinging && !parked.IndicatorsLit, "A flat battery silences it, and the indicators with it");
            yield return DrivingLeave(gc, parked, true);
        }

        // ------------------------------------------------------------------ helpers

        private IEnumerator DrivingTo(GameController gc, Lane lane, string label, float along = 4f, float aside = 1.6f)
        {
            float began = Time.realtimeSinceStartup;
            Vector3 there = lane.At(gc, along, aside);
            Vec3 at = there.ToSim();
            yield return gc.TeleportTo(gc.Session.World.Layout.Ground(at.X, at.Z).ToUnity(), label, false, P(90f));
            yield return Until(() => gc.IsWorldReadyAt(gc.Player.transform.position) && gc.NavReady && !gc.NavBaking, 40f);
            RemoveZombies(gc);
            // Loading another part of the world has its own time.
            _sceneEnd += Time.realtimeSinceStartup - began;
        }

        private IEnumerator DrivingCar(GameController gc, string id, Vector3 at, float yaw, string key, Action<VehicleView> done)
        {
            GameSession s = gc.Session;
            VehicleDefinition def = s.Content.Vehicle(id);
            // Its springs only work near the survivor, whom the last drive may have left far down the road.
            if (Vector3.Distance(gc.Player.transform.position, at) > 40f)
            {
                StandAndLook(gc, Ground(gc, at - Quaternion.Euler(0f, yaw, 0f) * Vector3.right * 5f), at);
                yield return Until(() => gc.IsWorldReadyAt(gc.Player.transform.position) && gc.NavReady && !gc.NavBaking, 30f);
            }
            VehicleState v = VehicleService.Create(s.World, s.Content, def, at.ToSim(), yaw);
            v.Fuel = def.FuelCapacity;
            v.Body = v.Engine = v.Tyres = v.Battery = 100f;
            v.KeyInIgnition = true;
            v.Locked = false;
            if (key != null) v.SeedKey = key;
            s.World.AddVehicle(v);
            VehicleView view = null;
            yield return Until(() => (view = gc.Sync.VehicleViewOf(v.Id)) != null, 10f);
            Check(view != null, $"{VehicleWords.A(def)} is there");
            yield return Seconds(1f);
            // Set into another one it is thrown into the air, and every picture of it is of the sky.
            float over = view == null ? 0f : view.transform.position.y - gc.GroundHeight(view.transform.position);
            Check(view != null && Mathf.Abs(over) < 1f && view.transform.up.y > 0.9f, $"{VehicleWords.A(def)} stands on the road, {over:0.0} m above the ground");
            done(view);
        }

        private IEnumerator DrivingTakeWheel(GameController gc, VehicleView car)
        {
            StandAndLook(gc, Ground(gc, car.transform.position - car.transform.right * 2.2f), car.transform.position);
            yield return Seconds(0.6f);
            gc.EnterVehicle(car);
            yield return UntilSeated(gc);
            yield return Seconds(0.3f);
            CheckRowOfKeys(gc, "with the engine off");
            OpResult started = gc.Player.Vehicle == car ? gc.Session.Vehicles.ToggleEngine() : OpResult.Fail("out", "nobody at the wheel");
            Check(started.Ok, $"At the wheel, the engine runs ({started.Message})");
            yield return Seconds(1f);
            CheckRowOfKeys(gc, "with the engine running");
        }

        /// <summary>At the wheel every key stands beside its words, inside the box behind them and above the hotbar.</summary>
        private void CheckRowOfKeys(GameController gc, string when)
        {
            string wrong = KeysOutOfRow(gc, out int keys);
            // Nothing is laid out while a scene is filmed without the readouts.
            if (keys >= 0) Check(keys > 4 && wrong.Length == 0, $"The {keys} keys at the wheel {when} stand in their row{wrong}");
        }

        /// <summary>Which keys of the row at the wheel stand anywhere else than they should, in words; empty when all is well. Their number is -1 when no row is shown.</summary>
        public static string KeysOutOfRow(GameController gc, out int keys)
        {
            keys = -1;
            VisualElement hud = gc.Ui.Hud.Root, row = hud.Q(className: "hud-prompt--row"), slot = hud.Q(className: "hud-hotbar")?[0];
            if (row == null || slot == null || !(row.worldBound.width > 1f)) return "";
            string wrong = "";
            keys = 0;
            foreach (VisualElement line in row.Children())
            {
                if (line.resolvedStyle.display == DisplayStyle.None) continue;
                keys++;
                VisualElement said = line[0];
                Rect box = line.worldBound, key = said[0].worldBound, words = said[1].worldBound;
                string name = ((Label)said[1]).text;
                if (box.yMax > row.worldBound.yMax + 1f) wrong += $" '{name}' leaves the box by {box.yMax - row.worldBound.yMax:0.0}";
                else if (box.yMax > slot.worldBound.yMin + 1f) wrong += $" '{name}' reaches {box.yMax - slot.worldBound.yMin:0.0} under the hotbar";
                else if (said[0].resolvedStyle.display != DisplayStyle.None && key.yMax < words.yMin + 1f) wrong += $" '{name}' stands under its key";
            }
            return wrong;
        }

        /// <summary>Gets out if the survivor sits in it, and takes it off the road if it is in the way of what comes next.</summary>
        private IEnumerator DrivingLeave(GameController gc, VehicleView car, bool remove)
        {
            gc.ScriptedDriving = null;
            if (gc.Player.Vehicle == car)
            {
                gc.ExitVehicle(true);
                yield return Seconds(0.8f);
            }
            if (remove) gc.Session.World.RemoveVehicle(car.Id);
            gc.Session.Player.Vitals.Wounds.Clear();
            gc.Session.Player.Vitals.Health = gc.Session.Player.Vitals.MaxHealth;
            yield return null;
        }

        /// <summary>Keeps to the lane (or <paramref name="aside"/> of it) at a speed, for one frame.</summary>
        private static void DrivingSteer(GameController gc, VehicleView car, Lane lane, float kmh, float aside = 0f)
        {
            Vector3 to = Flat(lane.At(gc, lane.Along(car.transform.position) + 9f + car.Speed * 0.7f, aside) - car.transform.position);
            float angle = Vector3.SignedAngle(Flat(car.transform.forward), to, Vector3.up), over = car.ForwardSpeed * 3.6f - kmh;
            gc.ScriptedDriving = new Vector3(Mathf.Clamp(angle / 22f, -1f, 1f), over > 6f ? -0.5f : Mathf.Clamp(-over / (kmh < 25f ? 6f : 10f), 0f, kmh < 25f ? 0.5f : 1f), 0f);
        }

        /// <summary>A full stop with the foot on the brake, measured against the rule for the ground.</summary>
        private IEnumerator DrivingStop(GameController gc, VehicleView car, Lane lane, string where)
        {
            Vector3 from = car.transform.position;
            float speed = car.ForwardSpeed, along = lane.Along(from), grip = SurfaceRules.Grip(car.Surface, car.Wet), slip = 0f;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 0f);
                Vector3 hands = gc.ScriptedDriving.Value;
                gc.ScriptedDriving = new Vector3(hands.x, car.ForwardSpeed > 0.8f ? -1f : 0f, car.ForwardSpeed > 0.8f ? 0f : 1f);
                slip = Mathf.Max(slip, car.Slip);
                return car.Speed < 0.3f;
            }, 14f);
            float metres = lane.Along(car.transform.position) - along, rule = HandlingRules.StoppingMetres(speed, grip);
            Check(car.Speed < 0.3f && metres > rule * 0.7f && metres < rule * 1.7f + 3f, $"Braked from {speed * 3.6f:0} km/h on {where} in {metres:0.0} m (by the grip alone {rule:0.0} m), most slip {slip:0.00}");
        }

        private IEnumerator DrivingHalt(GameController gc, VehicleView car, Lane lane)
        {
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 0f);
                gc.ScriptedDriving = new Vector3(gc.ScriptedDriving.Value.x, car.ForwardSpeed > 0.8f ? -0.8f : 0f, car.ForwardSpeed > 0.8f ? 0f : 1f);
                return car.Speed < 0.3f;
            }, 10f);
        }

        /// <summary>The camera beside a vehicle, at a place in its own frame.</summary>
        private static void DrivingFilm(GameController gc, VehicleView car, Vector3 eye, Vector3 at, float fov)
        {
            Vector3 from = car.transform.TransformPoint(eye);
            from.y = Mathf.Max(from.y, gc.GroundHeight(from) + 0.7f);
            PlaceCamera(gc, from, car.transform.TransformPoint(at), fov);
        }

        private IEnumerator DrivingPicture(GameController gc, string name, VehicleView car, Vector3 eye, Vector3 at, float fov)
        {
            Film(gc, true);
            DrivingFilm(gc, car, eye, at, fov);
            yield return Still(name);
            Film(gc, false);
        }
    }
}
