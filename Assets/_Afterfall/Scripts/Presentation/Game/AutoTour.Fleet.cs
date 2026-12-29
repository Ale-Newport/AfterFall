using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's vehicles (<c>-afterfall-tour-scene fleet</c>): what stands in a residential street, at a station, a
    /// police station, a hospital, a workshop and a farm, and what drives downtown; what a police car and an ambulance hold; the
    /// light bars at night; the sedan, the van and the off-roader on the same road and the same field; and the tall ones thrown
    /// about.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterFleetScenes() => _scenes["fleet"] = FleetScene;

        private IEnumerator FleetScene(GameController gc)
        {
            GameSession s = gc.Session;
            if (s.World.Layout.Size < 10000f)
            {
                Line("FAIL: the fleet scene needs the coast (the default world of the scenes)");
                yield break;
            }
            SteadyBody(gc);
            SkipTo(gc, 11.0);
            s.Weather.Hold(WeatherKind.Clear);
            try
            {
                yield return FleetPlace(gc, "a residential street", new Vec3(1508f, 0f, 6302f), 24f, "fleet_01_residential_street", 15f, 2.6f, "hatchback");
                yield return FleetDowntown(gc);
                yield return FleetPlace(gc, "the station at Gullhaven", new Vec3(919f, 0f, 3515f), 26f, "fleet_03_station_taxis", 17f, 3.2f, "taxi");
                yield return FleetTrackEnd(gc);
                yield return FleetPlace(gc, "the workshops of Freight End", new Vec3(643f, 0f, 6599f), 28f, "fleet_04_workshops", 17f, 3.4f, "pickup", "van");
                yield return FleetPlace(gc, "the barns of a farm", new Vec3(9104f, 0f, 5261f), 24f, "fleet_05_farm", 13f, 2.6f, "pickup");
                yield return FleetPlace(gc, "the hospital", new Vec3(1812f, 0f, 6920f), 24f, "fleet_06_hospital", 15f, 2.8f, "ambulance");
                yield return FleetHolds(gc, new Vec3(1812f, 0f, 6920f), "ambulance", "fleet_07_ambulance_holds");
                yield return FleetPlace(gc, "the police station", new Vec3(1297f, 0f, 6771f), 26f, "fleet_08_police_station", 19f, 3f, "police");
                yield return FleetHolds(gc, new Vec3(1297f, 0f, 6771f), "police", "fleet_09_police_car_holds");
                yield return FleetLights(gc, new Vec3(1297f, 0f, 6771f));
                yield return FleetDrives(gc);
            }
            finally
            {
                Time.timeScale = 1f;
                gc.ScriptedDriving = null;
                Film(gc, false);
                gc.Ui.CloseWindow();
                if (gc.Player.Vehicle != null) gc.ExitVehicle(true);
                RemoveZombies(gc);
                s.Player.Vitals.Wounds.Clear();
                s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
                s.Weather.Hold(WeatherKind.Clear);
            }
        }

        // ------------------------------------------------------------------ what stands where

        private static List<VehicleState> FleetNear(GameController gc, Vec3 at, float reach) =>
            gc.Session.World.Vehicles.Values.Where(v => Vec3.DistanceXZ(v.Position, at) < reach).OrderBy(v => v.SeedKey, StringComparer.Ordinal).ToList();

        private string FleetKinds(IEnumerable<string> ids) =>
            string.Join(", ", ids.GroupBy(id => id).OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).Select(g => $"{g.Count()} {FleetWord(_boot.Game.Session.Content.Vehicle(g.Key))}"));

        /// <summary>Goes to a place, says what stands there, and takes its picture.</summary>
        private IEnumerator FleetPlace(GameController gc, string label, Vec3 at, float reach, string picture, float distance, float height, params string[] expected)
        {
            yield return FleetGo(gc, at, label);
            List<VehicleState> here = FleetNear(gc, at, reach);
            yield return Until(() => here.All(v => gc.Sync.VehicleViewOf(v.Id) != null), 15f);
            Check(expected.All(id => here.Any(v => v.DefId == id)), $"At {label} stand: {FleetKinds(here.Select(v => v.DefId))} ({here.Count(v => v.Locked)} locked)");
            foreach (VehicleState v in here)
            {
                VehicleView view = gc.Sync.VehicleViewOf(v.Id);
                if (view == null) continue;
                float tilt = Vector3.Angle(view.transform.up, Vector3.up), off = view.transform.position.y - gc.GroundHeight(view.transform.position);
                string into = FleetStuckIn(view);
                Check(tilt < 14f && Mathf.Abs(off) < 0.6f && into == null, $"The {FleetWord(view.Def)} stands on its wheels (tilt {tilt:0} degrees, {off:0.00} m off the ground), {(into == null ? "clear of walls, trees and other vehicles" : "but in " + into)}");
            }
            if (here.Count == 0) yield break;
            yield return FleetFilm(gc, here, distance, height);
            yield return Capture(picture);
            Film(gc, false);
        }

        /// <summary>The taxis of the station wait on asphalt beside the road, and its track ends at a buffer stop that the railcar halts before.</summary>
        private IEnumerator FleetTrackEnd(GameController gc)
        {
            var basin = (BasinWorld)gc.Session.World.Layout.Chunks;
            TransitStop station = basin.Stops.First(t => t.Mode == "Rail" && t.Name == "Gullhaven");
            ChunkContent c = gc.Session.World.Layout.EnsureChunk(WorldLayout.ChunkOf(station.Position.X), WorldLayout.ChunkOf(station.Position.Z));
            List<VehicleState> cabs = FleetNear(gc, station.Position, 45f).Where(v => v.DefId == FleetRules.Taxi).ToList();
            int paved = cabs.Count(v => c.Props.Any(p => p.Kind == BasinWorld.RankKind && Vec3.DistanceXZ(p.Position, v.Position) < 1.5f));
            Check(cabs.Count > 0 && paved == cabs.Count, $"{paved} of {cabs.Count} taxis at the station stand on the asphalt made for them");

            PropPlacement stop = c.Props.Where(p => p.Kind == BasinWorld.RailEndKind).OrderBy(p => Vec3.DistanceXZ(p.Position, station.Position)).First();
            Vector3 end = stop.Position.ToUnity();
            yield return Until(() => Physics.OverlapSphere(end + Vector3.up * 0.6f, 1.5f).Any(o => o.name == "Buffer stop"), 15f);
            Check(Physics.OverlapSphere(end + Vector3.up * 0.6f, 1.5f).Any(o => o.name == "Buffer stop"), "A buffer stop stands at the end of the track");
            TransitLine line = basin.Lines.First(l => l.From == station || l.To == station);
            VehicleState car = line.CreateVehicle();
            line.Locate(line.HalfPeriod * (line.From == station ? 4 : 5) - line.Phase + 1, car);
            float nose = Vec3.DistanceXZ(car.Position, stop.Position) - 6.5f;
            Check(nose > 1f && nose < 4f, $"The railcar halts with its nose {nose:0.0} m from the end of the track");
            Film(gc, true);
            Vector3 beam = end + Vector3.up * 0.8f;
            PlaceCamera(gc, EyeFor(gc, beam, 5.5f, 1.8f, stop.Yaw + 150f, 52f), beam, 52f);
            yield return Seconds(1f);
            yield return Capture("fleet_03_end_of_the_track");
            Film(gc, false);
        }

        /// <summary>Puts the camera where it has the largest group of them whole in the picture, from end to end.</summary>
        private IEnumerator FleetFilm(GameController gc, List<VehicleState> cars, float distance, float height)
        {
            var ends = new List<Vector3>();
            foreach (VehicleState v in cars)
            {
                VehicleDefinition def = gc.Session.Content.Vehicle(v.DefId);
                Vector3 roof = v.Position.ToUnity() + Vector3.up * (def.SizeY + 0.45f), along = Quaternion.Euler(0f, v.Yaw, 0f) * Vector3.forward * (def.SizeZ * 0.5f);
                ends.Add(roof);
                ends.Add(roof + along);
                ends.Add(roof - along);
            }
            List<Vector3> group = GroupIn(ends, 21f, out Vector3 middle);
            Film(gc, true);
            Vector3 eye = EyeFor(gc, middle, group, distance, height, float.NaN, 52f, out int seen);
            PlaceCamera(gc, eye, middle - Vector3.up * 1.2f, 52f);
            yield return Seconds(1f);
            Line($"In the picture: {seen} of {group.Count} ends and roofs of {cars.Count}");
        }

        /// <summary>The first solid thing that stands where the vehicle does, or null.</summary>
        private static string FleetStuckIn(VehicleView car)
        {
            Vector3 half = new Vector3(car.Def.SizeX * 0.5f - 0.1f, 0.3f, car.Def.SizeZ * 0.5f - 0.1f);
            foreach (Collider c in Physics.OverlapBox(car.transform.position + car.transform.up * 0.95f, half, car.transform.rotation, ViewMask & ~(1 << Layers.Terrain), QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(car.transform)) return c.name;
            return null;
        }

        /// <summary>The free ground beside a vehicle, on the side away from the wall.</summary>
        private static Vector3 FleetBeside(GameController gc, VehicleState v)
        {
            Vector3 car = v.Position.ToUnity(), side = Quaternion.Euler(0f, v.Yaw, 0f) * Vector3.right * (gc.Session.Content.Vehicle(v.DefId).SizeX * 0.5f + 0.9f);
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource, Layers.Vehicle);
            bool Free(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 1.6f, 0.4f, solid, QueryTriggerInteraction.Ignore);
            Vector3 right = Ground(gc, car + side);
            return Free(right) ? right : Ground(gc, car - side);
        }

        private static string FleetWord(VehicleDefinition def) => def.Name.ToLowerInvariant();

        private IEnumerator FleetGo(GameController gc, Vec3 at, string label)
        {
            float began = Time.realtimeSinceStartup;
            // From a way off: what belongs to a place does not appear where the survivor stands.
            yield return gc.TeleportTo(gc.Session.World.Layout.Ground(at.X + 16f, at.Z + 12f).ToUnity(), label, false, P(90f));
            yield return Until(() => gc.IsWorldReadyAt(gc.Player.transform.position) && gc.NavReady && !gc.NavBaking, 40f);
            yield return Until(() => gc.Streets == null || gc.Streets.Settled, 40f);
            // What stands here is made a moment after the arrival, and none of it beside the survivor: closer only then.
            long chunk = ChunkContent.ChunkKey(WorldLayout.ChunkOf(at.X), WorldLayout.ChunkOf(at.Z));
            yield return Until(() => gc.Session.World.SeededChunks.Contains(chunk), 10f);
            // Off the carriageway and out of the vehicles, now that both are there.
            Vector3 middle = Ground(gc, at.ToUnity());
            StandAndLook(gc, FreeSpotNear(gc, middle, 6f), middle);
            RemoveZombies(gc);
            // Loading another part of the world has its own time.
            _sceneEnd += Time.realtimeSinceStartup - began;
            yield return Seconds(1.5f);
        }

        // ------------------------------------------------------------------ what drives downtown

        private IEnumerator FleetDowntown(GameController gc)
        {
            GameSession s = gc.Session;
            Vec3 heart = Avenue(s, 1, 26f, 0f);
            yield return FleetGo(gc, Avenue(s, 3, 16f, 6f), "downtown Northbridge");
            var seen = new Dictionary<int, string>();
            List<StreetTraffic.Car> About(float reach) => s.Traffic.Cars.Where(c => c.OnDuty && s.Traffic.Active(c) && Vec3.DistanceXZ(c.Vehicle.Position, heart) < reach).ToList();
            yield return Until(() => About(60f).Count > 2, 30f);
            Film(gc, true);
            Vector3 middle = heart.ToUnity() + Vector3.up * 1.6f;
            Vector3 eye = EyeFor(gc, middle, 21f, 3.2f, NorthbridgeJunction.Heading(3), 55f);
            PlaceCamera(gc, eye, middle, 55f);
            Camera lens = gc.CameraRig.Camera;
            List<StreetTraffic.Car> InPicture() => About(60f).Where(c =>
            {
                Vector3 p = lens.WorldToViewportPoint(c.Vehicle.Position.ToUnity() + Vector3.up);
                return p.z > 7f && p.z < 45f && p.x > 0.06f && p.x < 0.94f;
            }).ToList();
            void Watch()
            {
                foreach (StreetTraffic.Car c in About(70f)) seen[c.Slot] = c.Vehicle.DefId;
            }
            yield return Until(() =>
            {
                Watch();
                return InPicture().Select(c => c.Vehicle.DefId).Distinct().Count() >= 3;
            }, 60f);
            Line($"In the picture: {FleetKinds(InPicture().Select(c => c.Vehicle.DefId))}");
            yield return Still("fleet_02_downtown");
            yield return MeasureFrames("the traffic downtown", 4f, Watch);
            yield return Until(() =>
            {
                Watch();
                return seen.Values.Distinct().Count() >= 5;
            }, 60f);
            Film(gc, false);
            Check(seen.Values.Distinct().Count() >= 4 && seen.Values.Contains("taxi"), $"Past one crossing downtown drove: {FleetKinds(seen.Values)}");
        }

        // ------------------------------------------------------------------ what they hold

        private static string FleetCargo(GameController gc, Inventory box)
        {
            string[] things = box == null ? Array.Empty<string>() : box.Totals().OrderBy(t => t.Key, StringComparer.Ordinal).Select(t => $"{t.Value} {gc.Session.Content.Items.Get(t.Key).Name}").ToArray();
            return things.Length == 0 ? "nothing" : string.Join(", ", things);
        }

        /// <summary>Says what each vehicle of a kind here holds, opens the fullest, and shows its cargo beside the backpack.</summary>
        private IEnumerator FleetHolds(GameController gc, Vec3 at, string kind, string picture)
        {
            GameSession s = gc.Session;
            List<VehicleState> here = FleetNear(gc, at, 30f).Where(v => v.DefId == kind).ToList();
            VehicleDefinition def = s.Content.Vehicle(kind);
            foreach (VehicleState v in here)
                Line($"{def.Name}, {(v.Locked ? "locked" : "open")}, {v.Fuel:0} L: in the {VehicleWords.Cargo(def)} {FleetCargo(gc, v.Storage)}; in the glovebox {FleetCargo(gc, v.Glovebox)}");
            VehicleState full = here.OrderByDescending(v => v.Storage.Totals().Count).FirstOrDefault();
            Check(full != null && full.Storage.Totals().Count > 0, $"One of {here.Count} {def.Name} holds something");
            Check(here.All(v => v.Fitted.TryGetValue(VehicleFitRules.Lightbar, out string bar) && bar == "lightbar"), "Each has its light bar from the factory");
            if (full == null) yield break;
            VehicleView view = gc.Sync.VehicleViewOf(full.Id);
            if (view == null)
            {
                Check(false, "It stands before the survivor");
                yield break;
            }
            StandAndLook(gc, Ground(gc, view.transform.position - view.transform.forward * (def.SizeZ * 0.5f + 1.1f)), view.transform.position);
            yield return Seconds(1f);
            if (full.Locked)
            {
                OpResult smashed = s.Vehicles.SmashWindow(full.Id);
                Check(smashed.Ok, $"It is locked: {smashed.Message}");
                s.Player.Vitals.Wounds.Clear();
                full.AlarmUntil = 0;
            }
            OpResult open = s.Vehicles.SetTrunk(full.Id, true);
            Check(open.Ok, $"Its {VehicleWords.TrunkDoor(def)}: {open.Message}");
            yield return Seconds(1.2f);
            gc.OpenVehicle(view, VehicleWindow.Mode.Cargo);
            // A step up to it, and the hands go in.
            yield return Until(() => gc.Player.Rig.Action == BodyAction.Search, 4f);
            yield return Seconds(1.2f);
            Check(gc.Ui.CurrentWindow is VehicleWindow, "Its cargo is shown beside the backpack");
            HandsWithin(gc, view, false);
            if (view.Body.Lids.Length == 2)
            {
                // Both doors screen the hands from the side. Look out from the treatment room instead.
                Camera side = SideCamera(gc);
                Vector3 eye = view.transform.TransformPoint(0.55f, 1.44f, view.Figures.Tail + 1.5f);
                Look(side, eye, view.transform.TransformPoint(0f, 1.02f, view.Figures.Tail));
                Instruments(gc, false);
                side.enabled = true;
                yield return Still(picture + "_hands");
                Instruments(gc, true);
                UnityEngine.Object.Destroy(side.gameObject);
            }
            else yield return FromBeside(gc, gc.Player.Rig.GripPoint(true), 1.8f, 0.25f, 0.75f, picture + "_hands");
            yield return Capture(picture);
            gc.Ui.CloseWindow();
            yield return Seconds(0.3f);
            gc.OpenVehicle(view);
            yield return Seconds(0.8f);
            yield return Capture(picture + "_overview");
            gc.Ui.CloseWindow();
            // Whoever stood between its doors steps back, and only then do they swing.
            gc.VehicleAction(view, new VehicleView.Aimed(VehiclePart.Trunk), s.Vehicles.SetTrunk(full.Id, false));
            yield return Until(() => view.Body.Lids.All(l => l.Share < 0.9f), 4f);
            Vector3 stands = view.transform.InverseTransformPoint(gc.Player.transform.position);
            float back = view.Figures.Tail - stands.z;
            Check(back > view.Figures.LidSweep + 0.2f || back < 0f, $"They shut before the survivor, {back:0.00} m behind it, and not through them (they swing {view.Figures.LidSweep:0.00} m out)");
            yield return Capture(picture + "_shutting");
            yield return Seconds(0.8f);
        }

        /// <summary>Whether both hands are in the open trunk or load space, or under the hood, and not up at the lid or out at a door.</summary>
        private void HandsWithin(GameController gc, VehicleView view, bool hood)
        {
            float skin = hood ? view.Figures.Nose : -view.Figures.Tail, least = float.MaxValue, highest = 0f, widest = 0f;
            foreach (bool right in new[] { false, true })
            {
                Vector3 hand = view.transform.InverseTransformPoint(gc.Player.Rig.GripPoint(right));
                least = Mathf.Min(least, skin - (hood ? hand.z : -hand.z));
                highest = Mathf.Max(highest, hand.y);
                widest = Mathf.Max(widest, Mathf.Abs(hand.x));
            }
            float edge = hood ? view.Figures.BonnetHand.Y + 0.15f : view.Figures.LidLow + 0.4f;
            Check(gc.Player.Rig.Action == BodyAction.Search && least > 0.05f && highest < edge && widest < view.Figures.Side, $"Both hands are {(hood ? "under the hood" : "in the " + VehicleWords.Cargo(view.Def))} of the {FleetWord(view.Def)}: at least {least * 100f:0} cm in over the edge, {highest:0.00} m up, {widest:0.00} m from the middle");
        }

        // ------------------------------------------------------------------ light bars at night

        private IEnumerator FleetLights(GameController gc, Vec3 at)
        {
            GameSession s = gc.Session;
            SkipTo(gc, 22.0);
            yield return Seconds(1.5f);
            List<VehicleState> cars = FleetNear(gc, at, 26f).Where(v => v.DefId == "police").ToList();
            if (cars.Count == 0)
            {
                Check(false, "Police cars stand here at night");
                yield break;
            }
            RemoveZombies(gc);
            int marks = cars.Sum(v => v.Dents.Count);
            var near = new List<ZombieState>();
            foreach (VehicleState v in cars)
            {
                v.Battery = 90f;
                Vector3 car = v.Position.ToUnity();
                StandAndLook(gc, FleetBeside(gc, v), car);
                yield return Seconds(0.4f);
                OpResult on = s.Vehicles.SetLightbar(v.Id, true);
                Check(on.Ok, on.Message);
            }
            VehicleState lead = cars[cars.Count - 1];
            for (int i = 0; near.Count < 4 && i < 40; i++)
            {
                Vector3 p = lead.Position.ToUnity() + Quaternion.Euler(0f, i * 47f, 0f) * Vector3.forward * (30f + i % 3 * 4f);
                if (UnityEngine.AI.NavMesh.SamplePosition(p, out UnityEngine.AI.NavMeshHit hit, 2f, UnityEngine.AI.NavMesh.AllAreas)) near.Add(s.Zombies.Spawn(hit.position.ToSim(), "wanderer", s.Rng));
            }
            bool Comes(ZombieState z) => z.Mode == ZombieMode.Investigate || z.Mode == ZombieMode.Chase;
            yield return Until(() => near.Count(Comes) >= 3, 10f);
            VehicleView view = gc.Sync.VehicleViewOf(lead.Id);
            Check(near.Count(Comes) > 0 && view != null && view.SirenAudible, $"The light bars and the siren call the infected: {near.Count(Comes)} of {near.Count} about 30 m away come, the siren sounds {view != null && view.SirenAudible}");
            foreach (ZombieState z in near) s.Zombies.Hold(z.Id, 60f);
            yield return FleetFilm(gc, cars, 15f, 2.8f);
            yield return Capture("fleet_10_light_bars");
            yield return MeasureFrames("three light bars at night", 3f);
            Film(gc, false);
            Check(cars.Sum(v => v.Dents.Count) == marks, $"Nobody ran into the parked cruisers meanwhile ({cars.Sum(v => v.Dents.Count) - marks} new marks)");
            foreach (VehicleState v in cars) s.Vehicles.SetLightbar(v.Id, false);
            RemoveZombies(gc);
            SkipTo(gc, 11.0);
            yield return Seconds(1f);
        }

        // ------------------------------------------------------------------ on the road and in the field

        private sealed class FleetFigures
        {
            public float ToSixty, Stands, Field, Lean, Rides;
        }

        private IEnumerator FleetDrives(GameController gc)
        {
            Lane lane = CountryLane;
            yield return DrivingTo(gc, lane, "a country road");
            yield return Until(() => gc.Woods == null || gc.Woods.Settled, 40f);
            // The side of the road with the longest open field beside its second half.
            float aside = 0f, open = 0f;
            foreach (float a in new[] { 9f, 11f, 13f, 15f, -9f, -11f, -13f, -15f, -17f })
            {
                Vector3 from = lane.At(gc, FieldFrom, a) + Vector3.up * 1.6f, to = lane.At(gc, FieldFrom + 170f, a) + Vector3.up * 1.6f;
                float free = Physics.SphereCast(from, 1.2f, to - from, out RaycastHit hit, 170f, ViewMask & ~(1 << Layers.Terrain), QueryTriggerInteraction.Ignore) ? hit.distance : 170f;
                if (free <= open) continue;
                open = free;
                aside = a;
            }
            Check(open > 90f, $"The field beside the road is open for {open:0} m, {aside:0} m from the lane");
            var all = new Dictionary<string, FleetFigures>();
            foreach (string id in new[] { "sedan", "van", "suv" })
            {
                var f = new FleetFigures();
                all[id] = f;
                yield return FleetDrive(gc, id, lane, aside, open, f);
            }
            foreach (string id in new[] { "sedan", "van", "ambulance" }) yield return FleetSwerve(gc, id, lane, all);
            FleetFigures sedan = all["sedan"], van = all["van"], suv = all["suv"];
            Check(van.ToSixty > sedan.ToSixty && van.Stands > sedan.Stands * 1.1f, $"The van drives like a heavy vehicle: {van.ToSixty:0.0} s and {van.Stands:0.0} m against the sedan's {sedan.ToSixty:0.0} s and {sedan.Stands:0.0} m");
            Check(van.Lean > sedan.Lean * 1.4f && all["ambulance"].Lean > sedan.Lean * 1.4f, $"The tall ones lean: the van {van.Lean:0.0} degrees and the ambulance {all["ambulance"].Lean:0.0}, the sedan {sedan.Lean:0.0}");
            Check(all.Values.All(f => Mathf.Abs(f.Rides - sedan.Rides) < 0.01f), $"All ride as high above their wheels: {string.Join(", ", all.Select(f => $"{f.Key} {f.Value.Rides * 100f:0.0} cm"))}");
            Check(suv.Field > sedan.Field && suv.Field > van.Field * 1.15f, $"Across the field the off-roader leaves them behind: {suv.Field:0} km/h, the sedan {sedan.Field:0}, the van {van.Field:0}");
        }

        /// <summary>How far along the country road the drive leaves it for the field.</summary>
        private const float FieldFrom = 175f;

        private IEnumerator FleetDrive(GameController gc, string id, Lane lane, float aside, float open, FleetFigures f)
        {
            VehicleView car = null;
            yield return DrivingCar(gc, id, lane.At(gc, 6f), lane.Yaw, null, v => car = v);
            if (car == null) yield break;
            string name = FleetWord(car.Def);
            f.Rides = car.RideHeight;
            yield return DrivingPicture(gc, $"fleet_20_{id}", car, new Vector3(4.2f, 1.9f, 5.6f), new Vector3(0f, 0.9f, 0.1f), 44f);
            yield return DrivingTakeWheel(gc, car);
            if (gc.Player.Vehicle != car) yield break;

            // Up to 60 and at once on the brake.
            float began = Time.time;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 95f);
                return car.ForwardSpeed * 3.6f >= 60f || lane.Along(car.transform.position) > 160f;
            }, 25f);
            f.ToSixty = Time.time - began;
            if (id == "van") yield return DrivingPicture(gc, "fleet_21_van_at_60", car, new Vector3(5.2f, 1.7f, 3.4f), new Vector3(0f, 1f, 0.2f), 50f);
            float speed = car.ForwardSpeed, from = lane.Along(car.transform.position), dive = 0f;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 0f);
                gc.ScriptedDriving = new Vector3(gc.ScriptedDriving.Value.x, car.ForwardSpeed > 0.8f ? -1f : 0f, car.ForwardSpeed > 0.8f ? 0f : 1f);
                dive = Mathf.Max(dive, Mathf.DeltaAngle(0f, car.transform.eulerAngles.x));
                return car.Speed < 0.3f;
            }, 14f);
            // To a whole 60, however fast it was when the foot came down.
            f.Stands = (lane.Along(car.transform.position) - from) * (60f / 3.6f) * (60f / 3.6f) / Mathf.Max(1f, speed * speed);
            Check(speed * 3.6f > 55f && f.ToSixty < 14f && f.Stands < 32f, $"The {name}: 0-60 km/h in {f.ToSixty:0.0} s, stands from 60 km/h in {f.Stands:0.0} m, nose down {dive:0.0} degrees");

            // Beside the road, over the grass, as fast as it goes.
            yield return Until(() =>
            {
                float along = lane.Along(car.transform.position);
                DrivingSteer(gc, car, lane, 22f, along > FieldFrom - 25f ? aside : 0f);
                return along > FieldFrom;
            }, 25f);
            float end = FieldFrom + open - 28f, top = 0f, went = Time.time;
            bool shot = false;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 95f, aside);
                if (Time.time - went > 1f && car.Surface != RoadSurface.Asphalt) top = Mathf.Max(top, car.ForwardSpeed * 3.6f);
                shot = shot || Time.time - went > 3.5f;
                return shot || lane.Along(car.transform.position) > end;
            }, 12f);
            if (id != "sedan") yield return DrivingPicture(gc, $"fleet_22_{id}_in_the_field", car, new Vector3(-5.2f, 1.8f, 5.6f), new Vector3(0f, 0.8f, 0f), 50f);
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 95f, aside);
                if (car.Surface != RoadSurface.Asphalt) top = Mathf.Max(top, car.ForwardSpeed * 3.6f);
                return Time.time - went > 8f || lane.Along(car.transform.position) > end;
            }, 12f);
            f.Field = top;
            Check(top > 25f, $"The {name} off the road ({car.Surface}): {top:0} km/h at most within {Time.time - went:0.0} s and {lane.Along(car.transform.position) - FieldFrom:0} m");
            yield return DrivingHalt(gc, car, lane);
            yield return DrivingLeave(gc, car, true);
        }

        /// <summary>The wheel thrown over at speed: a tall vehicle leans a long way out, and stays on its wheels.</summary>
        private IEnumerator FleetSwerve(GameController gc, string id, Lane lane, Dictionary<string, FleetFigures> all)
        {
            VehicleView car = null;
            yield return DrivingCar(gc, id, lane.At(gc, 6f), lane.Yaw, null, v => car = v);
            if (car == null) yield break;
            if (!all.TryGetValue(id, out FleetFigures f)) all[id] = f = new FleetFigures();
            f.Rides = car.RideHeight;
            yield return DrivingTakeWheel(gc, car);
            if (gc.Player.Vehicle != car) yield break;
            yield return Until(() =>
            {
                DrivingSteer(gc, car, lane, 95f);
                return car.ForwardSpeed * 3.6f >= 52f || lane.Along(car.transform.position) > 200f;
            }, 25f);
            float speed = car.ForwardSpeed * 3.6f, lean = 0f, level = Mathf.DeltaAngle(0f, car.transform.eulerAngles.z), began = Time.time;
            bool shot = false;
            while (Time.time - began < 2.4f)
            {
                // One way, then hard the other: that is what tips a van.
                gc.ScriptedDriving = new Vector3(Time.time - began < 1.1f ? -1f : 1f, 0f, 0f);
                lean = Mathf.Max(lean, Mathf.Abs(Mathf.DeltaAngle(level, car.transform.eulerAngles.z)));
                if (!shot && Time.time - began > 0.8f)
                {
                    shot = true;
                    yield return DrivingPicture(gc, $"fleet_23_{id}_swerves", car, new Vector3(-1.2f, 1.6f, 8.6f), new Vector3(0f, 1f, 0f), 46f);
                }
                yield return null;
            }
            yield return DrivingHalt(gc, car, lane);
            f.Lean = lean;
            float after = Vector3.Angle(car.transform.up, Vector3.up);
            Check(speed > 45f && lean < 25f && after < 15f, $"The {FleetWord(car.Def)} thrown about at {speed:0} km/h leans {lean:0.0} degrees and stands on its wheels again (tilt {after:0} degrees)");
            yield return DrivingLeave(gc, car, true);
        }
    }
}
