using System;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>
    /// Engine, gearbox and the forces that hold a vehicle back. The definition gives the pull and the top speed; the gears share
    /// the pull out over the speeds between, and air and road take it away again exactly at the top.
    /// </summary>
    public static class DrivetrainRules
    {
        public const float ShiftSeconds = 0.25f, Gravity = 9.81f;

        /// <summary>First gear pulls this much harder than <see cref="VehicleDefinition.MotorTorque"/>, which is the vehicle's plain pull.</summary>
        public const float FirstGearPull = 1.28f;

        private const float ReverseRatio = 3.4f, EngineBraking = 0.12f, TopShare = 0.86f;
        private static readonly float[] Ratios = { 3.2f, 2.1f, 1.5f, 1.15f, 0.9f };

        /// <summary>Forward gears.</summary>
        public static int Gears => Ratios.Length;

        public static float Idle(VehicleDefinition def) => def.Category == VehicleCategory.Atv ? 1100f : 800f;
        public static float Redline(VehicleDefinition def) => def.Category == VehicleCategory.Atv ? 7500f : 5800f;

        /// <summary>1..<see cref="Gears"/>, or -1 for reverse.</summary>
        public static float Ratio(int gear) => gear < 0 ? ReverseRatio : Ratios[Math.Max(1, Math.Min(Gears, gear)) - 1];

        /// <summary>Engine turns per wheel turn behind the gearbox: such that the last gear ends at the top speed.</summary>
        public static float FinalDrive(VehicleDefinition def) =>
            Redline(def) * TopShare / (WheelRpm(def, def.MaxSpeedKmh / 3.6f) * Ratios[Gears - 1]);

        /// <summary>Turns a minute of the wheels at a speed in m/s.</summary>
        public static float WheelRpm(VehicleDefinition def, float speed) => speed / (2f * (float)Math.PI * def.WheelRadius) * 60f;

        /// <summary>Share of the engine's best torque at a speed: willing from idle, best in the middle, tired near the red.</summary>
        public static float TorqueAt(float share)
        {
            share = Math.Max(0f, Math.Min(1f, share));
            const float best = 0.55f;
            return share < best ? 0.6f + 0.4f * (1f - Square((best - share) / best)) : 1f - 0.25f * Square((share - best) / (1f - best));
        }

        /// <summary>Torque on all driven wheels together at full throttle (N·m).</summary>
        public static float WheelTorque(VehicleDefinition def, int gear, float rpm)
        {
            float redline = Redline(def);
            if (rpm >= redline) return 0f;
            return def.MotorTorque * FirstGearPull * Ratio(gear) / Ratios[0] * TorqueAt(rpm / redline);
        }

        /// <summary>Torque the engine holds the wheels back with when the foot is off the pedal.</summary>
        public static float EngineBrake(VehicleDefinition def, int gear, float rpm) =>
            def.MotorTorque * EngineBraking * Ratio(gear) / Ratios[0] * Math.Max(0f, Math.Min(1f, (rpm - Idle(def)) / Idle(def)));

        /// <summary>Air resistance: this times the square of the speed is the force (N). It meets the pull at the top speed on asphalt.</summary>
        public static float AirDrag(VehicleDefinition def)
        {
            float top = def.MaxSpeedKmh / 3.6f;
            float pull = WheelTorque(def, Gears, Redline(def) * TopShare) / def.WheelRadius;
            return Math.Max(0.05f, (pull - RollingForce(def, RoadSurface.Asphalt)) / (top * top));
        }

        /// <summary>Share of the weight that rough ground adds for every metre a second: a low car is beaten to a crawl where big wheels roll on.</summary>
        private const float Jolts = 0.008f;

        /// <summary>
        /// Force that holds back the wheels on the ground (N). What loose and rough ground adds to a road's, a vehicle feels as its
        /// wheels and its clearance let it (<see cref="VehicleDefinition.SoftGround"/>).
        /// </summary>
        public static float RollingForce(VehicleDefinition def, RoadSurface surface, float speed = 0f)
        {
            float road = SurfaceRules.Rolling(RoadSurface.Asphalt), more = SurfaceRules.Rolling(surface) - road + SurfaceRules.Roughness(surface) * Jolts * Math.Abs(speed);
            return def.Mass * Gravity * (road + more * def.SoftGround);
        }

        /// <summary>The revs at which an automatic box shifts up and down: early with a light foot, late with a heavy one.</summary>
        public static float ShiftUpAt(VehicleDefinition def, float throttle) => Redline(def) * (0.45f + 0.45f * Math.Max(0f, Math.Min(1f, throttle)));
        public static float ShiftDownAt(VehicleDefinition def, float throttle) => Redline(def) * (0.23f + 0.17f * Math.Max(0f, Math.Min(1f, throttle)));

        private static float Square(float x) => x * x;
    }

    /// <summary>The automatic gearbox of a vehicle that is driven: which gear, how fast the engine turns, what reaches the wheels.</summary>
    public sealed class Gearbox
    {
        private readonly VehicleDefinition _def;
        private readonly float _final;
        private float _shifting, _hold;

        public Gearbox(VehicleDefinition def)
        {
            _def = def;
            _final = DrivetrainRules.FinalDrive(def);
            Rpm = 0f;
        }

        /// <summary>-1 reverse, otherwise 1..<see cref="DrivetrainRules.Gears"/>.</summary>
        public int Gear { get; private set; } = 1;

        /// <summary>Turns of the engine a minute (0: off).</summary>
        public float Rpm { get; private set; }

        /// <summary>0 idle .. 1 redline.</summary>
        public float Revs => Math.Max(0f, Math.Min(1f, (Rpm - DrivetrainRules.Idle(_def)) / (DrivetrainRules.Redline(_def) - DrivetrainRules.Idle(_def))));

        /// <summary>Between two gears: no pull.</summary>
        public bool Shifting => _shifting > 0f;

        /// <summary>
        /// One step. <paramref name="wheelRpm"/> is how fast the driven wheels turn (negative backwards), <paramref name="throttle"/>
        /// -1..1 as the driver means it (below zero is reverse, once the car stands). Returns the torque for all driven wheels
        /// together (N·m), <paramref name="holding"/> what the engine brakes them with.
        /// </summary>
        public float Step(float wheelRpm, float throttle, bool running, bool reversing, float dt, out float holding)
        {
            holding = 0f;
            if (!running)
            {
                Rpm = Math.Max(0f, Rpm - 4000f * dt);
                Gear = 1;
                _shifting = 0f;
                return 0f;
            }
            float push = Math.Min(1f, Math.Abs(throttle)), idle = DrivetrainRules.Idle(_def), redline = DrivetrainRules.Redline(_def);
            if (reversing != Gear < 0)
            {
                Gear = reversing ? -1 : 1;
                _shifting = DrivetrainRules.ShiftSeconds;
            }
            float turning = Math.Abs(wheelRpm) * _final, wanted = turning * DrivetrainRules.Ratio(Gear);
            _hold = Math.Max(0f, _hold - dt);
            if (_shifting > 0f) _shifting -= dt;
            else if (Gear > 0 && _hold <= 0f)
            {
                int next = Gear;
                if (wanted > DrivetrainRules.ShiftUpAt(_def, push) && Gear < DrivetrainRules.Gears) next = Gear + 1;
                // Back only into a gear that would not shift up again at once.
                else if (Gear > 1 && wanted < DrivetrainRules.ShiftDownAt(_def, push) &&
                         turning * DrivetrainRules.Ratio(Gear - 1) < DrivetrainRules.ShiftUpAt(_def, push) * 0.95f) next = Gear - 1;
                if (next != Gear)
                {
                    Gear = next;
                    _shifting = DrivetrainRules.ShiftSeconds;
                    _hold = 0.6f;
                    wanted = turning * DrivetrainRules.Ratio(Gear);
                }
            }
            // The clutch slips while it pulls away: the engine does not stall, and it revs under the foot.
            float target = Math.Max(wanted, idle + (redline * 0.35f - idle) * push * Math.Max(0f, 1f - turning / idle));
            Rpm += (Math.Min(target, redline) - Rpm) * Math.Min(1f, dt * 12f);
            if (_shifting > 0f) return 0f;
            if (push < 0.05f)
            {
                holding = DrivetrainRules.EngineBrake(_def, Gear, wanted);
                return 0f;
            }
            return push * DrivetrainRules.WheelTorque(_def, Gear, Math.Max(Rpm, wanted)) * (Gear < 0 ? -1f : 1f);
        }
    }
}
