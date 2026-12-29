using System;

namespace Afterfall.Services
{
    /// <summary>
    /// Where the box with the keys stands, as a share of the width of the screen: right of the crosshair, and further out where it
    /// would lie over the person it is about. It moves in steps, and back only when there is room to spare, so that somebody who
    /// shifts from foot to foot does not make it dance.
    /// </summary>
    public static class PromptPlace
    {
        /// <summary>Its left edge as the style sheet has it (.hud-prompt).</summary>
        public const float Usual = 0.53f;

        /// <summary>The widest it gets, in panel units (.hud-prompt).</summary>
        public const float Widest = 420f;

        private const float Step = 0.05f, Beside = 0.01f, Spare = 0.02f, Margin = 0.01f;

        /// <param name="figure">The right edge of the person spoken to; 0 when it is nobody.</param>
        /// <param name="now">Where the box stands now.</param>
        /// <param name="wide">The part of the screen the widest box takes.</param>
        public static float Left(float figure, float now, float wide)
        {
            float furthest = Math.Max(Usual, 1f - wide - Margin);
            float Clear(float edge)
            {
                int steps = Math.Max(0, (int)Math.Ceiling((edge + Beside - Usual) / Step - 1e-4f));
                return Math.Min(furthest, Usual + steps * Step);
            }
            float place = Clear(figure);
            return figure > 0f && place < now && now <= furthest && Clear(figure + Spare) >= now ? now : place;
        }
    }
}
