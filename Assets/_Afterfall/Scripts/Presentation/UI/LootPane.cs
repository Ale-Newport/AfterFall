using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// What every window over a container shares: clicks that move stacks, at once or through the survivor's hands
    /// (<see cref="Services.GameSession.Looting"/>), a bar for the stack in hand and a shade over those that wait.
    /// </summary>
    internal sealed class LootPane
    {
        /// <summary>Seconds between two reaches of the hand: small things are gathered up together.</summary>
        private const float ReachEvery = 0.9f;

        private readonly GameController _gc;
        private readonly Action _reach;
        private readonly Bar _bar;
        private readonly Label _weight;
        private readonly IDisposable _moved;
        private readonly Dictionary<ItemSlot, VisualElement> _shades = new Dictionary<ItemSlot, VisualElement>();
        private VisualElement _inHand;
        private float _nextReach;
        private string _label = "", _labelFor;
        private int _labelLeft = -1;

        /// <summary>What a click does in all of these windows.</summary>
        public const string Hint = "Click a stack to move it to the other side; shift-click moves half of it.";

        /// <summary>The same where things can only be taken from.</summary>
        public const string TakeHint = "Click a stack to take it; shift-click takes half of it.";

        /// <param name="weight">Says what the survivor carries.</param>
        /// <param name="reach">Runs when a hand goes into the container for something.</param>
        public LootPane(GameController gc, VisualElement parent, Label weight, Action reach)
        {
            _gc = gc;
            _reach = reach;
            _bar = parent.Put(new Bar(new Color(0.78f, 0.62f, 0.3f)));
            _bar.AddToClassList("loot-bar");
            _bar.style.visibility = Visibility.Hidden;
            _weight = weight;
            _bar.schedule.Execute(Draw).Every(40);
            _moved = gc.Session.Events.Subscribe<ItemTransferred>(e =>
            {
                TransferQueue hands = _gc.Session.Looting;
                if (hands.Moves.Count > 0 && hands.Moves[0].To == Bag.Id) Reach();
            });
        }

        private Inventory Bag => _gc.Session.Player.Inventory;

        /// <summary>The window is gone: what was not moved yet stays where it is.</summary>
        public void Close()
        {
            _moved.Dispose();
            _gc.Session.StopLooting();
        }

        /// <summary>Moves a stack, or half of it, to another container; clicking one that waits takes it off the queue.</summary>
        public OpResult Move(EntityId from, int slot, EntityId to, bool half)
        {
            if (_gc.Session.Unsearched(from)) return OpResult.Fail("unsearched", "Look through it first.");
            Inventory source = _gc.Session.World.FindInventory(from);
            ItemStack st = source == null || slot >= source.SlotCount ? ItemStack.Empty : source.GetSlot(slot);
            if (st.IsEmpty) return OpResult.Success();
            bool idle = !_gc.Session.Looting.Busy;
            OpResult r = _gc.Session.Loot(from, slot, to, half ? Mathf.Max(1, st.Quantity / 2) : st.Quantity);
            if (r.Ok && idle && to == Bag.Id) Reach();
            return r;
        }

        /// <summary>Everything in a container, into the backpack.</summary>
        public OpResult TakeAll(EntityId from)
        {
            bool idle = !_gc.Session.Looting.Busy;
            OpResult r = _gc.Session.LootAll(from);
            if (r.Ok && idle) Reach();
            return r;
        }

        private void Reach()
        {
            if (Time.time < _nextReach) return;
            _nextReach = Time.time + ReachEvery;
            _reach?.Invoke();
            _gc.Audio?.PlayAt("impact_soft", _gc.Player.transform.position + Vector3.up, 0.35f, 0.2f);
        }

        /// <summary>Shades a slot whose stack is waiting to be moved.</summary>
        public void Mark(ItemSlot slot, EntityId inventory, int index)
        {
            int place = _gc.Session.Looting.Busy ? _gc.Session.Looting.IndexOf(inventory, index) : -1;
            _shades.TryGetValue(slot, out VisualElement shade);
            if (place < 0)
            {
                if (shade != null) UiKit.Show(shade, false);
                return;
            }
            if (shade == null)
            {
                shade = slot.Put(UiKit.Div("slot-work"));
                shade.pickingMode = PickingMode.Ignore;
                _shades[slot] = shade;
            }
            UiKit.Show(shade, true);
            if (place == 0) _inHand = shade;
            shade.style.height = Length.Percent(100f);
        }

        public void Mark(ItemSlot[] slots, EntityId inventory)
        {
            for (int i = 0; i < slots.Length; i++) Mark(slots[i], inventory, i);
        }

        public void Refresh() => Weigh(_gc, _weight);

        /// <summary>What the survivor carries and may carry, in the colour of a warning once it slows them down.</summary>
        public static void Weigh(GameController gc, Label label)
        {
            float carried = gc.Session.CarriedWeight;
            bool heavy = carried > gc.Session.CarryComfort;
            label.text = $"{carried:0.0} of {gc.Session.CarryMax:0} kg, slow from {gc.Session.CarryComfort:0} kg";
            UiKit.SetTone(label, heavy ? "warn" : null);
        }

        /// <summary>"5 of 20 slots · 12.3 kg", or that there is nothing in it.</summary>
        public static string Filled(Inventory inv) => Stacks(inv) == 0 ? "Empty" : $"{SlotsUsed(inv)} · {inv.TotalWeight:0.0} kg";

        /// <summary>The same without the weight, where that is said beside it.</summary>
        public static string SlotsUsed(Inventory inv) => $"{Stacks(inv)} of {inv.SlotCount} slots";

        private static int Stacks(Inventory inv)
        {
            int stacks = 0;
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty) stacks++;
            return stacks;
        }

        private void Draw()
        {
            TransferQueue hands = _gc.Session.Looting;
            _bar.style.visibility = hands.Busy ? Visibility.Visible : Visibility.Hidden;
            if (!hands.Busy)
            {
                _labelFor = null;
                return;
            }
            if (hands.Searching.IsValid) _bar.Set(hands.Progress01, "Looking through it…");
            else
            {
                QueuedMove m = hands.Moves[0];
                if (_labelFor != m.ItemId || _labelLeft != hands.Moves.Count)
                {
                    _labelFor = m.ItemId;
                    _labelLeft = hands.Moves.Count;
                    _label = (m.To == Bag.Id ? "Taking " : "Putting away ") + _gc.Session.Content.Items.NameOf(m.ItemId)
                        + (m.Quantity > 1 ? " ×" + m.Quantity : "") + (_labelLeft > 1 ? $" · {_labelLeft - 1} more" : "");
                }
                _bar.Set(hands.Progress01, _label);
                if (_inHand != null) _inHand.style.height = Length.Percent(100f - 100f * hands.Progress01);
            }
        }
    }
}
