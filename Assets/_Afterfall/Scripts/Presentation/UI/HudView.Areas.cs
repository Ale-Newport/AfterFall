namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// Where gameplay areas add their own readouts: build elements once, refresh them every frame
    /// (<c>visible</c> is false in the strategic view, with a window open and when dead) or ten times a second.
    /// </summary>
    public sealed partial class HudView
    {
        partial void BuildCombat();
        partial void RefreshCombat(bool visible);
        partial void ReadoutCombat();
        partial void BuildCondition();
        partial void RefreshCondition(bool visible);
        partial void ReadoutCondition();
        partial void BuildScavenging();
        partial void RefreshScavenging(bool visible);
        partial void ReadoutScavenging();
        partial void BuildOutbreak();
        partial void RefreshOutbreak(bool visible);
        partial void ReadoutOutbreak();
        partial void BuildDriving();
        partial void RefreshDriving(bool visible);
        partial void ReadoutDriving();
        partial void BuildSound();
        partial void RefreshSound(bool visible);
        partial void BuildRuns();
        partial void RefreshRuns(bool visible);

        private void BuildAreas()
        {
            BuildCombat();
            BuildCondition();
            BuildScavenging();
            BuildOutbreak();
            BuildDriving();
            BuildSound();
            BuildRuns();
        }

        private void RefreshAreas(bool visible)
        {
            RefreshCombat(visible);
            RefreshCondition(visible);
            RefreshScavenging(visible);
            RefreshOutbreak(visible);
            RefreshDriving(visible);
            RefreshSound(visible);
            RefreshRuns(visible);
        }

        private void RefreshAreaReadouts()
        {
            ReadoutCombat();
            ReadoutCondition();
            ReadoutScavenging();
            ReadoutOutbreak();
            ReadoutDriving();
        }
    }
}
