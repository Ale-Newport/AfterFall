using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The trunks of the dead as something a foot comes down on. They have no colliders to walk into, so whoever poses feet asks
    /// here how high the ground is with a body on it: the hips and the chest, not the arms and shins, which nobody treads on for long.
    /// </summary>
    internal static class LyingBodies
    {
        /// <summary>From where to where along a body its trunk lies, half its width, and how high it is there (metres).</summary>
        private const float From = 0.62f, To = 1.52f, Half = 0.17f, Height = 0.235f;

        /// <summary>Over how many metres the height falls off beside the trunk.</summary>
        private const float Edge = 0.1f;

        private struct Body
        {
            public Transform At;
            public float Way;
        }

        private static readonly List<Body> _all = new List<Body>();

        /// <summary>Notes a body that lies with its feet at <paramref name="at"/> and its head along its forward axis (on its back: behind it).</summary>
        internal static void Add(Transform at, bool onFace) => _all.Add(new Body { At = at, Way = onFace ? 1f : -1f });

        internal static void Remove(Transform at)
        {
            for (int i = _all.Count - 1; i >= 0; i--)
                if (_all[i].At == at) _all.RemoveAt(i);
        }

        /// <summary>Whether one lies within a few steps of <paramref name="at"/>.</summary>
        internal static bool Near(Vector3 at)
        {
            foreach (Body b in _all)
                if (b.At != null && (b.At.position - at).sqrMagnitude < 9f) return true;
            return false;
        }

        /// <summary>How much higher than the ground a foot stands at <paramref name="at"/>.</summary>
        internal static float Rise(Vector3 at)
        {
            float most = 0f;
            foreach (Body b in _all)
            {
                if (b.At == null || (b.At.position - at).sqrMagnitude > 4f) continue;
                Vector3 p = b.At.InverseTransformPoint(at);
                if (Mathf.Abs(p.y) > 0.6f) continue;
                float along = p.z * b.Way, off = Mathf.Max(Mathf.Abs(p.x) - Half, Mathf.Max(From - along, along - To));
                float k = 1f - Mathf.Clamp01(off / Edge);
                most = Mathf.Max(most, Height * k * k * (3f - 2f * k));
            }
            return most;
        }
    }
}
