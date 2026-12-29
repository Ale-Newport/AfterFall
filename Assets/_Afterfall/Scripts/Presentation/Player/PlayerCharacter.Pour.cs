using UnityEngine;

namespace Afterfall.Presentation
{
    // Pouring from a can: where the survivor stands for it.
    public sealed partial class PlayerCharacter
    {
        /// <summary>How far from a filler the survivor stands with the can, whose spout reaches there tipped over the hand, and from a dish on the ground, which is poured into from above.</summary>
        private const float PourStandOff = 0.62f, DishStandOff = 0.42f;

        /// <summary>How far to the right of the way they face the filler is then: the can hangs beside the body, not before the belly.</summary>
        private const float PourAside = 0.24f;

        private Vector3 _flank;

        /// <summary>
        /// As <see cref="ActWith"/>, with the can <paramref name="itemId"/> at the <paramref name="filler"/> of a vehicle, whose side
        /// with it looks <paramref name="outward"/>: the survivor steps before that side, from wherever along it they stand.
        /// </summary>
        public float PourInto(string itemId, Vector3 filler, Vector3 outward)
        {
            _flank = outward;
            float contact = ActWith(itemId, BodyAction.Pour, filler);
            _flank = Vector3.zero;
            return contact;
        }

        private float StepUpToPour(Vector3 target)
        {
            if (_flank == Vector3.zero) return PlanApproach(target, target.y < transform.position.y + 0.5f ? DishStandOff : PourStandOff, PourAside);
            // The vehicle itself is in between: nobody walks through it.
            if (Vector3.Dot(transform.position - target, _flank) < 0.2f) return 0f;
            return StepTo(target + _flank * PourStandOff + Vector3.Cross(Vector3.up, _flank) * PourAside);
        }

        /// <summary>Where whoever pours from <paramref name="stands"/> faces: past the filler, which the can beside them points at.</summary>
        private static Vector3 PastCan(Vector3 filler, Vector3 stands)
        {
            Vector3 to = filler - stands;
            to.y = 0f;
            float d = to.magnitude;
            if (d < PourAside * 1.5f) return filler;
            // Turned left by as much as brings the filler to that side.
            return stands + Quaternion.Euler(0f, -Mathf.Asin(PourAside / d) * Mathf.Rad2Deg, 0f) * to;
        }
    }
}
