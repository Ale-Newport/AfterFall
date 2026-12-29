using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The outsides of houses from near by: the drawn stand-in and the real building through the same cameras, for a detached
    /// house, a terrace, one with guards outside its upper windows, a broken window and an open one, flats with a fire escape,
    /// a warehouse and a church; a pub, flats with balconies and a town hall; the far meshes of most of them; the arrival shelter; and a floor laid
    /// over plants.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator FrontsScene(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (!(layout.Chunks is BasinWorld basin) || basin.Stops.Count == 0)
            {
                Check(false, "This world has no stops to arrive at");
                yield break;
            }
            SkipTo(gc, 11.0);
            yield return Shelter(gc, basin);
            yield return OverPlants(gc);

            var town = new List<PropPlacement>();
            foreach (var (x, z, around) in new[] { (952f, 3657f, 2), (1360f, 6970f, 1) })
                for (int cx = WorldLayout.ChunkOf(x) - around; cx <= WorldLayout.ChunkOf(x) + around; cx++)
                    for (int cz = WorldLayout.ChunkOf(z) - around; cz <= WorldLayout.ChunkOf(z) + around; cz++)
                        if (layout.EnsureChunk(cx, cz) is ChunkContent c) town.AddRange(c.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)));

            // How near the next house stands to where a camera wants to be.
            float Room(PropPlacement b, float x, float z)
            {
                Vec3 eye = BuildingPlans.CityOrigin(b, BuildingPlans.ShapeOf(b)) + WorldGenerator.Rotate(new Vec3(x, 0f, z), b.Yaw);
                return town.Min(o => o == b ? 99f : Vec3.DistanceXZ(o.Position, eye) - 0.55f * Mathf.Max(o.Size.X, o.Size.Z));
            }
            int Finish(PropPlacement b) => (Frontage.Style(b) >> 8) & 7;
            PropPlacement semi = town.Where(b => b.Kind == "city_semi" && b.Garden > 2.5f && b.Garden < 4.5f).OrderByDescending(b => Mathf.Min(Room(b, 0f, b.Size.Z * 0.5f + 9f), 4f)).FirstOrDefault();
            PropPlacement boards = town.Where(b => b.Kind == "city_terrace" && BuildingPlans.ShapeOf(b).Floors >= 2 && Finish(b) >= 3 && Finish(b) < 6)
                .OrderByDescending(b => Mathf.Min(Room(b, 4f, b.Size.Z * 0.5f + 7f), 4f)).FirstOrDefault();
            // Its walls are longer than their whole bays, too.
            PropPlacement guarded = town.Where(b => b.Kind == "city_terrace" && b != boards && (Finish(b) & 3) >= 2 && (Programme)(b.Variant >> 4) is Programme.Standard or Programme.Flats && BuildingPlans.ShapeOf(b) is var shape
                    && shape.Floors >= 2 && WallWindows.WideEnds(shape.Width) && WallWindows.WideEnds(shape.Depth))
                .OrderByDescending(b => Mathf.Min(Room(b, b.Size.X * 0.5f + 3f, b.Size.Z * 0.5f + 9f), 4f)).FirstOrDefault();
            PropPlacement flats = town.Where(b => Finish(b) < 3 && BuildingPlans.ShapeOf(b).Floors >= 4 && BuildingPlans.ShapeOf(b).Floors <= 8 && (Programme)(b.Variant >> 4) is Programme.Flats or Programme.Hotel)
                .OrderByDescending(b => Mathf.Min(Room(b, 5f, -b.Size.Z * 0.5f - 14f), 5f)).FirstOrDefault();
            PropPlacement shed = town.Where(b => BuildingPlans.ShapeOf(b).Facade == BuildingPlans.Sheeting).OrderByDescending(b => Mathf.Min(Room(b, b.Size.X * 0.5f + 4f, b.Size.Z * 0.5f + 8f), 4f)).FirstOrDefault();
            PropPlacement church = town.Where(b => b.Kind == "city_church").OrderByDescending(b => Mathf.Min(Room(b, b.Size.X * 0.5f + 5f, b.Size.Z * 0.5f + 7f), 4f)).FirstOrDefault();

            PropPlacement Open(System.Func<PropPlacement, bool> pick) => town.Where(b => pick(b) && !BuildingPlans.ShapeOf(b).PitchedRoof)
                .OrderByDescending(b => Mathf.Min(Room(b, b.Size.X * 0.5f + 3f, b.Size.Z * 0.5f + 9f), 4f)).FirstOrDefault();
            PropPlacement pub = Open(b => (Programme)(b.Variant >> 4) == Programme.Pub);
            PropPlacement balconies = Open(b => b != flats && (Programme)(b.Variant >> 4) == Programme.Flats && BuildingPlans.ShapeOf(b).Floors >= 4);
            PropPlacement hall = Open(b => (Programme)(b.Variant >> 4) == Programme.TownHall);

            foreach (var (name, block) in new[] { ("house", semi), ("terrace", boards), ("guarded", guarded), ("flats", flats), ("warehouse", shed), ("church", church), ("pub", pub), ("balconies", balconies), ("hall", hall) })
            {
                Check(block != null, $"Found a {name} to look at");
                if (block == null) continue;
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(block);
                BuildingPlan plan = placed.Plan;
                float hx = plan.Width * 0.5f, hz = plan.Depth * 0.5f;
                Vector3 On(float x, float z, float h) => placed.ToWorld(x, z, 0).ToUnity() + Vector3.up * h;
                PlanFixture door = plan.Fixtures.FirstOrDefault(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
                float at = door != null ? door.X : 0f;
                PlanWindow broken = null;
                if (name == "guarded")
                {
                    PlanWindow Facing(int floor) => PlanWindows.On(plan, floor).Where(x => x.OutZ > 0f && !x.Fixed).OrderByDescending(x => x.X).FirstOrDefault();
                    broken = Facing(0);
                    PlanWindow open = Facing(1);
                    Check(broken != null && open != null, "It has a window to break and one to open");
                    if (broken == null || open == null) continue;
                    // And one whose curtains somebody drew.
                    PlanWindow across = PlanWindows.On(plan, 0).Concat(PlanWindows.On(plan, 1)).Where(x => x.OutZ > 0f && x.Dress == WindowDress.Curtains && x != broken && x != open).OrderByDescending(x => x.X).FirstOrDefault();
                    foreach (PlanWindow window in new[] { broken, open, across })
                    {
                        if (window == null) continue;
                        gc.Session.World.Windows[window.Key] = new WindowState { Broken = window == broken, Open = window == open, Drawn = window == across || window.DrawnAtFirst };
                        gc.Session.Events.Publish(new WindowChanged(window.Key, window == broken ? WindowChange.Broken : window == open ? WindowChange.Opened : WindowChange.Curtain, placed.ToWorld(window.X, window.Z, window.Floor)));
                    }
                }
                foreach (var (label, away) in new[] { ("far", 110f), ("shell", 34f), ("near", 9f) })
                {
                    // Its outside stands but not its rooms: the same windows as before and after. No facade paints those of these two.
                    bool shell = label == "shell";
                    if (shell && name != "warehouse" && name != "church") continue;
                    Vec3 spot = placed.ToWorld(at, (name == "flats" ? -1f : 1f) * (hz + away), 0);
                    if (shell)
                    {
                        // To whichever side the survivor is not put into another house, and so elsewhere.
                        (float X, float Z) open = new[] { (at, hz + away), (hx + away, 0f), (-hx - away, 0f), (at, -hz - away) }.OrderByDescending(o => Mathf.Min(Room(block, o.Item1, o.Item2), 4f)).First();
                        spot = placed.ToWorld(open.X, open.Z, 0);
                    }
                    yield return Visit(gc, layout.Ground(spot.X, spot.Z).ToUnity(), plan.Name);
                    if (label == "near") yield return Until(() => gc.CityBuildings.BuildingAt(On(0f, 0f, 1f), out _) != null, 20f);
                    yield return Seconds(2f);
                    Line($"{name} {label}: {plan.Id}, finish {Finish(block)}, garden {block.Garden:0.0}, real {gc.CityBuildings.BuildingAt(On(0f, 0f, 1f), out _) != null}");
                    if (shell)
                    {
                        placed.ToPlan(gc.Session.Player.Position, out float px, out float pz, out _);
                        float off = new Vector2(Mathf.Max(0f, Mathf.Abs(px) - hx), Mathf.Max(0f, Mathf.Abs(pz) - hz)).magnitude;
                        Check(off > 23f && off < CityBuildingViews.BuildRadius - 1f && gc.CityBuildings.BuildingAt(On(0f, 0f, 1f), out _) != null, $"The {name} stands without its rooms, {off:0} m away");
                    }
                    if (name == "flats") Aim(gc, On(5f, -hz - 14f, 1.8f), On(0f, -hz, plan.Floors * 1.7f), 66f);
                    else if (name == "balconies") Aim(gc, On(hx + 2f, hz + 13f, 1.8f), On(0f, hz, plan.Floors * 1.7f), 66f);
                    else if (name == "hall") Aim(gc, On(hx + 2f, hz + 26f, 1.9f), On(0f, hz, 8f), 60f);
                    else if (name == "church") Aim(gc, On(hx + 5f, hz + 7f, 1.9f), On(hx, hz * 0.4f, 3.6f), 66f);
                    else Aim(gc, On(hx + 3f, hz + 9f, 1.9f), On(0f, hz, 2.7f), 61f);
                    yield return Seconds(1.2f);
                    yield return Capture($"fronts_{name}_{label}");
                    if (label == "far" && name is "pub" or "balconies" or "house" or "flats" or "hall")
                    {
                        // Through the same camera the far mesh, which on Low stands from 75 m on: the awning, the balconies, the corners, the street
                        // doors, the fire escape and the clock tower are still there.
                        float detail = QualitySettings.lodBias;
                        QualitySettings.lodBias = 0.02f;
                        yield return Seconds(0.6f);
                        yield return Capture($"fronts_{name}_far_low");
                        QualitySettings.lodBias = detail;
                    }
                    if (label == "near" && name == "pub")
                    {
                        Aim(gc, On(hx + 2.6f, hz + 2.6f, 1.8f), On(hx - 1.2f, hz + 0.7f, 3.8f), 48f);
                        yield return Seconds(0.8f);
                        yield return Capture("fronts_pub_sign_near");
                    }
                    if (broken != null)
                    {
                        Aim(gc, On(broken.X + 2.2f, hz + 4.5f, 1.8f), On(broken.X - 0.6f, hz, 3.1f), 62f);
                        yield return Seconds(0.8f);
                        yield return Capture($"fronts_{name}_windows_{label}");
                    }
                    if (name == "house" || name == "terrace")
                    {
                        Aim(gc, On(at + 1.5f, hz + 5.4f, 1.7f), On(at, hz, 1.2f), 55f);
                        yield return Seconds(0.8f);
                        yield return Capture($"fronts_{name}_door_{label}");
                    }
                    if (name == "terrace" || name == "warehouse")
                    {
                        Aim(gc, On(at + 2.6f, hz + 4f, 1.9f), On(at + 1f, hz, 3.9f), 50f);
                        yield return Seconds(0.8f);
                        yield return Capture($"fronts_{name}_wall_{label}");
                    }
                }
            }
        }

        // The board of the shelter the survivor arrives at.
        private IEnumerator Shelter(GameController gc, BasinWorld basin)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vec3 stop = basin.Stops[0].Position;
            PropPlacement shelter = null;
            for (int cx = -1; cx <= 1; cx++)
                for (int cz = -1; cz <= 1; cz++)
                    if (layout.EnsureChunk(WorldLayout.ChunkOf(stop.X) + cx, WorldLayout.ChunkOf(stop.Z) + cz) is ChunkContent c)
                        shelter ??= c.Props.FirstOrDefault(p => p.Kind == "interchange" && Vec3.DistanceXZ(p.Position, stop) < 2f);
            Check(shelter != null, "Found the shelter at " + basin.Stops[0].Name);
            if (shelter == null) yield break;
            yield return Visit(gc, basin.Stops[0].Arrival.ToUnity(), basin.Stops[0].Name);
            Vector3 foot = shelter.Position.ToUnity();
            Quaternion turn = Quaternion.Euler(0f, shelter.Yaw, 0f);
            foreach (var (label, eye) in new[] { ("front", new Vector3(1.8f, 1.7f, 4.2f)), ("back", new Vector3(-1.9f, 1.7f, -4.2f)) })
            {
                Aim(gc, foot + turn * eye, foot + turn * new Vector3(0f, 1.4f, -1f), 50f);
                yield return Seconds(1f);
                yield return Capture("fronts_shelter_" + label);
            }
        }

        // A foundation over the plants of a patch of ground.
        private IEnumerator OverPlants(GameController gc)
        {
            WorldState w = gc.Session.World;
            Vec3 here = w.Player.Position;
            List<ResourceNodeState> plants = w.ResourceNodes.Values.Where(n => n.DefId == "plant_fiber" && !n.Depleted && Vec3.DistanceXZ(n.Position, here) < 220f).ToList();
            ResourceNodeState plant = plants.OrderByDescending(n => plants.Count(o => Vec3.DistanceXZ(o.Position, n.Position) < 1.3f) * 1000 - Vec3.DistanceXZ(n.Position, here)).FirstOrDefault();
            Check(plant != null, "Found a plant to build over");
            if (plant == null) yield break;
            Vector3 at = plant.Position.ToUnity(), side = new Vector3(2.6f, 0f, -3.4f);
            yield return Visit(gc, Ground(gc, at + side * 1.6f), "a patch of plants");
            Aim(gc, Ground(gc, at + side) + Vector3.up * 1.7f, at + Vector3.up * 0.3f, 55f);
            yield return Seconds(1f);
            yield return Capture("fronts_plants_before");
            int before = w.ResourceNodes.Count;
            OpResult placed = gc.Session.Construction.PlaceBlueprint("foundation", plant.Position, 0f, new PlacementProbe(), w.Player.Inventory, out Structure floor);
            Check(placed.Ok, "Laid out a foundation over the plants. " + placed.Message);
            if (!placed.Ok) yield break;
            gc.Session.Construction.Complete(floor);
            Check(!w.ResourceNodes.ContainsKey(plant.Id), $"{before - w.ResourceNodes.Count} plants went under the floor");
            yield return Seconds(2f);
            Aim(gc, Ground(gc, at + side) + Vector3.up * 1.7f, at + Vector3.up * 0.3f, 55f);
            yield return Seconds(0.5f);
            yield return Capture("fronts_plants_built_over");
        }
    }
}
