using System;
using System.Collections.Generic;
using System.Numerics;
using Afterfall.Domain.Construction;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The earth heaped up and trodden flat under a piece that stands plumb on sloping ground (<see cref="GroundFit"/>): flat a
    /// little below its foot, with a ragged rim a hand's breadth wide and a bank that runs down into the ground. Along the axes of
    /// the piece, measured from its position (y = 0 is the ground at its middle).
    /// </summary>
    public sealed class EarthPad
    {
        /// <summary>The space under a piece from which on earth is heaped up (m); less is closed by the piece itself.</summary>
        public const float From = 0.035f;

        /// <summary>How far under the foot of the piece its flat top lies, and how far into the ground its bank goes.</summary>
        public const float Under = 0.008f, Into = 0.05f;

        /// <summary>How far the rim reaches beyond the piece at least and at the most.</summary>
        public const float RimLeast = 0.07f, RimMost = 0.15f;

        /// <summary>How much the bank drops for every meter outward, and how far it reaches at the most.</summary>
        private const float Steep = 1.7f, FarthestFoot = 1.4f;

        private const float Every = 0.11f, Round = 0.14f;

        public readonly List<Vector3> Points = new List<Vector3>();

        public readonly List<int> Triangles = new List<int>();

        /// <summary>How light each point is: the trodden top is dry and pale, the foot of the bank dark.</summary>
        public readonly List<float> Shade = new List<float>();

        public static bool Needed(GroundStance stance, in GroundPose pose) => stance == GroundStance.Level && pose.Gap > From;

        /// <summary>
        /// Shapes the pad of a piece of a size; <paramref name="ground"/> gives the height of the ground there, along the axes of
        /// the piece and above its position, and <paramref name="seed"/> how its rim is frayed.
        /// </summary>
        public void Shape(in GroundPose pose, float width, float depth, int seed, Func<float, float, float> ground)
        {
            Points.Clear();
            Triangles.Clear();
            Shade.Clear();
            float a = width * 0.5f, b = depth * 0.5f;
            int around = Math.Max(20, Math.Min(96, (int)Math.Ceiling(4f * (a + b) / Every)));
            float p1 = (seed & 1023) * 0.0061f, p2 = ((seed >> 10) & 1023) * 0.0061f;
            Add(new Vector3(0f, pose.FootAt(0f, 0f) - Under, 0f), 1f);
            for (int i = 0; i < around; i++)
            {
                float t = i / (float)around, turn = t * 2f * (float)Math.PI;
                // Three waves of whole numbers close the ring; their phases make every pad another.
                float fray = 0.5f + 0.5f * (0.45f * (float)Math.Sin(turn * 5f + p1) + 0.33f * (float)Math.Sin(turn * 9f + p2) + 0.22f * (float)Math.Sin(turn * 17f + p1 + p2));
                Outline(t, a, b, out float x, out float z, out float outX, out float outZ);
                float rim = RimLeast + (RimMost - RimLeast) * fray;
                float rx = x + outX * rim, rz = z + outZ * rim, top = pose.FootAt(rx, rz) - Under;
                Add(new Vector3(rx, top - 0.006f * fray, rz), 0.96f);
                float sx = rx + outX * 0.045f, sz = rz + outZ * 0.045f, shoulder = top - 0.035f - 0.01f * fray;
                Add(new Vector3(sx, shoulder, sz), 0.86f);
                // Outward and down until it is well in the ground.
                float reach = 0.03f, x3 = sx, z3 = sz, y3 = shoulder;
                for (; reach < FarthestFoot; reach += 0.04f)
                {
                    x3 = sx + outX * reach;
                    z3 = sz + outZ * reach;
                    y3 = shoulder - reach * Steep;
                    if (y3 <= ground(x3, z3) - Into) break;
                }
                if (reach >= FarthestFoot) y3 = Math.Min(y3, ground(x3, z3) - Into);
                float bulge = 0.012f + 0.03f * fray * Math.Min(1f, (shoulder - y3) / 0.3f);
                Add(new Vector3((sx + x3) * 0.5f + outX * bulge, (shoulder + y3) * 0.5f + bulge * 0.4f, (sz + z3) * 0.5f + outZ * bulge), 0.74f + 0.1f * fray);
                Add(new Vector3(x3, y3, z3), 0.62f);
            }
            for (int i = 0; i < around; i++)
            {
                int here = 1 + i * 4, next = 1 + (i + 1) % around * 4;
                Triangle(0, next, here);
                for (int ring = 0; ring < 3; ring++)
                {
                    Triangle(here + ring, next + ring, next + ring + 1);
                    Triangle(here + ring, next + ring + 1, here + ring + 1);
                }
            }
        }

        private void Add(Vector3 p, float shade)
        {
            Points.Add(p);
            Shade.Add(shade);
        }

        /// <summary>One triangle, its front up and outward (clockwise as the engine draws them).</summary>
        private void Triangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>
        /// A point on the outline of the piece with its corners rounded off, <paramref name="t"/> of the way round (against the
        /// clock from its right-hand side, seen from above), and the way outward there.
        /// </summary>
        private static void Outline(float t, float a, float b, out float x, out float z, out float outX, out float outZ)
        {
            float r = Math.Min(Round, Math.Min(a, b)), sideX = 2f * (a - r), sideZ = 2f * (b - r), bend = (float)Math.PI * 0.5f * r;
            float at = t * (2f * (sideX + sideZ) + 4f * bend) + sideZ * 0.5f;
            for (int quarter = 0; ; quarter = (quarter + 1) & 3)
            {
                // Along a side, then round the corner at its end.
                bool right = (quarter & 1) == 0;
                float side = right ? sideZ : sideX, sign = quarter < 2 ? 1f : -1f;
                if (at <= side)
                {
                    outX = right ? sign : 0f;
                    outZ = right ? 0f : sign;
                    float along = at - side * 0.5f;
                    x = right ? sign * a : -sign * along;
                    z = right ? sign * along : sign * b;
                    return;
                }
                at -= side;
                if (at <= bend)
                {
                    float angle = (quarter + at / bend) * (float)Math.PI * 0.5f;
                    outX = (float)Math.Cos(angle);
                    outZ = (float)Math.Sin(angle);
                    float cx = quarter == 0 || quarter == 3 ? a - r : r - a, cz = quarter < 2 ? b - r : r - b;
                    x = cx + outX * r;
                    z = cz + outZ * r;
                    return;
                }
                at -= bend;
            }
        }
    }
}
