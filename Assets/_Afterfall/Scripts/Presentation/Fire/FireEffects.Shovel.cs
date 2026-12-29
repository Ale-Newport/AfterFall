using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The earth a shovel throws up: crumbs of it, and a little dust in its own color that the hour lights like everything else.
    internal sealed partial class FireEffects
    {
        /// <summary>The dust of dug earth and of sand (sRGB); earth from under the grass is damp and dark.</summary>
        private static readonly Color DustOfSoil = new Color(0.27f, 0.2f, 0.14f, 0.5f), DustOfSand = new Color(0.6f, 0.51f, 0.37f, 0.5f);

        /// <summary>Crumbs of a shovelful: few enough that the strokes of a digger never take back what still lies there.</summary>
        private const int Crumbs = 4;

        /// <summary>One stroke of a shovel at a point on the ground, tossed over <paramref name="aside"/> (level).</summary>
        internal void Shovelful(Vector3 at, Vector3 aside)
        {
            if ((at - Eye).sqrMagnitude > 60f * 60f) return;
            Ground under = Ground.Dirt;
            if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out RaycastHit hit, 1.5f, Layers.SolidMask, QueryTriggerInteraction.Ignore))
            {
                at = hit.point;
                if (Under(at, hit.collider) == Ground.Sand) under = Ground.Sand;
            }
            Vector3 way = aside.normalized * 0.9f + Vector3.up * 2.5f;
            Clods.Toss(at + Vector3.up * 0.12f, under, Crumbs, way);
            for (int i = 0; i < 4; i++)
            {
                Vector3 spread = Random.insideUnitSphere * 0.3f;
                // It is heavy: up with the shovel, and down again within half a second.
                Puffs.Release(new Puffs.Puff
                {
                    At = at + Vector3.up * 0.08f + spread * 0.25f, Push = way * Random.Range(0.6f, 0.95f) + spread, Drag = 5f, Rise = -0.7f, Wind = 0.1f,
                    Radius = 0.04f, Grown = Random.Range(0.1f, 0.16f), Seconds = Random.Range(0.45f, 0.65f), Colour = under == Ground.Sand ? DustOfSand : DustOfSoil
                });
            }
        }
    }
}
