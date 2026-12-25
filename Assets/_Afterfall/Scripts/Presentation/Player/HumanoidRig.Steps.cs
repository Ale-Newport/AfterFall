using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class HumanoidRig
    {
        /// <summary>
        /// Where the feet are in the walking cycle, 0..1: the left heel comes down at 0 and the right one at a half. The steps
        /// are heard when it passes them.
        /// </summary>
        public float StepPhase => !GaitClips.Available ? Mathf.Repeat(_phase / (2f * Mathf.PI) - 0.25f, 1f) : _crouch > 0.5f && GaitClips.Crouch != null ? _crouchGait : _gait;
    }
}
