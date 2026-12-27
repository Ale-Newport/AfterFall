using System;

namespace Afterfall.Services
{
    /// <summary>
    /// Where the marker of the waypoint stands on the screen: over the waypoint while it is seen, else as an arrow at an edge.
    /// It keeps off what stands in the lower corners (vitals, instruments, minimap), out of the messages and clear of the
    /// survivor, and its name is always whole. Panel units, from the upper left.
    /// </summary>
    public readonly struct WaypointPlace
    {
        /// <summary>How far from the edge an arrow points, and how far its name reaches below it.</summary>
        public const float Margin = 46f, Under = 40f;

        /// <summary>
        /// The upper corners: warnings at the left, the clock and the messages at the right. An arrow keeps below
        /// <see cref="TopBand"/> at the sides, or below what stands there now where that reaches further down.
        /// </summary>
        public const float TopBand = 220f, TopCorner = 560f, TopSide = 480f;

        /// <summary>An arrow at the top stands under the line that says what the keys do now.</summary>
        public const float TopEdge = 58f;

        /// <summary>The quick slots, the keys and the line about the vehicle stand in the middle of the foot.</summary>
        public const float MiddleFoot = 172f;

        /// <summary>How far in from the sides the readouts in the lower corners reach.</summary>
        public const float LeftFoot = 330f, RightFoot = 424f;

        private const float Edge = 8f, Half = 15f, Gap = 6f;

        /// <summary>The waypoint itself is on the screen, and the marker over it.</summary>
        public readonly bool OnScreen;

        public readonly float X, Y;

        /// <summary>Left edge of the name.</summary>
        public readonly float Name;

        /// <summary>Which way the arrow points: degrees from straight up, clockwise.</summary>
        public readonly float Angle;

        /// <param name="x">The waypoint on the screen; one <paramref name="behind"/> the camera is mirrored to the side it lies on.</param>
        /// <param name="name">Width of its name.</param>
        /// <param name="left">How high the readouts in the lower left corner reach now, from the foot of the screen; <paramref name="right"/> those at the right.</param>
        /// <param name="warnings">How far down the warnings in the upper left corner reach now, from the top of the screen; <paramref name="messages"/> the clock and the messages at the right.</param>
        public WaypointPlace(float width, float height, float x, float y, bool behind, float name, float left, float right, float warnings, float messages)
        {
            float half = Math.Max(Half, name * 0.5f), edge = Edge;
            // Its name is moved in from the edge, so it reaches further on the other side.
            float from = Math.Min(x - Half, Held(x - half, width, name, Edge)), to = Math.Max(x + Half, Held(x - half, width, name, Edge) + name);
            float foot = Math.Max(MiddleFoot, Math.Max(from < LeftFoot ? left : 0f, to > width - RightFoot ? right : 0f));
            float head = Math.Max(from < TopSide ? warnings : 0f, to > width - TopSide ? messages : 0f);
            OnScreen = !behind && x >= Margin && x <= width - Margin && y >= TopEdge && y - Half - Gap >= head && y + Under + Gap <= height - foot;
            Angle = 0f;
            if (!OnScreen)
            {
                float dx = x - width * 0.5f, dy = y - height * 0.5f;
                // What lies behind is below, however the camera is tilted.
                if (behind) dy = Math.Abs(dy);
                if (dx * dx + dy * dy < 1f) dy = 1f;
                Angle = (float)(Math.Atan2(dx, -dy) * 180.0 / Math.PI);
                float aside = Math.Abs(dx) < 0.001f ? float.MaxValue : (width * 0.5f - Margin) / Math.Abs(dx);
                float up = dy < -0.001f ? (height * 0.5f - TopEdge) / -dy : float.MaxValue;
                if (up < aside)
                {
                    float corner = Math.Min(TopCorner, width * 0.45f);
                    x = Math.Min(Math.Max(width * 0.5f + dx * up, corner), width - corner);
                    y = TopEdge;
                    edge = Math.Max(Edge, Math.Min(TopSide, (width - name) * 0.5f));
                }
                else
                {
                    // At the sides only: in the middle of the foot stands the survivor.
                    bool toLeft = dx < 0f;
                    float low = height - (toLeft ? left : right) - Under - Gap;
                    x = toLeft ? Margin : width - Margin;
                    float below = Math.Max(TopBand, (toLeft ? warnings : messages) + Half + Gap);
                    y = Math.Max(Math.Min(height * 0.5f + dy * Math.Min(aside, 1e4f), low), Math.Min(below, low));
                }
            }
            X = x;
            Y = y;
            Name = Held(x - name * 0.5f, width, name, edge);
        }

        private static float Held(float at, float width, float name, float edge) => Math.Max(edge, Math.Min(at, width - edge - name));
    }
}
