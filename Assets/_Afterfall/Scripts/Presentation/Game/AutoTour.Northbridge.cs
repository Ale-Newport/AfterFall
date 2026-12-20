using System.Collections;
using System.Linq;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AutoTour
    {
        // Compare the same parcel, time, camera and build across both surveys.
        private IEnumerator Neighbourhood(GameController gc)
        {
            var world = gc.Session.World;
            var layout = world.Layout;
            var chunk = layout.EnsureChunk(WorldLayout.ChunkOf(952), WorldLayout.ChunkOf(3657));
            var block = chunk.Blocks.Single(b => Mathf.RoundToInt(b.Position.X) == 952 && Mathf.RoundToInt(b.Position.Z) == 3657);
            var home = BuildingPlans.PlaceCityBlock(block);
            var plan = home.Plan;
            var door = plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
            var outside = home.ToWorld(door.X, door.Z + 3f, 0);
            yield return gc.TeleportTo(layout.Ground(outside.X, outside.Z).ToUnity(), plan.Name, false, P(60));
            float end = Time.realtimeSinceStartup + P(60);
            while (Time.realtimeSinceStartup < end && (gc.Teleporting || gc.NavBaking ||
                !world.Structures.Values.Any(o => o.SeedKey == door.Key))) yield return null;
            RemoveZombies(gc);
            var entry = world.Structures.Values.FirstOrDefault(o => o.SeedKey == door.Key);
            if (entry != null && !entry.DoorOpen) gc.Session.ToggleDoor(entry.Id);
            yield return Seconds(1);
            yield return WalkPlanPoint(gc, home, door.X, door.Z - 1.8f);
            var inside = gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * .2f, out int floor);
            Check(inside?.Plan.Id == plan.Id && floor == 0, $"Entered {plan.Name}, {plan.Id}, {plan.Rooms.Count} rooms");
            var camera = gc.CameraRig.Camera;
            var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            float fov = camera.fieldOfView;
            var overlays = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace).ToArray();
            var documents = Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)
                .Select(doc => doc.rootVisualElement).Where(root => root != null)
                .Select(root => (root, opacity: root.style.opacity)).ToArray();
            foreach (var doc in documents) doc.root.style.opacity = 0;
            foreach (var canvas in overlays) canvas.enabled = false;
            brain.enabled = false;
            camera.fieldOfView = 72;
            foreach (string use in new[] { "kitchen-diner", "front room", "main bedroom", "bathroom" })
            {
                var r = plan.Rooms.FirstOrDefault(o => o.Function == use);
                if (r == null) continue;
                Vector3 At(float x, float z, float h) => home.ToWorld(x, z, r.Floor).ToUnity() + Vector3.up * h;
                camera.transform.position = At(r.X0 + .34f, r.Z1 - .38f, 1.78f);
                camera.transform.LookAt(At(r.X1 - 1.3f, (r.Z0 + r.Z1) * .5f - .48f, .92f));
                yield return Seconds(.9f);
                yield return Capture("house_" + use.Replace(" ", "_"));
                if (use == "front room") yield return MeasureFrames("Gullhaven front room", 4f);
            }
            camera.fieldOfView = fov;
            brain.enabled = true;
            foreach (var doc in documents) doc.root.style.opacity = doc.opacity;
            foreach (var canvas in overlays) if (canvas != null) canvas.enabled = true;
            if (!world.Settings.HasNorthbridge()) yield break;
            var centre = ((BasinWorld)layout.Chunks).Stops.Single(t => t.Name == "Northbridge");
            yield return gc.TeleportTo(centre.Arrival.ToUnity(), centre.Name, false, P(60));
            RemoveZombies(gc);
            yield return Seconds(4);
            Check(gc.IsWorldReadyAt(gc.Player.transform.position) && gc.CityBuildings.Count > 0,
                $"Downtown ready with {gc.CityBuildings.Count} detailed buildings");
            brain.enabled = false;
            foreach (var canvas in overlays) if (canvas != null) canvas.enabled = false;
            foreach (var doc in documents) doc.root.style.opacity = 0;
            camera.fieldOfView = 61;
            var target = layout.Ground(1360, 6970).ToUnity();
            camera.transform.position = target + new Vector3(98, 103, -113);
            camera.transform.LookAt(target + Vector3.up * 15);
            yield return Seconds(2);
            yield return Capture("northbridge");
            camera.transform.position = target + new Vector3(0, 2.1f, -16);
            camera.transform.LookAt(target + new Vector3(0, 16, 78));
            yield return Seconds(2);
            yield return Capture("high_street");
            yield return MeasureFrames("Northbridge central avenue", 4f);
            if (world.Settings.HasHillside())
            {
                camera.transform.position = target + new Vector3(3, 1.72f, -12);
                camera.transform.LookAt(target + new Vector3(-18, 7, 52));
                yield return Seconds(2);
                yield return Capture("boulevard");

                var people = world.Colonists.Values.Where(c => c.SeedKey.StartsWith("survivor:walk:", System.StringComparison.Ordinal) &&
                    (target - c.Position.ToUnity()).sqrMagnitude < 120 * 120 && gc.Sync.ColonistViewOf(c.Id)?.OnNavMesh == true).ToArray();
                var feet = people.Select(c => c.Position).ToArray();
                var cars = gc.Session.Traffic.Cars;
                var traffic = Enumerable.Range(0, cars.Count).Where(i => gc.Fleet.LocalBody(i) != null &&
                    gc.Fleet.LocalBody(i).gameObject.activeInHierarchy &&
                    (target - gc.Fleet.LocalBody(i).position).sqrMagnitude < 120 * 120).ToArray();
                var bodies = traffic.Select(i => gc.Fleet.LocalBody(i).position).ToArray();
                camera.transform.position = target + new Vector3(-5.2f, 4.4f, -7);
                camera.transform.LookAt(target + new Vector3(4, 1.2f, 4));
                yield return Seconds(1);
                yield return Capture("junction");
                camera.transform.position = target + new Vector3(3.7f, 1.68f, 14.6f);
                camera.transform.LookAt(target + new Vector3(-2, 1.8f, 28));
                yield return Seconds(3);
                yield return Capture("pavement");
                int walking = people.Where((c, i) => gc.Sync.ColonistViewOf(c.Id)?.OnNavMesh == true &&
                    Afterfall.Core.Vec3.DistanceXZ(feet[i], c.Position) > 1).Count();
                int driving = traffic.Where((id, i) => gc.Fleet.LocalBody(id).gameObject.activeInHierarchy &&
                    (gc.Fleet.LocalBody(id).position - bodies[i]).magnitude > 5 &&
                    (gc.Fleet.LocalBody(id).position - cars[id].Vehicle.Position.ToUnity()).magnitude < .6f).Count();
                Check(walking >= 2, $"Avenue walkers travelling over one metre on NavMesh {walking}/{people.Length}");
                Check(driving >= 2, $"Avenue vehicles travelling over five metres {driving}/{traffic.Length}, {cars.Count} scheduled");
                var nearest = traffic.OrderBy(i => (cars[i].Vehicle.Position.ToUnity() - target).sqrMagnitude).FirstOrDefault();
                if (traffic.Length > 0)
                {
                    var car = cars[nearest].Vehicle;
                    Vector3 point = car.Position.ToUnity();
                    Quaternion yaw = Quaternion.Euler(0, car.Yaw, 0);
                    camera.transform.position = point + yaw * new Vector3(5, 1.63f, 10);
                    camera.transform.LookAt(point + yaw * new Vector3(0, 1.42f, 2));
                    yield return Seconds(.28f);
                    yield return Capture("commute");
                }
                camera.transform.position = target + new Vector3(-131, 62, 89);
                camera.transform.LookAt(target + new Vector3(26, 18, -21));
                yield return Seconds(2);
                yield return Capture("skyline");

                brain.enabled = true;
                var square = layout.Ground(1465, 7069);
                yield return gc.TeleportTo(square.ToUnity(), "Northbridge market", false, P(60));
                RemoveZombies(gc);
                end = Time.realtimeSinceStartup + P(25);
                while ((!gc.NavReady || gc.NavBaking) && Time.realtimeSinceStartup < end) yield return null;
                yield return Seconds(2);
                var vendors = world.Colonists.Values.Where(c =>
                    c.SeedKey.StartsWith("survivor:market:", System.StringComparison.Ordinal) &&
                    Afterfall.Core.Vec3.DistanceXZ(c.Position, square) < 17).ToArray();
                Check(vendors.Length == 4 && vendors.All(c => gc.Sync.ColonistViewOf(c.Id)?.OnNavMesh == true &&
                    world.StructureAtKey(c.SeedKey.Substring("survivor:".Length))?.Storage != null),
                    $"Market has {vendors.Length} residents on the NavMesh with persistent stalls");
                var points = vendors.Select(c => c.Position).ToArray();
                var moved = new bool[vendors.Length];
                brain.enabled = false;
                camera.fieldOfView = 64;
                var plaza = square.ToUnity();
                camera.transform.position = plaza + new Vector3(-1, 1.74f, 2.7f);
                camera.transform.LookAt(plaza + new Vector3(-6, 1.73f, -9));
                yield return Seconds(1);
                yield return Capture("bookstall");
                camera.transform.position = plaza + new Vector3(-8, 4.1f, -4.9f);
                camera.transform.LookAt(plaza + new Vector3(-.5f, 1.5f, 8.5f));
                yield return Seconds(1);
                yield return Capture("market");
                yield return MeasureFrames("Northbridge market", 4f);
                end = Time.realtimeSinceStartup + P(12);
                while (Time.realtimeSinceStartup < end)
                {
                    for (int n = 0; n < vendors.Length; n++)
                        if (gc.Sync.ColonistViewOf(vendors[n].Id)?.OnNavMesh == true &&
                            Afterfall.Core.Vec3.DistanceXZ(points[n], vendors[n].Position) > 1) moved[n] = true;
                    if (moved.All(m => m)) break;
                    yield return null;
                }
                Check(vendors.Length == 4 && moved.All(m => m), $"Market routes travelled by {moved.Count(m => m)}/4 residents");
            }
            camera.fieldOfView = fov;
            brain.enabled = true;
            foreach (var doc in documents) doc.root.style.opacity = doc.opacity;
            foreach (var canvas in overlays) if (canvas != null) canvas.enabled = true;
        }
    }
}
