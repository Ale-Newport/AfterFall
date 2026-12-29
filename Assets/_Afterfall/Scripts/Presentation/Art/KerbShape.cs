using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The section of the stones along a street, from the channel to the paving. They are drawn only (StreetMesher) and rays do not
    /// meet them: whoever lies on one asks here how high it is.
    /// </summary>
    public static class KerbShape
    {
        /// <summary>
        /// Metres behind the edge of the road, height of a standing stone, height of a dropped one, place on the texture, and the
        /// normal's outward and upward parts.
        /// </summary>
        public static readonly float[,] Section =
        {
            { -0.36f, 0.012f, 0.012f, 0f, 0f, 1f },
            { 0f, 0.008f, 0.008f, StreetAtlas.KerbFace, 0f, 1f },
            { 0f, 0.008f, 0.008f, StreetAtlas.KerbFace, -0.98f, 0.2f },
            { 0.012f, 0.082f, 0.02f, StreetAtlas.KerbTop - 0.012f, -0.9f, 0.43f },
            { 0.034f, 0.096f, 0.022f, StreetAtlas.KerbTop + 0.012f, -0.12f, 0.99f },
            { 0.18f, 0.098f, 0.022f, StreetAtlas.KerbBack, 0.08f, 0.99f },
            { 0.62f, 0.012f, 0.012f, 1f, 0.14f, 0.99f }
        };

        /// <summary>
        /// How high the stone is so far behind the edge of the road (m); 0 beside it. <paramref name="standing"/>: 1 where it stands,
        /// 0 where it is dropped, as <see cref="Afterfall.Domain.World.KerbPoint.Height"/> says it.
        /// </summary>
        public static float HeightAt(float behind, float standing)
        {
            if (behind <= 0f || standing < 0f) return 0f;
            for (int k = 1; k < Section.GetLength(0); k++)
            {
                float from = Section[k - 1, 0], to = Section[k, 0];
                if (behind > to) continue;
                float t = (behind - from) / (to - from), up = Math.Min(1f, standing);
                float before = Section[k - 1, 2] + (Section[k - 1, 1] - Section[k - 1, 2]) * up, after = Section[k, 2] + (Section[k, 1] - Section[k, 2]) * up;
                return before + (after - before) * t;
            }
            return 0f;
        }
    }
}
