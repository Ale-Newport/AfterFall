using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // The fall of a district in one scene: a calm avenue, the infected among the people, somebody caught, the empty street, and
    // what is left of it on the day it has fallen and weeks later.
    public sealed partial class AutoTour
    {
        partial void RegisterOutbreakScenes() => _scenes["outbreak"] = OutbreakScene;

        private IEnumerator OutbreakScene(GameController gc)
        {
            var game = gc.Session;
            var w = game.World;
            var traffic = game.Traffic;
            var brain = gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            SkipTo(gc, 12);
            OpResult begun = game.StartOutbreak(OutbreakMode.FirstDays);
            Check(begun.Ok && game.Outbreak != null, $"The outbreak began ({begun.Message})");
            if (game.Outbreak == null) yield break;
            w.Outbreak.IncidentDone = true;

            // Beside the big junction, where the people with names stand about as well.
            var middle = new Vec3(1395, 0, 6984);
            StreetTraffic.District area = traffic.Districts.Where(d => d.HasPedestrian).OrderBy(d => Vec3.DistanceXZ(d.A, middle)).First();
            Vec3 here = Avenue(game, 3, 14f, 5f), east = (NorthbridgeJunction.Point(1, 1, 0) - NorthbridgeJunction.Centre).Normalized;
            Vector3 down = Avenue(game, 1, 40f, 0f).ToUnity();
            yield return gc.TeleportTo(here.ToUnity(), "Northbridge", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.Fleet.HasCrossing(area) && gc.NavReady, 30);
            Check(gc.Fleet.HasCrossing(area), "The crossing and its walker are there");
            Check(game.Outbreak.StageAt(area.A, game.Now) == DistrictStage.Calm, "Northbridge is calm at first");

            // ---- a living street
            Vec3 heart = Avenue(game, 1, 24f, 0f);
            int Walkers() => traffic.Nearby.Count(d => d.OnStreet && Vec3.DistanceXZ(d.Position, heart) < 60);
            List<ColonistState> Named() => w.Colonists.Values.Where(c => !c.Recruited && Vec3.DistanceXZ(c.Position, heart) < 60).ToList();
            bool Afraid(ColonistState c) => w.Outbreak.Scared.ContainsKey(c.Id.Value) || w.Outbreak.Hidden.Contains(c.Id.Value) || w.Outbreak.Lying.ContainsKey(c.Id.Value);
            yield return Watch(gc, () => Walkers() > 0 && Named().Count > 4 && Named().All(c => !Afraid(c)), 30);
            StandAndLook(gc, here.ToUnity(), down);
            yield return Seconds(1.5f);
            yield return MeasureFrames("the Northbridge avenue, calm", 10, () => game.Player.Vitals.Health = 100);
            int before = Walkers(), named = Named().Count, cars = w.Vehicles.Count;
            Line($"Calm: {before} walkers and {named} people with names within 60 m, {traffic.NearbyCars.Count} local cars about, {traffic.People.Count} afraid");
            Check(before > 0 && named > 4 && traffic.People.Count == 0 && Named().All(c => !Afraid(c)), "People are out and nobody is afraid");

            brain.enabled = false;
            List<Vector3> Heads() => traffic.Nearby.Where(d => d.Shown && Vec3.DistanceXZ(d.Position, heart) < 45).Select(d => (d.Panic?.At ?? d.Position).ToUnity() + Vector3.up * 1.3f)
                .Concat(Named().Where(c => !w.Outbreak.Hidden.Contains(c.Id.Value) && Vec3.DistanceXZ(c.Position, heart) < 45).Select(c => c.Position.ToUnity() + Vector3.up * 1.3f)).ToList();
            Vector3 mid = heart.ToUnity() + Vector3.up;
            Vector3 wide = EyeFor(gc, mid, Heads(), 21, 2.6f, NorthbridgeJunction.Heading(3), 55, out int shown);
            PlaceCamera(gc, wide, mid, 55);
            yield return Seconds(1f);
            Check(shown >= 3, $"{shown} of {Heads().Count} people are in the picture");
            yield return Capture("outbreak_crossing_calm");

            // ---- the infected among them. The survivor is only here to watch.
            var rng = DeterministicRandom.Derive(w.Seed, "tour:outbreak");
            Vec3 walker = area.Position;
            void Release(Vec3 at, string kind)
            {
                ZombieState z = game.Zombies.Spawn(w.Layout.Ground(at.X, at.Z), kind, rng);
                z.LastKnownTarget = walker;
            }
            Release(walker + east * 4.5f, "runner");
            for (int i = 0; i < 3; i++) Release(Avenue(game, 1, 50f + 3f * i, -4f + 4f * i), "wanderer");
            double released = game.Now;
            int Running() => traffic.People.Count(p => p.Mood == StreetMood.Flee && Vec3.DistanceXZ(p.At, heart) < 60) + Named().Count(c => c.HasMoveTarget && w.Outbreak.Scared.ContainsKey(c.Id.Value));
            yield return Watch(gc, () => Running() >= 3, 10);
            Check(Running() >= 3, $"{Running()} people run {game.Now - released:0.0} s after the infected came");
            PlaceCamera(gc, wide, mid, 55);
            yield return Capture("outbreak_running");

            // ---- someone caught: by the infected, or else struck for the picture where there is somebody to see
            StreetPerson caught = null;
            yield return Watch(gc, () => (caught = traffic.People.FirstOrDefault(p => p.Mood == StreetMood.Down)) != null, 5);
            if (caught == null)
            {
                Line("Nobody was caught by themselves in that time; one is struck for the picture.");
                StreetPerson near = traffic.People.Where(p => p.Alive && !p.IsDriver).OrderBy(p => Vec3.DistanceXZ(p.At, heart)).FirstOrDefault();
                StreetTraffic.District other = traffic.Nearby.Where(d => d.OnStreet && gc.Fleet.HasCrossing(d)).OrderBy(d => Vec3.DistanceXZ(d.Position, heart)).FirstOrDefault();
                int key = near != null && (other == null || Vec3.DistanceXZ(near.At, heart) < Vec3.DistanceXZ(other.Position, heart)) ? near.Key : other?.Index ?? -1;
                if (key >= 0) traffic.Strike(key, EntityId.None, 10);
                caught = traffic.People.FirstOrDefault(p => p.Mood == StreetMood.Down);
            }
            Check(caught != null, "A walker lies in the street");
            double shot = game.Now;
            if (caught != null)
            {
                string look = caught.Look;
                double fell = game.Now;
                Vector3 body = caught.At.ToUnity() + Vector3.up * 0.4f, low = EyeFor(gc, body, 4.2f, 1.5f, float.NaN);
                PlaceCamera(gc, low, body, 48);
                yield return Seconds(.4f);
                yield return Capture("outbreak_caught");
                yield return Watch(gc, () => game.Now - fell > 4, 10);
                yield return Capture("outbreak_lying");

                game.EmitNoise(area.A, 80, "gunshot");
                shot = game.Now;
                yield return Watch(gc, () => caught.Mood != StreetMood.Down, 60);
                Check(caught.Mood == StreetMood.Rising, $"They get up again ({caught.Mood})");
                yield return Seconds(.6f);
                yield return Capture("outbreak_rising");
                ZombieState Turned() => w.Zombies.Values.FirstOrDefault(z => z.Look == look);
                yield return Watch(gc, () => Turned() is ZombieState z && gc.Sync.ZombieViewOf(z.Id) != null, 10);
                ZombieState turned = Turned();
                Check(turned != null && gc.Sync.ZombieViewOf(turned.Id) != null, "The walker is one of the infected now, in the same clothes");
                if (turned != null)
                {
                    yield return Watch(gc, () => false, 1.5f);
                    Vector3 stands = turned.Position.ToUnity() + Vector3.up;
                    PlaceCamera(gc, EyeFor(gc, stands, 3.6f, 1.6f, turned.Yaw), stands, 48);
                    yield return null;
                    yield return Capture("outbreak_turned");
                }
            }
            yield return Watch(gc, () => game.Now - shot >= 15, 60);
            int left = Walkers(), running = Running(), calm = Named().Count(c => !Afraid(c));
            Check(left == 0 && running == 0, $"The crossing emptied within {game.Now - shot:0} s of a shot ({left} still there, {running} still running)");
            Check(calm == 0, $"and of {Named().Count} people with names {calm} go on as if nothing had happened ({Named().Count(c => w.Outbreak.Hidden.Contains(c.Id.Value))} behind a door, {Named().Count(c => w.Outbreak.Lying.ContainsKey(c.Id.Value))} caught)");
            Line("Afraid now: " + string.Join(", ", traffic.People.GroupBy(p => p.Mood).Select(g => $"{g.Count()} {g.Key}")));
            PlaceCamera(gc, wide, mid, 55);
            yield return Seconds(.5f);
            yield return Capture("outbreak_crossing_empty");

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
                Vector3 bonnet = car.Position.ToUnity() + Vector3.up * 0.9f;
                PlaceCamera(gc, EyeFor(gc, bonnet, 6.5f, 1.8f, car.Yaw + 35, 52), bonnet, 52);
                yield return Seconds(1f);
                Check(gc.Sync.VehicleViewOf(car.Id) != null, $"The {car.DefId} has a body; key in the ignition {car.KeyInIgnition}, doors open {car.DoorsOpen != 0}, {car.Fuel:0.0} l");
                yield return Capture("outbreak_abandoned_car");
            }

            // ---- the news
            brain.enabled = true;
            StandAndLook(gc, here.ToUnity(), down, 4);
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
            StandAndLook(gc, here.ToUnity(), down);
            yield return Seconds(1f);
            long chunk = ChunkContent.ChunkKey(WorldLayout.ChunkOf(area.A.X), WorldLayout.ChunkOf(area.A.Z));
            int version = gc.Chunks.DetailVersion(chunk);
            for (int i = 0; i < 4 && game.Outbreak.StageAt(game.Player.Position, game.Now) != DistrictStage.Fallen; i++)
            {
                OpResult jump = game.Creative.NextOutbreakStageHere();
                if (!jump.Ok) Line("FAIL: " + jump.Message);
            }
            Check(game.Outbreak.StageAt(area.A, game.Now) == DistrictStage.Fallen, "Northbridge has fallen");
            yield return MeasureFrames("the Northbridge avenue as it is drawn again after the fall", 8, () => game.Player.Vitals.Health = 100);
            yield return Watch(gc, () => gc.Chunks.DetailVersion(chunk) > version, 60);
            Check(gc.Chunks.DetailVersion(chunk) > version, "The street was drawn again with what was left behind");
            yield return Watch(gc, () => false, 6);
            Check(Walkers() == 0, "Nobody is out");
            Check(!traffic.NearbyCars.Any(c => c.OnDuty), $"No traffic ({traffic.NearbyCars.Count(c => c.OnDuty)} cars still running)");
            RemoveZombies(gc);
            StandAndLook(gc, here.ToUnity(), down);
            yield return Seconds(1.5f);
            yield return Capture("outbreak_fallen_avenue");
            yield return MeasureFrames("the Northbridge avenue, fallen", 10, () => game.Player.Vitals.Health = 100);
            brain.enabled = false;
            PlaceCamera(gc, wide, mid, 55);
            yield return Seconds(1f);
            yield return Capture("outbreak_fallen_crossing");
            yield return FallenStreets(gc, here);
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

        /// <summary>What the fallen streets around tell, from the height of someone's eyes: along the pavements, each kind of story, each thing left behind.</summary>
        private IEnumerator FallenStreets(GameController gc, Vec3 here)
        {
            var game = gc.Session;
            var w = game.World;
            var traces = new List<DecorPiece>();
            for (int z = -1; z <= 1; z++)
                for (int x = -1; x <= 1; x++)
                {
                    ChunkContent c = w.Layout.GetChunk(WorldLayout.ChunkOf(here.X) + x, WorldLayout.ChunkOf(here.Z) + z);
                    if (c != null) traces.AddRange(game.StreetDecor.For(c, game.Now));
                }
            Line("Left in the streets around: " + string.Join(", ", traces.GroupBy(p => p.Kind).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key}")));
            traces.RemoveAll(p => Vec3.DistanceXZ(p.At, here) > 150);
            bool OnHouse(DecorPiece p) => p.Kind == DecorKind.BoardedWindow || p.Kind == DecorKind.Warning || p.Kind == DecorKind.BrokenGlass;
            Vector3 Spot(DecorPiece p) => p.At.ToUnity() + Vector3.up * (OnHouse(p) ? 1.4f : 0.3f);

            // Along the street: from beside one thing left behind towards the others.
            var stood = new List<Vector3>();
            var views = new List<(float Worth, Vector3 Eye, Vector3 At)>();
            foreach (DecorPiece from in traces.Where(p => p.Kind == DecorKind.Papers))
            {
                FindUprights(gc, from.At.ToUnity(), 45);
                Vector3 eye = Ground(gc, from.At.ToUnity()) + Vector3.up * 1.7f;
                if (Physics.CheckSphere(eye, 0.5f, ViewMask, QueryTriggerInteraction.Ignore) || AmongUprights(eye, 0.8f)) continue;
                List<DecorPiece> about = traces.Where(p => Vec3.DistanceXZ(p.At, from.At) > 5 && Vec3.DistanceXZ(p.At, from.At) < 40 && Sees(eye, Spot(p))).ToList();
                foreach (DecorPiece to in about)
                {
                    Vector3 ahead = Flat(Spot(to) - eye);
                    float worth = about.Where(p => Vector3.Angle(ahead, Flat(Spot(p) - eye)) < 38).GroupBy(p => p.Kind).Sum(g => 1f + 0.35f * g.Count()) + 5f * Openness(eye, eye + ahead, 55);
                    views.Add((worth, eye, eye + ahead.normalized * 14f - Vector3.up * 1.1f));
                }
            }
            foreach (var view in views.OrderByDescending(v => v.Worth))
            {
                if (stood.Count == 3) break;
                if (stood.Any(p => Vector3.Distance(p, view.Eye) < 45f)) continue;
                stood.Add(view.Eye);
                PlaceCamera(gc, view.Eye, view.At, 58);
                yield return Seconds(1.2f);
                yield return Capture("outbreak_fallen_street" + (stood.Count == 1 ? "" : "_" + stood.Count));
            }
            Check(stood.Count == 3, $"{stood.Count} views along the fallen streets");

            foreach ((string name, DecorKind kind) in new[] { ("crash", DecorKind.Wreck), ("boarded_row", DecorKind.BoardedWindow), ("flight", DecorKind.Luggage), ("looting", DecorKind.BrokenGlass), ("cordon", DecorKind.Body) })
            {
                List<DecorPiece> About(DecorPiece p) => traces.Where(o => Vec3.DistanceXZ(o.At, p.At) < 9).ToList();
                var ranked = traces.Where(p => p.Kind == kind).OrderByDescending(p => About(p).Count(o => o.Kind == kind) * 2 + About(p).Count).Take(6).ToList();
                float most = -1;
                Vector3 best = Vector3.zero, at = Vector3.zero;
                foreach (DecorPiece p in ranked)
                {
                    List<Vector3> points = About(p).Select(Spot).ToList();
                    Vector3 subject = points.Aggregate(Vector3.zero, (a, b) => a + b) / points.Count;
                    Vector3 eye = EyeFor(gc, subject, points, 9, 1.75f, float.NaN, 52, out int seen);
                    if (seen <= most) continue;
                    most = seen;
                    best = eye;
                    at = subject;
                }
                Check(most > 0, $"A {name.Replace('_', ' ')}: {most:0} things together in one picture");
                if (most <= 0) continue;
                PlaceCamera(gc, best, at, 52);
                yield return Seconds(1.2f);
                yield return Capture("outbreak_story_" + name);
            }

            foreach (var kind in traces.GroupBy(p => p.Kind).OrderBy(g => g.Key))
            {
                float far = kind.Key == DecorKind.Wreck ? 6f : OnHouse(kind.First()) ? 3.6f : 2.8f;
                foreach (DecorPiece p in kind.OrderBy(t => Vec3.DistanceXZ(t.At, here)))
                {
                    Vector3 eye = EyeFor(gc, Spot(p), new[] { Spot(p) }, far, 1.7f, OnHouse(p) || p.Drift ? p.Yaw + 18 : float.NaN, 50, out int seen);
                    if (seen == 0) continue;
                    PlaceCamera(gc, eye, Spot(p), 50);
                    yield return Seconds(1f);
                    yield return Capture("outbreak_left_" + kind.Key.ToString().ToLowerInvariant());
                    break;
                }
            }

            // The same streets when the outbreak is three weeks old, late in the day.
            OpResult later = game.Creative.SetOutbreakDay(22);
            Check(later.Ok, later.Message);
            SkipTo(gc, 17.5);
            yield return Watch(gc, () => false, 6);
            foreach (var view in views.Where(v => stood.Contains(v.Eye)).OrderByDescending(v => v.Worth).GroupBy(v => v.Eye).Select(g => g.First()).Take(2))
            {
                PlaceCamera(gc, view.Eye, view.At, 58);
                yield return Seconds(1.2f);
                yield return Capture("outbreak_weeks_later" + (view.Eye == stood[0] ? "" : "_2"));
            }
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
