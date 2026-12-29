using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // How it drives. The rules (gears, ground, steering, brakes) are DrivetrainRules, SurfaceRules and HandlingRules; here they
    // meet the wheels.
    public sealed partial class VehicleView
    {
        private const float ReverseKmh = 25f;

        private readonly RoadSurface[] _under = new RoadSurface[4];
        private readonly bool[] _touches = new bool[4];
        private readonly float[] _along = new float[4], _travel = new float[4];
        private Gearbox _box;
        private float _hands, _airDrag;

        /// <summary>Turns of the engine a minute (0 when it is off).</summary>
        public float Rpm => _box?.Rpm ?? 0f;

        /// <summary>0 idle .. 1 redline.</summary>
        public float Revs => _box?.Revs ?? 0f;

        /// <summary>-1 reverse, 1 and up forward.</summary>
        public int Gear => _box?.Gear ?? 1;

        /// <summary>Between two gears.</summary>
        public bool Shifting => _box != null && _box.Shifting;

        /// <summary>How far the tyres slide: 0 rolling .. 1 a skid that is heard and leaves marks.</summary>
        public float Slip { get; private set; }

        /// <summary>What most of the wheels stand on.</summary>
        public RoadSurface Surface { get; private set; }

        /// <summary>0 dry .. 1 soaked, under the wheels.</summary>
        public float Wet { get; private set; }

        /// <summary>Wheels on the ground.</summary>
        public int WheelsDown { get; private set; }

        /// <summary>The foot is on the brake.</summary>
        public bool Braking { get; private set; }

        /// <summary>The front wheels' angle now (degrees).</summary>
        public float WheelAngle { get; private set; }

        /// <summary>
        /// How far the driver's hands have turned the wheel (-1 left .. 1 right): the steering as it reaches the front wheels, not the
        /// key, which would throw the hands from one side to the other in a single frame; evened out between the physics steps.
        /// </summary>
        public float HandsTurn { get; private set; }

        private float _kmhShown, _rpmShown;

        /// <summary>The steering wheel follows the hands, the needles what they measure, a little late; with the engine off that of the revs rests.</summary>
        private void UpdateDials(VehicleState v, float dt)
        {
            // Nobody has been near enough to see any of it.
            if (_body.Steering == null) return;
            HandsTurn = Mathf.Lerp(HandsTurn, _hands, 1f - Mathf.Exp(-30f * dt));
            float late = 1f - Mathf.Exp(-10f * dt);
            _kmhShown = Mathf.Lerp(_kmhShown, Mathf.Abs(ForwardSpeed) * 3.6f, late);
            _rpmShown = Mathf.Lerp(_rpmShown, v.EngineOn ? Rpm : 0f, late);
            _body.Turn(HandsTurn, _kmhShown / (IsAtv ? Art.CarForge.QuadSpeedEnd : Art.CarForge.SpeedEnd), _rpmShown / Art.CarForge.RevsEnd, v.Fuel / Mathf.Max(1f, VehicleFitRules.FuelCapacity(v, Def, _gc.Session.Content.Items)));
        }

        /// <summary>One physics step with somebody at the wheel, or rolling to a stop without.</summary>
        private void Drive(VehicleState v, bool driven, float fwd)
        {
            if (_box == null)
            {
                _box = new Gearbox(Def);
                _airDrag = DrivetrainRules.AirDrag(Def);
                _wheels[0].ConfigureVehicleSubsteps(5f, 12, 15);
                // Air and road hold it back by their own rules below.
                _rb.linearDamping = 0f;
            }
            float dt = Time.fixedDeltaTime, speed = _rb.linearVelocity.magnitude;
            Feel();
            float throttle = driven ? Throttle : 0f;
            bool braking = throttle < -0.05f ? fwd > 0.6f : throttle > 0.05f && fwd < -0.6f;
            bool reversing = driven && throttle < -0.05f && !braking;
            Braking = braking || (driven && Handbrake);

            // The engine, through the gears.
            float turning = 0f;
            int powered = Def.FourWheelDrive ? 4 : 2;
            for (int i = 0; i < powered; i++) turning += _wheels[i].rpm / powered;
            bool over = reversing ? -fwd * 3.6f > ReverseKmh : fwd * 3.6f > TopKmh(v) + 2f;
            float motor = _box.Step(turning, braking || over || !driven ? 0f : throttle, v.EngineOn, reversing || (throttle > -0.05f && throttle < 0.05f && _box.Gear < 0 && fwd < -0.3f), dt, out float holding);
            motor *= Mathf.Lerp(0.45f, 1f, v.Engine / 100f);

            // The fitted brakes bite harder or softer than the vehicle's own.
            float brakeTorque = VehicleFitRules.BrakeTorque(v, Def, _gc.Session.Content.Items);
            float brake = braking ? brakeTorque * Mathf.Abs(throttle) : driven && Mathf.Abs(throttle) <= 0.05f && Mathf.Abs(fwd) < 0.4f ? brakeTorque * 0.2f : 0f;
            bool hand = !driven || Handbrake, assisted = Def.Category != VehicleCategory.Atv;

            float tyres = Mathf.Lerp(0.6f, 1f, v.Tyres / 100f) * Def.TyreGrip, under = SurfaceRules.Grip(Surface, Wet) * tyres;
            _hands = HandlingRules.Steer(_hands, driven ? Steer : 0f, dt);
            WheelAngle = _hands * HandlingRules.SteerLimit(Def.MaxSteerDegrees, fwd, under, Def.WheelFrontZ - Def.WheelRearZ);

            float drag = 0f;
            for (int i = 0; i < 4; i++)
            {
                WheelCollider w = _wheels[i];
                bool front = i < 2, pulls = Def.FourWheelDrive || front;
                if (front) w.steerAngle = WheelAngle;
                float grip = SurfaceRules.Grip(_under[i], Wet) * tyres;
                w.motorTorque = pulls ? motor / powered * HandlingRules.Drive(assisted, _along[i]) : 0f;
                float held = brake * HandlingRules.Brake(assisted && !hand, _along[i], fwd) + (pulls && speed > 1f ? holding / powered : 0f);
                w.brakeTorque = held + (hand && !front ? brakeTorque * 0.8f : 0f) + (!driven ? brakeTorque * 0.4f : 0f);
                float along = HandlingRules.ForwardGrip * grip * (pulls && motor != 0f ? SurfaceRules.Traction(_under[i], Def.FourWheelDrive) : 1f);
                float across = HandlingRules.SideGrip * grip * (driven && Handbrake && !front ? HandlingRules.HandbrakeGrip : 1f);
                SetGrip(w, along, across);
                if (_touches[i]) drag += DrivetrainRules.RollingForce(Def, _under[i], speed) * 0.25f;
            }
            LevelAxle(0);
            LevelAxle(2);
            if (speed > 0.05f)
            {
                float force = drag + _airDrag * speed * speed;
                _rb.AddForce(-_rb.linearVelocity / speed * Mathf.Min(force, speed / dt * Def.Mass));
            }
        }

        private static void SetGrip(WheelCollider w, float along, float across)
        {
            WheelFrictionCurve f = w.forwardFriction;
            if (Mathf.Abs(f.stiffness - along) > 0.01f)
            {
                f.stiffness = along;
                w.forwardFriction = f;
            }
            WheelFrictionCurve s = w.sidewaysFriction;
            if (Mathf.Abs(s.stiffness - across) > 0.01f)
            {
                s.stiffness = across;
                w.sidewaysFriction = s;
            }
        }

        /// <summary>How far the body's own ground line is above the soles of its wheels now (m, below zero: under them).</summary>
        public float RideHeight
        {
            get
            {
                float sum = 0f;
                foreach (WheelCollider w in _wheels)
                {
                    w.GetWorldPose(out Vector3 p, out _);
                    sum += Def.WheelRadius - transform.InverseTransformPoint(p).y;
                }
                return sum / _wheels.Length;
            }
        }

        /// <summary>What each wheel stands on, how far it slides, and how wet it is there.</summary>
        private void Feel()
        {
            Wet = _gc.Wet != null ? _gc.Wet.Film : Mathf.Clamp01(_gc.Session.WeatherNow.Rain);
            WheelsDown = 0;
            float slides = 0f;
            for (int i = 0; i < 4; i++)
            {
                _touches[i] = _wheels[i].GetGroundHit(out WheelHit hit);
                _along[i] = 0f;
                _travel[i] = 1f;
                if (!_touches[i]) continue;
                WheelsDown++;
                _along[i] = hit.forwardSlip;
                slides = Mathf.Max(slides, SlipOf(hit));
                _travel[i] = Mathf.Clamp01((-_wheels[i].transform.InverseTransformPoint(hit.point).y - Def.WheelRadius) / _wheels[i].suspensionDistance);
                // Only the terrain is anything but a road, a floor or a deck.
                _under[i] = hit.collider != null && hit.collider.gameObject.layer == Layers.Terrain && _gc.TerrainTiles != null ? _gc.TerrainTiles.SurfaceAt(hit.point) : RoadSurface.Asphalt;
            }
            // Evened out over a tenth of a second: the brakes let go of a wheel many times in one.
            float slip = _rb.linearVelocity.sqrMagnitude > 2f || Mathf.Abs(_wheels[0].rpm) > 60f ? Mathf.Clamp01(slides) : 0f;
            Slip = Mathf.Lerp(Slip, slip, 1f - Mathf.Exp(-10f * Time.fixedDeltaTime));
            if (Slip < 0.005f) Slip = 0f;
            // The ground under two wheels or more; on the verge the looser side counts.
            int best = 0;
            for (int i = 0; i < 4; i++)
            {
                int same = 0;
                for (int j = 0; j < 4; j++)
                    if (_touches[j] && _touches[i] && _under[j] == _under[i]) same++;
                if (same < best || same == 0 || (same == best && SurfaceRules.Grip(_under[i], Wet) >= SurfaceRules.Grip(Surface, Wet))) continue;
                best = same;
                Surface = _under[i];
            }
        }

        /// <summary>The bar between two wheels: the body leans into a bend, it does not fall over in it.</summary>
        private void LevelAxle(int left)
        {
            int right = left + 1;
            float force = (_travel[left] - _travel[right]) * Def.Mass * HandlingRules.RollBar(Def);
            if (_touches[left]) _rb.AddForceAtPosition(transform.up * -force, _wheels[left].transform.position);
            if (_touches[right]) _rb.AddForceAtPosition(transform.up * force, _wheels[right].transform.position);
        }
    }
}
