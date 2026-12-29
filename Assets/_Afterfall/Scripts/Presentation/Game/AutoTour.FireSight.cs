using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Scenes <c>fire_sight</c>, <c>fire_walls</c> and <c>fire_above</c>: what the smoke of a bomb hides from the player and from the
    /// simulation, what it and a blast do beside a fence and a house, many clouds at once, and fires seen from the strategic view.
    /// </summary>
    public sealed partial class AutoTour
    {
        // ------------------------------------------------------------------ whom it hides

        /// <summary>
        /// The survivor in a cloud, seen by the game's own camera, with infected at several distances: what is left of each in the
        /// picture, measured with and without them, against what the simulation says of the way between the two.
        /// </summary>
        private IEnumerator WhomSmokeHides(GameController gc, Vector3 at)
        {
            GameSession s = gc.Session;
            SkipTo(gc, 14.5);
            Vector3 stand = Ground(gc, at), ahead = at + new Vector3(0f, 1.4f, 30f);
            StandAndLook(gc, stand, ahead);
            yield return Seconds(1.5f);
            // Seen past the survivor's right shoulder, none before another.
            var places = new[] { (40f, 1.05f), (62f, 2.1f), (16f, 2.9f), (28f, 4.6f), (-30f, 3.4f) };
            var them = new List<ZombieState>();
            foreach ((float turn, float metres) in places)
            {
                Vector3 p = Ground(gc, stand + Quaternion.Euler(0f, turn, 0f) * Vector3.forward * metres);
                ZombieState z = s.Zombies.Spawn(p.ToSim(), "wanderer", s.Rng);
                z.Yaw = turn + 180f;
                s.Zombies.Hold(z.Id, 300f);
                them.Add(z);
            }
            yield return Until(() => them.All(z => gc.Sync.ZombieViewOf(z.Id) != null), 8f);
            yield return Seconds(1f);
            yield return Moment("fire_80_before_the_smoke");
            Structure bomb = GoesOff(gc, "smoke_bomb", Ground(gc, at + new Vector3(0.6f, 0f, 0.9f)));
            yield return UntilOff(bomb);
            float age = 0f;
            foreach (float t in new[] { 0.3f, 0.8f, 2f, 7f })
            {
                yield return Pass(t - age);
                age = t;
                Heal(gc);
                yield return Moment($"fire_81_smoke_round_the_survivor_{t:0.0}s");
            }
            Time.captureDeltaTime = 0f;
            yield return CompareSight(gc, gc.Player.transform.position, them, "while it pours");
            foreach ((float pitch, string how) in new[] { (55f, "down"), (-14f, "up") })
            {
                gc.CameraRig.Look(0f, pitch);
                yield return Seconds(0.8f);
                yield return Moment("fire_82_in_smoke_looking_" + how);
            }
            // With a pistol raised: the crosshair, the health and the messages must be readable on the grey.
            TakeInHand(s, "pistol", new ItemState(rounds: 7, magazine: s.Content.Items.Get("pistol").Firearm.Magazine));
            gc.Player.ScriptedAim = true;
            StandAndLook(gc, stand, ahead);
            gc.Toast("Smoke is all round you", Severity.Warning);
            yield return Seconds(1f);
            yield return Moment("fire_83_aiming_in_smoke");
            gc.Player.ScriptedAim = false;
            s.Player.Inventory.ClearAll();
            StandAndLook(gc, stand, ahead);
            yield return Seconds(1f);

            // Its last seconds.
            foreach (float left in new[] { 3.5f, 2f, 0.4f })
            {
                bomb.EndsAt = s.Now + left;
                yield return null;
                yield return CompareSight(gc, gc.Player.transform.position, them, $"{left:0.0} s before its end");
                yield return Moment($"fire_84_smoke_thins_{left:0.0}s_left");
            }

            // Out of it step by step, and back towards it from outside.
            foreach (float r in new[] { 3.5f, 4.8f, 5.6f, 6.4f, 8f })
            {
                bomb.EndsAt = s.Now + 14.0;
                StandAndLook(gc, Ground(gc, at + new Vector3(0f, 0f, r)), ahead);
                yield return Seconds(1f);
                yield return Moment($"fire_85_walking_out_{r:0.0}m");
            }
            bomb.EndsAt = s.Now + 14.0;
            StandAndLook(gc, Ground(gc, at + new Vector3(0f, 0f, 8f)), at + new Vector3(0f, 1.4f, -20f));
            yield return Seconds(1f);
            yield return Moment("fire_86_before_the_smoke_looking_in");
            // Two clouds, one before the other, hide what the simulation adds up of both.
            Structure second = GoesOff(gc, "smoke_bomb", Ground(gc, at + new Vector3(-2.5f, 0f, 4f)));
            yield return UntilOff(second);
            yield return Pass(4f);
            Time.captureDeltaTime = 0f;
            foreach (float left in new[] { 4f, 2.5f, 1.5f })
            {
                bomb.EndsAt = second.EndsAt = s.Now + left;
                yield return null;
                yield return CompareSight(gc, gc.Player.transform.position, them, $"of two bombs {left:0.0} s before their end");
                yield return Moment($"fire_87_two_clouds_{left:0.0}s_left");
            }
            second.EndsAt = s.Now + 0.5;
            RemoveZombies(gc);
            bomb.EndsAt = s.Now + 0.5;
            Heal(gc);
        }

        private Color32[] _shot;

        private IEnumerator Shoot()
        {
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D image = ScreenCapture.CaptureScreenshotAsTexture();
            _shot = image.GetPixels32();
            Destroy(image);
        }

        /// <summary>
        /// Of each of them: how much of their chest is left in the picture, and whether the simulation has them hidden from somebody
        /// who stands at <paramref name="me"/>. What is left is the light that gets through the smoke: how far they stand out from it,
        /// against how far they would without any before them, by light and not by the numbers of the picture.
        /// </summary>
        private IEnumerator CompareSight(GameController gc, Vector3 me, List<ZombieState> them, string when)
        {
            GameSession s = gc.Session;
            Time.timeScale = 0f;
            yield return Shoot();
            Color32[] with = _shot;
            gc.Fires.Clouds.Hidden = true;
            yield return Shoot();
            Color32[] clear = _shot;
            var shown = them.SelectMany(z => gc.Sync.ZombieViewOf(z.Id).GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToList();
            foreach (Renderer r in shown) r.enabled = false;
            yield return Shoot();
            Color32[] clearWithout = _shot;
            gc.Fires.Clouds.Hidden = false;
            yield return Shoot();
            Color32[] without = _shot;
            foreach (Renderer r in shown) r.enabled = true;
            // A capture taken now would still be of the frame without them.
            yield return null;
            var said = new List<string>();
            bool agree = true;
            int measured = 0;
            foreach (ZombieState z in them)
            {
                // A hunched infected leans out of the square directly above its feet.
                Vector3 chest = gc.Sync.ZombieViewOf(z.Id).Rig.ChestPosition, p = gc.CameraRig.Camera.WorldToScreenPoint(chest);
                float half = 0.11f * Screen.height / (2f * Mathf.Tan(gc.CameraRig.Camera.fieldOfView * Mathf.Deg2Rad * 0.5f) * Mathf.Max(p.z, 0.5f));
                if (Differs(clear, clearWithout, p, half) < 4f)
                {
                    said.Add("one out of view");
                    continue;
                }
                float left = Differs(with, without, p, half, true), whole = Differs(clear, without, p, half, true);
                // Whoever is as gray as the smoke itself says nothing about it.
                if (whole < 0.03f)
                {
                    said.Add("one as gray as the smoke");
                    continue;
                }
                bool hidden = s.Devices.Obscures(me.ToSim(), z.Position);
                float share = left / whole;
                measured++;
                said.Add($"{Vector3.Distance(me, z.Position.ToUnity()):0.0} m {(hidden ? "hidden" : "in sight")}, {share * 100f:0} % left");
                agree &= hidden ? share < 0.16f : share > 0.08f;
            }
            Time.timeScale = 1f;
            Check(agree && measured > 0, $"Smoke {when}: {string.Join("; ", said)}");
        }

        /// <summary>The mean difference between two pictures in a small square: of their numbers (0 to 255), or of the <paramref name="light"/> they stand for (0 to 1).</summary>
        private static float Differs(Color32[] a, Color32[] b, Vector3 middle, float half, bool light = false)
        {
            float Apart(byte p, byte q) => Mathf.Abs(light ? Mathf.GammaToLinearSpace(p / 255f) - Mathf.GammaToLinearSpace(q / 255f) : p - q);
            int x0 = Mathf.Max(0, Mathf.RoundToInt(middle.x - half)), x1 = Mathf.Min(Screen.width - 1, Mathf.RoundToInt(middle.x + half));
            int y0 = Mathf.Max(0, Mathf.RoundToInt(middle.y - half)), y1 = Mathf.Min(Screen.height - 1, Mathf.RoundToInt(middle.y + half)), n = 0;
            float sum = 0f;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++, n++)
                {
                    Color32 p = a[y * Screen.width + x], q = b[y * Screen.width + x];
                    sum += (Apart(p.r, q.r) + Apart(p.g, q.g) + Apart(p.b, q.b)) / 3f;
                }
            return n > 0 ? sum / n : 0f;
        }

        // ------------------------------------------------------------------ walls, and many at once

        private IEnumerator SmokeAndWalls(GameController gc, Vector3 at)
        {
            GameSession s = gc.Session;
            SkipTo(gc, 14.5);
            // A fence of barbed wire, sandbags and a brick wall in one line, 2 m before the bombs.
            float x = -6f;
            foreach (string def in new[] { "barbed_wire_fence", "barbed_wire_fence", "sandbag_wall", "sandbag_wall", "brick_wall", "brick_wall" })
            {
                float wide = Mathf.Max(s.Content.Building(def).SizeX, 1f);
                SetDown(gc, def, Ground(gc, at + new Vector3(x + wide * 0.5f, 0f, 2f)), 0f);
                x += wide;
            }
            yield return Until(() => _fireThings.All(id => gc.Sync.StructureViewOf(new Core.EntityId(id)) != null), 10f);
            gc.Player.Teleport(Ground(gc, at + new Vector3(9f, 0f, -4f)));
            Vector3 middle = Ground(gc, at + new Vector3((x - 6f) * 0.5f, 0f, 1f)), eye = Ground(gc, at + new Vector3(-9.5f, 0f, 6.5f)) + Vector3.up * 1.9f;
            PlaceCamera(gc, eye, middle + Vector3.up * 1.2f, 60f);
            yield return Seconds(2f);
            Structure bomb = GoesOff(gc, "smoke_bomb", Ground(gc, at + new Vector3(-3.4f, 0f, 0f)));
            yield return UntilOff(bomb);
            // While part of the fence still stands free of it one sees it come over.
            float poured = 0f;
            foreach (float t in new[] { 0.5f, 1.2f, 8f })
            {
                yield return Pass(t - poured, 0.04f);
                poured = t;
                yield return Moment($"fire_90_smoke_over_a_fence_{t:0.0}s");
            }
            Vector3 behind = Ground(gc, at + new Vector3(-3.4f, 0f, 3.2f));
            Check(s.Devices.SmokeAt(behind.ToSim()), "The smoke rolls over the fence: who stands behind it breathes it");
            PlaceCamera(gc, Ground(gc, at + new Vector3(-3f, 0f, 11f)) + Vector3.up * 1.7f, middle + Vector3.up * 1.2f, 60f);
            yield return Moment("fire_91_smoke_over_a_fence_from_behind");
            bomb.EndsAt = s.Now + 0.3;
            Time.captureDeltaTime = 0f;
            yield return Until(() => gc.Fires.Clouds.There == 0, 12f);
            PlaceCamera(gc, eye, middle + Vector3.up * 2.4f, 62f);
            foreach ((float where, string what) in new[] { (-3.4f, "fence"), (x - 1.5f, "brick_wall") })
            {
                gc.Fires.Blast(Ground(gc, at + new Vector3(where, 0f, 0f)), 6f);
                float done = 0f;
                foreach (float t in new[] { 0.2f, 0.8f, 2f, 5f })
                {
                    yield return Pass(t - done, t < 1f ? 0.0125f : 0.04f);
                    done = t;
                    yield return Moment($"fire_92_blast_by_a_{what}_{t:0.0}s");
                }
                Time.captureDeltaTime = 0f;
                yield return Until(() => gc.Fires.Clouds.There == 0, 25f);
            }

            // Ten bombs on one trigger and a blast among them: each keeps its place.
            var many = new List<Structure>();
            for (int i = 0; i < 10; i++) many.Add(GoesOff(gc, "smoke_bomb", Ground(gc, at + new Vector3(-13f + (i % 5) * 6.5f, 0f, -19f + (i / 5) * 9f))));
            PlaceCamera(gc, Ground(gc, at + new Vector3(0f, 0f, 11f)) + Vector3.up * 7f, at + new Vector3(0f, 1f, -13f), 62f);
            yield return Until(() => many.All(b => b.EndsAt >= 0.0), 6f);
            yield return Seconds(4f);
            gc.Fires.Blast(Ground(gc, at + new Vector3(3f, 0f, -14.5f)), 6f);
            yield return Seconds(1f);
            int there = gc.Fires.Clouds.There, least = there, most = there;
            for (int i = 0; i < 40; i++)
            {
                yield return null;
                least = Mathf.Min(least, gc.Fires.Clouds.There);
                most = Mathf.Max(most, gc.Fires.Clouds.There);
            }
            Check(least == 11 && most == 11, $"Ten bombs and a blast at once: {least} to {most} clouds over 40 frames, {gc.Fires.Clouds.InView} in view");
            yield return Moment("fire_93_many_clouds");
            yield return MeasureFrames("ten clouds and a blast in view", 4f);
            foreach (Structure b in many) b.EndsAt = s.Now + 0.3;
            yield return Until(() => gc.Fires.Clouds.There == 0, 25f);

            // By night: one fire before the smoke, one in it, one behind it.
            SkipTo(gc, 23.0);
            Vector3 cloud = at + new Vector3(0f, 0f, -14f);
            Structure[] fires = new[] { -6.8f, 0f, 7.4f }.Select((z, i) => SetDown(gc, "campfire", Ground(gc, cloud + new Vector3(-2.2f + i * 2.2f, 0f, z)), 0f)).ToArray();
            yield return Until(() => fires.All(f => gc.Sync.StructureViewOf(f.Id) != null), 8f);
            foreach (Structure f in fires) Burning(f, true);
            PlaceCamera(gc, Ground(gc, cloud + new Vector3(-0.6f, 0f, -11f)) + Vector3.up * 1.9f, cloud + new Vector3(0f, 0.9f, 0f), 60f);
            yield return Seconds(4f);
            yield return Moment("fire_94_three_fires_before_the_smoke_night");
            bomb = GoesOff(gc, "smoke_bomb", Ground(gc, cloud + new Vector3(0.8f, 0f, 1f)));
            yield return UntilOff(bomb);
            yield return Pass(6f, 0.04f);
            yield return Moment("fire_95_fires_before_in_and_behind_the_smoke_night");
            Time.captureDeltaTime = 0f;
            bomb.EndsAt = s.Now + 0.3;
            foreach (Structure f in fires) Burning(f, false);

            // Two metres from the wall of a house.
            StartingHome home = s.World.Home;
            PlacedPlan house = home != null ? NearbyBuildings(s.World, home).FirstOrDefault(b => b.Plan.Id == home.Plan) : null;
            if (house == null) yield break;
            SkipTo(gc, 14.5);
            yield return Visit(gc, home.Door.ToUnity(), home.Name);
            Vector3 centre = house.ToWorld(0f, 0f, 0).ToUnity(), best = Vector3.zero, way = Vector3.zero;
            float room = 0f;
            foreach (int side in new[] { 1, -1 })
            {
                Vector3 wall = house.ToWorld(side * house.Plan.Width * 0.5f, 0f, 0).ToUnity(), across = Flat(wall - centre).normalized;
                Vector3 p = Ground(gc, wall + across * 2f);
                float open = Physics.Raycast(p + Vector3.up * 1.2f, across, out RaycastHit hit, 14f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.distance : 14f;
                if (open <= room) continue;
                room = open;
                best = p;
                way = across;
            }
            Line($"Beside {home.Name}: {room:0.0} m of open ground");
            if (room < 4f) yield break;
            Vector3 past = Vector3.Cross(Vector3.up, way);
            PlaceCamera(gc, Ground(gc, best + way * Mathf.Min(room - 1f, 7f) + past * 6f) + Vector3.up * 1.8f, best + Vector3.up * 2.8f, 65f);
            yield return Seconds(2f);
            int glass = s.World.Windows.Values.Count(w => w.Broken);
            bomb = GoesOff(gc, "pipe_bomb", best);
            yield return UntilOff(bomb);
            int broken = s.World.Windows.Values.Count(w => w.Broken) - glass;
            Check(broken > 0, $"A blast two metres from {home.Name} breaks its windows: {broken} panes");
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
            float since = 0f;
            foreach (float t in new[] { 0.2f, 1f, 3f, 6f })
            {
                yield return Pass(t - since, t < 1f ? 0.0125f : 0.04f);
                since = t;
                yield return Moment($"fire_96_blast_by_a_house_{t:0.0}s");
            }
            Time.captureDeltaTime = 0f;
            yield return Until(() => gc.Fires.Clouds.There == 0, 25f);
            bomb = GoesOff(gc, "smoke_bomb", best);
            yield return UntilOff(bomb);
            yield return Pass(6f, 0.04f);
            yield return Moment("fire_97_smoke_by_a_house");
            Time.captureDeltaTime = 0f;
            Vec3 inside = house.ToWorld(Mathf.Sign(Vector3.Dot(way, house.ToWorld(1f, 0f, 0).ToUnity() - centre)) * (house.Plan.Width * 0.5f - 0.8f), 0f, 0);
            Line($"Just inside its wall: smoke {s.Devices.SmokeAt(inside)}");
            bomb.EndsAt = s.Now + 0.3;
            yield return Visit(gc, Conversions.FromWorld(_fireGround.Value), "open ground");
        }

        // ------------------------------------------------------------------ from the strategic view

        private IEnumerator FiresFromAbove(GameController gc, Vector3 at)
        {
            GameSession s = gc.Session;
            SkipTo(gc, 23.0);
            gc.Player.Teleport(Ground(gc, at + new Vector3(0f, 0f, -3f)));
            string[] kinds = { "campfire", FurnitureRules.PlacedBrazier, "campfire", "fireplace", "campfire" };
            var fires = new List<Structure>();
            for (int i = 0; i < kinds.Length; i++)
                fires.Add(SetDown(gc, kinds[i], Ground(gc, at + new Vector3(-10f + i * 5f, 0f, i % 2 * 6f)), 180f, kinds[i] == FurnitureRules.PlacedBrazier ? "fire_brazier" : ""));
            yield return Until(() => fires.All(f => gc.Sync.StructureViewOf(f.Id) != null), 10f);
            gc.SetTactical(true);
            gc.CameraRig.Tactical.Focus(at, 0f, 65f);
            yield return Seconds(4f);
            yield return MeasureFrames("the strategic view by night before the fires are lit", 3f);
            foreach (Structure f in fires) Burning(f, true);
            yield return Seconds(3f);
            yield return MeasureFrames("the strategic view by night with five fires", 3f);
            foreach (float far in new[] { 30f, 65f, 130f })
            {
                gc.CameraRig.Tactical.Focus(at, 0f, far);
                yield return Seconds(2f);
                int lit = gc.Fires.Lights.Shining;
                Check(lit >= Mathf.Min(fires.Count, gc.Fires.Lights.Places), $"From {far:0} m above {lit} of {fires.Count} fires light the ground");
                yield return Moment($"fire_98_fires_from_{far:0}m_above_night");
            }
            // Smoke is no wall round the strategic view, wherever the survivor stands.
            SkipTo(gc, 12.0);
            Structure bomb = GoesOff(gc, "smoke_bomb", Ground(gc, at + new Vector3(0f, 0f, -3f)));
            yield return UntilOff(bomb);
            yield return Pass(5f, 0.04f);
            gc.CameraRig.Tactical.Focus(at, 0f, 45f);
            yield return Pass(1.5f, 0.04f);
            yield return Moment("fire_99_smoke_from_above_day");
            Time.captureDeltaTime = 0f;
            bomb.EndsAt = s.Now + 0.3;
            gc.SetTactical(false);
            foreach (Structure f in fires) Burning(f, false);
            yield return Seconds(1.5f);
        }
    }
}
