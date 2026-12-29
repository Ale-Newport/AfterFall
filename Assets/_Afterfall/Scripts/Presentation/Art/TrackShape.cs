using System;
using System.Collections.Generic;
using System.Numerics;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The cross-section of a railway, in metres above the ground in the middle of the track, and the ballast it lies in. Railcars,
    /// buffer stops and roads go by the height of the rails and the sleepers, which is older than this bed. The gravel fills the
    /// spaces between the sleepers and falls away to both sides: somebody in the fields sees a track from the side and almost flat,
    /// and only a slope that faces the sky shows pale stone from there. An upright edge is a dark line.
    /// </summary>
    public static class TrackShape
    {
        public const float Gauge = 1.435f;
        public const float SleeperHalf = 1.25f, SleeperBottom = 0.155f, SleeperTop = 0.285f;
        public const float RailTop = 0.46f;

        /// <summary>The gravel: flat between the shoulders, whose foot lies in the ground, since the land under a length of track is not flat.</summary>
        public const float BedTop = 0.235f, BedHalf = 1.32f, Foot = -0.2f, FootHalf = 1.98f;

        /// <summary>Metres between two rows of the shoulders' corners.</summary>
        private const float Row = 2.4f;

        /// <summary>A flat piece of the bed and how light its stones are.</summary>
        public readonly struct Face
        {
            public readonly Vector3 A, B, C, D;
            public readonly float Tone;

            public Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tone)
            {
                A = a;
                B = b;
                C = c;
                D = d;
                Tone = tone;
            }
        }

        /// <summary>How high the gravel lies so far from the middle.</summary>
        public static float BedAt(float aside)
        {
            float t = Math.Min(1f, Math.Max(0f, (Math.Abs(aside) - BedHalf) / (FootHalf - BedHalf)));
            return BedTop + (Foot - BedTop) * t;
        }

        /// <summary>
        /// The ballast of a length of track along Z. Its shoulders run a little uneven, but every length ends in the same outline, so
        /// that the next one goes on from it.
        /// </summary>
        public static List<Face> Bed(float length, int seed)
        {
            var faces = new List<Face>();
            int rows = Math.Max(1, (int)MathF.Round(length / Row));
            // From the middle outwards: oil and rust lie between the rails, the slope is washed clean.
            Vector3 At(int row, int side, int place)
            {
                bool end = row == 0 || row == rows;
                float z = length * (row / (float)rows - 0.5f), odd = end ? 0f : TextureSynth.Hash01(row * 2 + (side > 0 ? 1 : 0), place, seed) - 0.5f;
                return place == 0 ? new Vector3(side * Gauge * 0.42f, BedTop - 0.012f, z)
                    : place == 1 ? new Vector3(side * (BedHalf + odd * 0.09f), BedTop + (end ? 0f : odd * 0.02f), z)
                    : new Vector3(side * (FootHalf + odd * 0.26f), Foot, z);
            }
            for (int row = 0; row < rows; row++)
            {
                float worn = 0.94f + 0.12f * TextureSynth.Hash01(row, 5, seed);
                faces.Add(new Face(At(row, -1, 0), At(row, 1, 0), At(row + 1, 1, 0), At(row + 1, -1, 0), 0.72f * worn));
                for (int side = -1; side <= 1; side += 2)
                {
                    faces.Add(new Face(At(row, side, 0), At(row, side, 1), At(row + 1, side, 1), At(row + 1, side, 0), 0.92f * worn));
                    faces.Add(new Face(At(row, side, 1), At(row, side, 2), At(row + 1, side, 2), At(row + 1, side, 1), 1.12f * worn));
                }
            }
            // Where one length stands a little higher than the next, or the track ends.
            for (int end = 0; end <= rows; end += rows) faces.Add(new Face(At(end, -1, 2), At(end, -1, 1), At(end, 1, 1), At(end, 1, 2), 0.9f));
            return faces;
        }
    }
}
