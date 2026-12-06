using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Third-person survivor movement: camera-relative walking, running, stamina-limited
    /// sprinting, crouching, jumping and gravity on a CharacterController. The physical
    /// transform is reported to the simulation every frame.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class PlayerCharacter : MonoBehaviour
    {
        public const float WalkSpeed = 2.4f;
        public const float RunSpeed = 4.6f;
        public const float SprintSpeed = 7.2f;
        public const float CrouchSpeed = 1.7f;
        public const float JumpHeight = 1.05f;
        public const float Gravity = -22f;
        private const float StandHeight = 1.8f;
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
            Vehicle = v;
            _cc.enabled = false;
            transform.SetParent(v.Seat, false);
            transform.localPosition = Vector3.zero;
            transform.localRotation = Quaternion.identity;
            _velocity = Vector3.zero;
            _verticalSpeed = 0f;
            bool atv = v.Def.Category == Afterfall.Domain.Vehicles.VehicleCategory.Atv;
            Rig.SetSeated(true, atv ? 0.32f : 0f, atv ? 0.12f : 0.5f);
            Rig.SetHeldItem(null);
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
            cc.radius = 0.35f;
            cc.center = new Vector3(0, StandHeight * 0.5f, 0);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;
            cc.skinWidth = 0.04f;
            var p = go.AddComponent<PlayerCharacter>();
            p._gc = gc;
            p._cc = cc;
            p._yaw = yaw;
            p.Rig = HumanoidRig.Create(go.transform, SurvivorPalette, false);
            p.Rig.GroundFeet = true;
            p.Flight = go.AddComponent<FreeFlight>();
            p.Flight.Initialize(gc, cc);
            Shapes.SetLayerRecursive(p.Rig.gameObject, Layers.Character);
            return p;
        }

        /// <summary>True while the survivor stands on something (the character controller's ground contact).</summary>
        public bool IsGrounded => _cc != null && _cc.isGrounded;

        public void Teleport(Vector3 position)
        {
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
        public float Act(BodyAction action, Vector3 target)
        {
            if (Rig == null) return 0f;
            Rig.PlayAction(action, target);
            _actFace = target;
            _actFaceUntil = Time.time + (BodyActions.Held(action) ? 1e6f : BodyActions.Duration(action) * 0.8f);
            return BodyActions.Duration(action) * BodyActions.Contact(action);
        }

        /// <summary>Eases out of the current body action.</summary>
        public void EndAction()
        {
            Rig?.StopAction();
            _actFaceUntil = 0f;
        }

        private Vector3 _actFace;
        private bool _aiming;

        /// <summary>Walking pace (toggled with Left Alt): slower and quieter than running.</summary>
        public bool IsWalking => _walkToggle;

        /// <summary>Holding the aim (right button): the body faces the view while moving.</summary>
        public bool IsAiming => _aiming;
        private float _actFaceUntil;

        /// <summary>Ends held actions whose reason has gone (the fuel stopped, the container was closed).</summary>
        private void EndStaleAction()
        {
            BodyAction a = Rig.Action;
            if (a == BodyAction.None) return;
            bool stale = false;
            if (a == BodyAction.Pump || a == BodyAction.Pour) stale = !_gc.Session.Fuel.Active;
            else if (a == BodyAction.Search || a == BodyAction.Repair) stale = !_gc.Ui.WindowOpen;
            if (stale) EndAction();
        }

        private void Update()
        {
            if (_gc?.Session == null || Flight.Active) return;
            float dt = Time.deltaTime;
            if (Rig != null) EndStaleAction();
            if (Vehicle != null)
            {
                Rig.SetSteer(Vehicle.Steer);
                Rig.SetDead(_gc.Session.Player.Vitals.IsDead);
                Rig.Animate(0f, false, true, dt);
                _gc.Session.ReportPlayerTransform(transform.position.ToSim(), transform.eulerAngles.y, new PlayerActivity { Driving = true });
                return;
            }
            PlayerState state = _gc.Session.Player;
            bool dead = state.Vitals.IsDead;
            Rig.SetDead(dead);
            Rig.SetHeldItem(_gc.Session.EquippedItem);

            Vector2 move = Vector2.zero;
            bool wantSprint = false, jump = false;
            _aiming = false;
            if (!dead && _gc.GameplayInputActive)
            {
                GameInput input = _gc.Input;
                move = input.Move.ReadValue<Vector2>();
                wantSprint = input.Sprint.IsPressed();
                jump = input.Jump.WasPressedThisFrame();
                if (input.Crouch.WasPressedThisFrame()) ToggleCrouch();
                if (input.Walk.WasPressedThisFrame()) _walkToggle = !_walkToggle;
                // Holding the right button (when not placing) keeps the body facing the view: side steps and backpedalling.
                _aiming = input.Secondary.IsPressed() && !_gc.Build.IsPlacing;
            }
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

            bool moving = wish.sqrMagnitude > 0.01f;
            IsSprinting = moving && wantSprint && !_crouching && _gc.Session.CanSprint && move.y > -0.2f;
            float speed = _crouching ? CrouchSpeed : IsSprinting ? SprintSpeed : _walkToggle ? WalkSpeed : RunSpeed;
            speed *= _gc.Session.SpeedMultiplier;
            Vector3 target = wish * speed;
            float accel = _cc.isGrounded ? 14f : 3f;
            _velocity = Vector3.MoveTowards(_velocity, target, accel * speed * dt + 0.01f);

            if (_cc.isGrounded)
            {
                if (_verticalSpeed < 0f) _verticalSpeed = -2f;
                if (jump && !_crouching && _gc.Session.Player.Vitals.Stamina > 5f)
                {
                    _verticalSpeed = Mathf.Sqrt(JumpHeight * -2f * Gravity);
                    _gc.Session.Player.Vitals.Stamina -= 5f;
                }
            }
            _verticalSpeed += Gravity * dt;

            if (!dead) _cc.Move((_velocity + Vector3.up * _verticalSpeed) * dt);
            else if (_cc.enabled) _cc.Move(Vector3.up * _verticalSpeed * dt);

            HorizontalSpeed = new Vector3(_cc.velocity.x, 0, _cc.velocity.z).magnitude;
            if (!dead)
            {
                Vector3 face = Time.time < _faceAimUntil || _gc.Build.IsPlacing || _aiming ? fwd : _velocity;
                if (Time.time < _actFaceUntil && HorizontalSpeed < 0.9f) face = _actFace - transform.position;
                else if (Time.time < _actFaceUntil) _actFaceUntil = 0f;
                face.y = 0;
                if (face.sqrMagnitude > 0.04f)
                {
                    float targetYaw = Quaternion.LookRotation(face).eulerAngles.y;
                    _yaw = Mathf.MoveTowardsAngle(_yaw, targetYaw, 720f * dt);
                    transform.rotation = Quaternion.Euler(0, _yaw, 0);
                }
            }
            Rig.SetMoveDirection(_cc.velocity, dt);
            Rig.Animate(HorizontalSpeed, _crouching, _cc.isGrounded, dt);

            if (transform.position.y < -50f) Teleport(_gc.Session.Player.WorldSpawn.ToUnity() + Vector3.up);

            _gc.Session.ReportPlayerTransform(transform.position.ToSim(), _yaw, new PlayerActivity
            {
                Moving = HorizontalSpeed > 0.3f,
                Sprinting = IsSprinting && HorizontalSpeed > 0.3f,
                Crouching = _crouching,
                Walking = _walkToggle && !IsSprinting
            });
        }

        private void ToggleCrouch()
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
