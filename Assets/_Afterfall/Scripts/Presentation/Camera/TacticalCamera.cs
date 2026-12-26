using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Elevated strategic view: pan (WASD / middle-drag), rotate (Q/E), zoom (wheel). Moves the
    /// GameObject of a CinemachineCamera without procedural components, so Cinemachine uses
    /// this transform directly and blends to/from the third-person camera.
    /// </summary>
    public sealed class TacticalCamera : MonoBehaviour
    {
        private GameController _gc;
        private Vector3 _focus;
        private float _yaw;
        private float _distance = 55f;
        private const float Pitch = 58f;

        /// <summary>The place on the ground in the middle of the view (Unity metres).</summary>
        internal Vector3 LooksAt => _focus;

        public void Initialize(GameController gc)
        {
            _gc = gc;
        }

        /// <summary>Looks at a place, from <paramref name="distance"/> metres off (0: as far as before).</summary>
        public void Focus(Vector3 point, float yaw, float distance = 0f)
        {
            if (distance > 0f) _distance = distance;
            _focus = point;
            _yaw = yaw;
            Apply();
        }

        private void LateUpdate()
        {
            if (_gc == null || !_gc.CameraRig.TacticalActive) return;
            float dt = Time.unscaledDeltaTime;
            GameInput input = _gc.Input;
            if (_gc.TacticalInputActive)
            {
                Vector2 pan = input.TacPan.ReadValue<Vector2>();
                float speed = (input.TacFast.IsPressed() ? 2.5f : 1f) * Mathf.Lerp(18f, 70f, Mathf.InverseLerp(20f, 140f, _distance));
                Quaternion yawRot = Quaternion.Euler(0, _yaw, 0);
                _focus += yawRot * new Vector3(pan.x, 0, pan.y) * speed * dt;
                if (input.TacDrag.IsPressed())
                {
                    Vector2 d = input.TacLook.ReadValue<Vector2>();
                    _focus -= yawRot * new Vector3(d.x, 0, d.y) * (_distance * 0.0025f);
                }
                _yaw += (input.TacRotate.ReadValue<float>() + input.TacTurn.ReadValue<float>()) * 90f * dt;
                float zoom = input.TacZoom.ReadValue<float>();
                // Over a panel the wheel scrolls the panel.
                if (Mathf.Abs(zoom) > 0.01f && !_gc.Build.IsPlacing && !_gc.Ui.PointerOverUi) _distance = Mathf.Clamp(_distance * (zoom > 0 ? 0.88f : 1.14f), 18f, 160f);
                float glide = input.TacPadZoom.ReadValue<float>();
                if (Mathf.Abs(glide) > 0.1f) _distance = Mathf.Clamp(_distance * Mathf.Pow(0.3f, glide * dt), 18f, 160f);
            }
            float s = _gc.Session.World.Layout.Size;
            // The edges of the world are metres of the world; Unity's origin lies near the survivor, who may stand west or south of it.
            Vector3 origin = Conversions.Origin;
            _focus.x = Mathf.Clamp(_focus.x + origin.x, 0f, s) - origin.x;
            _focus.z = Mathf.Clamp(_focus.z + origin.z, 0f, s) - origin.z;
            _focus.y = _gc.GroundHeight(_focus);
            Apply();
        }

        private void Apply()
        {
            Quaternion rot = Quaternion.Euler(Pitch, _yaw, 0);
            transform.SetPositionAndRotation(_focus + rot * new Vector3(0, 0, -_distance), rot);
        }
    }
}
