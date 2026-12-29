using System.Collections;
using System.Linq;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AutoTour
    {
        // Visit the nearest broad junction in each bus town. Jump the clock to the
        // pedestrian release only after the actual local meshes have streamed in.
        private IEnumerator TownCrossings(GameController gc)
        {
            var game = gc.Session;
            var w = game.World;
            var traffic = game.Traffic;
            var camera = gc.CameraRig.Camera;
            var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            var overlays = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace).ToArray();
            var documents = Object.FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)
                .Select(doc => doc.rootVisualElement).Where(root => root != null)
                .Select(root => (root, opacity: root.style.opacity)).ToArray();
            int number = 0, crossings = 0, driving = 0, prompts = 0;
            StreetTraffic.District last = null;
            foreach (var town in ((BasinWorld)w.Layout.Chunks).Stops.Where(s => s.Mode == "Bus"))
            {
                var area = traffic.Districts.OrderBy(a => Afterfall.Core.Vec3.DistanceXZ(a.A, town.Position)
                    - a.Approaches.Max(h => h.Width) * 11).First();
                var start = w.Layout.Ground(area.A.X, area.A.Z);
                var end = w.Layout.Ground(area.B.X, area.B.Z);
                brain.enabled = true;
                yield return gc.TeleportTo(start.ToUnity(), town.Name, false, P(60));
                RemoveZombies(gc);
                float until = Time.realtimeSinceStartup + 6;
                while (Time.realtimeSinceStartup < until && !gc.Fleet.HasCrossing(area)) yield return null;
                Check(gc.Fleet.HasCrossing(area), $"Loaded {town.Name} traffic at {area.Nodes[0]} with {area.Heads.Length} lights");
                last = area;
                var walker = gc.Fleet.WalkerAt(area);
                if (walker != null && walker.Prompt(gc)?.Contains(area.Name) == true &&
                    walker.TryGetComponent<Collider>(out var hit) && hit.isTrigger && hit.gameObject.layer == Layers.Interactable)
                    prompts++;
                foreach (var doc in documents) doc.root.style.opacity = 0;
                foreach (var canvas in overlays) canvas.enabled = false;
                brain.enabled = false;
                var forward = (end.ToUnity() - start.ToUnity()).normalized;
                var right = Vector3.Cross(Vector3.up, forward);
                var target = (start.ToUnity() + end.ToUnity()) * .5f;
                camera.transform.position = target - right * 13 + Vector3.up * 5.2f - forward * 1.4f;
                camera.transform.LookAt(target + Vector3.up * 1.48f);
                camera.fieldOfView = 56;
                yield return Seconds(1);
                var cars = traffic.NearbyCars.Where(c => gc.Fleet.LocalBody(c) != null).ToArray();
                var previous = cars.Select(c => c.Vehicle.Position).ToArray();
                w.Clock.Advance((35.8 - (game.Now + area.Offset) % 48 + 48) % 48);
                var origin = area.Position;
                // Centre the screenshot on the actual crossing, independent of the
                // machine's tour timeout multiplier. Keep a blocked red on record.
                double began = game.Now;
                while (game.Now - began < 6 && (!area.Walking || area.Progress < .44f || area.Progress > .56f))
                    yield return null;
                if (Afterfall.Core.Vec3.DistanceXZ(origin, area.Position) > 1) crossings++;
                if (cars.Where((c, i) => Afterfall.Core.Vec3.DistanceXZ(c.Vehicle.Position, previous[i]) > 1).Any()) driving++;
                Line($"Local traffic at {town.Name}, visible cars {cars.Length}, crossing travel {Afterfall.Core.Vec3.DistanceXZ(origin, area.Position):F1} m");
                yield return Capture("town_" + town.Name.Replace(" ", "_"));
                if (town.Name == "Gullhaven" || town.Name == "Greater Millbrook")
                {
                    camera.transform.position = target - right * 19 + Vector3.up * 24;
                    camera.transform.LookAt(target + right * 12);
                    camera.fieldOfView = 72;
                    yield return Seconds(.4f);
                    yield return Capture("district_" + town.Name.Replace(" ", "_"));
                }
                number++;
            }
            Line($"Town visits {number}, observed crossings {crossings}, observed car movement {driving}");
            Check(number >= 16 && crossings > 0 && driving > 0, "Streamed local traffic in the bus towns");
            Check(prompts == number, $"Walking survivors with interaction targets and named offers {prompts}/{number}");
            foreach (var doc in documents) doc.root.style.opacity = doc.opacity;
            foreach (var canvas in overlays) if (canvas != null) canvas.enabled = true;
            if (last != null) yield return MeetWalker(gc, last, camera);
            brain.enabled = true;
        }

        private IEnumerator MeetWalker(GameController gc, StreetTraffic.District area, Camera camera)
        {
            var game = gc.Session;
            var world = game.World;
            float until = Time.realtimeSinceStartup + 12;
            while (area.Walking && Time.realtimeSinceStartup < until) yield return null;
            var walker = gc.Fleet.WalkerAt(area);
            if (walker == null || area.Walking) { Check(false, "Met a local pedestrian at the kerb"); yield break; }
            Vector3 axis = (area.B.ToUnity() - area.A.ToUnity()).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, axis);
            var position = walker.transform.position;
            gc.Player.Teleport(position + side * 2.2f + Vector3.up * .1f);
            gc.Player.transform.rotation = Quaternion.LookRotation(-side);
            camera.transform.position = position + side * 2.85f + Vector3.up * 1.65f + axis * 3.1f;
            camera.transform.LookAt(position + Vector3.up * 1.05f + side);
            camera.fieldOfView = 42;
            yield return Seconds(.4f);
            Vector3 eye = gc.Player.transform.position + Vector3.up * 1.4f;
            bool aimed = Physics.Raycast(eye, walker.FocusPoint - eye, out var hit, 4f, Layers.InteractMask, QueryTriggerInteraction.Collide)
                && ReferenceEquals(hit.collider.GetComponentInParent<IInteractable>(), walker);
            Check(aimed, $"Aimed at the crossing survivor {area.Name} from the pavement");
            if (!aimed) yield break;
            string prompt = walker.Prompt(gc);
            int before = world.Colonists.Count;
            walker.Interact(gc);
            Check(area.HasPedestrian && world.Colonists.Count == before, $"Without a bed the walker stays. Offer {prompt}");
            yield return Seconds(.6f);
            yield return Capture("invitation");
            // Provide the prerequisites only in the isolated tour world.
            var bed = StructureFactory.Create(world, game.Content.Building("bed"), (position + side * 7).ToSim(), 0, StructureState.Complete);
            StructureFactory.InitializeComponents(world, game.Content, bed);
            world.AddStructure(bed);
            if (area.WantsCount > 0) game.Player.Inventory.TryAdd(area.WantsItem, area.WantsCount);
            walker.Interact(gc);
            yield return Seconds(.45f);
            var member = world.Colonists.Values.SingleOrDefault(x => x.SeedKey == area.SurvivorKey);
            Check(member != null && member.Recruited && member.HomeBed == bed.Id && gc.Sync.ColonistViewOf(member.Id) != null &&
                !gc.Fleet.HasCrossing(area) && world.Colonists.Count == before + 1, $"{area.Name} joined the colony with one view and a bed");
            yield return Capture("settler");
        }

        // Optional motion review with the real character controller, terrain probes and pedestrians.
        // Fixed capture time is confined to this shot. File encoding is outside the frame benchmarks.
        private IEnumerator RecordStride(GameController gc, Camera camera)
        {
            const int rate = 30;
            const float dt = 1f / rate;
            var player = gc.Player;
            var start = NorthbridgeJunction.Point(0, 17.5f, -6.5f);
            var ground = gc.Session.World.Layout.Ground(start.X, start.Z).ToUnity();
            var along = (NorthbridgeJunction.Point(0, 18.5f, -6.5f).ToUnity() - start.ToUnity()).normalized;
            var right = Vector3.Cross(Vector3.up, along);
            string folder = System.IO.Path.Combine(_dir, "stride");
            System.IO.Directory.CreateDirectory(folder);
            float oldStep = Time.captureDeltaTime;
            float oldFov = camera.fieldOfView;
            var endOfFrame = new WaitForEndOfFrame();
            player.Teleport(ground + Vector3.up * .08f);
            camera.fieldOfView = 35;
            try
            {
                Time.captureDeltaTime = dt;
                for (int i = -30; i < rate * 10; i++)
                {
                    float t = i * dt;
                    float speed = i < -12 ? 1f : t >= 2 && t < 6 ? 1.4f : t >= 7 && t < 8.5f ? 3.6f : 0f;
                    Vector3 pos = player.transform.position;
                    float track = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.5f, 8.5f, t));
                    float angle = Mathf.Lerp(27, 122, track) * Mathf.Deg2Rad;
                    Vector3 offset = (along * Mathf.Cos(angle) + right * Mathf.Sin(angle)) * 4.1f;
                    camera.transform.position = pos + Vector3.up * 1.25f + offset;
                    camera.transform.LookAt(pos + Vector3.up);
                    Vector3 axis = camera.transform.forward;
                    axis.y = 0;
                    axis.Normalize();
                    var input = new Vector2(Vector3.Dot(along, Vector3.Cross(Vector3.up, axis)), Vector3.Dot(along, axis));
                    player.SetScriptedMove(input * (speed / PlayerCharacter.RunSpeed), false);
                    if (i >= 0)
                    {
                        yield return endOfFrame;
                        var image = ScreenCapture.CaptureScreenshotAsTexture();
                        try { System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder, $"{i:D4}.jpg"), image.EncodeToJPG(94)); }
                        finally { Destroy(image); }
                    }
                    yield return null;
                }
                float travelled = Vector3.Dot(player.transform.position - ground, along);
                Check(travelled > 9, $"Street motion, 300 frames at 30 Hz, travelled {travelled:F2} m along the pavement");
            }
            finally
            {
                player.SetScriptedMove(Vector2.zero, false);
                Time.captureDeltaTime = oldStep;
                camera.fieldOfView = oldFov;
            }
        }

        // Observe a full live phase, then use the same handover as the player's interact key.
        private IEnumerator Intersection(GameController gc, Camera camera)
        {
            var game = gc.Session;
            var cars = game.Traffic.Cars;
            var layout = game.World.Layout;
            var waitAt = NorthbridgeJunction.Point(0, 22, -6.1f);
            gc.Player.Teleport(layout.Ground(waitAt.X, waitAt.Z).ToUnity());
            RemoveZombies(gc);
            yield return Seconds(1);
            var crossing = game.World.Colonists.Values.Where(c => NorthbridgeJunction.Crossing(c.SeedKey) >= 0).ToArray();
            var minimum = crossing.Select(c => Afterfall.Core.Vec3.DistanceXZ(c.Position, c.Anchor)).ToArray();
            var maximum = minimum.ToArray();
            var moved = new bool[crossing.Length];
            bool go = false, amber = false, stop = false, walk = false;
            float deadline = Time.realtimeSinceStartup + 125;
            var centre = layout.Ground(1360, 6970).ToUnity();
            var frame = Quaternion.Euler(0, NorthbridgeJunction.Heading(0), 0);
            camera.fieldOfView = 54;
            camera.transform.position = centre + frame * new Vector3(-5.3f, 2.45f, 20.8f);
            camera.transform.LookAt(centre + frame * new Vector3(-3.2f, 2.68f, 9.8f));
            double begun = game.Now;
            while (Time.realtimeSinceStartup < deadline && game.Now - begun < 106)
            {
                double phase = game.Now % NorthbridgeJunction.Cycle;
                for (int i = 0; i < crossing.Length; i++)
                    if (gc.Sync.ColonistViewOf(crossing[i].Id)?.OnNavMesh == true)
                    {
                        float offset = Afterfall.Core.Vec3.DistanceXZ(crossing[i].Position, crossing[i].Anchor);
                        minimum[i] = Mathf.Min(minimum[i], offset);
                        maximum[i] = Mathf.Max(maximum[i], offset);
                        moved[i] = maximum[i] - minimum[i] > 10;
                    }
                if (!go && phase > 3 && phase < 10) { go = true; yield return Capture("green"); }
                if (!amber && phase > 12.3 && phase < 14.7) { amber = true; yield return Capture("amber"); }
                if (!stop && phase > 16 && phase < 46 &&
                    cars.Any(c => c.Route.Arm == 0 && c.ToStop < .25f && c.Speed < .15f))
                {
                    stop = true;
                    yield return Capture("red");
                }
                if (!walk && phase > 36.6 && phase < 38.2)
                {
                    walk = true;
                    // The cars held at red wait right before the camera of the other lights: this one looks past them, at those who
                    // cross, at both ends of the stripes and at the sign on the other side.
                    Vector3 at = camera.transform.position, middle = centre + frame * new Vector3(0f, 1.1f, 9.4f);
                    Quaternion look = camera.transform.rotation;
                    var crossed = crossing.Where(c => NorthbridgeJunction.Crossing(c.SeedKey) == 0).Select(c => c.Position.ToUnity() + Vector3.up * 1.2f).ToList();
                    crossed.AddRange(new[] { new Vector3(-5f, 0.3f, 9.4f), new Vector3(5f, 0.3f, 9.4f), new Vector3(6f, 2.05f, 10f) }.Select(p => centre + frame * p));
                    PlaceCamera(gc, EyeFor(gc, middle, crossed, 11f, 2.4f, NorthbridgeJunction.Heading(0) - 30f, 54f, out int seen), middle, 54f);
                    Line($"The crossing at the walk sign: {seen} of {crossed.Count} points of it in clear view");
                    // They have left the curb and the sign is still white; what changed its level of detail with the leap has settled.
                    yield return Until(() => game.Now % NorthbridgeJunction.Cycle > 38.4, 4);
                    yield return Capture("walk");
                    camera.transform.SetPositionAndRotation(at, look);
                    yield return Seconds(0.6f);
                }
                if (go && amber && stop && walk && moved.All(x => x)) break;
                yield return null;
            }
            Check(go && amber && stop && walk, $"Signal observations green {go}, amber {amber}, held on red {stop}, walk {walk}");
            Check(crossing.Length == 4 && moved.All(x => x), $"Crossings over ten metres on NavMesh {moved.Count(x => x)}/{crossing.Length}");

            // Pick an approaching car on a straight section, away from the stop line.
            TrafficDriver driver = null;
            deadline = Time.realtimeSinceStartup + 15;
            while (driver == null && Time.realtimeSinceStartup < deadline)
            {
                for (int i = 0; i < cars.Count; i++)
                {
                    var c = cars[i];
                    if (c.Route.Arm < 0 || c.ToStop < 27 || c.ToStop > 65 || c.Speed < 4 || !c.CanPullOver(P(.1f) + .1f)) continue;
                    var body = gc.Fleet.LocalBody(i);
                    if (body != null && body.gameObject.activeInHierarchy)
                    {
                        driver = body.GetComponent<TrafficDriver>();
                        break;
                    }
                }
                yield return null;
            }
            Check(driver != null, "Found a moving vehicle to flag down");
            if (driver == null) yield break;
            var car = driver.Car;
            string key = car.Vehicle.SeedKey;
            void Stand(float ahead)
            {
                var point = driver.transform.TransformPoint(2.65f, 0, ahead).ToSim();
                gc.Player.Teleport(layout.Ground(point.X, point.Z).ToUnity());
            }
            Stand(10);
            yield return Seconds(.1f);
            float approach = car.Speed;
            driver.Interact(gc);
            yield return Seconds(1.65f);
            Check(approach > 1 && car.Speed < .1f && car.HailedUntil > game.Now, $"Signalled {key} at {approach:0.0} m/s, now {car.Speed:0.0} m/s");
            Stand(0);
            camera.transform.position = driver.transform.TransformPoint(5, 2, 6);
            camera.transform.LookAt(driver.FocusPoint);
            yield return Seconds(.2f);
            driver.Interact(gc);
            yield return Seconds(1.25f);
            var v = gc.Player.Vehicle;
            Check(v != null && game.Vehicles.Current?.SeedKey == key && !game.Traffic.Active(car), $"Took the wheel of {key}, {cars.Count} still in traffic");
            if (v == null) yield break;
            var initial = v.transform.position;
            gc.ScriptedDriving = new Vector3(0, .65f, 0);
            yield return Seconds(1.42f);
            gc.ScriptedDriving = new Vector3(0, 0, 1);
            float distance = Vector3.Distance(v.transform.position, initial);
            Check(distance > 1, $"Drove former commuter {distance:0.0} m under player control");
            camera.transform.position = v.transform.TransformPoint(-4.3f, 1.6f, 5);
            camera.transform.LookAt(v.transform.position + Vector3.up);
            yield return Capture("at_wheel");
            yield return Seconds(1);
            gc.ScriptedDriving = null;
            gc.ExitVehicle(true);
            yield return Seconds(.4f);
        }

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
            string[] timingArgs = System.Environment.GetCommandLineArgs();
            bool sustained = System.Array.IndexOf(timingArgs, "-afterfall-tour-cadence") >= 0;
            if (sustained && System.Array.IndexOf(timingArgs, "-afterfall-tour-uncapped") >= 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            camera.transform.position = target + new Vector3(0, 2.1f, -16);
            camera.transform.LookAt(target + new Vector3(0, 16, 78));
            yield return Seconds(2);
            LogRendering();
            yield return Capture("high_street");
            yield return MeasureFrames("Northbridge central avenue", 4f);
            if (sustained) yield return MeasureFrames("sustained avenue", 20f);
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
                if (System.Environment.GetCommandLineArgs().Contains("-afterfall-tour-motion"))
                    yield return RecordStride(gc, camera);
                if (System.Environment.GetCommandLineArgs().Contains("-afterfall-tour-signals"))
                    yield return Intersection(gc, camera);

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
                if (sustained) yield return MeasureFrames("sustained market", 20f);
                Line($"Reused city buffers for {gc.Chunks.DetailedReuses} detailed chunks and {gc.Chunks.SkylineReuses} skylines");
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
