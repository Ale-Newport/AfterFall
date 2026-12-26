using System;

namespace Afterfall.Services
{
    /// <summary>
    /// What stands under an open window, from its lower edge down: one row with the vitals at the left and the messages at the
    /// right, and with a gamepad the line that says what its buttons do. Each has a place of its own, or is not shown. Panel
    /// units; heights are measured from the foot of the screen up.
    /// </summary>
    public readonly struct WindowFoot
    {
        /// <summary>The row of the vitals with its gaps, and how far its lower edge is from the window.</summary>
        public const float VitalsRow = 42f, VitalsDrop = 40f;

        /// <summary>What stays free at the foot of the screen: an edge, or the line of the gamepad with its edges.</summary>
        public const float Edge = 6f, PadLine = 38f;

        /// <summary>Height that a message takes in one line, in two, and in two small ones, with its gap.</summary>
        public const float OneLine = 30f, TwoLines = 48f, TwoSmallLines = 40f;

        /// <summary>Under a window narrower than this in the row, or without the height for two lines, messages are set in smaller letters.</summary>
        public const float SmallBelow = 640f;

        /// <summary>A column of messages this wide is worth ending it before the minimap; else the minimap goes.</summary>
        public const float BesideMap = 400f;

        private const float Gap = 20f, Least = 200f, Most = 900f;

        /// <summary>The vitals stand in the row; else there is no room for them and they are hidden.</summary>
        public readonly bool Vitals;
        public readonly float VitalsWidth, VitalsBottom;

        /// <summary>The messages stand in the row; else over the lower edge of the window.</summary>
        public readonly bool Row;

        /// <summary>The messages: their distance from the right edge and from the foot of the screen, and their width.</summary>
        public readonly float Right, Bottom, Width;

        public readonly bool Small;

        /// <summary>How many messages there is room for.</summary>
        public readonly int Messages;

        /// <summary>The minimap may stay: the messages end before it.</summary>
        public readonly bool Map;

        /// <param name="strip">Height left under the window.</param>
        /// <param name="left">Left edge of the window; <paramref name="wide"/> its width, <paramref name="screen"/> that of the screen.</param>
        /// <param name="pad">The gamepad is in use.</param>
        /// <param name="corner">Whether the window covers the corner the vitals stand in without one.</param>
        /// <param name="taken">How far from the left something else stands there (the hotbar under a low window, which gives way to the vitals in the row); 0 for nothing.</param>
        /// <param name="map">How far in from the right the minimap reaches where the window leaves it free; 0 where it does not.</param>
        public WindowFoot(float strip, float left, float wide, float screen, bool pad, bool corner, float taken, float map = 0f)
        {
            float foot = pad ? PadLine : Edge, high = strip - foot;
            Vitals = corner && high >= VitalsRow;
            VitalsWidth = Math.Min(700f, Math.Max(570f, wide * 0.42f));
            VitalsBottom = strip - VitalsDrop;
            Row = high >= OneLine;
            float right = left + wide;
            Map = map > 0f && !Vitals;
            if (!Row)
            {
                Width = Math.Min(Most, Math.Max(Least, wide * 0.5f));
                Right = screen - right + 24f;
                Bottom = strip + 14f;
                Small = false;
                Messages = 1;
                return;
            }
            // Right of the vitals; under a narrow window on to the edge of the screen.
            float from = Math.Max(left + (Vitals ? VitalsWidth + Gap : 0f), taken > 0f && !Vitals ? taken + 14f : 0f), edge = screen - 12f;
            if (Map && right > screen - map - 12f)
            {
                Map = screen - map - 12f - from >= BesideMap;
                if (Map) right = edge = screen - map - 12f;
            }
            else if (Map) edge = screen - map - 12f;
            float room = right - from, more = Math.Max(0f, Math.Min(SmallBelow - room, edge - right));
            Width = Math.Min(Most, Math.Max(Least, room + more));
            Right = screen - right - more;
            Bottom = foot;
            Small = Width < SmallBelow || high < TwoLines;
            Messages = Math.Max(1, (int)(high / (Small ? TwoSmallLines : TwoLines)));
        }
    }
}
