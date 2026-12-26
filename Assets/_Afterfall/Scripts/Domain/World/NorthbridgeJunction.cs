using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>The four approaches, clockwise from the north, in the same order as the central driving circuits.</summary>
    public static class NorthbridgeJunction
    {
        public enum Light { Red, Amber, Green }
        public const int Cycle = 48;
        public const float Stop = 14.7f;
        public static readonly Vec3 Centre = new Vec3(1360, 0, 6970);
        // Directions from the intersection to the next four road vertices of the fixed coast3 survey.
        private static readonly Vec3[] Arms =
        {
            new Vec3(-9.5548f, 0, 30.448f).Normalized, new Vec3(27.8035f, 0, 11.0815f).Normalized,
            new Vec3(6.0626f, 0, -29.7056f).Normalized, new Vec3(-30.397f, 0, -13.5522f).Normalized
        };

        public static Vec3 Point(int arm, float along, float across)
        {
            var a = Arms[arm];
            return Centre + a * along + new Vec3(a.Z, 0, -a.X) * across;
        }

        public static float Heading(int arm) => (float)(Math.Atan2(Arms[arm].X, Arms[arm].Z) * 180 / Math.PI);
        public static Vec3 Pavement(int arm, bool far) => Point(arm, 9.4f, far ? 6.18f : -6.18f);
        public static string Walker(int arm) => "survivor:cross:" + arm;

        public static int Crossing(string key)
        {
            const string prefix = "survivor:cross:";
            if (key == null || key.Length != prefix.Length + 1 || !key.StartsWith(prefix, StringComparison.Ordinal)) return -1;
            int arm = key[prefix.Length] - '0';
            return arm >= 0 && arm < 4 ? arm : -1;
        }

        // Two traffic phases with amber, all-red clearance, then an exclusive pedestrian phase.
        // The last nine seconds allow anyone already on a crossing to reach the other kerb.
        public static Light Signal(int arm, double now)
        {
            double t = now % Cycle - (arm % 2 == 0 ? 0 : 17);
            if (t < 0 || t >= 15) return Light.Red;
            return t < 12 ? Light.Green : Light.Amber;
        }

        public static bool Walk(double now) => now % Cycle >= 36 && now % Cycle < 39;
        public static bool Clearing(double now) => now % Cycle >= 39;

        /// <summary>Whether something with its middle at a point stands on a crossing; <paramref name="more"/> is how much further than a sedan it reaches (m).</summary>
        public static bool Obstructs(Vec3 a, int arm, float more = 0f)
        {
            Vec3 start = Pavement(arm, false), end = Pavement(arm, true);
            return WorldLayout.DistanceToSegmentXZ(a.X, a.Z, start, end, out _) < 3.2f + more;
        }
    }
}
