using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    // One uninterrupted walk inside each kind of building. Keep the route, eye and clock independent of the art.
    public sealed partial class AutoTour
    {
        private static string RoomVisit(PlanRoom r)
        {
            switch (r.Function)
            {
                case "kitchen-diner":
                case "front room": return "house";
                case "studio":
                case "living kitchen": return "flat";
                case "hotel room": return "hotel";
                case "suite": return r.Floor == 0 ? "public" : "";
                case "bathroom": return "bath";
            }
            if (r.Name == "Shop") return "shop";
            return r.Name.Contains(" · Office ") ? "office" : "";
        }

        private IEnumerator WalkRooms(GameController gc)
        {
            string[] kinds = { "house", "flat", "shop", "office", "hotel", "public", "bath" };
            var picks = new Dictionary<string, (PlacedPlan House, PlanRoom Room)>();
            WorldLayout layout = gc.Session.World.Layout;
            Vec3 centre = NorthbridgeJunction.Centre;
            // The parcels stay in place between seeds. Sample another part of the ward as well.
            bool north = (gc.Session.World.Seed & 1) == 0;
            if (north) centre += new Vec3(248, 0, 216);
            int cx = WorldLayout.ChunkOf(centre.X), cz = WorldLayout.ChunkOf(centre.Z);
            var blocks = new List<PropPlacement>();
            for (int ring = 0; ring < 4 && picks.Count < kinds.Length; ring++)
            {
                blocks.Clear();
                for (int z = -ring; z <= ring; z++)
                    for (int x = -ring; x <= ring; x++)
                        if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) == ring)
                            blocks.AddRange(layout.EnsureChunk(cx + x, cz + z).Blocks);
                foreach (PropPlacement block in blocks.OrderBy(b => (b.Position.ToUnity() - centre.ToUnity()).sqrMagnitude))
                {
                    if (picks.Count == kinds.Length) break;
                    PlacedPlan house = BuildingPlans.PlaceCityBlock(block);
                    foreach (PlanRoom r in house.Plan.Rooms.Where(r => r.Floor <= 2)
                        .OrderByDescending(r => Mathf.Abs((r.X1 - r.X0) * (r.Z1 - r.Z0))))
                    {
                        string kind = RoomVisit(r);
                        if (north && (kind == "public" && r.Name == "Waiting" || kind == "house" && r.Function != "front room")) continue;
                        if (kind == "" || picks.ContainsKey(kind) || Mathf.Min(r.X1 - r.X0, r.Z1 - r.Z0) < 2.2f) continue;
                        if (kind != "bath" && picks.Any(p => p.Key != "bath" && p.Value.House == house)) continue;
                        picks.Add(kind, (house, r));
                        Line($"Route {kind} {house.Plan.Id} {r.Name}");
                    }
                }
                yield return null;
            }

            var mains = CityLights.PowerAt;
            string timing = ArgumentOf("-afterfall-tour-room-timing");
            bool observe = timing == "pan" || timing == "night";
            string repeat = ArgumentOf("-afterfall-tour-repeat-room");
            LogRendering();
            float step = Time.captureDeltaTime;
            SteadyBody(gc);
            Instruments(gc, false);
            Camera side = SideCamera(gc);
            try
            {
                foreach (string kind in kinds)
                {
                    if (!picks.TryGetValue(kind, out var pick))
                    {
                        Check(false, $"Found a {kind}");
                        continue;
                    }
                    PlacedPlan house = pick.House;
                    PlanRoom room = pick.Room;
                    List<string> errors = BuildingPlanValidator.Check(house.Plan);
                    Check(errors.Count == 0, $"Validated {kind} {house.Plan.Name} {string.Join(", ", errors.Take(2))}");
                    SkipTo(gc, 11);
                    yield return Visit(gc, Ground(gc, house.ToWorld(0, house.Plan.Depth * .5f + 2, 0).ToUnity()), house.Plan.Name);
                    yield return Until(() => gc.CityBuildings.Building(house.Plan.Id) != null, 15f);
                    // Arrival can shift the floating origin. Compute camera and route coordinates after the move.
                    Vector3 middle = house.ToWorld((room.X0 + room.X1) * .5f, (room.Z0 + room.Z1) * .5f, room.Floor).ToUnity();
                    if (room.Floor > 0 && house.Plan.Lift)
                    {
                        gc.CityBuildings.TakeLift(house.Plan.Id, room.Floor);
                        yield return Until(() => Mathf.Abs(gc.Player.transform.position.y - middle.y) < .24f, 10f);
                    }
                    yield return Until(() => gc.CityBuildings.Stands(house.Plan.Id, room.Floor) &&
                        RoomLighting.Shows(middle + Vector3.up), 12f);
                    Check(gc.CityBuildings.Stands(house.Plan.Id, room.Floor), $"Built {kind} floor {room.Floor}");
                    Check(RoomLighting.Shows(middle + Vector3.up), $"Room map at {kind} floor {room.Floor}");
                    Physics.SyncTransforms();
                    if (!FindWalk(house, room, middle, out Vector3 start, out Vector3 finish))
                    {
                        Check(false, $"Found a clear walk through {kind}");
                        continue;
                    }
                    string replay = ArgumentOf("-afterfall-tour-track-" + kind);
                    Vector3 Point(string[] values, int n) => middle + new Vector3(
                        float.Parse(values[n], System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(values[n + 1], System.Globalization.CultureInfo.InvariantCulture),
                        float.Parse(values[n + 2], System.Globalization.CultureInfo.InvariantCulture));
                    string[] track = replay?.Split(',');
                    if (track?.Length == 9)
                    {
                        start = Point(track, 0);
                        finish = Point(track, 3);
                    }
                    Vector3 axis = Flat(finish - start).normalized;
                    float yaw = Quaternion.LookRotation(axis).eulerAngles.y;
                    Vector3 eye = RoomEye(house, room, middle, new[] { start + Vector3.up, finish + Vector3.up, middle + Vector3.up },
                        Mathf.Clamp((finish - start).magnitude, 2.5f, 4.5f), 1.65f, yaw + (north && kind == "bath" ? -48f : 132f));
                    if (track?.Length == 9) eye = Point(track, 6);
                    string Offset(Vector3 v) => System.FormattableString.Invariant($"{v.x - middle.x:R},{v.y - middle.y:R},{v.z - middle.z:R}");
                    Line($"Track {kind} {Offset(start)},{Offset(finish)},{Offset(eye)}");
                    if (observe)
                    {
                        // The gameplay camera, moving in real time. No capture,
                        // JPEG encoding, fixed delta or second view in the sample.
                        CityLights.PowerAt = _ => 1f;
                        if (timing == "night") SkipTo(gc, 21.5);
                        gc.Player.Teleport(start);
                        gc.CameraRig.Look(yaw, 10f);
                        yield return Until(() => CityLights.Shown(start) == 1f, 5f);
                        Check(CityLights.Shown(start) == 1f, $"{kind} {timing} supply {CityLights.Shown(start):F2}");
                        yield return Seconds(2f);
                        // Keep the entire approach identical to the single-turn replay.
                        int turns = repeat == kind ? 5 : 1;
                        Line($"Turns at interior {timing} {kind}: {turns}");
                        double began = Time.realtimeSinceStartupAsDouble;
                        yield return MeasureFrames($"interior {timing} {kind}", 12f * turns, () =>
                        {
                            float turn = (float)(Time.realtimeSinceStartupAsDouble - began) * 30f;
                            gc.CameraRig.Look(yaw + turn, 10f);
                        });
                        CityLights.PowerAt = mains;
                        continue;
                    }
                    string folder = Path.Combine(_dir, kind);
                    Directory.CreateDirectory(folder);
                    int frame = 0;
                    foreach (string state in new[] { "day", "night", "out" })
                    {
                        CityLights.PowerAt = state == "out" ? _ => 0f : _ => 1f;
                        if (state == "night") SkipTo(gc, 21.5);
                        gc.Player.Teleport(start);
                        gc.CameraRig.Look(yaw, 10f);
                        gc.Player.FaceAim(.3f);
                        yield return Until(() => Mathf.Abs(CityLights.Shown(start) - (state == "out" ? 0f : 1f)) < .01f, 5f);
                        yield return Seconds(1.25f);
                        Check(CityLights.Shown(start) == (state == "out" ? 0f : 1f), $"{kind} {state} supply {CityLights.Shown(start):F2}");
                        if (state == "day" && (kind == "house" || kind == "office")) yield return MeasureFrames("interior " + kind, 4f);
                        Time.captureDeltaTime = 1f / 30;
                        side.enabled = true;
                        side.fieldOfView = 68;
                        Vector3 from = gc.Player.transform.position;
                        float length = Vector3.Distance(start, finish);
                        for (int i = 0; i < 48; i++)
                        {
                            float t = i / 47f;
                            float d = Vector3.Dot(gc.Player.transform.position - start, axis);
                            bool walking = d < length - .26f && i < 41;
                            gc.Player.SetScriptedMove(walking ? Vector2.up * Mathf.Clamp(length / 3.6f, .32f, 1f) : Vector2.zero, false);
                            yield return null;
                            Look(side, eye, Vector3.Lerp(middle, Vector3.Lerp(start, finish, t), .4f) + Vector3.up * 1.04f);
                            yield return new WaitForEndOfFrame();
                            var image = ScreenCapture.CaptureScreenshotAsTexture();
                            try { File.WriteAllBytes(Path.Combine(folder, $"{frame++:D4}.jpg"), image.EncodeToJPG(93)); }
                            finally { Destroy(image); }
                        }
                        float walked = Vector3.Dot(gc.Player.transform.position - from, axis);
                        float rise = gc.Player.transform.position.y - middle.y;
                        Check(walked > Mathf.Min(length * .56f, 1.65f) && Mathf.Abs(rise) < .18f && gc.Player.IsGrounded,
                            $"Walked {kind} {state} {walked:F2} m of {length:F2}, floor error {rise:F3} m");
                        side.enabled = false;
                        Time.captureDeltaTime = step;
                    }
                    CityLights.PowerAt = mains;
                }
            }
            finally
            {
                gc.Player.SetScriptedMove(Vector2.zero, false);
                Time.captureDeltaTime = step;
                CityLights.PowerAt = mains;
                Instruments(gc, true);
                Destroy(side.gameObject);
            }
        }

        private static bool FindWalk(PlacedPlan house, PlanRoom room, Vector3 middle, out Vector3 start, out Vector3 finish)
        {
            List<Vector3> free = StandsIn(house, room);
            start = finish = middle;
            float best = .94f;
            foreach (Vector3 a in free.OrderByDescending(p => (p - middle).sqrMagnitude).Take(160))
                foreach (Vector3 b in free)
                {
                    Vector3 delta = b - a;
                    float length = delta.magnitude;
                    float score = Mathf.Min(length, 3.7f) - .12f * Flat((a + b) * .5f - middle).magnitude;
                    if (score <= best || Physics.CapsuleCast(a + Vector3.up * .32f, a + Vector3.up * 1.51f, .31f,
                        delta.normalized, length, ViewMask, QueryTriggerInteraction.Ignore)) continue;
                    best = score;
                    Vector3 half = delta.normalized * (.5f * Mathf.Min(length, 3.7f));
                    start = (a + b) * .5f - half;
                    finish = (a + b) * .5f + half;
                }
            return start != finish;
        }
    }
}
