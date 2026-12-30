using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Cinemachine 3 camera setup: a third-person shoulder camera with obstacle avoidance and
    /// zoom, and an elevated strategic camera. The brain blends smoothly between them.
    /// </summary>
    public sealed partial class CameraRig : MonoBehaviour
    {
        private GameController _gc;
        private Camera _camera;
        private CinemachineBrain _brain;
        private CinemachineCamera _thirdPerson;
        private CinemachineThirdPersonFollow _follow;
        private CinemachineCamera _tacticalCam;
        private Transform _target;
        private float _yaw, _pitch = 12f;
        private float _distance = 4.2f;
        private float _shake;
        private bool _flight;
        private float _savedDistance;

        public Camera Camera => _camera;
        public Transform ViewTransform => _camera.transform;
        public TacticalCamera Tactical { get; private set; }
        public bool TacticalActive { get; private set; }

        /// <summary>The camera hangs behind the survivor: not in the strategic view, in flight, or where a scene has put it.</summary>
        internal bool FollowsSurvivor => !TacticalActive && !_flight && _brain.enabled;

        public static CameraRig Create(GameController gc, Transform player, AppSettings settings)
        {
            var root = new GameObject("CameraRig");
            var rig = root.AddComponent<CameraRig>();
            rig._gc = gc;

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            camGo.transform.SetParent(root.transform, false);
            rig._camera = camGo.AddComponent<Camera>();
            rig._camera.nearClipPlane = 0.1f;
            rig._camera.farClipPlane = 650f;
            var cull = new float[32];
            cull[Layers.Resource] = 260f;
            cull[Layers.Interactable] = 120f;
            cull[Layers.Zombie] = 160f;
            rig._camera.layerCullDistances = cull;
            // Cameras made in code start with post-processing off: turn on the grade, bloom and SMAA.
            CameraSetup.EnablePostProcessing(rig._camera);
            camGo.AddComponent<AudioListener>();
            rig._brain = camGo.AddComponent<CinemachineBrain>();
            rig._brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.9f);

            rig._target = new GameObject("CameraTarget").transform;
            rig._target.SetParent(root.transform, false);
            rig._target.position = player.position + Vector3.up * 1.6f;
            rig._yaw = player.eulerAngles.y;

            var tpGo = new GameObject("ThirdPersonCamera");
            tpGo.transform.SetParent(root.transform, false);
            rig._thirdPerson = tpGo.AddComponent<CinemachineCamera>();
            rig._thirdPerson.Follow = rig._target;
            rig._thirdPerson.Priority = 10;
            rig._thirdPerson.Lens = LensSettings.Default;
            rig._follow = tpGo.AddComponent<CinemachineThirdPersonFollow>();
            rig._follow.ShoulderOffset = new Vector3(0.55f, 0.2f, 0f);
            rig._follow.VerticalArmLength = 0.25f;
            rig._follow.CameraSide = 1f;
            rig._follow.CameraDistance = rig._distance;
            rig._follow.Damping = new Vector3(0.1f, 0.25f, 0.3f);
            CinemachineThirdPersonFollow.ObstacleSettings obstacles = rig._follow.AvoidObstacles;
            obstacles.Enabled = true;
            obstacles.CollisionFilter = Layers.Mask(Layers.Terrain, Layers.Structure, Layers.Prop) | 1;
            obstacles.IgnoreTag = "Player";
            obstacles.CameraRadius = 0.25f;
            obstacles.DampingIntoCollision = 0.05f;
            obstacles.DampingFromCollision = 0.4f;
            rig._follow.AvoidObstacles = obstacles;

            var tacGo = new GameObject("StrategicCamera");
            tacGo.transform.SetParent(root.transform, false);
            rig._tacticalCam = tacGo.AddComponent<CinemachineCamera>();
            rig._tacticalCam.Priority = 0;
            rig._tacticalCam.Lens = LensSettings.Default;
            rig.Tactical = tacGo.AddComponent<TacticalCamera>();
            rig.Tactical.Initialize(gc);
            rig.ApplySettings(settings);
            return rig;
        }

        public void ApplySettings(AppSettings s)
        {
            LensSettings lens = _thirdPerson.Lens;
            lens.FieldOfView = s.FieldOfView;
            lens.FarClipPlane = 650f;
            lens.NearClipPlane = 0.1f;
            _thirdPerson.Lens = lens;
            LensSettings tl = _tacticalCam.Lens;
            tl.FieldOfView = 50f;
            tl.FarClipPlane = 900f;
            tl.NearClipPlane = 0.5f;
            _tacticalCam.Lens = tl;
        }

        public void SetTactical(bool on, Vector3 focus)
        {
            TacticalActive = on;
            if (on) Tactical.Focus(focus, _yaw);
            _tacticalCam.Priority = on ? 20 : 0;
            _thirdPerson.Priority = on ? 0 : 10;
            // Time can be stopped while the camera still rises: it gets there all the same.
            _brain.IgnoreTimeScale = on;
        }

        /// <summary>
        /// Free flight: the camera sits at the (hidden) body with no shoulder offset, no collision
        /// and a full vertical look range, so it behaves like a spectator camera.
        /// </summary>
        public void SetFlight(bool on)
        {
            if (on == _flight) return;
            _flight = on;
            CinemachineThirdPersonFollow.ObstacleSettings obstacles = _follow.AvoidObstacles;
            obstacles.Enabled = !on;
            _follow.AvoidObstacles = obstacles;
            LensSettings lens = _thirdPerson.Lens;
            lens.FarClipPlane = on ? Mathf.Max(FlightFarClip, ViewDistance) : ViewDistance;
            _thirdPerson.Lens = lens;
            if (on)
            {
                _savedDistance = _distance;
                _distance = 0.01f;
                _follow.ShoulderOffset = Vector3.zero;
                _follow.VerticalArmLength = 0f;
                _follow.Damping = Vector3.zero;
            }
            else
            {
                _distance = _savedDistance > 0f ? _savedDistance : 4.2f;
                _follow.ShoulderOffset = new Vector3(0.55f, 0.2f, 0f);
                _follow.VerticalArmLength = 0.25f;
                _follow.Damping = new Vector3(0.1f, 0.25f, 0.3f);
                _pitch = Mathf.Clamp(_pitch, -40f, 70f);
            }
        }

        public bool Flying => _flight;

        private bool _vehicle;
        private float _vehicleSavedDistance;
        private float _lookIdle;

        /// <summary>A chase camera behind the vehicle: further back, centred, swinging round behind it when the mouse is left alone.</summary>
        public void SetVehicle(bool on)
        {
            if (on == _vehicle) return;
            _vehicle = on;
            if (on)
            {
                _vehicleSavedDistance = _distance;
                Chase();
            }
            else
            {
                SetFromSeat(false);
                _distance = _vehicleSavedDistance > 0f ? _vehicleSavedDistance : 4.2f;
                _follow.ShoulderOffset = new Vector3(0.55f, 0.2f, 0f);
                _follow.VerticalArmLength = 0.25f;
                _follow.Damping = new Vector3(0.1f, 0.25f, 0.3f);
            }
        }

        /// <summary>From the air the whole region should be visible.</summary>
        public const float FlightFarClip = 2500f;

        /// <summary>How far the shoulder camera sees: 650 m in the valley and the region, further in the basin (its skyline).</summary>
        public float ViewDistance { get; private set; } = 650f;

        /// <summary>The world (and the followed survivor) jumped by <paramref name="delta"/>: keep the camera where it was relative to them, without damping.</summary>
        public void OnWorldShifted(Vector3 delta)
        {
            transform.position += delta;
            if (_camera != null && _camera.transform.parent != transform) _camera.transform.position += delta;
            // The cameras follow the rig's own target, not the survivor: told of any other, they are left behind by as much and fly after.
            CinemachineCore.OnTargetObjectWarped(_target, delta);
        }

        /// <summary>The survivor was put somewhere else: the camera is behind them at once instead of flying over.</summary>
        public void Settle()
        {
            Vector3 anchor = _gc.Player.transform.position + Vector3.up * 1.6f;
            Vector3 delta = anchor - _target.position;
            if (delta.sqrMagnitude < 0.01f) return;
            _target.position = anchor;
            if (_camera != null) _camera.transform.position += delta;
            CinemachineCore.OnTargetObjectWarped(_target, delta);
            _thirdPerson.PreviousStateIsValid = false;
        }

        public void SetViewDistance(float metres)
        {
            ViewDistance = metres;
            LensSettings lens = _thirdPerson.Lens;
            lens.FarClipPlane = _flight ? Mathf.Max(FlightFarClip, metres) : metres;
            _thirdPerson.Lens = lens;
            if (_camera != null) _camera.farClipPlane = lens.FarClipPlane;
        }

        /// <summary>Points the shoulder camera (used by the scripted tour).</summary>
        public void Look(float yaw, float pitch)
        {
            _yaw = yaw;
            _pitch = _flight ? Mathf.Clamp(pitch, -85f, 85f) : Mathf.Clamp(pitch, -40f, 70f);
        }

        public void Shake(float amount)
        {
            if (_gc.Settings.CameraShake) _shake = Mathf.Max(_shake, amount);
        }

        private float _stairs, _stairPitch;

        private void FrameStairs(float dt)
        {
            PlayerCharacter p = _gc.Player;
            bool walking = FollowsSurvivor && !_vehicle && !p.Abed && !p.IsCrouching &&
                !_gc.Session.Player.Vitals.IsDead && !_gc.AimingGun;
            float pitch = 0f;
            float amount = walking ? StairRails.Framing(p.StairBuilding, p.transform.position, _yaw, out pitch) : 0f;
            if (amount <= 0f && _stairs <= 0f) return;
            if (amount > 0f) _stairPitch = _stairs <= 0f ? pitch : Mathf.MoveTowards(_stairPitch, pitch, 152f * dt);
            _stairs = _flight || _vehicle ? 0f : Mathf.MoveTowards(_stairs, amount, dt * 5f);
            float blend = _stairs * (1f - _aim);
            LensSettings lens = _thirdPerson.Lens;
            float normal = _gc.Settings.FieldOfView;
            lens.FieldOfView = Mathf.Lerp(normal, Mathf.Max(normal, 66f), blend) - AimNarrows * Mathf.SmoothStep(0f, 1f, _aim);
            _thirdPerson.Lens = lens;
            if (_flight || _vehicle)
            {
                _follow.Damping = new Vector3(.1f, .25f, .3f);
                return;
            }
            _follow.ShoulderOffset = Vector3.Lerp(Vector3.Lerp(RestShoulder, AimShoulder, Mathf.SmoothStep(0f, 1f, _aim)),
                new Vector3(.21f, 0f, 0f), blend);
            _follow.VerticalArmLength = .25f * (1f - blend);
            _follow.Damping = Vector3.Lerp(new Vector3(.1f, .25f, .3f), Vector3.one * .035f, blend);
        }

        private void LateUpdate()
        {
            if (_gc?.Player == null) return;
            float dt = Time.deltaTime;
            if (_flight)
            {
                // The flight body is the camera point; follow it exactly, whatever the speed.
                _target.position = _gc.Player.transform.position;
            }
            else
            {
                _target.position = Vector3.Lerp(_target.position, Anchor(dt) - Vector3.up * (.65f * _stairs * (1f - _aim)), 1f - Mathf.Exp(-20f * dt));
            }

            if (!TacticalActive && _gc.LookInputActive)
            {
                Vector2 look = _gc.Input.LookStep(_gc.Settings, dt, _gc.Player.IsAiming);
                _lookIdle = look.sqrMagnitude > 0.0001f ? 0f : _lookIdle + dt;
                if (_vehicle && _lookIdle > 1.2f && _gc.Player.Vehicle != null && _gc.Player.Vehicle.Speed > 3f)
                    _yaw = Mathf.MoveTowardsAngle(_yaw, _gc.Player.Vehicle.transform.eulerAngles.y, 90f * dt);
                _yaw += look.x;
                _pitch += _gc.Settings.InvertY ? look.y : -look.y;
                _pitch = _flight ? Mathf.Clamp(_pitch, -85f, 85f) : Mathf.Clamp(_pitch, -40f, 70f);
                float zoom = _gc.Input.Zoom.ReadValue<float>();
                if (Mathf.Abs(zoom) > 0.01f && !_gc.Build.IsPlacing && !_flight) _distance = Mathf.Clamp(_distance - Mathf.Sign(zoom) * 0.6f, 1.8f, _vehicle ? 14f : 9f);
                float glide = _gc.Input.PadZoom;
                if (Mathf.Abs(glide) > 0.2f && !_flight) _distance = Mathf.Clamp(_distance - glide * 6f * dt, 1.8f, _vehicle ? 14f : 9f);
            }
            AimView(dt);
            DriveView(dt);
            FrameStairs(dt);
            _follow.CameraDistance = _flight ? _distance : Mathf.Lerp(_follow.CameraDistance, Mathf.Lerp(WantedDistance, Mathf.Min(WantedDistance, 2.7f), _stairs), 1f - Mathf.Exp((_aim > 0f ? -18f : -10f) * dt));

            // Keep user pitch changes relative to the stair view and give the original view back on exit.
            float pitch = _stairs <= 0f ? _pitch : Mathf.Clamp(_pitch + (_stairPitch - 12f) * _stairs * (1f - _aim), -65f, 78f);
            Quaternion rot = Quaternion.Euler(pitch, _yaw, 0);
            if (_shake > 0f && dt > 0f)
            {
                _shake = Mathf.Max(0f, _shake - dt * 2.5f);
                rot *= Quaternion.Euler(Random.Range(-1f, 1f) * _shake * 2f, Random.Range(-1f, 1f) * _shake * 2f, 0);
            }
            _target.rotation = rot * Kicked(dt) * Trembled();
            ClearTheView();
            if (_fromSeat) SeatView();
        }

        /// <summary>Ray through the screen centre (third person, and everywhere with the gamepad) or the mouse cursor (strategic / menus).</summary>
        public Ray AimRay(bool useCursor)
        {
            if (useCursor && Mouse.current != null && !_gc.Input.UsingPad) return _camera.ScreenPointToRay(Mouse.current.position.ReadValue());
            return _camera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        }
    }
}
