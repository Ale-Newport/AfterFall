using System;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    /// <summary>
    /// The bag on the survivor's back (<see cref="WornBags"/>). The backpack's own weight limit is what is left of
    /// <see cref="CarryMax"/> once the load in the worn bag is taken off, so both together never pass it.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>Kilograms felt of what the bag on the back holds.</summary>
        public float WornLoad => WornBags.Load(Player.Worn, Content.Items);

        /// <summary>The bag on the back, or an empty stack.</summary>
        public ItemStack WornBag
        {
            get
            {
                int at = WornBags.Index(Player.Worn, Content.Items);
                return at < 0 ? ItemStack.Empty : Player.Worn.GetSlot(at);
            }
        }

        private float BackpackLimit => Math.Max(1f, CarryMax - WornLoad);

        /// <summary>False when someone else has set the backpack's limit (tests, tools): then it stays as they set it.</summary>
        private bool LimitIsOurs => Math.Abs(Player.Inventory.MaxWeight - BackpackLimit) < 0.01f;

        /// <summary>Puts up to <paramref name="quantity"/> of a backpack stack into the bag on the back.</summary>
        public OpResult PutInWornBag(int itemSlot, int quantity = int.MaxValue)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            int at = WornBags.Index(Player.Worn, Content.Items);
            if (at < 0) return OpResult.Fail("no_bag", "You wear no bag.");
            bool ours = LimitIsOurs;
            OpResult r = BagRules.PutIn(Player.Worn, at, Player.Inventory, itemSlot, quantity, Content.Items);
            if (r.Ok && ours) Player.Inventory.MaxWeight = BackpackLimit;
            return r;
        }

        /// <summary>Takes up to <paramref name="quantity"/> of a stack out of the bag on the back.</summary>
        public OpResult TakeOutOfWornBag(int index, int quantity = int.MaxValue)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            int at = WornBags.Index(Player.Worn, Content.Items);
            if (at < 0) return OpResult.Fail("no_bag", "You wear no bag.");
            Inventory pack = Player.Inventory;
            ItemStack bag = Player.Worn.GetSlot(at);
            var inside = BagRules.Contents(bag);
            if (index < 0 || index >= inside.Count) return OpResult.Fail("empty", "Nothing there.");
            bool ours = LimitIsOurs;
            float limit = pack.MaxWeight;
            // What comes out was on the survivor's back already: only the share the bag took off is new.
            ItemStack coming = inside[index];
            if (limit > 0f)
                pack.MaxWeight = limit + Inventory.StackWeight(Content.Items, coming.WithQuantity(Math.Min(quantity, coming.Quantity))) * WornBags.Felt(Content.Items, bag);
            OpResult r = BagRules.TakeOut(Player.Worn, at, index, quantity, pack, Content.Items);
            pack.MaxWeight = r.Ok && ours ? BackpackLimit : limit;
            return r;
        }

        /// <summary>Takes everything that fits out of the bag on the back.</summary>
        public OpResult EmptyWornBag()
        {
            string name = Content.Items.NameOf(WornBag.ItemId);
            int moved = 0;
            while (BagRules.Contents(WornBag).Count > 0)
            {
                OpResult r = TakeOutOfWornBag(0);
                if (!r.Ok) return moved > 0 ? OpResult.Success("Took out what fits; the rest stays in the bag.") : r;
                moved++;
            }
            return OpResult.Success(moved > 0 ? $"Emptied the {name}." : "It is already empty.");
        }

        /// <summary>
        /// Puts on or takes off a bag. What either holds is on the survivor already, so the weight limit does not stand in the
        /// way; it follows the bag afterwards. Taking off a bag never drops anything: with too much left you only walk slowly.
        /// </summary>
        private OpResult ChangeBag(Func<OpResult> change)
        {
            Inventory pack = Player.Inventory;
            bool ours = LimitIsOurs;
            float limit = pack.MaxWeight, most = CarryMax;
            pack.MaxWeight = 0f;
            OpResult r = change();
            pack.MaxWeight = r.Ok && ours ? BackpackLimit : limit;
            if (!r.Ok) return r;
            float more = CarryMax - most;
            string tail = more > 0.05f ? $" You can carry {more:0.#} kg more." : CarriedWeight > CarryMax + 0.05f ? " That is more than you can carry without it: put something down." : "";
            return OpResult.Success(r.Message + tail);
        }
    }
}
