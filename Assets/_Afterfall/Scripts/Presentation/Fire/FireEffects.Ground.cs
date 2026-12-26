using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal sealed partial class FireEffects
    {
        /// <summary>Seconds after which a burning patch nobody speaks for any more (its device is spent or was put out) dies down.</summary>
        private const float Forgotten = 0.4f;

        private readonly List<FlameView> _patches = new List<FlameView>();

        /// <summary>Patches of ground that burn or still smoulder.</summary>
        internal int Patches => _patches.Count;

        /// <summary>
        /// Fuel burns on the ground round <paramref name="at"/>. Whoever owns it says every frame how strongly
        /// (<see cref="FlameView.Burn"/>). A patch just <paramref name="lit"/> flares up; one found burning simply burns.
        /// </summary>
        internal FlameView BurnGround(Vector3 at, float radius, int salt, bool lit, out int scorch)
        {
            FlameView f = FlameView.OnGround(transform, at, radius, salt);
            _patches.Add(f);
            scorch = Scorches.Burn(at, radius * 1.12f, 0.12f, 0.7f, 14f);
            if (lit) Lights.Burst(at + Vector3.up * 0.8f, FireLights.Warm, 14f, 6f + radius * 3f, 0.5f);
            return f;
        }

        private void TickPatches()
        {
            for (int i = _patches.Count - 1; i >= 0; i--)
            {
                FlameView f = _patches[i];
                if (Time.time - f.Told > Forgotten && f.Wanted > 0f) f.Burn(0f);
                if (f.enabled) continue;
                _patches.RemoveAt(i);
                Destroy(f.gameObject);
            }
        }
    }
}
