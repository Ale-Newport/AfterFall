namespace Afterfall.Presentation
{
    // Stopping time in the strategic view, in worlds whose rules allow it (GameSettings.TacticalPause).
    public sealed partial class GameController
    {
        private bool _stopTime;

        /// <summary>Whether this world's rules let time be stopped in the strategic view.</summary>
        public bool MayPauseTactically => Session.World.Settings.TacticalPause;

        /// <summary>Time stands still: the survivor looks around and gives orders, and nothing moves until it runs on.</summary>
        public bool TacticalPaused => _stopTime && MayPauseTactically && CameraRig.TacticalActive && !IsDead;

        public void ToggleTacticalPause() => _stopTime = !TacticalPaused;

        // Leaving the strategic view lets time run on, so it never stands still by surprise the next time.
        partial void UpdateSkills()
        {
            if (!CameraRig.TacticalActive) _stopTime = false;
        }
    }
}
