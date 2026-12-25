using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>Ticks round the crosshair when a blow or shot lands (red when it kills).</summary>
        public bool HitMarkers = true;

        /// <summary>Red edges and a heartbeat when the survivor is badly hurt.</summary>
        public bool LowHealthEffects = true;

        partial void LoadCombat()
        {
            HitMarkers = PlayerPrefs.GetInt(Prefix + "hitMarkers", 1) == 1;
            LowHealthEffects = PlayerPrefs.GetInt(Prefix + "lowHealthEffects", 1) == 1;
        }

        partial void SaveCombat()
        {
            PlayerPrefs.SetInt(Prefix + "hitMarkers", HitMarkers ? 1 : 0);
            PlayerPrefs.SetInt(Prefix + "lowHealthEffects", LowHealthEffects ? 1 : 0);
        }
    }
}
