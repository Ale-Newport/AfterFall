using System;
using Afterfall.Core;
using Afterfall.Domain.Corpses;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>What a body feels of a vehicle that runs into it.</summary>
    public enum BodyBlow
    {
        /// <summary>The bumper leans on it.</summary>
        None,
        Shove,
        Knock,
        Throw
    }

    /// <summary>
    /// A vehicle against somebody on foot, by speed and mass: how hard they are hit, how far they are thrown, what it costs the
    /// vehicle in speed and in dents, and how a crowd on the bumper holds it back.
    /// </summary>
    public static class ImpactRules
    {
        /// <summary>Kilograms of a body, and the share of it that counts when the wheels go over one that lies there.</summary>
        public const float BodyMass = 75f, LyingShare = 0.5f;

        /// <summary>Metres a second from which a body is pushed aside, knocked down, and thrown.</summary>
        public const float ShoveFrom = 0.8f, KnockFrom = 3f, ThrowFrom = 6f;

        /// <summary>Metres a bumper that hardly moves shoves a body.</summary>
        public const float ShoveMetres = 0.8f;

        /// <summary>Seconds before the same body can be hit again: one collision is one blow.</summary>
        public const float AgainSeconds = 0.8f;

        /// <summary>Metres per second squared each body in the last second takes off the speed, and the most a crowd does.</summary>
        public const float DragPerBody = 0.06f * 9.81f, DragMost = 0.5f * 9.81f;

        /// <summary>Per cent of the tyres each body costs.</summary>
        public const float TyreWear = 0.1f;

        /// <summary>Kilograms of the car that <see cref="BodyWear"/> is measured by.</summary>
        private const float PlainMass = 1350f;

        public static BodyBlow BlowAt(float speed) =>
            speed >= ThrowFrom ? BodyBlow.Throw : speed >= KnockFrom ? BodyBlow.Knock : speed >= ShoveFrom ? BodyBlow.Shove : BodyBlow.None;

        /// <summary>How a body lies that a vehicle brought down: flung out when it was thrown.</summary>
        public static BodyFall FallAt(float speed) => BlowAt(speed) == BodyBlow.Throw ? BodyFall.Thrown : BodyFall.Crushed;

        /// <summary>Harm to a body struck at <paramref name="speed"/> m/s: deadly to most from about 25 km/h.</summary>
        public static float Harm(float speed) => speed * speed * 1.8f;

        /// <summary>Per cent of the body's condition a hit costs: a light vehicle takes it worse than a heavy one.</summary>
        public static float BodyWear(float speed, float vehicleMass) =>
            speed * 0.25f * Math.Max(0.7f, Math.Min(2f, (float)Math.Sqrt(PlainMass / Math.Max(1f, vehicleMass))));

        /// <summary>The share of a crash's damage a vehicle takes: a heavy one has more metal to bend and is stopped less hard.</summary>
        public static float CrashShare(VehicleDefinition def) => def == null ? 1f : Math.Max(0.75f, Math.Min(1.25f, (float)Math.Sqrt(PlainMass / Math.Max(1f, def.Mass))));

        /// <summary>
        /// The share of the infected's blows that does harm to a vehicle with somebody in it: the glass of a car is in front of
        /// their hands, that of a van's cab above them, and they beat on its doors.
        /// </summary>
        public static float InfectedShare(VehicleDefinition def) => 0.6f * (def == null ? 1f : Math.Max(0.55f, Math.Min(1f, 1f - (def.SizeY - 1.55f) * 0.45f)));

        /// <summary>The speed left after a body has been brought up to it: the heavier the vehicle, the less it notices.</summary>
        public static float SpeedAfter(float speed, float vehicleMass, bool lying) =>
            speed * vehicleMass / (vehicleMass + BodyMass * (lying ? LyingShare : 1f));

        /// <summary>How a crowd holds a vehicle back (m/s²), by the bodies it met in the last second.</summary>
        public static float Drag(int bodies) => Math.Min(DragMost, Math.Max(0, bodies) * DragPerBody);

        private const float AlongShare = 0.8f;

        /// <summary>How fast a body flies off a bumper: along the road, and up.</summary>
        public static void Throw(float speed, out float along, out float up)
        {
            along = speed * AlongShare;
            up = 2f + 2f * Math.Max(0f, Math.Min(1f, (speed - ThrowFrom) / 12f));
        }

        /// <summary>Metres a thrown body comes to lie away from where it was hit: through the air and then along the ground.</summary>
        public static float ThrowMetres(float speed)
        {
            if (speed < ThrowFrom) return speed >= KnockFrom ? speed * 0.25f : 0f;
            Throw(speed, out float along, out float up);
            float slide = along * SlideShare;
            return along * 2f * up / 9.81f + slide * slide / (2f * SlideBrake);
        }

        /// <summary>Metres a second over the ground of a body that came to lie <paramref name="metres"/> from where it was hit (<see cref="ThrowMetres"/> read backwards).</summary>
        public static float FlatOf(float metres)
        {
            float low = ThrowFrom, high = 60f;
            if (metres <= ThrowMetres(low)) return low * AlongShare;
            for (int i = 0; i < 14; i++)
            {
                float speed = (low + high) * 0.5f;
                if (ThrowMetres(speed) < metres) low = speed;
                else high = speed;
            }
            return high * AlongShare;
        }

        /// <summary>Metres a second over the ground from which a body goes right over in the air.</summary>
        public const float OverFrom = 9f;

        /// <summary>
        /// Degrees a body that flies at <paramref name="flat"/> m/s over the ground has pitched forward after a share of its time in
        /// the air: thrown hard it goes over once, otherwise its feet are swept from under it and it comes down as it falls by itself.
        /// </summary>
        public static float Pitched(float flat, float share)
        {
            float t = Math.Max(0f, Math.Min(1f, share));
            if (flat >= OverFrom) return 360f * t * t * (3f - 2f * t);
            float most = 45f + 35f * Math.Max(0f, Math.Min(1f, (flat - ThrowFrom * AlongShare) / (OverFrom - ThrowFrom * AlongShare)));
            return most * (float)Math.Sin(Math.PI * Math.Pow(t, 0.85));
        }

        /// <summary>
        /// No two bodies leave a bumper alike: degrees to the side (<paramref name="aside"/>), the share of the height, and degrees
        /// the axis they turn about lies across their way, each by who it is.
        /// </summary>
        public static void Scatter(long who, out float aside, out float lift, out float askew)
        {
            uint h = (uint)(who ^ (who >> 32)) * 2654435761u;
            h = (h ^ (h >> 15)) * 2246822519u;
            aside = ((h & 0xff) / 127.5f - 1f) * 16f;
            lift = 1f + ((h >> 8 & 0xff) / 127.5f - 1f) * 0.22f;
            askew = ((h >> 16 & 0xff) / 127.5f - 1f) * 35f;
        }

        /// <summary>The share of its speed a body keeps when it lands, and how fast it then slides to a stop (m/s²).</summary>
        public const float SlideShare = 0.45f, SlideBrake = 9f;

        /// <summary>
        /// How long people see a vehicle coming before they can jump aside (seconds), and how far ahead of it they look: twice as
        /// far when it sounds its horn.
        /// </summary>
        public const float WarningSeconds = 0.7f, LookAhead = 1.7f, LookAheadHorn = 3.4f;

        /// <summary>
        /// Whether something that moves in a straight line runs into a box on the ground, and after what share of its way. One that
        /// only leaves it or passes beside it does not. The box is given by its middle, its yaw and half its width and length.
        /// </summary>
        public static bool RunsInto(Vec3 from, Vec3 to, Vec3 middle, float yaw, float halfWidth, float halfLength, out float share)
        {
            double r = yaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(r), cos = (float)Math.Cos(r);
            float x0 = from.X - middle.X, z0 = from.Z - middle.Z, x1 = to.X - middle.X, z1 = to.Z - middle.Z;
            float right = x0 * cos - z0 * sin, ahead = x0 * sin + z0 * cos;
            float enter = 0f, leave = 1f;
            share = 0f;
            if (Math.Abs(right) < halfWidth && Math.Abs(ahead) < halfLength) return false;
            if (!Clip(right, x1 * cos - z1 * sin - right, halfWidth, ref enter, ref leave) || !Clip(ahead, x1 * sin + z1 * cos - ahead, halfLength, ref enter, ref leave)) return false;
            share = enter;
            return true;
        }

        private static bool Clip(float start, float along, float half, ref float enter, ref float leave)
        {
            if (Math.Abs(along) < 1e-5f) return Math.Abs(start) < half;
            float a = (-half - start) / along, b = (half - start) / along;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
            return enter < leave;
        }

        /// <summary>Metres people keep between themselves and the side of a vehicle they step aside for.</summary>
        public const float Berth = 0.7f;

        /// <summary>
        /// Whether somebody who waits at a place has to step aside for a vehicle: it stands there, or is on its way there. The place
        /// is given from the middle of the vehicle, metres to the right and <paramref name="ahead"/> along the way it goes.
        /// </summary>
        public static bool InItsWay(float right, float ahead, float speed, float halfWidth, float halfLength, bool horn)
        {
            float reach = halfLength + Berth + (speed < ShoveFrom ? 0f : 3.3f + speed * (horn ? LookAheadHorn : LookAhead));
            return Math.Abs(right) < halfWidth + Berth && ahead > -halfLength - Berth && ahead < reach;
        }

        /// <summary>
        /// Where they step to, metres to the right of the vehicle's middle, on the left when <paramref name="toLeft"/>: clear of it,
        /// and whoever stood further out goes further, so that nobody ends up in another's place.
        /// </summary>
        public static float Aside(float right, bool toLeft, float halfWidth) => (toLeft ? -1f : 1f) * (halfWidth + Berth + 0.3f + 0.6f * Math.Abs(right));
    }
}
