using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class WorldEffects
    {
        /// <summary>The dust an explosion throws up, as wide as its <paramref name="radius"/>.</summary>
        public static bool Blast(Vector3 at, Vector3 observer, float radius)
            => Burst(ref _dust, "Effects/ImpactDust", at, observer, Mathf.Clamp(radius, 2f, 9f), 6);
    }
}
