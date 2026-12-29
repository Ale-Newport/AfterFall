using System.Collections;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The scripted tour's gear scene: a torch switched on in the dark, a pistol loaded by hand and fired at an infected.</summary>
    public sealed partial class AutoTour
    {
        private IEnumerator GearScene(GameController gc, Settlement town)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            int hotbarBefore = s.Player.SelectedHotbar;
            RemoveZombies(gc);
            SkipTo(gc, 22.5);
            OpenGround(gc, town.Site, out Vector3 spot, out Vector3 forward);
            Vector3 ahead = spot + forward * 10f;
            StandAndLook(gc, spot, ahead);
            yield return Seconds(1f);

            // A battery torch in the dark: the light key switches it on.
            Grant(bag, "flash_light_angle_head", 1);
            float dark = s.LightRadius;
            gc.ToggleCarriedLight();
            yield return Seconds(0.8f);
            Check(dark == 0f && s.LightRadius > 0f && gc.CarriedLight.Active,
                $"A torch switched on at night lights {s.LightRadius:0} m around the survivor (shown {gc.CarriedLight.Active}, {gc.CarriedLight.Range:0} m)");
            yield return Capture("23_torch_at_night");

            // A pistol: equipped, loaded by hand from a magazine (R), then fired at an infected coming out of the dark.
            Grant(bag, "pistol", 1);
            Grant(bag, "pistol_magazine", 1);
            Grant(bag, "9mm_rounds", 20);
            int gun = -1;
            for (int i = 0; i < bag.SlotCount && gun < 0; i++) if (bag.GetSlot(i).ItemId == "pistol") gun = i;
            // Into the last hotbar slot (swapping out whatever is there) and in hand.
            int hand = PlayerState.HotbarSize - 1;
            if (gun >= 0 && gun != hand) bag.MoveSlot(gun, hand);
            OpResult held = s.UseItem(hand);
            OpResult reload = gc.Reload();
            yield return UntilContact(gc, BodyAction.Reload);
            yield return Seconds(0.6f);
            ItemStack pistol = s.Player.EquippedStack;
            Check(held.Ok && reload.Ok && s.HeldFirearmLoaded, $"The pistol is equipped and loaded by hand ({FirearmRules.Describe(s.HeldFirearm, pistol, s.Content.Items)}; {reload.Message}{held.Message})");

            ZombieState z = s.Zombies.Spawn(Ground(gc, spot + forward * 11f + Vector3.Cross(Vector3.up, forward) * 0.6f).ToSim(), "wanderer", s.Rng);
            int fired = gc.ShotsFired, heard = 0;
            bool captured = false;
            float start = Time.realtimeSinceStartup;
            while (!z.IsDead && Time.realtimeSinceStartup - start < P(15f) && gc.ShotsFired - fired < 14)
            {
                AimAt(gc, z.Position.ToUnity() + Vector3.up * 1.2f);
                yield return null;
                if (s.Now < s.Player.NextActionTime || gc.Player.Rig.Action == BodyAction.Shoot) continue;
                if (!s.HeldFirearmLoaded) gc.Reload();
                else gc.ShootHeld();
                if (!captured)
                {
                    yield return UntilContact(gc, BodyAction.Shoot);
                    yield return null;
                    yield return Capture("23b_pistol_shot");
                    heard = s.Zombies.Noise.Events.Count(e => e.Source == "gunshot");
                    captured = true;
                }
            }
            float noise = s.HeldShotStats.Noise;
            Check(z.IsDead && heard > 0, $"Shot an infected with the pistol by torchlight: {gc.ShotsFired - fired} shots, " +
                $"{FirearmRules.Describe(s.HeldFirearm, s.Player.EquippedStack, s.Content.Items)} left, heard {noise:0} m away, survivor health {s.Player.Vitals.Health:0}");
            yield return Seconds(0.5f);
            yield return Capture("23c_infected_down");

            gc.ToggleCarriedLight();
            yield return null;
            yield return null;
            Check(s.LightRadius == 0f && !gc.CarriedLight.Active, $"The light key switches the torch off again (lights {s.LightRadius:0} m, shown {gc.CarriedLight.Active})");
            RemoveZombies(gc);
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;

            // Put the backpack back as it was for the scenes after this one: the gear goes, the swapped item returns.
            bag.TakeFromSlot(hand, 1);
            if (gun >= 0 && gun != hand && !bag.GetSlot(gun).IsEmpty) bag.MoveSlot(gun, hand);
            for (int i = 0; i < bag.SlotCount; i++)
            {
                ItemStack st = bag.GetSlot(i);
                if (!st.IsEmpty && (st.ItemId == "pistol" || st.ItemId == "pistol_magazine" || st.ItemId == "9mm_rounds" || st.ItemId == "flash_light_angle_head"))
                    bag.TakeFromSlot(i, st.Quantity);
            }
            s.SelectHotbar(hotbarBefore);
        }

        /// <summary>
        /// A spot 14–30 m from <paramref name="center"/> with nothing (trees, props, buildings) within 4 m behind it, where
        /// the camera is, or 14 m ahead along <paramref name="forward"/>, so the scene is seen and shot in the open. Where a sack or
        /// a bed of an earlier scene lies, nothing can be set down: such a place is only taken when there is no other, and rather
        /// one where it lies ahead than one where it lies behind, where most scenes set their pieces down.
        /// </summary>
        private static void OpenGround(GameController gc, Vector3 center, out Vector3 spot, out Vector3 forward)
        {
            int blockers = Layers.Mask(Layers.Resource, Layers.Prop, Layers.Structure, Layers.Vehicle);
            for (int pass = 0; pass < 3; pass++)
            for (float r = 14f; r <= 30f; r += 4f)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    Vector3 p = Ground(gc, center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
                    Vector3 f = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); // facing away from the base
                    if (Physics.CheckSphere(p - f * 3f + Vector3.up * 2f, 4f, blockers, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.SphereCast(p + Vector3.up * 1.2f, 1.2f, f, out _, 14f, blockers, QueryTriggerInteraction.Ignore)) continue;
                    if (Mathf.Abs(gc.GroundHeight(p + f * 11f) - p.y) > 2f) continue;
                    if (pass < 2 && LeftLying(gc, p - f * 3f, 4f) || pass == 0 && LeftLying(gc, p + f * 2.5f, 4f)) continue;
                    spot = p;
                    forward = f;
                    return;
                }
            spot = FreeSpotNear(gc, center + new Vector3(-16f, 0f, 14f), 0f);
            forward = Vector3.forward;
        }

        /// <summary>Whether a sack, or anything that was set up, lies within <paramref name="radius"/> of a place.</summary>
        private static bool LeftLying(GameController gc, Vector3 place, float radius)
        {
            WorldState w = gc.Session.World;
            Vec3 p = place.ToSim();
            foreach (WorldDrop d in w.Drops.Values)
                if (Vec3.DistanceXZ(d.Position, p) < radius) return true;
            foreach (Structure s in w.StructuresNear(p, radius))
                if (gc.Session.Content.Building(s.DefId)?.Category != BuildingCategory.WorldProp && Vec3.DistanceXZ(s.Position, p) < radius) return true;
            return false;
        }

        /// <summary>Turns the camera so the crosshair is on <paramref name="target"/>.</summary>
        private static void AimAt(GameController gc, Vector3 target)
        {
            Vector3 d = target - gc.CameraRig.ViewTransform.position;
            gc.CameraRig.Look(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
        }
    }
}
