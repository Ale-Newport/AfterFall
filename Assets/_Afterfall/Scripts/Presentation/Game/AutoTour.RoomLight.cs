using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // One light for everything in a room: the floor, a person, what they carry and hold, and blood; and the light of the
    // storeys at the two ends of a ride in a lift.
    public sealed partial class AutoTour
    {
        partial void RegisterRoomLightScenes()
        {
            _scenes["room_light"] = gc => WithoutInterface(gc, RoomLightScene(gc));
            _scenes["room_lift"] = RoomLiftScene;
            _scenes["room_walls"] = gc => WithoutInterface(gc, RoomWallsScene(gc));
        }

        /// <summary>
        /// A room of the survivor's own house by day, in a storm and at midnight under a moon with the mains off: an axe in the hand
        /// and a pack on the back, an infected beside the survivor, and blood on the floor.
        /// </summary>
        private IEnumerator RoomLightScene(GameController gc)
        {
            GameSession s = gc.Session;
            StartingHome home = s.World.Home;
            PlacedPlan house = home != null ? NearbyBuildings(s.World, home).FirstOrDefault(b => b.Plan.Id == home.Plan) : null;
            PlanRoom room = house?.Plan.Rooms.Where(r => r.Floor == 0 && !r.Name.Contains("hall")).OrderByDescending(r => Mathf.Abs((r.X1 - r.X0) * (r.Z1 - r.Z0))).FirstOrDefault();
            Check(room != null, "Found a room in the survivor's own house");
            if (room == null) yield break;
            SteadyBody(gc);
            SkipTo(gc, 11.0);
            yield return Visit(gc, home.Door.ToUnity(), home.Name);
            Vector3 middle = house.ToWorld((room.X0 + room.X1) * 0.5f, (room.Z0 + room.Z1) * 0.5f, 0).ToUnity();
            yield return Until(() => Physics.Raycast(middle + Vector3.up, Vector3.down, 1.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore), 30f);
            gc.Player.Teleport(middle + Vector3.up * 0.05f);
            yield return Until(() => RoomLighting.Shows(middle + Vector3.up), 20f);
            yield return Seconds(2f);
            Check(RoomLighting.Shows(middle + Vector3.up), $"The light of the {room.Name} is worked out");
            List<Vector3> free = StandsIn(house, room);
            Check(free.Count > 0, "There is a place to stand in it");
            if (free.Count == 0) yield break;
            Vector3 spot = free.OrderBy(p => Flat(p - middle).sqrMagnitude).First();
            Inventory bag = s.Player.Inventory;
            TakeInHand(s, "metal_axe", default);
            Grant(bag, "bag_field_pack", 1);
            OpResult worn = s.Wear(SlotOf(bag, "bag_field_pack"));
            Check(worn.Ok, worn.Message);
            gc.Player.Teleport(spot);
            gc.CameraRig.Look(OpenestView(gc), 10f);
            gc.Player.FaceAim(1f);
            yield return Seconds(1.5f);
            Transform me = gc.Player.transform;

            // The axe is in the right hand, the pack on the back: from the right and a little behind both are seen.
            void AimAtSurvivor()
            {
                Vector3 chest = me.position + Vector3.up * 1.05f;
                Aim(gc, RoomEye(house, room, me.position, new[] { chest, chest + Vector3.up * 0.55f, me.position + Vector3.up * 0.5f }, 2.1f, 1.45f, me.eulerAngles.y + 110f), chest, 46f);
            }

            AimAtSurvivor();
            yield return Seconds(4f);
            yield return Capture("room_light_01_axe_and_pack_day");
            Line($"By day the eye opens by {SkyRig.Adaptation:0.00} stops");

            s.Weather.Hold(WeatherKind.Storm);
            yield return Until(() => s.WeatherNow.Rain > 0.95f, 60f);
            yield return Seconds(4f);
            yield return Capture("room_light_02_axe_and_pack_storm");
            s.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => s.WeatherNow.Rain < 0.02f, 60f);

            // A dark room under a moon, seen from the moon's side, where it would shine on them through the wall.
            System.Func<Vector3, float> mains = CityLights.PowerAt;
            CityLights.PowerAt = _ => 0f;
            SkipTo(gc, 0.0);
            yield return Seconds(1f);
            Light moon = DayNightCycle.Shining;
            Check(moon != null && moon != RenderSettings.sun && moon.intensity > 0.05f, $"The moon shines ({(moon != null ? moon.intensity : 0f):0.00}) and its shadows let {(moon != null ? 1f - moon.shadowStrength : 0f):0%} of it through");
            float side = moon != null ? Quaternion.LookRotation(Flat(-moon.transform.forward)).eulerAngles.y : 0f;
            Vector3 beside = free.OrderBy(p => Mathf.Abs(Flat(p - spot).magnitude - 1.1f)).First(), between = (spot + beside) * 0.5f;
            ZombieState z = s.Zombies.Spawn(beside.ToSim(), "wanderer", s.Rng);
            z.Yaw = side;
            s.Zombies.Hold(z.Id, 60f);
            yield return Until(() => gc.Sync.ZombieViewOf(z.Id) != null, 5f);
            Aim(gc, RoomEye(house, room, between, new[] { spot + Vector3.up * 1.5f, spot + Vector3.up * 0.8f, beside + Vector3.up * 1.5f, beside + Vector3.up * 0.8f }, 2.5f, 1.5f, side), between + Vector3.up, 52f);
            yield return Seconds(5f);
            yield return Capture("room_light_03_figures_night_moon");
            Line($"At night the eye opens by {SkyRig.Adaptation:0.00} stops");
            RemoveZombies(gc);
            yield return null;

            // Blood on the same floor, in the dark and by day.
            Vector3 stain = free.OrderBy(p => Mathf.Abs(Flat(p - spot).magnitude - 1.2f)).First();
            gc.Blood.Pool(stain);
            gc.Blood.Hit(stain + Vector3.up * 1.1f, Flat(stain - spot), 0.9f);
            Vector3 above = RoomEye(house, room, stain, new[] { stain + Vector3.up * 0.3f, spot + Vector3.up * 0.8f }, 1.3f, 1.6f, side);
            Aim(gc, above, stain, 50f);
            yield return Seconds(9f);
            Check(gc.Blood.SplatsShown > 0 || gc.Settings.Gore == Gore.Off, $"Blood lies on the floor ({gc.Blood.SplatsShown} splats)");
            yield return Capture("room_light_04_blood_night");
            CityLights.PowerAt = mains;
            SkipTo(gc, 11.0);
            yield return Seconds(5f);
            Aim(gc, above, stain, 50f);
            yield return Capture("room_light_05_blood_day");

            bag.ClearAll();
            for (int i = 0; i < s.Worn.SlotCount; i++)
                if (s.Worn.GetSlot(i).ItemId == "bag_field_pack" && s.TakeOff(i).Ok) bag.TryRemove("bag_field_pack", 1);
        }

        // Bright rooms can close the eye by up to 0.30 stops. Only a positive opening can
        // lose a fraction of its value. Allow one reporting increment for settling near zero.
        internal static bool HoldsExposure(float level, float overhead) =>
            overhead >= level - Mathf.Max(.01f, level * .4f);

        /// <summary>
        /// Rides in a tower's lift. The storey the survivor stands on keeps its light on every frame until they step out on the next,
        /// which has its own from the first; and under the ceiling of the top storey the eye stays as open as at eye level.
        /// </summary>
        private IEnumerator RoomLiftScene(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vec3 centre = NorthbridgeJunction.Centre;
            PropPlacement block = null;
            for (int cz = WorldLayout.ChunkOf(centre.Z) - 1; cz <= WorldLayout.ChunkOf(centre.Z) + 1; cz++)
                for (int cx = WorldLayout.ChunkOf(centre.X) - 1; cx <= WorldLayout.ChunkOf(centre.X) + 1; cx++)
                    foreach (PropPlacement b in layout.EnsureChunk(cx, cz).Blocks)
                        if (BuildingPlans.ShapeOf(b).Lift && (block == null || BuildingPlans.ShapeOf(b).Floors > BuildingPlans.ShapeOf(block).Floors)) block = b;
            Check(block != null, "Found a building with a lift");
            if (block == null) yield break;
            PlacedPlan tower = BuildingPlans.PlaceCityBlock(block);
            BuildingPlan plan = tower.Plan;
            PlanFixture door = plan.Fixtures.First(f => f.Key.EndsWith("door:entrance", System.StringComparison.Ordinal));
            SteadyBody(gc);
            SkipTo(gc, 11.0);
            yield return Visit(gc, Ground(gc, tower.ToWorld(door.X, door.Z + 3f, 0).ToUnity()), plan.Name);
            yield return Until(() => gc.CityBuildings.BuildingAt(tower.ToWorld(0f, 0f, 0).ToUnity() + Vector3.up * 0.3f, out _) != null && gc.CityBuildings.BuiltFloors > 0, 30f);

            int top = plan.Floors - 1, on = Mathf.Min(1, top);
            gc.CityBuildings.TakeLift(plan.Id, on);
            yield return Until(() => gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * 0.2f, out int f) != null && f == on, 20f);
            yield return Until(() => RoomLighting.Shows(gc.Player.transform.position + Vector3.up), 10f);
            Check(RoomLighting.Shows(gc.Player.transform.position + Vector3.up), $"The light of floor {on} of {plan.Name} is worked out");
            gc.CameraRig.Look(OpenestView(gc), 10f);
            yield return Seconds(5f);
            yield return Capture($"room_lift_01_floor_{on}");

            // Three storeys on, the new one has the place of the old one among the maps.
            int shot = 2;
            foreach (int target in new[] { Mathf.Min(on + 3, top), top, on })
            {
                int from = on, frames = 0, dark = 0;
                if (target == from) continue;
                gc.CityBuildings.TakeLift(plan.Id, target);
                float end = Time.realtimeSinceStartup + P(20f);
                while (Time.realtimeSinceStartup < end)
                {
                    frames++;
                    if (!RoomLighting.Shows(gc.Player.transform.position + Vector3.up)) dark++;
                    if (gc.CityBuildings.BuildingAt(gc.Player.transform.position + Vector3.up * 0.2f, out on) != null && on == target) break;
                    yield return null;
                }
                // The frame of the arrival itself.
                yield return Capture($"room_lift_{shot++:00}_floor_{target}_arrived");
                Check(on == target && dark == 0, $"From floor {from} to {target} by lift: the survivor's storey had no light on {dark} of {frames} frames; the eye is open by {SkyRig.Adaptation:0.00} stops");
                gc.CameraRig.Look(OpenestView(gc), 10f);
                yield return Seconds(4f);
                // Then the prompt has followed as well.
                yield return Capture($"room_lift_{shot - 1:00}_floor_{target}_settled");
                if (target != top) continue;

                float level = SkyRig.Adaptation;
                gc.CameraRig.Look(OpenestView(gc), 62f);
                yield return Seconds(4f);
                Vector3 eye = gc.CameraRig.Camera.transform.position;
                float up = eye.y - tower.ToWorld(0f, 0f, target).Y;
                Check(RoomLighting.Shows(eye) && HoldsExposure(level, SkyRig.Adaptation),
                    $"Looking down on the top storey, {up:0.00} m above its floor, the eye stays open: {SkyRig.Adaptation:0.00} stops, {level:0.00} at eye level");
                yield return Capture($"room_lift_{shot++:00}_floor_{target}_from_the_ceiling");
                // The next ride is seen at eye level again.
                gc.CameraRig.Look(OpenestView(gc), 10f);
                yield return Seconds(1f);
            }
        }
    }
}
