using System;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Progress;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // Going through containers takes time (GameSettings.TimedLooting). Transfer and TakeAll stay immediate: this queue stands
    // above them and calls Transfer when a stack's time is up.
    public sealed partial class GameSession
    {
        /// <summary>What the survivor's hands are doing at a container.</summary>
        public TransferQueue Looting { get; } = new TransferQueue();

        // The container in hand and the closest the survivor has been to it since starting on it.
        private EntityId _lootingAt;
        private float _lootingNear;

        /// <summary>Whether going through containers takes time in this game.</summary>
        public bool LootingTakesTime => World.Settings.TimedLooting && !World.Settings.IsCreative();

        /// <summary>Whether nobody has looked into a container the world made.</summary>
        public bool Unsearched(EntityId inventoryId)
        {
            EntityId owner = World.OwnerOf(inventoryId);
            if (World.Structures.TryGetValue(owner, out Structure s)) return !s.PlayerBuilt && !s.Searched && s.Storage != null && s.Storage.Id == inventoryId;
            if (World.Corpses.TryGetValue(owner, out Domain.Corpses.CorpseState body)) return !body.Searched;
            return World.FittedStores.TryGetValue(owner, out FittedStore f) && f.Unsearched;
        }

        /// <summary>
        /// Opens a container within reach. The first look through one takes a moment: until <see cref="Unsearched"/> is false
        /// what is in it is not known.
        /// </summary>
        public OpResult OpenStore(EntityId inventoryId)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!CanAccess(inventoryId, out string reason)) return OpResult.Fail("no_access", reason);
            StopLooting();
            if (!LootingTakesTime || !Unsearched(inventoryId))
            {
                MarkSearched(inventoryId);
                return OpResult.Success();
            }
            Looting.Search(inventoryId, LootRules.SearchSeconds(World.FindInventory(inventoryId).SlotCount) / LootPace);
            return OpResult.Success();
        }

        private float LootPace => Math.Max(0.25f, Modifier(Mod.LootSpeed));

        /// <summary>
        /// Moves a stack, or part of it, between two containers within reach: at once, or as the next thing in the queue when
        /// looting takes time. Asking again for a stack that is waiting takes it off the queue.
        /// </summary>
        public OpResult Loot(EntityId from, int slot, EntityId to, int quantity)
        {
            if (!LootingTakesTime) return Transfer(from, slot, to, quantity);
            int waiting = Looting.IndexOf(from, slot);
            if (waiting >= 0)
            {
                Looting.RemoveAt(waiting);
                return OpResult.Success();
            }
            OpResult r = CanLoot(from, to);
            return r.Ok ? Queue(World.FindInventory(from), slot, to, quantity) : r;
        }

        /// <summary>Takes everything out of a container, one stack after the other when looting takes time.</summary>
        public OpResult LootAll(EntityId from)
        {
            if (!LootingTakesTime) return TakeAll(from);
            EntityId to = Player.Inventory.Id;
            OpResult r = CanLoot(from, to);
            if (!r.Ok) return r;
            Inventory source = World.FindInventory(from);
            int queued = 0;
            for (int i = 0; i < source.SlotCount; i++)
                if (Looting.IndexOf(from, i) < 0 && Queue(source, i, to, int.MaxValue).Ok) queued++;
            return queued > 0 || Looting.Busy ? OpResult.Success() : OpResult.Fail("empty", "Nothing to take.");
        }

        private OpResult CanLoot(EntityId from, EntityId to)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!CanAccess(from, out string reason) || !CanAccess(to, out reason)) return OpResult.Fail("no_access", reason);
            if (Unsearched(from)) return OpResult.Fail("unsearched", "Look through it first.");
            return IsMachineOutput(to) ? OpResult.Fail("output_only", "Output slots only hold finished products.") : OpResult.Success();
        }

        private OpResult Queue(Inventory source, int slot, EntityId to, int quantity)
        {
            ItemStack st = source.GetSlot(slot);
            if (st.IsEmpty) return OpResult.Fail("empty", "Nothing there.");
            Looting.Add(new QueuedMove
            {
                From = source.Id, To = to, Slot = slot, ItemId = st.ItemId, Quantity = Math.Min(quantity, st.Quantity),
                Seconds = LootRules.SecondsFor(Content.Items, st, quantity) / LootPace
            });
            return OpResult.Success();
        }

        /// <summary>Takes the hands out of the container: what has been moved stays moved, the rest stays where it is.</summary>
        public void StopLooting()
        {
            Looting.Clear();
            _lootingAt = EntityId.None;
        }

        private void StopLooting(string why)
        {
            if (!Looting.Busy) return;
            StopLooting();
            Events.Publish(new Notification(why, Severity.Warning));
        }

        private void TickLooting(double dt)
        {
            if (!Looting.Busy) return;
            // Stepping up to the container is part of it; stepping away from it is not.
            EntityId at = Looting.Searching.IsValid ? Looting.Searching : Looting.Moves[0].From == Player.Inventory.Id ? Looting.Moves[0].To : Looting.Moves[0].From;
            float distance = Vec3.Distance(Player.Position, PlaceOf(at));
            if (at != _lootingAt)
            {
                _lootingAt = at;
                _lootingNear = distance;
            }
            _lootingNear = Math.Min(_lootingNear, distance);
            if (distance > _lootingNear + LootRules.Reach)
            {
                StopLooting("You step away and leave the rest.");
                return;
            }
            float left = (float)dt;
            while (Looting.Work(ref left, out EntityId searched, out QueuedMove move))
            {
                EmitNoise(Player.Position, LootRules.Noise, "rummaging");
                if (searched.IsValid)
                {
                    if (!CanAccess(searched, out string reason))
                    {
                        StopLooting(reason);
                        return;
                    }
                    MarkSearched(searched);
                    Practise(SkillIds.Foraging, 1f);
                    continue;
                }
                Inventory from = World.FindInventory(move.From);
                int slot = from == null ? -1 : SlotOf(from, move);
                if (slot < 0) continue; // someone else took it
                OpResult r = Transfer(move.From, slot, move.To, move.Quantity);
                if (r.Ok) continue;
                StopLooting(r.Message);
                return;
            }
        }

        private Vec3 PlaceOf(EntityId inventory)
        {
            EntityId owner = World.OwnerOf(inventory);
            if (World.Structures.TryGetValue(owner, out Structure s)) return s.Position;
            if (World.FittedStores.TryGetValue(owner, out FittedStore f)) return f.Position;
            if (World.Drops.TryGetValue(owner, out WorldDrop d)) return d.Position;
            if (World.Corpses.TryGetValue(owner, out Domain.Corpses.CorpseState body)) return Domain.Corpses.CorpseRules.Middle(body);
            return World.Vehicles.TryGetValue(owner, out Domain.Vehicles.VehicleState v) ? v.Position : Player.Position;
        }

        /// <summary>Where the stack of a move is now: its slot, or another with the same thing when the container was rearranged.</summary>
        private static int SlotOf(Inventory from, QueuedMove move)
        {
            if (move.Slot < from.SlotCount && from.GetSlot(move.Slot).ItemId == move.ItemId) return move.Slot;
            for (int i = 0; i < from.SlotCount; i++)
                if (from.GetSlot(i).ItemId == move.ItemId) return i;
            return -1;
        }

        /// <summary>Whether furniture that is part of a building is within reach on this floor.</summary>
        public bool ReachesFitting(Vec3 position) => InFittingRange(position);
    }
}
