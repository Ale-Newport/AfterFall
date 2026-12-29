using System.Collections.Generic;
using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal sealed partial class FireEffects
    {
        /// <summary>
        /// Seconds after which a burning patch nobody speaks for any more (its device is spent or was put out) dies down: more
        /// than the longest frame there is (Time.maximumDeltaTime), or a hitch would put the fire out and light it again.
        /// </summary>
        private const float Forgotten = 0.35f;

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
            Ground under = Physics.Raycast(at + Vector3.up * 0.4f, Vector3.down, out RaycastHit hit, 2f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? Under(hit.point, hit.collider) : Ground.Dirt;
            // Its char reaches as far as the flames stand; the rest is only singed.
            scorch = Scorches.Burn(at, radius * 1.6f, under, false, 0.12f, 0.7f, 14f);
            if (lit)
            {
                // It goes up with a whoosh: a blink of light, drops of burning fuel, and a roll of black smoke after the first flames.
                Lights.Burst(at + Vector3.up * 0.8f, FireMaterials.Warm, 14f, 6f + radius * 3f, 1f);
                Sparks.Throw(at + Vector3.up * 0.15f, Vector3.up * 0.5f, 10 + Level * 6, 3.2f + radius, 0.9f, 0.014f);
                for (int i = 0; i < 9; i++)
                {
                    float a = i * 0.7f + salt;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    Puffs.Release(new Puffs.Puff
                    {
                        At = at + way * (radius * Random.Range(0.1f, 0.5f)) + Vector3.up * 0.6f, Push = way * Random.Range(0.5f, 1.6f) + Vector3.up * Random.Range(1f, 3f), Drag = 1.3f, Rise = 0.8f, Wind = 0.8f, Radius = 0.35f,
                        Grown = Random.Range(1.3f, 2.2f), Seconds = Random.Range(1.6f, 3.2f), Colour = new Color(0.16f, 0.15f, 0.145f, 0.36f), Glow = FireMaterials.Warm * 1.6f, GlowSeconds = 0.8f, Late = Random.Range(-0.7f, -0.25f)
                    });
                }
            }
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
