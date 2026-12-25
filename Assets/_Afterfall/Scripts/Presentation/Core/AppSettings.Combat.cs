using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>Ticks round the crosshair when a blow or shot lands (red when it kills).</summary>
        public bool HitMarkers = true;

        /// <summary>Red edges and a heartbeat when the survivor is badly hurt.</summary>
        public bool LowHealthEffects = true;

        /// <summary>Signs over infected that are making the survivor out or looking for a noise.</summary>
        public bool AwarenessMarkers = true;

        /// <summary>How much blood blows and shots leave.</summary>
        public Gore Gore = Gore.Full;

        partial void LoadCombat()
        {
            Gore = (Gore)Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "gore", 0), 0, 2);
            AwarenessMarkers = PlayerPrefs.GetInt(Prefix + "awarenessMarkers", 1) == 1;
            HitMarkers = PlayerPrefs.GetInt(Prefix + "hitMarkers", 1) == 1;
            LowHealthEffects = PlayerPrefs.GetInt(Prefix + "lowHealthEffects", 1) == 1;
        }

        partial void SaveCombat()
        {
            PlayerPrefs.SetInt(Prefix + "gore", (int)Gore);
            PlayerPrefs.SetInt(Prefix + "awarenessMarkers", AwarenessMarkers ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "hitMarkers", HitMarkers ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "lowHealthEffects", LowHealthEffects ? 1 : 0);
        }
    }
}
