using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>A figure in a room is lit as the room is (<see cref="RoomLighting"/>).</summary>
    public sealed partial class HumanoidRig
    {
        private bool _inRoom;
        private float _nextLight;

        private void LateUpdate()
        {
            _nextLight -= Time.unscaledDeltaTime;
            if (_nextLight > 0f || !_visible) return;
            // Not all in the same frame.
            _nextLight = 0.12f + 0.04f * (_variant & 1);
            _inRoom = RoomLighting.Light(_renderers, _heldRenderers, transform.position, _inRoom);
        }
    }
}
