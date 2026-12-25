using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public sealed partial class BasinWorld
    {
        /// <summary>Half the ground an evacuation post takes up (m), its table towards +Z.</summary>
        public const float PostHalfWidth = 7f, PostHalfDepth = 7.5f;

        /// <summary>
        /// The nearest open ground to a stop with room for an evacuation post, its front towards the stop. It reads the survey
        /// only, so it is the same in every game of a seed and makes no chunk.
        /// </summary>
        public bool PostSite(TransitStop stop, out Vec3 at, out float yaw)
        {
            at = default;
            yaw = 0f;
            if (!IsCoast || stop == null) return false;
            for (float far = 16f; far <= 170f; far += 4f)
            {
                int around = (int)Math.Ceiling(2 * Math.PI * far / 5f);
                for (int i = 0; i < around; i++)
                {
                    double turn = i * 2 * Math.PI / around;
                    float x = stop.Position.X + (float)Math.Sin(turn) * far, z = stop.Position.Z + (float)Math.Cos(turn) * far;
                    float facing = (float)(Math.Atan2(stop.Position.X - x, stop.Position.Z - z) * 180 / Math.PI);
                    if (!Open(x, z, facing)) continue;
                    at = G(x, z);
                    yaw = facing;
                    return true;
                }
            }
            return false;
        }

        private bool Open(float x, float z, float yaw)
        {
            var middle = new Vec3(x, 0f, z);
            float low = float.MaxValue, high = float.MinValue;
            for (int i = -2; i <= 2; i++)
                for (int j = -3; j <= 3; j++)
                {
                    Vec3 p = middle + WorldGenerator.Rotate(new Vec3(i * PostHalfWidth / 2f, 0f, j * PostHalfDepth / 3f), yaw);
                    if (!OpenGround(p.X, p.Z, 1.4f)) return false;
                    float h = CoarseHeight(p.X, p.Z);
                    low = Math.Min(low, h);
                    high = Math.Max(high, h);
                }
            return high - low < 1.2f;
        }
    }
}
