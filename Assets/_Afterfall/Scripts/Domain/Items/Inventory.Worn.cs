using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// What the worn bags hold is at hand too. Their stacks follow the own slots by number (the first of them is slot
    /// <see cref="SlotCount"/>), so a tool, a can or a dressing in the bag is used where it lies. Amounts
    /// (<see cref="Available"/>, <see cref="TryTake"/>, <see cref="TryConsume"/>) come out of the own slots first, then out of
    /// the bags. Only the bag itself is changed, never a copy, so nothing is counted or taken twice, and with the bag taken
    /// off its things are out of reach at once. A stack that is used up leaves no gap: those after it move up.
    /// </summary>
    public sealed partial class Inventory
    {
        /// <summary>What the carrier of this inventory wears (null for crates and everybody who wears no bag).</summary>
        public Inventory Worn { get; set; }

        /// <summary>The own slots and one more for every stack in the worn bags.</summary>
        public int SlotsAtHand
        {
            get
            {
                int n = _slots.Length;
                for (int i = 0; Worn != null && i < Worn._slots.Length; i++) n += Inside(i).Count;
                return n;
            }
        }

        /// <summary>Units of an item in the worn bags alone.</summary>
        public int CountWorn(string itemId)
        {
            int n = 0;
            for (int i = 0; Worn != null && i < Worn._slots.Length; i++)
            {
                IReadOnlyList<ItemStack> inside = Inside(i);
                for (int k = 0; k < inside.Count; k++)
                    if (!inside[k].IsEmpty && inside[k].ItemId == itemId) n += inside[k].Quantity;
            }
            return n;
        }

        /// <summary>The stacks <see cref="TryTake"/> would take now, without taking them; empty when there are not enough.</summary>
        public List<ItemStack> WouldTake(string itemId, int quantity)
        {
            var stacks = new List<ItemStack>();
            if (quantity > 0 && Available(itemId) >= quantity) TakeAtHand(itemId, quantity, stacks, true);
            return stacks;
        }

        /// <summary>
        /// Gives back what was taken a moment ago and could not be used: into the own slots, or into the bag it may have come
        /// out of when these are full. False (and nothing changed) only when neither has room.
        /// </summary>
        public bool PutBack(ItemStack stack)
        {
            if (stack.IsEmpty || TryAddStack(stack)) return true;
            for (int i = 0; Worn != null && i < Worn._slots.Length; i++)
            {
                if (!_catalog.TryGet(Worn._slots[i].ItemId ?? "", out ItemDefinition d) || d.Container == null) continue;
                float before = WornBags.Load(Worn, _catalog);
                if (!BagRules.Return(Worn, i, stack, _catalog)) continue;
                FollowLoad(before);
                NotifyChanged();
                return true;
            }
            return false;
        }

        /// <summary>Gives back several things at once, as <see cref="PutBack"/> does: all of them, or none and false.</summary>
        public bool PutBackAll(IEnumerable<ItemAmount> items)
        {
            if (TryAddAll(items)) return true;
            if (Worn == null) return false;
            var own = (ItemStack[])_slots.Clone();
            var worn = (ItemStack[])Worn._slots.Clone();
            float limit = MaxWeight;
            bool room = true;
            foreach (KeyValuePair<string, int> kv in ItemAmount.Aggregate(items)) room = room && PutBack(new ItemStack(kv.Key, kv.Value));
            // Something else may have been picked up since: the bag is no way round what can be carried.
            if (room && (limit <= 0f || TotalWeight <= MaxWeight + 0.001f)) return true;
            Array.Copy(own, _slots, own.Length);
            Array.Copy(worn, Worn._slots, worn.Length);
            MaxWeight = limit;
            Worn.NotifyChanged();
            NotifyChanged();
            return false;
        }

        private int Free(string itemId) => Count(itemId) - ReservedOutgoing(itemId);

        private IReadOnlyList<ItemStack> Inside(int wornSlot) => BagRules.Contents(Worn._slots[wornSlot]);

        /// <summary>The bag and the place in it that a slot number past the own slots stands for.</summary>
        private bool Find(int index, out int wornSlot, out int at)
        {
            at = index - _slots.Length;
            for (wornSlot = 0; Worn != null && at >= 0 && wornSlot < Worn._slots.Length; wornSlot++)
            {
                int n = Inside(wornSlot).Count;
                if (at < n) return true;
                at -= n;
            }
            return false;
        }

        private ItemStack Slot(int index)
        {
            if (index < _slots.Length || Worn == null) return _slots[index];
            return Find(index, out int bag, out int at) ? Inside(bag)[at] : ItemStack.Empty;
        }

        private void SetSlot(int index, ItemStack stack)
        {
            if (index < _slots.Length || Worn == null) _slots[index] = stack;
            else if (Find(index, out int bag, out int at)) SetInside(bag, at, stack);
        }

        private void SetInside(int wornSlot, int at, ItemStack stack)
        {
            var list = new List<ItemStack>(Inside(wornSlot));
            if (stack.IsEmpty) list.RemoveAt(at);
            else list[at] = stack;
            float before = WornBags.Load(Worn, _catalog);
            ItemStack bag = Worn._slots[wornSlot];
            Worn.SetSlotRaw(wornSlot, bag.WithState(bag.State.WithContents(list)));
            FollowLoad(before);
        }

        /// <summary>What the back no longer carries the hands can take, and the other way round: the two together have one limit.</summary>
        private void FollowLoad(float before)
        {
            if (MaxWeight > 0f) MaxWeight = Math.Max(1f, MaxWeight + before - WornBags.Load(Worn, _catalog));
        }

        /// <summary>Takes from the own slots first, never what is reserved there, then from the worn bags. With <paramref name="look"/> it only lists them.</summary>
        private void TakeAtHand(string itemId, int quantity, List<ItemStack> taken, bool look = false)
        {
            int own = Math.Min(quantity, Free(itemId));
            TakeUnchecked(itemId, own, taken, look);
            int remaining = quantity - own;
            for (int i = 0; Worn != null && i < Worn._slots.Length && remaining > 0; i++)
                for (int k = Inside(i).Count - 1; k >= 0 && remaining > 0; k--)
                {
                    ItemStack s = Inside(i)[k];
                    if (s.IsEmpty || s.ItemId != itemId) continue;
                    int take = Math.Min(s.Quantity, remaining);
                    taken?.Add(s.WithQuantity(take));
                    if (!look) SetInside(i, k, s.WithQuantity(s.Quantity - take));
                    remaining -= take;
                }
        }
    }
}
