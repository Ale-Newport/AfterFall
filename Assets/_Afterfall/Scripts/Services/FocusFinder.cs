using System;
using System.Collections.Generic;

namespace Afterfall.Services
{
    /// <summary>A control on screen that the gamepad can stand on (y grows downwards).</summary>
    public struct FocusBox
    {
        public float X, Y, Width, Height;

        /// <summary>The scrolling list it is in (0: none).</summary>
        public int List;

        /// <summary>Scrolled out of sight in its list.</summary>
        public bool Hidden;

        /// <summary>The visible part of its list; empty for a control in none.</summary>
        public float PortX, PortY, PortRight, PortBottom;

        public float Right => X + Width;
        public float Bottom => Y + Height;
        public float MiddleX => X + Width * 0.5f;
        public float MiddleY => Y + Height * 0.5f;

        public FocusBox(float x, float y, float width, float height, int list = 0, bool hidden = false)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            List = list;
            Hidden = hidden;
            PortX = PortY = PortRight = PortBottom = 0f;
        }

        /// <summary>The same control with the visible part of the list it is in.</summary>
        public FocusBox In(float x, float y, float right, float bottom)
        {
            FocusBox b = this;
            (b.PortX, b.PortY, b.PortRight, b.PortBottom) = (x, y, right, bottom);
            return b;
        }

