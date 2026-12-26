using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// How much of its full strength a beam may have: a torch in the hand, a car's headlights. A picture has one exposure, so
    /// right before a lamp made for the way ahead a wall would burn out to white. The eye gets used to the glare instead, and
    /// the lamp is turned down by what its light falls on. People do not count: the shader of the characters keeps their faces
    /// and clothes (AfterfallGlare.hlsl), and whoever walks behind them has to be seen.
    /// </summary>
    internal static class LampGlare
    {
        private static readonly int Things = Layers.SolidMask | 1 << Layers.Vehicle;
        private static readonly float[] Shares = new float[8];

        /// <summary>
        /// How clear the way of a beam is, from <paramref name="least"/> to 1: the mean over its rays (how far each points to
        /// the right and up, at most eight), each by the square of how far it is free within <paramref name="full"/> metres.
        /// Whatever hides only a part of the beam, a trunk or a post, counts for that part. What stops <paramref name="broad"/>
        /// rays or more, the back of a car or a wall, has the lamp by its own distance.
        /// </summary>
        public static float Open(Vector3 from, Vector3 ahead, Vector2[] rays, float full, float least, int broad)
        {
            Vector3 right = Vector3.Cross(Vector3.up, ahead).normalized;
            float sum = 0f;
            for (int i = 0; i < rays.Length; i++)
            {
                bool blocked = Physics.Raycast(from, ahead + right * rays[i].x + Vector3.up * rays[i].y, out RaycastHit hit, full, Things, QueryTriggerInteraction.Ignore);
                Shares[i] = blocked ? hit.distance * hit.distance / (full * full) : 1f;
                sum += Shares[i];
            }
            System.Array.Sort(Shares, 0, rays.Length);
            return Mathf.Max(least, Mathf.Min(sum / rays.Length, Shares[broad - 1]));
        }
    }
}
