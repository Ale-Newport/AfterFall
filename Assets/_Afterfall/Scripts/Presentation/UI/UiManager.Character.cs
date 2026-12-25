namespace Afterfall.Presentation.UI
{
    public sealed partial class UiManager
    {
        public void ToggleCharacter()
        {
            if (_window is CharacterWindow) CloseWindow();
            else OpenWindow(new CharacterWindow(this, Game));
        }
    }
}
