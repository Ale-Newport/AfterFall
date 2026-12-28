using System;

namespace Afterfall.Services
{
    /// <summary>
    /// Whether the keys at the wheel are written on the screen. Two rows of them hide the vehicle from behind: they are there
    /// before driving off and whenever it stands, and give way once it has been rolling for a while.
    /// </summary>
    public sealed class WheelHints
    {
        /// <summary>Seconds of rolling with the keys in view: on the first stretch after getting in, and after each halt.</summary>
        public const float First = 10f, Again = 3f;
        private const float Rolling = 2.5f, Standing = 0.6f;

        private float _left = First;

        /// <summary>Somebody has just got in.</summary>
        public void Reset() => _left = First;

        /// <summary>Counts <paramref name="dt"/> seconds at <paramref name="speed"/> (m/s) and says whether the keys are shown.</summary>
        public bool Shown(float speed, bool engineOn, float dt)
        {
            speed = Math.Abs(speed);
            if (!engineOn || speed < Standing) _left = Math.Max(_left, Again);
            else if (speed > Rolling) _left = Math.Max(0f, _left - dt);
            return _left > 0f;
        }
    }
}
