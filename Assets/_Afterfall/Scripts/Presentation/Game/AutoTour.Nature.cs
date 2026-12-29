using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's countryside (<c>-afterfall-tour-scene nature</c>): a forest from its edge and from inside through the
    /// day, in rain and by torchlight, every kind of tree with its bark, one felled with an axe, a slope, farmland, a drive
    /// along a forest road, the land from a summit, and the forest again on the Low profile.
    /// </summary>
    public sealed partial class AutoTour
    {
        /// <summary>A straight track through the wood in the north-east of the coast, and what follows on from it.</summary>
        private static readonly Lane ForestLane = new Lane(7821.1f, 6725.2f, 7886.9f, 7118.5f, 0f);

        /// <summary>So far to the right of its middle one stands beside the road: the traffic goes by instead of queueing in the picture.</summary>
        private const float ForestVerge = 5.2f;

        /// <summary>
        /// How far along it the drive begins, the car stands by night and the survivor holds the torch. One car of the traffic turns
        /// round on its first 40 m every half minute and never leaves them, others come no nearer than its end: from here on nobody drives.
        /// </summary>
        private const float ForestDrive = 70f, ForestPark = 130f, ForestTorch = 150f;

        partial void RegisterNatureScenes()
        {
            _scenes["nature"] = gc => WithoutInterface(gc, NatureScene(gc));
            _scenes["nature_work"] = NatureWork;
            _scenes["nature_drive"] = NatureDrive;
            _scenes["nature_night"] = gc => WithoutInterface(gc, NatureNight(gc));
            _scenes["nature_arrive"] = NatureArrive;
            _scenes["nature_crops"] = gc => WithoutInterface(gc, NatureCrops(gc));
        }

        private struct Grown
        {
            public Vec3 At;
            public float Scale;
            public Growth Kind;
            public int Slot;
            public bool Tree => Kind <= Growth.DeadTree;
        }

        /// <summary>Everything of the woodland within <paramref name="radius"/>, and what else of the world stands high enough to hide something: its first trees, rocks, ore, bushes, wrecks (slot -1).</summary>
        private static List<Grown> GrownNear(GameController gc, Vec3 at, float radius)
        {
            WorldState w = gc.Session.World;
            WorldLayout l = w.Layout;
            var found = new List<Grown>();
            var near = new List<int>();
            for (int z = WorldLayout.ChunkOf(at.Z - radius); z <= WorldLayout.ChunkOf(at.Z + radius); z++)
                for (int x = WorldLayout.ChunkOf(at.X - radius); x <= WorldLayout.ChunkOf(at.X + radius); x++)
                {
                    Woodland.Tile t = l.Woods.Plants(l, w.Seed, l.IsChunked ? l.GetChunk(x, z) : null, x, z);
                    if (t == null) continue;
                    t.Near(at.X, at.Z, radius, near);
                    foreach (int i in near) found.Add(new Grown { At = t.Plants[i].Position, Scale = t.Plants[i].Scale, Kind = t.Plants[i].Kind, Slot = t.Plants[i].Slot });
                }
            foreach (ResourceNodeState n in w.ResourceNodes.Values)
            {
                bool tree = n.DefId.StartsWith("tree_");
                if (n.DefId == "plant_fiber" || n.DefId == "branch_pile" || WoodlandRules.IsGrowth(n) || Vec3.DistanceXZ(n.Position, at) >= radius) continue;
                found.Add(new Grown { At = n.Position, Scale = n.Scale, Kind = !tree ? n.DefId == "bush_berry" ? Growth.Bramble : Growth.Boulder : n.DefId == "tree_birch" ? Growth.Birch : Growth.Pine, Slot = -1 });
            }
            return found;
        }

        /// <summary>How much stands in the way of a look from one place to another: 0 is a free view.</summary>
        private static float InTheWoodsWay(List<Grown> all, Vec3 eye, Vec3 to, float wide, float reach)
        {
            float dx = to.X - eye.X, dz = to.Z - eye.Z, far = Mathf.Max(0.01f, Mathf.Sqrt(dx * dx + dz * dz)), sum = 0f;
            dx /= far;
            dz /= far;
            reach = Mathf.Min(reach, far);
            foreach (Grown g in all)
            {
                float x = g.At.X - eye.X, z = g.At.Z - eye.Z, along = x * dx + z * dz, aside = Mathf.Abs(x * dz - z * dx);
                float body = g.Tree ? g.Kind == Growth.Spruce ? 2.2f : 1f : g.Kind == Growth.Log || g.Kind == Growth.Stump || g.Kind == Growth.Boulder ? 1.2f : 1.7f;
                if (x * x + z * z < (body + 0.5f) * (body + 0.5f)) sum += 4f;
                else if (along > 0f && along < reach - 1f && aside < body + along * wide) sum += 1f / (1f + along * 0.08f);
            }
            return sum;
        }

        /// <summary>A place near <paramref name="around"/> with the freest view in a direction (or, without one, of what lies <paramref name="far"/> metres off).</summary>
        private static Vec3 WoodsEye(GameController gc, Vec3 around, Vector3 way, float far, float room)
        {
            List<Grown> all = GrownNear(gc, around, room + far + 6f);
            Vec3 best = around;
            float least = float.MaxValue;
            way = Flat(way).normalized;
            for (float r = 0f; r <= room; r += 1.5f)
                for (int i = 0; i < (r == 0f ? 1 : 10); i++)
                {
                    var p = new Vec3(around.X + Mathf.Sin(i * 36f * Mathf.Deg2Rad) * r, 0f, around.Z + Mathf.Cos(i * 36f * Mathf.Deg2Rad) * r);
                    float score = InTheWoodsWay(all, p, new Vec3(p.X + way.x * far, 0f, p.Z + way.z * far), 0.12f, far) + r * 0.02f;
                    if (score >= least) continue;
                    least = score;
                    best = p;
                }
            return best;
        }

        private IEnumerator NatureScene(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (!(layout.Chunks is BasinWorld basin) || !basin.IsCoast)
            {
                Check(false, "The scene needs the coast");
                yield break;
            }
            SteadyBody(gc);
            LogRendering();
            _sceneEnd += P(600f);
            gc.Player.Rig.SetVisible(false);
            int seed = gc.Session.World.Seed;
            Vector3 At(float x, float z, float up) => layout.Ground(x, z).ToUnity() + Vector3.up * up;
            Vector3 On(Vec3 p, float up) => At(p.X, p.Z, up);
            float Cover(float x, float z) => layout.Woods.Field(layout, seed, WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z)).Cover(x, z);

            IEnumerator Hour(double hour)
            {
                SkipTo(gc, hour);
                gc.Wet.Settle();
                gc.Mist.Settle();
                yield return Seconds(1.5f);
            }

            IEnumerator Shot(string name, Vector3 from, Vector3 to, float fov, float settle = 1.2f)
            {
                Aim(gc, from, to, fov);
                yield return Seconds(settle);
                yield return Capture("nature_" + name);
            }

            void Trees(string where) => Line($"Trees at {where}: {string.Join("/", gc.Woods.Drawn)} by level, {gc.Woods.ShadowsOnly} for their shadow, {gc.Woods.Draws} draws, {gc.Woods.VisibleCells} parts as cards, {gc.Woods.Bodies} with a body");

            // Inside a wood with the low sun behind it.
            Vec3 wood = Place(basin, 6200f, 6940f, 700f, (x, z) => Wooded(basin, x, z) && Cover(x, z) > 0.9f && Cover(x + 25f, z) > 0.8f && Cover(x - 25f, z) > 0.8f && Cover(x, z + 25f) > 0.8f && Cover(x, z - 25f) > 0.8f);
            SkipTo(gc, 7.6);
            float asked = Time.realtimeSinceStartup;
            yield return Visit(gc, On(wood, 0.1f), "the wood");
            yield return Until(() => gc.Woods.Settled, 30f);
            Line($"The wood stood {Time.realtimeSinceStartup - asked:0.0} s after setting out");
            yield return Hour(7.6);
            Vector3 sun = Flat(-DayNightCycle.Shining.transform.forward).normalized;
            Vec3 stand = WoodsEye(gc, wood, sun, 26f, 18f);
            yield return Shot("01_forest_morning", On(stand, 1.7f), On(stand, 3.4f) + sun * 20f, 62f, 3f);
            Trees("the wood in the morning");
            yield return MeasureFrames("the wood in the morning", 5f);
            yield return Shot("02_forest_morning_aside", On(stand, 1.7f), On(stand, 2.2f) + Quaternion.Euler(0f, 100f, 0f) * sun * 20f, 62f);
            yield return Hour(12.5);
            Vector3 aside = Quaternion.Euler(0f, 130f, 0f) * sun;
            Vec3 noon = WoodsEye(gc, wood, aside, 24f, 20f);
            yield return Shot("03_forest_noon", On(noon, 1.7f), On(noon, 2.6f) + aside * 20f, 62f);
            yield return MeasureFrames("the wood at noon", 5f);
            yield return Shot("04_forest_floor", On(noon, 1.7f), On(noon, 0f) + aside * 5f, 62f);
            yield return Shot("05_into_the_crowns", On(noon, 1.4f), On(noon, 11.5f) + aside * 4.5f, 68f);

            // A trail, if one runs near.
            WoodlandField field = layout.Woods.Field(layout, seed, WorldLayout.ChunkOf(wood.X), WorldLayout.ChunkOf(wood.Z));
            Vec3 trail = wood;
            float close = float.MaxValue;
            for (float z = field.MinZ + 30f; z < field.MinZ + 480f; z += 3f)
                for (float x = field.MinX + 30f; x < field.MinX + 480f; x += 3f)
                    if (field.Trail(x, z) < 0.5f && field.Cover(x, z) > 0.85f && Vec3.DistanceXZ(new Vec3(x, 0f, z), wood) is float d && d < close)
                    {
                        close = d;
                        trail = new Vec3(x, 0f, z);
                    }
            if (close < float.MaxValue)
            {
                yield return Visit(gc, On(trail, 0.1f), "the trail");
                Vector3 along = Enumerable.Range(0, 24).Select(i => Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward)
                    .OrderBy(v => Enumerable.Range(2, 9).Sum(k => Mathf.Min(6f, field.Trail(trail.X + v.x * k * 2f, trail.Z + v.z * k * 2f)))).First();
                yield return Shot("06_trail", On(trail, 1.7f), On(trail, 0.9f) + along * 14f, 62f);
            }

            // Out to the forest's edge: thirty metres into the open, looking back.
            Vec3 edge = wood;
            Vector3 back = Vector3.forward;
            float nearest = float.MaxValue;
            for (int i = 0; i < 24; i++)
            {
                Vector3 way = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                for (float r = 40f; r < 420f; r += 8f)
                {
                    bool open = true;
                    for (float k = 4f; k <= 48f && open; k += 8f) open = Cover(wood.X + way.x * (r + k), wood.Z + way.z * (r + k)) < 0.04f;
                    if (!open) continue;
                    if (r < nearest)
                    {
                        nearest = r;
                        edge = new Vec3(wood.X + way.x * (r + 36f), 0f, wood.Z + way.z * (r + 36f));
                        back = -way;
                    }
                    break;
                }
            }
            yield return Visit(gc, On(edge, 0.1f), "the forest's edge");
            yield return Hour(16.5);
            Vec3 outside = WoodsEye(gc, edge, back, 26f, 8f);
            yield return Shot("07_forest_edge", On(outside, 1.7f), On(outside, 4.5f) + back * 40f, 62f, 2f);
            yield return Shot("08_edge_bushes", On(outside, 1.7f) + back * 18f, On(outside, 1.2f) + back * 34f, 50f);
            yield return MeasureFrames("the forest's edge", 4f);

            // Rain, then the night.
            yield return Visit(gc, On(wood, 0.1f), "the wood");
            yield return Until(() => gc.Woods.Settled, 30f);
            gc.Session.Weather.Hold(WeatherKind.Rain);
            yield return Until(() => gc.Session.WeatherNow.Rain > 0.4f, 60f);
            yield return Hour(14.0);
            yield return Shot("09_forest_rain", On(noon, 1.7f), On(noon, 2.6f) + aside * 20f, 62f, 2f);
            yield return MeasureFrames("the wood in the rain", 4f);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Until(() => gc.Session.WeatherNow.Rain < 0.02f, 60f);
            yield return ByTorchlight(gc, On(noon, 0.05f) + aside * 2.4f, aside, "nature_10_forest_night_torch", "the wood", 2.5f);
            yield return MeasureFrames("the wood by torchlight", 4f);
            gc.ToggleCarriedLight();
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = false;
            gc.Player.Rig.SetVisible(false);

            yield return NaturePortraits(gc, wood);

            // Slopes, and the land from above.
            yield return Visit(gc, At(5860f, 8470f, 0.1f), "the mountain");
            yield return Hour(15.5);
            yield return Shot("20_slope_by_the_road", At(5866f, 8508f, 1.7f), At(5884f, 8538f, 1f), 62f, 3f);
            yield return Shot("21_slope_close", At(5846f, 8512f, 1.7f), At(5850f, 8522f, 0.6f), 58f);
            yield return Visit(gc, At(3020f, 9320f, 0.1f), "the summit");
            yield return Hour(16.5);
            yield return Until(() => gc.Woods.Settled, 30f);
            yield return Seconds(4f);
            yield return Shot("22_from_the_summit", At(3020f, 9320f, 16f), At(1360f, 6970f, 40f), 55f, 3f);
            yield return MeasureFrames("the land from the summit", 4f);
            yield return Shot("23_summit_other_way", At(3020f, 9320f, 16f), At(4600f, 9000f, 40f), 55f, 2f);
            yield return Shot("24_summit_eye_height", At(3020f, 9320f, 1.7f), At(1360f, 6970f, 60f), 62f, 2f);

            // Farmland with its hedges.
            yield return Visit(gc, At(5400f, 4350f, 0.1f), "the farmland");
            yield return Hour(10.0);
            yield return Until(() => gc.Woods.Settled, 30f);
            yield return Seconds(3f);
            Vec3 lane = new Vec3(5400f, 0f, 4350f);
            yield return Shot("25_farmland", On(lane, 24f), On(lane, 0f) + new Vector3(140f, 0f, -110f), 60f, 2f);
            Vec3 field2 = WoodsEye(gc, lane, new Vector3(1f, 0f, -0.6f), 30f, 30f);
            yield return Shot("26_field_and_hedge", On(field2, 1.7f), On(field2, 1.4f) + new Vector3(30f, 0f, -18f), 62f);
            yield return MeasureFrames("the farmland", 4f);
            // Along a hedge from as near as somebody who walks beside it.
            Vec3 hedge = default;
            float nearestHedge = float.MaxValue;
            for (float z = lane.Z - 150f; z < lane.Z + 150f; z += 2f)
                for (float x = lane.X - 150f; x < lane.X + 150f; x += 2f)
                {
                    if (FieldPattern.Edge(x, z, out int column, out int row, out float wx, out float wz) > 1f || basin.HedgeStands(column, row, wx, wz) < 1f || basin.Biome(x, z).Farm < 0.5f) continue;
                    // One that goes on to the north or the east, with nothing but the field before it.
                    float along = Enumerable.Range(1, 8).Count(k => FieldPattern.Edge(x, z + k * 3f, out int c, out int r, out float u, out float v) < 1.5f && basin.HedgeStands(c, r, u, v) > 0.9f), away = Vec3.DistanceXZ(new Vec3(x, 0f, z), lane);
                    if (along < 8f || away >= nearestHedge) continue;
                    nearestHedge = away;
                    hedge = new Vec3(x, 0f, z);
                }
            Check(nearestHedge < float.MaxValue, "A hedge that runs north near the farmland's lane");
            if (nearestHedge < float.MaxValue)
            {
                yield return Visit(gc, On(hedge, 0.1f) + new Vector3(8f, 0f, -14f), "the hedge");
                yield return Shot("27_along_the_hedge", On(new Vec3(hedge.X + 6f, 0f, hedge.Z - 7f), 1.7f), On(new Vec3(hedge.X, 0f, hedge.Z + 9f), 1f), 62f, 2f);
            }

            // The same wood on the Low profile and back.
            yield return Visit(gc, On(wood, 0.1f), "the wood");
            yield return Hour(7.6);
            yield return Until(() => gc.Woods.Settled, 30f);
            int level = QualitySettings.GetQualityLevel();
            foreach ((string name, int use) in new[] { ("low", 0), ("medium", 1), ("chosen", level) })
            {
                QualitySettings.SetQualityLevel(use, true);
                QualitySettings.vSyncCount = 0;
                yield return Seconds(2.5f);
                yield return Shot("30_forest_" + name, On(stand, 1.7f), On(stand, 3.4f) + sun * 20f, 62f, 2f);
                Trees("the wood, " + name);
                yield return MeasureFrames($"the wood in the morning, {name}", 5f);
            }

            // A flight through it at the height of a car's roof and at eighty: what the forest costs while it streams.
            Vector3 from = On(wood, 3f), to = new Vector3(0f, 0f, 1f);
            Vec3 start = new Vec3(wood.X, 0f, wood.Z - 420f);
            yield return Visit(gc, On(start, 0.1f), "the start of the flight");
            yield return Until(() => gc.Woods.Settled, 30f);
            Vec3 now = start;
            gc.Woods.TakeWorstMs();
            yield return MeasureFrames("a flight through the forest at 80 km/h", 30f, () =>
            {
                now = new Vec3(now.X, 0f, now.Z + 22.2f * Time.unscaledDeltaTime);
                gc.Player.Teleport(On(now, 0.05f));
                Aim(gc, On(now, 3f), On(now, 3f) + to * 20f, 66f);
            });
            Line($"The flight went {now.Z - start.Z:0} m; the woods took {gc.Woods.TakeWorstMs():0.0} ms of a frame at the worst");
            gc.Player.Rig.SetVisible(true);
        }

        /// <summary>The torch in the hand by night as the player sees it, over the shoulder, and how much it does for the way ahead. It stays on, and so does the player's camera.</summary>
        private IEnumerator ByTorchlight(GameController gc, Vector3 at, Vector3 way, string name, string where, float times = 3f)
        {
            Inventory bag = gc.Session.Player.Inventory;
            if (bag.Count("flash_light_angle_head") == 0) Grant(bag, "flash_light_angle_head", 1);
            if (gc.Session.LightRadius > 0f) gc.ToggleCarriedLight();
            gc.Player.Rig.SetVisible(true);
            gc.Player.Teleport(at);
            gc.CameraRig.Look(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 8f);
            SkipTo(gc, 23.0);
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = true;
            gc.Player.FaceAim(12f);
            yield return Seconds(2.5f);
            float dark = 0f, lit = 0f;
            yield return LightOfTheMiddle(v => dark = v);
            gc.ToggleCarriedLight();
            yield return Seconds(1.5f);
            yield return LightOfTheMiddle(v => lit = v);
            Check(gc.CarriedLight.Active && lit > dark * times, $"A torch ({gc.Session.LightRadius:0} m) makes the way ahead in {where} {lit / Mathf.Max(1e-5f, dark):0.0} times as light: {dark:0.0000} -> {lit:0.0000}");
            yield return Capture(name);
        }

        /// <summary>How light the middle of the picture is (linear, 0 to 1).</summary>
        private static IEnumerator LightOfTheMiddle(System.Action<float> take)
        {
            yield return new WaitForEndOfFrame();
            Texture2D picture = ScreenCapture.CaptureScreenshotAsTexture();
            int x0 = picture.width * 3 / 10, y0 = picture.height * 3 / 10, w = picture.width * 4 / 10, h = picture.height * 4 / 10;
            double sum = 0;
            foreach (Color c in picture.GetPixels(x0, y0, w, h))
            {
                Color l = c.linear;
                sum += 0.2126 * l.r + 0.7152 * l.g + 0.0722 * l.b;
            }
            Destroy(picture);
            take((float)(sum / (w * h)));
        }

        /// <summary>The first look at a wood after a journey and after loading a game that was saved in it, and the same wood from the strategic view.</summary>
        private IEnumerator NatureArrive(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (layout.Size < 10000f)
            {
                Check(false, "The scene needs the coast");
                yield break;
            }
            SteadyBody(gc);
            SkipTo(gc, 11.0);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            Vector3 wood = layout.Ground(6200f, 6940f).ToUnity();
            float asked = Time.realtimeSinceStartup;
            yield return gc.TeleportTo(wood, "the wood", false, P(90f));
            yield return Until(() => !gc.Teleporting && !gc.Respawning, 90f);
            Check(gc.Woods.StandAround(gc.Player.transform.position, GameController.WoodsSight), $"The woods stand when the page lifts after a journey of {Time.realtimeSinceStartup - asked:0.0} s");
            yield return null;
            yield return Capture("nature_80_first_look_after_a_journey");
            RemoveZombies(gc);
            yield return Seconds(0.5f);
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(gc.Player.transform.position, 20f);
            yield return Seconds(2f);
            Vector3 off = gc.CameraRig.Tactical.LooksAt - gc.Player.transform.position;
            Check(new Vector2(off.x, off.z).magnitude < 2f, $"The strategic view opens above the survivor ({new Vector2(off.x, off.z).magnitude:0} m off)");
            yield return Capture("nature_81_forest_strategic");
            gc.SetTactical(false);
            yield return Seconds(1f);

            const string slot = "tour_wood";
            Check(gc.Save(slot), "Saved in the wood");
            _boot.ScriptedMenu = true;
            _boot.LoadGame(slot);
            yield return RunsUntilPlaying(gc);
            _boot.ScriptedMenu = false;
            _boot.Saves.Store.Delete(slot);
            gc = _boot.Game;
            if (gc == null || !gc.Running)
            {
                Check(false, "The game saved in the wood was loaded");
                yield break;
            }
            Check(gc.Woods.StandAround(gc.Player.transform.position, GameController.WoodsSight), $"The woods stand when the loading page lifts, after {gc.OpeningWait:0.0} s");
            gc.Session.Threats.SpawningEnabled = false;
            // The picture comes up out of black within the first second.
            yield return Seconds(0.8f);
            yield return Capture("nature_82_first_look_after_loading");
            RemoveZombies(gc);
        }

        /// <summary>
        /// Waits until no car of the traffic is within <paramref name="reach"/> of a place, so that none drives through the picture or lights it.
        /// Neither the survivor nor a car may stand on the road meanwhile: whoever comes stops for them and stays.
        /// </summary>
        private IEnumerator UntilNobodyDrivesBy(GameController gc, Vector3 at, float reach)
        {
            StreetTraffic traffic = gc.Session.Traffic;
            Vec3 here = at.ToSim();
            float began = Time.realtimeSinceStartup;
            int About() => traffic.NearbyCars.Concat(traffic.Cars).Count(c => c.OnDuty && traffic.Active(c) && Vec3.DistanceXZ(c.Vehicle.Position, here) < reach);
            yield return Until(() => About() == 0, 25f);
            // How long that takes is the traffic's business and not the scene's.
            _sceneEnd += Time.realtimeSinceStartup - began;
            if (About() > 0) Line($"The traffic does not clear: {About()} cars within {reach:0} m of the picture");
        }

        /// <summary>A torch in a street by night, and a car's lamps on the forest road.</summary>
        private IEnumerator NatureNight(GameController gc)
        {
            WorldLayout layout = gc.Session.World.Layout;
            if (layout.Size < 10000f)
            {
                Check(false, "The scene needs the coast");
                yield break;
            }
            SteadyBody(gc);
            gc.Session.Weather.Hold(WeatherKind.Clear);
            yield return Visit(gc, layout.Ground(1366f, 6950f).ToUnity(), "Northbridge");
            yield return ByTorchlight(gc, Ground(gc, gc.Player.transform.position), Vector3.forward, "nature_70_street_torch", "a street under its lamps", 1.05f);
            yield return ByTorchlight(gc, Ground(gc, gc.Player.transform.position), Vector3.right, "nature_71_street_torch_aside", "a street, to the side", 2f);
            gc.ToggleCarriedLight();
            yield return DrivingTo(gc, ForestLane, "the forest road", ForestTorch, ForestVerge);
            SkipTo(gc, 23.0);
            yield return Until(() => gc.Woods.StandAround(gc.Player.transform.position, GameController.WoodsSight), 30f);
            yield return InTheTorchBeam(gc);
            VehicleView car = null;
            yield return BeforeTheHeadlights(gc, v => car = v);
            if (car != null) yield return DrivingLeave(gc, car, true);
        }

        /// <summary>A car beside the forest road by night: at its wheel, what its lamps light, and an infected in their light. It stays where it is.</summary>
        private IEnumerator BeforeTheHeadlights(GameController gc, System.Action<VehicleView> there)
        {
            VehicleView car = null;
            // Pulled over: on the road it stops the traffic, which then stands before the camera or behind it with its own lamps on.
            yield return DrivingCar(gc, "sedan", ForestLane.At(gc, ForestPark, ForestVerge), ForestLane.Yaw, null, v => car = v);
            if (car == null) yield break;
            there(car);
            yield return DrivingTakeWheel(gc, car);
            if (gc.Player.Vehicle != car) yield break;
            yield return Seconds(1.5f);
            Check(car.HeadlightsOn, "The headlights are on by night");
            yield return UntilNobodyDrivesBy(gc, car.transform.position, 70f);
            yield return DrivingPicture(gc, "nature_72_at_the_wheel", car, new Vector3(0f, 2.6f, -6.5f), new Vector3(0f, 1f, 12f), 60f);
            // From the road, where nothing stands before the camera.
            yield return UntilNobodyDrivesBy(gc, car.transform.position, 70f);
            yield return DrivingPicture(gc, "nature_73_headlights_from_the_verge", car, new Vector3(-3.2f, 2.2f, -1.5f), new Vector3(0f, 0.6f, 16f), 60f);

            float front = car.Def.SizeZ * 0.5f;
            Film(gc, true);
            foreach ((float metres, string name) in new[] { (6f, "nature_76_infected_6_m_before_the_car"), (15f, "nature_77_infected_15_m_before_the_car") })
            {
                Vector3 lamps = car.transform.position + car.transform.forward * front;
                ZombieState z = null;
                yield return Foe(gc, lamps + car.transform.forward * metres, lamps, made => z = made);
                DrivingFilm(gc, car, new Vector3(-1.7f, 1.9f, front - 0.5f), new Vector3(0f, 1f, front + metres), metres > 10f ? 24f : 40f);
                yield return Seconds(1.2f);
                yield return UntilNobodyDrivesBy(gc, car.transform.position, 70f);
                yield return NotBurntOut(gc, z, name, $"An infected {metres:0} m before the headlights");
                RemoveZombies(gc);
            }
            Film(gc, false);
        }

        /// <summary>An infected beside the dark road three and six metres before the survivor's torch, seen past the survivor's shoulder.</summary>
        private IEnumerator InTheTorchBeam(GameController gc)
        {
            yield return UntilNobodyDrivesBy(gc, ForestLane.At(gc, ForestTorch), 100f);
            yield return ByTorchlight(gc, ForestLane.At(gc, ForestTorch, ForestVerge), ForestLane.Way, "nature_74_forest_road_torch", "the forest road", 2f);
            gc.Player.FaceAim(0f);
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = false;
            foreach ((float metres, string name) in new[] { (3f, "nature_75_infected_3_m_before_the_torch"), (6f, "nature_75_infected_6_m_before_the_torch") })
            {
                Vector3 me = gc.Player.transform.position, there = me + gc.Player.transform.forward * metres;
                ZombieState z = null;
                yield return Foe(gc, there, me, made => z = made);
                PlaceCamera(gc, me + gc.Player.transform.right * 0.9f + Vector3.up * 1.65f, there + Vector3.up, metres > 4f ? 36f : 52f);
                yield return Seconds(1.2f);
                yield return UntilNobodyDrivesBy(gc, me, 70f);
                yield return NotBurntOut(gc, z, name, $"An infected {metres:0} m before the torch");
                if (metres < 4f && gc.Sync.ZombieViewOf(z.Id) is ZombieView seen)
                {
                    // Across the beam: the side towards the lamp is the lighter one right to its edge.
                    PlaceCamera(gc, there + gc.Player.transform.right * 3f - gc.Player.transform.forward * 0.4f + Vector3.up * 1.5f, there + Vector3.up, 44f);
                    yield return Seconds(0.5f);
                    yield return NotBurntOut(gc, seen, 1.95f, 0.06f, "nature_75_infected_across_the_beam", "An infected with the torch to one side");
                }
                RemoveZombies(gc);
            }
            gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>().enabled = true;
            gc.ToggleCarriedLight();
        }

        /// <summary>
        /// A picture of somebody in the light of a lamp, and how much of them is burnt out in it. What belongs to them is what
        /// changes when they are taken out of the picture; a pixel is burnt out when next to nothing of its colour is left.
        /// </summary>
        private IEnumerator NotBurntOut(GameController gc, ZombieState z, string name, string who)
        {
            ZombieView view = gc.Sync.ZombieViewOf(z.Id);
            if (view == null)
            {
                Check(false, who + " is there");
                yield break;
            }
            yield return NotBurntOut(gc, view, 1.95f, 0.15f, name, who);
        }

        /// <summary>That what stands there, as far up as it is <paramref name="tall"/> metres, shows its colours in the light on it: hardly a pixel is white, and in the mean it is at least so light.</summary>
        private IEnumerator NotBurntOut(GameController gc, Component view, float tall, float least, string name, string who)
        {
            yield return Capture(name);
            Time.timeScale = 0f;
            yield return Shoot();
            Color32[] with = _shot;
            List<Renderer> shown = view.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
            foreach (Renderer r in shown) r.enabled = false;
            yield return Shoot();
            Color32[] without = _shot;
            foreach (Renderer r in shown) r.enabled = true;
            Time.timeScale = 1f;

            // As high as they stand in the picture and half as wide.
            Camera camera = gc.CameraRig.Camera;
            Vector3 feet = view.transform.position, foot = camera.WorldToScreenPoint(feet), head = camera.WorldToScreenPoint(feet + Vector3.up * tall);
            int half = Mathf.CeilToInt((head.y - foot.y) * 0.25f), width = Screen.width, all = 0, burnt = 0;
            float light = 0f;
            var shades = new List<float>();
            for (int y = Mathf.Max(0, (int)foot.y); y < Mathf.Min(Screen.height, head.y); y++)
                for (int x = Mathf.Max(0, (int)foot.x - half); x < Mathf.Min(width, foot.x + half); x++)
                {
                    Color32 a = with[y * width + x], b = without[y * width + x];
                    if (Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 18) continue;
                    all++;
                    light += (a.r + a.g + a.b) / 765f;
                    shades.Add((a.r + a.g + a.b) / 765f);
                    if (Mathf.Min(a.r, Mathf.Min(a.g, a.b)) >= 226) burnt++;
                }
            float share = burnt / Mathf.Max(1f, all), mean = light / Mathf.Max(1f, all);
            shades.Sort();
            // A body whose light is held back all over alike is a flat cut-out.
            float spread = all > 0 ? shades[all * 9 / 10] - shades[all / 10] : 0f;
            Check(all > 500 && share < 0.03f && mean > least, $"{who} is lit and keeps its details: {share * 100f:0.0} % of its {all} pixels burnt out (at most 3), {mean:0.00} light in the mean (at least {least:0.00}), {spread:0.00} between its light and its dark parts");
        }

        /// <summary>Each kind of tree by itself, its bark, its leaves from below, and what lies and grows between them.</summary>
        private IEnumerator NaturePortraits(GameController gc, Vec3 wood)
        {
            WorldLayout layout = gc.Session.World.Layout;
            Vector3 On(Vec3 p, float up) => layout.Ground(p.X, p.Z).ToUnity() + Vector3.up * up;
            SkipTo(gc, 13.5);
            gc.Wet.Settle();
            gc.Mist.Settle();
            Vector3 sun = Flat(-DayNightCycle.Shining.transform.forward).normalized;
            List<Grown> all = GrownNear(gc, wood, 380f);
            int number = 11;
            foreach (Growth kind in new[] { Growth.Spruce, Growth.Pine, Growth.Birch, Growth.Oak, Growth.DeadTree, Growth.Log, Growth.Boulder, Growth.Hazel, Growth.Stump })
            {
                bool tree = kind <= Growth.DeadTree;
                Grown best = default;
                Vec3 eye = default;
                float least = float.MaxValue, away = tree ? kind == Growth.Oak ? 15f : 13f : 4.5f;
                // Of the spruces those whose trunk can be seen, and of the boulders those of the wood, not bare rock.
                foreach (Grown g in all.Where(g => g.Kind == kind && (tree ? g.Scale > 0.8f : g.Slot >= 0) && (kind != Growth.Spruce || Woods.ModelAt(TreeKind.Spruce, g.At, null) <= WoodsKit.ModelOf(TreeKind.Spruce, 1))).OrderBy(g => Vec3.DistanceXZ(g.At, wood)).Take(160))
                {
                    List<Grown> close = all.Where(o => Vec3.DistanceXZ(o.At, g.At) < away + 4f && Vec3.DistanceXZ(o.At, g.At) > 0.1f).ToList();
                    for (int i = 0; i < 12; i++)
                    {
                        Vector3 way = Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward;
                        var p = new Vec3(g.At.X + way.x * away, 0f, g.At.Z + way.z * away);
                        // With the sun at the photographer's shoulder.
                        float score = InTheWoodsWay(close, p, g.At, 0.1f, away) + Vector3.Angle(way, sun) / 240f + Mathf.Abs(layout.HeightAt(p.X, p.Z) - g.At.Y) * 0.3f;
                        if (score >= least) continue;
                        least = score;
                        best = g;
                        eye = p;
                    }
                }
                if (least == float.MaxValue)
                {
                    Check(false, $"A {kind} near the wood");
                    continue;
                }
                Vector3 toEye = Flat(On(eye, 0f) - On(best.At, 0f)).normalized;
                Vector3 behind = On(eye, 0f) + toEye * 4f;
                yield return Visit(gc, Ground(gc, behind), kind.ToString());
                RemoveZombies(gc);
                gc.Player.Rig.SetVisible(false);
                string name = $"{number:00}_{kind.ToString().ToLowerInvariant()}";
                Aim(gc, On(eye, 1.7f), On(best.At, tree ? 5.4f * best.Scale : 0.4f), tree ? 66f : 46f);
                yield return Seconds(1.2f);
                yield return Capture("nature_" + name);
                if (tree)
                {
                    Aim(gc, On(best.At, 1.6f) + toEye * 1.5f, On(best.At, 1.5f), 52f);
                    yield return Seconds(1f);
                    yield return Capture("nature_" + name + "_bark");
                    Aim(gc, On(best.At, 1.5f) + toEye * 2.6f, On(best.At, 9f * best.Scale), 62f);
                    yield return Seconds(1f);
                    yield return Capture("nature_" + name + "_from_below");
                }
                number++;
            }
        }

        /// <summary>
        /// Where a camera sees a felling from the side, <paramref name="away"/> metres from the tree and <paramref name="up"/> over the ground, on the side
        /// where less stands before it. The tree falls along <paramref name="falls"/>.
        /// </summary>
        private static Vector3 BesideTheFelling(GameController gc, Vec3 tree, Vector3 falls, float away, float up)
        {
            List<Grown> all = GrownNear(gc, tree, away + 10f);
            all.RemoveAll(g => Vec3.DistanceXZ(g.At, tree) < 0.2f);
            Vector3 foot = tree.ToUnity(), best = foot + Vector3.up * up;
            float least = float.MaxValue;
            for (int i = 0; i < 14; i++)
            {
                float turn = 66f + i / 2 * 9f;
                Vector3 p = Ground(gc, foot + Quaternion.Euler(0f, i % 2 == 0 ? turn : -turn, 0f) * falls * away);
                // What stands around the trunk's way counts as well: the picture is wide.
                float score = InTheWoodsWay(all, p.ToSim(), tree, 0.12f, away) + 0.5f * InTheWoodsWay(all, p.ToSim(), (foot + falls * 5f).ToSim(), 0.3f, away)
                    + Mathf.Abs(p.y - foot.y) * 0.3f + Mathf.Abs(turn - 90f) / 200f;
                if (Physics.CheckSphere(p + Vector3.up * up, 0.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore)) score += 6f;
                if (score >= least) continue;
                least = score;
                best = p + Vector3.up * up;
            }
            return best;
        }

        /// <summary>A tree of the woodland cut down with an axe as a player does it, what it gives and what stays; trunk and boulder.</summary>
        private IEnumerator NatureWork(GameController gc)
        {
            GameSession s = gc.Session;
            WorldLayout layout = s.World.Layout;
            SteadyBody(gc);
            SkipTo(gc, 11.0);
            Vec3 wood = layout.Chunks is BasinWorld basin && basin.IsCoast ? new Vec3(6200f, 0f, 6940f) : s.Player.Position;
            yield return Visit(gc, layout.Ground(wood.X, wood.Z).ToUnity(), "the wood");
            yield return Until(() => gc.Woods.Settled && gc.Woods.Bodies > 0, 30f);
            Check(gc.Woods.Bodies > 20, $"{gc.Woods.Bodies} trees, trunks and boulders around the survivor have a body");
            Grant(s.Player.Inventory, "stone_axe", 1);
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
            {
                if (s.Player.Inventory.GetSlot(i).ItemId != "stone_axe") continue;
                s.Player.Inventory.MoveSlot(i, 0);
                s.SelectHotbar(0);
                break;
            }
            GrowthView[] near = FindObjectsByType<GrowthView>(FindObjectsSortMode.None);
            // One with room to fall in and to look at it from.
            GrowthView tree = near.Where(v => v.Def.Id == "tree_spruce" || v.Def.Id == "tree_pine").OrderBy(v => Flat(v.transform.position - gc.Player.transform.position).magnitude * 0.2f + GrownNear(gc, v.transform.position.ToSim(), 7f).Sum(g => g.Tree ? 4f : 1f)).FirstOrDefault();
            Check(tree != null, "A tree to cut stands near");
            if (tree == null) yield break;
            Vec3 at = tree.transform.position.ToSim();
            int slot = tree.Slot, wood0 = s.Player.Inventory.Count("wood");
            Line($"What it says: {tree.Prompt(gc)}");
            Vector3 spot = tree.transform.position, best = spot + Vector3.back * 1.7f;
            float least = float.MaxValue;
            for (int i = 0; i < 12; i++)
            {
                Vector3 p = Ground(gc, spot + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 1.7f);
                float crowd = Physics.OverlapSphere(p + Vector3.up, 2.5f, Layers.SolidMask & ~(1 << Layers.Terrain)).Length + InTheWoodsWay(GrownNear(gc, at, 12f), (p + (p - spot).normalized * 4f).ToSim(), at, 0.1f, 6f);
                if (crowd >= least) continue;
                least = crowd;
                best = p;
            }
            StandAndLook(gc, best, spot);
            yield return Seconds(1f);
            yield return Capture("nature_40_before_the_axe");
            ResourceNodeState node = null;
            int blows = 0;
            string key = WoodlandRules.KeyOf(WorldLayout.ChunkOf(at.X), WorldLayout.ChunkOf(at.Z), slot);
            while (blows < 30 && (node == null || !node.Depleted))
            {
                GrowthView body = FindObjectsByType<GrowthView>(FindObjectsSortMode.None).FirstOrDefault(v => v.Slot == slot && Flat(v.transform.position - at.ToUnity()).magnitude < 0.5f);
                ResourceNodeView view = node != null ? FindObjectsByType<ResourceNodeView>(FindObjectsSortMode.None).FirstOrDefault(v => v.Id == node.Id) : null;
                if (view != null) gc.HarvestTarget(view);
                else if (body != null) gc.HarvestGrowth(body);
                blows++;
                // Not a moment longer than until it goes over: the fall itself takes only two seconds.
                yield return Until(() => gc.Woods.FallingTrees > 0, 1.1f);
                s.World.TryGetNodeByKey(key, out node);
            }
            Check(node != null && node.Depleted, $"The tree is down after {blows} blows; wood {wood0} -> {s.Player.Inventory.Count("wood")}");
            Check(gc.Woods.FallingTrees == 1, $"{gc.Woods.FallingTrees} tree falls");
            // From the side, with the survivor beside the trunk and not before it. It falls away from whoever cut it, but not
            // straight: a camera placed by the cut alone may have the crown come down on it.
            Vector3 foot = Ground(gc, at.ToUnity()), past = Flat(foot - gc.Player.transform.position).normalized, falls = gc.Woods.FallsTo;
            if (falls == Vector3.zero) falls = past;
            Film(gc, true);
            gc.Player.Rig.SetVisible(true);
            PlaceCamera(gc, BesideTheFelling(gc, at, falls, 9f, 2.4f), foot + falls * 2.5f + Vector3.up * 2.6f, 62f);
            yield return Until(() => gc.Woods.FellFor < 0f || gc.Woods.FellFor > 1.5f, 3f);
            Line($"The tree has been falling for {gc.Woods.FellFor:0.0} s");
            yield return Capture("nature_41_falling");
            yield return Until(() => gc.Woods.FellFor < 0f || gc.Woods.FellFor > TreeFall.Falls + 0.8f, 4f);
            // It lies there for three seconds and then fades: for the pictures it waits.
            Time.timeScale = 0f;
            Check(gc.Woods.FellFor > TreeFall.Falls && gc.Woods.FellFor < TreeFall.Falls + TreeFall.Lies, $"The tree lies on the ground, {gc.Woods.FellFor:0.0} s after the last blow");
            yield return Capture("nature_42_down");
            // From behind the stump and a little beside it, as whoever cut it sees both: the stump, and before it on the ground the sawn end.
            bool drawn = gc.Woods.FallenCut(out Vector3 butt, out float gap);
            if (!drawn) butt = foot;
            float aside = Flat(butt - foot).magnitude, over = butt.y - Ground(gc, butt).y;
            // TreeFall leaves 8 cm beyond the foot. A fixed center distance misses wide stumps and rejects narrow ones.
            Check(drawn && Mathf.Abs(gap - 0.08f) < 0.01f && over > 0.05f && over < 0.6f,
                $"The trunk lies before its stump: the sawn end is {aside:0.000} m from the base, {gap * 100f:0.0} cm beyond the foot and {over:0.00} m over the ground");
            Vector3 beside = Vector3.Cross(Vector3.up, falls);
            // The branches can hang over one side. Look from the cutter's side, between the cutter and the stump.
            if (Vector3.Dot(beside, gc.Player.transform.position - foot) < 0f) beside = -beside;
            PlaceCamera(gc, foot - falls * 0.8f + beside * 1.05f + Vector3.up * 0.96f, Vector3.Lerp(foot, butt, 0.65f) + Vector3.up * 0.12f, 49f);
            yield return Seconds(0.3f);
            yield return Capture("nature_42_sawn_end");
            Time.timeScale = 1f;
            yield return Until(() => gc.Woods.FallingTrees == 0, 10f);
            PlaceCamera(gc, BesideTheFelling(gc, at, falls, 3f, 1.6f), foot + Vector3.up * 0.5f, 55f);
            yield return Seconds(0.5f);
            yield return Capture("nature_43_stump");
            Film(gc, false);
            // Over the stump at whatever stands behind it: it has nothing to offer, so it does not put its name there.
            gc.CameraRig.Look(Mathf.Atan2(past.x, past.z) * Mathf.Rad2Deg, -12f);
            yield return Seconds(0.6f);
            Check(node != null && node.Depleted && !(gc.CurrentPrompt ?? "").Contains("Stump"), $"Looking past the stump at one's feet nobody is told of it (\"{gc.CurrentPrompt}\")");
            Check(FindObjectsByType<GrowthView>(FindObjectsSortMode.None).All(v => v.Slot != slot || Flat(v.transform.position - at.ToUnity()).magnitude > 0.5f), "The tree has no body of its own any more");
            // The infected walk round trunks and not through them.
            yield return Until(() => gc.NavReady && !gc.NavBaking, 20f);
            int through = 0, asked = 0;
            foreach (GrowthView v in FindObjectsByType<GrowthView>(FindObjectsSortMode.None).Where(v => v.Def.Visual.StartsWith("tree_")).Take(40))
            {
                asked++;
                if (NavMesh.SamplePosition(v.transform.position + Vector3.up * 0.1f, out NavMeshHit hit, 0.25f, NavMesh.AllAreas) && Flat(hit.position - v.transform.position).magnitude < 0.2f) through++;
            }
            Check(asked > 10 && through == 0, $"{asked - through} of {asked} trunks around are cut out of the walkable ground");
            // As far from the middle of the window as it lets the survivor go before it follows.
            Vector3 corner = gc.NavWindowCentre + new Vector3(74f, 0f, 74f);
            yield return Visit(gc, Ground(gc, corner.FromWorld()), "the corner of the walkable window");
            yield return Until(() => gc.Woods.Settled && gc.NavReady && !gc.NavBaking, 20f);
            yield return Seconds(2f);
            through = asked = 0;
            foreach (GrowthView v in FindObjectsByType<GrowthView>(FindObjectsSortMode.None).Where(v => v.Def.Visual.StartsWith("tree_")))
            {
                asked++;
                if (NavMesh.SamplePosition(v.transform.position + Vector3.up * 0.1f, out NavMeshHit hit, 0.25f, NavMesh.AllAreas) && Flat(hit.position - v.transform.position).magnitude < 0.2f) through++;
            }
            Check(asked > 10 && through == 0, $"{asked - through} of {asked} trunks are cut out {Flat(gc.Player.transform.position.ToWorld() - gc.NavWindowCentre).magnitude:0} m from the middle of the window; the bake began in {gc.SlowestNavStartMs:0.0} ms at the worst");
            Vector3 here = Ground(gc, gc.Player.transform.position);
            var path = new NavMeshPath();
            int reached = 0;
            for (int i = 0; i < 12; i++)
            {
                Vector3 goal = Ground(gc, here + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * 60f);
                if (NavMesh.SamplePosition(goal, out NavMeshHit end, 4f, NavMesh.AllAreas) && NavMesh.SamplePosition(here, out NavMeshHit begin, 4f, NavMesh.AllAreas) &&
                    NavMesh.CalculatePath(begin.position, end.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) reached++;
            }
            Check(reached >= 10, $"{reached} of 12 places 60 m off can be walked to through the forest");
        }

        /// <summary>Along the forest road at eighty, with the frames' times. The car does not stay behind.</summary>
        private IEnumerator NatureDrive(GameController gc)
        {
            VehicleView car = null;
            yield return AlongTheForestRoad(gc, v => car = v);
            if (car != null) yield return DrivingLeave(gc, car, true);
        }

        private IEnumerator AlongTheForestRoad(GameController gc, System.Action<VehicleView> there)
        {
            if (gc.Session.World.Layout.Size < 10000f)
            {
                Check(false, "The scene needs the coast");
                yield break;
            }
            SteadyBody(gc);
            SkipTo(gc, 10.5);
            int sync = QualitySettings.vSyncCount, target = Application.targetFrameRate;
            VehicleView car = null;
            try
            {
                yield return DrivingTo(gc, ForestLane, "the forest road", ForestDrive, ForestVerge);
                yield return Until(() => gc.Woods.Settled, 30f);
                // The road before it, and only then the car on it: for a car the traffic would stop and stay.
                yield return UntilNobodyDrivesBy(gc, ForestLane.At(gc, ForestDrive + 45f), 70f);
                yield return DrivingCar(gc, "sedan", ForestLane.At(gc, ForestDrive), ForestLane.Yaw, null, v => car = v);
                if (car == null) yield break;
                there(car);
                yield return DrivingPicture(gc, "nature_50_forest_road", car, new Vector3(-3.4f, 1.6f, -6.5f), new Vector3(0f, 1.4f, 8f), 60f);
                yield return DrivingTakeWheel(gc, car);
                if (gc.Player.Vehicle != car) yield break;
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                float fastest = 0f;
                gc.Woods.TakeWorstMs();
                yield return MeasureFrames("the wheel on the forest road", 12f, () =>
                {
                    bool end = ForestLane.Along(car.transform.position) > ForestLane.Length - 45f;
                    DrivingSteer(gc, car, ForestLane, end ? 0f : 82f);
                    if (end) gc.ScriptedDriving = new Vector3(gc.ScriptedDriving.Value.x, car.ForwardSpeed > 0.8f ? -1f : 0f, car.ForwardSpeed > 0.8f ? 0f : 1f);
                    fastest = Mathf.Max(fastest, car.ForwardSpeed * 3.6f);
                });
                Line($"The fastest on the forest road was {fastest:0} km/h; the woods took {gc.Woods.TakeWorstMs():0.0} ms of a frame at the worst");
                yield return Capture("nature_51_at_the_end_of_the_road");
            }
            finally
            {
                QualitySettings.vSyncCount = sync;
                Application.targetFrameRate = target;
                gc.ScriptedDriving = null;
                Film(gc, false);
                if (gc.Player.Vehicle != null) gc.ExitVehicle(true);
            }
        }
    }
}
