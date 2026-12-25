using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    /// <summary>The basin scene of the scripted tour: a new game in the 64 km Kessel Basin and a visit to its biomes and its city.</summary>
    public sealed partial class AutoTour
    {
        /// <summary><c>-afterfall-tour-basin</c>: run only the basin scene.</summary>
        public const string OnlyBasinFlag = "-afterfall-tour-basin";

        private IEnumerator BasinScene(GameController previous, bool driveOnly)
        {
            Line("— The Kessel Basin (world version 3) —");
            float t0 = Time.realtimeSinceStartup;
            bool coast = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-coast") >= 0;
            bool homes = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-neighbourhood") >= 0;
            bool legacy = homes && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-coast1") >= 0;
            _boot.StartNewGame(DifficultyPreset.Survival, 20261107, GameMode.Survival, 3, coast, legacy,
                homes && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-coast2") >= 0, setup: TourRules());
            float timeout = Time.realtimeSinceStartup + P(240f);
            while ((_boot.Game == null || _boot.Game == previous || !_boot.Game.Running) && Time.realtimeSinceStartup < timeout) yield return null;
            GameController gc = _boot.Game;
            if (gc == null || gc == previous || !gc.Running)
            {
                Line("FAIL: the basin did not load");
                yield break;
            }
            float loaded = Time.realtimeSinceStartup - t0;
            while (!gc.NavReady && Time.realtimeSinceStartup < timeout) yield return null;
            GameSession s = gc.Session;
            WorldLayout l = s.World.Layout;
            s.Threats.SpawningEnabled = false;
            s.Weather.Hold(Afterfall.Domain.Weather.WeatherKind.Clear);
            bool traffic = coast && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-fleet") >= 0;
            bool towns = coast && System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-towns") >= 0;
            SkipTo(gc, traffic || towns ? 9.0 : 15.5);
            if (coast)
            {
                Check(l.Size == 10240 && gc.NavReady, $"Coastal world playable after {loaded:F1} s, navigation ready {gc.NavReady}");
                if (towns)
                    yield return TownCrossings(gc);
                else if (homes) yield return Neighbourhood(gc);
                else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-rooms") >= 0)
                    yield return CoastalRooms(gc);
                else if (traffic)
                    yield return FollowTraffic(gc);
                else if (driveOnly) yield return CoastDrive(gc);
                else if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-fittings") >= 0)
                    yield return InspectCoastColliders(l);
                else yield return CoastServices(gc);
                yield break;
            }
            Check(l.IsChunked && Mathf.Approximately(l.Size, 65536f), $"A new game in {l.RegionName}: {l.Size / 1000f:0} km across, {l.GeneratedChunkCount} chunks generated, {s.World.SeededChunks.Count} seeded, {s.World.ResourceNodes.Count} nodes, {s.World.Structures.Count} structures, {s.World.Zombies.Count} infected");
            Line($"Basin load: playable after {loaded:0.0} s");
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-landings") >= 0)
            {
                RemoveZombies(gc);
                foreach (int x in new[] { 101, 103 })
                {
                    var chunk = l.EnsureChunk(x, 52);
                    var deck = chunk.Props.Single(o => o.Kind == "landing");
                    var approach = chunk.Streets.Single(r => r.FootOnly && Vec3.DistanceXZ(r.Points.Last(), deck.Position + new Vec3(0, 0, 21)) < .2f);
                    var target = deck.Position + new Vec3(2, 0, -13);
                    yield return WalkAccess(gc, "landing_" + x, approach.Points.Concat(new[] { target }).ToArray(), 130f);
                    var crate = s.World.Structures.Values.FirstOrDefault(o => o.SeedKey == "freight:landing:" + x);
                    Check(crate?.Storage != null && s.CanAccess(crate.Storage.Id, out _), "Reached cargo at Aldwater landing " + x);
                    if (crate?.Storage != null)
                    {
                        var view = gc.Sync.StructureViewOf(crate.Id);
                        view?.Interact(gc);
                        Check(gc.Ui.CurrentWindow is UI.ContainerWindow, "Opened cargo on the pier " + x);
                        gc.Ui.CloseWindow();
                    }
                }
                yield break;
            }
            bool onlyAirport = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-freight") >= 0;
            if (onlyAirport || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-links") >= 0)
            {
                RemoveZombies(gc);
                ChunkContent District(string id)
                {
                    var poi = l.Pois.Single(p => p.Id == id);
                    return l.EnsureChunk(WorldLayout.ChunkOf(poi.Center.X), WorldLayout.ChunkOf(poi.Center.Z));
                }

                foreach (string id in onlyAirport ? System.Array.Empty<string>() : new[] { "atlas_market", "atlas_quay" })
                {
                    var roads = District(id).Streets;
                    int count = id == "atlas_market" ? 14 : 1;
                    for (int i = 0; i < count; i++)
                    {
                        var link = roads[roads.Count - count + i];
                        string name = $"{id}_{i + 1:D2}";
                        Check(link.FootOnly && link.Width == 2f, $"Selected the pedestrian link {name}");
                        Vec3 delta = link.Points.Last() - link.Points[0];
                        yield return WalkAccess(gc, name, link.Points.ToArray(), Mathf.Atan2(delta.X, delta.Z) * Mathf.Rad2Deg);
                    }
                }
                var air = District("centre_air");
                var apron = air.Streets.Single(r => r.StreetClass == "apron");
                var access = air.Streets.Where(r => r.StreetClass == "service" && r.Points.Last().Z == apron.Points[0].Z)
                    .OrderBy(r => r.Points[0].X).ToList();
                Check(access.Count == 2, "Both service corridors meet the apron");
                foreach (var road in access)
                    yield return WalkAccess(gc, road == access.First() ? "apron_west" : "apron_east", road.Points.ToArray(), 0f);
                var supply = air.Fixtures.Single(o => o.Key == "freight:centre_air:west");
                var lane = air.Streets.Where(r => r.StreetClass == "loading").OrderBy(r => r.Points[0].X).First();
                var bay = supply.Position + new Vec3(1.65f, 0f, 0f);
                yield return WalkAccess(gc, "cargo_west", new[] { lane.Points[0], bay }, -90f);
                var crate = s.World.Structures.Values.FirstOrDefault(o => o.SeedKey == supply.Key);
                Check(crate?.Storage != null && s.CanAccess(crate.Storage.Id, out _), "Airport cargo accessible from the loading lane");
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-access") >= 0)
            {
                // This measures pedestrian clearance. Keep combat out of this isolated
                // tour without changing any gameplay settings or the timed stress route.
                RemoveZombies(gc);
                var mill = l.EnsureChunk(0, 0).Streets.Single(r => r.FootOnly && r.Points[0].X == 209f);
                yield return WalkAccess(gc, "millbrook", mill.Points.AsEnumerable().Reverse().ToArray(), 0f);
                var bank = l.EnsureChunk(56, 83);
                var junction = new Vec3(29009.73f, 0, 42654.25f);
                var route = bank.Streets.Where(r => r.FootOnly && Vec3.DistanceXZ(junction, r.Points[0]) < 1)
                    .OrderBy(r => r.Points.Last().X).First();
                var home = BuildingPlans.PlaceCityBlock(bank.Blocks.OrderBy(b =>
                    Vec3.DistanceXZ(b.Position, new Vec3(28952.22f, 0, 42682.89f))).First());
                var door = home.Plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
                var porch = home.ToWorld(door.X, door.Z + 2f, 0);
                Line($"Riverbank target {home.Plan.Id}, doorstep {porch.X:F2},{porch.Z:F2}");
                yield return WalkAccess(gc, "riverbank", route.Points.Concat(new[] { l.Ground(porch.X, porch.Z) }).ToArray(), home.Yaw + 180f);
                CheckFrontages(l.EnsureChunk(81, 95));
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-atlas") >= 0)
            {
                yield return AtlasTour(gc);
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-cottage") >= 0)
            {
                yield return CottageVisit(gc, l);
                yield break;
            }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-cedar") >= 0)
            {
                yield return CedarRiseHomes(gc);
                yield break;
            }
            if (driveOnly)
            {
                yield return BasinHighwayDrive(gc);
                yield break;
            }
            yield return Seconds(3f);
            yield return Capture("90_basin_start");
            yield return MeasureFrames("basin start (Millbrook)", 4f);
            Vector3 grit = gc.Player.transform.position + Vector3.up * 0.8f + gc.Player.transform.right * 1.1f;
            Check(WorldEffects.Impact(grit, gc.CameraRig.Camera.transform.position, 1f), "Impact dust acquired a handle from the particle pool");
            yield return Seconds(0.18f);
            yield return Capture("90a_basin_impact_dust");

            var stops = new (string Name, float X, float Z, float Yaw, float Pitch)[]
            {
                ("Kesselmouth, Old Quarter", 39980f, 30250f, 40f, 4f),
                ("Kesselmouth, terraced streets", 33300f, 33900f, 120f, 6f),
                ("Kesselmouth, Docklands", 51800f, 29800f, 200f, 6f),
                ("the Aldwater in the city", 44500f, 31200f, 250f, 10f),
                ("the Greyspine (snow)", 6300f, 30400f, 90f, 2f),
                ("the High Moor", 30200f, 54200f, 0f, 8f),
                ("the Lake District", 50600f, 54200f, 30f, 8f),
                ("the Scar", 10600f, 6200f, 60f, 8f),
                ("the southern coast", 57600f, 9400f, 90f, 10f),
                ("Harrowgate", 14050f, 8880f, 20f, 8f)
            };
            int shot = 0;
            foreach ((string name, float x, float z, float yaw, float pitch) in stops)
            {
                bool arrived = false;
                yield return gc.TeleportTo(new Vec3(x, l.HeightAt(x, z), z).ToUnity(), name, false, P(60f), () => arrived = true);
                if (!arrived)
                {
                    Check(false, $"Could not reach {name} at {x},{z}");
                    shot++;
                    continue;
                }
                // Let streaming catch up: terrain, chunks, the city's meshes and the NavMesh.
                float settle = Time.realtimeSinceStartup + P(25f);
                yield return Seconds(2f);
                while ((gc.TerrainTiles.PaintingTiles > 0 || l.PendingChunks > 0 || gc.NavBaking) && Time.realtimeSinceStartup < settle) yield return null;
                yield return Seconds(2.5f);
                Vector3 here = gc.Player.transform.position.ToWorld();
                gc.CameraRig.Look(yaw, pitch);
                yield return Seconds(1f);
                ChunkViews v = gc.Chunks;
                Vector3 local = gc.Player.transform.position;
                bool onMesh = UnityEngine.AI.NavMesh.SamplePosition(local, out UnityEngine.AI.NavMeshHit nh, 3f, UnityEngine.AI.NavMesh.AllAreas);
                Check(Mathf.Abs(local.x) < 2600f && Mathf.Abs(local.z) < 2600f && onMesh,
                    $"Floating origin at {Fmt(Conversions.Origin)} after {gc.OriginShifts} shifts: the survivor is at Unity {Fmt(local)} (world {Fmt(here)}), on the NavMesh {onMesh} (window at {Fmt(gc.NavWindowCentre)}, {UnityEngine.AI.NavMesh.CalculateTriangulation().indices.Length / 3} triangles)");
                Check(Vector3.Distance(Flat(here), new Vector3(x, 0, z)) < 60f && gc.IsWorldReadyAt(here.FromWorld()),
                    $"At {name} {Fmt(here)}, {here.y:0} m: {l.GeneratedChunkCount} chunks made, city {v.DetailedChunks} detailed + {v.SkylineChunks} skyline, {gc.Sync.NodeViewCount} node views, {gc.TerrainTiles.LoadedTiles} tiles ({gc.TerrainTiles.PaintingTiles} painting, camera at {Fmt(gc.CameraRig.Camera.transform.position.ToWorld())}, ground {l.HeightAt(here.x, here.z):0} m)");
                if (name == "the Lake District")
                    Check(gc.FarTrees != null && gc.FarTrees.VisibleCells > 20, $"Distant trees stand in for the real ones beyond {WorldSync.NodeViewRadius:0} m: {gc.FarTrees?.VisibleCells} cells in {gc.FarTrees?.ChunkCount} chunks");
                if (shot == 0)
                {
                    float mw = Time.realtimeSinceStartup + P(20f);
                    while (gc.Maps.Detail == null && Time.realtimeSinceStartup < mw) yield return null;
                    yield return Seconds(1f);
                    Check(gc.Maps.Detail != null, $"The minimap draws the city's streets and buildings from a local map around the survivor (from {gc.Maps.DetailOrigin})");
                }
                yield return Capture($"9{(shot < 9 ? "" : "9")}{shot + 1}_basin_{name.Replace(" ", "_").Replace(",", "").Replace("(", "").Replace(")", "")}");
                yield return MeasureFrames(name, 3f);
                shot++;
            }
            yield return BasinInteriors(gc, l);
            yield return CityTowers(gc, l);
            yield return RoadRoute(gc, l);
            yield return TownSurvivor(gc, l);
            float wait = Time.realtimeSinceStartup + P(30f);
            while (!gc.Maps.Ready && Time.realtimeSinceStartup < wait) yield return null;
            Check(gc.Maps.Ready, $"The basin's world map was drawn ({gc.Maps.OverviewSize}×{gc.Maps.OverviewSize} px for {l.Size / 1000f:0} km)");
            gc.Maps.RevealAll = true;
            gc.Ui.ToggleWorldMap();
            yield return Seconds(1.5f);
            yield return Capture("99z_basin_world_map");
            gc.Ui.CloseWindow();
            gc.Maps.RevealAll = false;
            var t = (TiledHeightField)l.Height;
            Line($"Basin streaming: {t.TilesBuilt} height tiles made ({t.CachedTiles} cached), {l.GeneratedChunkCount} chunks generated, {s.World.SeededChunks.Count} seeded, {s.World.ResourceNodes.Count} nodes and {s.World.Structures.Count} structures in the world, {s.World.Zombies.Count} infected");
            var timer = System.Diagnostics.Stopwatch.StartNew();
            string save = Afterfall.Persistence.SaveSerializer.Serialize(s.World, "tour", 1);
            double writeMs = timer.Elapsed.TotalMilliseconds;
            timer.Restart();
            var restored = Afterfall.Persistence.SaveSerializer.Deserialize(save, s.Content, new List<string>());
            timer.Stop();
            Check(restored.SeededChunks.SetEquals(s.World.SeededChunks) && restored.Vehicles.Count == s.World.Vehicles.Count,
                $"Basin save round-trip preserved seeded sectors and {restored.Vehicles.Count} vehicles");
            Line($"Basin save serialization {writeMs:0.0} ms, restore {timer.Elapsed.TotalMilliseconds:0.0} ms (in memory)");
            Check(save.Length < 20_000_000, $"A save after crossing the basin is {save.Length / 1024} KB");
            yield return CottageVisit(gc, l);
        }

        // Compare finishes only within one family, outside the timed route. Expanding these
        // plans must never influence the streaming measurements in the separate stress tour.
        private void CheckFrontages(ChunkContent sector)
        {
            int houses = 0, mismatches = 0;
            var old = new HashSet<(string, int)>();
            var finishes = new HashSet<(string, Color)>();
            var combinations = new HashSet<(string, Color, Color, int)>();
            foreach (var b in sector.Blocks)
            {
                if (b.Kind != "city_semi") continue;
                var plan = BuildingPlans.PlaceCityBlock(b).Plan;
                int style = Frontage.Style(b);
                if (Frontage.Style(plan) != style) mismatches++;
                houses++;
                old.Add((plan.Facade, plan.FacadeTint));
                Color tone = Frontage.Finish(plan.Facade, style);
                finishes.Add((plan.Facade, tone));
                combinations.Add((plan.Facade, tone, Frontage.Trim(style), (style >> 8) & 3));
            }
            Check(houses > 0 && mismatches == 0 && finishes.Count > old.Count,
                $"Frontages in sector {sector.X},{sector.Z}: {houses} semi blocks, {old.Count} original finishes, {finishes.Count} current finishes, " +
                $"{combinations.Count} finish/trim/window combinations, {mismatches} mismatches between merged and live styles");
        }

        private IEnumerator WalkAccess(GameController gc, string name, Vec3[] stops, float heading)
        {
            bool arrived = false;
            yield return gc.TeleportTo(stops[0].ToUnity(), name, false, P(60f), () => arrived = true);
            if (!arrived) { Check(false, $"Could not reach {name} footpath"); yield break; }
            RemoveZombies(gc);
            gc.CameraRig.Look(heading, 4f);
            yield return Seconds(3f);
            yield return Capture($"walk_{name}_approach");
            for (int i = 1; i < stops.Length; i++)
            {
                const int all = NavMesh.AllAreas;
                var path = new NavMeshPath();
                float deadline = Time.realtimeSinceStartup + P(25f);
                bool Route() => !gc.NavBaking &&
                    NavMesh.SamplePosition(gc.Player.transform.position, out var start, 1.5f, all) &&
                    NavMesh.SamplePosition(stops[i].ToUnity(), out var end, 1.5f, all) &&
                    NavMesh.CalculatePath(start.position, end.position, all, path) &&
                    path.status == NavMeshPathStatus.PathComplete;
                while (!Route() && Time.realtimeSinceStartup < deadline) yield return null;
                bool valid = Route();
                Check(valid, $"{name} footpath leg {i} has a complete navigation path");
                if (!valid) yield break;
                deadline = Time.realtimeSinceStartup + P(45f);
                foreach (var corner in path.corners)
                {
                    while (Time.realtimeSinceStartup < deadline)
                    {
                        var delta = Flat(corner - gc.Player.transform.position);
                        if (gc.Session.Player.Vitals.IsDead)
                        {
                            gc.Player.SetScriptedMove(Vector2.zero, false);
                            Check(false, $"Survivor died on {name} leg {i}");
                            yield break;
                        }
                        if (delta.sqrMagnitude < .15f) break;
                        gc.CameraRig.Look(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 4f);
                        gc.Player.SetScriptedMove(Vector2.up, false);
                        yield return null;
                    }
                }
                gc.Player.SetScriptedMove(Vector2.zero, false);
                float distance = Flat(gc.Player.transform.position - stops[i].ToUnity()).magnitude;
                Check(distance < 1.6f, $"Walked {name} leg {i}, {distance:F2} m from target");
                if (distance >= 1.6f) yield break;
                if (i + 1 < stops.Length)
                {
                    gc.CameraRig.Look(heading + 21f, -6f);
                    yield return Seconds(.8f);
                    yield return Capture($"walk_{name}_street");
                }
            }
            gc.CameraRig.Look(heading, 2f);
            yield return Seconds(1f);
            yield return Capture($"walk_{name}_door");
        }

        private IEnumerator CottageVisit(GameController gc, WorldLayout layout)
        {
            // The starting sectors can have been evicted during the regional circuit.
            // Resolve this fixed destination without depending on the current cache contents.
            for (int z = 0; z < 4; z++)
                for (int x = 0; x < 4; x++) layout.EnsureChunk(x, z);
            var home = layout.Props.Where(p => p.Kind == "house" && p.PoiId == "millbrook")
                .OrderBy(p => p.Position.X).ThenBy(p => p.Position.Z).FirstOrDefault();
            if (home == null) { Check(false, "Missing Millbrook cottage after loading Greater Millbrook"); yield break; }
            var turn = Quaternion.Euler(0f, home.Yaw, 0f);
            Vector3 Point(float x, float z) => home.Position.ToUnity() + turn * new Vector3(x, 0.2f, z);
            bool arrived = false;
            yield return gc.TeleportTo(Point(1.4f, 4.4f), "Millbrook cottage", false, P(60f), () => arrived = true);
            if (!arrived) { Check(false, "Could not reach Millbrook cottage"); yield break; }
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-afterfall-tour-cottage") >= 0)
                RemoveZombies(gc);
            float deadline = Time.realtimeSinceStartup + P(45f);
            yield return Seconds(2f);
            while (gc.NavBaking && Time.realtimeSinceStartup < deadline) yield return null;
            IEnumerator Walk(float x, float z)
            {
                yield return WalkToPoint(gc, Point(x, z).ToSim(), true);
                float gap = Flat(gc.Player.transform.position - Point(x, z)).magnitude;
                Check(gap < .35f, $"Cottage walk to {x:F2},{z:F2}, {gap:F2} m from target");
            }
            bool PathTo(float x, float z)
            {
                const int all = UnityEngine.AI.NavMesh.AllAreas;
                var path = new UnityEngine.AI.NavMeshPath();
                return UnityEngine.AI.NavMesh.SamplePosition(Point(1.4f, 1.65f), out var start, 0.8f, all) &&
                    UnityEngine.AI.NavMesh.SamplePosition(Point(x, z), out var end, 0.7f, all) &&
                    UnityEngine.AI.NavMesh.CalculatePath(start.position, end.position, all, path) &&
                    path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
            }
            Check(PathTo(-1.1f, -1.43f), "Millbrook cottage kitchen is reachable from the living room on the NavMesh");
            Check(PathTo(2.47f, -0.38f), "Millbrook cottage bedroom is reachable from the living room on the NavMesh");
            yield return Walk(1.38f, .92f);
            gc.CameraRig.Look(home.Yaw + 180f, 14f);
            yield return Seconds(1.2f);
            yield return Capture("99z1_cottage_bedroom");
            yield return Walk(-1.04f, 1.32f);
            gc.CameraRig.Look(home.Yaw + 195f, 19f);
            yield return Seconds(1.2f);
            yield return Capture("99z2_cottage_kitchen");
            string key = CottageBathroom.Key(home);
            var door = gc.Session.World.Structures.Values.FirstOrDefault(o => o.SeedKey == key + ":door");
            var sink = gc.Session.World.Structures.Values.FirstOrDefault(o => o.SeedKey == key + ":basin");
            Check(door != null && sink?.Storage != null, "Millbrook bathroom has a real door and a basin with usable storage");
            if (door == null || sink == null) yield break;
            // Start on the latch side, clear of the moving door. Use the normal collision controller.
            yield return Walk(-.5f, .19f);
            if (!door.DoorOpen) gc.Session.ToggleDoor(door.Id);
            yield return Seconds(1.2f);
            Check(door.DoorOpen && PathTo(-2.36f, 1.08f), "Bathroom has a complete path from the living room");
            yield return Walk(-.87f, .86f);
            gc.CameraRig.Look(home.Yaw - 90f, 23f);
            yield return Seconds(.55f);
            yield return Capture("99z3_bathroom_doorway");
            yield return Walk(-2.38f, .85f);
            var local = Quaternion.Inverse(turn) * (gc.Player.transform.position - home.Position.ToUnity());
            Check(local.x < -2.04f && local.x > -3f && local.z > .05f && local.z < 1.7f,
                $"Walked into Millbrook bathroom at {local.x:F2},{local.z:F2}");
            gc.CameraRig.Look(home.Yaw - 78f, 37f);
            yield return Seconds(.7f);
            yield return Capture("99z3_bathroom");
            gc.CameraRig.Look(home.Yaw - 137f, 24f);
            yield return Seconds(.65f);
            yield return Capture("99z4_shower");
            var fittings = Object.FindObjectsByType<FittingView>(FindObjectsSortMode.None)
                .Where(f => Vector3.Distance(gc.Player.transform.position, f.FocusPoint) < 2.6f).ToList();
            var toilet = fittings.FirstOrDefault(f => f.Kind == "toilet");
            var shower = fittings.FirstOrDefault(f => f.Kind == "shower");
            var vitals = gc.Session.Player.Vitals;
            vitals.Bladder = 90f;
            vitals.Hygiene = 40f;
            toilet?.Interact(gc);
            Check(toilet != null && vitals.Bladder == 0f, "Used the cottage toilet from the bathroom floor");
            var inventory = gc.Session.Player.Inventory;
            inventory.TryAdd("water_bottle", 1);
            int bottles = inventory.Count("empty_bottle");
            shower?.Interact(gc);
            Check(shower != null && vitals.Hygiene == 100f && inventory.Count("empty_bottle") == bottles + 1,
                "Washed at the shower screen and recovered the empty bottle");
            yield return Walk(-2.67f, 2.06f);
            gc.CameraRig.Look(home.Yaw - 90f, 36f);
            yield return Seconds(.65f);
            yield return Capture("99z5_basin");
            // Supply one test item, then exercise the normal inventory access and transfer checks.
            int before = sink.Storage.Count("bandage");
            var bag = gc.Session.Player.Inventory;
            bool supplied = bag.TryAdd("bandage", 1);
            int slot = Enumerable.Range(0, bag.SlotCount).FirstOrDefault(i => bag.GetSlot(i).ItemId == "bandage");
            var transfer = gc.Session.Transfer(bag.Id, slot, sink.Storage.Id, 1);
            Check(supplied && transfer.Ok && sink.Storage.Count("bandage") == before + 1,
                $"Stored a bandage from beside the basin, prompt {gc.CurrentPrompt}, transfer {transfer.Message}");
            var saved = Afterfall.Persistence.SaveSerializer.Serialize(gc.Session.World, "bathroom", 1);
            var restored = Afterfall.Persistence.SaveSerializer.Deserialize(saved, gc.Session.Content, new List<string>());
            Check(restored.Structures.Values.Single(o => o.SeedKey == key + ":door").DoorOpen &&
                restored.Structures.Values.Single(o => o.SeedKey == key + ":basin").Id == sink.Id &&
                restored.Structures[sink.Id].Storage.Count("bandage") == before + 1,
                "Bathroom basin identity, bandage and open door survived restore");
        }

        /// <summary>Inside the city's buildings: the central station, a block of flats and a supermarket.</summary>
        private IEnumerator BasinInteriors(GameController gc, WorldLayout l)
        {
            var basin = (BasinWorld)l.Chunks;
            (Vec3 Centre, string Name) central = basin.Stations.FirstOrDefault(st => st.Name == "Kesselmouth Central");
            Check(central.Name != null, $"{basin.Stations.Count()} railway stations along the lines: {string.Join(", ", basin.Stations.Take(6).Select(st => st.Name))}…");
            if (central.Name == null) yield break;
            l.EnsureChunk(WorldLayout.ChunkOf(central.Centre.X), WorldLayout.ChunkOf(central.Centre.Z));
            var visits = new System.Collections.Generic.List<(string Label, PlacedPlan Plan, float X, float Z, int Floor, float Yaw)>();
            PlacedPlan station = l.Plans.FirstOrDefault(pp => pp.Plan.Name == central.Name);
            if (station != null) visits.Add(("the station's ticket hall", station, 0f, 2.5f, 0, 180f));
            // The nearest block of flats and supermarket among the chunks made so far.
            PlacedPlan Nearest(string kind) => l.Plans.Where(pp => pp.Plan.Id.StartsWith(kind + "|", System.StringComparison.Ordinal))
                .OrderBy(pp => Vec3.DistanceXZ(pp.Origin, central.Centre)).FirstOrDefault();
            PlacedPlan flats = Nearest(BuildingPlans.FlatsKind), market = Nearest(BuildingPlans.SupermarketKind);
            if (flats != null) visits.Add(($"the stair hall of {flats.Plan.Name} ({flats.Plan.Floors} storeys)", flats, -3f, 2.5f, 0, 180f));
            if (market != null) visits.Add(($"the sales floor of {market.Plan.Name}", market, 0f, 9f, 0, 180f));
            Check(flats != null && market != null, $"The city's chunks hold blocks of flats ({l.Plans.Count(pp => pp.Plan.Id.StartsWith("flats|", System.StringComparison.Ordinal))}) and supermarkets ({l.Plans.Count(pp => pp.Plan.Id.StartsWith("supermarket|", System.StringComparison.Ordinal))})");
            int n = 0;
            foreach ((string label, PlacedPlan plan, float px, float pz, int floor, float yaw) in visits)
            {
                Vec3 target = plan.ToWorld(px, pz, floor);
                gc.TeleportTo(target.ToUnity(), label, false);
                yield return null;
                float tp = Time.realtimeSinceStartup + P(60f);
                while (gc.Teleporting && Time.realtimeSinceStartup < tp) yield return null;
                float settle = Time.realtimeSinceStartup + P(20f);
                yield return Seconds(2f);
                while ((gc.TerrainTiles.PaintingTiles > 0 || l.PendingChunks > 0 || gc.NavBaking) && Time.realtimeSinceStartup < settle) yield return null;
                yield return Seconds(2f);
                gc.CameraRig.Look(plan.Yaw + yaw, 8f);
                yield return Seconds(1f);
                Vec3 at = gc.Player.transform.position.ToSim();
                PlanRoom room = l.RoomAt(at, out PlacedPlan inside);
                bool onMesh = UnityEngine.AI.NavMesh.SamplePosition(gc.Player.transform.position, out UnityEngine.AI.NavMeshHit hit, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
                int fixtures = gc.Session.World.Structures.Values.Count(st => Vec3.DistanceXZ(st.Position, plan.Origin) < Mathf.Max(plan.Plan.Width, plan.Plan.Depth) * 0.6f);
                Check(inside == plan && room != null && onMesh && fixtures >= 8,
                    $"Inside {label}: room {(room != null ? room.Name : "none")}, {fixtures} doors and fittings, on the NavMesh {onMesh}");
                yield return Capture($"99i{n++}_basin_{plan.Plan.Id.Substring(0, plan.Plan.Id.IndexOf('|'))}");
            }

            // Nothing is searched through a wall: outside the locked ticket office the desk inside is not offered,
            // while in the ticket hall the locker in front of the survivor is.
            if (station != null)
            {
                string Prompt() => gc.CurrentPrompt ?? "none";
                IEnumerator Stand(float px, float pz, float localYaw)
                {
                    Vec3 at = station.ToWorld(px, pz, 0);
                    at = new Vec3(at.X, Mathf.Max(at.Y, l.HeightAt(at.X, at.Z)) + 0.05f, at.Z); // outside, the ground may be above the floor
                    gc.Player.Teleport(at.ToUnity());
                    float yaw = station.Yaw + localYaw;
                    gc.Player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                    gc.CameraRig.Look(yaw, 10f);
                    yield return Seconds(0.8f);
                }
                // Back to the station first, waiting for its ground and buildings to load.
                gc.TeleportTo(station.ToWorld(0f, 2.5f, 0).ToUnity(), "the station", false);
                yield return null;
                float back = Time.realtimeSinceStartup + P(60f);
                while (gc.Teleporting && Time.realtimeSinceStartup < back) yield return null;
                yield return Seconds(3f);
                yield return Stand(14.45f, -4.7f, -90f); // against the east wall outside, the office desk 1.4 m away behind it
                yield return Seconds(1f);
                string outside = Prompt();
                Line($"  outside the office: survivor at {Fmt(gc.Player.transform.position.ToWorld())}; {gc.DescribeNearbyTargets()}");
                yield return Capture("99i8_basin_outside_office");
                yield return Stand(5.6f, 3.9f, 0f);     // in the hall, facing a locker
                float until = Time.realtimeSinceStartup + P(3f);
                while (!Prompt().Contains("Locker") && Time.realtimeSinceStartup < until) yield return null;
                string inside = Prompt();
                Line($"  in the hall: survivor at {Fmt(gc.Player.transform.position.ToWorld())}; {gc.DescribeNearbyTargets()}");
                yield return Capture("99i9_basin_hall_locker");
                Check(!outside.Contains("Desk") && inside.Contains("Locker"),
                    $"Interaction needs a clear line of sight: outside the office wall the prompt is \"{outside}\"; facing the hall locker it is \"{inside}\"");
            }
        }

        /// <summary>
        /// A survivor on Kingsmoor's square, made when the town's chunk is seeded: walk up, read the prompt
        /// and ask them to join (with no bed yet, they say what they need).
        /// </summary>
        private IEnumerator TownSurvivor(GameController gc, WorldLayout l)
        {
            PoiInfo town = l.Pois.First(p => p.Id == "kingsmoor");
            ChunkContent c = l.EnsureChunk(WorldLayout.ChunkOf(town.Center.X), WorldLayout.ChunkOf(town.Center.Z));
            SurvivorSeed seed = c?.Survivors.FirstOrDefault(x => x.Key == "survivor:kingsmoor");
            if (seed == null)
            {
                Line("FAIL: no survivor on Kingsmoor's square");
                yield break;
            }
            Vec3 stand = seed.Position + new Vec3(0f, 0f, 2.2f);
            gc.TeleportTo(new Vec3(stand.X, l.HeightAt(stand.X, stand.Z), stand.Z).ToUnity(), town.Name, false);
            yield return null;
            float wait = Time.realtimeSinceStartup + P(60f);
            while (gc.Teleporting && Time.realtimeSinceStartup < wait) yield return null;
            Afterfall.Domain.Colony.ColonistState survivor = null;
            wait = Time.realtimeSinceStartup + P(20f);
            while (Time.realtimeSinceStartup < wait)
            {
                survivor = gc.Session.World.Colonists.Values.FirstOrDefault(x => x.SeedKey == seed.Key);
                if (survivor != null && gc.Sync.ColonistViewOf(survivor.Id) != null) break;
                yield return null;
            }
            yield return Seconds(2f);
            if (survivor == null)
            {
                Line($"FAIL: {seed.Name} was not met on Kingsmoor's square");
                yield break;
            }
            Vector3 to = survivor.Position.ToUnity() - gc.Player.transform.position;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            gc.Player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            gc.CameraRig.Look(yaw, 8f);
            float until = Time.realtimeSinceStartup + P(3f);
            while ((gc.CurrentPrompt == null || !gc.CurrentPrompt.Contains(survivor.Name)) && Time.realtimeSinceStartup < until) yield return null;
            string prompt = gc.CurrentPrompt ?? "none";
            OpResult r = gc.Session.Recruit(survivor.Id);
            int met = gc.Session.World.Colonists.Count;
            Check(prompt.Contains("Talk to " + survivor.Name) && !r.Ok && r.Message.Contains(survivor.Story),
                $"Met {survivor.Name} on Kingsmoor's square ({met} survivors met so far in the basin): the prompt says \"{prompt}\"; asked to join with no bed: \"{r.Message}\"");
            yield return Capture("99s0_basin_town_survivor");

            // Stepping away: they go back to their day around their hideout, on the NavMesh.
            Vector3 away = Flat(gc.Player.transform.position - survivor.Position.ToUnity());
            if (away.sqrMagnitude < 0.01f) away = Vector3.forward;
            Vector3 back = survivor.Position.ToUnity() + away.normalized * 18f;
            back.y = gc.GroundHeight(back) + 0.1f;
            gc.Player.Teleport(back);
            Vec3 hideout = survivor.Anchor;
            float furthest = 0f;
            var doing = new HashSet<string>();
            // The rebuilt town NavMesh can finish after the conversation. Observe the routine once the agent has a mesh.
            until = Time.realtimeSinceStartup + P(60f);
            ColonistView view = null;
            bool routine = false;
            double begun = gc.Session.World.Clock.ElapsedSeconds;
            while (Time.realtimeSinceStartup < until)
            {
                furthest = Mathf.Max(furthest, Vec3.DistanceXZ(survivor.Position, hideout));
                doing.Add(survivor.Status);
                routine = doing.Any(d => d != "Talking to you" && d != "Waiting to be found");
                view = gc.Sync.ColonistViewOf(survivor.Id);
                if (view != null && view.OnNavMesh && routine && gc.Session.World.Clock.ElapsedSeconds - begun >= 10.0) break;
                yield return null;
            }
            Check(survivor.Anchored && view != null && view.OnNavMesh && routine && furthest <= Afterfall.Domain.Colony.ColonySystem.RoutineRadius + 1.5f,
                $"Left alone, {survivor.Name} goes about their day on the NavMesh ({string.Join(", ", doing)}; up to {furthest:0.0} m from their hideout)");
        }

        /// <summary>The heading (degrees) with the most room in front of the survivor at chest height, for a look round a room.</summary>
        private static float OpenestView(GameController gc)
        {
            Vector3 eye = gc.Player.transform.position + Vector3.up * 1.3f;
            float best = 0f, heading = 0f;
            for (int a = 0; a < 24; a++)
            {
                float yaw = a * 15f;
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                float d = Physics.Raycast(eye, dir, out RaycastHit hit, 30f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 30f;
                if (d > best)
                {
                    best = d;
                    heading = yaw;
                }
            }
            return heading;
        }

        /// <summary>Revision two street access and repeat arrivals in the packaged player.</summary>
        private IEnumerator AtlasTour(GameController gc)
        {
            var layout = gc.Session.World.Layout;
            string[] args = System.Environment.GetCommandLineArgs();
            // Keep the historical throughput test; also exercise the normal player cadence.
            if (System.Array.IndexOf(args, "-afterfall-tour-game-timing") < 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
            }
            Line($"Atlas {gc.Session.World.Settings.BasinContent} {Screen.width}x{Screen.height} quality {QualitySettings.names[QualitySettings.GetQualityLevel()]} vsync {QualitySettings.vSyncCount} cap {Application.targetFrameRate}");
            int extremes = System.Array.IndexOf(args, "-afterfall-tour-extremes");
            if (extremes >= 0)
            {
                if (extremes + 2 >= args.Length) { Check(false, "Supply a tower and neighbourhood ID"); yield break; }
                yield return ExtremeVisits(gc, args[extremes + 1], args[extremes + 2]);
                yield break;
            }
            bool suites = System.Array.IndexOf(args, "-afterfall-tour-suites") >= 0;
            bool checkFittings = suites && System.Array.IndexOf(args, "-afterfall-tour-fittings") >= 0;
            FittedStore firstStore = null;
            bool homes = System.Array.IndexOf(args, "-afterfall-tour-homes") >= 0;
            var destinations = new (string Id, Programme Use)[]
            {
                ("centre_cross", Programme.MarketHall), ("centre_cross", Programme.Store),
                ("centre_cross", Programme.Standard), ("centre_cross", Programme.Flats),
                ("atlas_market", Programme.Standard), ("centre_air", Programme.Terminal),
                ("centre_civic", Programme.Hospital), ("centre_depot", Programme.FireStation),
                ("centre_cross", Programme.MarketHall), ("centre_air", Programme.Terminal)
            };
            if (suites)
                destinations = new (string, Programme)[]
                {
                    ("centre_cross", Programme.MarketHall), ("centre_civic", Programme.Clinic),
                    ("centre_civic", Programme.Hospital), ("centre_civic", Programme.Library),
                    ("centre_civic", Programme.TownHall), ("centre_civic", Programme.School),
                    ("centre_civic", Programme.PoliceStation), ("centre_depot", Programme.FireStation),
                    ("centre_depot", Programme.Works), ("centre_depot", Programme.Barracks),
                    ("centre_air", Programme.Terminal), ("centre_cross", Programme.MarketHall)
                };
            if (homes)
                destinations = new (string, Programme)[] { ("centre_cross", Programme.Standard), ("centre_cross", Programme.Flats) };
            int index = 0;
            foreach (var stop in destinations)
            {
                var poi = layout.Pois.FirstOrDefault(p => p.Id == stop.Id);
                Check(poi != null, $"Located {stop.Id} on the map");
                if (poi == null) continue;
                var c = layout.EnsureChunk(WorldLayout.ChunkOf(poi.Center.X), WorldLayout.ChunkOf(poi.Center.Z));
                var block = c.Blocks.FirstOrDefault(b => b.PoiId == stop.Id && (b.Variant >> 4) == (int)stop.Use &&
                    (stop.Use != Programme.Standard || b.Kind == "city_terrace" || b.Parcel != null));
                if (block == null) { Check(false, $"Missing {stop.Use}"); continue; }
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(block);
                var plan = placed.Plan;
                if (index == 0)
                {
                    var lookup = gc.PrepareScenery(() => BuildingPlans.LocateCityBlock(layout, plan.Id));
                    while (!lookup.IsCompleted) yield return null;
                    Check(lookup.Result?.Plan.Id == plan.Id, "Inspector resolved the building entrance from its production ID");
                }
                string shot = $"atlas_{++index:00}_{stop.Id}_{stop.Use}";
                var door = plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
                Vec3 street = placed.ToWorld(door.X, door.Z + 3.2f, 0);
                bool arrived = false;
                yield return gc.TeleportTo(layout.Ground(street.X, street.Z).ToUnity(), plan.Name, false, P(60f), () => arrived = true);
                if (!AtEntrance(gc, arrived, street, plan.Id)) continue;
                float until = Time.realtimeSinceStartup + P(80f);
                while (Time.realtimeSinceStartup < until && (gc.Teleporting || gc.NavBaking ||
                    !gc.Session.World.Structures.Values.Any(o => o.SeedKey == door.Key))) yield return null;
                yield return Seconds(1f);
                Check(!gc.Teleporting && gc.IsWorldReadyAt(gc.Player.transform.position),
                    $"Ground at {poi.Name} {plan.Id}, {plan.Rooms.Count} rooms, {plan.Fixtures.Count} fixtures, sector {c.X},{c.Z}, {layout.GeneratedChunkCount} live, {layout.DescriptorBytes} estimated bytes, {layout.EvictedChunks} evictions");
                gc.CameraRig.Look(placed.Yaw + 154f, -12f);
                yield return Seconds(1f);
                yield return Capture(shot + "_street");
                var entry = gc.Session.World.Structures.Values.FirstOrDefault(o => o.SeedKey == door.Key);
                if (entry == null) { Check(false, "Door did not materialise"); continue; }
                if (!entry.DoorOpen) gc.Session.ToggleDoor(entry.Id);
                Check(entry.DoorOpen, "Street door open " + plan.Name);
                yield return Seconds(1f);
                Vec3 goal = placed.ToWorld(door.X, door.Z - 1.8f, 0);
                until = Time.realtimeSinceStartup + P(12f);
                while (Time.realtimeSinceStartup < until)
                {
                    Vector3 delta = Flat(goal.ToUnity()) - Flat(gc.Player.transform.position);
                    if (delta.sqrMagnitude < 0.55f) break;
                    gc.CameraRig.Look(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 4);
                    gc.Player.SetScriptedMove(Vector2.up, false);
                    yield return null;
                }
                gc.Player.SetScriptedMove(Vector2.zero, false);
                yield return Seconds(0.6f);
                var inside = gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * .2f, out int floor);
                bool mapped = UnityEngine.AI.NavMesh.SamplePosition(gc.Player.transform.position, out _, 1.4f, UnityEngine.AI.NavMesh.AllAreas);
                Check(inside?.Plan.Id == plan.Id && floor == 0 && mapped, $"Walked in {plan.Name}, floor {floor}, on NavMesh {mapped}");
                if (plan.Rooms.Any(r => r.Floor == 0 && (r.Name == "Concourse" || r.Name == "Corridor")) &&
                    (suites || stop.Use == Programme.Terminal || stop.Use == Programme.MarketHall || stop.Use == Programme.Hospital ||
                     stop.Use == Programme.FireStation))
                {
                    foreach (float x in new[] { door.X, door.X + 4.5f })
                    {
                        Vec3 step = placed.ToWorld(x, 0, 0);
                        until = Time.realtimeSinceStartup + P(10f);
                        while (Time.realtimeSinceStartup < until)
                        {
                            Vector3 delta = Flat(step.ToUnity()) - Flat(gc.Player.transform.position);
                            if (delta.sqrMagnitude < .18f) break;
                            gc.CameraRig.Look(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 4f);
                            gc.Player.SetScriptedMove(Vector2.up, false);
                            yield return null;
                        }
                        gc.Player.SetScriptedMove(Vector2.zero, false);
                        yield return null;
                    }
                    placed.ToPlan(gc.Player.transform.position.ToSim(), out float px, out float pz, out _);
                    PlanRoom actual = plan.RoomAt(0, px, pz);
                    Check(actual != null && (actual.Name == "Concourse" || actual.Name == "Corridor"),
                        $"Reached {actual?.Name} in {plan.Name} via the public hall");
                    gc.CameraRig.Look(placed.Yaw + 90f, 6f);
                }
                else gc.CameraRig.Look(OpenestView(gc), 7f);
                yield return Seconds(.6f);
                yield return Capture(shot + "_hall");
                if (homes) yield return VisitHome(gc, placed, door, shot);
                else if (suites)
                {
                    yield return VisitSuite(gc, placed, shot);
                    if (!checkFittings) continue;
                    var fitting = Object.FindObjectsByType<FittingView>(FindObjectsSortMode.None)
                        .Where(f => GameSession.ActionFor(f.Kind) == FittingAction.Store &&
                            Vector3.Distance(gc.Player.transform.position, f.FocusPoint) < 3.4f &&
                            Mathf.Abs(gc.Player.transform.position.y - f.FocusPoint.y) < 1.8f && gc.InSight(f, f.FocusPoint))
                        .OrderBy(f => Vector3.Distance(gc.Player.transform.position, f.FocusPoint)).FirstOrDefault();
                    if (fitting == null) continue;
                    fitting.Interact(gc);
                    var store = gc.Session.World.FittedStores.Values.FirstOrDefault(o => Vec3.Distance(o.Position, fitting.FocusPoint.ToSim()) < .1f);
                    Check(gc.Ui.CurrentWindow is UI.ContainerWindow && store != null, $"Opened {fitting.Kind} storage from {plan.Name}");
                    if (store != null && firstStore == null)
                    {
                        firstStore = store;
                        store.Contents.ClearAll(); // whatever was found in it
                        var bag = gc.Session.Player.Inventory;
                        bool added = bag.TryAdd("bandage", 1);
                        int slot = Enumerable.Range(0, bag.SlotCount).FirstOrDefault(i => bag.GetSlot(i).ItemId == "bandage");
                        Check(added && gc.Session.Transfer(bag.Id, slot, store.Contents.Id, 1).Ok, "Transferred bandage to fitted storage");
                        yield return Seconds(.6f);
                        yield return Capture(shot + "_fitted");
                    }
                    else if (store != null && firstStore.Key == store.Key)
                        Check(firstStore.Id == store.Id && store.Contents.Count("bandage") == 1, "Reopened the same fitted storage after streaming");
                    gc.Ui.CloseWindow();
                }
                else if (stop.Use == Programme.Terminal || stop.Use == Programme.MarketHall)
                    yield return MeasureFrames(shot, 4f);
            }
            var save = Afterfall.Persistence.SaveSerializer.Serialize(gc.Session.World, "atlas", 1);
            var restored = Afterfall.Persistence.SaveSerializer.Deserialize(save, gc.Session.Content, new List<string>());
            Check(restored.SeededFloors.SetEquals(gc.Session.World.SeededFloors), "Atlas seeded floor keys survived restore");
            if (checkFittings)
                Check(firstStore != null && restored.StoreAt(firstStore.Key)?.Contents.Count("bandage") == 1 &&
                    restored.StoreAt(firstStore.Key).Id == firstStore.Id, "Restored the fitted storage and its contents");
            if (suites || homes) yield break;
            gc.Session.Creative.EnableDeveloperTools();
            var flight = gc.Player.Flight;
            Check(flight.SetActive(true, out string reason), "Flight from air terminal " + reason);
            if (!flight.Active) yield break;
            Vector3 start = gc.Player.transform.position.ToWorld();
            int shifts = gc.OriginShifts;
            flight.SetSpeed(95);
            flight.SetScriptedInput(Vector3.up, false);
            float end = Time.realtimeSinceStartup + P(20);
            while (gc.Player.transform.position.ToWorld().y < start.y + 260 && Time.realtimeSinceStartup < end) yield return null;
            flight.SetScriptedInput(Vector3.zero, false);
            gc.CameraRig.Look(0, 62);
            yield return Seconds(1f);
            yield return Capture("atlas_airfield_above");
            gc.CameraRig.Look(270, 0);
            yield return Seconds(1f);
            flight.SetSpeed(170);
            flight.SetScriptedInput(Vector3.forward, false);
            end = Time.realtimeSinceStartup + P(100);
            while (start.x - gc.Player.transform.position.ToWorld().x < 2700 && Time.realtimeSinceStartup < end) yield return null;
            flight.SetScriptedInput(Vector3.zero, false);
            yield return Seconds(2);
            Vector3 finish = gc.Player.transform.position.ToWorld();
            Check(start.x - finish.x >= 2200 && gc.OriginShifts > shifts,
                $"Westbound flight {start.x-finish.x:0} m, {gc.OriginShifts-shifts} origin shifts, {layout.GeneratedChunkCount} sectors, {layout.DescriptorBytes} estimated bytes, {layout.EvictedChunks} evictions");
            gc.CameraRig.Look(255, 36);
            yield return Capture("atlas_flight_west");
        }

        private IEnumerator WalkPlanPoint(GameController gc, PlacedPlan placed, float x, float z, bool align = false) =>
            WalkToPoint(gc, placed.ToWorld(x, z, 0), align);

        private IEnumerator WalkToPoint(GameController gc, Vec3 target, bool align)
        {
            float deadline = Time.realtimeSinceStartup + P(12f);
            while (Time.realtimeSinceStartup < deadline)
            {
                Vector3 delta = Flat(target.ToUnity()) - Flat(gc.Player.transform.position);
                if (delta.sqrMagnitude < (align ? .025f : .14f)) break;
                gc.CameraRig.Look(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 4f);
                gc.Player.SetScriptedMove(align ? Vector2.up * Mathf.Clamp(delta.magnitude * .7f, .24f, 1) : Vector2.up, false);
                yield return null;
            }
            gc.Player.SetScriptedMove(Vector2.zero, false);
            yield return Seconds(.35f);
        }

        // Use the same colliders as streamed floors. Isolate one building at a time below the map.
        private IEnumerator InspectCoastColliders(WorldLayout layout)
        {
            int total = 0, hits = 0, buildings = 0;
            for (int z = 0; z < layout.ChunksAcross; z++)
                for (int x = 0; x < layout.ChunksAcross; x++)
                {
                    var owner = new ChunkContent(x, z);
                    layout.Chunks.Populate(layout, owner);
                    foreach (var b in owner.Blocks)
                    {
                        var plan = BuildingPlans.PlaceCityBlock(b).Plan;
                        var root = new GameObject("Furniture inspection");
                        root.transform.position = Vector3.down * 450;
                        root.transform.rotation = Quaternion.Euler(0, b.Yaw, 0);
                        PlanBuilder.Colliders(root.transform, plan, -1);
                        Physics.SyncTransforms();
                        var views = root.GetComponentsInChildren<FittingView>();
                        int i = 0;
                        foreach (var d in plan.Decor)
                        {
                            if (!d.TryVolume(out _)) continue;
                            total++;
                            var use = d.UsePoint();
                            var eye = root.transform.TransformPoint(new Vector3(use.X, plan.FloorY(d.Floor) + 1.5f, use.Z));
                            if (i >= views.Length) continue;
                            var view = views[i++];
                            Vector3 ray = view.FocusPoint - eye;
                            if (d.Kind == view.Kind && view.GetComponent<BoxCollider>().Raycast(new Ray(eye, ray), out _, 3.5f)) hits++;
                            else if (total - hits <= 5) Line("Miss " + plan.Id + " " + d.Kind);
                        }
                        root.SetActive(false);
                        Destroy(root);
                        if (++buildings % 10 == 0) yield return null;
                    }
                }
            Check(buildings == 5162 && total == 130539 && hits == total, $"Furniture colliders hit from use points {hits}/{total}, {buildings} buildings");
        }

        private IEnumerator FollowTraffic(GameController gc)
        {
            var s = gc.Session;
            var lines = ((BasinWorld)s.World.Layout.Chunks).Lines;
            Check(gc.Fleet != null && gc.Fleet.Vehicles.Length == 23, "All coastal shuttles present");
            foreach (string mode in new[] { "Rail", "Air", "Bus", "Ferry" })
            {
                int i = 0;
                while (i < lines.Count && (lines[i].From.Mode != mode ||
                    (mode == "Bus" && lines[i].From.Name != "Northbridge" && lines[i].To.Name != "Northbridge"))) i++;
                Check(i < lines.Count, "Found " + mode + " route");
                if (i == lines.Count) continue;
                var line = lines[i];
                RemoveZombies(gc);
                yield return gc.TeleportTo(line.From.Arrival.ToUnity(), line.Key, false, P(60));
                // Skip to daylight departure in this disposable tour only. Motion
                // below is measured over normal simulation frames, with no skips.
                double cycle = line.HalfPeriod * 2;
                double advance = (11 - (s.Now + line.Phase) % cycle + cycle) % cycle;
                s.World.Clock.Advance(advance);
                yield return Seconds(.5f);
                Transform vehicle = gc.Fleet.Body(i);
                Check(vehicle != null && vehicle.gameObject.activeInHierarchy, "Loaded " + line.Key);
                if (vehicle == null) continue;
                var before = vehicle.position.ToWorld();
                var brain = gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
                brain.enabled = false;
                var camera = gc.CameraRig.Camera.transform;
                float until = Time.realtimeSinceStartup + 1.6f;
                while (Time.realtimeSinceStartup < until)
                {
                    Vector3 target = vehicle.position + Vector3.up * 1.6f;
                    camera.position = target + vehicle.right * (mode == "Bus" ? 7 : 13) +
                        vehicle.forward * (mode == "Bus" ? 6 : 11) + Vector3.up * (mode == "Air" ? 1 : 4);
                    camera.LookAt(target);
                    yield return null;
                }
                float moved = Vector3.Distance(before, vehicle.position.ToWorld());
                Check(moved > 1 && (gc.Fleet.Vehicles[i].Position.ToUnity() - vehicle.position).magnitude < .1f,
                    $"{line.Key} moved {moved:F1} m with the simulation clock");
                yield return Capture("moving_" + mode);
                brain.enabled = true;
            }
        }

        private IEnumerator CoastServices(GameController gc)
        {
            var s = gc.Session;
            var stops = ((BasinWorld)s.World.Layout.Chunks).Stops;
            Check(stops.Count == 27, "Coast passenger and cargo stops " + stops.Count);
            foreach (var mode in new[] { "Bus", "Ferry", "Rail", "Air" })
            {
                RemoveZombies(gc);
                var from = stops.First(o => o.Mode == mode);
                var to = mode == "Bus" ? stops.First(o => o.Name == "Northbridge") : stops.Last(o => o.Mode == mode);
                if (Vec3.DistanceXZ(s.Player.Position, from.Position) > 4)
                    yield return gc.TeleportTo(from.Arrival.ToUnity(), from.Key, false, P(60));
                yield return Seconds(2);
                var desk = s.World.StructureAtKey(from.Key);
                var view = desk != null ? gc.Sync.StructureViewOf(desk.Id) : null;
                AimAt(gc, from.Position.ToUnity() + Vector3.up);
                yield return Seconds(.5f);
                yield return Capture("coast_" + mode);
                view?.Interact(gc);
                Check(gc.Ui.CurrentWindow is UI.TransitWindow, "Dispatch view " + from.Key);
                yield return Seconds(.35f);
                if (mode == "Bus") yield return Capture("coast_timetable");
                gc.Ui.CloseWindow();
                if (desk?.Storage == null) continue;
                bool sent = desk.Storage.TryAdd("bandage", 1) && s.Dispatch(from, to).Ok;
                Check(sent, "Consigned bandage " + from.Key);
                if (mode == "Bus")
                {
                    var warnings = new List<string>();
                    string saved = Afterfall.Persistence.SaveSerializer.Serialize(s.World, "coast", 1);
                    var restored = Afterfall.Persistence.SaveSerializer.Deserialize(saved, s.Content, warnings);
                    Check(warnings.Count == 0 && restored.Settings.IsCoast() && restored.Layout.Size == 10240 &&
                        restored.Freight.Count == 1 && restored.Freight[0].Contents.Count("bandage") == 1,
                        "Coast save preserves freight in transit");
                }
                double before = s.Now;
                yield return gc.Travel(from, to);
                yield return Seconds(3);
                var berth = s.World.StructureAtKey(to.Key);
                Check(s.Now > before && Vec3.DistanceXZ(s.Player.Position, to.Position) < 6 && gc.IsWorldReadyAt(gc.Player.transform.position),
                    $"Passenger reached {to.Key} in {(s.Now - before) * 60 / s.World.Clock.SecondsPerGameHour:F1} game minutes");
                Check(berth?.Storage.Count("bandage") == 1 && s.World.Freight.Count == 0, "Cargo collected at " + to.Key);
                yield return Capture("coast_arrival_" + mode);
            }
            Line($"Coast upload peak {gc.TerrainTiles.MaxUploadMs:F2} ms, {gc.TerrainTiles.AppliedTiles} activations");
        }

        private IEnumerator VisitHome(GameController gc, PlacedPlan placed, PlanFixture front, string shot)
        {
            var plan = placed.Plan;
            bool flat = plan.Use == Programme.Flats;
            var door = plan.Fixtures.FirstOrDefault(f => f.Floor == 0 && !f.Locked && f.DefId == "door_interior" &&
                f.Key.Contains("door:") && (flat || plan.RoomAt(0, f.X + 1.15f, f.Z)?.Function == "kitchen-diner"));
            if (door == null) { Check(false, "No unlocked dwelling in " + plan.Name); yield break; }
            yield return WalkPlanPoint(gc, placed, front.X, flat ? 0 : door.Z, true);
            if (flat) yield return WalkPlanPoint(gc, placed, door.X, 0, true);
            placed.ToPlan(gc.Player.transform.position.ToSim(), out float px, out float pz, out _);
            Line($"At {px:F2},{pz:F2} approaching {door.Key} at {door.X:F2},{door.Z:F2}");
            var entry = gc.Session.World.Structures.Values.FirstOrDefault(o => o.SeedKey == door.Key);
            if (entry != null && !entry.DoorOpen) gc.Session.ToggleDoor(entry.Id);
            if (entry == null || !entry.DoorOpen) { Check(false, "Could not open " + door.Key); yield break; }
            yield return Seconds(.7f);
            yield return WalkPlanPoint(gc, placed, flat ? door.X : door.X + 1.15f,
                flat ? door.Z + Mathf.Sign(door.Z) * 1.4f : door.Z, true);
            placed.ToPlan(gc.Player.transform.position.ToSim(), out float x, out float z, out _);
            var room = plan.RoomAt(0, x, z);
            bool mapped = UnityEngine.AI.NavMesh.SamplePosition(gc.Player.transform.position, out _, 1.2f, UnityEngine.AI.NavMesh.AllAreas);
            bool kitchen = flat ? room?.Function == "living kitchen" || room?.Function == "studio" : room?.Function == "kitchen-diner";
            Check(kitchen && mapped, $"Home {plan.Id} entered {room?.Name} at {x:F2},{z:F2}, on NavMesh {mapped}");
            gc.CameraRig.Look(placed.Yaw + (flat ? door.Z > 0 ? 16 : 164 : 109), 14);
            yield return Seconds(.7f);
            yield return Capture(shot + "_kitchen");
        }

        private IEnumerator VisitSuite(GameController gc, PlacedPlan placed, string shot)
        {
            BuildingPlan plan = placed.Plan;
            int index = plan.Use == Programme.Hospital ? 4 : plan.Use == Programme.Terminal ? 2 :
                plan.Use == Programme.School || plan.Use == Programme.Library ? 1 :
                plan.Use == Programme.FireStation || plan.Use == Programme.TownHall ? 2 :
                plan.Use == Programme.PoliceStation ? 2 : 0;
            string prefix = $"{plan.Id}:f0:suite{index}:";
            PlanFixture door = plan.Fixtures.FirstOrDefault(f => f.Key == prefix + "door");
            if (door == null) { Check(false, "No suite door in " + plan.Name); yield break; }
            yield return WalkPlanPoint(gc, placed, door.X, 0);
            var session = gc.Session;
            var entry = session.World.Structures.Values.FirstOrDefault(o => o.SeedKey == door.Key);
            if (entry != null && !entry.DoorOpen) session.ToggleDoor(entry.Id);
            if (entry == null || !entry.DoorOpen) { Check(false, "Could not open " + door.Key); yield break; }
            yield return Seconds(.7f);
            float inside = door.Z + Mathf.Sign(door.Z) * 2.2f;
            yield return WalkPlanPoint(gc, placed, door.X, inside);
            placed.ToPlan(gc.Player.transform.position.ToSim(), out float x, out float z, out _);
            var expected = plan.RoomAt(0, door.X, inside);
            var current = plan.RoomAt(0, x, z);
            bool mapped = UnityEngine.AI.NavMesh.SamplePosition(gc.Player.transform.position, out _, 1.4f, UnityEngine.AI.NavMesh.AllAreas);
            Check(expected != null && current == expected && mapped, $"Suite {plan.Name} expected {expected?.Name}, entered {current?.Name}, on NavMesh {mapped}");
            gc.CameraRig.Look(placed.Yaw + (door.Z > 0 ? -15f : 165f), 12f);
            yield return Seconds(.6f);
            yield return Capture(shot + "_suite");
            if (current != expected) yield break;
            if (plan.Use == Programme.Terminal)
            {
                var crate = session.World.Structures.Values.FirstOrDefault(o => o.SeedKey == prefix + "goods");
                if (crate?.Storage == null) { Check(false, "No baggage crate"); yield break; }
                var area = plan.Fixtures.Single(f => f.Key == crate.SeedKey);
                yield return WalkPlanPoint(gc, placed, area.X + 1.5f, area.Z);
                if (!crate.Storage.IsEmpty) session.TakeAll(crate.Storage.Id);
                Vec3 beforeSlide = crate.Position;
                var move = Afterfall.Presentation.UI.ContainerWindow.Slide(gc, crate.Storage.Id, -1);
                var view = gc.Sync.StructureViewOf(crate.Id);
                bool aligned = view != null && Vector3.Distance(view.transform.position, crate.Position.ToUnity()) < .02f;
                Check(move.Ok && aligned && Vec3.DistanceXZ(beforeSlide, crate.Position) > .6f,
                    $"Baggage crate empty {crate.Storage.IsEmpty}, colliders aligned {aligned}, {move.Message}");
                gc.CameraRig.Look(placed.Yaw - 90, 30);
                yield return Seconds(.7f);
                yield return Capture(shot + "_baggage");
                yield break;
            }
            if (plan.Use != Programme.MarketHall) yield break;

            var shelves = session.World.Structures.Values.Where(o => o.SeedKey.StartsWith(prefix, System.StringComparison.Ordinal)
                && o.Storage != null && !o.Storage.IsEmpty).OrderBy(o => o.SeedKey, System.StringComparer.Ordinal);
            var shelf = shelves.FirstOrDefault();
            if (shelf == null) { Line("No stocked fixture on this visit"); yield break; }
            var fixture = plan.Fixtures.First(f => f.Key == shelf.SeedKey);
            float approach = fixture.X + Mathf.Sign(door.X - fixture.X) * 1.3f;
            yield return WalkPlanPoint(gc, placed, door.X, fixture.Z);
            yield return WalkPlanPoint(gc, placed, approach, fixture.Z);
            var storage = shelf.Storage;
            int slot = Enumerable.Range(0, storage.SlotCount).First(i => !storage.GetSlot(i).IsEmpty);
            string item = storage.GetSlot(slot).ItemId;
            int before = storage.Count(item);
            var result = session.Transfer(storage.Id, slot, session.Player.Inventory.Id, 1);
            Check(result.Ok && storage.Count(item) == before - 1, $"Collected {item} at {shelf.SeedKey} ({result.Message})");
        }

        private bool AtEntrance(GameController gc, bool arrived, Vec3 street, string id)
        {
            // SafeGround may move the player by up to 40 m. Reproject after any origin shift.
            Vector3 here = gc.Player.transform.position;
            if (arrived && gc.IsWorldReadyAt(here) && Flat(here - street.ToUnity()).sqrMagnitude <= 41f * 41f)
                return true;
            Check(false, $"Could not reach {id} at {street.X},{street.Z} from {Fmt(here.ToWorld())}");
            return false;
        }

        private IEnumerator ExtremeVisits(GameController gc, string largest, string densest)
        {
            var world = gc.Session.World;
            var layout = world.Layout;
            int stop = 0;
            const string arcade = "cb|city_midrise|37060_32532.8|28.8|18.9|21.6|16|3";
            const string terminal = "cb|city_midrise|31488_20179.8|28.8|11.7|21.6|134|3";
            foreach (var id in new[] { largest, terminal, densest, arcade, largest, terminal, densest, arcade })
            {
                var lookup = gc.PrepareScenery(() => BuildingPlans.LocateCityBlock(layout, id));
                while (!lookup.IsCompleted) yield return null;
                var placed = lookup.Result;
                if (placed == null) { Check(false, "Missing placement " + id); continue; }
                var plan = placed.Plan;
                var door = plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
                Vec3 street = placed.ToWorld(door.X, door.Z + 3, 0);
                string shot = $"stress_{++stop:00}";
                bool arrived = false;
                yield return gc.TeleportTo(layout.Ground(street.X, street.Z).ToUnity(), plan.Name, false, P(60f), () => arrived = true);
                if (!AtEntrance(gc, arrived, street, plan.Id)) continue;
                float deadline = Time.realtimeSinceStartup + P(120);
                while (Time.realtimeSinceStartup < deadline && (gc.Teleporting || gc.NavBaking ||
                    !world.Structures.Values.Any(o => o.SeedKey == door.Key))) yield return null;
                gc.CameraRig.Look(placed.Yaw + 164f, -18f);
                yield return Seconds(1f);
                yield return Capture(shot + "_street");
                var entry = world.Structures.Values.FirstOrDefault(o => o.SeedKey == door.Key);
                if (entry == null) { Check(false, "Unloaded " + plan.Id); continue; }
                if (!entry.DoorOpen) gc.Session.ToggleDoor(entry.Id);
                yield return Seconds(.8f);
                yield return WalkPlanPoint(gc, placed, door.X, door.Z - 2);
                var actual = gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * .2f, out int at);
                bool mapped = UnityEngine.AI.NavMesh.SamplePosition(gc.Player.transform.position, out _, 1.4f, UnityEngine.AI.NavMesh.AllAreas);
                Check(actual?.Plan.Id == plan.Id && at == 0 && mapped && entry.DoorOpen,
                    $"Stress {shot} {plan.Id} {plan.Rooms.Count} rooms, floor {at}, mapped {mapped}, {layout.GeneratedChunkCount} live, {layout.DescriptorBytes} estimated bytes, {layout.EvictedChunks} evictions");
                int collections = System.GC.CollectionCount(0);
                yield return MeasureFrames(shot, 4f);
                Line($"Streaming {shot} {gc.TerrainTiles.LoadedTiles} tiles resident, {gc.TerrainTiles.PaintingTiles} painting, " +
                    $"{System.GC.CollectionCount(0) - collections} managed collections in sample, floor peak {gc.CityBuildings.SlowestFloorMs:F2} ms");
                Line($"Floor breakdown {shot}: {gc.CityBuildings.SlowestFloor}");
                Line($"Terrain {shot} {gc.TerrainTiles.AppliedTiles} activated, peak stage {gc.TerrainTiles.MaxUploadMs:F2} ms, longest navigation start {gc.SlowestNavStartMs:F2} ms, costliest step {gc.TerrainTiles.SlowestStage}");
            }
        }

        /// <summary>Two occupied dwellings in one Cedar Rise parcel, with separate doors and stairs.</summary>
        private IEnumerator CedarRiseHomes(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            PropPlacement pair = null;
            for (int z = 43; z <= 44 && pair == null; z++)
                for (int x = 53; x <= 54 && pair == null; x++)
                    pair = layout.EnsureChunk(x, z).Blocks.FirstOrDefault(b => b.Kind == "city_semi" && BuildingPlans.ShapeOf(b).Width >= 14.4f);
            Check(pair != null, "Cedar Rise generated a two-dwelling suburban parcel");
            if (pair == null) yield break;

            var home = BuildingPlans.PlaceCityBlock(pair);
            var doors = home.Plan.Fixtures.Where(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal)).ToList();
            Check(doors.Count == 2 && home.Plan.Stairs.Count == 2, $"{home.Plan.Name} has two street doors and two private stairs");
            if (doors.Count != 2) yield break;
            Vec3 street = home.ToWorld(doors[0].X, doors[0].Z + 2.8f, 0);
            gc.TeleportTo(layout.Ground(street.X, street.Z).ToUnity(), home.Plan.Name, false);
            yield return null;
            float deadline = Time.realtimeSinceStartup + P(80f);
            while ((gc.Teleporting || !doors.All(d => gc.Session.World.Structures.Values.Any(st => st.SeedKey == d.Key))) &&
                Time.realtimeSinceStartup < deadline) yield return null;
            foreach (var d in doors)
            {
                Vec3 outside = home.ToWorld(d.X, d.Z + 1.8f, 0);
                deadline = Time.realtimeSinceStartup + P(12f);
                while (Time.realtimeSinceStartup < deadline)
                {
                    Vector3 delta = Flat(outside.ToUnity()) - Flat(gc.Player.transform.position);
                    if (delta.sqrMagnitude < 0.64f) break;
                    gc.CameraRig.Look(Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg, 5f);
                    gc.Player.SetScriptedMove(Vector2.up, false);
                    yield return null;
                }
                gc.Player.SetScriptedMove(Vector2.zero, false);
                yield return null;
                var door = gc.Session.World.Structures.Values.FirstOrDefault(st => st.SeedKey == d.Key);
                var result = door == null ? OpResult.Fail("missing", "Street door missing") : gc.Session.ToggleDoor(door.Id);
                Check(result.Ok && door.DoorOpen, $"Opened the independent front door at {d.X:0.0} m ({result.Message})");
            }
            foreach (var stair in home.Plan.Stairs)
            {
                float x = (stair.X0 + stair.X1) * 0.5f;
                float direction = Mathf.Sign(stair.ZEnd - stair.ZStart);
                Vec3 foot = home.ToWorld(x, stair.ZStart - direction * 0.45f, 0);
                Vec3 landing = home.ToWorld(x, stair.ZEnd + direction * 0.45f, 1);
                gc.Player.Teleport(foot.ToUnity() + Vector3.up * 0.1f);
                yield return null;
                var path = new UnityEngine.AI.NavMeshPath();
                const int areas = UnityEngine.AI.NavMesh.AllAreas;
                bool connected = false;
                deadline = Time.realtimeSinceStartup + P(20f);
                do
                {
                    connected = UnityEngine.AI.NavMesh.SamplePosition(foot.ToUnity(), out var start, 1.2f, areas) &&
                        UnityEngine.AI.NavMesh.SamplePosition(landing.ToUnity(), out var end, 1.2f, areas) &&
                        end.position.y - start.position.y > 2.5f &&
                        UnityEngine.AI.NavMesh.CalculatePath(start.position, end.position, areas, path) &&
                        path.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
                    if (!connected) yield return null;
                } while (!connected && Time.realtimeSinceStartup < deadline);
                Check(connected, $"Cedar Rise stair at {x:0.0} m connects both occupied floors on the NavMesh");
            }
            Vec3 viewpoint = home.ToWorld(-4f, home.Plan.Depth * 0.5f + 14f, 0);
            gc.TeleportTo(layout.Ground(viewpoint.X, viewpoint.Z).ToUnity(), home.Plan.Name, false);
            yield return null;
            deadline = Time.realtimeSinceStartup + P(45f);
            while (gc.Teleporting && Time.realtimeSinceStartup < deadline) yield return null;
            gc.CameraRig.Look(home.Yaw + 180f, -7f);
            yield return Seconds(1f);
            AimAt(gc, home.ToWorld(0f, home.Plan.Depth * 0.5f, 1).ToUnity());
            yield return Seconds(2f);
            yield return Capture("99u_cedar_rise_pair");
        }

        /// <summary>
        /// Follows the first section of the Millbrook highway with the production vehicle and terrain streamer.
        /// </summary>
        private IEnumerator BasinHighwayDrive(GameController gc)
        {
            GameSession session = gc.Session;
            WorldLayout layout = session.World.Layout;
            // The arterial leaving Greater Millbrook. Sample the road the terrain generator graded.
            RoadPath road = layout.Roads.Take(layout.FixedRoadCount)
                .FirstOrDefault(r => r.Paved && !r.Rail && r.Width == 14f && r.Points.Count > 1 &&
                    Vec3.DistanceXZ(r.Points[0], new Vec3(2047f, 0f, 572f)) < 2f);
            Check(road != null, "Located the Millbrook to Kesselmouth highway");
            if (road == null) yield break;
            float distance = 0f;
            var path = new List<Vector3>();
            for (int i = 1; i < road.Points.Count && distance < 1550f; i++)
            {
                distance += Vec3.DistanceXZ(road.Points[i - 1], road.Points[i]);
                if (distance > 120f) path.Add(road.Points[i].ToUnity().ToWorld());
            }
            if (path.Count < 2) { Check(false, "Highway has enough graded points for the drive"); yield break; }
            yield return DriveSectors(gc, path, "Millbrook highway", 68f);
        }

        private IEnumerator CoastDrive(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            var network = RoadNetwork.Build(layout.Roads.Take(layout.FixedRoadCount).Where(r => r.Width >= 7).ToArray());
            var route = network.Route(layout.Ground(2874.07f, 3438.8f), layout.Ground(4681.9f, 3300.5f));
            Check(route != null && !route.Direct && route.Points.Count > 2, "Routed along the south coast via Strandhall");
            if (route == null || route.Direct) yield break;
            var path = new List<Vector3>();
            foreach (var point in route.Points)
            {
                var v = point.ToUnity().ToWorld();
                if (path.Count == 0 || Vector3.Distance(path.Last(), v) > 8) path.Add(v);
            }
            // The navigator returns road centres. Drive on the right, with a
            // narrower lane beside the two parallel bays leaving Strandhall.
            var lane = new List<Vector3>();
            float travelled = 0;
            for (int i = 1; i < path.Count; i++)
            {
                Vector3 section = path[i] - path[i - 1];
                float length = Flat(section).magnitude;
                Vector3 right = Vector3.Cross(Vector3.up, section).normalized;
                int count = Mathf.CeilToInt(length / 5);
                for (int j = 0; j < count; j++)
                {
                    float t = (float)j / count;
                    float offset = Mathf.Lerp(1.15f, 2.45f, Mathf.InverseLerp(205, 230, travelled + length * t));
                    lane.Add(path[i - 1] + t * section + right * offset);
                }
                travelled += length;
                if (i == path.Count - 1) lane.Add(path[i] + right * 2.45f);
            }
            yield return DriveSectors(gc, lane, "South coast road", 44f, true);
        }

        private IEnumerator DriveSectors(GameController gc, List<Vector3> path, string roadName, float speed, bool inTraffic = false)
        {
            var session = gc.Session;
            var layout = session.World.Layout;
            Vector3 from = path[0], forward = (path[1] - from).normalized;
            Vec3 ground = layout.Ground(from.x, from.z);
            gc.TeleportTo(ground.ToUnity(), roadName, false);
            yield return null;
            float deadline = Time.realtimeSinceStartup + P(90f);
            while ((gc.Teleporting || !gc.TerrainTiles.IsReadyAt(ground.ToUnity())) && Time.realtimeSinceStartup < deadline) yield return null;
            var def = session.Content.Vehicle("sedan");
            var car = VehicleService.Create(session.World, session.Content, def, ground, Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
            car.Fuel = def.FuelCapacity;
            car.KeyInIgnition = true;
            session.World.AddVehicle(car);
            VehicleView view = null;
            deadline = Time.realtimeSinceStartup + P(10f);
            while ((view = gc.Sync.VehicleViewOf(car.Id)) == null && Time.realtimeSinceStartup < deadline) yield return null;
            Check(view != null, "A test sedan streamed onto the highway");
            if (view == null) yield break;
            StandAndLook(gc, Ground(gc, view.transform.position - view.transform.right * 2.5f), view.transform.position + Vector3.up);
            yield return Seconds(1f);
            gc.EnterVehicle(view);
            yield return UntilSeated(gc);
            OpResult ignition = session.Vehicles.ToggleEngine();
            Check(ignition.Ok && gc.Player.Vehicle == view, $"Entered the highway sedan and started its engine ({ignition.Message})");
            if (!ignition.Ok || gc.Player.Vehicle != view) yield break;
            yield return DriveRoute(gc, view, path.ToArray(), speed, P(inTraffic ? 270f : 160f), "90h_highway_drive", true, inTraffic);
            Vector3 end = view.transform.position.ToWorld();
            float travelled = Vector3.Distance(Flat(from), Flat(end));
            float remaining = Vector3.Distance(Flat(end), Flat(path[path.Count - 1]));
            float groundGap = end.y - layout.HeightAt(end.x, end.z);
            Check(travelled > 1200f && remaining < 22f && groundGap > -2f && groundGap < 4f && car.Fuel < def.FuelCapacity,
                $"Drove {travelled:0} m across highway sectors to within {remaining:0} m of the endpoint, chassis {groundGap:0.00} m above terrain, {car.Fuel:0.0} L remaining, body {car.Body:0}%");
            Vector3 laneAhead = (path[path.Count - 1] - path[path.Count - 2]).normalized;
            Check(gc.TerrainTiles.IsReadyAt(end.FromWorld() + laneAhead * 100f),
                "The detailed road tile is resident 100 m beyond the stopped sedan");
            yield return Capture("90j_highway_arrival");
        }

        private IEnumerator RoadRoute(GameController gc, WorldLayout l)
        {
            Vec3 me = gc.Player.transform.position.ToSim();
            PoiInfo town = l.Pois.Where(p => p.Kind == "town" || p.Kind == "village")
                .Where(p => Vec3.DistanceXZ(p.Center, me) > 8000f && Vec3.DistanceXZ(p.Center, me) < 30000f)
                .OrderBy(p => Vec3.DistanceXZ(p.Center, me)).FirstOrDefault();
            if (town == null)
            {
                Line("FAIL: no town 8–30 km from the survivor for a road route");
                yield break;
            }
            float started = Time.realtimeSinceStartup;
            Check(gc.Session.SetWaypoint(town.Center, town.Name).Ok, $"Waypoint set at {town.Name}, {Vec3.DistanceXZ(town.Center, me) / 1000f:0.0} km away");
            float wait = Time.realtimeSinceStartup + P(30f);
            while (gc.Session.Routes.Route == null && Time.realtimeSinceStartup < wait) yield return null;
            Afterfall.Domain.World.RoadRoute route = gc.Session.Routes.Route;
            float straight = Vec3.DistanceXZ(town.Center, me);
            Check(route != null && !route.Direct && route.Length >= straight && route.Length < straight * 2.2f && route.OffRoad < 3000f,
                route == null ? "FAIL: no route was planned" :
                $"The way to {town.Name} by road was planned in {Time.realtimeSinceStartup - started:0.0} s on a network of {gc.Session.Routes.Network.NodeCount} junctions and bends: {route.Length / 1000f:0.0} km (straight {straight / 1000f:0.0} km), {route.OffRoad:0} m off the road, {route.Turns.Count} turns; the HUD says \"{gc.Session.Routes.Guidance()}\"");
            if (route == null) yield break;

            gc.Ui.ToggleWorldMap();
            yield return Seconds(0.5f);
            if (gc.Ui.CurrentWindow is Afterfall.Presentation.UI.WorldMapWindow map)
            {
                gc.Maps.RevealAll = true;
                map.Focus((me.X + town.Center.X) * 0.5f, (me.Z + town.Center.Z) * 0.5f, straight / 500f);
                yield return Seconds(1f);
                Check(map.RoutePoints > 10, $"The world map draws the way ({map.RoutePoints} points)");
                yield return Capture("99r0_route_on_the_map");
                gc.Maps.RevealAll = false;
                gc.Ui.CloseWindow();
            }
            yield return Seconds(1f);
            yield return Capture("99r1_route_on_the_minimap");
            Check(gc.Session.ClearWaypoint().Ok, "Waypoint cleared");
            yield return null;
            yield return null;
            Check(gc.Session.Routes.Route == null, "With no waypoint the route is gone");
        }

        /// <summary>
        /// The city's real buildings: walk up to a tower in the Old Quarter, go in through its door, take
        /// the lift to a middle floor and to the top, and look round; then a house in the terraces.
        /// </summary>
        private IEnumerator CityTowers(GameController gc, WorldLayout l)
        {
            var blocks = new System.Collections.Generic.List<PropPlacement>();
            foreach ((int x, int z) in new[] { (78, 59), (77, 59), (78, 58) })
            {
                ChunkContent c = l.EnsureChunk(x, z);
                if (c != null) blocks.AddRange(c.Blocks);
            }
            PropPlacement towerBlock = blocks.Where(b => b.Kind == "city_tower").OrderByDescending(b => b.Size.Y).FirstOrDefault();
            if (towerBlock == null)
            {
                Line("FAIL: no tower in the Old Quarter");
                yield break;
            }
            PlacedPlan tower = BuildingPlans.PlaceCityBlock(towerBlock);
            BuildingPlan plan = tower.Plan;
            PlanFixture door = plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
            // Outside the front door, then through it.
            Vec3 outside = tower.ToWorld(door.X, door.Z + 3f, 0);
            gc.TeleportTo(new Vec3(outside.X, l.HeightAt(outside.X, outside.Z), outside.Z).ToUnity(), plan.Name, false);
            yield return null;
            float wait = Time.realtimeSinceStartup + P(60f);
            while (gc.Teleporting && Time.realtimeSinceStartup < wait) yield return null;
            wait = Time.realtimeSinceStartup + P(20f);
            while ((gc.CityBuildings.BuildingAt(tower.ToWorld(0f, 0f, 0).ToUnity() + Vector3.up * 0.3f, out _) == null || gc.CityBuildings.BuiltFloors < 1 || gc.NavBaking) && Time.realtimeSinceStartup < wait) yield return null;
            yield return Seconds(2f);
            gc.CameraRig.Look(tower.Yaw + 180f, 8f);
            yield return Seconds(1f);
            yield return Capture("99t0_city_tower_street");
            Check(gc.CityBuildings.Count >= 1 && gc.CityBuildings.BuiltFloors >= 1,
                $"{plan.Name}: {plan.Floors} floors, built for real near the survivor ({gc.CityBuildings.Count} buildings standing, {gc.CityBuildings.BuiltFloors} floors built)");

            // Open the door and walk in.
            Afterfall.Domain.Construction.Structure frontDoor = gc.Session.World.Structures.Values.FirstOrDefault(st => st.SeedKey == door.Key);
            Check(frontDoor != null && gc.Session.ToggleDoor(frontDoor.Id).Ok && frontDoor.DoorOpen, $"Opened the front door of {plan.Name}");
            yield return Seconds(1f);
            Vec3 hall = tower.ToWorld(door.X, door.Z - 2.5f, 0);
            gc.Player.SetScriptedMove(Vector2.up, false);
            gc.CameraRig.Look(tower.Yaw + 180f, 5f);
            float walk = Time.realtimeSinceStartup + P(8f);
            while (Time.realtimeSinceStartup < walk && Vector2.Distance(new Vector2(gc.Player.transform.position.ToWorld().x, gc.Player.transform.position.ToWorld().z), new Vector2(hall.X, hall.Z)) > 1.2f)
            {
                Vector3 to = new Vector3(hall.X, 0f, hall.Z).FromWorld() - gc.Player.transform.position;
                gc.CameraRig.Look(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, 5f);
                yield return null;
            }
            gc.Player.SetScriptedMove(Vector2.zero, false);
            yield return Seconds(1.5f);
            PlacedPlan inBuilding = gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * 0.2f, out int floorNow);
            PlanRoom room = l.RoomAt(gc.Player.transform.position.ToSim() + new Vec3(0, 0.2f, 0), out _);
            bool onMesh = UnityEngine.AI.NavMesh.SamplePosition(gc.Player.transform.position, out UnityEngine.AI.NavMeshHit _, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
            Check(inBuilding != null && inBuilding.Plan.Id == plan.Id && floorNow == 0 && room != null,
                $"Walked in through the front door of {plan.Name}: on floor {floorNow}, in the {(room != null ? room.Name : "open")}; on the NavMesh {onMesh}");
            yield return Capture("99t1_city_tower_entrance");

            // The lift: a middle floor, then the top.
            int[] floors = { plan.Floors / 2, plan.Floors - 1 };
            int shot = 2;
            foreach (int target in floors)
            {
                gc.CityBuildings.TakeLift(plan.Id, target);
                wait = Time.realtimeSinceStartup + P(20f);
                int at = -1;
                while (Time.realtimeSinceStartup < wait)
                {
                    if (gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * 0.2f, out at) != null && at == target) break;
                    yield return null;
                }
                yield return Seconds(2.5f);
                Vector3 pos = gc.Player.transform.position;
                gc.CityBuildings.BuildingAt(pos + Vector3.up * 0.2f, out at);
                string prefix = plan.Id + ":f" + target + ":";
                int things = gc.Session.World.Structures.Values.Count(st => st.SeedKey.StartsWith(prefix, System.StringComparison.Ordinal));
                int planned = plan.Fixtures.Count(f => f.Floor == target);
                bool standing = gc.Player.IsGrounded;
                // From the lift, a path along the floor to its corridor (or its first room).
                PlanRoom hallway = plan.Rooms.Where(x => x.Floor == target && x.Name.Contains("corridor")).FirstOrDefault()
                    ?? plan.Rooms.Where(x => x.Floor == target && !x.Name.Contains("stair hall")).FirstOrDefault();
                string path = "no room";
                if (hallway != null)
                {
                    Vec3 hw = tower.ToWorld((hallway.X0 + hallway.X1) * 0.5f, (hallway.Z0 + hallway.Z1) * 0.5f, target);
                    var navPath = new UnityEngine.AI.NavMeshPath();
                    const int areas = UnityEngine.AI.NavMesh.AllAreas;
                    float navStart = Time.realtimeSinceStartup;
                    do
                    {
                        bool landing = UnityEngine.AI.NavMesh.SamplePosition(gc.Player.transform.position, out var liftHit, 1.5f, areas);
                        bool corridor = UnityEngine.AI.NavMesh.SamplePosition(hw.ToUnity(), out var endHit, 1.5f, areas);
                        standing |= landing;
                        if (landing && corridor && UnityEngine.AI.NavMesh.CalculatePath(liftHit.position, endHit.position, areas, navPath) &&
                            navPath.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)
                        {
                            path = $"PathComplete to the {hallway.Name.Substring(hallway.Name.IndexOf('·') + 1).Trim()} after {Time.realtimeSinceStartup - navStart:0.0} s";
                            break;
                        }
                        path = $"No complete path (lift mapped {landing}, corridor mapped {corridor})";
                        yield return Seconds(0.2f);
                    } while (Time.realtimeSinceStartup - navStart < P(12f));
                }
                Check(at == target && things == planned && things > 0 && standing && path.StartsWith("PathComplete", System.StringComparison.Ordinal),
                    $"Took the lift to floor {target} of {plan.Floors - 1}: on floor {at} ({pos.ToSim().Y - tower.Origin.Y:0.0} m up), standing there {standing}, {things} of {planned} doors and furnishings in the world, path {path}; the floor holds {string.Join(", ", plan.Rooms.Where(x => x.Floor == target).Select(x => x.Name.Substring(x.Name.IndexOf('·') + 1).Trim()).Distinct().Take(5))}");
                // Into the biggest room of the floor to look round.
                PlanRoom big = plan.Rooms.Where(x => x.Floor == target && !x.Name.Contains("stair hall") && !x.Name.Contains("corridor"))
                    .OrderByDescending(x => System.Math.Abs((x.X1 - x.X0) * (x.Z1 - x.Z0))).FirstOrDefault();
                if (big != null)
                {
                    float bx = big.X0 + (big.X1 - big.X0) * 0.3f, bz = big.Z0 + (big.Z1 - big.Z0) * 0.3f;
                    Vec3 bw = tower.ToWorld(bx, bz, target);
                    gc.Player.Teleport(new Vector3(bw.X, bw.Y + 0.05f, bw.Z).FromWorld());
                    yield return Seconds(1f);
                    gc.CameraRig.Look(OpenestView(gc), 14f);
                    yield return Seconds(1.5f);
                }
                yield return Capture($"99t{shot++}_city_tower_floor_{target}");
            }
            gc.CityBuildings.ResetTimings();
            gc.SlowestNavStartMs = 0f;
            // Down to the middle again and measure while the floors there are built.
            gc.CityBuildings.TakeLift(plan.Id, plan.Floors / 3);
            yield return MeasureFrames("inside a tower (lift down and its floors built)", 3f);
            Line($"  slowest floor build: {gc.CityBuildings.SlowestFloor}; slowest NavMesh rebake start {gc.SlowestNavStartMs:0.0} ms");
            yield return MeasureFrames("inside a tower (settled)", 3f);

            // A house in the terraces west of the centre.
            PropPlacement house = null;
            for (int z = 50; z <= 70 && house == null; z++)
                for (int x = 50; x <= 80 && house == null; x++)
                    house = l.GetChunk(x, z)?.Blocks.FirstOrDefault(b => b.Kind == "city_terrace" || b.Kind == "city_semi");
            Check(house != null, "Found a terrace or a semi among the city's chunks");
            if (house != null)
            {
                PlacedPlan home = BuildingPlans.PlaceCityBlock(house);
                var entrance = home.Plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
                Vec3 outsideHome = home.ToWorld(entrance.X, entrance.Z + 3f, 0);
                gc.TeleportTo(l.Ground(outsideHome.X, outsideHome.Z).ToUnity(), home.Plan.Name, false);
                yield return null;
                wait = Time.realtimeSinceStartup + P(90f);
                while (Time.realtimeSinceStartup < wait && (gc.Teleporting || gc.NavBaking ||
                    !gc.Session.World.Structures.Values.Any(o => o.SeedKey == entrance.Key))) yield return null;
                var streetDoor = gc.Session.World.Structures.Values.FirstOrDefault(o => o.SeedKey == entrance.Key);
                if (streetDoor != null && !streetDoor.DoorOpen) gc.Session.ToggleDoor(streetDoor.Id);
                yield return Seconds(1f);
                yield return WalkPlanPoint(gc, home, entrance.X, entrance.Z - 1.8f);
                PlacedPlan inHome = gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * 0.2f, out int hf);
                Check(streetDoor != null && streetDoor.DoorOpen && inHome?.Plan.Id == home.Plan.Id && hf == 0,
                    $"Walked through the street door at {home.Plan.Name}, {home.Plan.Id}, floor {hf}");
                // This next photograph stages the camera in the living area, separately from the walk.
                PlanRoom living = home.Plan.Rooms.Where(x => x.Floor == 0 && !x.Name.Contains("hall")).OrderByDescending(x => System.Math.Abs((x.X1 - x.X0) * (x.Z1 - x.Z0))).FirstOrDefault();
                if (living != null)
                {
                    Vec3 lw = home.ToWorld(living.X0 + (living.X1 - living.X0) * 0.25f, (living.Z0 + living.Z1) * 0.5f, 0);
                    gc.Player.Teleport(new Vector3(lw.X, lw.Y + 0.05f, lw.Z).FromWorld());
                    yield return Seconds(1f);
                    gc.CameraRig.Look(OpenestView(gc), 14f);
                }
                yield return Seconds(1.5f);
                var staged = gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * .2f, out int stagedFloor);
                Check(staged?.Plan.Id == home.Plan.Id && stagedFloor == 0,
                    $"Inside {home.Plan.Name} ({home.Plan.Floors} floors: {string.Join(", ", home.Plan.Rooms.Select(x => x.Name.Substring(x.Name.IndexOf('·') + 1).Trim()).Distinct().Take(6))})");
                yield return Capture("99t9_city_house");
                Vec3 street = home.ToWorld(0, home.Plan.Depth * 0.5f + 8f, 0);
                gc.TeleportTo(l.Ground(street.X, street.Z).ToUnity(), "Residential frontage", false);
                yield return null;
                wait = Time.realtimeSinceStartup + P(45f);
                while (gc.Teleporting && Time.realtimeSinceStartup < wait) yield return null;
                gc.CameraRig.Look(home.Yaw + 180f, -16f);
                yield return Seconds(1.5f);
                yield return Capture("99ta_residential_frontage");
            }
            var semi = l.GeneratedChunks.SelectMany(c => c.Blocks)
                .Where(b => b.Kind == "city_semi" && (b.Variant & 3) == 3)
                .OrderBy(b => b.Position.X).ThenBy(b => b.Position.Z).FirstOrDefault();
            if (semi != null)
            {
                var reference = BuildingPlans.PlaceCityBlock(semi);
                Vec3 street = reference.ToWorld(-8f, reference.Plan.Depth * 0.5f + 18f, 0);
                gc.TeleportTo(l.Ground(street.X, street.Z).ToUnity(), reference.Plan.Name, false);
                yield return null;
                wait = Time.realtimeSinceStartup + P(45f);
                while (gc.Teleporting && Time.realtimeSinceStartup < wait) yield return null;
                Vector3 eave = reference.Origin.ToUnity() + Vector3.up * (reference.Plan.TotalHeight - 0.7f);
                gc.CameraRig.Look(reference.Yaw + 180f, -10f);
                yield return Seconds(1f);
                AimAt(gc, eave);
                yield return Seconds(2f);
                yield return Capture("99tb_semi_gables");
            }
        }
    }
}
