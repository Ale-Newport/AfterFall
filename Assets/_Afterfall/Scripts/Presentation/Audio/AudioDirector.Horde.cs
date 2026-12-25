using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The calls of the infected: one that has found prey, and a crowd still out of sight.</summary>
    public sealed partial class AudioDirector
    {
        /// <summary>Most groans that start in one second, however many infected are near.</summary>
        private const float GroansPerSecond = 2.5f;

        private float _nextCall;

        /// <summary>One of them has seen someone and calls those around it. When a whole street does, a few voices are enough.</summary>
        public void InfectedCall(Vector3 position)
        {
            if (Time.time < _nextCall || (position - _gc.Player.transform.position).sqrMagnitude > 45f * 45f) return;
            _nextCall = Time.time + Random.Range(0.4f, 0.9f);
            PlayAt("groan" + Random.Range(0, 3), position + Vector3.up * 1.6f, 1f, 0.2f);
            SetCaption($"[An infected calls the others {Direction(position)}]");
        }

        /// <summary>Many of them groaning far away; <paramref name="position"/> lies in their direction, within reach of a sound source.</summary>
        public void DistantHorde(Vector3 position, float volume, bool caption)
        {
            for (int i = 0; i < 2; i++) PlayAt("groan" + Random.Range(0, 3), position + new Vector3(Random.Range(-5f, 5f), 1.5f, Random.Range(-5f, 5f)), volume, 0.25f);
            if (caption) SetCaption($"[Many infected groan in the distance {Direction(position)}]");
        }
    }
}
