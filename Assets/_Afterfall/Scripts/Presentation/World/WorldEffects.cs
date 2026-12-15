using Effekseer;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Short-lived, distance-culled world effects. The particle pool belongs to Effekseer.</summary>
    internal static class WorldEffects
    {
        private static EffekseerEffectAsset _dust;

        public static bool Impact(Vector3 contact, Vector3 observer, float strength)
        {
            float radius = 40f + 20f * QualitySettings.GetQualityLevel();
            if ((contact - observer).sqrMagnitude > radius * radius || !EffekseerSystem.IsValid ||
                EffekseerSystem.restInstanceCount < 24) return false;
            if (_dust == null) _dust = Resources.Load<EffekseerEffectAsset>("Effects/ImpactDust");
            if (_dust == null) return false;
            var handle = EffekseerSystem.PlayEffect(_dust, contact);
            if (!handle.exists) return false;
            handle.SetScale(Vector3.one * Mathf.Lerp(0.65f, 1.5f, strength));
            return true;
        }
    }
}
