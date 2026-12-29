using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>What the survivor wears, and the bag on the back with its own slots under it.</summary>
    public sealed partial class InventoryWindow
    {
        private const int BagRow = PlayerState.HotbarSize;

        private Label _bagInfo;
        private ItemSlot[] _bagSlots;
        private int _bagShown = -1;

        private Label _wornInfo;
        private ItemSlot[] _wornSlots;
        private readonly int[] _wornAt = new int[PlayerState.WornSlots];
        private int _wornShown = -1, _wornRows = -1, _wornVersion = -1;
        private bool _wornPad;

        private void BuildWorn(VisualElement column)
        {
            var head = column.Put(UiKit.Div("row", "pane-head"));
            head.Add(UiKit.Text("Worn", "subtitle"));
            _wornInfo = head.Put(UiKit.Text("", "muted", "pane-facts"));
            _wornSlots = Grid(column, PlayerState.WornSlots, 0, OnWornSlot);
        }

        /// <summary>Takes off what is clicked; with clothing chosen in the backpack, puts that on.</summary>
        private void OnWornSlot(ItemSlot slot, PointerDownEvent e)
        {
            GameSession s = Gc.Session;
            ItemStack chosen = _selected >= 0 ? s.Player.Inventory.GetSlot(_selected) : ItemStack.Empty;
            if (!chosen.IsEmpty && Def(chosen.ItemId)?.Wear != null)
            {
                OpResult on = s.Wear(_selected);
                Report(on);
                if (on.Ok) _selected = -1;
            }
            else if (slot.Index < _wornShown) Report(s.TakeOff(_wornAt[slot.Index]));
            Refresh();
        }

        private void RefreshWornSlots(ItemCatalog items)
        {
            Inventory worn = Gc.Session.Player.Worn;
            if (worn == null || (worn.Version == _wornVersion && Gc.Input.UsingPad == _wornPad)) return;
            _wornVersion = worn.Version;
            _wornPad = Gc.Input.UsingPad;
            _wornShown = 0;
            for (int i = 0; i < worn.SlotCount && _wornShown < _wornAt.Length; i++)
                if (!worn.GetSlot(i).IsEmpty) _wornAt[_wornShown++] = i;
            // Whole rows, with room for one more.
            int rows = Math.Min(_wornSlots.Length / BagRow, _wornShown / BagRow + 1);
            for (int i = 0; i < _wornSlots.Length; i++)
            {
                if (rows != _wornRows) UiKit.Show(_wornSlots[i], i < rows * BagRow);
                _wornSlots[i].Set(i < _wornShown ? worn.GetSlot(_wornAt[i]) : ItemStack.Empty, items);
            }
            _wornRows = rows;
            _wornInfo.text = _wornShown == 0 ? _wornPad ? "Nothing extra. Use clothing to put it on." : "Nothing extra. Right-click clothing to put it on."
                : $"Warmth +{WearRules.Insulation(worn, items):0.#} °C · protection {WearRules.Protection(worn, items) * 100f:0}% · choose one to take off";
        }

        private VisualElement _bagAid;
        private string _bagAidShown = "";

        /// <summary>Whatever in the bag on the back treats a wound now gets a button under the wounds: it is used where it lies.</summary>
        private void RefreshBagAid(ItemCatalog items)
        {
            GameSession s = Gc.Session;
            Inventory inv = s.Player.Inventory;
            var key = new System.Text.StringBuilder();
            for (int i = inv.SlotCount; s.Wounds.Count > 0 && i < inv.SlotsAtHand; i++)
            {
                int wound = s.WoundFor(i);
                if (wound >= 0) key.Append(i).Append(':').Append(inv.GetSlot(i).ItemId).Append(TreatLabel(items.Get(inv.GetSlot(i).ItemId), s.Wounds[wound])).Append('|');
            }
            string now = key.ToString();
            if (now == _bagAidShown) return;
            _bagAidShown = now;
            _bagAid.Clear();
            for (int i = inv.SlotCount; now.Length > 0 && i < inv.SlotsAtHand; i++)
            {
                int wound = s.WoundFor(i), slot = i;
                if (wound < 0) continue;
                ItemDefinition d = items.Get(inv.GetSlot(i).ItemId);
                _bagAid.Add(UiKit.Btn($"{TreatLabel(d, s.Wounds[wound])} ({d.Name}, in the bag)", () => Report(Gc.TreatWound(s.WoundFor(slot), slot)), "btn--small"));
            }
        }

        private void BuildBag(VisualElement column)
        {
            _bagInfo = column.Put(UiKit.Text("", "wrap"));
            _bagSlots = Grid(column, BagRow * 4, 0, OnBagSlot);
        }

        /// <summary>Puts the chosen backpack stack in; with none chosen, takes the clicked stack out (half of it with Shift).</summary>
        private void OnBagSlot(ItemSlot slot, PointerDownEvent e)
        {
            GameSession s = Gc.Session;
            if (_selected >= 0 && !s.Player.Inventory.GetSlot(_selected).IsEmpty)
            {
                OpResult put = s.PutInWornBag(_selected);
                Report(put);
                if (put.Ok) _selected = -1;
            }
            else
            {
                IReadOnlyList<ItemStack> inside = BagRules.Contents(s.WornBag);
                if (slot.Index < inside.Count) Report(s.TakeOutOfWornBag(slot.Index, e.shiftKey ? Math.Max(1, inside[slot.Index].Quantity / 2) : int.MaxValue));
            }
            Refresh();
        }

        private void RefreshBag(ItemCatalog items)
        {
            ItemStack bag = Gc.Session.WornBag;
            ItemDefinition d = bag.IsEmpty ? null : items.Get(bag.ItemId);
            IReadOnlyList<ItemStack> inside = BagRules.Contents(bag);
            // Whole rows, with room for one more: an empty bag shows one row, not all it could hold.
            int rows = d == null ? 0 : Math.Min((d.Container.Slots + BagRow - 1) / BagRow, inside.Count / BagRow + 1);
            int show = d == null ? 0 : Math.Min(Math.Min(Math.Max(d.Container.Slots, inside.Count), rows * BagRow), _bagSlots.Length);
            if (show != _bagShown)
            {
                _bagShown = show;
                UiKit.Show(_bagInfo, show > 0);
                UiKit.Show(_bagSlots[0].parent, show > 0);
                for (int i = 0; i < _bagSlots.Length; i++) UiKit.Show(_bagSlots[i], i < show);
            }
            if (d == null) return;
            for (int i = 0; i < show; i++) _bagSlots[i].Set(i < inside.Count ? inside[i] : ItemStack.Empty, items);
            _bagInfo.text = $"{d.Name} on your back: {inside.Count}/{d.Container.Slots} stacks, {BagRules.ContentsWeight(items, bag):0.#}/{d.Container.MaxWeight:0.#} kg. "
                + (_selected >= 0 ? "Choose a place here to put the chosen stack in." : inside.Count > 0 ? "Choose a stack to take it out." : "Choose something above, then a place here to put it in.");
        }
    }
}
