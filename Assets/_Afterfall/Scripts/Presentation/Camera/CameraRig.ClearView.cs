using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Crowns have no colliders, so the camera behind the survivor can stand in one. The leaves right before it and those between
    /// it and the survivor are left out of the picture (AfterfallClearView.hlsl); in the strategic view, in flight and in pictures
    /// taken from a fixed place every leaf is shown.
    /// </summary>
    public sealed partial class CameraRig
    {
        private static readonly int ClearViewId = Shader.PropertyToID("_AfterfallClearView");

        // Half the height of somebody who stands, and of a car with its survivor in it.
        private const float WideOnFoot = 1f, WideInCar = 1.8f;

        private void ClearTheView()
        {
            Vector3 middle = _target.position + Vector3.down * 0.55f;
            Shader.SetGlobalVector(ClearViewId, FollowsSurvivor ? new Vector4(middle.x, middle.y, middle.z, _vehicle ? WideInCar : WideOnFoot) : Vector4.zero);
        }

        private void OnDisable() => Shader.SetGlobalVector(ClearViewId, Vector4.zero);
    }
}
