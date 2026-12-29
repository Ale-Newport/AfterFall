using Effekseer;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Short-lived, distance-culled world effects. Grit and embers come from the particle pool of Effekseer, smoke from the puffs all fires share.</summary>
    internal static partial class WorldEffects
    {
        private static EffekseerEffectAsset _dust, _sparks;

        public static bool Impact(Vector3 contact, Vector3 observer, float strength)
            => Burst(ref _dust, "Effects/ImpactDust", contact, observer, Mathf.Lerp(0.65f, 1.5f, strength), 24);

        private static readonly Color Fumes = new Color(0.46f, 0.44f, 0.42f);

        /// <summary>
        /// A breath of smoke from an exhaust, a broken engine or a barrel: puffs like those of a chimney, so the hour lights them
        /// and by night they are as dark as the road. The wind takes them along in the open, not in a garage or a room. False when it is
        /// too far off to be seen.
        /// </summary>
        public static bool Smoke(Vector3 outlet, Vector3 observer, float size)
        {
            FireEffects here = FireEffects.Here;
            if (here == null || Beyond(outlet, observer)) return false;
            float wide = Mathf.Sqrt(size), wind = Physics.Raycast(outlet, Vector3.up, 14f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? 0.05f : 0.45f;
            // The second follows the first out: a running engine is asked for more often than they last.
            for (int i = 0; i < 2; i++)
            {
                Vector2 aside = Random.insideUnitCircle;
                Color colour = Fumes * Random.Range(0.85f, 1.1f);
                colour.a = Mathf.Clamp(0.16f + 0.24f * size, 0.18f, 0.6f);
                here.Puffs.Release(new Puffs.Puff
                {
                    At = outlet + new Vector3(aside.x, 0f, aside.y) * (0.04f * size), Push = new Vector3(aside.x * 0.25f, 0.6f, aside.y * 0.25f) * wide, Drag = 1.6f, Rise = 0.75f * wide, Wind = wind,
                    Radius = 0.09f * size, Grown = Random.Range(0.26f, 0.38f) * size, Seconds = Random.Range(1.2f, 1.7f) * (0.7f + 0.5f * size), Colour = colour, Late = -0.12f * i
                });
            }
            return true;
        }

        public static bool Sparks(Vector3 outlet, Vector3 observer)
            => Burst(ref _sparks, "Effects/FurnaceSparks", outlet, observer, 1f, 10);

        private static bool Burst(ref EffekseerEffectAsset asset, string resource, Vector3 position, Vector3 observer, float scale, int reserve)
        {
            if (Beyond(position, observer) || !EffekseerSystem.IsValid || EffekseerSystem.restInstanceCount < reserve) return false;
            if (asset == null) asset = Resources.Load<EffekseerEffectAsset>(resource);
            if (asset == null) return false;
            var handle = EffekseerSystem.PlayEffect(asset, position);
            if (!handle.exists) return false;
            handle.SetScale(Vector3.one * scale);
            return true;
        }

        private static bool Beyond(Vector3 position, Vector3 observer)
        {
            float radius = 40f + 20f * QualitySettings.GetQualityLevel();
            return (position - observer).sqrMagnitude > radius * radius;
        }
    }
}
