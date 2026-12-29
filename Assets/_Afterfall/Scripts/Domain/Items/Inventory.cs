using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    public enum ReservationKind
    {
        /// <summary>Items set aside for removal (e.g. a hauler is coming to pick them up).</summary>
        Outgoing,

        /// <summary>Capacity set aside for items that are on their way.</summary>
        Incoming
    }

    /// <summary>Handle to a reservation held by an inventory. Tokens are single-use.</summary>
    [Serializable]
    public readonly struct ReservationToken : IEquatable<ReservationToken>
    {
        public readonly EntityId InventoryId;
        public readonly long Id;

        public ReservationToken(EntityId inventoryId, long id)
        {
            InventoryId = inventoryId;
            Id = id;
        }

        public bool IsValid => Id > 0;
        public bool Equals(ReservationToken other) => InventoryId == other.InventoryId && Id == other.Id;
        public override bool Equals(object obj) => obj is ReservationToken t && Equals(t);
        public override int GetHashCode() => InventoryId.GetHashCode() * 31 + Id.GetHashCode();
        public override string ToString() => $"res{InventoryId}:{Id}";
    }

    /// <summary>Persistable view of an active reservation.</summary>
    public sealed class ReservationRecord
    {
        public long Id { get; set; }
        public ReservationKind Kind { get; set; }
        public string ItemId { get; set; }
        public int Quantity { get; set; }
    }

    /// <summary>
    /// Slot-based container with weight limits, item filters and a reservation system.
    /// This is the single source of truth for item quantities: UI, world objects and NPC
    /// jobs all read and mutate items exclusively through these operations, and every
    /// mutating operation is atomic (it either fully succeeds or changes nothing).
    /// </summary>
    public sealed partial class Inventory
    {
        private readonly ItemCatalog _catalog;
        private readonly ItemStack[] _slots;
        private readonly Dictionary<long, ReservationRecord> _reservations = new Dictionary<long, ReservationRecord>();
        private long _nextReservationId = 1;

        public Inventory(EntityId id, ItemCatalog catalog, int slotCount, float maxWeight = 0f, InventoryFilter filter = null, string label = "")
        {
            if (catalog == null) throw new ArgumentNullException(nameof(catalog));
            if (slotCount <= 0) throw new ArgumentOutOfRangeException(nameof(slotCount));
            Id = id;
            _catalog = catalog;
            _slots = new ItemStack[slotCount];
            MaxWeight = maxWeight;
            Filter = filter;
            Label = label;
        }

        public EntityId Id { get; }
        public string Label { get; set; }
        public int SlotCount => _slots.Length;

        /// <summary>Hard weight cap in kg; 0 means unlimited.</summary>
        public float MaxWeight { get; set; }

        public InventoryFilter Filter { get; set; }

        /// <summary>Incremented on every change; cheap for UI to poll.</summary>
        public int Version { get; private set; }

        public event Action<Inventory> Changed;

        public ItemCatalog Catalog => _catalog;
        public IEnumerable<ReservationRecord> Reservations => _reservations.Values;
        public long NextReservationId => _nextReservationId;

        // ------------------------------------------------------------------ queries

        /// <summary>The stack in a slot; numbers past the own slots are the stacks in the worn bags (<see cref="SlotsAtHand"/>).</summary>
        public ItemStack GetSlot(int index) => Slot(index);

        public bool IsEmpty
        {
            get
            {
                foreach (ItemStack s in _slots)
                    if (!s.IsEmpty) return false;
                return true;
            }
        }

        /// <summary>Units lying in the own slots, reserved ones and all (not what the worn bags hold).</summary>
        public int Count(string itemId)
        {
            int total = 0;
            foreach (ItemStack s in _slots)
                if (!s.IsEmpty && s.ItemId == itemId) total += s.Quantity;
            return total;
        }

        public int ReservedOutgoing(string itemId) => SumReservations(ReservationKind.Outgoing, itemId);
        public int ReservedIncoming(string itemId) => SumReservations(ReservationKind.Incoming, itemId);

        /// <summary>Quantity that may be removed right now: the total minus outgoing reservations, and what the worn bags hold.</summary>
        public int Available(string itemId) => Free(itemId) + CountWorn(itemId);

        public float TotalWeight
        {
            get
            {
                float w = 0f;
                foreach (ItemStack s in _slots)
                    if (!s.IsEmpty) w += StackWeight(_catalog, s);
                return w;
            }
        }

        /// <summary>
        /// Weight of a stack as carried: the items, plus what a bag holds less the share its frame takes off
        /// (<see cref="ContainerStats.WeightReduction"/>), plus the fluid in a vessel (1 kg per litre).
        /// </summary>
        public static float StackWeight(ItemCatalog catalog, ItemStack s)
        {
            if (s.IsEmpty || !catalog.TryGet(s.ItemId, out ItemDefinition d)) return 0f;
            float w = d.Weight * s.Quantity;
            if (s.State == null) return w;
            if (s.State.HasFluid) w += s.State.FluidMl / 1000f * s.Quantity;
            if (s.State.HasContents)
            {
                float inside = 0f;
                foreach (ItemStack c in s.State.Contents)
                    if (!c.IsEmpty) inside += StackWeight(catalog, c);
                float keep = 1f - (d.Container != null ? Math.Max(0f, Math.Min(1f, d.Container.WeightReduction)) : 0f);
                w += inside * keep * s.Quantity;
            }
            return w;
        }

        public Dictionary<string, int> Totals()
        {
            var totals = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (ItemStack s in _slots)
            {
                if (s.IsEmpty) continue;
                totals.TryGetValue(s.ItemId, out int c);
                totals[s.ItemId] = c + s.Quantity;
            }
            return totals;
        }

        public int FirstEmptySlot()
        {
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i].IsEmpty) return i;
            return -1;
        }

        public bool Accepts(string itemId)
        {
            if (!_catalog.TryGet(itemId, out ItemDefinition def)) return false;
            return Filter == null || Filter.Accepts(def);
        }

        /// <summary>
        /// How many units of <paramref name="itemId"/> could be added now, honouring slot
        /// capacity, weight, filter and all incoming reservations held by others.
        /// </summary>
        public int SpaceFor(string itemId) => SpaceFor(itemId, null);

        /// <summary>
        /// How many units with instance state <paramref name="state"/> could be added now: partial stacks only
        /// count when their state would merge (<see cref="ItemState.StackKey"/>).
        /// </summary>
        public int SpaceFor(string itemId, ItemState state)
        {
            if (!_catalog.TryGet(itemId, out ItemDefinition def)) return 0;
            if (Filter != null && !Filter.Accepts(def)) return 0;
            state = ItemState.Normalize(state);

            // Simulate the slot layout after every pending incoming reservation lands.
            var ids = new string[_slots.Length];
            var qty = new int[_slots.Length];
            var keys = new string[_slots.Length];
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].IsEmpty) continue;
                ids[i] = _slots[i].ItemId;
                qty[i] = _slots[i].Quantity;
                keys[i] = SlotKey(_slots[i]);
            }
            float pendingWeight = 0f;
            foreach (ReservationRecord r in _reservations.Values)
            {
                if (r.Kind != ReservationKind.Incoming) continue;
                if (!_catalog.TryGet(r.ItemId, out ItemDefinition rd)) continue;
                pendingWeight += rd.Weight * r.Quantity;
                SimulatePlace(ids, qty, keys, rd, r.Quantity, ReservedKey);
            }

            int maxStack = Math.Max(1, def.HasDurability ? 1 : def.MaxStack);
            string key = ItemState.StackKey(state);
            long slotSpace = 0;
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] == null) slotSpace += maxStack;
                else if (ids[i] == def.Id && def.IsStackable && keys[i] == key) slotSpace += Math.Max(0, maxStack - qty[i]);
            }

            long space = slotSpace;
            float unit = StackWeight(_catalog, new ItemStack(itemId, 1, 0, null, state));
            if (MaxWeight > 0f && unit > 0f)
            {
                float freeWeight = MaxWeight - TotalWeight - pendingWeight;
                long byWeight = freeWeight <= 0 ? 0 : (long)Math.Floor(freeWeight / unit + 1e-4);
                space = Math.Min(space, byWeight);
            }
            return (int)Math.Min(int.MaxValue, Math.Max(0, space));
        }

        /// <summary>
        /// True if all <paramref name="stacks"/> would fit together, each keeping its state (and a tagged or
        /// stateful single item its own slot), honouring weight and the incoming reservations of others.
        /// </summary>
        public bool CanFitStacks(IEnumerable<ItemStack> stacks) => CanFitStacks(stacks, -1);

        private bool CanFitStacks(IEnumerable<ItemStack> stacks, long ignoreReservation)
        {
            var ids = new string[_slots.Length];
            var qty = new int[_slots.Length];
            var keys = new string[_slots.Length];
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].IsEmpty) continue;
                ids[i] = _slots[i].ItemId;
                qty[i] = _slots[i].Quantity;
                keys[i] = SlotKey(_slots[i]);
            }
            float weight = TotalWeight;
            foreach (ReservationRecord r in _reservations.Values)
            {
                if (r.Kind != ReservationKind.Incoming || r.Id == ignoreReservation) continue;
                if (!_catalog.TryGet(r.ItemId, out ItemDefinition rd)) continue;
                weight += rd.Weight * r.Quantity;
                if (SimulatePlace(ids, qty, keys, rd, r.Quantity, ReservedKey) > 0) return false;
            }
            foreach (ItemStack st in stacks)
            {
                if (st.IsEmpty) continue;
                if (!_catalog.TryGet(st.ItemId, out ItemDefinition d)) return false;
                if (Filter != null && !Filter.Accepts(d)) return false;
                weight += StackWeight(_catalog, st);
                string key = st.IsTagged ? UniqueKey : ItemState.StackKey(st.State);
                if (SimulatePlace(ids, qty, keys, d, st.Quantity, key) > 0) return false;
            }
            return MaxWeight <= 0f || weight <= MaxWeight + 1e-4f;
        }

        public bool CanAccept(string itemId, int quantity) => quantity > 0 && SpaceFor(itemId) >= quantity;

        /// <summary>True if every requirement is available (unreserved) in this inventory.</summary>
        public bool HasAll(IEnumerable<ItemAmount> requirements)
        {
            foreach (KeyValuePair<string, int> kv in ItemAmount.Aggregate(requirements))
                if (Available(kv.Key) < kv.Value) return false;
            return true;
        }

        /// <summary>Lists the shortfall for each requirement that is not satisfied.</summary>
        public List<ItemAmount> Missing(IEnumerable<ItemAmount> requirements)
        {
            var missing = new List<ItemAmount>();
            foreach (KeyValuePair<string, int> kv in ItemAmount.Aggregate(requirements))
            {
                int have = Available(kv.Key);
                if (have < kv.Value) missing.Add(new ItemAmount(kv.Key, kv.Value - have));
            }
            return missing;
        }

        // ------------------------------------------------------------------ add / remove

        /// <summary>Adds the full quantity or nothing.</summary>
        public bool TryAdd(string itemId, int quantity, int durability = -1, ItemState state = null)
        {
            if (quantity <= 0 || SpaceFor(itemId, state) < quantity) return false;
            PlaceUnchecked(itemId, quantity, durability, state);
            NotifyChanged();
            return true;
        }

        /// <summary>Adds as much as fits and returns the amount actually added.</summary>
        public int AddUpTo(string itemId, int quantity, int durability = -1, ItemState state = null)
        {
            if (quantity <= 0) return 0;
            int toAdd = Math.Min(quantity, SpaceFor(itemId, state));
            if (toAdd <= 0) return 0;
            PlaceUnchecked(itemId, toAdd, durability, state);
            NotifyChanged();
            return toAdd;
        }

        /// <summary>Adds an exact stack (preserving durability and tag) or nothing.</summary>
        public bool TryAddStack(ItemStack stack)
        {
            if (stack.IsEmpty) return true;
            if (stack.IsTagged)
            {
                // A tagged item (a key for one lock) keeps its own slot and its data.
                if (stack.Quantity != 1 || !CanAccept(stack.ItemId, 1)) return false;
                int slot = FirstEmptySlot();
                if (slot < 0) return false;
                _slots[slot] = stack;
                NotifyChanged();
                return true;
            }
            return TryAdd(stack.ItemId, stack.Quantity, stack.Durability > 0 ? stack.Durability : -1, stack.State);
        }

        /// <summary>True if a tagged item with exactly this tag (for example the key to one lock) is here.</summary>
        public bool HasTagged(string itemId, string tag)
        {
            if (string.IsNullOrEmpty(tag)) return false;
            foreach (ItemStack s in _slots)
                if (!s.IsEmpty && s.ItemId == itemId && string.Equals(s.Tag, tag, StringComparison.Ordinal)) return true;
            return false;
        }

        /// <summary>
        /// Adds several item types atomically (all or nothing) by reserving capacity for
        /// each before committing any of them.
        /// </summary>
        public bool TryAddAll(IEnumerable<ItemAmount> items)
        {
            var tokens = new List<KeyValuePair<ReservationToken, ItemAmount>>();
            foreach (KeyValuePair<string, int> kv in ItemAmount.Aggregate(items))
            {
                if (!TryReserveSpace(kv.Key, kv.Value, out ReservationToken token))
                {
                    foreach (KeyValuePair<ReservationToken, ItemAmount> t in tokens) ReleaseReservation(t.Key);
                    return false;
                }
                tokens.Add(new KeyValuePair<ReservationToken, ItemAmount>(token, new ItemAmount(kv.Key, kv.Value)));
            }
            foreach (KeyValuePair<ReservationToken, ItemAmount> t in tokens)
                CommitIncoming(t.Key, new[] { new ItemStack(t.Value.ItemId, t.Value.Quantity) });
            return true;
        }

        /// <summary>True if all of the given items would fit together.</summary>
        public bool CanAcceptAll(IEnumerable<ItemAmount> items)
        {
            var tokens = new List<ReservationToken>();
            bool ok = true;
            foreach (KeyValuePair<string, int> kv in ItemAmount.Aggregate(items))
            {
                if (!TryReserveSpace(kv.Key, kv.Value, out ReservationToken token))
                {
                    ok = false;
                    break;
                }
                tokens.Add(token);
            }
            foreach (ReservationToken t in tokens) ReleaseReservation(t);
            return ok;
        }

        /// <summary>Removes the full quantity of unreserved items or nothing.</summary>
        public bool TryRemove(string itemId, int quantity)
        {
            return TryTake(itemId, quantity, null);
        }

        /// <summary>
        /// Removes the full quantity of unreserved items (or nothing) and reports the exact
        /// stacks removed so durability can be preserved on transfer.
        /// </summary>
        public bool TryTake(string itemId, int quantity, List<ItemStack> taken)
        {
            if (quantity <= 0 || Available(itemId) < quantity) return false;
            TakeAtHand(itemId, quantity, taken);
            NotifyChanged();
            return true;
        }

        /// <summary>Removes all requirements atomically. Fails without side effects if any is short.</summary>
        public bool TryConsume(IEnumerable<ItemAmount> requirements)
        {
            Dictionary<string, int> totals = ItemAmount.Aggregate(requirements);
            foreach (KeyValuePair<string, int> kv in totals)
                if (Available(kv.Key) < kv.Value) return false;
            foreach (KeyValuePair<string, int> kv in totals)
                TakeAtHand(kv.Key, kv.Value, null);
            if (totals.Count > 0) NotifyChanged();
            return true;
        }

        /// <summary>
        /// Removes up to <paramref name="quantity"/> from a specific slot, never touching
        /// quantities reserved for others. Returns the removed stack (may be empty).
        /// </summary>
        public ItemStack TakeFromSlot(int index, int quantity)
        {
            if (index < 0 || index >= SlotsAtHand) return ItemStack.Empty;
            ItemStack s = Slot(index);
            if (s.IsEmpty || quantity <= 0) return ItemStack.Empty;
            int allowed = Math.Min(s.Quantity, index < _slots.Length ? Math.Min(quantity, Free(s.ItemId)) : quantity);
            if (allowed <= 0) return ItemStack.Empty;
            var taken = new ItemStack(s.ItemId, allowed, s.Durability, s.Tag, s.State);
            s.Quantity -= allowed;
            SetSlot(index, s.Quantity > 0 ? s : ItemStack.Empty);
            NotifyChanged();
            return taken;
        }

        /// <summary>Reduces durability of the item in a slot. Returns true if the item broke and was removed.</summary>
        public bool Wear(int index, int amount)
        {
            if (index < 0 || index >= SlotsAtHand || amount <= 0) return false;
            ItemStack s = Slot(index);
            if (s.IsEmpty || !_catalog.TryGet(s.ItemId, out ItemDefinition def) || !def.HasDurability) return false;
            s.Durability -= amount;
            bool broke = s.Durability <= 0;
            SetSlot(index, broke ? ItemStack.Empty : s);
            NotifyChanged();
            return broke;
        }

        /// <summary>Raises the durability of the item in a slot by <paramref name="amount"/>, never above its maximum.</summary>
        public void Mend(int index, int amount)
        {
            if (index < 0 || index >= SlotsAtHand || amount <= 0) return;
            ItemStack s = Slot(index);
            if (s.IsEmpty || !_catalog.TryGet(s.ItemId, out ItemDefinition def) || !def.HasDurability) return;
            s.Durability = Math.Min(def.MaxDurability, s.Durability + amount);
            SetSlot(index, s);
            NotifyChanged();
        }

        // ------------------------------------------------------------------ slot manipulation (UI)

        /// <summary>Moves a stack between slots of this inventory: merge if compatible, otherwise swap.</summary>
        public bool MoveSlot(int from, int to)
        {
            if (from == to || from < 0 || to < 0 || from >= _slots.Length || to >= _slots.Length) return false;
            ItemStack a = _slots[from];
            ItemStack b = _slots[to];
            if (a.IsEmpty) return false;
            if (!b.IsEmpty && b.ItemId == a.ItemId && !a.IsTagged && !b.IsTagged && SlotKey(a) == SlotKey(b) &&
                _catalog.TryGet(a.ItemId, out ItemDefinition def) && def.IsStackable)
            {
                int room = def.MaxStack - b.Quantity;
                if (room <= 0)
                {
                    _slots[from] = b;
                    _slots[to] = a;
                }
                else
                {
                    int moved = Math.Min(room, a.Quantity);
                    b.State = ItemState.Merge(b.State, b.Quantity, a.State, moved);
                    b.Quantity += moved;
                    a.Quantity -= moved;
                    _slots[to] = b;
                    _slots[from] = a.Quantity > 0 ? a : ItemStack.Empty;
                }
            }
            else
            {
                _slots[from] = b;
                _slots[to] = a;
            }
            NotifyChanged();
            return true;
        }

        /// <summary>Splits <paramref name="amount"/> off a stack into the first empty slot.</summary>
        public bool SplitSlot(int index, int amount)
        {
            if (index < 0 || index >= _slots.Length) return false;
            ItemStack s = _slots[index];
            if (s.IsEmpty || amount <= 0 || amount >= s.Quantity) return false;
            int empty = FirstEmptySlot();
            if (empty < 0) return false;
            s.Quantity -= amount;
            _slots[index] = s;
            _slots[empty] = new ItemStack(s.ItemId, amount, s.Durability, s.Tag, s.State);
            NotifyChanged();
            return true;
        }

        /// <summary>Merges partial stacks and moves items to the front. Totals are unchanged.</summary>
        public void Compact()
        {
            var singles = new List<ItemStack>();
            var stackables = new List<ItemStack>();
            // Durable, tagged and single stateful items keep their own slots (and their condition or data);
            // stackables merge where their state allows, keeping it.
            foreach (ItemStack s in _slots)
            {
                if (s.IsEmpty) continue;
                bool single = s.IsTagged || !_catalog.TryGet(s.ItemId, out ItemDefinition d) || !d.IsStackable;
                (single ? singles : stackables).Add(s);
            }
            for (int i = 0; i < _slots.Length; i++) _slots[i] = ItemStack.Empty;
            foreach (ItemStack s in singles) _slots[FirstEmptySlot()] = s;
            foreach (ItemStack s in stackables) PlaceUnchecked(s.ItemId, s.Quantity, -1, s.State);
            NotifyChanged();
        }

        // ------------------------------------------------------------------ reservations

        /// <summary>Reserves unreserved items of the own slots so nobody else can take them until committed or released.</summary>
        public bool TryReserveItems(string itemId, int quantity, out ReservationToken token)
        {
            token = default;
            if (quantity <= 0 || Free(itemId) < quantity) return false;
            token = AddReservation(ReservationKind.Outgoing, itemId, quantity);
            return true;
        }

        /// <summary>Reserves capacity for items that will arrive later.</summary>
        public bool TryReserveSpace(string itemId, int quantity, out ReservationToken token)
        {
            token = default;
            if (!CanAccept(itemId, quantity)) return false;
            token = AddReservation(ReservationKind.Incoming, itemId, quantity);
            return true;
        }

        public bool HasReservation(ReservationToken token) => token.InventoryId == Id && _reservations.ContainsKey(token.Id);

        public ReservationRecord GetReservation(ReservationToken token)
        {
            if (token.InventoryId != Id) return null;
            _reservations.TryGetValue(token.Id, out ReservationRecord r);
            return r;
        }

        /// <summary>Cancels a reservation without moving items. Returns false for unknown/used tokens.</summary>
        public bool ReleaseReservation(ReservationToken token)
        {
            if (token.InventoryId != Id || !_reservations.Remove(token.Id)) return false;
            NotifyChanged();
            return true;
        }

        /// <summary>Removes the reserved items and consumes the token. Fails if the token is unknown or already used.</summary>
        public bool CommitOutgoing(ReservationToken token, List<ItemStack> taken)
        {
            ReservationRecord r = GetReservation(token);
            if (r == null || r.Kind != ReservationKind.Outgoing) return false;
            if (Count(r.ItemId) < r.Quantity) return false; // should be impossible; defensive
            _reservations.Remove(token.Id);
            TakeUnchecked(r.ItemId, r.Quantity, taken);
            NotifyChanged();
            return true;
        }

        /// <summary>Delivers items into capacity reserved earlier and consumes the token.</summary>
        public bool CommitIncoming(ReservationToken token, IList<ItemStack> stacks)
        {
            ReservationRecord r = GetReservation(token);
            if (r == null || r.Kind != ReservationKind.Incoming) return false;
            int total = 0;
            foreach (ItemStack s in stacks)
            {
                if (s.IsEmpty) continue;
                if (s.ItemId != r.ItemId) return false;
                total += s.Quantity;
            }
            if (total != r.Quantity) return false;
            // The space was reserved by item id; stacks whose state cannot merge may still not fit.
            if (!CanFitStacks(stacks, r.Id)) return false;
            _reservations.Remove(token.Id);
            foreach (ItemStack s in stacks)
            {
                if (s.IsEmpty) continue;
                if (s.IsTagged) _slots[FirstEmptySlot()] = s;
                else PlaceUnchecked(s.ItemId, s.Quantity, s.Durability > 0 ? s.Durability : -1, s.State);
            }
            NotifyChanged();
            return true;
        }

        // ------------------------------------------------------------------ persistence support

        /// <summary>Overwrites a slot directly, in a worn bag too. For loading saved state, test setup and what changes where it lies (a can, a battery).</summary>
        public void SetSlotRaw(int index, ItemStack stack)
        {
            SetSlot(index, stack.IsEmpty ? ItemStack.Empty : stack);
            NotifyChanged();
        }

        /// <summary>Restores a reservation from a save file.</summary>
        public void RestoreReservation(ReservationRecord record)
        {
            _reservations[record.Id] = record;
            if (record.Id >= _nextReservationId) _nextReservationId = record.Id + 1;
        }

        /// <summary>
        /// Keeps reservation ids from a save unique even when a reservation is not restored, so a
        /// job still holding the dropped token can never match a newer reservation.
        /// </summary>
        public void SkipReservationId(long id)
        {
            if (id >= _nextReservationId) _nextReservationId = id + 1;
        }

        public void ClearAll()
        {
            for (int i = 0; i < _slots.Length; i++) _slots[i] = ItemStack.Empty;
            _reservations.Clear();
            NotifyChanged();
        }

        // ------------------------------------------------------------------ internals

        private ReservationToken AddReservation(ReservationKind kind, string itemId, int quantity)
        {
            long id = _nextReservationId++;
            _reservations[id] = new ReservationRecord { Id = id, Kind = kind, ItemId = itemId, Quantity = quantity };
            NotifyChanged();
            return new ReservationToken(Id, id);
        }

        private int SumReservations(ReservationKind kind, string itemId)
        {
            int total = 0;
            foreach (ReservationRecord r in _reservations.Values)
                if (r.Kind == kind && r.ItemId == itemId) total += r.Quantity;
            return total;
        }

        private void PlaceUnchecked(string itemId, int quantity, int durability, ItemState state = null)
        {
            ItemDefinition def = _catalog.Get(itemId);
            state = ItemState.Normalize(state);
            // Perishable food is dated when it first lands somewhere (picked, found, made).
            if (def.Food != null && def.Food.Perishable && (state == null || !state.HasCreated))
                state = (state ?? ItemState.Default).WithCreated(ItemClock.Now);
            int remaining = quantity;
            if (def.HasDurability || !def.IsStackable)
            {
                int dur = def.HasDurability ? (durability > 0 ? Math.Min(durability, def.MaxDurability) : def.MaxDurability) : 0;
                while (remaining > 0)
                {
                    int slot = FirstEmptySlot();
                    if (slot < 0) throw new InvalidOperationException($"Inventory {Id} overflow placing {itemId} (capacity was not checked).");
                    _slots[slot] = new ItemStack(itemId, 1, dur, null, state);
                    remaining--;
                }
                return;
            }

            int maxStack = Math.Max(1, def.MaxStack);
            string key = ItemState.StackKey(state);
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                ItemStack s = _slots[i];
                if (s.IsEmpty || s.ItemId != itemId || s.IsTagged || s.Quantity >= maxStack || SlotKey(s) != key) continue;
                int add = Math.Min(maxStack - s.Quantity, remaining);
                s.State = ItemState.Merge(s.State, s.Quantity, state, add);
                s.Quantity += add;
                _slots[i] = s;
                remaining -= add;
            }
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (!_slots[i].IsEmpty) continue;
                int add = Math.Min(maxStack, remaining);
                _slots[i] = new ItemStack(itemId, add, 0, null, state);
                remaining -= add;
            }
            if (remaining > 0) throw new InvalidOperationException($"Inventory {Id} overflow placing {itemId} (capacity was not checked).");
        }

        /// <summary>Key of a slot's state for merging; tagged items never merge.</summary>
        private static string SlotKey(ItemStack s) => s.IsTagged ? UniqueKey : ItemState.StackKey(s.State);

        /// <summary>Never equal to a real key: the stack keeps its own slot.</summary>
        private const string UniqueKey = "\u0001unique";

        /// <summary>Incoming reservations do not know the state of what will arrive: they are planned as plain items.</summary>
        private const string ReservedKey = "";

        private void TakeUnchecked(string itemId, int quantity, List<ItemStack> taken, bool look = false)
        {
            int remaining = quantity;
            for (int i = _slots.Length - 1; i >= 0 && remaining > 0; i--)
            {
                ItemStack s = _slots[i];
                if (s.IsEmpty || s.ItemId != itemId) continue;
                int take = Math.Min(s.Quantity, remaining);
                taken?.Add(new ItemStack(itemId, take, s.Durability, s.Tag, s.State));
                remaining -= take;
                if (look) continue;
                s.Quantity -= take;
                _slots[i] = s.Quantity > 0 ? s : ItemStack.Empty;
            }
        }

        /// <summary>Places items in a simulated layout; returns how many did not fit.</summary>
        private static int SimulatePlace(string[] ids, int[] qty, string[] keys, ItemDefinition def, int quantity, string key)
        {
            int remaining = quantity;
            int maxStack = def.HasDurability || !def.IsStackable ? 1 : Math.Max(1, def.MaxStack);
            if (def.IsStackable && key != UniqueKey)
            {
                for (int i = 0; i < ids.Length && remaining > 0; i++)
                {
                    if (ids[i] != def.Id || qty[i] >= maxStack || keys[i] != key) continue;
                    int add = Math.Min(maxStack - qty[i], remaining);
                    qty[i] += add;
                    remaining -= add;
                }
            }
            for (int i = 0; i < ids.Length && remaining > 0; i++)
            {
                if (ids[i] != null) continue;
                int add = Math.Min(maxStack, remaining);
                ids[i] = def.Id;
                qty[i] = add;
                keys[i] = key;
                remaining -= add;
            }
            return remaining;
        }

        private void NotifyChanged()
        {
            Version++;
            Changed?.Invoke(this);
        }

        public override string ToString() => $"Inventory{Id} '{Label}' ({SlotCount} slots)";
    }
}
