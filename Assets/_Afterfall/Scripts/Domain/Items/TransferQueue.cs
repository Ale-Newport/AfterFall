using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>How long it takes to go through a container and to move things out of it and into it.</summary>
    public static class LootRules
    {
        /// <summary>Seconds a stack takes, and how much its weight adds.</summary>
        public const float SecondsPerStack = 0.25f, SecondsPerKg = 0.12f;

        /// <summary>Seconds the first look through a container takes: least, for each slot, most.</summary>
        public const float SearchLeast = 1f, SearchPerSlot = 0.1f, SearchMost = 2.5f;

        /// <summary>From this weight a single item needs both arms and takes twice as long.</summary>
        public const float BulkyKg = 5f;

        /// <summary>How far rummaging is heard, and how far one can shift before having to start over.</summary>
        public const float Noise = 2.5f, Reach = 1f;

        /// <summary>Seconds to move <paramref name="quantity"/> of a stack.</summary>
        public static float SecondsFor(ItemCatalog catalog, ItemStack stack, int quantity)
        {
            if (stack.IsEmpty || quantity <= 0) return 0f;
            float all = Inventory.StackWeight(catalog, stack), one = all / Math.Max(1, stack.Quantity);
            float seconds = SecondsPerStack + SecondsPerKg * one * Math.Min(quantity, stack.Quantity);
            return one >= BulkyKg ? seconds * 2f : seconds;
        }

        /// <summary>Seconds the first look through a container of so many slots takes.</summary>
        public static float SearchSeconds(int slots) => Math.Min(SearchMost, SearchLeast + SearchPerSlot * Math.Max(0, slots - 3));
    }

    /// <summary>A stack on its way from one container to another.</summary>
    public sealed class QueuedMove
    {
        public EntityId From { get; set; }
        public EntityId To { get; set; }
        public int Slot { get; set; }
        public string ItemId { get; set; } = "";
        public int Quantity { get; set; }
        public float Seconds { get; set; }
    }

    /// <summary>
    /// What the survivor's hands are doing at a container: first looking through it, then moving stacks one after the other.
    /// Nothing is held in between: a stack leaves its place when its time is up, so stopping loses nothing. Not saved; a loaded
    /// game starts with empty hands.
    /// </summary>
    public sealed class TransferQueue
    {
        private readonly List<QueuedMove> _moves = new List<QueuedMove>();

        /// <summary>The container being looked through (none when it has been).</summary>
        public EntityId Searching { get; private set; }

        /// <summary>Seconds the work at the head takes, and has had.</summary>
        public float Needed => Searching.IsValid ? _searchSeconds : _moves.Count > 0 ? _moves[0].Seconds : 0f;

        public float Done { get; private set; }
        public float Progress01 => Needed <= 0f ? 0f : Math.Min(1f, Done / Needed);
        public IReadOnlyList<QueuedMove> Moves => _moves;
        public bool Busy => Searching.IsValid || _moves.Count > 0;

        private float _searchSeconds;

        /// <summary>Starts looking through a container, before anything that is waiting.</summary>
        public void Search(EntityId inventory, float seconds)
        {
            Searching = inventory;
            _searchSeconds = seconds;
            Done = 0f;
        }

        public void Add(QueuedMove move) => _moves.Add(move);

        /// <summary>The place in the queue of a stack that is waiting, or -1.</summary>
        public int IndexOf(EntityId from, int slot)
        {
            for (int i = 0; i < _moves.Count; i++)
                if (_moves[i].From == from && _moves[i].Slot == slot) return i;
            return -1;
        }

        public void RemoveAt(int index)
        {
            _moves.RemoveAt(index);
            if (index == 0 && !Searching.IsValid) Done = 0f;
        }

        public void Clear()
        {
            _moves.Clear();
            Searching = EntityId.None;
            Done = 0f;
        }

        /// <summary>
        /// Works for up to <paramref name="dt"/> seconds. True when the piece of work at the head is finished: then either
        /// <paramref name="searched"/> is the container looked through, or <paramref name="move"/> the stack to move now. What is
        /// left of the time stays in <paramref name="dt"/>; call again until it is used up.
        /// </summary>
        public bool Work(ref float dt, out EntityId searched, out QueuedMove move)
        {
            searched = EntityId.None;
            move = null;
            if (!Busy || dt <= 0f) return false;
            float used = Math.Min(dt, Math.Max(0f, Needed - Done));
            Done += used;
            dt -= used;
            if (Done < Needed - 1e-5f) return false;
            Done = 0f;
            if (Searching.IsValid)
            {
                searched = Searching;
                Searching = EntityId.None;
            }
            else
            {
                move = _moves[0];
                _moves.RemoveAt(0);
            }
            return true;
        }
    }
}
