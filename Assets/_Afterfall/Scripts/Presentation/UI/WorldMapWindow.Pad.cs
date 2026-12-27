using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>The map with the gamepad: the left stick moves it under a cross in the middle, the triggers zoom, the right stick scrolls the side.</summary>
    public sealed partial class WorldMapWindow : IPadWindow
    {
        // Screen widths a second would depend on the window; pixels feel the same at every zoom.
        private const float PadPan = 900f;
        private VisualElement _cross;
        private Vector2? _crossRead;

        public string PadHelp(GameInput i) =>
            $"{i.Name(i.WindowPick)} waypoint · {i.Name(i.WindowUse)} marker · triggers zoom · right stick scrolls · D-pad buttons · {i.Name(i.Back)} back";

        public void PadUpdate(GameInput input, float dt, bool onControl)
        {
            if (_cross == null)
            {
                _cross = _viewport.Put(UiKit.Div("map-cross"));
                _cross.pickingMode = PickingMode.Ignore;
            }
            Vector2 move = input.WindowMove.ReadValue<Vector2>();
            // Slow near the middle of the stick, to set the cross on a house.
            move *= move.magnitude;
            float zoom = input.WindowZoom.ReadValue<float>();
            bool moved = move.sqrMagnitude > 0.0001f;
            if (moved)
            {
                _cx += move.x * PadPan * _mpp * dt;
                _cz += move.y * PadPan * _mpp * dt;
            }
            if (Mathf.Abs(zoom) > 0.1f) ZoomAround(Mathf.Pow(0.2f, zoom * dt), null);
            else if (moved) Layout();
            var under = new Vector2(_cx, _cz);
            if (_crossRead != under)
            {
                _crossRead = under;
                SayPlace("Cross", _cx, _cz);
            }
            // With LB held the buttons mean something else (LB + A opens the construction menu).
            if (onControl || input.PadShifted) return;
            if (input.WindowPick.WasPressedThisFrame()) SetWaypointAt(_cx, _cz);
            else if (input.WindowUse.WasPressedThisFrame()) PlaceMarker(_cx, _cz);
        }

        /// <summary>The cross is only there while the pad is in use.</summary>
        private void ShowCross()
        {
            if (_cross == null) return;
            UiKit.Show(_cross, _gc.Input.UsingPad);
            if (_gc.Input.UsingPad || _crossRead == null) return;
            // Back to the mouse: the line waits for the pointer to come over the map.
            _crossRead = null;
            _cursorInfo.text = "";
        }
    }
}
