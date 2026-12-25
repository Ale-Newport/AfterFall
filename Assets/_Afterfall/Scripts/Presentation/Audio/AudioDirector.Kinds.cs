using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>The sounds of the uncommon infected, each a warning of what comes next.</summary>
    public sealed partial class AudioDirector
    {
        /// <summary>One draws breath, or (<paramref name="out_"/>) screams.</summary>
        public void Screamer(Vector3 position, bool out_)
        {
            if (out_) PlayFar("infected_scream", position, 1f);
            else PlayAt("infected_inhale", position, 1f, 0.03f);
            SetCaption(out_ ? $"[A shrill scream {Direction(position)}: it calls the others]" : $"[An infected draws breath {Direction(position)}]");
        }

        /// <summary>A body fills with gas.</summary>
        public void Swells(Vector3 position)
        {
            PlayAt("body_hiss", position, 1f, 0.03f);
            SetCaption("[The body swells and hisses]");
        }

        public void Bursts(Vector3 position)
        {
            PlayAt("body_burst", position, 1f, 0.05f);
            SetCaption("[The body bursts]");
        }

        /// <summary>A blow on armour.</summary>
        public void Glances(Vector3 position) => PlayAt("hit_metal", position, 0.6f, 0.12f);
    }
}
