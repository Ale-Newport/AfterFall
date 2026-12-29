using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A flat roof as it is seen from the street and from above: the deck, the coping on its parapet and the machinery. The street's stand-in and
    /// the real building draw it here, in the same materials, so neither changes its colour when one replaces the other.
    /// </summary>
    internal static class FlatRoof
    {
        internal static readonly PlanBuilder.M Stone = new PlanBuilder.M(Surface.Concrete, Color.white);
        internal static readonly PlanBuilder.M Casing = new PlanBuilder.M(Surface.PaintedMetal, Color.white, 0.35f, 0.3f);

        /// <summary>How high the coping is (m). One of 6 cm, much paler than the wall, was less than a pixel high from the next street and broke into bright dashes.</summary>
        internal const float CopingHeight = 0.2f;

        // It lies half above and half below the parapet's top, over the wall's 0.3 m and a little beyond both of its faces.
        private const float Across = 0.4f, Out = 0.05f;

        /// <summary>
        /// The deck of a building's roof, <paramref name="roof"/> high, and the coping round its parapet, whose top is at
        /// <paramref name="top"/>. The coping's colour leans towards that of the <paramref name="wall"/>.
        /// </summary>
        internal static void Masonry(MeshBuilder m, float width, float depth, float roof, float top, Color wall)
        {
            m.Color = new Color(0.18f, 0.178f, 0.17f, 0.9f);
            m.Box(new Vector3(0f, roof + 0.02f, 0f), new Vector3(width - 0.4f, 0.06f, depth - 0.4f));
            Color stone = Color.Lerp(new Color(0.55f, 0.54f, 0.51f), wall, 0.4f);
            stone.a = 1f;
            m.Color = stone;
            float x = width * 0.5f + Out - Across * 0.5f, z = depth * 0.5f + Out - Across * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                m.Box(new Vector3(0f, top, side * z), new Vector3(width + 2f * Out, CopingHeight, Across));
                // Between the other two, so that no two tops lie in one plane.
                m.Box(new Vector3(side * x, top, 0f), new Vector3(Across, CopingHeight, depth + 2f * (Out - Across)));
            }
        }

        /// <summary>The ventilation unit and the head of the lift, inside the parapet and where they are seen from the street.</summary>
        internal static void Machinery(MeshBuilder m, float width, float depth, float roof)
        {
            m.Color = new Color(0.4f, 0.41f, 0.41f, 1f);
            var unit = new Vector3(width * 0.2f, roof + 0.65f, depth * -0.15f);
            m.Box(unit, new Vector3(2.2f, 1.3f, 1.5f));
            m.Box(unit + Vector3.up * 0.7f, new Vector3(1.6f, 0.1f, 1f));
            m.Box(new Vector3(width * -0.175f, roof + 1.2f, depth * 0.125f), new Vector3(2.4f, 2.4f, 2.4f));
        }
    }
}
