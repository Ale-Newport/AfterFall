using Afterfall.Domain.Audio;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The sounds of the uncommon infected, each a warning of what comes next.</summary>
    public sealed partial class AudioDirector
    {
        /// <summary>Further than this from a body full of gas nobody has to step back (m).</summary>
        private const float GasReach = 8f;

        /// <summary>One draws breath, or (<paramref name="out_"/>) screams.</summary>
        public void Screamer(Vector3 position, bool out_)
        {
            if (out_) PlayFar("screamer_scream", position, 1f);
            else PlayAt("screamer_breath", position, 1f, 0.03f);
            // The breath is the moment in which it can still be stopped.
            SetCaption(out_ ? $"[A shrill scream {Direction(position)}: it calls the others]" : $"[An infected draws breath {Direction(position)}]", CaptionRank.Danger);
        }

        /// <summary>A body fills with gas.</summary>
        public void Swells(Vector3 position)
        {
            PlayAt("body_hiss", position, 1f, 0.03f);
            if (Carries("body_hiss", position)) SetCaption("[The body swells and hisses]", RankAt(position, GasReach));
        }

        public void Bursts(Vector3 position)
        {
            PlayAt("body_burst", position, 1f, 0.05f);
            if (Carries("body_burst", position)) SetCaption("[The body bursts]", RankAt(position, GasReach));
        }

        /// <summary>A blow on armour.</summary>
        public void Glances(Vector3 position) => PlayAt("hit_metal", position, 0.6f, 0.12f);
    }
}
