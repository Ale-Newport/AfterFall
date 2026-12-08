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
    /// The scripted tour's devices scene: a smoke bomb thrown from the hand pours out a cloud, a pipe bomb thrown by an
    /// infected draws it to the landing and blasts it, a flame trap set down with a sensor burns the infected that comes to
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
            StandAndLook(gc, spot - forward * 2f + side * 4f, smokeAt + Vector3.up * 1.2f);
            yield return Seconds(0.4f);
            yield return Capture("20s_a_smoke_bomb");
            Check(thrown && hides, $"Threw a smoke bomb from the hand: it lay {Vector3.Distance(Flat(spot), Flat(smokeAt)):0} m away and then poured out smoke the infected cannot see through");
            StandAndLook(gc, spot, spot + forward * 10f);
            RemoveDevices(s);

            // A pipe bomb thrown by an infected that has its back turned: it goes to look where it landed, and the blast kills it.
            Vector3 zAt = Ground(gc, spot + forward * 13f + side * 3f);
            ZombieState z = s.Zombies.Spawn(zAt.ToSim(), "wanderer", s.Rng);
            z.Yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            yield return Seconds(0.5f);
            Vector3 bombAt = Ground(gc, zAt - forward * 1.2f);
            yield return ThrowFromHand(gc, "pipe_bomb", bombAt, hand, ok => thrown = ok);
            Structure bomb = LatestDevice(s, "pipe_bomb");
            StandAndLook(gc, spot - side * 3f, bombAt + Vector3.up * 0.8f);
            start = Time.realtimeSinceStartup;
            while (bomb != null && bomb.EndsAt < 0.0 && Time.realtimeSinceStartup - start < P(8f)) yield return null;
            yield return Seconds(0.12f);
            yield return Capture("20t_a_pipe_bomb_goes_off");
            yield return Seconds(1f);
            Check(thrown && bomb != null && bomb.EndsAt >= 0.0 && z.IsDead,
                $"Threw a pipe bomb by an infected with its back turned: it went to look and the blast {(z.IsDead ? "killed it" : $"left it at {z.Health:0} health")}, survivor health {s.Player.Vitals.Health:0}");
            RemoveZombies(gc);
            RemoveDevices(s);

            // A flame trap set down with a sensor: it arms, and the infected that comes to a noise over it walks into its flames.
            Grant(bag, "flame_trap_sensor", 1);
            Vector3 trapAt = Ground(gc, spot + forward * 8f + side * 2f);
            OpResult set = gc.Build.FromItemAt(s.Content.Building(DeviceRules.PlacedDevice), SlotOf(bag, "flame_trap_sensor"), trapAt, 0f, out Structure trap);
            yield return Seconds(DeviceRules.ArmSeconds + 0.5f);
            ZombieState walker = s.Zombies.Spawn(Ground(gc, trapAt + forward * 9f).ToSim(), "wanderer", s.Rng);
            walker.Yaw = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            if (trap != null) s.EmitNoise(trap.Position, 20f, "tour");
            StandAndLook(gc, spot - forward * 3f - side * 3f, trapAt + Vector3.up * 0.8f);
            start = Time.realtimeSinceStartup;
            while (trap != null && trap.EndsAt < 0.0 && Time.realtimeSinceStartup - start < P(20f))
            {
                if (walker.Mode != ZombieMode.Investigate && walker.Mode != ZombieMode.Search && !walker.IsDead) s.EmitNoise(trap.Position, 20f, "tour");
                yield return null;
            }
            yield return Seconds(1.5f);
            yield return Capture("20u_a_flame_trap_burning");
            float burnt = walker.Health;
            yield return Seconds(2f);
            Check(set.Ok && trap != null && trap.EndsAt >= 0.0 && (walker.IsDead || walker.Health < burnt || walker.Health < 60f),
                $"Set down a flame trap with a sensor: the infected that came to a noise over it set it off and burned ({(walker.IsDead ? "dead" : $"{walker.Health:0} health")}){(set.Ok ? "" : " (" + set.Message + ")")}");
            RemoveZombies(gc);
            RemoveDevices(s);

            // A noise maker set down, set off from 20 m with a radio trigger held out.
            Grant(bag, "noise_trap_remote", 1);
            Vector3 lureAt = Ground(gc, spot + forward * 20f);
            OpResult lureSet = gc.Build.FromItemAt(s.Content.Building(DeviceRules.PlacedDevice), SlotOf(bag, "noise_trap_remote"), lureAt, 0f, out Structure lure);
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
                $"Set off a noise maker {Vector3.Distance(Flat(spot), Flat(lureAt)):0} m away with a radio trigger held out: a racket the infected hear {s.Content.Items.Get("noise_trap_remote").Device.Radius:0} m away");
            yield return Seconds(0.5f);
            RemoveDevices(s);
            bag.TryRemove(DeviceRules.RadioTrigger, 1);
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
