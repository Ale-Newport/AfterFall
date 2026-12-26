using Afterfall.Domain.Items;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The one place of a window that describes an item: whatever slot the pointer is over or the focus stands on, else the one
    /// that was chosen. It keeps its height, so nothing moves while the pointer wanders, and that is enough for the longest
    /// description there is (checked in the scene windows_ui); without an item it says what a click does.
    /// </summary>
    public sealed class ItemNote : VisualElement
    {
        /// <summary>Milliseconds an item stays after the pointer has left it: between two slots there is a gap.</summary>
        private const long Lingers = 220;

        /// <summary>From this many letters on a description is set smaller, and from this many as small as it gets.</summary>
        private const int Long = 150, Longest = 260;

        /// <summary>With a gamepad the line at the foot of the screen says what its buttons do; this is what the note is for.</summary>
        private const string PadHint = "Go to a stack to read about it here.";

        private readonly VisualElement _icon;
        private readonly Label _title, _facts, _about;
        private readonly string _hint;
        private readonly IVisualElementScheduledItem _clear;
        private ItemSlot _slot, _kept;
        private ItemDefinition _iconOf;
        private string _shown;
        private bool _forPad;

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

        /// <summary>What a window has to add about the item in a slot, on a line of its own; "" for nothing.</summary>
        public System.Func<ItemSlot, string> More { get; set; }

        /// <summary>The slot it speaks of; null for none.</summary>
        public ItemSlot Slot => _slot ?? _kept;

        /// <summary>The slot it goes back to when no other is looked at: the one that was chosen; null for none.</summary>
        public void Keep(ItemSlot slot)
        {
            if (_kept == slot) return;
            _kept = slot;
            Write();
        }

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
            ItemSlot of = Slot;
            GameInput input = UiManager.Current?.App?.Input;
            bool pad = input != null && input.UsingPad;
            string text = of != null ? of.HoverText : "";
            if (text == _shown && pad == _forPad) return;
            _shown = text;
            _forPad = pad;
            bool any = text.Length > 0;
            UiKit.Show(_icon, any);
            UiKit.Show(_title.parent, any);
            UiKit.SetClass(this, "item-note--idle", !any);
            if (any)
            {
                _title.text = of.Title;
                _facts.text = of.Facts;
            }
            // Descriptions name keys as they are at first; the player may have changed them, or hold a gamepad.
            string about = any ? of.About : pad ? PadHint : _hint, more = any && More != null ? More(of) : "";
            if (more.Length > 0) about = about.Length > 0 ? about + "\n" + more : more;
            _about.text = input != null ? input.Hint(about) : about;
            UiKit.SetClass(_about, "item-note-about--long", any && about.Length > Long && about.Length <= Longest);
            UiKit.SetClass(_about, "item-note-about--longest", any && about.Length > Longest);
            ItemDefinition item = any ? of.Item : null;
            if (item == _iconOf) return;
            _iconOf = item;
            UiKit.SetIcon(_icon, item);
        }
    }
}
