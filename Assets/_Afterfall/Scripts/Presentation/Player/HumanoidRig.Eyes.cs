using UnityEngine;

namespace Afterfall.Presentation
{
    // Seen through its own eyes the body has no head: it would stand before the camera.
    public sealed partial class HumanoidRig
    {
        /// <summary>Takes the head out of the picture, or shows it again.</summary>
        public void HideHead(bool hide) => (_skin != null ? _skin.Head : _head).localScale = Vector3.one * (hide ? 0.001f : 1f);
    }
}
