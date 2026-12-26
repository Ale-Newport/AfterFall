using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // What is said about the item under the pointer, and the parts of the screen the check of the layout looks at (PanelProbe).
    public sealed partial class UiManager
    {
        /// <summary>Below this width of the panel (an interface scale of about 1.3) windows use the smaller slots and all of the screen.</summary>
        private const float TightBelow = 1500f;

        private ItemNote Note => (_window as WindowBase)?.Note;

        /// <summary>Describes an item: in the window's own note where it has one, else beside the pointer.</summary>
        public void ShowItem(ItemSlot slot, Vector2 panelPosition)
        {
            ItemNote note = Note;
            if (note == null || !_window.Root.Contains(slot)) ShowTooltip(slot.HoverText, panelPosition);
            else note.Show(slot.HoverText.Length > 0 ? slot : null);
        }

        public void HideItem()
        {
            Note?.Show(null);
            HideTooltip();
        }

        /// <summary>Beside the pointer, or on its other side where the screen ends.</summary>
        private void PlaceTooltip()
        {
            float width = _tooltip.layout.width, height = _tooltip.layout.height;
            Rect all = _root.layout;
            if (!(width > 1f) || !(all.width > 1f)) return;
            float x = _tooltipAt.x + 18f, y = _tooltipAt.y + 18f;
            if (x + width > all.width - 6f) x = Mathf.Max(6f, _tooltipAt.x - width - 12f);
            if (y + height > all.height - 6f) y = Mathf.Max(6f, _tooltipAt.y - height - 12f);
            _tooltip.style.left = x;
            _tooltip.style.top = y;
        }

        private Vector2 _tooltipAt;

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
