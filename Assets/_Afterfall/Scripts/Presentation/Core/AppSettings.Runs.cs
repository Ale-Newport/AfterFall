using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>How fast the right stick turns the view (1 = about 210 degrees a second at the edge).</summary>
        public float PadSensitivity = 1f;

        /// <summary>The main menu stands before a street of the game's own world (off: a dark page).</summary>
        public bool LivingMenu = true;

        partial void LoadRuns()
        {
            PadSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "padSensitivity", 1f), 0.2f, 3f);
            LivingMenu = PlayerPrefs.GetInt(Prefix + "livingMenu", 1) == 1;
        }

        partial void SaveRuns()
        {
            PlayerPrefs.SetFloat(Prefix + "padSensitivity", Mathf.Clamp(PadSensitivity, 0.2f, 3f));
            PlayerPrefs.SetInt(Prefix + "livingMenu", LivingMenu ? 1 : 0);
        }
    }
}
