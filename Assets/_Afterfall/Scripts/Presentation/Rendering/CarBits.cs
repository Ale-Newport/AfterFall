using System.Collections.Generic;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What makes one vehicle differ from the next, as the 32 bits a renderer hands to its shader: the colour of its paint, how worn
    /// and dirty it is, which lamps burn or are smashed. All of them share two materials (AfterfallCar.hlsl reads the same bits).
    /// </summary>
    public static class CarBits
    {
        public const uint Lamps = 1u << 17, Brakes = 1u << 18, TurnLeft = 1u << 19, TurnRight = 1u << 20, Reversing = 1u << 21;
        public const uint BarLeft = 1u << 22, BarRight = 1u << 31, NoWindow = 1u << 29, Burnt = 1u << 30;

        private const int Paints = 64;

        private static readonly List<Color> Known = new List<Color>(Paints);
        private static readonly Vector4[] Table = new Vector4[Paints];
        private static readonly int TableId = Shader.PropertyToID("_AfterfallCarPaints");

        /// <summary>The bits that stay: paint, the state of the body (0 to 100), dirt (0 to 1) and a number of its own, for no two rust alike.</summary>
        public static uint Of(Color paint, float body, float dirt, int own) =>
            (uint)Paint(paint) | (uint)Mathf.RoundToInt(Mathf.Clamp01(body / 100f) * 15f) << 6 | (uint)Mathf.RoundToInt(Mathf.Clamp01(dirt) * 7f) << 10 | (uint)(own & 15) << 13;

        /// <summary>The smashed lamps, and how cracked the windscreen is (0 whole, 1 a star, 2 all over).</summary>
        public static uint Broken(CarLamps lamps, int screen) => (uint)lamps << 23 | (uint)screen << 27;

        /// <summary>A number between 0 and 15 that stays with a vehicle for good.</summary>
        public static int Own(string key)
        {
            uint h = 2166136261u;
            foreach (char c in key ?? "") h = (h ^ c) * 16777619u;
            return (int)((h ^ h >> 13) >> 7 & 15);
        }

        /// <summary>The place of a colour in the table all vehicles share.</summary>
        private static int Paint(Color paint)
        {
            int at = Known.IndexOf(paint);
            if (at >= 0) return at;
            if (Known.Count == Paints) return Nearest(paint);
            Color.RGBToHSV(paint, out _, out float full, out float bright);
            // Greys, blues and dark greens of those years mostly had metal in them; reds, whites and creams did not.
            float metal = full < 0.18f ? bright > 0.72f ? 0f : 0.9f : bright < 0.5f ? 0.65f : full < 0.4f && paint.b > paint.r ? 0.75f : 0f;
            Color linear = paint.linear;
            Table[Known.Count] = new Vector4(linear.r, linear.g, linear.b, metal);
            Known.Add(paint);
            Shader.SetGlobalVectorArray(TableId, Table);
            return Known.Count - 1;
        }

        private static int Nearest(Color paint)
        {
            int best = 0;
            float least = float.MaxValue;
            for (int i = 0; i < Known.Count; i++)
            {
                Color d = Known[i] - paint;
                float far = d.r * d.r + d.g * d.g + d.b * d.b;
                if (far >= least) continue;
                least = far;
                best = i;
            }
            return best;
        }
    }
}
