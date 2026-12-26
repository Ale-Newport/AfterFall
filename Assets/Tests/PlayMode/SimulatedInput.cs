using UnityEngine.InputSystem;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>Tests that press simulated keys and buttons in the running game.</summary>
    public abstract class SimulatedInput : InputTestFixture
    {
        /// <summary>Far beyond the seconds an editor has been running when it enters play mode.</summary>
        private const double Late = 1e5;

        public override void Setup()
        {
            base.Setup();
            // The clock of simulated input starts at zero and gains a sixtieth of a second per frame. The Input System drops every
            // event dated between leaving edit mode and being in play mode, some ten seconds after the editor started: a test of a few
            // hundred frames would walk into that and lose the rest of its presses.
            currentTime = Late;
        }
    }
}
