using System.Collections;
using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Core;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Fighting: what the attack button does with the thing in the hands, who stands in the way of a blow, and what the player
    /// sees, hears and feels of blows given and taken. The rules are in <see cref="GameSession"/> (Combat).
    /// </summary>
    public sealed partial class GameController
    {
        /// <summary>A click this long (seconds) before the arms are free again is not lost: the swing follows at once.</summary>
        private const float SwingBuffer = 0.25f;

        /// <summary>A swing begun within this long of the last one comes back from the other side.</summary>
        private const float ComboSeconds = 0.8f;

        /// <summary>How long the button is held before a big weapon is visibly drawn back (a click never shows it).</summary>
        private const float DrawDelay = 0.12f;

        /// <summary>Radius and half height of an infected's body, for what a blow can reach.</summary>
        private const float BodyRadius = 0.35f, ReachUp = 1.7f;

        private float _swingAsked = -1f, _drawnSince = -1f, _comboUntil;
        private bool _swingHeld;
        private string _drawnItem = "";
        private readonly Collider[] _bodies = new Collider[32];
        private readonly List<EntityId> _struck = new List<EntityId>();

        /// <summary>A big weapon is drawn back far enough for a charged blow (the crosshair shows it).</summary>
        public bool ChargeReady => _drawnSince >= 0f && Time.time - _drawnSince >= MeleeRules.ChargeSeconds;

        partial void InitializeCombat()
        {
            _subscriptions.Add(Session.Events.Subscribe<InfectedStruck>(OnInfectedStruck));
        }

        partial void UpdateCombat()
        {
            // A window, the wheel, death or another item in the hands: whatever was drawn back is let down.
            if (_drawnSince >= 0f && (!GameplayInputActive || Player.Vehicle != null || Session.Player.Vitals.IsDead || (Session.EquippedItem?.Id ?? "") != _drawnItem)) LetDown();
            if (!GameplayInputActive) _swingHeld = false;
        }

        // ------------------------------------------------------------------ the attack button

        private bool ArmsFree => !_strikePending && Session.Now >= Session.Player.NextActionTime;

        /// <summary>The attack button: shoots, works a tree or a rock, uses the held tool, or strikes.</summary>
        private void UpdateWeapons(GameInput i)
        {
            bool pressed = i.Primary.WasPressedThisFrame(), held = i.Primary.IsPressed();
            if (!held && _drawnSince < 0f) _swingHeld = false;
            if (_drawnSince >= 0f)
            {
                Draw(held);
                return;
            }
            if (pressed && TriggerHeldFirearm()) return;
            if (_target is ResourceNodeView node && node.PrimaryHarvests)
            {
                if (pressed || (held && Session.Now >= Session.Player.NextActionTime)) HarvestTarget(node);
                return;
            }
            ItemDefinition item = Session.EquippedItem;
            if (item != null && (item.Extinguisher != null || item.Camera != null || GameSession.IsThrowable(item)))
            {
                if (pressed) MeleeAttack();
                return;
            }
            if (pressed)
            {
                _swingAsked = Time.time;
                _swingHeld = true;
            }
            if (!ArmsFree) return;
            bool asked = Time.time - _swingAsked <= SwingBuffer;
            bool draws = MeleeRules.CanCharge(item?.Tool);
            // Holding the button keeps swinging a light weapon and draws a big one back.
            if (!asked && !(held && _swingHeld && !draws)) return;
            _swingAsked = -1f;
            if (draws && held && Session.CanSwing(out _))
            {
                _drawnSince = Time.time;
                _drawnItem = item.Id;
                return;
            }
            SwingHeld(false);
        }

        /// <summary>A big weapon held back over the shoulder: let go, it strikes, harder the longer rule allows (<see cref="MeleeRules.ChargeSeconds"/>).</summary>
        private void Draw(bool held)
        {
            float since = Time.time - _drawnSince;
            if (held)
            {
                if (since < DrawDelay) return;
                BodyAction swing = AttackFor(Session.EquippedItem);
                Player.Rig.Backhand = false;
                Player.Rig.DrawFor(swing);
                Player.FaceAim(0.2f);
                Player.Act(BodyAction.Ready, Player.transform.position + Vector3.up * 1.2f + CameraForwardFlat());
                return;
            }
            bool charged = since >= MeleeRules.ChargeSeconds;
            _drawnSince = -1f;
            if (!SwingHeld(charged)) Player.EndAction();
        }

        private void LetDown()
        {
            _drawnSince = -1f;
            if (Player.Rig != null && Player.Rig.Action == BodyAction.Ready) Player.EndAction();
        }

        // ------------------------------------------------------------------ blows

        /// <summary>The body action a blow with the held item takes.</summary>
        public BodyAction AttackFor(ItemDefinition held)
        {
            ToolStats tool = held?.Tool;
            if (tool == null) return BodyAction.Punch;
            switch (tool.EffectiveSwing)
            {
                case SwingStyle.Stab: return BodyAction.Stab;
                case SwingStyle.Thrust: return BodyAction.Thrust;
                case SwingStyle.Slash: return tool.TwoHanded ? BodyAction.Bat : BodyAction.Slash;
                case SwingStyle.Chop: return BodyAction.Chop;
                case SwingStyle.Heavy: return BodyAction.Overhead;
                default: return tool.TwoHanded ? BodyAction.Bat : BodyAction.Club;
            }
        }

        /// <summary>Swings the held item (or the fists) where the view points; the blow lands at the swing's contact. False when the survivor cannot.</summary>
        public bool SwingHeld(bool charged)
        {
            if (!ArmsFree) return false;
            if (!Session.CanSwing(out string why))
            {
                ToastThrottled(why, Severity.Warning);
                return false;
            }
            Player.FaceAim(0.8f);
            Player.Rig.Backhand = !charged && Time.time < _comboUntil && !Player.Rig.Backhand;
            bool drawn = Player.Rig.Action == BodyAction.Ready;
            float contact = Player.Act(AttackFor(Session.EquippedItem), Player.transform.position + Vector3.up * 1.2f + CameraForwardFlat());
            if (drawn) contact -= Player.Rig.SkipWindUp();
            Audio.PlayAt("swing", Player.transform.position + Vector3.up, 0.6f);
            StartCoroutine(StrikeAt(contact, charged));
            return true;
        }

        /// <summary>The blow lands: whoever is in reach then is hit (a step back in the wind-up dodges it).</summary>
        private IEnumerator StrikeAt(float delay, bool charged)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (Session.Player.Vitals.IsDead) yield break;
            BodiesInReach(Session.AttackRange, Session.HeldMelee.Arc, _struck);
            OpResult r = Session.MeleeAttack(_struck, charged);
            _comboUntil = Time.time + Mathf.Max(0f, (float)(Session.Player.NextActionTime - Session.Now)) + ComboSeconds;
            if (!r.Ok && r.Code != "busy") ToastThrottled(r.Message, Severity.Warning);
        }

        /// <summary>
        /// The infected a blow can reach: within <paramref name="range"/> metres and <paramref name="arc"/> degrees of where the
        /// view points, on this floor, and with no wall between.
        /// </summary>
        public void BodiesInReach(float range, float arc, List<EntityId> into)
        {
            into.Clear();
            Vector3 me = Player.transform.position, ahead = CameraForwardFlat();
            int n = Physics.OverlapSphereNonAlloc(me + Vector3.up * 0.9f, range + BodyRadius, _bodies, Layers.Mask(Layers.Zombie), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = _bodies[i];
                _bodies[i] = null;
                ZombieView z = c.GetComponentInParent<ZombieView>();
                if (z == null || into.Contains(z.Id)) continue;
                // The middle of the body, standing or lying, and the nearest point of it.
                Vector3 middle = c.bounds.center, near = c.ClosestPoint(me + Vector3.up * 0.9f);
                if (Mathf.Abs(z.transform.position.y - me.y) > ReachUp || Flat(near - me).magnitude > range) continue;
                Vector3 to = Flat(middle - me);
                float angle = to.sqrMagnitude > 0.01f ? Vector3.Angle(ahead, to) : 0f;
                // Someone right against the survivor is hit unless they are behind.
                if (angle > arc * 0.5f && !(Flat(near - me).magnitude < 0.45f && angle < 100f)) continue;
                if (!OpenBetween(me, middle)) continue;
                into.Add(z.Id);
            }
        }

        /// <summary>No wall, door or furniture between the survivor's chest (or head) and a body.</summary>
        private static bool OpenBetween(Vector3 me, Vector3 body) =>
            !Physics.Linecast(me + Vector3.up * 1.25f, body, Layers.SolidMask, QueryTriggerInteraction.Ignore) ||
            !Physics.Linecast(me + Vector3.up * 1.6f, body + Vector3.up * 0.4f, Layers.SolidMask, QueryTriggerInteraction.Ignore);

        private void OnInfectedStruck(InfectedStruck e)
        {
            ZombieView view = Sync.ZombieViewOf(e.ZombieId);
            float stagger = Session.World.Zombies.TryGetValue(e.ZombieId, out ZombieState z) ? z.Stagger : 0f;
            if (view != null) view.Struck(e, stagger);
            if (!e.Impact.ByPlayer || e.Kind == HitKind.Thrown || e.Kind == HitKind.Shot) return;
            Audio.PlayAt("hit_flesh", e.Position.ToUnity() + Vector3.up * 1.2f, 0.9f);
            CameraRig.Shake(e.Impact.Heavy ? 0.4f : 0.25f);
        }
    }
}
