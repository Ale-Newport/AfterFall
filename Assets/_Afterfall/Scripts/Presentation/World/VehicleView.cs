using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Vehicles;
using UnityEngine;
using UnityEngine.AI;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A vehicle in the scene: its model, hinged doors and turning wheels, a rigidbody on four
    /// wheel colliders, and the driving controls while the survivor is at the wheel. The domain
    /// <see cref="VehicleState"/> is authoritative; this reports where the body goes (driving
    /// telemetry, resting place) and what it hits (crashes, the infected). Far from the survivor
    /// the body is kinematic and still.
    /// </summary>
    [DefaultExecutionOrder(-10)] // Update moving door handles before character animation samples their poses.
    public sealed partial class VehicleView : EntityView, IInteractable
    {
        private const float ActiveRange = 90f;
        private const float DoorOpenDegrees = 62f;

        private GameController _gc;
        private Rigidbody _rb;
        private readonly WheelCollider[] _wheels = new WheelCollider[4];
        private Bodywork _body;
        private float[] _doorAngles = new float[0];
        private NavMeshObstacle _obstacle;
        private Vector3 _lastPos;
        private float _restReport, _crashCooldown, _upsideDown;
        private float _doorHold;
        private float[] _doorLatch = new float[0];
        private float _lidLatch;
        private Collider[] _colliders;
        private bool _settled, _waitingForTerrain;
        private Vector3 _waitingOffset;

        public VehicleDefinition Def { get; private set; }

        /// <summary>Where things are on its model: seat, handles, lamps, hooks.</summary>
        public Art.CarFigures Figures => _body.Kit.Figures;
        internal VehicleKit.Kit Kit => _body.Kit;
        internal Bodywork Body => _body;
        public Transform Seat { get; private set; }

        /// <summary>Throttle (−1 reverse … 1), steering (−1 … 1) and handbrake from the driver this frame.</summary>
        public float Throttle, Steer;
        public bool Handbrake;

        public float Speed => _rb != null ? _rb.linearVelocity.magnitude : 0f;
        public float ForwardSpeed => _rb != null ? Vector3.Dot(_rb.linearVelocity, transform.forward) : 0f;
        public float SideSpeed => _rb != null ? Vector3.Dot(_rb.linearVelocity, transform.right) : 0f;
        public bool Driven => _gc != null && _gc.Session.Player.VehicleId == Id;

        public static VehicleView Create(GameController gc, VehicleState v, VehicleDefinition def, Transform parent)
        {
            var go = new GameObject($"Vehicle_{def.Id}{v.Id}");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(v.Position.ToUnity() + Vector3.up * 0.05f, Quaternion.Euler(0f, v.Yaw, 0f));
            go.layer = Layers.Vehicle;
            var view = go.AddComponent<VehicleView>();
            view._gc = gc;
            view.Id = v.Id;
            view.Def = def;
            view.Build(v);
            // Light bars that stand side by side do not flash in step.
            view._flashClock = v.Id.Value % 7 * 0.1f;
            return view;
        }

        /// <summary>How far above its middle at rest a wheel's spring is fixed, so that the vehicle stands as it was modelled (m).</summary>
        private const float SpringAbove = HandlingRules.SuspensionTravel * (1f - HandlingRules.SpringRest);

        /// <summary>A wheel further than this from its place on the model has the wheels drawn by themselves (m).</summary>
        private const float WheelOff = 0.02f;

        private void Build(VehicleState v)
        {
            VehicleKit.Kit kit = VehicleKit.Of(Def.Visual);
            var model = new GameObject("Model") { layer = Layers.Vehicle };
            model.transform.SetParent(transform, false);
            _body = new Bodywork(model.transform, kit, "Whole", NumberPlates.Of(v));
            Art.CarFigures figures = kit.Figures;
            _doorAngles = new float[_body.Doors.Length];
            _doorLatch = new float[_body.Doors.Length];
            for (int i = 0; i < _body.Doors.Length; i++)
            {
                Art.CarDoor d = figures.Doors[i];
                var col = new GameObject("DoorCollider");
                col.transform.SetParent(_body.Doors[i].Pivot, false);
                var box = col.AddComponent<BoxCollider>();
                float length = d.Front - d.Back;
                box.center = new Vector3(d.Side * -0.03f, (d.Low + d.Belt) * 0.5f, -length * 0.5f);
                box.size = new Vector3(0.08f, d.Belt - d.Low, length * 0.92f);
            }

            _rb = gameObject.AddComponent<Rigidbody>();
            for (int i = 0; i < 4; i++)
            {
                var wgo = new GameObject("WheelCollider" + i);
                wgo.transform.SetParent(transform, false);
                wgo.transform.localPosition = figures.Wheels[i].Local() + Vector3.up * SpringAbove;
                wgo.layer = Layers.Vehicle;
                WheelCollider w = wgo.AddComponent<WheelCollider>();
                w.radius = Def.WheelRadius;
                w.mass = Def.Mass * 0.015f;
                w.suspensionDistance = HandlingRules.SuspensionTravel;
                w.forceAppPointDistance = HandlingRules.WheelForceHeight;
                JointSpring spring = w.suspensionSpring;
                spring.spring = Def.Mass * HandlingRules.SpringRate(Def);
                spring.damper = Def.Mass * 2.6f;
                spring.targetPosition = HandlingRules.SpringRest;
                w.suspensionSpring = spring;
                WheelFrictionCurve f = w.forwardFriction;
                f.stiffness = 1.6f;
                w.forwardFriction = f;
                WheelFrictionCurve s = w.sidewaysFriction;
                s.stiffness = 2.1f;
                w.sidewaysFriction = s;
                _wheels[i] = w;
            }

            // The body is solid as it is shaped: a few convex hulls round the lower body, the cabin and a box.
            foreach (Mesh solid in kit.Solids)
            {
                var go = new GameObject(solid.name);
                go.transform.SetParent(transform, false);
                var hull = go.AddComponent<MeshCollider>();
                hull.convex = true;
                hull.sharedMesh = solid;
            }

            Seat = new GameObject("Seat").transform;
            Seat.SetParent(transform, false);
            Seat.localPosition = figures.Seat.Local();

            _rb.mass = Def.Mass;
            _rb.linearDamping = 0.05f;
            _rb.angularDamping = 0.6f;
            _rb.interpolation = RigidbodyInterpolation.Interpolate;
            _rb.centerOfMass = new Vector3(0f, Def.MassHeight, 0.05f);

            _obstacle = gameObject.AddComponent<NavMeshObstacle>();
            _obstacle.shape = NavMeshObstacleShape.Box;
            _obstacle.center = new Vector3(0f, 0.7f, 0f);
            _obstacle.size = new Vector3(Def.SizeX + 0.2f, 1.4f, Def.SizeZ + 0.2f);
            _obstacle.carving = true;
            _obstacle.carveOnlyStationary = true;

            _colliders = GetComponentsInChildren<Collider>(true);
            Shapes.SetLayerRecursive(gameObject, Layers.Vehicle);
            _lastPos = transform.position;
            SetActivePhysics(false);
        }

        /// <summary>Near the survivor (or driven) the body is simulated; far away it is kinematic and still.</summary>
        private void SetActivePhysics(bool on)
        {
            if (_rb == null || _rb.isKinematic == !on) return;
            _rb.isKinematic = !on;
            if (!on) StandSolid();
            _rb.collisionDetectionMode = on ? CollisionDetectionMode.ContinuousDynamic : CollisionDetectionMode.Discrete;
            foreach (WheelCollider w in _wheels) w.enabled = on;
        }

        /// <summary>Puts the body at a saved or moved transform (loading, creative moves).</summary>
        public void Place(Vec3 position, float yaw)
        {
            _waitingForTerrain = false;
            _rb.position = position.ToUnity() + Vector3.up * 0.05f;
            _rb.rotation = Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(_rb.position, _rb.rotation);
            if (!_rb.isKinematic)
            {
                _rb.linearVelocity = Vector3.zero;
                _rb.angularVelocity = Vector3.zero;
            }
            _lastPos = transform.position;
        }

        /// <summary>The floating origin moved, and the vehicle with it: that is no distance driven.</summary>
        internal void Shifted() => _lastPos = transform.position;

        private void Update()
        {
            // (Unity's null check: the controller may already be destroyed while a reload replaces it.)
            if (_gc == null || _gc.Player == null || _gc.Session == null || !_gc.Session.World.Vehicles.TryGetValue(Id, out VehicleState v)) return;
            float dt = Time.deltaTime;
            bool driven = Driven;
            float dist = Vector3.Distance(_gc.Player.transform.position, transform.position);
            UpdateTowState(v);
            // A towed vehicle is pulled where the domain puts it (FixedUpdate), never by its own wheels.
            if (_waitingForTerrain && _gc.TerrainTiles != null)
                _waitingForTerrain = !_gc.TerrainTiles.IsReadyAt(transform.position + _waitingOffset);
            bool active = !Towed && (driven || dist < ActiveRange) && !_waitingForTerrain;
            if (active && _rb.isKinematic && _gc.TerrainTiles != null)
                active = _gc.TerrainTiles.IsReadyAt(transform.position);
            SetActivePhysics(active);
            UpdateAlarm(v);
            UpdateLightsAndEngine(v, dt);
            UpdateFitted(v, dt);
            UpdateDamage(v);
            UpdateDials(v, dt);
            _body.Tick(Vector3.Distance(_gc.CameraRig.Camera.transform.position, transform.position));
            _body.Bits = _ownBits | _lampBits | _barBits;

            // Doors: the driver's door swings open while someone gets in or out, others follow the saved state.
            _doorHold -= dt;
            for (int i = 0; i < _body.Doors.Length; i++)
            {
                if (_doorLatch[i] > 0f)
                {
                    // The survivor's hand is still on its way to the handle.
                    _doorLatch[i] -= dt;
                    continue;
                }
                bool open = (v.DoorsOpen & (1 << i)) != 0 || (i == 0 && _doorHold > 0f);
                // Doors ease open and swing shut a little faster, as a pushed door does.
                float target = open ? DoorOpenDegrees : 0f;
                if (_doorAngles[i] == target) continue;
                float speed = open ? 150f : 230f;
                _doorAngles[i] = Mathf.MoveTowards(_doorAngles[i], target, speed * dt * (0.35f + 0.65f * Mathf.Sin(Mathf.Clamp01(Mathf.Abs(_doorAngles[i] - target) / DoorOpenDegrees + 0.15f) * Mathf.PI * 0.5f)));
                _body.Stand(_body.Doors[i], _doorAngles[i] / DoorOpenDegrees);
            }
            Swing(_body.Bonnet, v.HoodOpen, 90f * dt);
            if (_lidLatch > 0f) _lidLatch -= dt;
            else foreach (Bodywork.Flap lid in _body.Lids) Swing(lid, v.TrunkOpen, 130f * dt);
            Swing(_body.Glovebox, v.GloveboxOpen, 220f * dt);
            if (!_settled && !_rb.isKinematic && dist < 60f) SettleIfBlocked(v);

            bool apart = driven || Towed;
            for (int i = 0; i < 4; i++)
            {
                if (!_wheels[i].enabled) continue;
                _wheels[i].GetWorldPose(out Vector3 p, out Quaternion q);
                _body.Wheels[i].SetPositionAndRotation(p, q);
                apart |= Mathf.Abs(_body.Wheels[i].localPosition.y - Def.WheelRadius) > WheelOff;
            }
            // Once they have rolled they stay as they came to rest.
            if (apart) _body.Live = true;
            else if (_body.Live && dist > ActiveRange) _body.Live = false;
            UpdateChain(v);

            if (driven)
            {
                float metres = Vector3.Distance(new Vector3(_lastPos.x, 0f, _lastPos.z), new Vector3(transform.position.x, 0f, transform.position.z));
                _gc.Session.Vehicles.ReportDriving(Id, transform.position.ToSim(), transform.eulerAngles.y, metres, Mathf.Abs(Throttle), dt, Speed, Revs);
                _lastPos = transform.position;
                _obstacle.enabled = false;
            }
            else if (Towed)
            {
                // Moving with its tower: no NavMesh carving, and the domain already knows where it is.
                _obstacle.enabled = false;
                _lastPos = transform.position;
            }
            else
            {
                _obstacle.enabled = true;
                _restReport -= dt;
                if (_restReport <= 0f && !_rb.isKinematic)
                {
                    // A parked vehicle settling or pushed: keep the saved transform where it really is.
                    _restReport = 0.5f;
                    if ((transform.position - v.Position.ToUnity()).sqrMagnitude > 0.01f)
                        _gc.Session.Vehicles.ReportResting(Id, transform.position.ToSim(), transform.eulerAngles.y);
                }
                _lastPos = transform.position;
            }
        }

        private void FixedUpdate()
        {
            if (Towed && _rb != null && _gc != null && _gc.Session != null && _gc.Session.World.Vehicles.TryGetValue(Id, out VehicleState towed))
            {
                PullAlong(towed);
                return;
            }
            if (_rb == null || _rb.isKinematic || _gc == null || _gc.Player == null || _gc.Session == null || !_gc.Session.World.Vehicles.TryGetValue(Id, out VehicleState v)) return;
            bool driven = Driven;
            MeetBodies();
            if (driven && _gc.TerrainTiles != null && _rb.linearVelocity.sqrMagnitude > 1f)
            {
                Vector3 velocity = _rb.linearVelocity;
                Vector3 lead = new Vector3(velocity.x, 0f, velocity.z);
                Vector3 probe = lead * Time.fixedDeltaTime + lead.normalized * (Def.SizeZ * 0.5f + 1f);
                if (!_gc.TerrainTiles.IsReadyAt(transform.position + probe))
                {
                    _waitingOffset = probe;
                    _waitingForTerrain = true;
                    _gc.TerrainTiles.Prefetch(transform.position + probe);
                    _rb.linearVelocity = Vector3.zero;
                    _rb.angularVelocity = Vector3.zero;
                    SetActivePhysics(false);
                    return;
                }
            }
            float fwd = ForwardSpeed;
            Drive(v, driven, fwd);
            // Downforce and a gentle self-righting torque keep it planted.
            _rb.AddForce(-transform.up * Mathf.Abs(fwd) * Def.Mass * 0.08f);
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            if (tilt > 25f) _rb.AddTorque(Vector3.Cross(transform.up, Vector3.up) * Def.Mass * 4f * (tilt - 25f) / 45f, ForceMode.Force);
            _upsideDown = tilt > 75f && _rb.linearVelocity.magnitude < 1f ? _upsideDown + Time.fixedDeltaTime : 0f;
            if (_upsideDown > 2.5f)
            {
                // Stuck on its side or roof: set it back on its wheels where it is.
                _upsideDown = 0f;
                _rb.position += Vector3.up * 1.2f;
                _rb.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                _rb.angularVelocity = Vector3.zero;
            }
            _crashCooldown -= Time.fixedDeltaTime;
        }

        private void OnCollisionEnter(Collision c)
        {
            if (_gc == null || _gc.Session == null) return;
            float speed = c.relativeVelocity.magnitude;
            // Bodies are met before they touch it (VehicleView.Impacts).
            if (c.collider.gameObject.layer == Layers.Zombie || c.collider.gameObject.layer == Layers.Character) return;
            if (speed < 6f || _crashCooldown > 0f || c.contactCount == 0) return;
            // A fast car can brush the highway along its tangent. Only motion into the contact delivers a hit.
            float impactSpeed = 0f;
            for (int i = 0; i < c.contactCount; i++)
                impactSpeed = Mathf.Max(impactSpeed, Mathf.Abs(Vector3.Dot(c.relativeVelocity, c.GetContact(i).normal)));
            if (impactSpeed < 6f) return;
            _crashCooldown = 0.6f;
            Vector3 middle = Vector3.zero, eye = _gc.CameraRig.Camera.transform.position;
            for (int i = 0; i < c.contactCount; i++) middle += c.GetContact(i).point / c.contactCount;
            Vector3 mark = transform.InverseTransformPoint(middle);
            _gc.Session.Vehicles.ReportCrash(Id, impactSpeed, new Vec3(mark.x, mark.y, mark.z));
            _nextLook = 0f;
            WorldEffects.Impact(middle, eye, impactSpeed / 20f);
            if (impactSpeed > 8f) WorldEffects.Sparks(middle, eye);
            if (Driven) _gc.CameraRig.Shake(Mathf.Clamp01(impactSpeed / 20f));
            _gc.Audio?.Crash(middle, impactSpeed);
        }

        /// <summary>Moves a lid towards open or shut by up to <paramref name="degrees"/>.</summary>
        private void Swing(Bodywork.Flap flap, bool open, float degrees)
        {
            float target = open ? 1f : 0f;
            if (flap != null && flap.Share != target) _body.Stand(flap, Mathf.MoveTowards(flap.Share, target, degrees / Mathf.Abs(flap.Swing)));
        }

        /// <summary>
        /// A vehicle the world placed (never moved by anyone) that finds itself overlapping a building, a
        /// prop or another vehicle when its surroundings appear is moved to the nearest clear spot, so no
        /// parked car is ever left inside a wall (or launched out of one by the physics).
        /// </summary>
        private void SettleIfBlocked(VehicleState v)
        {
            _settled = true;
            if (v.Known || v.OdometerMetres > 0.0 || v.DebugSpawned) return;
            int blockers = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Vehicle);
            Vector3 half = new Vector3(Def.SizeX * 0.5f, Def.SizeY * 0.4f, Def.SizeZ * 0.5f);
            if (!Blocked(transform.position, transform.rotation, half, blockers)) return;
            for (float r = 2f; r <= 16f; r += 2f)
                for (int k = 0; k < 12; k++)
                {
                    float a = k * 30f;
                    Vector3 p = transform.position + Quaternion.Euler(0f, a, 0f) * Vector3.forward * r;
                    if (!Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out RaycastHit ground, 60f, Layers.Mask(Layers.Terrain) | 1, QueryTriggerInteraction.Ignore)) continue;
                    p.y = ground.point.y;
                    if (Vector3.Angle(ground.normal, Vector3.up) > 12f || Blocked(p, transform.rotation, half, blockers)) continue;
                    Place(p.ToSim(), transform.eulerAngles.y);
                    _gc.Session.Vehicles.ReportResting(Id, p.ToSim(), transform.eulerAngles.y);
                    return;
                }
        }

        private bool Blocked(Vector3 at, Quaternion rot, Vector3 half, int mask)
        {
            foreach (Collider c in Physics.OverlapBox(at + Vector3.up * (half.y + 0.35f), half, rot, mask, QueryTriggerInteraction.Ignore))
                if (!c.transform.IsChildOf(transform)) return true;
            return false;
        }

        /// <summary>Holds the driver's door open for a moment (getting in or out).</summary>
        public void SwingDriverDoor() => _doorHold = 1.1f;

        /// <summary>Where someone getting out stands: beside the driver's door, or the other side if that is blocked.</summary>
        public bool ExitSpot(out Vector3 spot)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 p = transform.TransformPoint(new Vector3(side * (Def.SizeX * 0.5f + 0.7f), 0f, Seat.localPosition.z));
                if (SafeGround.TryFind(_gc, p, p.y + 1.6f, 1.6f, out spot)) return true;
            }
            Vector3 behind = transform.TransformPoint(new Vector3(0f, 0f, -(Def.SizeZ * 0.5f + 1.2f)));
            return SafeGround.TryFind(_gc, behind, behind.y + 2f, 6f, out spot);
        }

        /// <summary>The camera ignores the driven vehicle's own colliders.</summary>
        public void SetCameraIgnored(bool ignored)
        {
            foreach (Collider c in _colliders)
                if (c != null) c.gameObject.tag = ignored ? "Player" : "Untagged";
        }

        // (Interaction with the vehicle's parts: VehicleView.Parts.cs.)
    }
}
