using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>
    /// Fridges and freezers (<see cref="CoolerSpec"/>): storage on the settlement's grid that keeps food while it has power.
    /// Food's freshness is reckoned from the hour it was made (<see cref="ItemState.Created"/>), so cold is given by moving
    /// that hour on: each hour a powered fridge takes <see cref="CoolerSpec.Keep"/> of an hour off the age of the perishable
    /// food in it (a fridge three quarters, so food spoils at a quarter of the pace; a freezer all of it). Unpowered, it is
    /// a cupboard like any other.
    /// </summary>
    public static class ColdStorage
    {
        /// <summary>The fridge of a house in the city, on the city's own mains, and how much of the ageing it takes off.</summary>
        public const string HouseFridge = "loot_fridge";
        public const float FridgeKeep = .75f;

        public static bool IsHouseFridge(Structure s) => s != null && !s.PlayerBuilt && s.DefId == HouseFridge && s.IsComplete && s.Storage != null;

        /// <summary>True while <paramref name="s"/> is a cold store that has power: food in it keeps.</summary>
        public static bool IsCold(ContentDatabase content, Structure s)
        {
            if (s == null || !s.IsComplete || s.Storage == null || s.Power == null || !s.Power.Powered) return false;
            return content.Building(s.DefId)?.Cooler != null;
        }

        /// <summary>True for food that spoils, which a cold store keeps.</summary>
        public static bool Keeps(ItemDefinition def) => def?.Food != null && def.Food.Perishable;

        /// <summary>
        /// Takes <paramref name="hours"/> × keep off the age of every perishable stack in <paramref name="store"/>, never
        /// making it younger than <paramref name="nowHours"/>. Returns how many stacks were kept.
        /// </summary>
        public static int Chill(Inventory store, ItemCatalog items, double hours, float keep, double nowHours)
        {
            if (hours <= 0.0 || keep <= 0f) return 0;
            int kept = 0;
            for (int i = 0; i < store.SlotCount; i++)
            {
                ItemStack st = store.GetSlot(i);
                if (st.IsEmpty || st.State == null || !st.State.HasCreated) continue;
                if (!items.TryGet(st.ItemId, out ItemDefinition def) || !Keeps(def)) continue;
                double created = Math.Min(nowHours, st.State.Created + hours * keep);
                if (created <= st.State.Created) continue;
                store.SetSlotRaw(i, st.WithState(st.State.WithCreated(created)));
                kept++;
            }
            return kept;
        }
    }

    /// <summary>
    /// Keeps the food in powered fridges and freezers (<see cref="ColdStorage"/>). It goes by the game clock, not the tick,
    /// so time skipped (a night slept through) is kept as well, by whichever stores have power when it next looks.
    /// </summary>
    public sealed class ColdStorageSystem : ISimulationSystem
    {
        /// <summary>Game hours between passes: often enough that nothing shows, seldom enough not to churn the stores.</summary>
        public const double StepHours = 0.05;

        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly List<Structure> _cold = new List<Structure>();
        private double _last = double.NaN;

        /// <summary>Whether the city's mains are on at a place: its houses' fridges then keep their food. Null: they are cupboards.</summary>
        public Func<Vec3, bool> Mains { get; set; }

        public ColdStorageSystem(WorldState world, ContentDatabase content)
        {
            _world = world;
            _content = content;
        }

        public string Name => "Cold storage";

        public void Tick(double dt)
        {
            double now = _world.Clock.GameHours;
            if (double.IsNaN(_last) || now < _last) _last = now;
            double hours = now - _last;
            if (hours < StepHours) return;
            _last = now;
            _cold.Clear();
            foreach (Structure s in _world.Structures.Values)
                if (s.Power != null && s.Power.Powered && ColdStorage.IsCold(_content, s)) _cold.Add(s);
            if (Mains != null)
                foreach (Structure s in _world.Structures.Values)
                    if (ColdStorage.IsHouseFridge(s) && !s.Storage.IsEmpty && Mains(s.Position)) Cool(s, hours, ColdStorage.FridgeKeep, now);
            foreach (Structure s in _cold) Cool(s, hours, _content.Building(s.DefId).Cooler.Keep, now);
        }

        /// <summary>
        /// The cold is nobody's doing: the fridge of a house that nobody has opened stays untouched, so that its street is put
        /// away behind the survivor. Made again, its food is dated by the hours it had power (GameSession.LootDate).
        /// </summary>
        private void Cool(Structure s, double hours, float keep, double now)
        {
            bool touched = s.Touched;
            ColdStorage.Chill(s.Storage, _content.Items, hours, keep, now);
            s.Touched = touched;
        }
    }
}
