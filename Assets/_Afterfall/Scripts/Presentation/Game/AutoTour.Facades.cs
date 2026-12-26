using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The city by day and by night: the same viewpoints at midday, dusk, 21:00 and 03:00, the exchange of a
    /// stand-in for the real building, the shopfronts, and the frame cost of each.
    /// <c>facades_wilds</c> checks that places without mains lighting stay dark.
    /// </summary>
    public sealed partial class AutoTour
    {
        private static readonly (string Name, double Hour)[] CityHours = { ("day", 12.5), ("dusk", 19.4), ("night", 21.0), ("late", 3.0) };

        partial void RegisterFacadesScenes()
        {
            _scenes["facades"] = FacadesScene;
            _scenes["facades_shops"] = gc => WithoutInterface(gc, ShopfrontViews(gc));
            _scenes["facades_wilds"] = gc => WithoutInterface(gc, DarkCountry(gc));
            _scenes["facades_blackout"] = gc => WithoutInterface(gc, Blackout(gc));
            _scenes["facades_low"] = gc => WithoutInterface(gc, WithoutRealLights(gc));
            _scenes["facades_old"] = gc => WithoutInterface(gc, OldCity(gc));
            _scenes["fronts"] = gc => WithoutInterface(gc, FrontsScene(gc));
        }

        private IEnumerator FacadesScene(GameController gc) => WithoutInterface(gc, CityByTheHour(gc));

        /// <summary>Runs a scene with a free camera, no interface and no frame cap, and puts them back afterwards.</summary>
        private IEnumerator WithoutInterface(GameController gc, IEnumerator scene)
        {
            Camera camera = gc.CameraRig.Camera;
            var brain = camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
            float fov = camera.fieldOfView;
            int sync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            Canvas[] overlays = FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c => c.enabled && c.renderMode != RenderMode.WorldSpace).ToArray();
            var documents = FindObjectsByType<UnityEngine.UIElements.UIDocument>(FindObjectsSortMode.None)
                .Select(d => d.rootVisualElement).Where(r => r != null).Select(r => (Root: r, r.style.opacity)).ToArray();
            foreach (Canvas c in overlays) c.enabled = false;
            foreach (var d in documents) d.Root.style.opacity = 0f;
            brain.enabled = false;
            // Frame costs only compare without the display's cap.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return scene;
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = target;
            camera.fieldOfView = fov;
            brain.enabled = true;
            foreach (var d in documents) d.Root.style.opacity = d.opacity;
            foreach (Canvas c in overlays) if (c != null) c.enabled = true;
        }

        private IEnumerator Visit(GameController gc, Vector3 at, string label)
        {
            yield return gc.TeleportTo(at, label, false, P(60f));
            RemoveZombies(gc);
            yield return Until(() => !gc.Teleporting && gc.IsWorldReadyAt(gc.Player.transform.position), 40f);
            yield return Until(() => gc.NavReady && !gc.NavBaking, 15f);
            yield return Seconds(2f);
        }

        private static void Aim(GameController gc, Vector3 from, Vector3 at, float fov)
        {
            Camera camera = gc.CameraRig.Camera;
            camera.transform.position = from;
            camera.transform.LookAt(at);
            camera.fieldOfView = fov;
        }

        private IEnumerator CityByTheHour(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (!(layout.Chunks is BasinWorld basin) || !basin.Stops.Any(s => s.Name == "Northbridge"))
            {
                Check(false, "This world has no Northbridge");
                yield break;
            }
            Vector3 centre = layout.Ground(1360, 6970).ToUnity();
            yield return Visit(gc, basin.Stops.Single(s => s.Name == "Northbridge").Arrival.ToUnity(), "Northbridge");
            Check(gc.CityBuildings.Count > 0, $"Downtown stands with {gc.CityBuildings.Count} detailed buildings");
            LogRendering();
            foreach (var (name, hour) in CityHours)
            {
                SkipTo(gc, hour);
                RemoveZombies(gc);
                centre = layout.Ground(1360, 6970).ToUnity();
                Aim(gc, centre + new Vector3(3f, 1.72f, -12f), centre + new Vector3(-18f, 7f, 52f), 61f);
                yield return Seconds(2f);
                yield return Capture("boulevard_" + name);
                if (name != "day") Line($"{name}: {gc.StreetLightsShining} street lights shine, night {CityLights.Night:0.00}");
                if (name == "day" || name == "night") yield return MeasureFrames("boulevard " + name, 5f);
                Aim(gc, centre + new Vector3(-5.2f, 4.4f, -7f), centre + new Vector3(4f, 1.2f, 4f), 61f);
                yield return Seconds(0.8f);
                yield return Capture("junction_" + name);
                Aim(gc, centre + new Vector3(0f, 2.1f, -16f), centre + new Vector3(0f, 16f, 78f), 61f);
                yield return Seconds(0.8f);
                yield return Capture("avenue_" + name);
                Aim(gc, centre + new Vector3(98f, 103f, -113f), centre + Vector3.up * 15f, 61f);
                yield return Seconds(1f);
                yield return Capture("aerial_" + name);
            }

            SkipTo(gc, 12.5);
            yield return Visit(gc, layout.Ground(1465, 7069).ToUnity(), "Northbridge market");
            foreach (var (name, hour) in CityHours)
            {
                SkipTo(gc, hour);
                RemoveZombies(gc);
                Vector3 plaza = layout.Ground(1465, 7069).ToUnity();
                Aim(gc, plaza + new Vector3(-8f, 4.1f, -4.9f), plaza + new Vector3(-0.5f, 1.5f, 8.5f), 64f);
                yield return Seconds(2f);
                yield return Capture("market_" + name);
                if (name == "day" || name == "night") yield return MeasureFrames("market " + name, 5f);
            }

            SkipTo(gc, 12.5);
            PropPlacement home = layout.EnsureChunk(WorldLayout.ChunkOf(952), WorldLayout.ChunkOf(3657)).Blocks
                .OrderBy(b => (b.Position.X - 952f) * (b.Position.X - 952f) + (b.Position.Z - 3657f) * (b.Position.Z - 3657f)).First();
            PlacedPlan house = BuildingPlans.PlaceCityBlock(home);
            float hx = house.Plan.Width * 0.5f, hz = house.Plan.Depth * 0.5f;
            Vector3 On(float x, float z, float h)
            {
                Afterfall.Core.Vec3 p = house.ToWorld(x, z, 0);
                return layout.Ground(p.X, p.Z).ToUnity() + Vector3.up * h;
            }
            yield return Visit(gc, On(hx + 11f, hz + 5f, 0f), "a residential street");
            foreach (var (name, hour) in CityHours)
            {
                SkipTo(gc, hour);
                RemoveZombies(gc);
                Aim(gc, On(hx + 8f, hz + 9f, 1.75f), On(-hx - 16f, hz + 1f, 3.2f), 61f);
                yield return Seconds(2f);
                yield return Capture("residential_" + name);
            }

            // Along a row of the town's own lamps, from eye height.
            ChunkContent town = layout.EnsureChunk(WorldLayout.ChunkOf(952), WorldLayout.ChunkOf(3657));
            var (lamp, facing) = town.TownLamps.OrderByDescending(l => town.TownLamps.Count(o => Afterfall.Core.Vec3.DistanceXZ(o.Point, l.Point) < 70f)).First();
            Vector3 toRoad = Quaternion.Euler(0f, facing, 0f) * Vector3.forward, down = Vector3.Cross(Vector3.up, toRoad);
            SkipTo(gc, 21.0);
            foreach (int way in new[] { 1, -1 })
            {
                Vector3 post = layout.Ground(lamp.X, lamp.Z).ToUnity();
                Aim(gc, post + toRoad * 3f - down * (way * 16f) + Vector3.up * 1.75f, post + toRoad * 3f + down * (way * 30f) + Vector3.up * 2.4f, 61f);
                RemoveZombies(gc);
                yield return Seconds(2f);
                yield return Capture("town_street_" + (way > 0 ? "a" : "b"));
            }
        }

        /// <summary>The nearest building of each kind of shop, and one building before and after its stand-in is exchanged.</summary>
        private IEnumerator ShopfrontViews(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            var blocks = new List<PropPlacement>();
            for (int cx = WorldLayout.ChunkOf(1360) - 1; cx <= WorldLayout.ChunkOf(1360) + 1; cx++)
                for (int cz = WorldLayout.ChunkOf(6970) - 1; cz <= WorldLayout.ChunkOf(6970) + 1; cz++)
                    blocks.AddRange(layout.EnsureChunk(cx, cz).Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)));
            float Far(PropPlacement b) => (b.Position.X - 1360f) * (b.Position.X - 1360f) + (b.Position.Z - 6970f) * (b.Position.Z - 6970f);
            blocks.Sort((a, b) => Far(a).CompareTo(Far(b)));
            SkipTo(gc, 12.5);
            foreach (Programme use in new[] { Programme.Store, Programme.Pub, Programme.MarketHall, Programme.Hotel, Programme.Standard })
            {
                PropPlacement block = blocks.FirstOrDefault(b => (Programme)(b.Variant >> 4) == use && !BuildingPlans.ShapeOf(b).PitchedRoof && BuildingPlans.ShapeOf(b).Floors >= 3);
                if (block == null)
                {
                    Line($"No {use} in the middle of Northbridge");
                    continue;
                }
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(block);
                float hz = placed.Plan.Depth * 0.5f;
                Vector3 At(float x, float z, float h) => placed.ToWorld(x, z, 0).ToUnity() + Vector3.up * h;
                Afterfall.Core.Vec3 street = placed.ToWorld(5f, hz + 15f, 0); // behind the camera
                yield return Visit(gc, layout.Ground(street.X, street.Z).ToUnity(), placed.Plan.Name);
                Line($"{use}: {placed.Plan.Name}, {placed.Plan.Id}, {placed.Plan.Width:0.0} x {placed.Plan.Depth:0.0} m, facade {placed.Plan.Facade}, built {gc.CityBuildings.Count}");
                Aim(gc, At(4f, hz + 11f, 1.7f), At(-1f, hz, 2.6f), 61f);
                yield return Seconds(1f);
                yield return Capture($"shop_{use}_day");
                SkipTo(gc, 21.0);
                yield return Seconds(2f);
                yield return Capture($"shop_{use}_night");
                if (use == Programme.MarketHall)
                {
                    // Behind the stalls' front a market has no room as deep as a shop: down its concourse instead.
                    PlanRoom hall = placed.Plan.Rooms.Where(r => r.Floor == 0).OrderByDescending(r => r.X1 - r.X0).First();
                    float middle = (hall.Z0 + hall.Z1) * 0.5f;
                    Aim(gc, At(hall.X0 + 2f, middle - 0.6f, 1.85f), At(hall.X0 + 12f, middle + 0.4f, 1.5f), 66f);
                }
                else Aim(gc, At(-3f, hz - 9f, 1.85f), At(3f, hz, 1.5f), 66f);
                yield return Seconds(1f);
                yield return Capture($"shop_{use}_inside_night");
                SkipTo(gc, 12.5);
            }

            // A shop with flats over it and nothing between it and the camera.
            bool Open(PropPlacement b)
            {
                PlacedPlan plan = BuildingPlans.PlaceCityBlock(b);
                Afterfall.Core.Vec3 eye = plan.ToWorld(plan.Plan.Width * 0.5f, plan.Plan.Depth * 0.5f + 16f, 0);
                return blocks.All(o => o == b || Afterfall.Core.Vec3.DistanceXZ(o.Position, eye) > 0.6f * Mathf.Max(o.Size.X, o.Size.Z) + 6f);
            }
            PropPlacement pair = blocks.FirstOrDefault(b => !BuildingPlans.ShapeOf(b).PitchedRoof && BuildingPlans.ShapeOf(b).Floors >= 4 && ((Programme)(b.Variant >> 4) == Programme.Store || (Programme)(b.Variant >> 4) == Programme.Pub) && Open(b));
            Check(pair != null, "A shop stands clear for the exchange");
            if (pair == null) yield break;
            PlacedPlan swap = BuildingPlans.PlaceCityBlock(pair);
            float front = swap.Plan.Depth * 0.5f;
            Vector3 Spot(float x, float z, float h) => swap.ToWorld(x, z, 0).ToUnity() + Vector3.up * h;
            foreach (var (label, distance) in new[] { ("standin", 110f), ("real", 9f) })
            {
                Afterfall.Core.Vec3 spot = swap.ToWorld(2f, front + distance, 0);
                yield return Visit(gc, layout.Ground(spot.X, spot.Z).ToUnity(), "the exchange of " + swap.Plan.Name);
                bool built = gc.CityBuildings.BuildingAt(Spot(0f, 0f, 1f), out _) != null;
                Line($"Exchange {label}: {swap.Plan.Id}, real building present {built}");
                foreach (var (name, hour) in CityHours)
                {
                    if (name == "late") continue;
                    SkipTo(gc, hour);
                    Aim(gc, Spot(swap.Plan.Width * 0.5f, front + 16f, 2f), Spot(0f, front, 5.5f), 61f);
                    yield return Seconds(1.6f);
                    yield return Capture($"exchange_{label}_{name}");
                }
                SkipTo(gc, 12.5);
            }
        }

        /// <summary>The mains fail in the eastern half of Northbridge, then everywhere, and come back.</summary>
        private IEnumerator Blackout(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            SkipTo(gc, 21.0);
            Vector3 centre = layout.Ground(1360, 6970).ToUnity();
            var stages = new (string Name, System.Func<Vector3, float> Power)[]
            {
                ("on", null), ("half", at => at.x > 1360f ? 0f : 1f), ("off", _ => 0f), ("back", null)
            };
            System.Func<Vector3, float> mains = CityLights.PowerAt;
            foreach (var (name, power) in stages)
            {
                CityLights.PowerAt = power;
                yield return Seconds(2.5f);
                Aim(gc, centre + new Vector3(0f, 2.1f, -16f), centre + new Vector3(0f, 16f, 78f), 61f);
                yield return Seconds(1f);
                yield return Capture("blackout_" + name);
                Line($"Mains {name}: {gc.StreetLightsShining} street lights shine");
                if (name == "off") Check(gc.StreetLightsShining == 0, "A blackout puts every street light out");
                else Check(gc.StreetLightsShining > 0, $"Street lights shine with the mains {name}");
                Aim(gc, centre + new Vector3(98f, 103f, -113f), centre + Vector3.up * 15f, 61f);
                yield return Seconds(1f);
                yield return Capture("blackout_above_" + name);
            }
            CityLights.PowerAt = mains;
            SkipTo(gc, 12.5);
        }

        /// <summary>The same streets on the Low profile, where every pool of light is drawn, and back on the profile before.</summary>
        private IEnumerator WithoutRealLights(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            yield return Visit(gc, layout.Ground(1366, 6950).ToUnity(), "Northbridge");
            SkipTo(gc, 21.0);
            Vector3 centre = layout.Ground(1360, 6970).ToUnity();
            int level = QualitySettings.GetQualityLevel();
            foreach (var (name, use) in new[] { ("low", 0), ("restored", level) })
            {
                QualitySettings.SetQualityLevel(use, true);
                yield return Seconds(2.5f);
                Aim(gc, centre + new Vector3(0f, 2.1f, -16f), centre + new Vector3(0f, 16f, 78f), 61f);
                yield return Seconds(1f);
                yield return Capture("lamps_" + name);
                Aim(gc, centre + new Vector3(-5.2f, 4.4f, -7f), centre + new Vector3(4f, 1.2f, 4f), 61f);
                yield return Seconds(1f);
                yield return Capture("lamps_junction_" + name);
                Check(use == 0 ? gc.StreetLightsShining == 0 : gc.StreetLightsShining > 0, $"{gc.StreetLightsShining} real street lights on the {QualitySettings.names[use]} profile");
            }
            SkipTo(gc, 12.5);
        }

        /// <summary>Kesselmouth, which nobody has lit for years, by day and by night (run with the basin world).</summary>
        private IEnumerator OldCity(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (!(layout.Chunks is BasinWorld basin) || basin.IsCoast)
            {
                Check(false, "This world has no Kesselmouth");
                yield break;
            }
            foreach (var (name, x, z) in new[] { ("quarter", 39980f, 30250f), ("terraces", 33300f, 33900f) })
            {
                SkipTo(gc, 12.5);
                yield return Visit(gc, layout.Ground(x, z).ToUnity(), "Kesselmouth");
                foreach (var (time, hour) in CityHours)
                {
                    if (time == "late") continue;
                    SkipTo(gc, hour);
                    RemoveZombies(gc);
                    Vector3 p = layout.Ground(x, z).ToUnity();
                    Aim(gc, p + new Vector3(0f, 6f, -10f), p + new Vector3(8f, 8f, 40f), 61f);
                    yield return Seconds(2f);
                    yield return Capture($"kesselmouth_{name}_{time}");
                }
                Check(gc.StreetLightsShining == 0, $"{gc.StreetLightsShining} street lights shine in Kesselmouth");
            }
            SkipTo(gc, 12.5);
        }

        /// <summary>The start of the game and open country at night: only the sky and what the survivor lights.</summary>
        private IEnumerator DarkCountry(GameController gc)
        {
            // The nearest stretch of the coast without a street or a house; other worlds start in the country.
            WorldLayout layout = gc.Session.World.Layout;
            Afterfall.Core.Vec3 from = gc.Session.Player.Position;
            if (layout.Chunks is BasinWorld basin && basin.IsCoast)
            {
                float nearest = float.MaxValue;
                Afterfall.Core.Vec3 wild = from;
                for (int x = 1; x < 19; x++)
                    for (int z = 1; z < 19; z++)
                    {
                        Afterfall.Core.Vec3 at = layout.Ground((x + 0.5f) * WorldLayout.ChunkSize, (z + 0.5f) * WorldLayout.ChunkSize);
                        float d = Afterfall.Core.Vec3.DistanceXZ(at, from);
                        if (d > nearest || at.Y < 8f) continue;
                        ChunkContent chunk = layout.EnsureChunk(x, z);
                        if (chunk.Blocks.Count > 0 || chunk.Streets.Count > 0 || chunk.StreetSides.Count > 0) continue;
                        nearest = d;
                        wild = at;
                    }
                Check(nearest < float.MaxValue, $"Open country {nearest:0} m from the start");
                yield return Visit(gc, wild.ToUnity(), "open country");
            }
            SkipTo(gc, 23.0);
            RemoveZombies(gc);
            Vector3 p = gc.Player.transform.position;
            Aim(gc, p + new Vector3(9f, 3.2f, -9f), p + Vector3.up * 1.5f, 61f);
            yield return Seconds(2f);
            yield return Capture("wilds_night");
            Check(gc.StreetLightsShining == 0, $"{gc.StreetLightsShining} street lights shine out in the country");
            Aim(gc, p + new Vector3(0f, 46f, -60f), p + new Vector3(0f, 0f, 70f), 61f);
            yield return Seconds(2f);
            yield return Capture("wilds_above_night");
        }
    }
}
