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
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's look at the vehicles (<c>-afterfall-tour-scene cars</c>): each of them from three sides and with
    /// everything open; all of them in a row by noon, in low sun, in the rain and at night with their lights on; the view from the
    /// driver's seat; damage and rust; the wrecks; and an avenue of Northbridge with its traffic and full of parked cars.
    /// </summary>
    public sealed partial class AutoTour
    {
        /// <summary>How far along the country road each vehicle has its picture taken, and where the row begins (m).</summary>
        private const float CarsStand = 150f, CarsRow = 60f, CarsApart = 3.7f;

        partial void RegisterCarsScenes()
        {
            _scenes["cars"] = CarsScene;
            _scenes["cars_streets"] = CarsStreets;
        }

        private static readonly string[] CarsKinds = { "sedan", "hatchback", "wagon", "suv", "pickup", "van", "taxi", "police", "ambulance", "atv" };

        private IEnumerator CarsScene(GameController gc)
        {
            GameSession s = gc.Session;
            if (s.World.Layout.Size < 10000f)
            {
                Line("FAIL: the cars scene needs the coast's roads (the default world of the scenes)");
                yield break;
            }
            SteadyBody(gc);
            SkipTo(gc, 11.0);
            s.Weather.Hold(WeatherKind.Clear);
            Line($"The meshes of all vehicles kept the loading screen {VehicleKit.WaitedMs:0} ms, {VehicleKit.UploadMs:0} ms of them at work");
            var row = new List<VehicleView>();
            try
            {
                yield return DrivingTo(gc, CountryLane, "a country road");
                yield return Until(() => gc.Woods == null || gc.Woods.Settled, 40f);
                foreach (string kind in CarsKinds)
                {
                    VehicleView car = null;
                    yield return CarsEach(gc, kind, v => car = v);
                    if (car == null) continue;
                    Vec3 place = CarsPlace(gc, row.Count).ToSim();
                    car.Place(place, CountryLane.Yaw + 90f);
                    s.Vehicles.ReportResting(car.Id, place, CountryLane.Yaw + 90f);
                    row.Add(car);
                }
                yield return CarsInARow(gc, row);
                foreach (VehicleView v in row) s.World.RemoveVehicle(v.Id);
                yield return null;
                yield return CarsPlates(gc);
                foreach (string kind in new[] { "taxi", "police" }) yield return CarsFleet(gc, kind);
                yield return CarsLevels(gc);
                yield return CarsWorn(gc);
                yield return CarsWrecks(gc);
                foreach (string kind in new[] { "sedan", "van", "suv", "atv" }) yield return CarsAtTheWheel(gc, kind);
            }
            finally
            {
                Time.timeScale = 1f;
                gc.ScriptedDriving = null;
                Film(gc, false);
                if (gc.Player.Vehicle != null) gc.ExitVehicle(true);
                RemoveZombies(gc);
                s.Weather.Hold(WeatherKind.Clear);
                SkipTo(gc, 11.0);
            }
        }

        private static Vector3 CarsPlace(GameController gc, int i) => CountryLane.At(gc, CarsRow + i * CarsApart, -2f);

        /// <summary>The camera round a vehicle: how far to its right, up and ahead, in metres for a saloon and wider for a larger one.</summary>
        private IEnumerator CarsPicture(GameController gc, string name, VehicleView car, Vector3 eye, float fov = 40f)
        {
            float k = Mathf.Max(car.Def.SizeZ / 4.7f, car.Figures.Roof / 1.75f), over = car.Def.SizeZ * 0.5f * Mathf.Sign(eye.z) * Mathf.Min(1f, Mathf.Abs(eye.z));
            var at = new Vector3(0f, car.Figures.Roof * 0.46f, 0f);
            yield return DrivingPicture(gc, name, car, new Vector3(eye.x * k, eye.y * Mathf.Max(1f, k), over + eye.z * k), at, fov);
        }

        private IEnumerator CarsEach(GameController gc, string kind, Action<VehicleView> done)
        {
            GameSession s = gc.Session;
            VehicleView car = null;
            yield return DrivingCar(gc, kind, CountryLane.At(gc, CarsStand, -1f), CountryLane.Yaw + 28f, "cars:" + kind, v => car = v);
            if (car == null) yield break;
            VehicleState v = s.World.Vehicles[car.Id];
            if (car.Kit.Bar != null) v.Fitted[VehicleFitRules.Lightbar] = "lightbar";
            StandAndLook(gc, Ground(gc, car.transform.position + car.transform.right * 9f), car.transform.position);
            yield return Until(() => car.Speed < 0.02f, 4f);
            yield return Seconds(0.5f);
            CarsStands(gc, car, kind);
            yield return CarsPicture(gc, $"cars_{kind}_1_front", car, new Vector3(3.4f, 1.45f, 2.6f));
            yield return CarsPicture(gc, $"cars_{kind}_2_side", car, new Vector3(6.2f, 1.15f, 0f));
            yield return CarsPicture(gc, $"cars_{kind}_3_rear", car, new Vector3(3.2f, 1.7f, -2.7f));
            v.DoorsOpen = (1 << Mathf.Max(1, car.Figures.Doors.Length)) - 1;
            if (car.Figures.Doors.Length == 0) v.DoorsOpen = 0;
            v.HoodOpen = v.TrunkOpen = v.GloveboxOpen = true;
            yield return Seconds(1.8f);
            CarsOpen(car, kind);
            yield return CarsPicture(gc, $"cars_{kind}_4_open", car, new Vector3(3.6f, 2.1f, 2.7f), 46f);
            yield return CarsPicture(gc, $"cars_{kind}_5_open_rear", car, new Vector3(3.2f, 1.9f, -3f), 46f);
            v.DoorsOpen = 0;
            v.HoodOpen = v.TrunkOpen = v.GloveboxOpen = false;
            yield return Seconds(1.4f);
            done(car);
        }

        /// <summary>It stands on the road as it was modelled: wheels in their places and on the ground.</summary>
        private void CarsStands(GameController gc, VehicleView car, string kind)
        {
            float rise = 0f, off = 0f;
            for (int i = 0; i < 4; i++)
            {
                Transform hub = car.Body.Wheels[i];
                rise = Mathf.Max(rise, Mathf.Abs(hub.localPosition.y - car.Def.WheelRadius));
                Vector3 low = hub.position - car.transform.up * car.Def.WheelRadius;
                if (Physics.Raycast(low + Vector3.up, Vector3.down, out RaycastHit ground, 3f, Layers.PlacementSurfaceMask, QueryTriggerInteraction.Ignore)) off = Mathf.Max(off, Mathf.Abs(low.y - ground.point.y));
                else off = 9f;
            }
            Check(rise < 0.035f && off < 0.04f, $"The {kind} stands as it was modelled: wheels {rise * 100f:0.0} cm from their places, {off * 100f:0.0} cm from the ground ({car.Body.Lods})");
        }

        /// <summary>The handles are where the open doors are, the lids stand open, and the aim finds each part.</summary>
        private void CarsOpen(VehicleView car, string kind)
        {
            int doors = car.Figures.Doors.Length, met = 0;
            for (int i = 0; i < doors; i++)
            {
                Vector3 handle = car.DoorHandle(i);
                if (car.PartAt(handle).Part == VehiclePart.Door && car.PartAt(handle).Door == i) met++;
            }
            bool lids = car.Body.Lids.All(l => l.Share > 0.99f) && (car.Body.Bonnet == null || car.Body.Bonnet.Share > 0.99f);
            Check(met == doors && lids, $"Everything on the {kind} is open: the hand finds {met} of {doors} doors by their handles, {car.Body.Lids.Length} lids behind");
        }

        // ------------------------------------------------------------------ the row

        private IEnumerator CarsInARow(GameController gc, List<VehicleView> row)
        {
            GameSession s = gc.Session;
            if (row.Count == 0) yield break;
            Vector3 middle = CountryLane.At(gc, CarsRow + (row.Count - 1) * CarsApart * 0.5f, -2f), front = CountryLane.Right;
            StandAndLook(gc, Ground(gc, middle + front * 14f), middle);
            yield return Seconds(2f);
            Film(gc, true);
            void Front(float away, float up, float aside, float fov) => PlaceCamera(gc, Ground(gc, middle + front * away + CountryLane.Way * aside) + Vector3.up * up, middle + Vector3.up * 0.8f, fov);
            Front(23f, 2.6f, 0f, 46f);
            yield return Seconds(1f);
            yield return Capture("cars_row_1_noon");
            yield return MeasureFrames("ten vehicles in a row by noon", 3f);
            Front(9f, 1.6f, -19f, 50f);
            yield return Seconds(0.6f);
            yield return Capture("cars_row_2_noon_along");
            SkipTo(gc, 17.6);
            yield return Seconds(3f);
            Front(20f, 1.7f, -10f, 48f);
            yield return Capture("cars_row_3_low_sun");
            SkipTo(gc, 14.0);
            s.Weather.Hold(WeatherKind.Storm);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.9f, 60f);
            gc.Wet.Settle();
            yield return Seconds(2f);
            Front(7f, 1.6f, -16f, 46f);
            yield return Capture("cars_row_4_rain");
            if (row.Count > 0)
            {
                Vector3 side = row[0].transform.position;
                PlaceCamera(gc, side + row[0].transform.forward * 3.6f - row[0].transform.right * 1.7f + Vector3.up * 1.35f, side + Vector3.up * 0.85f + row[0].transform.forward * 1f, 40f);
                yield return Seconds(0.4f);
                yield return Capture("cars_row_5_rain_near");
            }
            s.Weather.Hold(WeatherKind.Clear);
            SkipTo(gc, 22.5);
            foreach (VehicleView v in row)
            {
                VehicleState state = s.World.Vehicles[v.Id];
                state.EngineOn = true;
                v.Lights = VehicleView.LightMode.On;
                if (v.Kit.Bar != null) state.LightbarOn = true;
            }
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.05f, 60f);
            yield return Seconds(2f);
            Check(row.All(v => v.HeadlightsOn), $"The lights of {row.Count(v => v.HeadlightsOn)} of {row.Count} vehicles are on");
            Front(21f, 2.4f, -8f, 48f);
            yield return Capture("cars_row_6_night");
            yield return MeasureFrames("ten vehicles in a row with their lights on", 3f);
            PlaceCamera(gc, Ground(gc, middle - front * 13f - CountryLane.Way * 12f) + Vector3.up * 2.1f, middle + Vector3.up * 0.8f, 50f);
            yield return Seconds(0.6f);
            yield return Capture("cars_row_7_night_behind");
            foreach (VehicleView v in row)
            {
                VehicleState state = s.World.Vehicles[v.Id];
                if (state.DefId != "pickup" && state.DefId != "van") continue;
                // Photograph the same road and lenses with the gate or doors out of the way, then across the beams.
                Vector3 back = v.transform.position + v.transform.forward * v.Figures.Tail;
                PlaceCamera(gc, back - v.transform.forward * 3.9f + v.transform.right * 0.8f + Vector3.up * 1.5f, back + Vector3.up, 43f);
                yield return Seconds(0.6f);
                Light[] lamps = v.GetComponentsInChildren<Light>().Where(l => l.name == "Taillight").ToArray();
                bool lit = lamps.Length == 2 && lamps.All(l => l.enabled && l.intensity > 0f);
                yield return Capture($"cars_row_8_{state.DefId}_closed");
                state.TrunkOpen = true;
                yield return Seconds(1.8f);
                Check(lit && v.Body.Lids.Length > 0 && v.Body.Lids.All(l => l.Share > 0.99f) && lamps.All(l => !l.enabled),
                    $"The open back of the {state.DefId} blocks both tail lights from shining on the road");
                yield return Capture($"cars_row_9_{state.DefId}_open");
                state.TrunkOpen = false;
            }
            foreach (VehicleView v in row)
            {
                s.World.Vehicles[v.Id].EngineOn = s.World.Vehicles[v.Id].LightbarOn = false;
                v.Lights = VehicleView.LightMode.Auto;
            }
            SkipTo(gc, 11.0);
            Film(gc, false);
            yield return Seconds(2f);
        }

        // ------------------------------------------------------------------ number plates

        /// <summary>Two sedans side by side: each wears its own number, and the one with a key the number on it.</summary>
        private IEnumerator CarsPlates(GameController gc)
        {
            GameSession s = gc.Session;
            var pair = new List<VehicleView>();
            foreach (string lockId in new[] { "Blue sedan · MB-2187", "" })
            {
                VehicleState v = VehicleService.Create(s.World, s.Content, s.Content.Vehicle("sedan"), CountryLane.At(gc, CarsStand + pair.Count * 2.5f, -1f).ToSim(), CountryLane.Yaw + 90f);
                v.SeedKey = "cars:plate:" + pair.Count;
                v.Paint = pair.Count * 2;
                v.LockId = lockId;
                s.World.AddVehicle(v);
                yield return Until(() => gc.Sync.VehicleViewOf(v.Id) != null, 10f);
                pair.Add(gc.Sync.VehicleViewOf(v.Id));
            }
            yield return Seconds(1f);
            Check(pair.All(v => v != null && v.Body.Signed == 2) && pair[0].Body.Number == "MB-2187" && pair[1].Body.Number != pair[0].Body.Number,
                $"Two sedans wear numbers of their own: {pair[0]?.Body.Number}, as on its key, and {pair[1]?.Body.Number}");
            if (pair.All(v => v != null))
            {
                StandAndLook(gc, Ground(gc, pair[0].transform.position + pair[0].transform.right * 6f), pair[0].transform.position);
                Film(gc, true);
                Vector3 nose = (pair[0].transform.position + pair[1].transform.position) * 0.5f + pair[0].transform.forward * 2.2f;
                PlaceCamera(gc, nose + pair[0].transform.forward * 3.4f + Vector3.up * 1.1f, nose + Vector3.up * 0.55f, 46f);
                yield return Seconds(0.8f);
                yield return Capture("cars_plates_1_front");
                Vector3 tail = nose - pair[0].transform.forward * 4.4f;
                PlaceCamera(gc, tail - pair[0].transform.forward * 9f + Vector3.up * 1.5f, tail + Vector3.up * 0.75f, 30f);
                yield return Seconds(0.8f);
                yield return Capture("cars_plates_2_behind_at_nine_metres");
                Film(gc, false);
            }
            foreach (VehicleView v in pair)
                if (v != null) s.World.RemoveVehicle(v.Id);
            yield return null;
        }

        /// <summary>Two of a fleet one behind the other: each shows on its side the end of its own plate.</summary>
        private IEnumerator CarsFleet(GameController gc, string kind)
        {
            GameSession s = gc.Session;
            var pair = new List<VehicleView>();
            for (int i = 0; i < 2; i++)
            {
                VehicleState v = VehicleService.Create(s.World, s.Content, s.Content.Vehicle(kind), CountryLane.At(gc, CarsStand + i * 5.8f, -1f).ToSim(), CountryLane.Yaw);
                v.SeedKey = $"cars:fleet:{kind}:{i}";
                s.World.AddVehicle(v);
                yield return Until(() => gc.Sync.VehicleViewOf(v.Id) != null, 10f);
                pair.Add(gc.Sync.VehicleViewOf(v.Id));
            }
            if (pair.All(v => v != null))
            {
                Vector3 middle = (pair[0].transform.position + pair[1].transform.position) * 0.5f, right = pair[0].transform.right;
                StandAndLook(gc, Ground(gc, middle + right * 7f), middle);
                Film(gc, true);
                PlaceCamera(gc, middle + right * 7.5f + Vector3.up * 1.5f, middle + Vector3.up * 0.65f, 52f);
                yield return Seconds(1f);
                string[] numbers = pair.Select(v => Art.CarForge.FleetNumber(v.Body.Number)).ToArray();
                Check(pair.All(v => v.Body.Signed == 4) && numbers[0] != numbers[1], $"Two of the kind {kind} show numbers of their own on their sides: {string.Join(" and ", numbers)}");
                yield return Capture($"cars_plates_3_{kind}_numbers");
                Film(gc, false);
            }
            else Line($"FAIL: no pair of the kind {kind} to read the numbers of");
            foreach (VehicleView v in pair)
                if (v != null) s.World.RemoveVehicle(v.Id);
            yield return null;
        }

        // ------------------------------------------------------------------ levels of detail

        /// <summary>
        /// Every change of a level as a player who walks away sees it, on High and on Low, where the changes come nearest: the same
        /// view with the one mesh and with the next, and the moment in which one fades into the other.
        /// </summary>
        private IEnumerator CarsLevels(GameController gc)
        {
            GameSession s = gc.Session;
            int before = QualitySettings.GetQualityLevel();
            float lens = gc.Settings.FieldOfView;
            foreach (string kind in new[] { "sedan", "ambulance" })
            {
                VehicleView car = null;
                yield return DrivingCar(gc, kind, CountryLane.At(gc, CarsStand, -1f), CountryLane.Yaw + 28f, "cars:levels:" + kind, v => car = v);
                if (car == null) continue;
                StandAndLook(gc, Ground(gc, car.transform.position + car.transform.right * 9f), car.transform.position);
                yield return Seconds(1f);
                Film(gc, true);
                try
                {
                    foreach (string quality in kind == "sedan" ? new[] { "High", "Low" } : new[] { "Low" })
                    {
                        QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, quality), true);
                        yield return Seconds(1f);
                        Vector3 middle = car.Body.Middle, way = (car.transform.forward * 0.72f + car.transform.right * 0.69f).normalized;
                        // Farther than the meadow reaches there are only trees that way, so from there one looks along the road.
                        void From(float away) => PlaceCamera(gc, away > 80f
                            ? CountryLane.At(gc, CountryLane.Along(car.transform.position) + away, -1f) + Vector3.up * 1.8f
                            : middle + way * away + Vector3.up * (0.1f * away / (1f + 0.08f * away) + 0.35f), middle, lens);
                        for (int i = 0; i + 1 < VehicleKit.Levels; i++)
                        {
                            float change = car.Body.ChangesAt(i, lens);
                            string name = $"cars_levels_{kind}_{quality.ToLowerInvariant()}_{i + 1}";
                            for (int k = 0; k < 2; k++)
                            {
                                From(change);
                                car.Body.Hold(i + k);
                                yield return Seconds(1f);
                                if (k == 0)
                                {
                                    bool hidden = Physics.Linecast(gc.CameraRig.Camera.transform.position, middle, out RaycastHit first, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && first.collider.GetComponentInParent<VehicleView>() != car;
                                    Check(!hidden, $"{quality}, the {kind} is in view from {change:0.0} m{(hidden ? ", hidden by " + first.collider.name : "")}");
                                }
                                yield return Capture($"{name}{(k == 0 ? "a_before" : "b_after")}");
                            }
                            car.Body.Hold(-1);
                            From(change * 0.9f);
                            yield return Seconds(1.2f);
                            string near = car.Body.Shown;
                            From(change * 1.1f);
                            yield return Seconds(0.12f);
                            yield return Capture(name + "c_fading");
                            yield return Seconds(1.2f);
                            Check(near == i.ToString() && car.Body.Shown == (i + 1).ToString(), $"{quality}, the {kind} changes from mesh {i} to {i + 1} at {change:0.0} m: {near} before, {car.Body.Shown} after");
                        }
                    }
                }
                finally
                {
                    car.Body.Hold(-1);
                    QualitySettings.SetQualityLevel(before, true);
                    Film(gc, false);
                }
                s.World.RemoveVehicle(car.Id);
                yield return null;
            }
        }

        // ------------------------------------------------------------------ worn, dented, burnt

        private IEnumerator CarsWorn(GameController gc)
        {
            GameSession s = gc.Session;
            foreach ((string name, string kind, float body, bool hit) in new[] { ("rusty", "hatchback", 8f, false), ("tired", "wagon", 45f, false), ("cab", "taxi", 88f, false), ("damaged", "sedan", 22f, true), ("damaged_van", "van", 60f, true) })
            {
                VehicleView car = null;
                yield return DrivingCar(gc, kind, CountryLane.At(gc, CarsStand, -1f), CountryLane.Yaw + 28f, "cars:" + name, v => car = v);
                if (car == null) continue;
                VehicleState v = s.World.Vehicles[car.Id];
                StandAndLook(gc, Ground(gc, car.transform.position + car.transform.right * 9f), car.transform.position);
                v.Body = body;
                if (hit)
                {
                    float x = car.Def.SizeX * 0.5f, z = car.Def.SizeZ * 0.5f;
                    DentRules.Add(v, car.Def, new Vec3(x * 0.6f, 0.68f, z), 19f);
                    DentRules.Add(v, car.Def, new Vec3(x * 0.1f, 0.6f, z), 12f);
                    DentRules.Add(v, car.Def, new Vec3(x, 0.75f, 0.35f), 15f);
                    DentRules.Add(v, car.Def, new Vec3(x, 0.7f, -1.3f), 11f);
                    DentRules.Add(v, car.Def, new Vec3(-x * 0.5f, 0.7f, -z), 14f);
                    v.WindowBroken = true;
                    float began = Time.realtimeSinceStartup;
                    yield return Until(() => car.BentPanels > 0 && !car.Body.Bending, 6f);
                    Check(car.BentPanels > 1, $"The blows bent {car.BentPanels} parts of the {kind}, seen after {Time.realtimeSinceStartup - began:0.00} s; smashed lamps: {car.BrokenLamps}");
                }
                yield return Seconds(1f);
                yield return CarsPicture(gc, $"cars_{name}_1", car, new Vector3(3.2f, 1.5f, 2.4f));
                yield return CarsPicture(gc, $"cars_{name}_2", car, new Vector3(4.6f, 1.2f, 0.4f));
                if (hit)
                {
                    yield return CarsPicture(gc, $"cars_{name}_3_window", car, new Vector3(-2.2f, 1.6f, 0.2f));
                    DentRules.Hammer(v);
                    v.Body = 100f;
                    DentRules.Hammer(v);
                    v.WindowBroken = false;
                    yield return Until(() => car.BentPanels == 0, 4f);
                    Check(v.Dents.Count == 0 && car.BentPanels == 0, $"Hammered out: {v.Dents.Count} marks, {car.BentPanels} bent parts");
                    yield return CarsPicture(gc, $"cars_{name}_4_repaired", car, new Vector3(3.2f, 1.5f, 2.4f));
                }
                if (name == "tired" || name == "cab")
                {
                    v.Fitted[VehicleFitRules.Lightbar] = "lightbar";
                    v.Fitted[VehicleFitRules.Ornament] = "hood_ornament";
                    v.LightbarOn = true;
                    yield return Seconds(1.2f);
                    Transform bar = car.transform.Find("Model/Lightbar"), ornament = car.transform.Find("Model/Bonnet/Ornament"), flash = car.transform.Find("Model/Flash");
                    Check(bar != null && ornament != null && flash != null && flash.GetComponent<Light>().enabled, $"A light bar flashes on the roof of the {kind} and an ornament stands on its bonnet");
                    yield return CarsPicture(gc, $"cars_{name}_3_fitted", car, new Vector3(2.4f, 2.1f, 3f));
                }
                s.World.RemoveVehicle(v.Id);
                yield return null;
            }
        }

        private IEnumerator CarsWrecks(GameController gc)
        {
            ResourceNodeDefinition def = gc.Session.Content.ResourceNodes["wreck_car"];
            var all = new GameObject("Wrecks of the tour");
            for (int i = 0; i < Art.CarForge.Wrecks + 2; i++)
            {
                bool picked = i >= Art.CarForge.Wrecks;
                var go = new GameObject("Wreck");
                go.transform.SetParent(all.transform, false);
                // On the ground itself: a lane's places lie a little above it, for cars to drop from.
                Vector3 place = CarsPlace(gc, i);
                place.y = gc.GroundHeight(place);
                go.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, CountryLane.Yaw + 90f + i * 37 % 50 - 25f, 0f));
                var node = new ResourceNodeState { DefId = def.Id, Depleted = picked, RemainingHarvests = picked ? 0 : def.Harvests };
                for (int k = 0; node.SeedKey.Length == 0 || node.LookOf(Art.CarForge.Wrecks) != i % Art.CarForge.Wrecks; k++) node.SeedKey = "tour:" + k;
                NodeVisuals.Build(go.transform, def, node);
            }
            Vector3 middle = CountryLane.At(gc, CarsRow + 4.5f * CarsApart, -2f), front = CountryLane.Right;
            StandAndLook(gc, Ground(gc, middle + front * 14f), middle);
            Film(gc, true);
            PlaceCamera(gc, Ground(gc, middle + front * 23f) + Vector3.up * 2.6f, middle + Vector3.up * 0.6f, 46f);
            yield return Seconds(1.5f);
            yield return Capture("cars_wrecks_1");
            for (int i = 0; i < 3; i++)
            {
                Transform wreck = all.transform.GetChild(new[] { 0, 3, 5 }[i]);
                PlaceCamera(gc, wreck.TransformPoint(new Vector3(-3.2f, 1.6f, 4.6f)), wreck.TransformPoint(new Vector3(0f, 0.6f, 0.2f)), 44f);
                yield return Seconds(0.8f);
                yield return Capture($"cars_wrecks_{i + 2}");
            }
            Transform last = all.transform.GetChild(Art.CarForge.Wrecks);
            PlaceCamera(gc, last.TransformPoint(new Vector3(-3.2f, 1.6f, 4.6f)), last.TransformPoint(new Vector3(0f, 0.6f, 0.2f)), 44f);
            yield return Seconds(0.8f);
            yield return Capture("cars_wrecks_5_picked_clean");
            Film(gc, false);
            Destroy(all);
            yield return null;
        }

        // ------------------------------------------------------------------ at the wheel

        /// <summary>
        /// The road in the headlights, from above the roof: lit from the bumper on without burning out to white, and fifteen metres
        /// ahead one still sees by them.
        /// </summary>
        private IEnumerator HeadlightsOnTheRoad(GameController gc, VehicleView car, string name)
        {
            Film(gc, true);
            DrivingFilm(gc, car, new Vector3(0f, 3.2f, 0.5f), new Vector3(0f, 0f, 12f), 60f);
            yield return Still(name);
            Camera camera = gc.CameraRig.Camera;
            int white = 0, all = 0;

            // How light the road is so far ahead of the bumper (linear, 0 to 1): the middle one of many places, so that no crack or line counts.
            float Road(float from, float to)
            {
                var light = new List<float>();
                white = all = 0;
                for (float ahead = from; ahead <= to; ahead += 0.25f)
                    for (float aside = -1f; aside <= 1f; aside += 0.2f)
                    {
                        Vector3 at = camera.WorldToScreenPoint(Ground(gc, car.transform.TransformPoint(new Vector3(aside, 0f, car.Def.SizeZ * 0.5f + ahead))));
                        int x = (int)at.x, y = (int)at.y;
                        if (at.z <= 0f || x < 0 || y < 0 || x >= Screen.width || y >= Screen.height) continue;
                        Color32 c = _shot[y * Screen.width + x];
                        Color l = ((Color)c).linear;
                        light.Add(0.2126f * l.r + 0.7152f * l.g + 0.0722f * l.b);
                        all++;
                        if (Mathf.Min(c.r, Mathf.Min(c.g, c.b)) >= 226) white++;
                    }
                light.Sort();
                return light.Count > 0 ? light[light.Count / 2] : 0f;
            }

            Time.timeScale = 0f;
            yield return Shoot();
            float far = Road(14f, 17f), near = Road(2.5f, 7f), burnt = white / Mathf.Max(1f, all);
            int places = all;
            VehicleView.LightMode was = car.Lights;
            car.Lights = VehicleView.LightMode.Off;
            yield return null;
            yield return Shoot();
            float dark = Road(14f, 17f);
            car.Lights = was;
            Time.timeScale = 1f;
            Film(gc, false);
            Check(places > 100 && near < 0.55f && burnt < 0.05f && near > far, $"The headlights light the road before the bumper without burning it out: {near:0.00} of white, {burnt * 100f:0.0} % of {places} places white");
            Check(far > dark * 2f, $"Fifteen metres ahead the road is {far / Mathf.Max(1e-5f, dark):0.0} times as light with them: {dark:0.000} -> {far:0.000}");
        }

        private IEnumerator CarsAtTheWheel(GameController gc, string kind)
        {
            VehicleView car = null;
            yield return DrivingCar(gc, kind, CountryLane.At(gc, 30f), CountryLane.Yaw, "cars:wheel:" + kind, v => car = v);
            if (car == null) yield break;
            yield return DrivingTakeWheel(gc, car);
            if (gc.Player.Vehicle != car)
            {
                Check(false, $"The survivor sits in the {kind}");
                yield break;
            }
            gc.CameraRig.Look(CountryLane.Yaw, 14f);
            yield return Seconds(1.2f);
            HumanoidRig rig = gc.Player.Rig;
            float head = car.transform.InverseTransformPoint(rig.HeadPosition).y + 0.13f;
            VehicleView.Grasp hands = car.HeldBy(rig);
            Vector3 eye = car.Figures.Eye.Local(), seen = car.transform.InverseTransformPoint(rig.HeadPosition);
            Check((car.Figures.Doors.Length == 0 || head < car.Figures.Roof) && hands.Holds(0.04f, 35f), $"The driver of the {kind} sits with the crown at {head:0.00} m under a roof of {car.Figures.Roof:0.00} m, both hands closed round the wheel, {hands}; the eyes of the view {Vector3.Distance(eye, seen) * 100f:0} cm from the head");
            yield return Capture($"cars_wheel_{kind}_1_behind");
            if (kind == "sedan")
            {
                int before = QualitySettings.GetQualityLevel();
                QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, "Low"), true);
                yield return Seconds(1.5f);
                Line($"On Low the driver sees mesh {car.Body.Shown} of the own vehicle from behind");
                yield return Capture("cars_wheel_sedan_1_behind_on_low");
                QualitySettings.SetQualityLevel(before, true);
                yield return Seconds(1f);
            }
            // As the player gets it by bringing the camera in: looking a little down, at the road, the wheel and the dials.
            gc.CameraRig.Look(CountryLane.Yaw, 14f);
            gc.CameraRig.SetFromSeat(true);
            float down = kind == "atv" ? CameraRig.SaddlePitch : CameraRig.SeatPitch;
            yield return Seconds(0.8f);
            Check(gc.CameraRig.FromSeat, $"The view from the seat of the {kind}");
            float end = kind == "atv" ? Art.CarForge.QuadSpeedEnd : Art.CarForge.SpeedEnd;
            string Dials() => $"the needles stand at {car.Body.Speed.Share * end:0} km/h" + (car.Body.Revs == null ? "" : $" and {car.Body.Revs.Share * Art.CarForge.RevsEnd:0} turns a minute, the tank at {car.Body.Fuel.Share * 100f:0} %") + $" (it does {car.Speed * 3.6f:0} km/h, the engine {car.Rpm:0})";
            Check(car.Body.Speed.Share < 0.02f && (car.Body.Revs == null || (Mathf.Abs(car.Body.Revs.Share * Art.CarForge.RevsEnd - car.Rpm) < 250f && Mathf.Abs(car.Body.Fuel.Share - Mathf.Clamp01(gc.Session.World.Vehicles[car.Id].Fuel / car.Def.FuelCapacity)) < 0.02f)), $"Standing in the {kind}, {Dials()}");
            yield return Capture($"cars_wheel_{kind}_2_seat");
            // At full lock both ways, standing: the hands go round with the rim and keep it in their fists.
            foreach (float way in new[] { 1f, -1f })
            {
                gc.ScriptedDriving = new Vector3(way, 0f, 1f);
                yield return Seconds(1f);
                hands = car.HeldBy(rig);
                string side = way > 0f ? "right" : "left";
                Check(hands.Holds(0.04f, 40f) && Mathf.Abs(car.HandsTurn - way) < 0.05f && Mathf.Abs(car.Body.Steering.Share - way) < 0.05f, $"At full lock to the {side} the wheel of the {kind} has turned with the hands, which still hold it, {hands}");
                yield return Capture($"cars_wheel_{kind}_2_seat_{side}");
            }
            gc.ScriptedDriving = new Vector3(0f, 0f, 1f);
            yield return Seconds(0.6f);
            gc.ScriptedDriving = null;
            gc.CameraRig.Look(CountryLane.Yaw + 58f, 16f);
            yield return Seconds(0.5f);
            yield return Capture($"cars_wheel_{kind}_3_aside");
            gc.CameraRig.Look(CountryLane.Yaw - 125f, 6f);
            yield return Seconds(0.5f);
            yield return Capture($"cars_wheel_{kind}_4_back");
            gc.CameraRig.Look(CountryLane.Yaw, down);
            float began = Time.time;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, CountryLane, 45f);
                return Time.time - began > 6f || CountryLane.Along(car.transform.position) > 200f;
            }, 8f);
            // The needle lags behind the engine for a moment after a shift.
            yield return Until(() =>
            {
                DrivingSteer(gc, car, CountryLane, 45f);
                return car.Body.Revs == null || Mathf.Abs(car.Body.Revs.Share * Art.CarForge.RevsEnd - car.Rpm) < 400f;
            }, 2f);
            Check(car.Speed > 5f && Mathf.Abs(car.Body.Speed.Share * end - car.Speed * 3.6f) < 6f && (car.Body.Revs == null || Mathf.Abs(car.Body.Revs.Share * Art.CarForge.RevsEnd - car.Rpm) < 700f), $"Driving the {kind}, {Dials()}");
            yield return Capture($"cars_wheel_{kind}_5_driving");
            if (kind == "sedan")
            {
                yield return MeasureFrames("the driver's seat", 3f, () => DrivingSteer(gc, car, CountryLane, 30f));
                yield return DrivingHalt(gc, car, CountryLane);
                SkipTo(gc, 22.5);
                car.Lights = VehicleView.LightMode.On;
                // With a flashlight left on, which must not shine over the dashboard.
                if (gc.Session.LightSlot < 0)
                {
                    Grant(gc.Session.Player.Inventory, "hand_torch", 1);
                    gc.Session.ToggleCarriedLight();
                }
                yield return Seconds(2.5f);
                Check(gc.Session.LightSlot >= 0 && !gc.CarriedLight.Active, $"A flashlight left on (slot {gc.Session.LightSlot}) is put down at the wheel (shines {gc.CarriedLight.Active})");
                yield return Capture("cars_wheel_sedan_6_night");
                yield return HeadlightsOnTheRoad(gc, car, "cars_wheel_sedan_6_night_road");
                gc.Session.ToggleCarriedLight();
                SkipTo(gc, 14.0);
                gc.Session.Weather.Hold(WeatherKind.Storm);
                yield return Until(() => gc.Session.WeatherNow.Rain > 0.9f, 60f);
                gc.Wet.Settle();
                yield return Seconds(2f);
                // The wipers at two places of their swing.
                yield return Capture("cars_wheel_sedan_7_rain");
                yield return Seconds(0.45f);
                yield return Capture("cars_wheel_sedan_7_rain_wiped");
                gc.Session.Weather.Hold(WeatherKind.Clear);
                SkipTo(gc, 11.0);
                yield return Until(() => gc.Session.WeatherNow.Rain < 0.05f, 60f);
            }
            gc.CameraRig.SetFromSeat(false);
            yield return DrivingHalt(gc, car, CountryLane);
            yield return DrivingLeave(gc, car, true);
        }

        // ------------------------------------------------------------------ the city

        /// <summary>The walkers and drivers of the streets around: many faces, and not the same one twice side by side.</summary>
        private void CarsPeople(GameController gc)
        {
            StreetTraffic traffic = gc.Session.Traffic;
            var walkers = traffic.Nearby.Select(d => (d.A, Rig: gc.Fleet.WalkerAt(d)?.GetComponentInChildren<HumanoidRig>(true))).Where(w => w.Rig != null).ToArray();
            var drivers = traffic.NearbyCars.Select(c => gc.Fleet.LocalBody(c)?.GetComponentInChildren<HumanoidRig>(true)).Where(r => r != null).ToArray();
            string[] models = walkers.Select(w => w.Rig.ModelName).Concat(drivers.Select(d => d.ModelName)).ToArray();
            string List() => string.Join(", ", models.GroupBy(m => m).OrderByDescending(m => m.Count()).Select(m => $"{m.Count()} {m.Key}"));
            Check(models.Distinct().Count() >= Mathf.Min(5, models.Length), $"{walkers.Length} walkers and {drivers.Length} drivers are of {models.Distinct().Count()} models: {List()}");
            int alike = 0, pairs = 0;
            foreach (var w in walkers)
            {
                var next = walkers.Where(o => o.Rig != w.Rig).OrderBy(o => Vec3.DistanceXZ(o.A, w.A)).FirstOrDefault();
                if (next.Rig == null || Vec3.DistanceXZ(next.A, w.A) > PersonLook.Together) continue;
                pairs++;
                if (next.Rig.ModelName == w.Rig.ModelName) alike++;
            }
            Check(alike * 10 <= pairs, $"Of {pairs} walkers {alike} have the face of whoever walks nearest to them");
        }

        private IEnumerator CarsStreets(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            GameSession s = gc.Session;
            if (!(layout.Chunks is BasinWorld basin) || !s.World.Settings.HasHillside())
            {
                Check(false, "The scene needs the coast");
                yield break;
            }
            SteadyBody(gc);
            TransitStop stop = basin.Stops.Single(t => t.Name == "Northbridge");
            SkipTo(gc, 15.5);
            yield return Visit(gc, stop.Arrival.ToUnity(), stop.Name);
            yield return Until(() => gc.Streets.Settled && gc.CityBuildings.Count > 0, 60f);
            yield return Seconds(4f);
            Vector3 centre = layout.Ground(1360, 6970).ToUnity(), eye = centre + new Vector3(0f, 2.1f, -16f), at = centre + new Vector3(0f, 16f, 78f);
            Film(gc, true);

            string InSight()
            {
                Plane[] sides = GeometryUtility.CalculateFrustumPlanes(gc.CameraRig.Camera);
                int parked = 0, passing = 0;
                foreach (LODGroup g in FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
                {
                    if (g.gameObject.layer != Layers.Vehicle || !GeometryUtility.TestPlanesAABB(sides, new Bounds(g.transform.position + Vector3.up, Vector3.one * 3f)) || Vector3.Distance(g.transform.position, gc.CameraRig.Camera.transform.position) > 220f) continue;
                    if (g.GetComponentInParent<VehicleView>() != null) parked++;
                    else passing++;
                }
                return $"{parked} parked and {passing} passing";
            }

            // The same place as in the scene atmosphere_draws, for the two to be compared.
            Aim(gc, eye, at, 61f);
            yield return Seconds(1.5f);
            Line($"In sight on the avenue: {InSight()}");
            yield return MeasureFrames("the avenue with its traffic", 4f);
            yield return Capture("cars_city_1_avenue");
            Aim(gc, centre + new Vector3(-2f, 1.7f, -16f), centre + new Vector3(0f, 1.2f, 30f), 50f);
            // Cars that are in the picture, and near enough to be seen as such.
            int Near()
            {
                Plane[] sides = GeometryUtility.CalculateFrustumPlanes(gc.CameraRig.Camera);
                return s.Traffic.Cars.Count(c => c.OnDuty && s.Traffic.Active(c) && Vec3.DistanceXZ(c.Vehicle.Position, gc.CameraRig.Camera.transform.position.ToSim()) < 45f
                    && GeometryUtility.TestPlanesAABB(sides, new Bounds(c.Vehicle.Position.ToUnity() + Vector3.up, Vector3.one * 3f)));
            }
            yield return Until(() => Near() > 1, 45f);
            Line($"In the picture of the traffic: {Near()} cars within 45 m");
            yield return Still("cars_city_2_traffic");
            CarsPeople(gc);
            // Those at the wheel hold it as the survivor does. (From eighteen meters on they are posed only fifteen times a second.)
            VehicleView.Grasp[] held = s.Traffic.Cars.Where(c => c.OnDuty && s.Traffic.Active(c)).Select(c => gc.Fleet.HeldIn(c)).Where(g => g.HasValue).Select(g => g.Value).ToArray();
            Check(held.Length > 0 && held.All(g => g.Askew < 35f && g.Palm < 35f), $"{held.Length} drivers of the traffic hold their wheels, at worst {(held.Length > 0 ? held.OrderBy(g => g.Askew).Last().ToString() : "none")}");

            // Sixty cars along the kerbs of the avenue.
            var added = new List<EntityId>();
            for (int i = 0; i < 60; i++)
            {
                VehicleDefinition def = s.Content.Vehicle(CarsKinds[i * 7 % (CarsKinds.Length - 1)]);
                Vector3 p = centre + new Vector3((i % 2 == 0 ? -1f : 1f) * 7.6f, 0f, -20f + i / 2 * 6.6f);
                VehicleState v = VehicleService.Create(s.World, s.Content, def, layout.Ground(p.ToSim().X, p.ToSim().Z), i % 2 == 0 ? 180f : 0f);
                v.SeedKey = "cars:kerb:" + i;
                v.Paint = i * 5;
                v.Body = 30f + i * 37 % 70;
                s.World.AddVehicle(v);
                added.Add(v.Id);
            }
            yield return Until(() => added.All(id => gc.Sync.VehicleViewOf(id) != null), 20f);
            yield return Seconds(3f);
            Aim(gc, eye, at - Vector3.up * 14f, 61f);
            yield return Seconds(1.5f);
            Line($"In sight on the full avenue: {InSight()}");
            yield return MeasureFrames("the avenue full of parked cars", 4f);
            yield return Capture("cars_city_3_sixty_cars");
            Aim(gc, centre + new Vector3(-4.6f, 1.6f, -14f), centre + new Vector3(-6.5f, 1f, 20f), 55f);
            yield return Seconds(0.8f);
            yield return Capture("cars_city_4_along_the_kerb");
            int before = QualitySettings.GetQualityLevel();
            QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, "Low"), true);
            yield return Seconds(2f);
            yield return Capture("cars_city_6_along_the_kerb_on_low");
            Aim(gc, eye, at - Vector3.up * 14f, 61f);
            yield return Seconds(1.5f);
            yield return MeasureFrames("the avenue full of parked cars on Low", 4f);
            yield return Capture("cars_city_7_sixty_cars_on_low");
            QualitySettings.SetQualityLevel(before, true);
            yield return Seconds(1f);
            SkipTo(gc, 21.5);
            yield return Seconds(3f);
            Aim(gc, eye, at - Vector3.up * 14f, 61f);
            yield return Seconds(1f);
            yield return MeasureFrames("the avenue full of parked cars at night", 4f);
            yield return Capture("cars_city_5_night");
            foreach (EntityId id in added) s.World.RemoveVehicle(id);
            SkipTo(gc, 11.0);
            Film(gc, false);
        }
    }
}
