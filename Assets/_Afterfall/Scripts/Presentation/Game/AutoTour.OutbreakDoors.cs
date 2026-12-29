using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The street doors of the outbreak: people who run into a house, at one that is only drawn and at one that has its rooms.
    public sealed partial class AutoTour
    {
        /// <summary>The first door around that opens for somebody who runs: they are in it, and it falls shut behind them.</summary>
        private IEnumerator StreetDoorIn(GameController gc, Vec3 heart)
        {
            StreetDoors doors = gc.Fleet.Doors;
            var door = default(StreetMap.Door);
            yield return Watch(gc, () => doors.TryOpenDoor(out door) && Vec3.DistanceXZ(door.Middle, heart) < 80f, 12);
            bool open = doors.TryOpenDoor(out door);
            Check(open, "A door opens for somebody who runs into the house");
            if (!open) yield break;
            LookAtDoor(gc, door);
            yield return Capture("outbreak_door_in");
            Line($"{doors.Passing} people in doorways, the leaf at {doors.AngleOf(door):0} degrees");
            yield return Watch(gc, () => doors.AngleOf(door) <= 0f, 15);
            Check(doors.AngleOf(door) <= 0f, "The door fell shut again");
        }

        /// <summary>The same at a house whose ground floor is built: its own door swings, and is as shut as before for the world.</summary>
        private IEnumerator StreetDoorOfRooms(GameController gc, Vec3 here)
        {
            var game = gc.Session;
            var near = new List<StreetMap.Door>();
            new StreetMap(game.World.Layout).DoorsNear(here, 60f, near);
            StreetMap.Door door = near.Where(d => d.Real && game.Traffic.Opens(d)).OrderBy(d => Vec3.DistanceXZ(d.Step, here)).FirstOrDefault();
            Check(door.Real, "There is a street door that opens");
            if (!door.Real) yield break;
            string plan = door.Key.Substring(0, door.Key.IndexOf(":f0:", System.StringComparison.Ordinal));
            Film(gc, false);
            yield return gc.TeleportTo(door.At(3f, 9f).ToUnity(), "a street door", false, P(90));
            RemoveZombies(gc);
            StructureView Leaf() => game.World.StructureAtKey(door.Key) is Structure s ? gc.Sync.StructureViewOf(s.Id) : null;
            yield return Watch(gc, () => gc.CityBuildings.Stands(plan, 0) && Leaf() != null, 40);
            Check(gc.CityBuildings.Stands(plan, 0) && Leaf() != null, "The ground floor behind it is built");
            Film(gc, true);
            if (Leaf() != null)
            {
                // Three who run for it one behind the other, as the street would have them.
                StreetDoors doors = gc.Fleet.Doors;
                var bodies = new List<(Transform Body, StreetDoors.Passage Way)>();
                for (int i = 0; i < 3; i++)
                {
                    var body = new GameObject("Runs for the door").transform;
                    body.SetPositionAndRotation(door.Place(i).ToUnity(), Quaternion.Euler(0f, door.Yaw + 180f, 0f));
                    HumanoidRig rig = HumanoidRig.Create(body, TransitFleet.StreetLook("survivor:street:" + (3 + i)), false);
                    Shapes.SetLayerRecursive(body.gameObject, Layers.Character);
                    var way = new StreetDoors.Passage(doors, body, rig);
                    way.Follow(true, door.Place(i), true, 4.6f, true, false);
                    bodies.Add((body, way));
                }
                LookAtDoor(gc, door);
                yield return null;
                float nearest = float.MaxValue, widest = 0f, end = Time.realtimeSinceStartup + P(14);
                bool shot = false, before = game.World.StructureAtKey(door.Key).DoorOpen;
                while (Time.realtimeSinceStartup < end)
                {
                    int inside = 0;
                    foreach ((Transform body, StreetDoors.Passage way) in bodies)
                        if (body.gameObject.activeSelf && !way.Follow(false, door.Place(0), true, 4.6f, true)) body.gameObject.SetActive(false);
                    foreach ((Transform body, _) in bodies)
                    {
                        if (!body.gameObject.activeSelf) inside++;
                        else
                            foreach ((Transform other, _) in bodies)
                                if (other != body && other.gameObject.activeSelf) nearest = Mathf.Min(nearest, Flat(other.position - body.position).magnitude);
                    }
                    widest = Mathf.Max(widest, Leaf()?.LeafAngle ?? 0f);
                    if (!shot && doors.AngleOf(door) > 70f)
                    {
                        shot = true;
                        yield return Capture("outbreak_door_rooms");
                    }
                    if (inside == bodies.Count && (Leaf()?.LeafAngle ?? 0f) <= 0f) break;
                    yield return null;
                }
                Check(widest > 70f && (Leaf()?.LeafAngle ?? 0f) <= 0f, $"Its own leaf swung open to {widest:0} degrees and fell shut again");
                Check(nearest > 0.38f, $"Three went in one after another, never nearer than {nearest:0.00} m to each other");
                Check(bodies.All(b => !b.Body.gameObject.activeSelf), "and all of them are in");
                Check(game.World.StructureAtKey(door.Key)?.DoorOpen == before, "For the world the door has not moved");
                foreach ((Transform body, StreetDoors.Passage way) in bodies)
                {
                    way.Drop();
                    Destroy(body.gameObject);
                }
            }
            Film(gc, false);
            yield return gc.TeleportTo(here.ToUnity(), "Northbridge", false, P(90));
            RemoveZombies(gc);
            yield return Until(() => gc.NavReady, 30);
            Film(gc, true);
        }

        // From the side the leaf does not cover, near enough to see a hand on the handle.
        private static void LookAtDoor(GameController gc, StreetMap.Door door)
        {
            Vector3 at = door.At(0.2f, 0.4f).ToUnity() + Vector3.up * 1.15f;
            PlaceCamera(gc, EyeFor(gc, at, new[] { at, door.At(0.6f, 1f).ToUnity() + Vector3.up * 1.2f }, 5.2f, 1.6f, door.Yaw + 38f, 50f, out _), at, 50f);
        }

        /// <summary>How far the nearest vehicle of any kind stands from a point.</summary>
        private static float NearestVehicle(GameController gc, Vec3 at)
        {
            StreetTraffic traffic = gc.Session.Traffic;
            return traffic.NearbyCars.Concat(traffic.Cars).Where(c => c.OnDuty).Select(c => Vec3.DistanceXZ(c.Vehicle.Position, at))
                .Concat(gc.Session.World.Vehicles.Values.Select(v => Vec3.DistanceXZ(v.Position, at)))
                .Concat(gc.Fleet.Vehicles.Select(v => Vec3.DistanceXZ(v.Position, at))).DefaultIfEmpty(float.MaxValue).Min();
        }

        // A few of the infected who stand about 15 to 30 m from the camera, where it sees them.
        private static List<ZombieState> Wanderers(GameController gc, Vector3 eye, Vector3 at, int count)
        {
            var game = gc.Session;
            var rng = DeterministicRandom.Derive(game.World.Seed, "tour:wanderers");
            var there = new List<ZombieState>();
            Vector3 ahead = Flat(at - eye).normalized;
            for (int i = 0; i < 60 && there.Count < count; i++)
            {
                Vector3 to = eye + Quaternion.Euler(0f, (i * 37 % 50) - 25f, 0f) * ahead * (15f + i * 7 % 16);
                Vector3 ground = Ground(gc, to);
                if (Mathf.Abs(ground.y - (eye.y - 1.7f)) > 2.5f || Physics.CheckSphere(ground + Vector3.up, 0.45f, ViewMask, QueryTriggerInteraction.Ignore) ||
                    Physics.Linecast(eye, ground + Vector3.up * 1.5f, ViewMask, QueryTriggerInteraction.Ignore) ||
                    there.Any(z => Vec3.DistanceXZ(z.Position, ground.ToSim()) < 3f)) continue;
                ZombieState made = game.Zombies.Spawn(ground.ToSim(), "wanderer", rng);
                made.Yaw = i * 71 % 360;
                there.Add(made);
            }
            return there;
        }
    }
}
