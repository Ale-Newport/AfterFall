namespace Afterfall.Presentation
{
    /// <summary>Where gameplay areas keep their own options (each in <c>AppSettings.&lt;Area&gt;.cs</c>, under <see cref="Prefix"/>).</summary>
    public sealed partial class AppSettings
    {
        partial void LoadCombat();
        partial void SaveCombat();
        partial void LoadCondition();
        partial void SaveCondition();
        partial void LoadScavenging();
        partial void SaveScavenging();
        partial void LoadSound();
        partial void SaveSound();
        partial void LoadGraphics();
        partial void SaveGraphics();
        partial void LoadDriving();
        partial void SaveDriving();
        partial void LoadRuns();
        partial void SaveRuns();

        private void LoadAreas()
        {
            LoadCombat();
            LoadCondition();
            LoadScavenging();
            LoadSound();
            LoadGraphics();
            LoadDriving();
            LoadRuns();
        }

        private void SaveAreas()
        {
            SaveCombat();
            SaveCondition();
            SaveScavenging();
            SaveSound();
            SaveGraphics();
            SaveDriving();
            SaveRuns();
        }
    }
}
