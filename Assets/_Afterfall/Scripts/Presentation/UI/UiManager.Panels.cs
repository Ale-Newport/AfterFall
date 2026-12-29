using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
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
            if (note == null || !_window.Root.Contains(slot)) SayBeside(slot.HoverText, panelPosition);
            else note.Show(slot.HoverText.Length > 0 ? slot : null);
        }

        /// <summary>The mouse pointer is over a slot, or has left it (null). With the gamepad the slot in focus is described instead.</summary>
        public void PointAt(ItemSlot slot, Vector2 panelPosition)
        {
            if (UsingPad) return;
            if (slot != null) ShowItem(slot, panelPosition);
            else HideItem();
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

        /// <summary>The controls of the open window that neither the arrow keys nor the D-pad come to, by what is written on them.</summary>
        internal IEnumerable<string> OutOfReach()
        {
            VisualElement scope = Scope();
            if (scope == null) yield break;
            _stood = false;
            Collect(scope);
            foreach (int i in Afterfall.Services.FocusFinder.Unreached(_boxes, Closest()))
                yield return $"no key comes to {Called(_stops[i])}";
        }

        private static string Called(VisualElement stop) =>
            stop is Button b && b.text.Length > 0 ? "'" + b.text + "'" : stop is ItemSlot s ? "slot " + (s.Index + 1) : "a " + stop.GetType().Name;

        /// <summary>What is wrong with the frame around the control the player stands on: it is in a list that shows only a part of it. "" without a fault.</summary>
        internal string RingFault()
        {
            if (_ringOn == null) return "";
            var list = _ringOn.GetFirstAncestorOfType<ScrollView>();
            Rect whole = RowOr(_ringOn);
            // What is taller than its list can only be seen in part.
            if (list == null || !(whole.height > 1f) || whole.height > list.contentViewport.worldBound.height) return "";
            bool framed = _ring.style.display == DisplayStyle.Flex;
            if (framed && _ringAt.height > whole.height - 2f) return "";
            return $"{Called(_ringOn)} has the focus and {(framed ? "is partly" : "is")} scrolled out of sight";
        }

        /// <summary>Whether the mouse pointer is over something of a window, which then lights up.</summary>
        internal bool PointerRestsOn(VisualElement window)
        {
            if (Mouse.current == null || window?.panel == null) return false;
            Vector2 screen = Mouse.current.position.ReadValue();
            return window.panel.Pick(RuntimePanelUtils.ScreenToPanel(window.panel, new Vector2(screen.x, Screen.height - screen.y))) is VisualElement e && window.Contains(e);
        }

        internal VisualElement HudLayer => _hudLayer;
        internal Rect Vitals => _hud != null ? _hud.Vitals : new Rect(0f, _root.worldBound.yMax, 0f, 0f);
        internal VisualElement Toasts => _toastColumn;

        /// <summary>The line that says what the buttons of the gamepad do; not shown while there is none.</summary>
        internal VisualElement PadLine => _padHelp;
        internal VisualElement StrategicView => _tactical?.Root;
        internal VisualElement DeathPage => _death;
        internal VisualElement QuestionPage => _question;
    }

    public sealed partial class CreativePanel
    {
        internal void ShowDebug() => Show(Tab.Debug);
    }
}
