using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Shooting: the trigger, the aim (right button), following each projectile from the barrel through the world, and what a
    /// shot looks and feels like. The rules are in <see cref="GameSession"/> (Gunplay) and <see cref="GunRules"/>.
    /// </summary>
    public sealed partial class GameController
    {
        /// <summary>What one projectile ran into, for its mark in the world.</summary>
        private struct Landing
        {
            public Vector3 Point, Normal, Direction;
            public Collider Collider;
            public ZombieView Body;
        }

        /// <summary>How fast the survivor walks behind a raised firearm.</summary>
        private const float AimPace = 0.6f;

        /// <summary>A barrel this near what it points at shoots straight ahead instead of round the corner.</summary>
        private const float TooNear = 0.8f;

        /// <summary>
        /// Metres from the shoulder within which the arms hold a firearm along the view, and from which on they point it at what the
        /// crosshair lies on: somebody at arm's length would have it point past the crosshair, over their head.
        /// </summary>
        private const float HeldAhead = 1.5f, HeldOn = 2.5f;

        private readonly List<Landing> _landings = new List<Landing>();
        private ShotTrace _trace;
        private Vector3 _shotFrom;
        private float _triggerAsked = -1f;
        private bool _trigger, _burst;

        /// <summary>Shots fired from the presentation (the tour checks them).</summary>
        public int ShotsFired { get; private set; }

        /// <summary>Flashes, tracers and spent cases.</summary>
        public GunEffects GunEffects { get; private set; }

        /// <summary>A firearm is held on the line of sight: the camera comes in over the shoulder and shots stray less.</summary>
        public bool AimingGun => Player != null && Player.IsAiming && Player.Vehicle == null && !Player.Climbing && Session.HeldFirearm != null;

        /// <summary>Degrees round the crosshair the next shot can go, or -1 when no loaded firearm is in the hands.</summary>
        public float CrosshairSpread => Session.HeldFirearm != null && Player.Vehicle == null && Session.HeldFirearmLoaded ? Session.GunSpread(AimingGun) : -1f;

        private static int ShotMask => Layers.SolidMask | Layers.Mask(Layers.Vehicle, Layers.Zombie);

        private void InitializeGunplay()
        {
            GunEffects = GunEffects.Create(this);
            _trace = Trace;
        }

        /// <summary>Keeps a raised firearm on the point under the crosshair.</summary>
        private void HoldAim()
        {
            if (Session.HeldFirearm == null || Player.Rig == null) return;
            if (!AimingGun && Player.Rig.Action != BodyAction.Shoot) return;
            Vector3 shoulder = Player.transform.position + Vector3.up * (Player.IsCrouching ? 1.05f : 1.4f);
            Vector3 to = CrosshairPoint(60f) - shoulder, ahead = CameraRig.AimRay(false).direction;
            float far = to.magnitude;
            Player.Rig.AimGun(far <= HeldAhead ? ahead : Vector3.Slerp(ahead, to / far, Mathf.SmoothStep(0f, 1f, (far - HeldAhead) / (HeldOn - HeldAhead))));
        }

        /// <summary>What the crosshair lies on beyond the survivor, at most <paramref name="reach"/> metres on.</summary>
        private Vector3 CrosshairPoint(float reach)
        {
            Ray view = CameraRig.AimRay(false);
            // From level with the survivor on: what stands between the camera and them is not aimed at.
            float past = Mathf.Max(0f, Vector3.Dot(Player.transform.position + Vector3.up * 1.4f - view.origin, view.direction));
            Vector3 from = view.origin + view.direction * past;
            return ShotRay(from, view.direction, reach, out RaycastHit hit, null) ? hit.point : from + view.direction * reach;
        }

        /// <summary>
        /// The trigger. A loaded firearm shoots, as long as it is held if it is automatic; an empty one clicks while it is aimed,
        /// and is a club otherwise. True when the button has done its work here.
        /// </summary>
        private bool UpdateTrigger(bool pressed, bool held, bool aiming)
        {
            ItemDefinition gun = Session.HeldFirearm;
            if (!held) _trigger = _burst = false;
            if (gun == null)
            {
                _triggerAsked = -1f;
                _trigger = _burst = false;
                return false;
            }
            bool loaded = Session.HeldFirearmLoaded;
            if (pressed)
            {
                if (!loaded && !aiming)
                {
                    ToastThrottled($"The {gun.Name} is empty: [R] to reload. Without rounds it is a club.", Severity.Info);
                    return false;
                }
                _trigger = _burst = true;
                _triggerAsked = Time.time;
            }
            bool asked = Time.time - _triggerAsked <= SwingBuffer;
            if (ArmsFree && (asked || (_burst && loaded && Session.HeldShotStats.Automatic)))
            {
                _triggerAsked = -1f;
                ShootHeld();
            }
            return _trigger || asked;
        }

        /// <summary>Fires the held firearm along the crosshair: at once when it is up already, otherwise as soon as it is.</summary>
        public void ShootHeld()
        {
            if (!ArmsFree) return;
            if (!Session.CanFire(out string why))
            {
                ToastThrottled(why, Severity.Warning);
                return;
            }
            Player.FaceAim(1.0f);
            bool up = Player.Rig.GunRaised > 0.9f;
            float contact = Player.Act(BodyAction.Shoot, Player.transform.position + Vector3.up * 1.45f + CameraForwardFlat() * 4f);
            if (up) contact -= Player.Rig.SkipWindUp();
            StartCoroutine(ShotAt(contact));
        }

        private IEnumerator ShotAt(float delay)
        {
            _strikePending = true;
            if (delay > 0.001f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            ItemDefinition gun = Session.HeldFirearm;
            if (Session.Player.Vitals.IsDead || gun == null) yield break;
            _shotFrom = Player.Rig.Muzzle;
            _landings.Clear();
            _shotPanes.Clear();
            OpResult r = Session.Shoot(AimingGun, _trace);
            if (r.Code == "busy") yield break;
            if (!r.Ok)
            {
                // The hammer falls on nothing.
                _burst = false;
                Audio.PlayAt("click", _shotFrom, 0.8f);
                ToastThrottled(r.Message, Severity.Warning);
                yield break;
            }
            ShotsFired++;
            ShatterShotPanes();
            ShowShot(gun, Session.HeldShotStats);
            if (!Session.HeldFirearmLoaded) ToastThrottled($"The {gun.Name} is empty: [R] to reload.", Severity.Info);
        }

        /// <summary>Follows the projectiles of a shot from the barrel towards what the crosshair lies on.</summary>
        private void Trace(IReadOnlyList<ShotOffset> pellets, List<ShotHit> hits)
        {
            float reach = Session.HeldShotStats.Range * FirearmRules.MaxRangeFactor;
            Vector3 chest = Player.transform.position + Vector3.up * (Player.IsCrouching ? 1.0f : 1.35f);
            // A barrel that pokes through a wall shoots into the wall, not past it.
            if (Physics.Linecast(chest, _shotFrom, Layers.SolidMask, QueryTriggerInteraction.Ignore)) _shotFrom = chest;
            Vector3 to = CrosshairPoint(reach) - _shotFrom;
            Quaternion line = Quaternion.LookRotation(to.magnitude > TooNear ? to : CameraRig.AimRay(false).direction);
            for (int i = 0; i < pellets.Count; i++)
            {
                Vector3 d = line * (Quaternion.Euler(-pellets[i].Up, pellets[i].Right, 0f) * Vector3.forward);
                var landing = new Landing { Point = _shotFrom + d * reach, Direction = d };
                if (ShotRay(_shotFrom, d, reach, out RaycastHit hit, _shotPanes))
                {
                    landing.Point = hit.point;
                    landing.Normal = hit.normal;
                    landing.Collider = hit.collider;
                    landing.Body = hit.collider.gameObject.layer == Layers.Zombie ? hit.collider.GetComponentInParent<ZombieView>() : null;
                    if (landing.Body != null) hits.Add(new ShotHit(landing.Body.Id, ZoneOf(landing.Body, hit)));
                }
                _landings.Add(landing);
            }
        }

        /// <summary>Where a body was hit: by height standing, by how near the head lying down.</summary>
        private static HitZone ZoneOf(ZombieView body, RaycastHit hit)
        {
            if (body.Rig.Low) return (hit.point - body.Rig.HeadPosition).sqrMagnitude < 0.35f * 0.35f ? HitZone.Head : HitZone.Torso;
            float tall = Mathf.Max(0.5f, hit.collider.bounds.size.y);
            return GunRules.ZoneAt((hit.point.y - hit.collider.bounds.min.y) / tall);
        }

        /// <summary>The flash, the kick, the report, and what the projectiles did where they landed.</summary>
        private void ShowShot(ItemDefinition gun, ShotStats stats)
        {
            Vector3 ahead = _landings.Count > 0 ? _landings[0].Direction : CameraRig.AimRay(false).direction;
            Vector3 eye = CameraRig.ViewTransform.position;
            float power = Mathf.Clamp(stats.Damage * stats.Pellets / 60f, 0.4f, 1.5f);
            if (Player.IsCrouching) power *= 0.85f;
            Audio.Shot(gun, _shotFrom);
            GunEffects.Fire(gun, stats, _shotFrom, ahead, Player.transform);
            Player.Rig.Recoil(power);
            CameraRig.Kick(Vector3.up - ahead, 0.8f + 1.7f * power);
            CameraRig.Climb(stats.Automatic ? 0.35f : 0.7f * power);

            bool marked = false;
            for (int i = 0; i < _landings.Count; i++)
            {
                Landing l = _landings[i];
                if (stats.Pellets == 1 && gun.Subcategory == "rifle") GunEffects.Tracer(_shotFrom, l.Point);
                if (l.Body != null)
                {
                    Blood.Hit(l.Point, l.Direction, stats.Pellets > 1 ? 0.3f : 0.85f);
                    if (!marked) Audio.PlayAt("hit_flesh", l.Point, 0.9f);
                    marked = true;
                }
                else if (l.Collider != null)
                {
                    WorldEffects.Impact(l.Point + l.Normal * 0.02f, eye, stats.Pellets > 1 ? 0.05f : 0.2f);
                    // One charge of shot is one patter, not eight.
                    if (i == 0) Audio.PlayAt(AudioDirector.SurfaceClip(l.Collider), l.Point, 0.7f);
                }
            }
        }
    }
}
