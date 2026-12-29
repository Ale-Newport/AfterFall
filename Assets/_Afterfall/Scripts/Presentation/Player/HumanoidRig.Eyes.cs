using UnityEngine;

namespace Afterfall.Presentation
{
    // Seen through its own eyes the body has no head: it would stand before the camera.
    public sealed partial class HumanoidRig
    {
        /// <summary>
        /// Takes the head out of the picture, or shows it again. The neck goes with it: skin and hair that hang on both would be drawn
        /// out to a cone up to the place of the head, right before the eyes of whoever leans to the wheel.
        /// </summary>
        public void HideHead(bool hide) => (_skin != null ? _skin.Neck : _head).localScale = Vector3.one * (hide ? 0.001f : 1f);
    }
}
