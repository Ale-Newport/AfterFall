using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class AppSettings
    {
        /// <summary>The journal's next step stands above the vitals.</summary>
        public bool ShowObjective = true;

        partial void LoadScavenging() => ShowObjective = PlayerPrefs.GetInt(Prefix + "objective", 1) == 1;

        partial void SaveScavenging() => PlayerPrefs.SetInt(Prefix + "objective", ShowObjective ? 1 : 0);
    }
}
