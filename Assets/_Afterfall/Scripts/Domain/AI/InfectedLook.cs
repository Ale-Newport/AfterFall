using System;

namespace Afterfall.Domain.AI
{
    /// <summary>
    /// Who an infected was: which body, in which clothes, with which gait. Always the same for one id and never saved. The
    /// ids of a group follow one another, so each of the three walks its range in golden-ratio steps: neighbours differ and a
    /// dozen of them never look like the same few, which a random draw does not promise.
    /// </summary>
    public static class InfectedLook
    {
        public const int Bodies = 12, RunnerBodies = 6, Dyes = 4, Gaits = 3;

        /// <summary>All looks of the walkers.</summary>
        public const int Count = Bodies * Dyes * Gaits;

        /// <summary>The look of an infected: body + <see cref="Bodies"/> × (dye + <see cref="Dyes"/> × gait).</summary>
        public static int Of(ulong id, bool runner)
        {
            int body = Step(id, 0.6180339887498949, runner ? RunnerBodies : Bodies);
            int dye = Step(id, 0.4142135623730951, Dyes), gait = Step(id, 0.7320508075688772, Gaits);
            return body + Bodies * (dye + Dyes * gait);
        }

        public static int Body(int look) => look % Bodies;
        public static int Dye(int look) => look / Bodies % Dyes;
        public static int Gait(int look) => look / (Bodies * Dyes) % Gaits;

        internal static int Step(ulong id, double stride, int count)
        {
            // Reduced first: a long world has ids whose product would lose its fraction.
            double at = id % 1000003UL * stride;
            return Math.Min(count - 1, (int)((at - Math.Floor(at)) * count));
        }
    }
}
