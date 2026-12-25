using Afterfall.Core;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What the HUD shows of a fight: a hit that landed, where harm came from, how close the survivor is to falling.</summary>
    public sealed class CombatFeedback
    {
        public const float HitSeconds = 0.12f, KillSeconds = 0.3f, HurtSeconds = 1.2f, FlashSeconds = 0.45f;

        /// <summary>Below this share of full health the edges of the view redden and the heart is heard.</summary>
        public const float FaintBelow = 0.35f;

        /// <summary>One wound taken from somewhere: where, when, and how bad (0..1).</summary>
        public struct Hurt
        {
            public Vec3 From;
            public float At;
            public float Strength;
        }

        public readonly Hurt[] Hurts = new Hurt[4];

        private int _hurtIndex;
        private float _beat;

        /// <summary>When a blow or shot of the survivor's last landed, and last killed.</summary>
        public float HitAt { get; private set; } = -10f;

        public float KillAt { get; private set; } = -10f;
        public bool Critical { get; private set; }

        /// <summary>When the survivor was last hurt, and how badly (0..1).</summary>
        public float HurtAt { get; private set; } = -10f;

        public float HurtStrength { get; private set; }

        /// <summary>0 when well; rises from <see cref="FaintBelow"/> to 1 with no health left.</summary>
        public float Faint { get; private set; }

        /// <summary>The heartbeat as it is felt: 1 on the beat, falling to 0 before the next.</summary>
        public float Pulse => Faint > 0f ? Mathf.Exp(-_beat * 4.5f) : 0f;

        public CombatFeedback()
        {
            for (int i = 0; i < Hurts.Length; i++) Hurts[i].At = -10f;
        }

        public void Landed(bool critical, bool killed)
        {
            HitAt = Time.time;
            Critical = critical;
            if (killed) KillAt = Time.time;
        }

        public void Hurting(float amount, Vec3? from)
        {
            float strength = Mathf.Clamp01(amount / 25f);
            HurtStrength = Time.time - HurtAt < FlashSeconds ? Mathf.Max(HurtStrength, strength) : strength;
            HurtAt = Time.time;
            if (from == null) return;
            Hurts[_hurtIndex] = new Hurt { From = from.Value, At = Time.time, Strength = strength };
            _hurtIndex = (_hurtIndex + 1) % Hurts.Length;
        }

        /// <summary>Moves the heart on; true on a beat (one a second when faint, two when nearly gone).</summary>
        public bool Beat(float healthShare, float dt)
        {
            Faint = healthShare <= 0f ? 0f : Mathf.Clamp01(1f - healthShare / FaintBelow);
            if (Faint <= 0f)
            {
                _beat = 1f;
                return false;
            }
            _beat += dt * Mathf.Lerp(1f, 2f, Faint);
            if (_beat < 1f) return false;
            _beat = 0f;
            return true;
        }
    }
}
