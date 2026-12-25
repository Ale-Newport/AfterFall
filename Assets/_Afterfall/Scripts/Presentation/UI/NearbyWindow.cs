using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// Everything within reach at once (G): the containers around the survivor and what lies on the ground on the left, what is
    /// in the one picked in the middle, and the backpack on the right.
    /// </summary>
    public sealed class NearbyWindow : WindowBase
    {
        private const float RescanEvery = 0.5f;

        private enum Order { AsItLies, ByKind, Heaviest }

        private sealed class Entry
        {
            public NearbyPlace Place;
            public Button Button;
            public Label State;
        }

        private readonly LootPane _hands;
        private readonly VisualElement _list, _grid;
        private readonly Label _title, _hint;
        private readonly Button _takeAll, _look;
        private readonly ItemSlot[] _bag;
        private readonly List<ItemSlot> _slots = new List<ItemSlot>();
        private readonly List<NearbyPlace> _found = new List<NearbyPlace>();
        private readonly List<Entry> _entries = new List<Entry>();
        private readonly InputAction _key;

        /// <summary>The containers and slots behind the grid, in the order they are shown.</summary>
        private readonly List<(EntityId Inventory, int Index)> _behind = new List<(EntityId, int)>();
        private readonly System.Comparison<(EntityId Inventory, int Index)> _order;
        private readonly Label _compare;
        private readonly Button _sort;
        private Order _sorted;
        private NearbyPlace _picked;
        private float _nextScan;

        public NearbyWindow(UiManager ui, GameController gc) : base(ui, gc, "Within reach")
        {
            Root.Add(UiKit.Text("Click a stack to move it to the other side (shift-click moves half).", "muted"));
            var body = Root.Put(UiKit.Div("row"));
            body.style.alignItems = Align.FlexStart;
            var list = body.Put(new ScrollView(ScrollViewMode.Vertical));
            list.AddToClassList("nearby-list");
            list.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            list.style.maxHeight = 640;
            _list = list;

            var middle = body.Put(UiKit.Div("col"));
            middle.style.width = 580;
            var head = middle.Put(UiKit.Div("row"));
            _title = head.Put(UiKit.Text("", "subtitle"));
            _takeAll = head.Put(UiKit.Btn("Take all", TakeAll, "btn--small", "btn--primary"));
            _look = head.Put(UiKit.Btn("Look through it", () => Pick(_picked), "btn--small"));
            _sort = head.Put(UiKit.Btn("", () =>
            {
                _sorted = (Order)(((int)_sorted + 1) % 3);
                Show();
            }, "btn--small"));
            _order = Compare;
            _hint = middle.Put(UiKit.Text("", "muted"));
            _grid = middle.Put(UiKit.Div("grid"));
            _compare = middle.Put(UiKit.Text("", "muted"));

            var right = body.Put(UiKit.Div("col"));
            right.style.marginLeft = 18;
            right.style.width = 580;
            right.Add(UiKit.Text("Carried", "subtitle"));
            _bag = Grid(right, PlayerState.BackpackSlots, PlayerState.HotbarSize, (s, e) => PutAway(s.Index, e.shiftKey));
            _hands = new LootPane(gc, Root, () =>
            {
                if (_picked != null) Gc.ReachInto(_picked);
            });

            // The same key closes it; the gameplay keys are off while a window is open, so it listens by itself.
            _key = gc.Input.Search.Clone();
            _key.performed += _ => Root.schedule.Execute(() =>
            {
                if (Ui.CurrentWindow == this) Ui.CloseWindow();
            });
            _key.Enable();
        }

        /// <summary>What the last look round found (the scripted tour).</summary>
        internal IReadOnlyList<NearbyPlace> Places => _found;

        /// <summary>Turns to the listed place that is the same as one of <see cref="Places"/>.</summary>
        internal void PickLike(NearbyPlace place) => Pick(_entries.Find(e => e.Place.Is(place))?.Place);

        public override void OnClose()
        {
            _hands.Close();
            _key.Dispose();
        }

        /// <summary>Turns to a place: the hands stop what they were doing and look through it, when nobody has yet.</summary>
        internal void Pick(NearbyPlace place)
        {
            Gc.Session.StopLooting();
            _picked = place;
            if (place != null && !place.IsGround)
            {
                if (place.View is FittingView fitting)
                {
                    OpResult r = Gc.Session.UseFitting(fitting.Kind, fitting.Key, fitting.FocusPoint.ToSim(), out Inventory store);
                    if (!r.Ok || store == null)
                    {
                        Report(r);
                        return;
                    }
                    place.Inventory = store.Id;
                }
                if (place.View is CorpseView body)
                {
                    OpResult r = Gc.Session.ReachBody(body.Id, out Inventory pockets);
                    if (!r.Ok)
                    {
                        Report(r);
                        return;
                    }
                    place.Inventory = pockets.Id;
                }
                Report(Gc.Session.OpenStore(place.Inventory));
                Gc.LastContainer = place.Inventory;
                Gc.ReachInto(place);
            }
            Show();
        }

        internal void TakeAll()
        {
            if (_picked == null) return;
            if (!_picked.IsGround)
            {
                Report(_hands.TakeAll(_picked.Inventory));
                return;
            }
            foreach (EntityId drop in _picked.Drops.ToArray())
            {
                OpResult r = _hands.TakeAll(drop);
                if (r.Ok) continue;
                Report(r);
                return;
            }
        }

        private void Take(ItemSlot slot, bool half)
        {
            if (slot.Index < _behind.Count) Report(_hands.Move(_behind[slot.Index].Inventory, _behind[slot.Index].Index, Gc.Session.Player.Inventory.Id, half));
            Show();
        }

        private void PutAway(int slot, bool half)
        {
            ItemStack st = Gc.Session.Player.Inventory.GetSlot(slot);
            if (_picked == null || st.IsEmpty) return;
            if (_picked.IsGround)
            {
                Report(Gc.Session.DropFromSlot(slot, half ? Mathf.Max(1, st.Quantity / 2) : st.Quantity));
                _nextScan = 0f;
            }
            else Report(_hands.Move(Gc.Session.Player.Inventory.Id, slot, _picked.Inventory, half));
            Show();
        }

        /// <summary>Lists what the grid shows: a container's slots, or on the ground the stacks of every bundle in turn.</summary>
        private void Lay()
        {
            _behind.Clear();
            if (_picked == null) return;
            if (_picked.IsGround)
                foreach (EntityId drop in _picked.Drops) Lay(drop, false);
            else if (Gc.Session.Unsearched(_picked.Inventory))
            {
                Lay(_picked.Inventory, true); // how much is in it is not known either
                return;
            }
            else Lay(_picked.Inventory, _sorted == Order.AsItLies);
            if (_sorted != Order.AsItLies) _behind.Sort(_order);
        }

        private void Lay(EntityId id, bool emptyToo)
        {
            Inventory inv = Gc.Session.World.FindInventory(id);
            if (inv == null) return;
            for (int i = 0; i < inv.SlotCount; i++)
                if (emptyToo || !inv.GetSlot(i).IsEmpty) _behind.Add((id, i));
        }

        private int Compare((EntityId Inventory, int Index) a, (EntityId Inventory, int Index) b)
        {
            ItemCatalog items = Gc.Session.Content.Items;
            ItemStack x = Gc.Session.World.FindInventory(a.Inventory).GetSlot(a.Index), y = Gc.Session.World.FindInventory(b.Inventory).GetSlot(b.Index);
            int c = 0;
            if (_sorted == Order.Heaviest) c = Inventory.StackWeight(items, y).CompareTo(Inventory.StackWeight(items, x));
            else if (items.TryGet(x.ItemId, out ItemDefinition dx) && items.TryGet(y.ItemId, out ItemDefinition dy))
            {
                c = dx.Category.CompareTo(dy.Category);
                if (c == 0) c = string.CompareOrdinal(dx.Name, dy.Name);
            }
            if (c == 0) c = a.Inventory.Value.CompareTo(b.Inventory.Value);
            return c != 0 ? c : a.Index.CompareTo(b.Index);
        }

        /// <summary>How a weapon, a garment or a bag under the pointer measures up to the one in use.</summary>
        private void CompareWith(ItemSlot slot)
        {
            _compare.text = "";
            if (slot == null || slot.Index >= _behind.Count) return;
            Inventory inv = Gc.Session.World.FindInventory(_behind[slot.Index].Inventory);
            if (inv == null || Gc.Session.Unsearched(inv.Id)) return;
            ItemStack st = inv.GetSlot(_behind[slot.Index].Index);
            ItemCatalog items = Gc.Session.Content.Items;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition d)) return;
            if (d.Tool != null)
            {
                ItemDefinition held = Gc.Session.EquippedItem;
                _compare.text = $"{d.Name}: damage {d.Tool.Damage:0}, reach {d.Tool.Range:0.0} m" + (held?.Tool != null && held != d ? $" · in hand, {held.Name}: {held.Tool.Damage:0}, {held.Tool.Range:0.0} m" : "");
                return;
            }
            EquipSlot where = d.Wear != null ? d.Wear.Slot : d.Container != null ? d.Container.Slot : EquipSlot.None;
            if (where == EquipSlot.None) return;
            Inventory worn = Gc.Session.Player.Worn;
            int at = worn == null ? -1 : WearRules.WornIndex(worn, items, where);
            ItemDefinition now = at >= 0 && items.TryGet(worn.GetSlot(at).ItemId, out ItemDefinition w) ? w : null;
            _compare.text = $"{Measure(d)} · worn there now: {(now == null ? "nothing" : Measure(now))}";
        }

        private static string Measure(ItemDefinition d) => d.Container != null
            ? $"{d.Name}, {d.Container.Slots} slots up to {d.Container.MaxWeight:0.#} kg" + (d.Wear != null && d.Wear.Carry > 0f ? $", carry {d.Wear.Carry:0.#} kg more" : "")
            : $"{d.Name}, warmth {d.Wear.Insulation:0.#}, stops {d.Wear.Scratch:0}% of scratches and {d.Wear.Bite:0}% of bites";

        public override void Refresh()
        {
            if (Gc.Session.Player.Vitals.IsDead)
            {
                Ui.CloseWindow();
                return;
            }
            if (Time.unscaledTime >= _nextScan) Scan();
            Show();
        }

        /// <summary>Looks round again: places keep their order while they stay within reach.</summary>
        private void Scan()
        {
            bool first = _entries.Count == 0;
            _nextScan = Time.unscaledTime + RescanEvery;
            Gc.PlacesInReach(_found);
            bool same = _found.Count == _entries.Count;
            foreach (NearbyPlace p in _found)
            {
                Entry old = _entries.Find(e => e.Place.Is(p));
                if (old == null)
                {
                    same = false;
                    continue;
                }
                old.Place.Inventory = p.Inventory;
                old.Place.Drops.Clear();
                old.Place.Drops.AddRange(p.Drops);
            }
            if (!same)
            {
                var order = new List<NearbyPlace>();
                foreach (Entry e in _entries)
                    if (_found.Exists(p => p.Is(e.Place))) order.Add(e.Place);
                foreach (NearbyPlace p in _found)
                    if (!order.Exists(o => o.Is(p))) order.Add(p);
                _entries.Clear();
                _list.Clear();
                foreach (NearbyPlace p in order)
                {
                    NearbyPlace place = p;
                    var entry = new Entry { Place = p, Button = _list.Put(UiKit.Btn("", () => Pick(place), "btn--small", "nearby-place")) };
                    Label name = entry.Button.Put(UiKit.Text(p.Name, "nearby-name"));
                    name.pickingMode = PickingMode.Ignore;
                    entry.State = entry.Button.Put(UiKit.Text("", "muted"));
                    entry.State.pickingMode = PickingMode.Ignore;
                    _entries.Add(entry);
                }
                if (_picked != null && !_entries.Exists(e => e.Place == _picked))
                {
                    Gc.Session.StopLooting();
                    _picked = null;
                }
            }
            // Opening it turns to the nearest place straight away.
            if (first && _picked == null && _entries.Count > 0) Pick(_entries[0].Place);
        }

        private void Show()
        {
            ItemCatalog items = Gc.Session.Content.Items;
            foreach (Entry e in _entries)
            {
                e.State.text = StateOf(e.Place);
                UiKit.SetClass(e.Button, "btn--selected", e.Place == _picked);
            }
            Inventory inv = _picked == null || _picked.IsGround ? null : Gc.Session.World.FindInventory(_picked.Inventory);
            bool unknown = inv != null && Gc.Session.Unsearched(inv.Id);
            Lay();
            int count = _behind.Count;
            _title.text = _picked?.Name ?? (_entries.Count == 0 ? "Nothing within reach" : "Pick a place");
            _hint.text = _entries.Count == 0 ? "Stand next to a cupboard, a crate, an open trunk or something on the ground."
                : _picked != null && _picked.IsGround ? "Click something in your backpack to put it down here."
                : unknown && !Gc.Session.Looting.Busy ? "You have not looked through it yet." : "";
            UiKit.Show(_takeAll, _picked != null && !unknown);
            UiKit.Show(_sort, _picked != null && !unknown);
            _sort.text = _sorted == Order.AsItLies ? "Sort: as it lies" : _sorted == Order.ByKind ? "Sort: by kind" : "Sort: heaviest first";
            UiKit.Show(_look, unknown && !Gc.Session.Looting.Busy);
            while (_slots.Count < count)
            {
                var slot = new ItemSlot(_slots.Count) { Clicked = (s, e) => Take(s, e.shiftKey) };
                slot.RegisterCallback<PointerEnterEvent>(_ => CompareWith(slot));
                slot.RegisterCallback<PointerLeaveEvent>(_ => CompareWith(null));
                _slots.Add(_grid.Put(slot));
            }
            for (int i = 0; i < _slots.Count; i++)
            {
                UiKit.Show(_slots[i], i < count);
                if (i >= count) continue;
                (EntityId from, int index) = _behind[i];
                Inventory source = unknown ? null : Gc.Session.World.FindInventory(from);
                _slots[i].Set(source == null ? ItemStack.Empty : source.GetSlot(index), items);
                _hands.Mark(_slots[i], from, index);
            }
            Fill(_bag, Gc.Session.Player.Inventory, items);
            _hands.Mark(_bag, Gc.Session.Player.Inventory.Id);
            _hands.Refresh();
        }

        private string StateOf(NearbyPlace place)
        {
            int stacks = 0;
            float weight = 0f;
            if (place.IsGround)
            {
                foreach (EntityId drop in place.Drops) Weigh(Gc.Session.World.FindInventory(drop), ref stacks, ref weight);
            }
            else
            {
                if (!place.Inventory.IsValid || Gc.Session.Unsearched(place.Inventory)) return "Not searched";
                Weigh(Gc.Session.World.FindInventory(place.Inventory), ref stacks, ref weight);
            }
            return stacks == 0 ? "Empty" : $"{stacks} {(stacks == 1 ? "thing" : "things")} · {weight:0.0} kg";
        }

        private static void Weigh(Inventory inv, ref int stacks, ref float weight)
        {
            if (inv == null) return;
            weight += inv.TotalWeight;
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty) stacks++;
        }
    }
}
