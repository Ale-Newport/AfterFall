using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// A click on an item slot that no mouse made: windows read which button it was and whether Shift was held, so the
    /// gamepad and the keyboard do in a slot exactly what the mouse does.
    /// </summary>
    internal sealed class SlotPress : IPointerEvent
    {
        private readonly Vector3 _at;

        public SlotPress(VisualElement slot, int mouseButton, bool shift)
        {
            button = mouseButton;
            modifiers = shift ? EventModifiers.Shift : EventModifiers.None;
            _at = slot.worldBound.center;
        }

        public int button { get; }
        public EventModifiers modifiers { get; }
        public bool shiftKey => (modifiers & EventModifiers.Shift) != 0;
        public bool ctrlKey => false;
        public bool commandKey => false;
        public bool altKey => false;
        public bool actionKey => false;
        public int pointerId => PointerId.mousePointerId;
        public string pointerType => UnityEngine.UIElements.PointerType.mouse;
        public bool isPrimary => true;
        public int pressedButtons => 0;
        public Vector3 position => _at;
        public Vector3 localPosition => _at;
        public Vector3 deltaPosition => Vector3.zero;
        public float deltaTime => 0f;
        public int clickCount => 1;
        public float pressure => 0f;
        public float tangentialPressure => 0f;
        public float altitudeAngle => 0f;
        public float azimuthAngle => 0f;
        public float twist => 0f;
        public Vector2 tilt => Vector2.zero;
        public PenStatus penStatus => PenStatus.None;
        public Vector2 radius => Vector2.zero;
        public Vector2 radiusVariance => Vector2.zero;
    }
}
