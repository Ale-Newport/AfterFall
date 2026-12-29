using System;
using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.AI;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The scripted tour's fight (<c>-afterfall-tour-scene combat</c>): a blow with a weapon of each class, a shove, one on the
    /// ground and the stamp that ends it, a takedown from behind, an infected's own blow, shots, and one pushed down a slope,
    /// seen from the side.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterCombatScenes()
        {
            _scenes["combat"] = CombatScene;
            _scenes["in_hand"] = InHandScene;
        }

        /// <summary>A weapon of each class and the name of its picture.</summary>
        private static readonly string[] FightWeapons = { "", "hunting_knife", "machete", "metal_axe", "lead_pipe", "baseball_bat", "spear_crafted", "sledgehammer" };

        private IEnumerator CombatScene(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            RemoveZombies(gc);
            SkipTo(gc, 10.0);
            OpenGround(gc, gc.Player.transform.position, out Vector3 spot, out Vector3 forward);
            StandAndLook(gc, spot, spot + forward * 10f);
            yield return Seconds(1f);

            var side = new GameObject("Tour side camera").AddComponent<Camera>();
            side.CopyFrom(gc.CameraRig.Camera);
            side.fieldOfView = 42f;
            side.depth = gc.CameraRig.Camera.depth + 1f;
            CameraSetup.EnablePostProcessing(side);
            side.enabled = false;
            try
            {
                int shots = 0;
                for (int i = 0; i < FightWeapons.Length; i++)
                {
                    string weapon = FightWeapons[i], name = weapon.Length > 0 ? weapon : "bare hands";
                    TakeInHand(s, weapon, default);
                    ZombieState z = null;
                    yield return Foe(gc, spot + forward * 1.25f, spot, v => z = v);
                    LookFromTheSide(side, spot + forward * 0.6f, forward, 3.1f, 1.2f);
                    BodyAction swing = gc.AttackFor(s.EquippedItem);
                    bool swung = gc.SwingHeld(false);
                    yield return UntilContact(gc, swing);
                    if (swing == BodyAction.Punch) Check(gc.Player.Rig.WristBend(!gc.Player.Rig.Backhand) < 25f, $"The fist strikes with a straight wrist ({gc.Player.Rig.WristBend(!gc.Player.Rig.Backhand):0} degrees)");
                    yield return Still($"combat_{++shots:00}_{(weapon.Length > 0 ? weapon : "punch")}");
                    if (weapon == "metal_axe")
                    {
                        // The moment after: what flies from it.
                        yield return Seconds(0.09f);
                        yield return Still($"combat_{shots:00}_{weapon}_after");
                    }
                    yield return Until(() => z.Health < MaxHealth(s, z) || z.IsDead, 2f);
                    Check(swung && (z.IsDead || z.Health < MaxHealth(s, z)), $"A blow with {name} ({swing}) lands: {z.Health:0} of {MaxHealth(s, z):0} health left{(z.IsDown ? ", knocked down" : "")}");
                    yield return Settle(gc);
                }
                Check(gc.Blood.SplatsShown > 0 || gc.Settings.Gore == Gore.Off, $"Blood is left where they were hit ({gc.Blood.SplatsShown} splats)");

                yield return ShoveScene(gc, side, spot, forward);
                yield return BesideAnother(gc, side, spot, forward);
                yield return TakedownScene(gc, side, spot, forward);
                yield return BlowTakenScene(gc, side, spot, forward);
                yield return ShootingScene(gc, side, spot, forward);
                Vector3 street = gc.Player.transform.position.ToWorld();
                yield return SlopeScene(gc, side);
                // The scenes that follow start where the fight was.
                yield return Visit(gc, street.FromWorld(), "the street");
            }
            finally
            {
                Time.timeScale = 1f;
                gc.Player.ScriptedAim = false;
                if (gc.Player.IsCrouching) gc.Player.ToggleCrouch();
                UnityEngine.Object.Destroy(side.gameObject);
                bag.ClearAll();
                RemoveZombies(gc);
                s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
            }
        }

        private IEnumerator ShoveScene(GameController gc, Camera side, Vector3 spot, Vector3 forward)
        {
            GameSession s = gc.Session;
            TakeInHand(s, "metal_axe", default);
            ZombieState z = null;
            yield return Foe(gc, spot + forward * 1.1f, spot, v => z = v);
            LookFromTheSide(side, spot + forward * 0.6f, forward, 3.1f, 1.2f);
            Vec3 stood = z.Position;
            bool shoved = gc.ShoveAhead();
            yield return UntilContact(gc, BodyAction.Shove);
            HumanoidRig pushed = gc.Sync.ZombieViewOf(z.Id)?.Rig;
            Vector3 chest = pushed != null ? pushed.StruckAt(BodyAction.Shove, gc.Player.transform.position) : z.Position.ToUnity();
            float left = Vector3.Distance(gc.Player.Rig.GripPoint(false), chest), right = Vector3.Distance(gc.Player.Rig.GripPoint(true), chest);
            Check(left < 0.3f && right < 0.3f, $"Both hands are on its chest as it is pushed ({left:0.00} and {right:0.00} m from the middle of it)");
            Check(gc.Player.Rig.WristBend(true) < 60f, $"The wrist with the axe in the fist is not bent back for it ({gc.Player.Rig.WristBend(true):0} degrees)");
            yield return Still("combat_10_shove");
            yield return Seconds(0.5f);
            float back = Vec3.DistanceXZ(stood, z.Position);
            Check(shoved && back > 0.3f, $"A shove throws the infected back {back:0.0} m{(z.IsDown ? " and off its feet" : "")}");

            // On the ground for certain, then stamped on.
            z.Down = 0f;
            z.Stagger = z.StaggerClock = 0f;
            z.Staggers = 0;
            s.Zombies.Push(z.Id, s.Player.Position, new HitImpact { Kind = HitKind.Shove, Force = 0.6f, KnockdownChance = 1f, ByPlayer = true });
            yield return Seconds(1f);
            LookFromTheSide(side, z.Position.ToUnity(), forward, 3.1f, 0.9f);
            yield return Still("combat_11_knocked_down");
            Check(z.IsDown && gc.Sync.ZombieViewOf(z.Id)?.Rig.IsDown == true, $"It lies on the ground ({z.Down:0.0} s until it is up)");
            z.Down = Mathf.Max(z.Down, 6f);
            s.Player.Vitals.Stamina = s.Player.Vitals.MaxStamina;
            Vector3 lies = gc.Sync.ZombieViewOf(z.Id) != null ? gc.Sync.ZombieViewOf(z.Id).Rig.ChestPosition : z.Position.ToUnity();
            Vector3 beside = Ground(gc, lies - Vector3.Cross(Vector3.up, forward) * 0.7f);
            StandAndLook(gc, beside, lies);
            yield return Seconds(0.3f);
            float before = z.Health;
            bool stomped = gc.ShoveAhead();
            yield return UntilContact(gc, BodyAction.Stomp);
            yield return Still("combat_12_stomp");
            yield return Until(() => z.Health < before, 2f);
            Check(stomped && z.Health < before, $"Stamping on it takes {before - z.Health:0} of its {before:0} health");
            // The stamp costs its time after the foot is down again; a blow asked for before that is not begun.
            yield return Until(() => gc.Player.Rig.Action == BodyAction.None && s.Now >= s.Player.NextActionTime, 4f);
            StandAndLook(gc, beside, lies);
            if (!z.IsDead)
            {
                z.Down = Mathf.Max(z.Down, 6f);
                yield return null;
                Check(gc.SwingHeld(false), "The survivor's arms are free for the last blow");
                yield return UntilContact(gc, BodyAction.Overhead);
                yield return Still("combat_13_finisher");
                yield return Until(() => z.IsDead, 2f);
                Check(z.IsDead, $"A blow with the axe finishes it on the ground ({z.Health:0} health left)");
            }
            // The pool has spread by now. One still alive would be up again: it is the blow above that failed then.
            if (z.IsDead) yield return Seconds(8f);
            LookDownOn(side, lies, forward);
            yield return Still("combat_14_blood_on_the_ground");
            yield return Settle(gc);
            StandAndLook(gc, spot, spot + forward * 10f);
        }

        /// <summary>
        /// One knocked down where another lies dead comes down beside it, and is finished off there: at the last stamp it stays
        /// where it lies, under the boot.
        /// </summary>
        private IEnumerator BesideAnother(GameController gc, Camera side, Vector3 spot, Vector3 forward)
        {
            GameSession s = gc.Session;
            TakeInHand(s, "metal_axe", default);
            var flat = new HitImpact { Kind = HitKind.Shove, Force = 0.6f, KnockdownChance = 1f, ByPlayer = true };
            ZombieState dead = null, z = null;
            yield return Foe(gc, spot + forward * 1.4f, spot, v => dead = v);
            s.Zombies.Damage(dead.Id, 500f, s.Player.Position, new HitImpact { Kind = HitKind.Blunt, Force = 0.5f, ByPlayer = true });
            yield return Seconds(1.5f);
            yield return Foe(gc, dead.Position.ToUnity(), spot, v => z = v);
            z.Down = z.Stagger = z.StaggerClock = 0f;
            z.Staggers = 0;
            s.Zombies.Push(z.Id, s.Player.Position, flat);
            yield return Seconds(1.2f);
            float apart = Vec3.DistanceXZ(dead.Position, z.Position);
            Check(z.IsDown && apart > 0.4f, $"Knocked down where another lies, it comes down {apart:0.00} m beside it");
            z.Down = Mathf.Max(z.Down, 8f);
            z.Health = 1f;
            Vector3 lies = gc.Sync.ZombieViewOf(z.Id) != null ? gc.Sync.ZombieViewOf(z.Id).Rig.ChestPosition : z.Position.ToUnity();
            Vector3 away = Vector3.ProjectOnPlane(lies - (gc.Sync.ZombieViewOf(dead.Id) != null ? gc.Sync.ZombieViewOf(dead.Id).Rig.ChestPosition : dead.Position.ToUnity()), Vector3.up).normalized;
            StandAndLook(gc, Ground(gc, lies + away * 0.7f), lies);
            yield return Seconds(0.3f);
            LookDownOn(side, lies, -away);
            Vec3 lay = z.Position;
            ZombieView view = gc.Sync.ZombieViewOf(z.Id);
            Vector3 body = view != null ? view.transform.position : lies;
            Check(gc.ShoveAhead(), "The survivor's foot is free");
            yield return UntilContact(gc, BodyAction.Stomp);
            yield return Until(() => z.IsDead, 2f);
            yield return Seconds(0.12f);
            yield return Still("combat_15_finished_beside_another");
            yield return Seconds(1.2f);
            float slid = Mathf.Max(Vec3.DistanceXZ(lay, z.Position), view != null ? Flat(view.transform.position - body).magnitude : 0f);
            Check(z.IsDead && slid < 0.1f, $"Finished off with the boot, it lies where it lay ({slid:0.00} m away)");
            yield return Still("combat_16_where_it_lay");
            yield return Settle(gc);
            StandAndLook(gc, spot, spot + forward * 10f);
        }

        private IEnumerator TakedownScene(GameController gc, Camera side, Vector3 spot, Vector3 forward)
        {
            GameSession s = gc.Session;
            TakeInHand(s, "hunting_knife", default);
            if (!gc.Player.IsCrouching) gc.Player.ToggleCrouch();
            ZombieState z = null;
            yield return Foe(gc, spot + forward * 1.3f, spot + forward * 5f, v => z = v);
            LookFromTheSide(side, spot + forward * 0.8f, forward, 2.9f, 1.2f);
            z.Stagger = 0f;
            bool can = s.CanTakeDown(z.Id, out string why);
            bool taken = gc.TakeDown(z.Id);
            Check(can && taken, $"Crouched behind an infected that has not noticed: it can be taken down {why}");
            yield return Until(() => gc.Player.Rig.Action == BodyAction.Takedown && gc.Player.Rig.ActionProgress > 0.36f, 4f);
            yield return Still("combat_20_takedown");
            yield return UntilContact(gc, BodyAction.Takedown);
            yield return Still("combat_21_takedown_contact");
            yield return Until(() => z.IsDead, 3f);
            Check(z.IsDead, $"The takedown killed it ({z.Health:0} health left)");
            yield return Until(() => gc.Player.Rig.Action != BodyAction.Takedown, 2f);
            if (gc.Player.IsCrouching) gc.Player.ToggleCrouch();
            yield return Settle(gc);
            StandAndLook(gc, spot, spot + forward * 10f);
        }

        private IEnumerator BlowTakenScene(GameController gc, Camera side, Vector3 spot, Vector3 forward)
        {
            GameSession s = gc.Session;
            ZombieState z = null;
            yield return Foe(gc, spot + forward * 1.2f, spot, v => z = v);
            LookFromTheSide(side, spot + forward * 0.6f, forward, 3.1f, 1.2f);
            z.Stagger = 0f;
            // The blow itself is waited for, not the health: a wound that bleeds takes health as well.
            float taken = 0f;
            using IDisposable hurt = s.Events.Subscribe<PlayerDamaged>(e =>
            {
                if (e.From != null) taken += e.Amount;
            });
            yield return Until(() => z.WindUp > 0f || taken > 0f, 8f);
            bool announced = z.WindUp > 0f && taken <= 0f;
            yield return Until(() => z.WindUp < 0.15f, 2f);
            yield return Still("combat_30_infected_strikes");
            yield return Until(() => taken > 0f, 2f);
            Check(announced && taken > 0f, $"The infected raised its arms before its blow landed ({taken:0} damage)");
            side.enabled = false;
            // The display follows a moment after the blow.
            yield return Seconds(0.15f);
            yield return Capture("combat_31_hurt_from_ahead");
            yield return Settle(gc);
        }

        private IEnumerator ShootingScene(GameController gc, Camera side, Vector3 spot, Vector3 forward)
        {
            GameSession s = gc.Session;
            TakeInHand(s, "pistol", new ItemState(rounds: 7, magazine: s.Content.Items.Get("pistol").Firearm.Magazine));
            ZombieState z = null;
            yield return Foe(gc, spot + forward * 6f, spot, v => z = v);
            gc.Player.ScriptedAim = true;
            side.enabled = false;
            float wide = gc.CrosshairSpread;
            for (int i = 0; i < 20; i++)
            {
                AimAt(gc, z.Position.ToUnity() + Vector3.up * 1.6f);
                yield return Seconds(0.05f);
            }
            Vector3 barrel = gc.Player.Rig.Muzzle;
            Check(gc.AimingGun && gc.Player.Rig.GunRaised > 0.9f && gc.CrosshairSpread < wide, $"The pistol is aimed: shots stray {gc.CrosshairSpread:0.0} degrees instead of {wide:0.0}, barrel {barrel.y - gc.Player.transform.position.y:0.00} m up");
            yield return Capture("combat_40_pistol_aimed");
            LookFromTheSide(side, spot + forward * 0.4f, forward, 2.4f, 1.4f);
            yield return Still("combat_41_pistol_aimed_side");
            side.enabled = false;
            float health = z.Health;
            int fired = gc.ShotsFired;
            for (int i = 0; i < 4 && z.Health >= health; i++)
            {
                AimAt(gc, z.Position.ToUnity() + Vector3.up * 1.6f);
                yield return Until(() => s.Now >= s.Player.NextActionTime && gc.Player.Rig.Action != BodyAction.Shoot, 2f);
                int before = gc.ShotsFired;
                gc.ShootHeld();
                yield return Until(() => gc.ShotsFired > before, 2f);
                if (i == 0) yield return Capture("combat_42_pistol_shot");
            }
            Check(z.Health < health, $"{gc.ShotsFired - fired} aimed pistol shots took {health - z.Health:0} of its {health:0} health{(z.IsDead ? " and killed it" : "")}");
            yield return Settle(gc);

            TakeInHand(s, "shotgun", new ItemState(rounds: 2));
            yield return Foe(gc, spot + forward * 4f, spot, v => z = v);
            for (int i = 0; i < 20; i++)
            {
                AimAt(gc, z.Position.ToUnity() + Vector3.up * 1.2f);
                yield return Seconds(0.05f);
            }
            health = z.Health;
            LookFromTheSide(side, spot + forward * 2.4f, forward, 4.6f, 1.3f);
            fired = gc.ShotsFired;
            gc.ShootHeld();
            yield return Until(() => gc.ShotsFired > fired, 2f);
            yield return Still("combat_43_shotgun_hit");
            yield return null;
            Check(z.IsDead || z.Health < health, $"The shotgun took {health - z.Health:0} of its {health:0} health at 4 m{(z.IsDead ? " and killed it" : z.IsDown ? " and knocked it down" : "")}");
            gc.Player.ScriptedAim = false;
            yield return Settle(gc);

            // Too near to shoot: pushed off with the gun across.
            StandAndLook(gc, spot, spot + forward * 10f);
            s.Player.Vitals.Stamina = s.Player.Vitals.MaxStamina;
            yield return Foe(gc, spot + forward * 1.1f, spot, v => z = v);
            LookFromTheSide(side, spot + forward * 0.6f, forward, 3.1f, 1.2f);
            Vec3 stood = z.Position;
            bool shoved = gc.ShoveAhead();
            yield return UntilContact(gc, BodyAction.Shove);
            HumanoidRig pushed = gc.Sync.ZombieViewOf(z.Id)?.Rig;
            Vector3 chest = pushed != null ? pushed.StruckAt(BodyAction.Shove, gc.Player.transform.position) : z.Position.ToUnity();
            float left = Vector3.Distance(gc.Player.Rig.GripPoint(false), chest), right = Vector3.Distance(gc.Player.Rig.GripPoint(true), chest);
            Check(left < 0.35f && right < 0.35f, $"The shotgun lies across its chest as it is pushed (hands {left:0.00} and {right:0.00} m from the middle of it)");
            float bent = Mathf.Max(gc.Player.Rig.WristBend(false), gc.Player.Rig.WristBend(true));
            Check(bent < 45f, $"Neither wrist is bent back for it ({bent:0} degrees at most)");
            yield return Still("combat_44_shove_with_a_shotgun");
            yield return Seconds(0.5f);
            Check(shoved && Vec3.DistanceXZ(stood, z.Position) > 0.3f, $"A shove with the shotgun throws the infected back {Vec3.DistanceXZ(stood, z.Position):0.0} m");
            yield return Settle(gc);
        }

        /// <summary>One pushed off its feet on a hillside slides down and lies along the slope where it stops, and so does its hit volume.</summary>
        private IEnumerator SlopeScene(GameController gc, Camera side)
        {
            GameSession s = gc.Session;
            side.enabled = false;
            // Streets are level: the nearest bank can be a few hundred metres away.
            bool found = HillsideNear(gc, gc.Player.transform.position, 600f, 6f, false, out Vector3 at, out Vector3 down);
            if (found)
            {
                yield return Visit(gc, at, "the nearest slope");
                found = HillsideNear(gc, gc.Player.transform.position, 45f, 1.5f, true, out at, out down);
            }
            Check(found, "There is a free slope to push one down");
            if (!found) yield break;
            Vector3 above = Ground(gc, at - down * 1.1f);
            StandAndLook(gc, above, at + down * 4f);
            yield return Seconds(0.5f);
            ZombieState z = null;
            yield return Foe(gc, at, above, v => z = v);
            Vec3 stood = z.Position;
            s.Zombies.Push(z.Id, s.Player.Position, new HitImpact { Kind = HitKind.Shove, Force = 1f, KnockdownChance = 1f, ByPlayer = true });
            z.Down = Mathf.Max(z.Down, 8f);
            yield return Seconds(1.5f);
            HumanoidRig rig = gc.Sync.ZombieViewOf(z.Id)?.Rig;
            if (rig == null)
            {
                Check(false, "The one pushed down the slope has a body");
                yield break;
            }
            Vector3 chest = rig.ChestPosition, head = rig.HeadPosition, across = Vector3.Cross(Vector3.up, down);
            float chestOver = OverGround(chest), headOver = OverGround(head);
            Check(z.IsDown && chestOver > 0.03f && chestOver < 0.4f && headOver > 0.03f && headOver < 0.45f,
                $"Pushed {Vec3.DistanceXZ(stood, z.Position):0.0} m down a slope of {Slope(gc, z.Position.ToUnity(), down, 0f, 1.6f):0} degrees, it lies on it: chest {chestOver:0.00} m, head {headOver:0.00} m over the ground");
            Vector3 eye = EyeFor(gc, chest, 3.2f, 1.2f, Mathf.Atan2(across.x, across.z) * Mathf.Rad2Deg, 42f);
            bool struck = Physics.Raycast(eye, head - eye, out RaycastHit shot, 8f, Layers.SolidMask | Layers.Mask(Layers.Zombie), QueryTriggerInteraction.Ignore);
            Check(struck && shot.collider.gameObject.layer == Layers.Zombie && (shot.point - head).magnitude < 0.35f, "What is aimed at its head from the side strikes the head");
            Check(rig.Boxed(), "Head, hands and feet are in the boxes the body is culled by");
            side.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(chest - eye));
            side.enabled = true;
            yield return Still("combat_50_lying_on_a_slope");
            yield return Settle(gc);
        }

        private static float OverGround(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out RaycastHit floor, 4f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? p.y - floor.point.y : float.NaN;

        /// <summary>How steeply the land falls (degrees) between two distances from a place along <paramref name="way"/>.</summary>
        private static float Slope(GameController gc, Vector3 at, Vector3 way, float from, float to) =>
            Mathf.Atan2(gc.GroundHeight(at + way * from) - gc.GroundHeight(at + way * to), to - from) * Mathf.Rad2Deg;

        /// <summary>
        /// The nearest dry place on a hillside where one that is thrown a metre downhill comes to lie on a slope. With
        /// <paramref name="free"/> it is walkable and nothing stands there or a few metres down.
        /// </summary>
        private static bool HillsideNear(GameController gc, Vector3 center, float reach, float step, bool free, out Vector3 at, out Vector3 down)
        {
            WorldLayout land = gc.Session.World.Layout;
            int solid = Layers.Mask(Layers.Resource, Layers.Prop, Layers.Structure, Layers.Vehicle);
            at = down = Vector3.zero;
            for (float r = 0f; r <= reach; r += step)
            {
                int places = Mathf.Max(1, Mathf.CeilToInt(r * 5f / step));
                for (int i = 0; i < places; i++)
                {
                    at = Ground(gc, center + Quaternion.Euler(0f, 360f * i / places, 0f) * Vector3.forward * r);
                    Vector3 east = Vector3.right * 0.8f, north = Vector3.forward * 0.8f;
                    down = new Vector3(gc.GroundHeight(at - east) - gc.GroundHeight(at + east), 0f, gc.GroundHeight(at - north) - gc.GroundHeight(at + north)).normalized;
                    float above = Slope(gc, at, down, -1.1f, 0f), lies = Slope(gc, at, down, 1f, 2.6f);
                    if (lies < 14f || lies > 30f || above < 0f || above > 30f) continue;
                    Vec3 end = (at + down * 3f).ToSim();
                    if (!land.IsInsideMap(end.X, end.Z, 20f) || land.IsWater(end.X, end.Z) || gc.GroundHeight(at + down * 3f) < land.WaterLevel + 0.6f) continue;
                    if (!free) return true;
                    if (!NavMesh.SamplePosition(at - down * 1.1f, out _, 0.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(at + down, out _, 0.5f, NavMesh.AllAreas)) continue;
                    if (Physics.CheckCapsule(at - down * 1.1f + Vector3.up * 0.8f, at + down * 2.6f + Vector3.up * 0.8f, 0.6f, solid, QueryTriggerInteraction.Ignore)) continue;
                    return true;
                }
            }
            return false;
        }

        private static float MaxHealth(GameSession s, ZombieState z) => s.Content.Archetype(z.Archetype).MaxHealth;

        /// <summary>Everything out of the backpack and this in the hands (nothing for the bare hands).</summary>
        private void TakeInHand(GameSession s, string item, ItemState state)
        {
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            if (item.Length > 0 && !bag.TryAdd(item, 1, -1, state)) Line($"FAIL: could not take {item}");
            s.SelectHotbar(0);
            s.Player.Vitals.Stamina = s.Player.Vitals.MaxStamina;
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
        }

        /// <summary>An infected standing still at a place and looking at another, once its body is there.</summary>
        private static IEnumerator Foe(GameController gc, Vector3 at, Vector3 lookingAt, Action<ZombieState> made)
        {
            GameSession s = gc.Session;
            ZombieState z = s.Zombies.Spawn(Ground(gc, at).ToSim(), "wanderer", s.Rng);
            z.Yaw = Mathf.Atan2(lookingAt.x - at.x, lookingAt.z - at.z) * Mathf.Rad2Deg;
            made(z);
            s.Zombies.Hold(z.Id, 60f);
            float until = Time.realtimeSinceStartup + P(5f);
            while (gc.Sync.ZombieViewOf(z.Id) == null && Time.realtimeSinceStartup < until) yield return null;
            yield return Seconds(0.4f);
        }

        /// <summary>Clears the field and lets the survivor finish what they are doing.</summary>
        private IEnumerator Settle(GameController gc)
        {
            GameSession s = gc.Session;
            yield return Until(() => gc.Player.Rig.Action == BodyAction.None && s.Now >= s.Player.NextActionTime, 3f);
            RemoveZombies(gc);
            // The next picture starts with a sound survivor: nothing bleeds on from the last.
            if (s.Player.Vitals.IsDead)
            {
                Check(false, "The survivor lived through the fight");
                s.Respawn();
            }
            s.Player.Vitals.Wounds.Clear();
            s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
            s.Player.Vitals.Stamina = s.Player.Vitals.MaxStamina;
            yield return null;
        }

        private static void LookFromTheSide(Camera side, Vector3 at, Vector3 forward, float distance, float height)
        {
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 from = at + right * distance - forward * 0.35f + Vector3.up * (height + 0.25f);
            side.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at + Vector3.up * (height * 0.8f) - from));
            side.enabled = true;
        }

        /// <summary>Down on something lying there, from its right.</summary>
        private static void LookDownOn(Camera side, Vector3 at, Vector3 forward)
        {
            Vector3 from = at + Vector3.Cross(Vector3.up, forward) * 1.9f - forward * 0.5f + Vector3.up * 1.7f;
            side.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            side.enabled = true;
        }

        /// <summary>A picture with time all but stopped, so the moment asked for is the one in it.</summary>
        private IEnumerator Still(string name)
        {
            Time.timeScale = 0.01f;
            yield return Capture(name);
            Time.timeScale = 1f;
        }
    }
}
