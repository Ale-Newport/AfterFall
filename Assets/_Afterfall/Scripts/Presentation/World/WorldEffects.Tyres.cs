using Effekseer;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class WorldEffects
    {
        /// <summary>Dust from under a tyre, in the colour of the ground.</summary>
        public static bool TyreDust(Vector3 at, Vector3 observer, float size, Color colour)
        {
            const float reach = 60f;
            if ((at - observer).sqrMagnitude > reach * reach || !EffekseerSystem.IsValid || EffekseerSystem.restInstanceCount < 40) return false;
            if (_smoke == null) _smoke = Resources.Load<EffekseerEffectAsset>("Effects/FlueSmoke");
            if (_smoke == null) return false;
            EffekseerHandle handle = EffekseerSystem.PlayEffect(_smoke, at);
            if (!handle.exists) return false;
            handle.SetScale(Vector3.one * size);
            handle.SetAllColor(colour);
            return true;
        }
    }
}
