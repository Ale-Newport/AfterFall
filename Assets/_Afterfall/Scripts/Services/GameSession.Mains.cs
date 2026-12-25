using System;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Progress;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>What a running tap is good for now, in the order it is offered.</summary>
    public enum TapUse
    {
        /// <summary>Nothing: the survivor is neither thirsty nor dirty, and every bottle is full.</summary>
        None,
        Drink,
        Fill,
        Wash
    }

    // Power and water of the city in its own buildings. A settlement's machines stay on the settlement's grid, and without an
    // outbreak nothing here applies: taps and sockets then work as they always did.
    public sealed partial class GameSession
    {
        /// <summary>A drink at the tap is offered below this, and a wash below that.</summary>
        public const float TapThirst = 85f, TapHygiene = 90f;

        /// <summary>What a drink from the tap is worth, and how many small bottles are filled at one go.</summary>
        private const float TapDrink = 35f;
        private const int TapBottles = 5;

        partial void CreateMains()
        {
            if (Outbreak == null) return;
            ColdStores.Mains = p => MainsAt(p) >= .5f;
            Scheduler.Register(new MainsSystem(this), 1);
        }

        private bool OnTheMains(Vec3 at) => Outbreak != null && Buildings.At(World.Layout, at, .5f) != BuildingFootprints.Outside;

        /// <summary>Whether the sockets of the city building at <paramref name="at"/> have power.</summary>
        public bool CityPower(Vec3 at) => OnTheMains(at) && MainsAt(at) >= .5f;

        /// <summary>Whether water comes out of the taps of the city building at <paramref name="at"/>.</summary>
        public bool CityWater(Vec3 at) => OnTheMains(at) && Outbreak.WaterRuns(at, Now);

        /// <summary>The taps of the city building at <paramref name="at"/> are there and have run dry.</summary>
        public bool TapsDry(Vec3 at) => OnTheMains(at) && !Outbreak.WaterRuns(at, Now);

        private string PlaceName(Vec3 at) => Outbreak.PlaceAt(at.X, at.Z).Name;

        private bool HasPower(Vec3 at) => SettlementPowered() || CityPower(at);

        private OpResult NoMains(Vec3 at) => OpResult.Fail("power", OnTheMains(at)
            ? $"The power is off in {PlaceName(at)}, and the settlement has none."
            : "This needs power at the settlement.");

        private OpResult NoWater(Vec3 at) => OpResult.Fail("water", OnTheMains(at)
            ? $"The taps are dry in {PlaceName(at)}. Bring a water bottle or power a nearby water pump."
            : "Bring a water bottle or power a nearby water pump.");

        // ------------------------------------------------------------------ the tap

        /// <summary>What the tap of a sink would do now; None as well where no water runs.</summary>
        public TapUse UseOfTap(Vec3 at)
        {
            if (!CityWater(at)) return TapUse.None;
            if (Player.Vitals.Thirst < TapThirst) return TapUse.Drink;
            if (Player.Inventory.Count("empty_bottle") > 0 || VesselForTap() >= 0) return TapUse.Fill;
            return Player.Vitals.Hygiene < TapHygiene ? TapUse.Wash : TapUse.None;
        }

        // A vessel with room for more clean water (never one that holds something else).
        private int VesselForTap()
        {
            FluidDefinition water = Content.Fluid("water");
            Inventory bag = Player.Inventory;
            for (int i = 0; water != null && i < bag.SlotCount; i++)
            {
                ItemStack st = bag.GetSlot(i);
                if (st.IsEmpty || !Content.Items.TryGet(st.ItemId, out ItemDefinition def) || !FluidRules.CanHold(def, water)) continue;
                string held = FluidRules.FluidOf(st);
                if ((held == null || held == water.Id) && FluidRules.Contents(st) < def.Fluid.CapacityMl) return i;
            }
            return -1;
        }

        /// <summary>Uses a running tap: a drink for the thirsty, then every empty bottle, then a wash.</summary>
        public OpResult UseTap(Vec3 at)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!InFittingRange(at)) return OpResult.Fail("range", "Move closer on this floor.");
            if (!CityWater(at)) return NoWater(at);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            switch (UseOfTap(at))
            {
                case TapUse.Drink:
                    Player.NextActionTime = Now + 1.5;
                    Player.Vitals.Thirst = Math.Min(100f, Player.Vitals.Thirst + TapDrink);
                    Did(Deeds.Drink);
                    return OpResult.Success("You drink from the tap.");
                case TapUse.Fill: return FillAtTap();
                case TapUse.Wash:
                    Player.NextActionTime = Now + 1;
                    Player.Vitals.Hygiene = Math.Min(100f, Player.Vitals.Hygiene + 35f);
                    return OpResult.Success($"Washed your hands and face. Hygiene {Player.Vitals.Hygiene:0}%.");
                default: return OpResult.Fail("nothing", "You are not thirsty, you are clean, and you have nothing to fill.");
            }
        }

        private OpResult FillAtTap()
        {
            Inventory bag = Player.Inventory;
            int filled = 0;
            while (filled < TapBottles && bag.Count("empty_bottle") > 0 && bag.TryRemove("empty_bottle", 1))
            {
                if (bag.TryAdd("water_bottle", 1))
                {
                    filled++;
                    continue;
                }
                bag.TryAdd("empty_bottle", 1);
                break;
            }
            if (filled > 0)
            {
                Player.NextActionTime = Now + .8 + .5 * filled;
                return OpResult.Success(filled == 1 ? "Filled a bottle with clean water." : $"Filled {filled} bottles with clean water.");
            }
            int slot = VesselForTap();
            if (slot < 0) return OpResult.Fail("space", "Make space for a full bottle.");
            OpResult r = FluidRules.Fill(bag, slot, Content.Fluid("water"), Content.Fluids);
            if (r.Ok) Player.NextActionTime = Now + 1.5;
            return r;
        }

        // ------------------------------------------------------------------ the fridges

        /// <summary>Whether a fridge in one of the city's kitchens is running; null for anything else, and without an outbreak.</summary>
        public bool? FridgeRuns(Domain.Construction.Structure s) =>
            Outbreak == null || !ColdStorage.IsHouseFridge(s) ? (bool?)null : MainsAt(s.Position) >= .5f;

        /// <summary>
        /// The game hour from which food found in a fixture has aged: since its people left (<see cref="LootDate(Vec3)"/>), less
        /// what a fridge has kept cold while it had power.
        /// </summary>
        public double LootDate(string fixture, Vec3 at)
        {
            double date = LootDate(at);
            if (Outbreak == null || fixture != ColdStorage.HouseFridge) return date;
            double hour = World.Clock.SecondsPerGameHour;
            return Math.Min(World.Clock.GameHours, date + ColdStorage.FridgeKeep * Outbreak.PoweredHours(Outbreak.PlaceAt(at.X, at.Z), date * hour, Now));
        }

        internal double LootDate(FixtureSeed f) => LootDate(f.DefId, f.Position);
    }

    /// <summary>
    /// Tells the survivor when the power or the water of the place they are in fails or comes back. What is on follows from the
    /// clock alone (<see cref="OutbreakTimeline.MainsAt(Vec3, double)"/>), so there is nothing to save.
    /// </summary>
    internal sealed class MainsSystem : ISimulationSystem
    {
        private readonly GameSession _s;
        private OutbreakTimeline.Place _place;
        private bool _power, _water;

        public MainsSystem(GameSession session)
        {
            _s = session;
            Look();
        }

        public string Name => "Mains";

        private void Look()
        {
            if (_s.Player == null) return;
            Vec3 at = _s.Player.Position;
            _place = _s.Outbreak.PlaceAt(at.X, at.Z);
            _power = _s.Outbreak.MainsAt(_place, _s.Now) >= .5f;
            _water = _s.Outbreak.WaterRuns(_place, _s.Now);
        }

        public void Tick(double dt)
        {
            OutbreakTimeline.Place before = _place;
            bool power = _power, water = _water;
            Look();
            if (_place != before || _place == null || Vec3.DistanceXZ(_place.Center, _s.Player.Position) > OutbreakSystem.TownReach) return;
            if (power != _power)
            {
                bool gone = !_power && _s.Outbreak.Hours(_s.Now) >= _place.DarkAt;
                _s.Events.Publish(new MainsChanged(_place.Id, _place.Name, false, _power, gone));
                if (gone) Say($"The power is off in {_place.Name}, and this time it stays off. Fridges are warming up. The taps will run dry next.");
            }
            if (water == _water) return;
            _s.Events.Publish(new MainsChanged(_place.Id, _place.Name, true, _water, !_water));
            if (!_water) Say($"The taps have run dry in {_place.Name}.");
        }

        private void Say(string text)
        {
            if (!_s.Player.Vitals.IsDead) _s.Events.Publish(new Notification(text, Severity.Warning));
        }
    }
}
