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
                camera.transform.position = target + new Vector3(-131, 62, 89);
                camera.transform.LookAt(target + new Vector3(26, 18, -21));
                yield return Seconds(2);
                yield return Capture("skyline");
            }
            camera.fieldOfView = fov;
            brain.enabled = true;
            foreach (var doc in documents) doc.root.style.opacity = doc.opacity;
            foreach (var canvas in overlays) if (canvas != null) canvas.enabled = true;
        }
    }
}
