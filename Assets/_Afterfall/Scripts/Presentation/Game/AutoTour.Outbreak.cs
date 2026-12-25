using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // The fall of a district in one scene: a calm crossing, the infected among the people, the empty street afterwards.
    public sealed partial class AutoTour
    {
        partial void RegisterOutbreakScenes() => _scenes["outbreak"] = OutbreakScene;

        private IEnumerator OutbreakScene(GameController gc)
        {
            var game = gc.Session;
            var w = game.World;
            var traffic = game.Traffic;
            Camera camera = gc.CameraRig.Camera;
            var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            SkipTo(gc, 12);
            OpResult begun = game.StartOutbreak(OutbreakMode.FirstDays);
            Check(begun.Ok && game.Outbreak != null, $"The outbreak began ({begun.Message})");
            if (game.Outbreak == null) yield break;
            w.Outbreak.IncidentDone = true;

            var middle = new Vec3(1465, 0, 7069);
            StreetTraffic.District area = traffic.Districts.Where(d => d.HasPedestrian).OrderBy(d => Vec3.DistanceXZ(d.A, middle)).First();
            Vec3 back = (area.A - area.B).Normalized, side = new Vec3(-back.Z, 0, back.X);
            Vec3 stand = area.A + back * 3 + side * 26;
            yield return gc.TeleportTo(w.Layout.Ground(stand.X, stand.Z).ToUnity(), "Northbridge", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.Fleet.HasCrossing(area) && gc.NavReady, 30);
            Check(gc.Fleet.HasCrossing(area), "The crossing and its walker are there");
            Check(game.Outbreak.StageAt(area.A, game.Now) == DistrictStage.Calm, "Northbridge is calm at first");

            brain.enabled = false;
            void Look(Vec3 from, float height, Vec3 to, float up, float fov)
            {
                camera.transform.position = w.Layout.Ground(from.X, from.Z).ToUnity() + Vector3.up * height;
                camera.transform.LookAt(w.Layout.Ground(to.X, to.Z).ToUnity() + Vector3.up * up);
                camera.fieldOfView = fov;
            }
            Vec3 centre = (area.A + area.B) * .5f, high = centre + back * 15 + side * 13;
            int Outside() => traffic.Nearby.Count(d => d.OnStreet && Vec3.DistanceXZ(d.Position, area.A) < 60);
            Look(high, 7, centre, 1, 58);
            yield return Seconds(1.5f);
            int before = Outside(), cars = w.Vehicles.Count;
            Line($"Calm: {before} walkers within 60 m, {traffic.NearbyCars.Count} local cars about, {traffic.People.Count} afraid");
            Check(before > 0 && traffic.People.Count == 0, "People are out and nobody is afraid");
            yield return Capture("outbreak_crossing_calm");

            // ---- the infected among them. The survivor is only here to watch.
            var rng = DeterministicRandom.Derive(w.Seed, "tour:outbreak");
            for (int i = 0; i < 4; i++)
            {
                Vec3 at = area.A + back * 2 - side * (13 + 2.5f * i);
                if (!game.Outbreak.PlaceAt(at.X, at.Z).HoldsOut) game.Zombies.Spawn(w.Layout.Ground(at.X, at.Z), i == 0 ? "runner" : "wanderer", rng);
            }
            double released = game.Now;
            yield return Watch(gc, () => traffic.People.Any(p => p.Mood == StreetMood.Flee), 10);
            Check(traffic.People.Any(p => p.Mood == StreetMood.Flee), $"Somebody runs {game.Now - released:0.0} s after the infected came");
            yield return Capture("outbreak_running");
            game.EmitNoise(area.A, 80, "gunshot");
            double shot = game.Now;
            yield return Watch(gc, () => game.Now - shot >= 15, 60);
            int left = Outside(), running = traffic.People.Count(p => p.Mood == StreetMood.Flee && Vec3.DistanceXZ(p.At, area.A) < 30);
            Check(left == 0 && running == 0, $"The crossing emptied within 15 s of a shot ({left} still there, {running} still running)");
            Line("Afraid now: " + string.Join(", ", traffic.People.GroupBy(p => p.Mood).Select(g => $"{g.Count()} {g.Key}")));
            yield return Capture("outbreak_crossing_empty");

            // ---- someone caught
            StreetPerson caught = traffic.People.FirstOrDefault(p => p.Mood == StreetMood.Down);
            if (caught == null)
            {
                StreetPerson near = traffic.People.Where(p => p.Alive && p.Mood != StreetMood.Shelter && !p.IsDriver).OrderBy(p => Vec3.DistanceXZ(p.At, area.A)).FirstOrDefault();
                int key = near?.Key ?? traffic.Nearby.Where(d => d.OnStreet).OrderBy(d => Vec3.DistanceXZ(d.Position, area.A)).Select(d => (int?)d.Index).FirstOrDefault() ?? -1;
                Line("Nobody was caught by themselves in that time; one is struck for the picture.");
                if (key >= 0) traffic.Strike(key, EntityId.None, 10);
                caught = traffic.People.FirstOrDefault(p => p.Mood == StreetMood.Down);
            }
            Check(caught != null, "A walker lies in the street");
            if (caught != null)
            {
                string look = caught.Look;
                Look(caught.At + back * 3.2f + side * 2.2f, 1.7f, caught.At, .4f, 50);
                yield return Watch(gc, () => false, 1.5f);
                yield return Capture("outbreak_caught");
                yield return Watch(gc, () => caught.Mood != StreetMood.Down, 60);
                Check(caught.Mood == StreetMood.Rising, $"They get up again ({caught.Mood})");
                yield return Seconds(.6f);
                yield return Capture("outbreak_rising");
                yield return Watch(gc, () => w.Zombies.Values.Any(z => z.Look == look && gc.Sync.ZombieViewOf(z.Id) != null), 10);
                ZombieState turned = w.Zombies.Values.FirstOrDefault(z => z.Look == look);
                Check(turned != null && gc.Sync.ZombieViewOf(turned.Id) != null, "The walker is one of the infected now, in the same clothes");
                if (turned != null)
                {
                    Look(turned.Position + back * 3f + side * 2f, 1.7f, turned.Position, 1f, 50);
                    yield return null;
                    yield return Capture("outbreak_turned");
                }
            }

            // ---- a driver who leaves the car
            VehicleState LeftCar() => w.Vehicles.Values.Where(v => v.SeedKey.StartsWith("commuter:", System.StringComparison.Ordinal))
                .OrderBy(v => Vec3.DistanceXZ(v.Position, area.A)).FirstOrDefault();
            float next = 0;
            yield return Watch(gc, () =>
            {
                if (Time.realtimeSinceStartup > next && LeftCar() == null)
                {
                    next = Time.realtimeSinceStartup + 5;
                    game.EmitNoise(area.A, 80, "gunshot");
                }
                return LeftCar() != null;
            }, 75);
            VehicleState car = LeftCar();
            Check(car != null && w.Vehicles.Count > cars, "A driver abandoned a car, and it is a vehicle of the world");
            if (car != null)
            {
                Look(car.Position + back * 6 + side * 5, 2.4f, car.Position, .6f, 55);
                yield return Seconds(1f);
                Check(gc.Sync.VehicleViewOf(car.Id) != null, $"The {car.DefId} has a body; key in the ignition {car.KeyInIgnition}, doors open {car.DoorsOpen != 0}, {car.Fuel:0.0} l");
                yield return Capture("outbreak_abandoned_car");
            }

            // ---- the news
            game.Player.Inventory.TryAdd("radio", 1, -1, NewItems.StateOf(game.Content.Items.Get("radio")));
            int slot = Enumerable.Range(0, game.Player.Inventory.SlotCount).FirstOrDefault(i => game.Player.Inventory.GetSlot(i).ItemId == "radio");
            OpResult on = game.ToggleRadio(slot);
            w.Outbreak.LastBulletin = -1;
            yield return Watch(gc, () => gc.OnAir != null, 90);
            Check(gc.OnAir != null, $"The radio reads the news ({(on.Ok ? gc.OnAir?.Text : on.Message)})");
            yield return Seconds(.5f);
            yield return Capture("outbreak_bulletin");

            // ---- the same place once it has fallen
            RemoveZombies(gc);
            game.Creative.EnableDeveloperTools();
            long chunk = ChunkContent.ChunkKey(WorldLayout.ChunkOf(area.A.X), WorldLayout.ChunkOf(area.A.Z));
            int version = gc.Chunks.DetailVersion(chunk);
            for (int i = 0; i < 4 && game.Outbreak.StageAt(game.Player.Position, game.Now) != DistrictStage.Fallen; i++)
            {
                OpResult jump = game.Creative.NextOutbreakStageHere();
                if (!jump.Ok) Line("FAIL: " + jump.Message);
            }
            Check(game.Outbreak.StageAt(area.A, game.Now) == DistrictStage.Fallen, "Northbridge has fallen");
            yield return Watch(gc, () => gc.Chunks.DetailVersion(chunk) > version, 60);
            Check(gc.Chunks.DetailVersion(chunk) > version, "The street was drawn again with what was left behind");
            yield return Watch(gc, () => false, 6);
            Check(Outside() == 0, "Nobody is out");
            Check(!traffic.NearbyCars.Any(c => c.OnDuty), $"No traffic ({traffic.NearbyCars.Count(c => c.OnDuty)} cars still running)");
            Look(high, 7, centre, 1, 58);
            yield return Seconds(1f);
            yield return Capture("outbreak_fallen_crossing");
            Look(centre + back * 40 + side * 6, 26, centre - back * 25, 0, 60);
            yield return Seconds(1f);
            yield return Capture("outbreak_fallen_street");

            var traces = new List<DecorPiece>();
            for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                {
                    ChunkContent c = w.Layout.GetChunk(WorldLayout.ChunkOf(area.A.X) + x, WorldLayout.ChunkOf(area.A.Z) + z);
                    if (c != null) traces.AddRange(game.StreetDecor.For(c, game.Now));
                }
            Line("Left in the streets around: " + string.Join(", ", traces.GroupBy(p => p.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}")));
            foreach (var kind in traces.GroupBy(p => p.Kind).OrderBy(g => g.Key))
            {
                DecorPiece p = kind.OrderBy(t => Vec3.DistanceXZ(t.At, area.A)).First();
                double yaw = p.Yaw * System.Math.PI / 180;
                var front = new Vec3((float)System.Math.Sin(yaw), 0, (float)System.Math.Cos(yaw));
                bool wall = kind.Key == DecorKind.BoardedWindow || kind.Key == DecorKind.Warning || kind.Key == DecorKind.BrokenGlass;
                float far = kind.Key == DecorKind.Wreck ? 6f : wall ? 3.6f : 2.8f;
                Look(p.At + front * far + new Vec3(front.Z, 0, -front.X) * 1.2f, 1.7f, p.At, wall ? 1.4f : .3f, 50);
                yield return Seconds(1f);
                yield return Capture("outbreak_left_" + kind.Key.ToString().ToLowerInvariant());
            }
            Check(w.ResourceNodes.Values.Any(n => n.SeedKey.Contains(":fall")), "Burnt-out cars stand in the fallen streets as salvage");

            // ---- and on the map, as far as the survivor knows
            brain.enabled = true;
            float ready = Time.realtimeSinceStartup + P(60);
            while (!gc.Maps.Ready && Time.realtimeSinceStartup < ready) yield return null;
            gc.Ui.ToggleWorldMap();
            yield return Seconds(1f);
            Check(gc.Ui.CurrentWindow is WorldMapWindow, "The map is open");
            yield return Capture("outbreak_map");
            gc.Ui.CloseWindow();
            Check(!game.Player.Vitals.IsDead, "The survivor lived to see it");
        }

        // Waits for something in the street, keeping the survivor who watches it alive.
        private IEnumerator Watch(GameController gc, System.Func<bool> done, float seconds)
        {
            float end = Time.realtimeSinceStartup + P(seconds);
            while (!done() && Time.realtimeSinceStartup < end)
            {
                gc.Session.Player.Vitals.Health = 100;
                yield return null;
            }
        }
    }
}
