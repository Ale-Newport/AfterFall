using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The calls of the infected: one that has found prey, and a crowd still out of sight.</summary>
    public sealed partial class AudioDirector
    {
        private float _nextCall;

        /// <summary>One of them has seen someone and calls those around it. When a whole street does, a few voices are enough.</summary>
        public void InfectedCall(Vector3 position)
        {
            float d = Vector3.Distance(position, _gc.Player.transform.position);
            if (Time.time < _nextCall || d > 60f) return;
            _nextCall = Time.time + Random.Range(0.4f, 0.9f);
            PlayAt("infected_scream", position + Vector3.up * 1.6f, 0.9f, 0.1f);
            SetCaption($"[An infected calls the others {Direction(position)}, {Afterfall.Domain.Audio.InfectedVoiceRules.Distance(d)}]", 3f);
            if (d < 45f) Disturb();
            _infected.Answer(position);
        }

        /// <summary>Many of them groaning far away, heard from where they are.</summary>
        public void DistantHorde(Vector3 position, float volume, float reach, bool caption)
        {
            for (int i = 0; i < 2; i++)
                Start("groan", position + new Vector3(Random.Range(-9f, 9f), 1.5f, Random.Range(-9f, 9f)), volume, Random.Range(0.78f, 1.05f), false, reach);
            if (caption) SetCaption($"[Many infected groan in the distance {Direction(position)}]", 2f);
        }
    }
}
