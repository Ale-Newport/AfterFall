using Effekseer;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Short-lived, distance-culled world effects. The particle pool belongs to Effekseer.</summary>
    internal static partial class WorldEffects
    {
        private static EffekseerEffectAsset _dust, _smoke, _sparks;

        public static bool Impact(Vector3 contact, Vector3 observer, float strength)
            => Burst(ref _dust, "Effects/ImpactDust", contact, observer, Mathf.Lerp(0.65f, 1.5f, strength), 24);

        public static bool Smoke(Vector3 outlet, Vector3 observer, float size)
            => Burst(ref _smoke, "Effects/FlueSmoke", outlet, observer, size, 8);

        public static bool Sparks(Vector3 outlet, Vector3 observer)
            => Burst(ref _sparks, "Effects/FurnaceSparks", outlet, observer, 1f, 10);

        private static bool Burst(ref EffekseerEffectAsset asset, string resource, Vector3 position, Vector3 observer, float scale, int reserve)
        {
            float radius = 40f + 20f * QualitySettings.GetQualityLevel();
            if ((position - observer).sqrMagnitude > radius * radius || !EffekseerSystem.IsValid ||
                EffekseerSystem.restInstanceCount < reserve) return false;
            if (asset == null) asset = Resources.Load<EffekseerEffectAsset>(resource);
            if (asset == null) return false;
            var handle = EffekseerSystem.PlayEffect(asset, position);
            if (!handle.exists) return false;
            handle.SetScale(Vector3.one * scale);
            return true;
        }
    }
}
