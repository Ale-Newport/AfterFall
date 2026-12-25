using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>How fast the right stick turns the view (1 = about 210 degrees a second at the edge).</summary>
        public float PadSensitivity = 1f;

        partial void LoadRuns() => PadSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(Prefix + "padSensitivity", 1f), 0.2f, 3f);

        partial void SaveRuns() => PlayerPrefs.SetFloat(Prefix + "padSensitivity", Mathf.Clamp(PadSensitivity, 0.2f, 3f));
    }
}
