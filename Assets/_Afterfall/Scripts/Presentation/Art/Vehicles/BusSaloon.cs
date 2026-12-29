using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The saloon of a service bus after dark, as its lamps show it behind the windows: flat sheets one before another. The colours are
    /// linear light, which the lamps of a car make <see cref="Strength"/> times as strong and the night brightens once more, so that a
    /// lit wall has a few hundredths and not the tenths that look right by day.
    /// </summary>
    public static class BusSaloon
    {
        /// <summary>How much stronger than its colour a car's lamp burns (CityLights.CarLamp), and its code: over .65 that is its strength.</summary>
        public const float Strength = 3.6f, Code = 0.9f;

        /// <summary>The wall below the windows across the aisle, the ceiling over it, and the row of tubes along that.</summary>
        public static readonly Vector3 Wall = new Vector3(0.05f, 0.036f, 0.02f), Ceiling = new Vector3(0.11f, 0.083f, 0.05f), Tube = new Vector3(1f, 0.9f, 0.7f);

        /// <summary>The windows across the aisle, with the night behind them.</summary>
        public static readonly Vector3 Across = new Vector3(0.0015f, 0.0017f, 0.0025f);

        /// <summary>The back of a seat at the sill and at its head, and the edge of it on which the light of the tubes lies.</summary>
        public static readonly Vector3 SeatLow = new Vector3(0.004f, 0.003f, 0.003f), SeatHigh = new Vector3(0.013f, 0.0065f, 0.006f), SeatEdge = new Vector3(0.04f, 0.028f, 0.019f);

        /// <summary>The steps behind the door, and the front behind the windscreen: drivers keep it darker, so that nothing mirrors in the glass.</summary>
        public static readonly Vector3 Step = new Vector3(0.03f, 0.022f, 0.013f), FrontLow = new Vector3(0.012f, 0.009f, 0.006f), FrontHigh = new Vector3(0.03f, 0.023f, 0.014f);

        /// <summary>How much of a coat or a face the lamps in there light up, and what is left of it on the driver as one sees them from before.</summary>
        public const float OnPeople = 0.32f, OnDriver = 0.24f;

        /// <summary>The middle of the driver's seat, so far to the left (m).</summary>
        public const float Driver = 0.56f;

        /// <summary>
        /// The tail lamps, and the marker lamps at the corners of the roof in front. The film curve bends whatever burns brighter than
        /// this towards white, orange before red (<see cref="SignalColours"/>).
        /// </summary>
        public static readonly Vector3 Tail = new Vector3(0.16f, 0.002f, 0.001f), Marker = new Vector3(0.17f, 0.027f, 0f);

        /// <summary>
        /// The glare before a tail lamp and before a brake lamp (its light, and in w the code of its strength), and how large it is (m). It
        /// lies over the lens and adds to it, most in its middle (CityGlow.shader): red alone and faint, or the lens would be white after all.
        /// That of a brake lamp is wide instead, so that the back of the bus still glows around it.
        /// </summary>
        public static readonly Vector4 TailGlare = new Vector4(0.5f, 0.012f, 0.005f, 0.42f), BrakeGlare = new Vector4(0.24f, 0.003f, 0.002f, 0.9f);
        public const float TailGlareSize = 0.34f, BrakeGlareSize = 0.9f;

        /// <summary>The glare of a headlight, and the middle of the lamp and of the indicator at that end: how far from the middle of the bus, and how high (m).</summary>
        public static readonly Vector4 HeadGlare = new Vector4(1f, 0.92f, 0.78f, 0.9f);
        public const float HeadGlareSize = 0.6f;

        /// <summary>
        /// In front the indicator sits a hand above the headlight, as far off as the flat of the panel goes: right beside it, it would be
        /// cream in that glare, above all in the rain, which spreads it.
        /// </summary>
        public static readonly Vector2 Lamp = new Vector2(0.75f, 0.96f), Indicator = new Vector2(0.95f, 1.22f), IndicatorBehind = new Vector2(1f, 0.96f);

        /// <summary>
        /// The letters that say where it goes, on the boards at its ends and over the door, and how long the name over the door may be (m):
        /// read from across a square, where a stroke of them is still a pixel thick.
        /// </summary>
        public const float SignCap = 0.17f, DoorSign = 1.45f;

        /// <summary>
        /// What the windows throw on the road at either side: a band as long as they are, its middle so far from that of the bus, half its
        /// length and half its width (m). The lamps hang under the ceiling, so their light comes down over the sill some way off.
        /// </summary>
        public const float SpillAside = 2.4f, SpillHalf = 4.4f, SpillWide = 1.9f;

        /// <summary>From the sill to the head of a window (m above the road), and the top of a seat.</summary>
        public const float Sill = 1.62f, Head = 2.52f, SeatTop = 2.05f;

        /// <summary>From one row of seats to the next (m), and the last place for one behind the driver's.</summary>
        public const float Row = 0.58f, LastRow = 2.05f;

        /// <summary>A flat piece with an upright lower and upper edge. Along the bus <see cref="A"/> to <see cref="B"/> at its foot, <see cref="C"/> to <see cref="D"/> at its top.</summary>
        public readonly struct Sheet
        {
            public readonly float A, B, C, D, Foot, Top;

            /// <summary>Which of the sheets it is, counted from the back: each lies a little before the last.</summary>
            public readonly int Layer;
            public readonly Vector3 Low, High;

            public Sheet(int layer, float a, float b, float c, float d, float foot, float top, Vector3 low, Vector3 high)
            {
                Layer = layer;
                A = a;
                B = b;
                C = c;
                D = d;
                Foot = foot;
                Top = top;
                Low = low;
                High = high;
            }
        }

        /// <summary>What is seen through a window of the side from <paramref name="from"/> to <paramref name="to"/> (m from the middle of the bus, forwards).</summary>
        public static List<Sheet> Window(float from, float to)
        {
            var sheets = new List<Sheet>
            {
                new Sheet(0, from, to, from, to, Sill, Head, Wall, Ceiling),
                new Sheet(1, from + 0.1f, to - 0.16f, from + 0.1f, to - 0.16f, 1.86f, 2.26f, Across, Across),
                new Sheet(1, from, to, from, to, 2.42f, 2.46f, Tube, Tube)
            };
            // Between two people of the row (MeshFactory.BusPassengers), and nothing of a seat before the frame of the window.
            for (float z = (MathF.Floor(from / Row) + 0.5f) * Row; z <= LastRow; z += Row)
                if (z - 0.115f >= from && z + 0.13f <= to) Seat(sheets, z);
            return sheets;
        }

        // The back of a seat from the side: it leans towards the end of the bus, with a head rest that is a little thinner.
        private static void Seat(List<Sheet> sheets, float z)
        {
            const float neck = 1.88f, brow = 2.01f;
            Vector3 at = Vector3.Lerp(SeatLow, SeatHigh, (neck - Sill) / (SeatTop - Sill));
            sheets.Add(new Sheet(2, z - 0.06f, z + 0.13f, z - 0.105f, z + 0.07f, Sill, neck, SeatLow, at));
            sheets.Add(new Sheet(2, z - 0.105f, z + 0.045f, z - 0.115f, z + 0.02f, neck, brow, at, SeatHigh));
            sheets.Add(new Sheet(2, z - 0.115f, z + 0.02f, z - 0.095f, z - 0.01f, brow, SeatTop - 0.012f, SeatHigh, SeatHigh));
            // The light on its top, and along its front, where it is padded.
            sheets.Add(new Sheet(3, z - 0.095f, z - 0.01f, z - 0.085f, z - 0.02f, SeatTop - 0.012f, SeatTop, SeatEdge, SeatEdge));
            sheets.Add(new Sheet(3, z + 0.114f, z + 0.13f, z + 0.054f, z + 0.07f, Sill, neck, SeatHigh, SeatEdge));
        }
    }
}