        public bool HasPort => PortRight > PortX && PortBottom > PortY;
    }

    /// <summary>Where the focus goes when the stick is pushed: the nearest control that way, staying in a scrolling list while it lasts.</summary>
    public static class FocusFinder
    {
        public enum Way { Up, Down, Left, Right }

        /// <summary>The control reached from <paramref name="current"/>, or -1 when there is none that way.</summary>
        public static int Next(IReadOnlyList<FocusBox> boxes, int current, Way way)
        {
            if (current < 0 || current >= boxes.Count) return -1;
            FocusBox from = boxes[current];
            if (from.List != 0)
            {
                int inside = Best(boxes, current, from, way, true);
                if (inside >= 0) return inside;
            }
            return Best(boxes, current, from, way, false);
        }

        /// <summary>
        /// The controls that no way leads to from <paramref name="start"/>, however the stick is pushed (the check of the windows).
        /// A row that is out of sight now is left from the edge of its list: standing on it scrolls it there.
        /// </summary>
        public static List<int> Unreached(IReadOnlyList<FocusBox> boxes, int start)
        {
            var reached = new bool[boxes.Count];
            var next = new Queue<int>();
            if (start >= 0 && start < boxes.Count)
            {
                reached[start] = true;
                next.Enqueue(start);
            }
            while (next.Count > 0)
            {
                int at = next.Dequeue();
                foreach (Way way in Ways)
                {
                    int to = boxes[at].List != 0 ? Best(boxes, at, boxes[at], way, true) : -1;
                    if (to < 0) to = Best(boxes, at, InSight(boxes, at), way, false);
                    if (to < 0 || reached[to]) continue;
                    reached[to] = true;
                    next.Enqueue(to);
                }
            }
            var missed = new List<int>();
            for (int i = 0; i < reached.Length; i++)
                if (!reached[i]) missed.Add(i);
            return missed;
        }

        private static readonly Way[] Ways = { Way.Up, Way.Down, Way.Left, Way.Right };

        private static FocusBox InSight(IReadOnlyList<FocusBox> boxes, int at)
        {
            FocusBox b = boxes[at];
            if (b.HasPort)
            {
                b.Y = Math.Max(b.PortY, Math.Min(b.PortBottom - b.Height, b.Y));
                return b;
            }
            if (!b.Hidden) return b;
            float top = float.MaxValue, bottom = float.MinValue;
            for (int i = 0; i < boxes.Count; i++)
            {
                if (boxes[i].Hidden || boxes[i].List != b.List) continue;
                top = Math.Min(top, boxes[i].Y);
                bottom = Math.Max(bottom, boxes[i].Bottom);
            }
            if (bottom > top) b.Y = Math.Max(top, Math.Min(bottom - b.Height, b.Y));
            return b;
        }

        /// <summary>The visible control nearest to a point, for when the one in focus has gone; -1 without any.</summary>
        public static int Nearest(IReadOnlyList<FocusBox> boxes, float x, float y)
        {
            int best = -1;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < boxes.Count; i++)
            {
                FocusBox b = boxes[i];
                if (b.Hidden) continue;
                float dx = Gap(x, x, b.X, b.Right), dy = Gap(y, y, b.Y, b.Bottom);
                // Rows are closer together than columns are: a little height counts for more than a little width.
                float d = dx + dy * 1.5f + (Math.Abs(b.MiddleX - x) + Math.Abs(b.MiddleY - y)) * 0.01f;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = i;
            }
            return best;
        }

        /// <summary>
        /// The part of a control that its list shows, for the frame around it: a frame drawn whole would lie over what stands
        /// beside the list. Without a size when hardly anything of it can be seen.
        /// </summary>
        public static FocusBox InPort(FocusBox at)
        {
            if (!at.HasPort) return at;
            float left = Math.Max(at.X, at.PortX), top = Math.Max(at.Y, at.PortY);
            float width = Math.Min(at.Right, at.PortRight) - left, height = Math.Min(at.Bottom, at.PortBottom) - top;
            bool seen = width >= LeastFramed && height >= LeastFramed;
            (at.X, at.Y, at.Width, at.Height) = (left, top, seen ? width : 0f, seen ? height : 0f);
            return at;
        }

        /// <summary>Less than this of a control says nothing about which it is.</summary>
        private const float LeastFramed = 10f;

        private static int Best(IReadOnlyList<FocusBox> boxes, int current, FocusBox from, Way way, bool sameList)
        {
            bool vertical = way == Way.Up || way == Way.Down;
            int best = -1;
            float bestScore = float.MaxValue;
            for (int i = 0; i < boxes.Count; i++)
            {
                FocusBox to = boxes[i];
                if (i == current || (to.List == from.List && from.List != 0) != sameList || (!sameList && to.Hidden)) continue;
                float ahead, aside, offset;
                if (vertical)
                {
                    if (way == Way.Down ? to.MiddleY <= from.MiddleY + 1f || to.Y < from.MiddleY : to.MiddleY >= from.MiddleY - 1f || to.Bottom > from.MiddleY) continue;
                    ahead = Gap(from.Y, from.Bottom, to.Y, to.Bottom);
                    aside = Gap(from.X, from.Right, to.X, to.Right);
                    offset = Math.Abs(to.MiddleX - from.MiddleX);
                    // A list is entered as a whole: buttons at the far end of its rows are as near as the list is.
                    if (!sameList && to.List != 0 && to.HasPort) aside = Gap(from.X, from.Right, to.PortX, to.PortRight) + Math.Min(aside, 1f) * 0.5f;
                }
                else
                {
                    if (way == Way.Right ? to.MiddleX <= from.MiddleX + 1f || to.X < from.MiddleX : to.MiddleX >= from.MiddleX - 1f || to.Right > from.MiddleX) continue;
                    ahead = Gap(from.X, from.Right, to.X, to.Right);
                    aside = Gap(from.Y, from.Bottom, to.Y, to.Bottom);
                    offset = Math.Abs(to.MiddleY - from.MiddleY);
                    // Sideways inside a list means the same row; past its end the neighbouring column is meant.
                    if (sameList && aside > 0f) continue;
                }
                float score = ahead + aside * 2f + offset * 0.05f;
                if (score >= bestScore) continue;
                bestScore = score;
                best = i;
            }
            return best;
        }

        private static float Gap(float a0, float a1, float b0, float b1) => Math.Max(0f, Math.Max(b0 - a1, a0 - b1));
    }
}
