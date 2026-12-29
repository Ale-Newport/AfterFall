using UnityEngine;

namespace Afterfall.Presentation.UI
{
    public sealed partial class UiManager
    {
        /// <summary>The curtain drawn over everything that far, 0 to 1, by whoever plays a scene behind it.</summary>
        internal void Darken(float black)
        {
            // The pages of a game are made after the curtain, which hangs before all of them here.
            if (_curtain.parent == _menuLayer && _menuLayer.IndexOf(_curtain) != _menuLayer.childCount - 1) _curtain.BringToFront();
            _curtainLeft = 0f;
            _curtain.style.opacity = Mathf.Clamp01(black);
            UiKit.Show(_curtain, black > 0f);
        }

        /// <summary>Out of the dark, to whatever is there now.</summary>
        internal void LiftCurtain()
        {
            if (Game == null) UiKit.Show(_curtain, false);
            else DropCurtain();
        }
    }
}
