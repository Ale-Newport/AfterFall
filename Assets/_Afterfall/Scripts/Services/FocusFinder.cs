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
        }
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
                int inside = Best(boxes, current, way, true);
                if (inside >= 0) return inside;
            }
            return Best(boxes, current, way, false);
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

        private static int Best(IReadOnlyList<FocusBox> boxes, int current, Way way, bool sameList)
        {
            FocusBox from = boxes[current];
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
