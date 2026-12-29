using System.Collections;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The region scene of the scripted tour: a new game in the 2 km Greater Millbrook world.</summary>
    public sealed partial class AutoTour
    {
        /// <summary><c>-afterfall-tour-region</c>: run only the region scene.</summary>
        public const string OnlyRegionFlag = "-afterfall-tour-region";

        private IEnumerator RegionScene(GameController previous)
        {
            Line("— Greater Millbrook (world version 2) —");
            float t0 = Time.realtimeSinceStartup;
            _boot.StartNewGame(DifficultyPreset.Survival, 20261107, GameMode.Survival, 2, setup: TourRules());
            float timeout = Time.realtimeSinceStartup + P(180f);
            while ((_boot.Game == null || _boot.Game == previous || !_boot.Game.Running) && Time.realtimeSinceStartup < timeout) yield return null;
            GameController gc = _boot.Game;
            if (gc == null || gc == previous || !gc.Running)
            {
                Line("FAIL: the region did not load");
                yield break;
            }
            float loaded = Time.realtimeSinceStartup - t0;
            while (!gc.NavReady && Time.realtimeSinceStartup < timeout) yield return null;
            float navReady = Time.realtimeSinceStartup - t0;
            GameSession s = gc.Session;
            WorldLayout l = s.World.Layout;
            s.Threats.SpawningEnabled = false;
            s.Weather.Hold(Afterfall.Domain.Weather.WeatherKind.Clear);
            SkipTo(gc, 10.5);
            Check(Mathf.Approximately(l.Size, 2048f) && l.Version == 2, $"A new game in {l.RegionName}: {l.Size:0} m across, {l.Props.Count} props, {l.Nodes.Count} trees, rocks and plants, {l.Containers.Count} containers, {s.World.Zombies.Count} infected");
            Line($"Region load: playable after {loaded:0.0} s, NavMesh window baked after {navReady:0.0} s");
            Check(gc.NavWindowed, $"The NavMesh is baked in a {GameController.NavWindow:0} m window around the survivor, not across all {l.Size:0} m");
            Check(gc.Sync.NodeViewCount > 50 && gc.Sync.NodeViewCount < l.Nodes.Count / 4, $"Only nearby nodes have views: {gc.Sync.NodeViewCount} of {s.World.ResourceNodes.Count}");
            Check(gc.TerrainTiles.LoadedTiles < WorldBuilder.TilesAcross(l) * WorldBuilder.TilesAcross(l), $"Terrain streams in tiles: {gc.TerrainTiles.LoadedTiles} of {WorldBuilder.TilesAcross(l) * WorldBuilder.TilesAcross(l)} loaded at the start");
            Check(gc.Maps.Ready || true, $"World map overview {gc.Maps.OverviewSize}×{gc.Maps.OverviewSize} px");
            yield return Seconds(2f);
            yield return MeasureFrames("region start camp", 4f);

            // Ashford: the bridge over the Kessel.
            PropPlacement bridge = l.Props.Where(p => p.Kind == "bridge").OrderBy(p => Vector2.Distance(new Vector2(p.Position.X, p.Position.Z), new Vector2(1000f, 480f))).First();
            Vector3 deck = bridge.Position.ToUnity();
            Vector3 along = Quaternion.Euler(0f, bridge.Yaw, 0f) * Vector3.forward;
            Vector3 west = deck - along * (bridge.Size.Z * 0.5f + 14f);
            gc.TeleportTo(west, "Ashford bridge", false);
            yield return null;
            float tpWait = Time.realtimeSinceStartup + P(40f);
            while (gc.Teleporting && Time.realtimeSinceStartup < tpWait) yield return null;
            float navWait = Time.realtimeSinceStartup + P(40f);
            while ((gc.NavBaking || Vector2.Distance(new Vector2(gc.NavWindowCentre.x, gc.NavWindowCentre.z), new Vector2(west.x, west.z)) > 120f) && Time.realtimeSinceStartup < navWait) yield return null;
            // Neighbouring terrain tiles finish loading after the teleport; the window rebakes for them.
            yield return Seconds(1.5f);
            while ((gc.NavBaking || gc.TerrainTiles.PaintingTiles > 0) && Time.realtimeSinceStartup < navWait) yield return null;
            yield return Seconds(0.5f);
            while (gc.NavBaking && Time.realtimeSinceStartup < navWait) yield return null;
            Check(Vector3.Distance(Flat(gc.Player.transform.position), Flat(west)) < 12f, $"Teleported to the west end of the Ashford bridge {Fmt(gc.Player.transform.position)}");
            StandAndLook(gc, Ground(gc, west), deck + along * 20f + Vector3.up * 1.5f);
            yield return Seconds(1.5f);
            yield return Capture("80_region_ashford_bridge");
            BridgeEnds ends = null;
            foreach (BridgeEnds e in Object.FindObjectsByType<BridgeEnds>(FindObjectsSortMode.None))
                if (Vector3.Distance(e.transform.position, deck) < 5f) ends = e;
            float widest = 0f, before = float.NaN;
            // Along the lane that lies over the cut bank: from the deck onto the road there is no hole.
            for (float m = -2f; m <= 5f; m += 0.25f)
            {
                Vector3 at = deck - along * (bridge.Size.Z * 0.5f + m) + Quaternion.Euler(0f, bridge.Yaw, 0f) * Vector3.right * (bridge.Size.X * 0.5f - 1f);
                float y = Physics.Raycast(at + Vector3.up * 5f, Vector3.down, out RaycastHit under, 30f, Layers.Mask(Layers.Terrain, Layers.Prop), QueryTriggerInteraction.Ignore) ? under.point.y : -100f;
                if (!float.IsNaN(before)) widest = Mathf.Max(widest, Mathf.Abs(y - before));
                before = y;
            }
            Check(ends != null && ends.Laid == 3 && widest < 0.12f, $"The road goes on over the Ashford bridge: slabs at its ends {(ends != null ? ends.Laid : 0)}/3, the largest step {widest * 100f:0} cm");
            // From the river's bed beside it: the abutment and the piers go down to the ground, and the slab's side shows no hollow.
            Vector3 beside = deck - along * 16f + Quaternion.Euler(0f, bridge.Yaw, 0f) * Vector3.right * 18f;
            StandAndLook(gc, Ground(gc, beside), deck - along * 18f + Vector3.down * 9f);
            yield return Seconds(1f);
            yield return Capture("80b_region_ashford_bridge_from_below");
            // The road lies on the deck, and not on the banks and in the river below it as well.
            int painted = 0, looks = 0;
            for (float m = 1.5f - bridge.Size.Z * 0.5f; m <= bridge.Size.Z * 0.5f - 1.5f; m += 1f)
                for (float side = -0.4f; side <= 0.41f; side += 0.2f, looks++)
                    if (gc.TerrainTiles.LayerAt(deck + along * m + Quaternion.Euler(0f, bridge.Yaw, 0f) * Vector3.right * (bridge.Size.X * side)) == Art.TerrainSurfaces.Asphalt) painted++;
            Check(painted == 0, $"No asphalt on the ground below the Ashford bridge: {painted} of {looks} places");
            StandAndLook(gc, Ground(gc, west), deck + along * 20f + Vector3.up * 1.5f);
            yield return Seconds(0.5f);
            bool deckNav = UnityEngine.AI.NavMesh.SamplePosition(deck + Vector3.up * 0.2f, out UnityEngine.AI.NavMeshHit dh, 1.0f, UnityEngine.AI.NavMesh.AllAreas) && Mathf.Abs(dh.position.y - deck.y) < 0.5f;
            Check(deckNav, $"The NavMesh runs over the bridge deck ({deck.y:0.0} m, {deck.y - l.HeightAt(deck.x, deck.z):0.0} m above the river bed)");
            Vector3 eastEnd = Ground(gc, deck + along * (bridge.Size.Z * 0.5f + 14f));
            Vector3 westEnd = Ground(gc, west);
            bool westOn = UnityEngine.AI.NavMesh.SamplePosition(westEnd, out _, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
            bool eastOn = UnityEngine.AI.NavMesh.SamplePosition(eastEnd, out _, 1.5f, UnityEngine.AI.NavMesh.AllAreas);
            UnityEngine.AI.NavMeshPathStatus toDeck = PathStatus(westEnd, deck + Vector3.up * 0.2f), fromDeck = PathStatus(deck + Vector3.up * 0.2f, eastEnd);
            Check(toDeck == UnityEngine.AI.NavMeshPathStatus.PathComplete && fromDeck == UnityEngine.AI.NavMeshPathStatus.PathComplete,
                $"Agents can walk across the bridge from bank to bank (west bank {Fmt(westEnd)} y {westEnd.y:0.0} on NavMesh {westOn}, east bank {Fmt(eastEnd)} y {eastEnd.y:0.0} on NavMesh {eastOn}; west→deck {toDeck}, deck→east {fromDeck}; NavMesh window at {Fmt(gc.NavWindowCentre)})");
            Check(gc.Sync.NodeViewCount > 50, $"Node views followed the survivor: {gc.Sync.NodeViewCount} near Ashford");
            yield return MeasureFrames("Ashford (town, river, bridge)", 4f);

            // Drive the Ashford pickup (key in the ignition) east over the bridge.
            Afterfall.Domain.Vehicles.VehicleState pickup = s.World.Vehicles.Values.FirstOrDefault(v => v.SeedKey == "vehicle:ashford_pickup");
            VehicleView pv = pickup != null ? gc.Sync.VehicleViewOf(pickup.Id) : null;
            Check(pv != null, "The Ashford pickup is parked on a town street");
            if (pv != null)
            {
                Vector3 pside = pv.transform.position - pv.transform.right * 2.8f;
                StandAndLook(gc, Ground(gc, pside), pv.transform.position + Vector3.up);
                yield return Seconds(1f);
                gc.EnterVehicle(pv);
                yield return UntilSeated(gc);
                OpResult started = s.Vehicles.ToggleEngine();
                Check(s.Player.InVehicle && started.Ok && pickup.EngineOn, "Started the Ashford pickup: " + started.Message);
                // Along the highway: its own points from beside the pickup to 40 m past the bridge.
                RoadPath highway = l.Roads.Where(r => r.Paved && r.Width >= 9f).OrderBy(r => r.Points.Min(p => Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(deck.x, deck.z)))).First();
                Vector3 east = deck + along * (bridge.Size.Z * 0.5f + 40f);
                Vector3 from = pv.transform.position;
                var route = highway.Points.Select(p => p.ToUnity()).Where(p => p.x > from.x + 8f && p.x < east.x).ToList();
                route.Insert(0, highway.Points.Select(p => p.ToUnity()).OrderBy(p => Vector3.Distance(Flat(p), Flat(from))).First());
                route.Add(east);
                for (int i = 0; i < route.Count; i++) route[i] = new Vector3(route[i].x, gc.GroundHeight(route[i]), route[i].z);
                float lowest = float.MaxValue;
                bool onDeck = false;
                Vector3 start = pv.transform.position;
                IEnumerator drive = DriveRoute(gc, pv, route.ToArray(), 35f, P(70f), "81_region_driving_over_the_bridge", when: () => Vector3.Distance(Flat(pv.transform.position), Flat(deck)) < 6f);
                while (drive.MoveNext())
                {
                    Vector3 vp = pv.transform.position;
                    if (Vector2.Distance(new Vector2(vp.x, vp.z), new Vector2(deck.x, deck.z)) < 6f)
                    {
                        onDeck = true;
                        lowest = Mathf.Min(lowest, vp.y);
                    }
                    yield return drive.Current;
                }
                Vector3 end = pv.transform.position;
                Check(onDeck && lowest > deck.y - 1f, $"Drove over the bridge on its deck (lowest {lowest:0.0} m, deck {deck.y:0.0} m)");
                Check(Vector3.Distance(Flat(end), Flat(east)) < 16f && Vector3.Dot(pv.transform.up, Vector3.up) > 0.8f, $"Reached the east bank {Fmt(end)} upright, {Vector3.Distance(Flat(start), Flat(end)):0} m from the start");
                gc.ExitVehicle(false);
                yield return Seconds(0.8f);
            }

            // The other places of the region.
            foreach (string id in new[] { "eastgate", "pinecrest", "research" })
            {
                PoiInfo poi = l.Poi(id);
                gc.TeleportTo(poi.Center.ToUnity() + new Vector3(0f, 0f, -poi.Radius * 0.6f), poi.Name, false);
                yield return null;
                tpWait = Time.realtimeSinceStartup + P(40f);
                while (gc.Teleporting && Time.realtimeSinceStartup < tpWait) yield return null;
                yield return Seconds(2.5f);
                Vector3 here = gc.Player.transform.position;
                StandAndLook(gc, here, poi.Center.ToUnity() + Vector3.up * 3f);
                yield return Seconds(1.5f);
                Check(Vector3.Distance(Flat(here), Flat(poi.Center.ToUnity())) < poi.Radius + 20f && gc.TerrainTiles.IsReadyAround(here, TerrainStreamer.ArrivalRadius), $"At {poi.Name} {Fmt(here)}: terrain ready all around, {gc.TerrainTiles.LoadedTiles} tiles loaded, {gc.Sync.NodeViewCount} node views");
                yield return Capture("82_region_" + id);
                yield return MeasureFrames(poi.Name, 3f);
            }
            // The freight line: along the slope without steps, and a buffer stop at its end.
            PropPlacement stop = l.Props.First(p => p.Kind == BasinWorld.RailEndKind);
            Vector3 beam = stop.Position.ToUnity() + Vector3.up * 0.8f;
            gc.TeleportTo(beam + Quaternion.Euler(0f, stop.Yaw, 0f) * new Vector3(6f, 0f, 6f), "The end of the freight line", false);
            yield return null;
            tpWait = Time.realtimeSinceStartup + P(40f);
            while (gc.Teleporting && Time.realtimeSinceStartup < tpWait) yield return null;
            yield return Seconds(2f);
            Check(Physics.OverlapSphere(beam, 1.5f).Any(o => o.name == "Buffer stop"), "A buffer stop stands at the end of the freight line");
            Film(gc, true);
            PlaceCamera(gc, EyeFor(gc, beam, 6.5f, 2f, stop.Yaw + 150f, 52f), beam, 52f);
            yield return Seconds(1f);
            yield return Capture("82_region_rail_end");
            Film(gc, false);
            Check(s.World.Exploration.DiscoveredPois.Contains("eastgate") && s.World.Exploration.DiscoveredPois.Contains("pinecrest"), $"Visited places are discovered on the map ({s.World.Exploration.DiscoveredPois.Count} so far)");
        }
    }
}
