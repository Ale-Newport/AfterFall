using System;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>What the driver's hands and feet do to a vehicle: steering that follows the speed, brakes that do not lock, the handbrake.</summary>
    public static class HandlingRules
    {
        /// <summary>Friction of good tyres on dry asphalt, along the wheel and across it (Unity's friction stiffness).</summary>
        public const float ForwardGrip = 1.3f, SideGrip = 1.65f;

        /// <summary>Share of the side grip the rear wheels keep under the handbrake: enough to come round, not to spin like a top.</summary>
        public const float HandbrakeGrip = 0.3f;

        /// <summary>Full locks a second the wheel is turned, and let back.</summary>
        public const float SteerRate = 3.4f, ReturnRate = 6f;

        /// <summary>Slip at which the anti-lock brakes and the traction control let go, and what they leave.</summary>
        public const float AbsSlip = 0.3f, AbsShare = 0.25f, SpinSlip = 0.35f, SpinShare = 0.35f;

        /// <summary>
        /// The wheel angle worth having at a speed: full lock at walking pace, and on the move no more than the tyres can follow and
        /// a little to spare, so that full lock at speed is a hard corner and not a slide.
        /// </summary>
        public static float SteerLimit(float mostDegrees, float speed, float grip, float wheelbase)
        {
            float v = Math.Abs(speed);
            if (v < 2f) return mostDegrees;
            double follow = Math.Atan(wheelbase * grip * 9.81 / (v * v)) * 180.0 / Math.PI;
            return (float)Math.Min(mostDegrees, follow * 1.15 + 4.0);
        }

        /// <summary>
        /// Where the wheel stands (-1 left .. 1 right) in a vehicle that has swung round by some degrees over some meters; backing up
        /// counts as less than nothing.
        /// </summary>
        public static float SteerFor(float turned, float metres, float wheelbase, float mostDegrees)
        {
            if (Math.Abs(metres) < 0.001f || mostDegrees <= 0f) return 0f;
            double angle = Math.Atan(wheelbase * turned * Math.PI / 180.0 / metres) * 180.0 / Math.PI;
            return (float)Math.Max(-1.0, Math.Min(1.0, angle / mostDegrees));
        }

        /// <summary>The wheel in the driver's hands, -1..1, one step nearer to where they want it.</summary>
        public static float Steer(float now, float wanted, float dt)
        {
            bool back = Math.Abs(wanted) < Math.Abs(now) || wanted * now < 0f;
            float most = (back ? ReturnRate : SteerRate) * dt;
            return Math.Abs(wanted - now) <= most ? wanted : now + Math.Sign(wanted - now) * most;
        }

        /// <summary>Share of the brake a wheel gets: anti-lock brakes let one go that has stopped turning on a moving car.</summary>
        public static float Brake(bool antiLock, float slip, float speed) =>
            antiLock && Math.Abs(speed) > 1.5f && Math.Abs(slip) > AbsSlip ? AbsShare : 1f;

        /// <summary>Share of the drive a wheel gets that spins.</summary>
        public static float Drive(bool control, float slip) => control && Math.Abs(slip) > SpinSlip ? SpinShare : 1f;

        /// <summary>
        /// Sideways pull (in g) at which a vehicle would go over: half its track over the height of its weight. More than its tyres
        /// hold, so that it slides before it falls.
        /// </summary>
        public static float TipsAt(VehicleDefinition def) => def.WheelHalfTrack / Math.Max(0.1f, def.MassHeight);

        /// <summary>
        /// The springs at each wheel (N/m for each kg of the vehicle), and the bars across the axles that hold its body level (N for
        /// each kg and the whole travel). Tall vehicles ride softly, which is what shows how heavy they are.
        /// </summary>
        public static float SpringRate(VehicleDefinition def) => PlainSpring / (float)Math.Sqrt(Math.Max(1f, def.Lean));
        public static float RollBar(VehicleDefinition def) => PlainBar * Math.Max(0.15f, 1f - (def.Lean - 1f) * 1.2f);

        /// <summary>
        /// Where a standing vehicle rests on its springs (0 to 1 of their travel, from hanging free). The engine balances each
        /// wheel's share of the weight there, however soft the springs are, so every body rides as high: nothing to make up for.
        /// </summary>
        public const float SpringRest = 0.45f;

        /// <summary>Degrees the body leans out in a steady corner of <paramref name="g"/>.</summary>
        public static float LeanDegrees(VehicleDefinition def, float g)
        {
            float half = def.WheelHalfTrack * def.WheelHalfTrack, arm = 9.81f * (def.MassHeight - WheelForceHeight);
            float stiff = 4f * SpringRate(def) * half + 8f * RollBar(def) * half / SuspensionTravel - arm;
            return (float)(g * arm / Math.Max(1f, stiff) * 180.0 / Math.PI);
        }

        /// <summary>How far a wheel moves (m), and how high above the ground its forces reach the body.</summary>
        public const float SuspensionTravel = 0.24f, WheelForceHeight = 0.1f;

        private const float PlainSpring = 26f, PlainBar = 8f;

        /// <summary>Metres to stand from a speed (m/s) with a grip (1: dry asphalt): the rule of thumb behind what the wheels do.</summary>
        public static float StoppingMetres(float speed, float grip) => speed * speed / (2f * ForwardGrip * grip * 9.81f);
    }
}
