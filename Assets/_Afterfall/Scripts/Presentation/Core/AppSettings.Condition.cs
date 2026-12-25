using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>Strength of what panic does to the screen and the ears (dark edges, heartbeat); 0 turns it off.</summary>
        public float PanicEffects = 1f;

        partial void LoadCondition() => PanicEffects = Mathf.Clamp01(PlayerPrefs.GetFloat(Prefix + "panicEffects", 1f));

        partial void SaveCondition()
        {
            PanicEffects = Mathf.Clamp01(PanicEffects);
            PlayerPrefs.SetFloat(Prefix + "panicEffects", PanicEffects);
        }
    }
}
