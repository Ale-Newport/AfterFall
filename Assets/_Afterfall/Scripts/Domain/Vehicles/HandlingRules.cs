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

        /// <summary>Metres to stand from a speed (m/s) with a grip (1: dry asphalt): the rule of thumb behind what the wheels do.</summary>
        public static float StoppingMetres(float speed, float grip) => speed * speed / (2f * ForwardGrip * grip * 9.81f);
    }
}
