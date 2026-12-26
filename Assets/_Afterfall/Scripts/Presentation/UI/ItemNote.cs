using Afterfall.Domain.Items;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The one place of a window that describes an item: whatever slot the pointer is over or the focus stands on. It keeps its
    /// height, so nothing moves while the pointer wanders; without an item it says what a click does.
    /// </summary>
    public sealed class ItemNote : VisualElement
    {
        /// <summary>Milliseconds an item stays after the pointer has left it: between two slots there is a gap.</summary>
        private const long Lingers = 220;

        /// <summary>From this many letters on a description is set smaller, to keep to its three lines.</summary>
        private const int Long = 150;

        private readonly VisualElement _icon;
        private readonly Label _title, _facts, _about;
        private readonly string _hint;
        private readonly IVisualElementScheduledItem _clear;
        private ItemSlot _slot;
        private ItemDefinition _iconOf;
        private string _shown;

        public ItemNote(string hint)
        {
            _hint = hint;
            AddToClassList("item-note");
            pickingMode = PickingMode.Ignore;
            _icon = this.Put(UiKit.ItemIcon(null, "icon-36"));
            var col = this.Put(UiKit.Div("item-note-words"));
            var head = col.Put(UiKit.Div("row"));
            _title = head.Put(UiKit.Text("", "item-note-title"));
            _facts = head.Put(UiKit.Text("", "item-note-facts"));
            _about = col.Put(UiKit.Text("", "item-note-about"));
            _clear = schedule.Execute(() => Turn(null));
            _clear.Pause();
            Write();
        }

        /// <summary>The slot it speaks of; null for none.</summary>
        public ItemSlot Slot => _slot;

        /// <summary>Turns to a slot at once; away from it only after a moment.</summary>
        public void Show(ItemSlot slot)
        {
            if (slot == null)
            {
                if (_slot != null && !_clear.isActive) _clear.ExecuteLater(Lingers);
                return;
            }
            _clear.Pause();
            Turn(slot);
        }

        /// <summary>Follows what is in the slot: it may just have been taken out.</summary>
        public void Refresh() => Write();

        private void Turn(ItemSlot slot)
        {
            _slot = slot;
            Write();
        }

        private void Write()
        {
            string text = _slot != null ? _slot.HoverText : "";
            if (text == _shown) return;
            _shown = text;
            bool any = text.Length > 0;
            UiKit.Show(_icon, any);
            UiKit.Show(_title.parent, any);
            UiKit.SetClass(this, "item-note--idle", !any);
            if (any)
            {
                _title.text = _slot.Title;
                _facts.text = _slot.Facts;
            }
            _about.text = any ? _slot.About : _hint;
            UiKit.SetClass(_about, "item-note-about--long", any && _slot.About.Length > Long);
            ItemDefinition item = any ? _slot.Item : null;
            if (item == _iconOf) return;
            _iconOf = item;
            UiKit.SetIcon(_icon, item);
        }
    }
}
