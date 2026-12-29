using System;
using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's devices scene: a smoke bomb thrown from the hand pours out a cloud that chokes the survivor until a
    /// gas mask goes on (<see cref="BreatheSmoke"/>), a pipe bomb thrown past an
    /// infected blasts it, a flame trap set down with a sensor burns the infected that comes to
    /// a noise over it, and a noise maker set down is set off by a radio trigger held out.
    /// </summary>
    public sealed partial class AutoTour
    {
        private IEnumerator DevicesScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            int hotbarBefore = s.Player.SelectedHotbar;
            RemoveZombies(gc);
            OpenGround(gc, town.Site, out Vector3 spot, out Vector3 forward);
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            StandAndLook(gc, spot, spot + forward * 10f);
            yield return Seconds(0.8f);
            int hand = PlayerState.HotbarSize - 1;
            bool thrown = false;

            // A smoke bomb from the hand: it lands, and after its fuse pours out a cloud the infected cannot see through.
            Vector3 smokeAt = Ground(gc, spot + forward * 9f - side * 2f);
            yield return ThrowFromHand(gc, "smoke_bomb", smokeAt, hand, ok => thrown = ok);
            Structure smoke = LatestDevice(s, "smoke_bomb");
            float start = Time.realtimeSinceStartup;
            while (smoke != null && smoke.EndsAt < 0.0 && Time.realtimeSinceStartup - start < P(6f)) yield return null;
            yield return Seconds(2.5f);
            Vector3 across = side * 3f;
            bool hides = smoke != null && smoke.EndsAt >= 0.0 &&
                         s.Devices.Obscures((smokeAt + across).ToSim(), (smokeAt - across).ToSim());
            StandAndLook(gc, spot - forward * 2f - side * 4f, smokeAt + Vector3.up * 1.2f);
            yield return Seconds(0.4f);
            yield return Capture("20s_a_smoke_bomb");
            Check(thrown && hides, $"Threw a smoke bomb from the hand: it lay {Vector3.Distance(Flat(spot), Flat(smokeAt)):0} m away and then poured out smoke the infected cannot see through");
            yield return BreatheSmoke(gc, smoke, smokeAt, forward);
            StandAndLook(gc, spot, spot + forward * 10f);
            RemoveDevices(s);
            // Its smoke hangs about for half a minute more and would hide the blast.
            Time.timeScale = 3f;
            yield return Until(() => gc.Fires.Clouds.There == 0, 20f);
            Time.timeScale = 1f;

            // A pipe bomb thrown past an infected that has its back turned lands at its feet, and the blast kills it. The tour
            // cuts the fuse short so the blast finds it near where it stands: whether it would have stayed to look or turned to
            // a colonist working nearby is the infected's business (DeviceTests cover the lure), and a bomb at its feet still
            // kills it a step or two away (the blast falls off over its radius). Spawned, it would set off on a wander within
            // seconds; it stands idle until the blast instead, unless it hears something and goes to see (a colonist at work),
            // so the bomb is thrown at its feet where it is when the throw goes.
            Vector3 zAt = Ground(gc, spot + forward * 13f + side * 3f);
            ZombieState z = s.Zombies.Spawn(zAt.ToSim(), "wanderer", s.Rng);
            z.Yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            z.IdleTimer = 30f;
            yield return Seconds(0.5f);
            Vector3 bombAt = Ground(gc, z.Position.ToUnity() + forward * 0.5f);
            yield return ThrowFromHand(gc, "pipe_bomb", bombAt, hand, ok => thrown = ok);
            Structure bomb = LatestDevice(s, "pipe_bomb");
            bool lit = bomb != null && bomb.FuseAt >= 0.0;
            if (lit) bomb.FuseAt = Math.Min(bomb.FuseAt, s.Now + 0.15);
            StandAndLook(gc, spot - side * 3f, bombAt + Vector3.up * 0.8f);
            start = Time.realtimeSinceStartup;
            while (bomb != null && bomb.EndsAt < 0.0 && Time.realtimeSinceStartup - start < P(4f)) yield return null;
            float blastDistance = bomb != null ? Vec3.Distance(z.Position, bomb.Position) : -1f;
            yield return Seconds(0.12f);
            yield return Capture("20t_a_pipe_bomb_goes_off");
            yield return Seconds(1f);
            Check(thrown && lit && bomb != null && bomb.EndsAt >= 0.0 && z.IsDead,
                $"Threw a pipe bomb by an infected with its back turned, its fuse burning: the blast {(z.IsDead ? "killed it" : $"left it at {z.Health:0} health")} {blastDistance:0.0} m away, survivor health {s.Player.Vitals.Health:0}");
            RemoveZombies(gc);
            RemoveDevices(s);

            // A flame trap set down with a sensor: it arms, and the infected that comes to a noise over it walks into its flames.
            // The trap goes on the open line ahead (OpenGround keeps it clear of trees: one set down 2 m off it, by a pine, left
            // its infected stuck short of the sensor until it turned round, found the survivor and killed them). The infected
            // starts a few steps short of the trap, facing it, with its back to the survivor, and the noise is made a few steps
            // beyond the trap so its way there crosses the sensor. One that sees someone first (a colonist at work ahead) and
            // turns on them is taken away before it kills, and another is sent, up to three; the check says how many turned.
            Grant(bag, "flame_trap_sensor", 1);
            Vector3 trapAt = Ground(gc, spot + forward * 8f);
            OpResult set = gc.Build.FromItemAt(s.Content.Building(DeviceRules.PlacedDevice), SlotOf(bag, "flame_trap_sensor"), trapAt, 0f, out Structure trap);
            StandAndLook(gc, Ground(gc, trapAt - forward * 28f - side * 2f), trapAt + Vector3.up * 0.8f);
            yield return Seconds(DeviceRules.ArmSeconds + 0.5f);
            Vec3 trapLure = Ground(gc, trapAt + forward * 3f).ToSim(), walkerFrom = default;
            ZombieState walker = null;
            string turned = "", ended = "";
            for (int attempt = 0; attempt < 3 && trap != null && trap.EndsAt < 0.0; attempt++)
            {
                if (attempt > 0) yield return Seconds(2f);
                walker = s.Zombies.Spawn(Ground(gc, trapAt - forward * (DeviceRules.SensorRange + 0.8f)).ToSim(), "wanderer", s.Rng);
                walker.Yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
                walkerFrom = walker.Position;
                bool tookAway = false;
                double luredAt = double.MinValue;
                start = Time.realtimeSinceStartup;
                while (trap.EndsAt < 0.0 && Time.realtimeSinceStartup - start < P(20f))
                {
                    if (walker.Mode == ZombieMode.Chase || walker.Mode == ZombieMode.Attack)
                    {
                        turned += $"; one turned to {walker.Mode} {Vec3.DistanceXZ(walker.Position, trap.Position):0.0} m from the trap and was taken away";
                        RemoveZombies(gc);
                        tookAway = true;
                        break;
                    }
                    // The noise keeps going, as a racket left running would: a heard noise lasts 1.5 s of game time.
                    if (!walker.IsDead && s.Now - luredAt >= 1.0)
                    {
                        s.EmitNoise(trapLure, 20f, "tour");
                        luredAt = s.Now;
                    }
                    yield return null;
                }
                if (!tookAway) break;
            }
            if (trap != null && trap.EndsAt < 0.0)
                ended = walker == null ? "" : $"; the last ended {walker.Mode}, {Vec3.DistanceXZ(walkerFrom, walker.Position):0.0} m from where it started and {Vec3.DistanceXZ(walker.Position, trap.Position):0.0} m from the trap, its agent on the NavMesh: {gc.Sync.ZombieViewOf(walker.Id)?.OnNavMesh}";
            yield return Seconds(1.5f);
            yield return Capture("20u_a_flame_trap_burning");
            float burnt = walker?.Health ?? 0f;
            yield return Seconds(2f);
            Check(set.Ok && trap != null && trap.EndsAt >= 0.0 && walker != null && (walker.IsDead || walker.Health < burnt || walker.Health < 60f),
                $"Set down a flame trap with a sensor: the infected that came to a noise over it set it off and burned ({(walker == null ? "none sent" : walker.IsDead ? "dead" : $"{walker.Health:0} health")}{turned}{ended}){(set.Ok ? "" : " (" + set.Message + ")")}; survivor health {s.Player.Vitals.Health:0}");
            RemoveZombies(gc);

            // The flames put out with a fire extinguisher: the survivor faces them, points it and squeezes.
            Grant(bag, "extinguisher", 1);
            bool pointed = false, putOut = false;
            OpResult spray = OpResult.Fail("none", "the flame trap was not burning");
            if (trap != null && trap.EndsAt > s.Now)
            {
                Vector3 flames = trap.Position.ToUnity();
                StandAndLook(gc, flames - forward * 2.6f - side * 1.2f, flames + Vector3.up * 0.2f);
                yield return Seconds(0.2f);
                gc.Player.FaceAim(1f);
                yield return Seconds(0.8f);
                // From the side: from behind, the body hides the extinguisher and the jet.
                Vector3 me = gc.Player.transform.position, between = Vector3.Lerp(me, flames, 0.45f) + Vector3.up * 0.7f;
                var brain = gc.CameraRig.Camera.GetComponent<Unity.Cinemachine.CinemachineBrain>();
                brain.enabled = false;
                PlaceCamera(gc, EyeFor(gc, between, new[] { me + Vector3.up * 1.2f, flames + Vector3.up * 0.3f }, 4.2f, 1.5f, Bearing(flames - me) + 80f, 55f, out _), between, 55f);
                // Straight out of the backpack, with another place of the hotbar chosen.
                int slot = SlotOf(bag, "extinguisher");
                s.SelectHotbar(slot == 7 ? 0 : 7);
                s.Player.NextActionTime = 0;
                spray = gc.Extinguish(slot);
                yield return null;
                pointed = gc.Player.Rig.Action == BodyAction.Reach;
                // While the powder flies.
                yield return UntilContact(gc, BodyAction.Reach);
                yield return new WaitForSeconds(0.15f);
                yield return Still("20v_flames_put_out_with_an_extinguisher");
                yield return new WaitForSeconds(0.5f);
                string sprayed = s.Content.Items.Get("extinguisher").Name;
                Check(gc.Player.Rig.Action == BodyAction.Reach && gc.Ui.Hud.InHandLine.Contains(sprayed), $"The extinguisher is in the hand for as long as powder comes out of it: \"{gc.Ui.Hud.InHandLine}\"");
                brain.enabled = true;
                start = Time.realtimeSinceStartup;
                while (trap.EndsAt > s.Now && Time.realtimeSinceStartup - start < P(3f)) yield return null;
                yield return Seconds(1f);
                putOut = trap.EndsAt <= s.Now;
            }
            Check(spray.Ok && pointed && putOut,
                $"Put out the flame trap's fire with a fire extinguisher pointed at it{(spray.Ok ? "" : " (" + spray.Message + ")")}");
            bag.TryRemove("extinguisher", 1);
            RemoveDevices(s);

            // A noise maker set down (within arm's reach of where it goes), then set off from 20 m with a radio trigger held out.
            Grant(bag, "noise_trap_remote", 1);
            Vector3 lureAt = Ground(gc, spot + forward * 20f);
            StandAndLook(gc, lureAt - forward * 2f, lureAt);
            yield return Seconds(0.3f);
            OpResult lureSet = gc.Build.FromItemAt(s.Content.Building(DeviceRules.PlacedDevice), SlotOf(bag, "noise_trap_remote"), lureAt, 0f, out Structure lure);
            StandAndLook(gc, spot, lureAt);
            Grant(bag, DeviceRules.RadioTrigger, 1);
            yield return Seconds(0.5f);
            s.Player.NextActionTime = 0;
            OpResult click = gc.SetOffDevices(SlotOf(bag, DeviceRules.RadioTrigger));
            yield return null;
            bool held = gc.Player.Rig.Action == BodyAction.Reach;
            start = Time.realtimeSinceStartup;
            while (lure != null && lure.EndsAt < 0.0 && Time.realtimeSinceStartup - start < P(3f)) yield return null;
            bool heard = false;
            foreach (NoiseEvent n in s.Zombies.Noise.Events) heard |= n.Source == "device";
            Check(lureSet.Ok && click.Ok && held && lure != null && lure.EndsAt >= 0.0 && heard,
                $"Set off a noise maker {Vector3.Distance(Flat(spot), Flat(lureAt)):0} m away with a radio trigger held out: a racket the infected hear {s.Content.Items.Get("noise_trap_remote").Device.Radius:0} m away" +
                (lureSet.Ok ? "" : " (setting it down: " + lureSet.Message + ")") + (click.Ok ? "" : " (the trigger: " + click.Message + ")") + (held ? "" : " (the arm was not held out)"));
            yield return Seconds(0.5f);
            RemoveDevices(s);
            bag.TryRemove(DeviceRules.RadioTrigger, 1);

            // An alarm clock set down: it rings when its time is up (the tour sets it to ring at once), a lure for the
            // infected, stops, and is picked up to be set again.
            Grant(bag, "alarm_clock", 1);
            Vector3 clockAt = Ground(gc, spot + forward * 1.6f + side * 0.5f);
            OpResult clockSet = gc.Build.FromItemAt(s.Content.Building(DeviceRules.PlacedDevice), SlotOf(bag, "alarm_clock"), clockAt, 0f, out Structure clock);
            bool wound = clock != null && clock.FuseAt >= 0.0;
            if (wound) clock.FuseAt = s.Now + 0.5;
            // Stood back and aiming just to its left once the camera has followed: the clock sits right of the crosshair,
            // above the prompt and clear of the survivor, who is drawn left of it.
            StandAndLook(gc, clockAt - forward * 2.6f, clockAt);
            yield return null;
            AimAt(gc, clockAt - side * 0.5f);
            start = Time.realtimeSinceStartup;
            while (clock != null && clock.EndsAt < 0.0 && Time.realtimeSinceStartup - start < P(4f)) yield return null;
            bool rang = clock != null && clock.EndsAt >= 0.0;
            bool lured = false;
            foreach (NoiseEvent n in s.Zombies.Noise.Events) lured |= n.Source == "device";
            yield return Seconds(0.3f);
            Vector3 onScreen = gc.CameraRig.Camera.WorldToViewportPoint(clockAt + Vector3.up * 0.06f);
            Line($"The alarm clock is drawn at {onScreen.x * 100f:0} % across and {onScreen.y * 100f:0} % up the capture, {onScreen.z:0.0} m off");
            yield return Capture("20w_an_alarm_clock_ringing");
            if (rang) clock.EndsAt = s.Now + 0.3;
            start = Time.realtimeSinceStartup;
            while (clock != null && clock.EndsAt >= 0.0 && Time.realtimeSinceStartup - start < P(3f)) yield return null;
            bool waits = clock != null && s.World.Structures.ContainsKey(clock.Id) && clock.EndsAt < 0.0;
            OpResult picked = waits ? s.Demolish(clock.Id) : OpResult.Fail("gone", "it was gone");
            Check(clockSet.Ok && wound && rang && lured && waits && picked.Ok && bag.Count("alarm_clock") == 1,
                $"Set down an alarm clock: it rang, a lure for the infected, stopped, and was picked up to set again{(picked.Ok ? "" : " (" + picked.Message + ")")}");
            bag.TryRemove("alarm_clock", 1);
            RemoveDevices(s);

            // A photograph: the camera raised to the eye, the shutter and its flash at the contact moment, a print to keep.
            Grant(bag, "camera", 1);
            int prints = bag.Count(CameraRules.Photo);
            StandAndLook(gc, spot, spot + forward * 10f + Vector3.up * 1.2f);
            yield return Seconds(0.3f);
            s.Player.NextActionTime = 0;
            OpResult shot = gc.TakePhoto(SlotOf(bag, "camera"));
            yield return null;
            bool raised = gc.Player.Rig.Action == BodyAction.Reach;
            yield return Seconds(0.2f);
            yield return Capture("20x_a_photograph_taken");
            start = Time.realtimeSinceStartup;
            while (bag.Count(CameraRules.Photo) == prints && Time.realtimeSinceStartup - start < P(3f)) yield return null;
            ItemDefinition cam = s.Content.Items.Get("camera");
            int left = SlotOf(bag, "camera") >= 0 ? CameraRules.ShotsLeft(cam, bag.GetSlot(SlotOf(bag, "camera"))) : -1;
            Check(shot.Ok && raised && bag.Count(CameraRules.Photo) == prints + 1 && left == cam.Camera.Shots - 1,
                $"Took a photograph with a camera raised to the eye: a print to keep, {left} shots left on the roll{(shot.Ok ? "" : " (" + shot.Message + ")")}");
            bag.TryRemove("camera", 1);
            bag.TryRemove(CameraRules.Photo, bag.Count(CameraRules.Photo) - prints);
            s.Player.SelectedHotbar = hotbarBefore;
        }

        /// <summary>Grants <paramref name="itemId"/> into the hand slot and throws it at <paramref name="landing"/>, the arm swung.</summary>
        private IEnumerator ThrowFromHand(GameController gc, string itemId, Vector3 landing, int hand, Action<bool> done)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            Grant(bag, itemId, 1);
            int at = SlotOf(bag, itemId);
            if (at >= 0 && at != hand) bag.MoveSlot(at, hand);
            s.Player.SelectedHotbar = hand;
            s.Player.NextActionTime = 0;
            AimAt(gc, landing);
            yield return null;
            gc.ThrowHeldAt(landing);
            yield return null;
            bool arm = gc.Player.Rig.Action == BodyAction.Throw;
            float start = Time.realtimeSinceStartup;
            while (bag.Count(itemId) > 0 && Time.realtimeSinceStartup - start < P(4f)) yield return null;
            done(arm && bag.Count(itemId) == 0);
        }

        private static Structure LatestDevice(GameSession s, string itemId)
        {
            Structure last = null;
            foreach (Structure st in s.World.Structures.Values)
                if (st.DefId == DeviceRules.PlacedDevice && st.SourceItem == itemId && (last == null || st.Id.Value > last.Id.Value)) last = st;
            return last;
        }

        /// <summary>Takes away the devices still lying about or burning, so the next scene starts clear.</summary>
        private static void RemoveDevices(GameSession s)
        {
            var ids = new List<Structure>();
            foreach (Structure st in s.World.Structures.Values)
                if (st.DefId == DeviceRules.PlacedDevice) ids.Add(st);
            foreach (Structure st in ids)
            {
                s.World.RemoveStructure(st.Id);
                s.Events.Publish(new BuildingRemoved(st.Id, st.DefId, "tour"));
            }
        }
    }
}
