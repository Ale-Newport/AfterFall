using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What hangs on the walls of a home, its doorways and shut doors from near, and a storm seen through its window.
    public sealed partial class AutoTour
    {
        private IEnumerator RoomWallsScene(GameController gc)
        {
            GameSession s = gc.Session;
            StartingHome home = s.World.Home;
            PlacedPlan house = home != null ? NearbyBuildings(s.World, home).FirstOrDefault(b => b.Plan.Id == home.Plan) : null;
            Check(house != null, "Found the survivor's own house");
            if (house == null) yield break;
            BuildingPlan plan = house.Plan;
            Check(WallSpace.Clashes(plan).Count == 0, $"Nothing hangs over anything else in {plan.Name}: {string.Join("; ", WallSpace.Clashes(plan).Take(5))}");
            SteadyBody(gc);
            SkipTo(gc, 11.0);
            yield return Visit(gc, home.Door.ToUnity(), home.Name);

            // The fullest wall of every room on the ground floor that has one. An outer wall runs past several rooms.
            List<WallPatch> all = WallSpace.Standing(plan, 0);
            WallSpace.Prints(plan, 0, all);
            foreach (PlanDecor d in plan.Decor)
                if (d.Floor == 0 && d.Kind == "picture" && WallSpace.Picture(plan, d, out WallPatch picture)) all.Add(picture);
            int shot = 1;
            var seen = new HashSet<PlanRoom>();
            PlanRoom RoomOf(WallPatch o)
            {
                (float ox, float oz) = Before(o, 0.3f);
                return plan.RoomAt(0, ox, oz);
            }
            foreach (IGrouping<(PlanWall, int, PlanRoom Room), WallPatch> wall in all.Where(o => o.Hangs).GroupBy(o => (o.Wall, o.Face, RoomOf(o))).OrderByDescending(g => g.Count()))
            {
                (float x, float z) = Before(wall.First(), 0.3f);
                PlanRoom room = wall.Key.Room;
                if (room == null || shot > 3 || !seen.Add(room)) continue;
                List<Vector3> on = wall.Select(o => On(house, o)).ToList();
                Vector3 middle = on.Aggregate((a, b) => a + b) / on.Count;
                yield return StandIn(gc, house, room);
                (float fx, float fz) = Before(wall.First(), 2f);
                Vector3 away = Flat(house.ToWorld(fx, fz, 0).ToUnity() - house.ToWorld(x, z, 0).ToUnity());
                Vector3 floor = new Vector3(middle.x, house.ToWorld(x, z, 0).Y, middle.z);
                Aim(gc, RoomEye(house, room, floor, on, 2.8f, 1.55f, Quaternion.LookRotation(away).eulerAngles.y), middle, 62f);
                yield return Seconds(2f);
                yield return Capture($"room_walls_{shot++:00}_{room.Name.Replace(' ', '_')}");
                Line($"On this wall: {string.Join(", ", wall.Select(o => o.What))}");
            }

            // A shut inside door along its hinges, and a doorway across its casing, from the room beside it.
            PlanFixture door = plan.Fixtures.FirstOrDefault(f => f.Floor == 0 && f.DefId == "door_interior");
            if (door != null)
            {
                Quaternion turn = Quaternion.Euler(0f, house.Yaw + door.Yaw, 0f);
                Vector3 sill = house.ToWorld(door.X, door.Z, 0).ToUnity();
                gc.Player.Teleport(sill + turn * Vector3.forward * 1.1f + Vector3.up * 0.05f);
                yield return Seconds(1.5f);
                Vector3 hinge = sill + turn * Vector3.left * 0.7f + Vector3.up * 1.4f;
                Aim(gc, sill + turn * new Vector3(0.35f, 1.55f, 0.95f), hinge, 40f);
                yield return Seconds(1f);
                yield return Capture($"room_walls_{shot++:00}_hinges_of_a_door");
            }

            // Rain past the window, and none of it on this side.
            (PlanWall Wall, PlanOpening Window) pane = plan.Walls.Where(w => w.Floor == 0 && w.Exterior)
                .SelectMany(w => w.Openings.Where(o => o.Kind == PlanOpeningKind.Window).Select(o => (w, o)))
                .OrderByDescending(p => p.o.Width * (p.o.Top - p.o.Bottom)).FirstOrDefault();
            Check(pane.Window != null, "The house has a window on the ground floor");
            if (pane.Window == null) yield break;
            BuildingPlanValidator.OpeningCentre(pane.Wall, pane.Window, out float wx, out float wz);
            float inX = pane.Wall.AlongX ? 0f : -Mathf.Sign(wx), inZ = pane.Wall.AlongX ? -Mathf.Sign(wz) : 0f;
            Vector3 glass = house.ToWorld(wx, wz, 0).ToUnity() + Vector3.up * (pane.Window.Bottom + pane.Window.Top) * 0.5f;
            Vector3 inside = Flat(house.ToWorld(wx + inX, wz + inZ, 0).ToUnity() - house.ToWorld(wx, wz, 0).ToUnity()).normalized;
            PlanRoom front = plan.RoomAt(0, wx + inX * 0.8f, wz + inZ * 0.8f);
            if (front != null) yield return StandIn(gc, house, front);
            s.Weather.Hold(WeatherKind.Storm);
            yield return Until(() => s.WeatherNow.Rain > 0.95f, 60f);
            bool Known() => gc.Wet != null && gc.Wet.KnowsTheRoofOver(gc.Player.transform.position.ToWorld());
            yield return Until(Known, 20f);
            Check(s.Player.Sheltered && Known(), "The survivor is under a roof, and the rain knows where it ends");
            Vector3 eye = front != null ? RoomEye(house, front, glass - Vector3.up * glass.y + Vector3.up * house.ToWorld(wx, wz, 0).Y, new[] { glass }, 1.9f, 1.55f, Quaternion.LookRotation(inside).eulerAngles.y) : glass + inside * 1.9f;
            Aim(gc, eye, glass, 58f);
            yield return Seconds(4f);
            yield return Capture($"room_walls_{shot++:00}_storm_through_the_window");
            s.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => s.WeatherNow.Rain < 0.02f, 60f);
        }

        // To the free place nearest to the middle of a room, once its light is worked out.
        private IEnumerator StandIn(GameController gc, PlacedPlan house, PlanRoom room)
        {
            Vector3 middle = house.ToWorld((room.X0 + room.X1) * 0.5f, (room.Z0 + room.Z1) * 0.5f, room.Floor).ToUnity();
            yield return Until(() => Physics.Raycast(middle + Vector3.up, Vector3.down, 1.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore), 30f);
            List<Vector3> free = StandsIn(house, room);
            gc.Player.Teleport(free.Count > 0 ? free.OrderBy(p => Flat(p - middle).sqrMagnitude).First() : middle + Vector3.up * 0.05f);
            yield return Until(() => RoomLighting.Shows(middle + Vector3.up), 20f);
            yield return Seconds(1.5f);
        }

        // The place on the plan so far before the middle of something on a wall.
        private static (float X, float Z) Before(WallPatch o, float off)
        {
            PlanWall w = o.Wall;
            float along = (o.From + o.To) * 0.5f, deep = o.Face * (w.Thickness * 0.5f + off);
            return w.AlongX ? (Mathf.Min(w.X0, w.X1) + along, w.Z0 + deep) : (w.X0 + deep, Mathf.Min(w.Z0, w.Z1) + along);
        }

        private static Vector3 On(PlacedPlan house, WallPatch o)
        {
            (float x, float z) = Before(o, 0.05f);
            return house.ToWorld(x, z, o.Wall.Floor).ToUnity() + Vector3.up * (o.Bottom + o.Top) * 0.5f;
        }
    }
}
