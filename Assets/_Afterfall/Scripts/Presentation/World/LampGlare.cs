using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// How much of its full strength a beam may have: a torch in the hand, a car's headlights. A picture has one exposure, so
    /// right before a lamp made for the way ahead everything would burn out to white. The eye gets used to the glare instead,
    /// and the lamp is turned down by what its light falls on. Faces and clothes keep their details by the shader of the
    /// characters (AfterfallGlare.hlsl), which takes what is still too much for them.
    /// </summary>
    internal static class LampGlare
    {
        /// <summary>The most light that a beam throws on somebody in its middle. The way ahead of them is still to be seen by it.</summary>
        public const float OnSomebody = 5f;

        private static readonly int Things = Layers.SolidMask | 1 << Layers.Vehicle, People = Layers.Mask(Layers.Character, Layers.Zombie);
        private static readonly RaycastHit[] Hits = new RaycastHit[32];

        /// <summary>
        /// How clear the way of a beam is, from <paramref name="least"/> to 1: the mean over its rays (how far each points to
        /// the right and up), each by the square of how far it is free within <paramref name="full"/> metres. Whatever hides
        /// only a part of the beam, a trunk or a post, counts for that part. People are not in it (<see cref="Bearable"/>).
        /// </summary>
        public static float Open(Vector3 from, Vector3 ahead, Vector2[] rays, float full, float least)
        {
            Vector3 right = Vector3.Cross(Vector3.up, ahead).normalized;
            float sum = 0f;
            foreach (Vector2 ray in rays)
            {
                bool blocked = Physics.Raycast(from, ahead + right * ray.x + Vector3.up * ray.y, out RaycastHit hit, full, Things, QueryTriggerInteraction.Ignore);
                sum += blocked ? hit.distance * hit.distance / (full * full) : 1f;
            }
            return Mathf.Max(least, sum / rays.Length);
        }

        /// <summary>
        /// The share of a beam's strength (candela) that whoever stands nearest in its middle, <paramref name="wide"/> metres
        /// to each side, can bear: 1 if nobody does or they are far enough. <paramref name="own"/> is who holds the lamp; whoever
        /// lies on the ground is below its middle.
        /// </summary>
        public static float Bearable(Vector3 from, Vector3 ahead, float wide, float strength, Collider own)
        {
            float nearest = Mathf.Sqrt(strength / OnSomebody), reach = nearest;
            int count = Physics.SphereCastNonAlloc(from, wide, ahead, Hits, reach, People, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                // Who already touches the lamp is given with a distance of nothing.
                float away = Hits[i].distance + wide;
                Collider body = Hits[i].collider;
                if (body == own || away >= nearest || body.bounds.max.y < from.y - 0.3f || Physics.Linecast(from, body.bounds.center, Things, QueryTriggerInteraction.Ignore)) continue;
                nearest = away;
            }
            return Mathf.Min(1f, nearest * nearest / (reach * reach));
        }
    }
}
