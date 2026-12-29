using System.Collections;
using System.Collections.Generic;
using Afterfall.Domain.AI;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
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

        private float _swingAsked = -1f, _shoveAsked = -1f, _drawnSince = -1f, _comboUntil, _foeScan;
        private bool _swingHeld;
        private string _drawnItem = "";
        private readonly Collider[] _bodies = new Collider[32];
        private readonly List<EntityId> _struck = new List<EntityId>(), _ahead = new List<EntityId>();

        /// <summary>The nearest infected within reach in front (none when nobody is), and whether it lies on the ground.</summary>
        private EntityId _foe;

        private bool _foeDown;

        /// <summary>A big weapon is drawn back far enough for a charged blow (the crosshair shows it).</summary>
        public bool ChargeReady => _drawnSince >= 0f && Time.time - _drawnSince >= MeleeRules.ChargeSeconds;

        /// <summary>What the HUD shows of the fight.</summary>
        public CombatFeedback Feedback { get; } = new CombatFeedback();

        /// <summary>Drops, splats and pools of the fight.</summary>
        public BloodEffects Blood { get; private set; }

        /// <summary>How far a big weapon is drawn back (1: a charged blow), or -1 when none is.</summary>
        public float Drawn => _drawnSince < 0f || Time.time - _drawnSince < DrawDelay ? -1f : Mathf.Clamp01((Time.time - _drawnSince) / MeleeRules.ChargeSeconds);

        partial void InitializeCombat()
        {
            _subscriptions.Add(Session.Events.Subscribe<InfectedStruck>(OnInfectedStruck));
            _subscriptions.Add(Session.Events.Subscribe<ZombieKilled>(e => StartCoroutine(PoolUnder(e.ZombieId, e.Position))));
            _subscriptions.Add(Session.Events.Subscribe<PlayerDamaged>(OnPlayerHurt));
            _subscriptions.Add(Session.Events.Subscribe<PersonStruck>(OnPersonStruck));
            CharacterModels.ShowsBites = Settings.Gore != Gore.Off;
            _subscriptions.Add(Session.Events.Subscribe<DeviceWentOff>(OnDeviceWentOff));
            InitializeGunplay();
            Blood = BloodEffects.Create(this);
        }

        partial void UpdateCombat()
        {
            SurvivalState body = Session.Player.Vitals;
            bool beating = !Session.Paused && !body.IsDead && Settings.LowHealthEffects;
            if (Feedback.Beat(beating ? body.Health / Mathf.Max(1f, body.MaxHealth) : 1f, Time.deltaTime))
            {
                HeartbeatTime = Time.time;
                Audio.Play2D("heartbeat", Mathf.Lerp(0.35f, 0.8f, Feedback.Faint));
            }
            // A window, the wheel, a ladder, death or another item in the hands: whatever was drawn back is let down.
            bool handsBusy = !GameplayInputActive || Build.IsPlacing || Player.Vehicle != null || Player.Climbing || Session.Fuel.Active;
            if (_drawnSince >= 0f && (handsBusy || (Session.EquippedItem?.Id ?? "") != _drawnItem)) LetDown();
            if (handsBusy)
            {
                _swingHeld = false;
                _foe = EntityId.None;
                _foeDown = _foeUnaware = false;
                _trigger = _burst = false;
            }
            HoldAim();
        }

        partial void CombatKeys()
        {
            if (GameplayInputActive && Input.Shove.WasPressedThisFrame()) _shoveAsked = Time.time;
        }

        /// <summary>How fast the survivor walks for what the arms and legs are doing in a fight (1: as usual).</summary>
        public float CombatPace
        {
            get
            {
                switch (Player.Rig.Action)
                {
                    case BodyAction.Stomp:
                    case BodyAction.Takedown: return 0.2f;
                    case BodyAction.Overhead: return 0.45f;
                    case BodyAction.Ready: return 0.65f;
                    default: return AimingGun ? AimPace : 1f;
                }
            }
        }

        /// <summary>Looks for the nearest infected in front, ten times a second or <paramref name="now"/>.</summary>
        private void LookForFoe(bool now)
        {
            _foeScan -= Time.deltaTime;
            if (!now && _foeScan > 0f) return;
            _foeScan = 0.1f;
            BodiesInReach(Mathf.Max(Session.AttackRange, ShoveRules.StompReach), ShoveRules.Arc, _ahead);
            _foe = EntityId.None;
            _foeDown = false;
            float best = float.MaxValue;
            foreach (EntityId id in _ahead)
            {
                if (!Session.World.Zombies.TryGetValue(id, out ZombieState z) || z.IsDead) continue;
                float d = Vec3.DistanceXZ(z.Position, Session.Player.Position);
                if (d >= best) continue;
                best = d;
                _foe = id;
                _foeDown = Session.Zombies.LiesLow(z);
            }
            _foeUnaware = _foe.IsValid && !_foeDown && Session.CanTakeDown(_foe, out _);
        }

        // ------------------------------------------------------------------ the attack button

        private bool ArmsFree => !_strikePending && Session.Now >= Session.Player.NextActionTime;

        /// <summary>The attack button: shoots, works a tree or a rock, uses the held tool, or strikes.</summary>
        private void UpdateWeapons(GameInput i)
        {
            bool pressed = i.Primary.WasPressedThisFrame(), held = i.Primary.IsPressed();
            bool shove = Time.time - _shoveAsked <= SwingBuffer;
            LookForFoe(pressed || shove);
            if (CurrentPrompt == null && ArmsFree) CurrentPrompt = KeyRules.AtFoe(_foeUnaware, _foeDown, Session.EquippedItem, Session.HeldFirearmLoaded, i.Secondary.IsPressed());
            if (!held && _drawnSince < 0f) _swingHeld = false;
            if (shove && _drawnSince >= 0f) LetDown();
            if (shove && ArmsFree)
            {
                _shoveAsked = _swingAsked = -1f;
                ShoveAhead();
                return;
            }
            if (_drawnSince >= 0f)
            {
                Draw(held);
                return;
            }
            if (pressed && _foeUnaware && ArmsFree && !i.Secondary.IsPressed())
            {
                _swingAsked = -1f;
                TakeDown(_foe);
                return;
            }
            if (UpdateTrigger(pressed, held, i.Secondary.IsPressed())) return;
            // Work waits while something stands in front of it.
            if (_target is ResourceNodeView node && node.PrimaryHarvests && !_foe.IsValid)
            {
                if (pressed || (held && Session.Now >= Session.Player.NextActionTime)) HarvestTarget(node);
                return;
            }
            if (_target is GrowthView growth && !_foe.IsValid)
            {
                if (pressed || (held && Session.Now >= Session.Player.NextActionTime)) HarvestGrowth(growth);
                return;
            }
            ItemDefinition item = Session.EquippedItem;
            if (!KeyRules.Strikes(item))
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
            // With empty hands and the aim held, the arms push instead of punching.
            if (item?.Tool == null && i.Secondary.IsPressed() && !_foeDown)
            {
                _swingHeld = false;
                ShoveAhead();
                return;
            }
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
            LookForFoe(true);
            if (_foeDown && Session.EquippedItem?.Tool == null) return StompOn(_foe);
            if (!Session.CanSwing(out string why))
            {
                ToastThrottled(why, Severity.Warning);
                return false;
            }
            Player.FaceAim(0.8f);
            Player.Rig.Backhand = !charged && Time.time < _comboUntil && !Player.Rig.Backhand;
            bool drawn = Player.Rig.Action == BodyAction.Ready;
            // Whatever the weapon, one on the ground is struck from above.
            BodyAction swing = AttackFor(Session.EquippedItem);
            EntityId foe = _foe;
            float lands = float.MaxValue;
            Vector3 at = StrikePoint(foe, swing);
            // The weapon goes for the body as it comes, until it lands.
            float contact = _foeDown ? Player.Act(BodyAction.Overhead, LyingAt(_foe) + (swing == BodyAction.Overhead ? Vector3.up * HumanoidRig.IronUnderShaft : Vector3.zero)) :
                Player.Act(swing, at, () => new HandHold(at = Time.time < lands ? StrikePoint(foe, swing) : at, Vector3.zero, Vector3.zero));
            if (drawn) contact -= Player.Rig.SkipWindUp();
            lands = Time.time + contact;
            Audio.Swing(Session.EquippedItem?.Tool, Player.transform.position + Vector3.up);
            StartCoroutine(StrikeAt(contact, charged));
            return true;
        }

        /// <summary>Where a blow at an infected is aimed (<see cref="HumanoidRig.StruckAt"/>), or the air ahead when nobody stands there.</summary>
        private Vector3 StrikePoint(EntityId id, BodyAction swing)
        {
            ZombieView v = id.IsValid ? Sync.ZombieViewOf(id) : null;
            Vector3 me = Player.transform.position;
            return v == null ? me + Vector3.up * 1.2f + CameraForwardFlat() : v.Rig.StruckAt(swing, me);
        }

        /// <summary>The middle of an infected's body, standing or lying.</summary>
        private Vector3 BodyOf(EntityId id)
        {
            ZombieView v = Sync.ZombieViewOf(id);
            if (v == null) return Player.transform.position + CameraForwardFlat();
            return v.Middle;
        }

        /// <summary>Where one on the ground is struck or stamped on (<see cref="HumanoidRig.StruckLying"/>).</summary>
        private Vector3 LyingAt(EntityId id)
        {
            ZombieView v = Sync.ZombieViewOf(id);
            return v == null ? BodyOf(id) : v.Rig.StruckLying(Player.transform.position);
        }

        /// <summary>Shoves whoever is in front with both arms, or stamps on one that lies there. False when the survivor cannot.</summary>
        public bool ShoveAhead()
        {
            if (!ArmsFree) return false;
            LookForFoe(true);
            if (_foeDown) return StompOn(_foe);
            if (!Session.CanShove(out string why))
            {
                ToastThrottled(why, Severity.Warning);
                return false;
            }
            Player.FaceAim(0.5f);
            // The hands go for the chest of whoever stands there, until they land on it.
            EntityId foe = _foe.IsValid ? _foe : NearestToShove();
            float lands = float.MaxValue;
            Vector3 at = StrikePoint(foe, BodyAction.Shove);
            float contact = Player.Act(BodyAction.Shove, at, () => new HandHold(at = Time.time < lands ? StrikePoint(foe, BodyAction.Shove) : at, Vector3.zero, Vector3.zero));
            lands = Time.time + contact;
            Audio.PlayAt("swing_light", Player.transform.position + Vector3.up, 0.4f);
            StartCoroutine(ShoveAt(contact));
            return true;
        }

        /// <summary>Who stands nearest within the reach of a shove, which is more than that of a short blade.</summary>
        private EntityId NearestToShove()
        {
            BodiesInReach(ShoveRules.Reach, ShoveRules.Arc, _ahead);
            EntityId nearest = EntityId.None;
            float best = float.MaxValue;
            foreach (EntityId id in _ahead)
            {
                // Hands do not go down to one on the ground.
                if (!Session.World.Zombies.TryGetValue(id, out ZombieState z) || z.IsDead || Session.Zombies.LiesLow(z)) continue;
                float d = Vec3.DistanceXZ(z.Position, Session.Player.Position);
                if (d >= best) continue;
                best = d;
                nearest = id;
            }
            return nearest;
        }

        private IEnumerator ShoveAt(float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (Session.Player.Vitals.IsDead) yield break;
            BodiesInReach(ShoveRules.Reach, ShoveRules.Arc, _struck);
            OpResult r = Session.Shove(_struck);
            if (!r.Ok && r.Code != "busy") ToastThrottled(r.Message, Severity.Warning);
        }

        /// <summary>Stamps on an infected that lies on the ground.</summary>
        private bool StompOn(EntityId id)
        {
            if (!Session.CanStomp(out string why))
            {
                ToastThrottled(why, Severity.Warning);
                return false;
            }
            StartCoroutine(StompAt(id, Player.Act(BodyAction.Stomp, LyingAt(id))));
            return true;
        }

        private IEnumerator StompAt(EntityId id, float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (Session.Player.Vitals.IsDead) yield break;
            OpResult r = Session.Stomp(id);
            if (r.Ok) CameraRig.Kick(Vector3.down, 0.8f);
            else if (r.Code != "busy" && r.Code != "missing") ToastThrottled(r.Message, Severity.Warning);
        }

        /// <summary>The blow lands: whoever is in reach then is hit (a step back in the wind-up dodges it).</summary>
        private IEnumerator StrikeAt(float delay, bool charged)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (Session.Player.Vitals.IsDead) yield break;
            BodiesInReach(Session.AttackRange, Session.HeldMelee.Arc, _struck);
            // A blow meant for a door in the way goes into the door.
            if (_struck.Count == 0 && (StrikeDoorAhead() || StrikeWindowAhead())) yield break;
            OpResult r = Session.MeleeAttack(_struck, charged);
            _comboUntil = Time.time + Mathf.Max(0f, (float)(Session.Player.NextActionTime - Session.Now)) + ComboSeconds;
            if (r.Ok && _struck.Count == 0) StrikeSurroundings();
            if (!r.Ok && r.Code != "busy") ToastThrottled(r.Message, Severity.Warning);
        }

        /// <summary>A blow that met nobody may still meet a wall, a trunk or a car: it is heard and felt.</summary>
        private void StrikeSurroundings()
        {
            Vector3 chest = Player.transform.position + Vector3.up * 1.25f;
            Vector3 along = Vector3.Slerp(CameraForwardFlat(), CameraRig.AimRay(false).direction, 0.6f);
            if (!Physics.Raycast(chest, along, out RaycastHit wall, Session.AttackRange * 0.75f, Layers.SolidMask | Layers.Mask(Layers.Vehicle), QueryTriggerInteraction.Ignore)) return;
            ItemDefinition held = Session.EquippedItem;
            Audio.PlayAt(held?.Tool == null ? "impact_soft" : AudioDirector.SurfaceClip(wall.collider), wall.point, held?.Tool == null ? 0.5f : 0.8f);
            if (held?.Tool == null) return;
            WorldEffects.Impact(wall.point, CameraRig.ViewTransform.position, 0.2f);
            Player.Rig.HitStop(0.05f);
            CameraRig.Kick(-along, 0.7f);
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
            bool wasLying = view == null || view.Rig.Low;
            if (view != null) view.Struck(e, stagger);
            Vector3 at = e.Position.ToUnity() + Vector3.up * (wasLying ? 0.3f : 1.2f);
            if (view != null && !wasLying && (e.Down || e.Killed)) Audio.PlayLater("body_fall", e.Position.ToUnity(), 0.8f, 0.42f);
            Bleed(e, at);
            if (e.Impact.Glanced) ShowGlance(e, at);
            if (!e.Impact.ByPlayer) return;
            if (e.Amount > 0f) Feedback.Landed(e.Impact.Critical, e.Killed);
            // Stones and rounds sound where they land, with their own flight and report.
            if (e.Kind == HitKind.Thrown || e.Kind == HitKind.Shot) return;
            Audio.Struck(e, at);
            if (e.Kind == HitKind.Shove)
            {
                CameraRig.Kick((e.Position - e.From).ToOffset(), 0.7f);
                return;
            }
            bool hard = e.Impact.Heavy || e.Impact.Critical;
            float stop = hard && e.Killed ? 0.11f : hard ? 0.08f : 0.05f;
            Player.Rig.HitStop(stop);
            if (view != null) view.Rig.HitStop(stop);
            CameraRig.Kick((e.Position - e.From).ToOffset(), e.Impact.Heavy ? 1.8f : hard || e.Killed ? 1.3f : 0.8f);
        }

        /// <summary>The blood of a blow. A bullet's comes where it went in (<see cref="ShowShot"/>), a death's under the body (<see cref="PoolUnder"/>).</summary>
        private void Bleed(InfectedStruck e, Vector3 at)
        {
            if (e.Amount <= 0f) return;
            float strength = Bloodiness(e.Kind);
            if (e.Impact.Critical) strength *= 1.4f;
            if (e.Impact.Glanced) strength *= 0.3f;
            if (strength <= 0f) return;
            Vector3 along = (e.Position - e.From).ToOffset();
            along.y = 0f;
            Blood.Hit(at - along.normalized * 0.12f, along, strength);
        }

        private static float Bloodiness(HitKind kind)
        {
            switch (kind)
            {
                case HitKind.Blade: return 0.8f;
                case HitKind.Stab: return 0.55f;
                case HitKind.Blunt: return 0.4f;
                case HitKind.Stomp: return 0.6f;
                case HitKind.Blast: return 0.9f;
                case HitKind.Fist:
                case HitKind.Thrown: return 0.15f;
                default: return 0f;
            }
        }

        /// <summary>Once the body has come to rest, a pool spreads under it.</summary>
        private IEnumerator PoolUnder(EntityId id, Vec3 fell)
        {
            yield return new WaitForSeconds(1.1f);
            ZombieView view = Sync.ZombieViewOf(id);
            while (view != null && view.Id.Equals(id) && view.Thrown) yield return null;
            Blood.Pool(view != null ? view.Rig.ChestPosition : fell.ToUnity() + Vector3.up * 0.2f);
        }

        /// <summary>An infected has hit or bitten one of the living. The pool under a body comes with the body (<see cref="HumanoidRig.BleedOut"/>).</summary>
        private void OnPersonStruck(PersonStruck e)
        {
            Vector3 along = (e.Position - e.From).ToOffset();
            along.y = 0f;
            Blood.Hit(e.Position.ToUnity() + Vector3.up * 1.35f, along, e.Down ? 0.9f : Mathf.Clamp(e.Amount / 45f, 0.15f, 0.6f));
        }

        private void OnPlayerHurt(PlayerDamaged d)
        {
            // Flames take a little many times a second: no blow, no blood.
            bool blow = d.From != null && d.Amount >= 2f;
            if (blow)
            {
                Vector3 hit = (Session.Player.Position - d.From.Value).ToOffset();
                Blood.Hit(Player.transform.position + Vector3.up * (Player.IsCrouching ? 0.8f : 1.2f), new Vector3(hit.x, 0f, hit.z), Mathf.Clamp(d.Amount / 45f, 0.15f, 0.6f));
            }
            Player.Rig.Flash();
            Feedback.Hurting(d.Amount, d.From);
            if (!blow)
            {
                CameraRig.Shake(Mathf.Clamp01(d.Amount / 20f));
                return;
            }
            Vector3 away = Player.transform.position - d.From.Value.ToUnity();
            away.y = 0f;
            CameraRig.Kick(away, Mathf.Clamp(d.Amount * 0.3f, 1f, 5f));
        }

        /// <summary>Metres an explosion is felt, and the degrees it throws the view right beside it.</summary>
        private const float BlastFelt = 40f, BlastKick = 6.5f;

        private void OnDeviceWentOff(DeviceWentOff e)
        {
            if (e.Effect != DeviceRules.Blast) return;
            Vector3 at = e.Position.ToUnity();
            Audio.Explosion(at + Vector3.up * 0.5f);
            Fires.Blast(at, e.Radius);
            float near = 1f - Vector3.Distance(at, Player.transform.position) / BlastFelt;
            if (near <= 0f) return;
            Vector3 away = Player.transform.position - at;
            away.y = 0f;
            CameraRig.Kick(away.normalized + Vector3.up * 0.8f, BlastKick * near * near);
            CameraRig.Shake(0.8f * near * near);
        }
    }
}
