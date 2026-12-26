using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The parts of the screen beside the open window, for the check of their layout (PanelProbe).
    public sealed partial class UiManager
    {
        internal VisualElement HudLayer => _hudLayer;
        internal VisualElement Toasts => _toastColumn;
        internal VisualElement StrategicView => _tactical?.Root;
        internal VisualElement DeathPage => _death;
        internal VisualElement QuestionPage => _question;
    }

    public sealed partial class CreativePanel
    {
        internal void ShowDebug() => Show(Tab.Debug);
    }
}
