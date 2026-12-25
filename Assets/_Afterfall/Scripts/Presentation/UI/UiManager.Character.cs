using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    public sealed partial class UiManager
    {
        /// <summary>Whether the keyboard is writing into a text field, so letter keys are not shortcuts.</summary>
        public bool Typing
        {
            get
            {
                if (_window == null) return false;
                var focused = _root?.panel?.focusController?.focusedElement as VisualElement;
                return focused != null && (focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null);
            }
        }

        public void ToggleCharacter()
        {
            if (_window is CharacterWindow) CloseWindow();
            else OpenWindow(new CharacterWindow(this, Game));
        }
    }
}
