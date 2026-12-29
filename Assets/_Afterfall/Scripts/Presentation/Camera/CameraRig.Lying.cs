using UnityEngine;

namespace Afterfall.Presentation
{
    // The survivor off their feet: the view goes down with them.
    public sealed partial class CameraRig
    {
        /// <summary>From the hips of somebody standing to the point the camera follows.</summary>
        private const float AboveHips = 0.67f;

        /// <summary>The point followed: over the head of whoever stands, over the body of whoever lies.</summary>
        private Vector3 Anchor()
        {
            PlayerCharacter p = _gc.Player;
            return p.Abed ? p.Rig.HipsPosition + Vector3.up * AboveHips : p.transform.position + Vector3.up * (p.IsCrouching ? 1.15f : 1.6f);
        }
    }
}
