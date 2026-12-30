using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Third-person survivor movement: camera-relative walking, running, stamina-limited
    /// sprinting, crouching, jumping and gravity on a CharacterController. The physical
    /// transform is reported to the simulation every frame.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed partial class PlayerCharacter : MonoBehaviour
    {
        public const float WalkSpeed = 2.4f;
        public const float RunSpeed = 4.6f;
        public const float SprintSpeed = 7.2f;
        public const float CrouchSpeed = 1.7f;
        public const float JumpHeight = 1.05f;
        public const float Gravity = -22f;
        internal const float StandHeight = 1.8f, BodyRadius = .35f;
        private const float CrouchHeight = 1.15f;

        private GameController _gc;
        private CharacterController _cc;
        private Vector3 _velocity;
        private float _verticalSpeed;
        private bool _crouching;
        private bool _walkToggle;
        private float _yaw;
        private float _faceAimUntil;

        private Vector2 _scriptedMove;
        private bool _scriptedSprint;

        public HumanoidRig Rig { get; private set; }

        /// <summary>Creative/debug free flight; while active it moves this body instead of the controller.</summary>
        public FreeFlight Flight { get; private set; }

        /// <summary>The vehicle the survivor sits in (null on foot).</summary>
        public VehicleView Vehicle { get; private set; }

        /// <summary>Sits the survivor in a vehicle's seat: the controller is off and the body rides along, seated.</summary>
        public void SitIn(VehicleView v)
        {
            LeaveBed();
            Vehicle = v;
            _cc.enabled = false;
            transform.SetParent(v.Seat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            _velocity = Vector3.zero;
            _verticalSpeed = 0f;
            Sit(Rig, v.Def.Category == Afterfall.Domain.Vehicles.VehicleCategory.Atv);
            Rig.SetHeldItem(null);
        }

        /// <summary>How a driver sits: in a seat, or astride a saddle. There is no backrest there: leaning back would put the outer grip out of reach.</summary>
        internal static void Sit(HumanoidRig rig, bool astride)
        {
            if (astride) rig.SetSeated(true, 0.32f, 0.12f, 0f);
            else rig.SetSeated(true);
        }

        /// <summary>Stands the survivor up beside the vehicle at <paramref name="spot"/>.</summary>
        public void StandUp(Vector3 spot)
        {
            Transform game = _gc.transform;
            transform.SetParent(game, true);
            Vehicle = null;
            Rig.SetSeated(false);
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            _yaw = transform.eulerAngles.y;
            Teleport(spot);
        }
        public bool IsCrouching => _crouching;
        public bool IsSprinting { get; private set; }
        public float HorizontalSpeed { get; private set; }

        /// <summary>The survivor: olive field jacket, cargo trousers, boots, and a rucksack with a bedroll.</summary>
        public static HumanoidRig.Palette SurvivorPalette => new HumanoidRig.Palette
        {
            Skin = new Color(0.76f, 0.6f, 0.47f),
            Shirt = new Color(0.36f, 0.4f, 0.26f),
            Pants = new Color(0.31f, 0.3f, 0.26f),
            Shoes = new Color(0.33f, 0.22f, 0.14f),
            Accent = new Color(0.46f, 0.37f, 0.25f),
            Hair = new Color(0.25f, 0.17f, 0.1f),
            Under = new Color(0.52f, 0.51f, 0.47f),
            Eyes = new Color(0.27f, 0.36f, 0.4f),
            HairStyle = HumanoidRig.HairStyle.Messy,
            Outfit = HumanoidRig.Outfit.FieldJacket,
            Legwear = HumanoidRig.Legwear.Cargo,
            Footwear = HumanoidRig.Footwear.Boots,
            Backpack = true
        };

        public static PlayerCharacter Create(GameController gc, Vector3 position, float yaw)
        {
            var go = new GameObject("Player") { tag = "Player" };
            go.layer = Layers.Character;
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            var cc = go.AddComponent<CharacterController>();
            cc.height = StandHeight;
            cc.radius = BodyRadius;
            cc.center = new Vector3(0, StandHeight * 0.5f, 0);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;
            cc.skinWidth = 0.04f;
            var p = go.AddComponent<PlayerCharacter>();
            p._gc = gc;
            p._cc = cc;
            p._yaw = yaw;
            var palette = SurvivorPalette;
            if (AutoTour.SecondSurvivor) palette.Female = true;
            p.Rig = HumanoidRig.Create(go.transform, palette, false);
            p.Rig.GroundFeet = true;
            p.ShowPack();
            p.Flight = go.AddComponent<FreeFlight>();
            p.Flight.Initialize(gc, cc);
            Shapes.SetLayerRecursive(p.Rig.gameObject, Layers.Character);
            return p;
        }

        /// <summary>The bag worn is the bag on the back; with none worn the back is bare.</summary>
        private void ShowPack()
        {
            ItemStack bag = _gc.Session.WornBag;
            Rig.WearPack(!bag.IsEmpty && _gc.Session.Content.Items.TryGet(bag.ItemId, out ItemDefinition d) ? d : null);
        }

        /// <summary>True while the survivor stands on something (the character controller's ground contact).</summary>
        public bool IsGrounded => _cc != null && _cc.isGrounded;

        /// <summary>Where the survivor last stood on something (null before the first step).</summary>
        public Afterfall.Core.Vec3? LastFooting { get; private set; }

        public void Teleport(Vector3 position)
        {
            LeaveBed();
            LetGo();
            if (Flight != null && Flight.Active)
            {
                Flight.MoveTo(position);
                return;
            }
            _cc.enabled = false;
            transform.position = position;
            _cc.enabled = true;
            _velocity = Vector3.zero;
            _verticalSpeed = 0f;
            ForgetFall();
            Rig?.ResetStride();
        }

        /// <summary>Walks without a keyboard (the scripted tour): the same input the Move action gives, camera-relative.</summary>
        public void SetScriptedMove(Vector2 move, bool sprint)
        {
            _scriptedMove = move;
            _scriptedSprint = sprint;
        }

        /// <summary>Turn the body toward the camera aim for a moment (attacking, harvesting).</summary>
        public void FaceAim(float seconds = 0.6f) => _faceAimUntil = Time.time + seconds;

        /// <summary>
        /// Plays a body action aimed at <paramref name="target"/> (world space), turning to face it. Returns the
        /// seconds until its contact moment (<see cref="BodyActions.Contact"/>), when what it does should happen.
        /// Held actions (searching, pumping, pouring, repairing) last until <see cref="EndAction"/> or until the
        /// thing they serve ends: the window closes, the fuel stops.
        /// </summary>
        public float Act(BodyAction action, Vector3 target) => Act(action, target, null);

        /// <summary>As <see cref="Act(BodyAction, Vector3)"/>, the hand following <paramref name="track"/> (a door handle as it swings).</summary>
        public float Act(BodyAction action, Vector3 target, System.Func<HandHold> track)
        {
            if (Rig == null) return 0f;
            PutToolAway();
            // A door's handle or something on the ground out of reach: step up to it first, then take it.
            float walk = Vehicle != null ? 0f :
                action == BodyAction.OpenDoor ? PlanApproach(target, HandleStandOff) :
                action == BodyAction.PickUp ? PlanApproach(target, PickStandOff) :
                action == BodyAction.Dip || action == BodyAction.Scoop ? PlanApproach(target, Afterfall.Domain.World.WaterEdge.StandOff(_gc.Session.World.Layout, transform.position.ToSim(), target.ToSim())) :
                action == BodyAction.Takedown ? PlanApproach(target, TakedownStandOff) :
                action == BodyAction.Stomp ? PlanApproach(target, StompStandOff) :
                action == BodyAction.Pour ? StepUpToPour(target) : 0f;
            return Begin(action, target, track, walk);
        }

        private void PutToolAway()
        {
            if (_inUseUntil <= 0f || _keepInUse) return;
            _inUseUntil = 0f;
            if (Vehicle == null && !Climbing) ShowInHand();
        }

        /// <summary>Begins an action after so many seconds of walking; returns the seconds until its contact.</summary>
        private float Begin(BodyAction action, Vector3 target, System.Func<HandHold> track, float walk)
        {
            if (walk > 0f)
            {
                _pendingAct = action;
                _pendingTarget = target;
                _pendingTrack = track;
                _pendingAt = Time.time + walk;
            }
            else StartAct(action, target, track);
            _actFace = action == BodyAction.Pour ? PastCan(target, walk > 0f ? _approachTo : transform.position) : target;
            _actFaceUntil = Time.time + walk + (BodyActions.Held(action) ? 1e6f : BodyActions.Duration(action) * 0.8f);
            float contact = walk + BodyActions.Duration(action) * BodyActions.Contact(action);
            if (_gc.Audio != null) _gc.Audio.Acted(action, target, contact);
            return contact;
        }

        /// <summary>As <see cref="Act(BodyAction, Vector3)"/>, with <paramref name="itemId"/> in the hand meanwhile (see <see cref="HoldInUse"/>).</summary>
        public float ActWith(string itemId, BodyAction action, Vector3 target, System.Func<HandHold> track = null)
        {
            HoldInUse(itemId, 1f);
            _keepInUse = itemId != null;
            float contact = Act(action, target, track);
            _keepInUse = false;
            if (itemId != null) _inUseUntil = _actFaceUntil + BodyActions.Duration(action) * 0.15f;
            return contact;
        }

        /// <summary>
        /// Work that goes on while a key is held, called every fraction of a second: another stroke of <paramref name="action"/>
        /// when the last one is over, with <paramref name="itemId"/> staying in the hand between them.
        /// </summary>
        public void KeepAt(string itemId, BodyAction action, Vector3 target)
        {
            if (Rig == null) return;
            if (Rig.Action != action) ActWith(itemId, action, target);
            HoldInUse(itemId, Mathf.Max(0.5f, _inUseUntil - Time.time));
        }

        private ItemDefinition _inUse;
        private float _inUseUntil;
        private bool _keepInUse;

        /// <summary>Whether something other than the thing picked on the hotbar is in the hand: what a job takes (null: the hand is empty for it), or the book that is read.</summary>
        public bool HoldsInUse(out ItemDefinition used)
        {
            used = _inUse;
            return Time.time < _inUseUntil || HoldsBook(out used);
        }

        /// <summary>The open book in both hands: while it is read, and nothing else is done.</summary>
        private bool HoldsBook(out ItemDefinition book)
        {
            book = null;
            ReadingState read = _gc.Session.Player.Reading;
            return read != null && Rig != null && Rig.Action == BodyAction.None && Vehicle == null && _gc.Session.Content.Items.TryGet(read.ItemId, out book);
        }

        /// <summary>
        /// What the hand holds for the next <paramref name="seconds"/> in place of the thing picked on the hotbar: the tool a job
        /// takes from the backpack, the can that is poured from; "" for an empty hand, null to leave it. The next action and
        /// <see cref="EndAction"/> put it away.
        /// </summary>
        public void HoldInUse(string itemId, float seconds)
        {
            if (itemId == null || Rig == null || Vehicle != null) return;
            ItemDefinition def = null;
            if (itemId.Length > 0 && !_gc.Session.Content.Items.TryGet(itemId, out def)) return;
            _inUse = def;
            _inUseUntil = Time.time + seconds;
            Rig.SetHeldItem(def, inUse: true);
        }

        /// <summary>What is seen in the hand now: what an action or a job uses, an open book while reading, or the thing picked on the hotbar.</summary>
        private void ShowInHand()
        {
            if (Time.time < _inUseUntil)
            {
                // The first deciliter replaces the empty can in its slot while the nozzle stays in the other hand.
                if (_inUse?.Id == FuelRules.JerrycanEmpty && Rig.Action == BodyAction.Pump)
                {
                    FuelService fuel = _gc.Session.Fuel;
                    if (fuel.Active && fuel.To.Point == FuelPoint.Jerrycan &&
                        _gc.Session.Player.Inventory.GetSlot(fuel.To.Slot).ItemId == FuelRules.Jerrycan)
                        _inUse = _gc.Session.Content.Items.Get(FuelRules.Jerrycan);
                }
                Rig.SetHeldItem(_inUse, inUse: true);
            }
            else if (HoldsBook(out ItemDefinition book)) Rig.SetHeldItem(book, true);
            else Rig.SetHeldItem(_gc.Session.EquippedItem);
        }

        /// <summary>How far from a handle the survivor stands to take it (the right hand's natural reach).</summary>
        private const float HandleStandOff = 0.45f;

        /// <summary>How far from something on the ground the survivor stands to pick it up (squatting, the hand reaches down in front of the feet).</summary>
        private const float PickStandOff = 0.3f;

        /// <summary>How far behind an infected's middle the survivor stands to take it down (the two bodies touch).</summary>
        private const float TakedownStandOff = 0.74f;

        /// <summary>How far from one lying on the ground the survivor stands to stamp on it.</summary>
        private const float StompStandOff = 0.55f;

        /// <summary>How far from a shelf or table top the survivor stands to take something from it.</summary>
        private const float TakeStandOff = 0.45f;

        private float _searchAt;
        private Vector3 _searchPoint;

        /// <summary>
        /// Takes something from a shelf or a table top at <paramref name="point"/>: steps up when it is out of
        /// reach, the right hand reaches it palm down, then (with <paramref name="thenSearch"/>, while a window
        /// is open) the hands search there. Returns the seconds until the hand is on it.
        /// </summary>
        public float TakeFrom(Vector3 point, bool thenSearch) => TakeFrom(point, thenSearch, null);

        private float TakeFrom(Vector3 point, bool thenSearch, System.Func<HandHold> track)
        {
            if (Rig == null) return 0f;
            System.Func<HandHold> hold = track ?? (() =>
            {
                Vector3 away = point - transform.position;
                away.y = 0f;
                return new HandHold(point, Vector3.down, away.sqrMagnitude > 1e-4f ? away.normalized : transform.forward);
            });
            float walk = Vehicle != null ? 0f : PlanApproach(point, TakeStandOff);
            _searchIn = null;
            if (walk > 0f)
            {
                _pendingAct = BodyAction.Reach;
                _pendingTarget = point;
                _pendingTrack = hold;
                _pendingAt = Time.time + walk;
            }
            else StartAct(BodyAction.Reach, point, hold);
            _actFace = point;
            _actFaceUntil = Time.time + walk + BodyActions.Duration(BodyAction.Reach) * 0.8f;
            _searchPoint = point;
            _searchAt = thenSearch ? Time.time + walk + BodyActions.Duration(BodyAction.Reach) * 0.9f : 0f;
            return walk + BodyActions.Duration(BodyAction.Reach) * BodyActions.Contact(BodyAction.Reach);
        }

        /// <summary>How close a swinging door's handle may come before the survivor steps back from it.</summary>
        private const float KeepClear = 0.42f;
        private const float ApproachSpeed = 2.2f;

        private BodyAction _pendingAct;
        private Vector3 _pendingTarget;
        private System.Func<HandHold> _pendingTrack;
        private float _pendingAt;
        private Vector3 _approachTo;
        private float _approachSpeed, _approachUntil;
        private System.Func<HandHold> _keepClearOf;
        private float _keepClearUntil;

        /// <summary>Plans a few steps to a spot <paramref name="standOff"/> from <paramref name="handle"/>, the right hand leading; returns the seconds they take (0 when already in reach).</summary>
        private float PlanApproach(Vector3 handle, float standOff, float aside = 0.15f)
        {
            Vector3 to = handle - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d < standOff + 0.15f) return 0f;
            Vector3 dir = to / d;
            // The right hand leads: stand a little to the left of the handle's line.
            Vector3 right = Vector3.Cross(Vector3.up, dir);
            _approachBy = _approachThen = null;
            _approachTo = handle - dir * standOff - right * aside;
            _approachTo.y = transform.position.y;
            float dist = Vector3.Distance(transform.position, _approachTo);
            float walk = Mathf.Min(dist / ApproachSpeed, 1.5f);
            _approachSpeed = dist / Mathf.Max(0.05f, walk);
            _approachUntil = Time.time + walk + 0.25f;
            return walk;
        }

        private void StartAct(BodyAction action, Vector3 target, System.Func<HandHold> track)
        {
            Rig.PlayAction(action, track != null ? track().Point : target, track);
            // While the hand rides a swinging door, step back out of its way.
            bool door = action == BodyAction.OpenDoor && track != null;
            _keepClearOf = door ? track : null;
            _keepClearUntil = door ? Time.time + BodyActions.Duration(action) : 0f;
        }

        /// <summary>Steps the body makes on its own: up to a handle, then clear of the door it pulls. False when there are none.</summary>
        private bool AutoStep(Vector2 move, float dt, out Vector3 wish, out float speed)
        {
            wish = Vector3.zero;
            speed = 0f;
            if (_pendingAct != BodyAction.None && Time.time >= _pendingAt)
            {
                BodyAction act = _pendingAct;
                _pendingAct = BodyAction.None;
                StartAct(act, _pendingTarget, _pendingTrack);
            }
            if (move.sqrMagnitude > 0.01f)
            {
                // The player's own movement takes over.
                _approachUntil = 0f;
                _keepClearUntil = 0f;
                if (OnWayToTake) _pendingAct = BodyAction.None;
                return false;
            }
            if (Time.time < _approachUntil)
            {
                Vector3 to = (_approachBy ?? _approachTo) - transform.position;
                to.y = 0f;
                float d = to.magnitude;
                if (_approachBy.HasValue && d < 0.12f)
                {
                    _approachBy = _approachThen;
                    _approachThen = null;
                    to = (_approachBy ?? _approachTo) - transform.position;
                    to.y = 0f;
                    d = to.magnitude;
                }
                if (d > 0.04f && dt > 0f)
                {
                    wish = to / d;
                    speed = Mathf.Min(_approachSpeed, d / dt);
                    return true;
                }
                // It stands: a step that ran on would turn the body after itself and away from what it came for.
                _approachUntil = 0f;
                _velocity = Vector3.zero;
            }
            if (Time.time < _keepClearUntil && _keepClearOf != null)
            {
                Vector3 away = transform.position - _keepClearOf().Point;
                away.y = 0f;
                float d = away.magnitude;
                if (d < KeepClear && d > 1e-3f && dt > 0f)
                {
                    wish = away / d;
                    speed = Mathf.Min(1.6f, (KeepClear + 0.08f - d) / dt);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Whether the survivor is stepping on their own (to a handle or clear of a door).</summary>
        public bool AutoStepping => Time.time < _approachUntil || Time.time < _keepClearUntil;

        /// <summary>Eases out of the current body action.</summary>
        public void EndAction()
        {
            Rig?.StopAction();
            _actFaceUntil = _inUseUntil = 0f;
            _pendingAct = BodyAction.None;
            _approachUntil = 0f;
            _keepClearUntil = 0f;
            _searchAt = 0f;
        }

        private Vector3 _actFace;
        private bool _aiming;

        /// <summary>Walking pace (toggled with Left Alt): slower and quieter than running.</summary>
        public bool IsWalking => _walkToggle;

        /// <summary>Holds the aim without the mouse (the scripted tour).</summary>
        public bool ScriptedAim { get; set; }

        /// <summary>Holding the aim (right button): the body faces the view while moving.</summary>
        public bool IsAiming => _aiming;
        private float _actFaceUntil;

        private PlacedPlan _railBuilding;
        internal PlacedPlan StairBuilding => _railBuilding;
        private float _railLookup;

        /// <summary>
        /// On a flight of stairs with a handrail within reach, the hand on that side takes it (not the right
        /// hand while it holds a tool or item). The building is looked up a few times a second.
        /// </summary>
        private void HoldRail(float dt)
        {
            _railLookup -= dt;
            if (_railLookup <= 0f)
            {
                _railLookup = 0.25f;
                WorldLayout layout = _gc.Session.World.Layout;
                _railBuilding = null;
                if (layout != null && layout.Plans.Count > 0) layout.RoomAt((transform.position + Vector3.up * 0.2f).ToSim(), out _railBuilding);
            }
            if (_railBuilding == null) return;
            if (!StairRails.Find(_railBuilding, transform.position, transform.forward, out HandHold hold, out bool right)) return;
            if (right && Rig.HoldsSomething) return;
            Rig.SetRail(right, hold, stair: true);
        }

        /// <summary>How long a blade or a tipped can goes on after its work is done: the stroke is ended, and the next of a row follows on without a break.</summary>
        private const float StrokeLingers = 0.35f;
        private float _strokeUntil;

        /// <summary>Ends held actions whose reason has gone (the fuel stopped, the container was closed, the blade is sharp), also on the way to where they begin.</summary>
        private void EndStaleAction()
        {
            BodyAction a = _pendingAct == BodyAction.Search ? _pendingAct : Rig.Action;
            // Whoever closes the window again does not go on round the shelf.
            if (OnWayToTake && _searchAt > 0f && !_gc.Ui.WindowOpen) EndAction();
            if (a == BodyAction.None) return;
            bool stale = false;
            if (a == BodyAction.Pump) stale = !_gc.Session.Fuel.Active;
            else if (a == BodyAction.Pour || a == BodyAction.Saw)
            {
                if (_gc.StrokeUnderWay) _strokeUntil = Time.time + StrokeLingers;
                stale = Time.time > _strokeUntil && !(a == BodyAction.Pour && _gc.Session.Fuel.Active);
            }
            else if (a == BodyAction.Search || a == BodyAction.Repair) stale = !_gc.Ui.WindowOpen && !_gc.HandsAtWork;
            if (stale) EndAction();
        }

        private void Update()
        {
            if (_gc?.Session == null || Flight.Active) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // the pause menu: hold the pose and the place
            if (Rig != null) EndStaleAction();
            if (_searchAt > 0f && Time.time >= _searchAt && Rig != null)
            {
                // After reaching in, search there while the window stays open.
                _searchAt = 0f;
                if (_gc.Ui.WindowOpen && Rig.Action != BodyAction.Search) StartAct(BodyAction.Search, TakesFrom, null);
            }
            if (Vehicle != null)
            {
                Rig.SetSteer(Vehicle.HandsTurn);
                // Hands on the rim (or the quad's grips), turning with the steering.
                Vehicle.SteeringHolds(out HandHold gripL, out HandHold gripR);
                Rig.SetGrips(gripL, gripR);
                Rig.SetDead(_gc.Session.Player.Vitals.IsDead);
                Rig.Doze(_gc.Sleeping);
                Rig.Animate(0f, false, true, dt);
                _gc.Session.ReportPlayerTransform(transform.position.ToSim(), transform.eulerAngles.y, new PlayerActivity { Driving = true });
                return;
            }
            PlayerState state = _gc.Session.Player;
            bool dead = state.Vitals.IsDead;
            if (UpdateClimb(dt, dead) || UpdateBed(dt, dead)) return;
            Rig.SetDead(dead);
            ShowInHand();
            ShowPack();

            Vector2 move = Vector2.zero;
            bool wantSprint = false, jump = false;
            _aiming = false;
            if (!dead && _gc.GameplayInputActive)
            {
                GameInput input = _gc.Input;
                move = input.Move.ReadValue<Vector2>();
                wantSprint = input.Sprinting;
                jump = input.Jump.WasPressedThisFrame();
                if (input.Crouch.WasPressedThisFrame()) ToggleCrouch();
                if (input.UsingPad) _walkToggle = !wantSprint && input.StrollsWith(ref move);
                else if (input.Walk.WasPressedThisFrame()) _walkToggle = !_walkToggle;
                // Holding the right button (when not placing) keeps the body facing the view: side steps and backpedalling.
                _aiming = input.Secondary.IsPressed() && !_gc.Build.IsPlacing;
            }
            if (!dead && ScriptedAim) _aiming = true;
            // Nobody runs behind a raised firearm.
            if (_gc.AimingGun) wantSprint = false;
            if (!dead && _scriptedMove.sqrMagnitude > 0f)
            {
                move = _scriptedMove;
                wantSprint = _scriptedSprint;
            }
            if (move.sqrMagnitude > 1f) move.Normalize();

            Transform cam = _gc.CameraRig.ViewTransform;
            Vector3 fwd = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
            if (fwd.sqrMagnitude < 0.01f) fwd = transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, fwd);
            Vector3 wish = fwd * move.y + right * move.x;
            Vector3 autoWish = Vector3.zero;
            float autoSpeed = 0f;
            bool auto = !dead && AutoStep(move, dt, out autoWish, out autoSpeed);
            if (auto) wish = autoWish;

            bool moving = wish.sqrMagnitude > 0.01f;
            IsSprinting = !auto && moving && wantSprint && !_crouching && _gc.Session.CanSprint && move.y > -0.2f;
            float speed = _crouching ? CrouchSpeed : IsSprinting ? SprintSpeed : _walkToggle ? WalkSpeed : RunSpeed;
            speed *= _gc.Session.SpeedMultiplier * _gc.CombatPace;
            if (auto) speed = autoSpeed;
            Vector3 target = wish * speed;
            // Ease into a stride over about 140 ms. Stops stay short enough for doorways.
            float accel = !_cc.isGrounded ? 3f : !moving ? 11f : 7f;
            // Steps of its own are short and exact (they must end on the spot); the player's are eased.
            if (auto) _velocity = target;
            else _velocity = Vector3.MoveTowards(_velocity, target, accel * Mathf.Max(speed, 1f) * dt);

            if (_cc.isGrounded)
            {
                if (_verticalSpeed < 0f) _verticalSpeed = -2f;
                if (jump && !_crouching)
                {
                    var leap = _gc.Session.Jump();
                    if (leap.Ok)
                    {
                        float obstacle = LowBarrier(_velocity);
                        Rig.Leap(obstacle);
                        float rise = obstacle > 0f ? obstacle + .22f : JumpHeight;
                        _verticalSpeed = Mathf.Sqrt(rise * -2f * Gravity);
                    }
                    else _gc.ToastThrottled(leap.Message, Afterfall.Domain.Events.Severity.Warning);
                }
            }
            _verticalSpeed += Gravity * dt;

            if (!dead) _cc.Move((_velocity + Vector3.up * _verticalSpeed) * dt);
            else if (_cc.enabled) _cc.Move(Vector3.up * _verticalSpeed * dt);
            TrackFall();

            HorizontalSpeed = new Vector3(_cc.velocity.x, 0, _cc.velocity.z).magnitude;
            if (!dead)
            {
                Vector3 face = Time.time < _faceAimUntil || _gc.Build.IsPlacing || _aiming ? fwd : _velocity;
                if (Time.time < _actFaceUntil && (HorizontalSpeed < 0.9f || AutoStepping)) face = FacesWay ? _velocity : _actFace - transform.position;
                else if (Time.time < _actFaceUntil) _actFaceUntil = 0f;
                Vector3 towed = WayToTowed();
                if (towed != Vector3.zero) face = towed;
                face.y = 0;
                if (face.sqrMagnitude > 0.04f)
                {
                    float targetYaw = Quaternion.LookRotation(face).eulerAngles.y;
                    // Taper ordinary turns as the body lines up. Keep precise aiming and contacts responsive.
                    bool directed = _aiming || auto || _gc.Build.IsPlacing || Time.time < _faceAimUntil || Time.time < _actFaceUntil;
                    float step = 720f * dt;
                    if (!directed)
                    {
                        float angle = Mathf.Abs(Mathf.DeltaAngle(_yaw, targetYaw));
                        step = angle < .25f ? angle : Mathf.Min(510f * dt, angle * (1f - Mathf.Exp(-17f * dt)));
                    }
                    _yaw = Mathf.MoveTowardsAngle(_yaw, targetYaw, step);
                    transform.rotation = Quaternion.Euler(0, _yaw, 0);
                }
            }
            ReadCondition(dt);
            Rig.SetMoveDirection(_cc.velocity, dt);
            if (!dead && _gc.Session.DraggedBody.IsValid) HoldAnkles();
            else if (!dead && !FeelAbout() && !_crouching) HoldRail(dt);
            Rig.KneelsToWork = Time.time < _kneelUntil;
            Rig.Animate(HorizontalSpeed, _crouching, _cc.isGrounded, dt);

            if (_cc.isGrounded) LastFooting = transform.position.ToSim();
            else if (transform.position.y < -50f) _gc.RecoverFall();

            _gc.Session.ReportPlayerTransform(transform.position.ToSim(), _yaw, new PlayerActivity
            {
                Moving = HorizontalSpeed > 0.3f,
                Sprinting = IsSprinting && HorizontalSpeed > 0.3f,
                Crouching = _crouching,
                Walking = _walkToggle && !IsSprinting
            });
        }

        /// <summary>Crouches, or stands up where there is room above.</summary>
        public void ToggleCrouch()
        {
            if (_crouching)
            {
                // Only stand up if there is room above.
                Vector3 bottom = transform.position + Vector3.up * (_cc.radius + 0.05f);
                if (Physics.SphereCast(bottom, _cc.radius * 0.9f, Vector3.up, out _, StandHeight - _cc.radius, Layers.SolidMask, QueryTriggerInteraction.Ignore)) return;
                _crouching = false;
                _cc.height = StandHeight;
            }
            else
            {
                _crouching = true;
                _cc.height = CrouchHeight;
            }
            _cc.center = new Vector3(0, _cc.height * 0.5f, 0);
        }
    }
}
