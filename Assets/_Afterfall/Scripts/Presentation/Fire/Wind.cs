using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The wind that flames lean in and smoke drifts with: always from the same side as the mist (<see cref="GroundMist"/>) and
    /// the clouds, a breath of air in calm weather, a gale in a thunderstorm. For the picture only.
    /// </summary>
    internal static class Wind
    {
        private static readonly int WindId = Shader.PropertyToID("_AfterfallWind");
        private static readonly Vector3 Way = new Vector3(0.9f, 0f, 0.35f).normalized;

        /// <summary>Metres a second, along the ground.</summary>
        public static Vector3 Now { get; private set; } = Way * 0.6f;

        public static float Speed { get; private set; } = 0.6f;

        internal static void Blow(float cloud, float rain, float storm, float time)
        {
            float mean = 0.55f + cloud * 0.5f + rain * 0.9f + storm * 3f;
            // Gusts come and go, and the wind backs and veers a little.
            float gust = Mathf.PerlinNoise(time * 0.17f, 3.1f) * 0.9f + Mathf.PerlinNoise(time * 0.61f, 7.7f) * 0.35f;
            Speed = mean * (0.45f + gust);
            Now = Quaternion.Euler(0f, (Mathf.PerlinNoise(time * 0.05f, 11.3f) - 0.5f) * 50f, 0f) * Way * Speed;
            Shader.SetGlobalVector(WindId, new Vector4(Now.x, 0f, Now.z, Speed));
        }
    }
}
