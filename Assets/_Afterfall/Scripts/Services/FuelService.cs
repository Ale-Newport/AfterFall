using System;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>Where fuel comes from or goes: a gas station pump, a vehicle's tank, or a jerrycan in the backpack or a worn bag.</summary>
    public enum FuelPoint
    {
        Pump,
        Vehicle,
        Jerrycan
    }

    /// <summary>One end of a fuel transfer: a pump or vehicle by id, or a jerrycan by its slot at hand (<see cref="Inventory.SlotsAtHand"/>).</summary>
    public struct FuelEnd
    {
        public FuelPoint Point;
        public EntityId Id;
        public int Slot;

        public static FuelEnd Pump(EntityId id) => new FuelEnd { Point = FuelPoint.Pump, Id = id, Slot = -1 };
        public static FuelEnd Vehicle(EntityId id) => new FuelEnd { Point = FuelPoint.Vehicle, Id = id, Slot = -1 };
        public static FuelEnd Can(int slot) => new FuelEnd { Point = FuelPoint.Jerrycan, Id = EntityId.None, Slot = slot };
    }

    /// <summary>
    /// Moving fuel over time: pumping at a gas station into a vehicle or a jerrycan, pouring a jerrycan
    /// into a tank, and siphoning a tank into a jerrycan. One transfer runs at a time; it moves whole
    /// decilitres each tick from one end to the other (nothing is made or lost), and stops on its own
    /// with the reason when the target is full, the source is empty, or the survivor walks away.
    /// </summary>
    public sealed class FuelService : ISimulationSystem
    {
        /// <summary>Litres per second: a pump's hand crank (no mains power), pouring from a can, siphoning with a hose.</summary>
        public const float PumpRate = 1.2f, PourRate = 0.8f, SiphonRate = 0.4f;

        /// <summary>The tool action that siphons a vehicle's tank (a rubber hose).</summary>
        public const string SiphonAction = "siphon";

        /// <summary>
        /// The tool action of a funnel: poured through one, a can empties at <see cref="FunnelRate"/>, twice as fast, as
        /// nothing need be held back to keep it off the side of the filler.
        /// </summary>
        public const string PourAction = "pour";

        /// <summary>Litres per second poured from a can through a funnel.</summary>
        public const float FunnelRate = 1.6f;

        /// <summary>How far the survivor may stand from the pump, and how far its hose reaches to a filler (m).</summary>
        public const float PumpReach = 2.6f, HoseReach = 5.5f, FillerReach = 2.6f;

        private readonly GameSession _s;
        private float _carryDl;

        /// <summary>True while the current pour from a can goes through a funnel carried in the backpack.</summary>
        public bool ThroughFunnel { get; private set; }

        public FuelService(GameSession session)
        {
            _s = session;
        }

        public string Name => "Fuel";

        public bool Active { get; private set; }
        public FuelEnd From { get; private set; }
        public FuelEnd To { get; private set; }

        /// <summary>Litres moved by the current (or last) transfer.</summary>
        public float Moved { get; private set; }

        private WorldState World => _s.World;
        private Inventory Bag => _s.Player.Inventory;

        // ------------------------------------------------------------ queries

        public ResourceNodeState Pump(EntityId id)
        {
            if (!World.ResourceNodes.TryGetValue(id, out ResourceNodeState n) || n.DefId != FuelRules.PumpNode) return null;
            FuelRules.EnsurePump(n, World.Seed);
            return n;
        }

        /// <summary>Litres in an end and how many more it takes (pumps take none).</summary>
        public void Level(FuelEnd e, out float litres, out float capacity)
        {
            litres = 0f;
            capacity = 0f;
            switch (e.Point)
            {
                case FuelPoint.Pump:
                    ResourceNodeState p = Pump(e.Id);
                    if (p != null) litres = capacity = p.FuelLitres;
                    break;
                case FuelPoint.Vehicle:
                    VehicleState v = _s.Vehicles.Get(e.Id);
                    VehicleDefinition def = _s.Vehicles.Def(v);
                    if (v != null && def != null)
                    {
                        litres = v.Fuel;
                        capacity = VehicleFitRules.FuelCapacity(v, def, _s.Content.Items);
                    }
                    break;
                default:
                    if (e.Slot >= 0 && e.Slot < Bag.SlotsAtHand && FuelRules.IsJerrycan(Bag.GetSlot(e.Slot).ItemId))
                    {
                        litres = FuelRules.CanLitres(Bag.GetSlot(e.Slot));
                        capacity = FuelRules.CanCapacityDl(Bag.Catalog) / (float)FuelRules.Dl;
                    }
                    break;
            }
        }

        public string Describe(FuelEnd e)
        {
            switch (e.Point)
            {
                case FuelPoint.Pump: return "the pump";
                case FuelPoint.Vehicle:
                    VehicleState v = _s.Vehicles.Get(e.Id);
                    VehicleDefinition def = _s.Vehicles.Def(v);
                    return def == null ? "the vehicle" : "the " + VehicleWords.Noun(def);
                default: return "your jerrycan";
            }
        }

        /// <summary>Vehicles whose filler the pump's hose reaches, nearest first.</summary>
        public System.Collections.Generic.List<VehicleState> VehiclesAtPump(EntityId pumpId)
        {
            var list = new System.Collections.Generic.List<VehicleState>();
            ResourceNodeState p = Pump(pumpId);
            if (p == null) return list;
            foreach (VehicleState v in World.Vehicles.Values)
            {
                VehicleDefinition def = _s.Vehicles.Def(v);
                if (def != null && Vec3.DistanceXZ(VehicleRules.FillerPosition(v, def), p.Position) <= HoseReach) list.Add(v);
            }
            list.Sort((a, b) => Vec3.DistanceXZ(a.Position, p.Position).CompareTo(Vec3.DistanceXZ(b.Position, p.Position)));
            return list;
        }

        /// <summary>Why fuel cannot flow between the two ends right now ("" if it can).</summary>
        public string Problem(FuelEnd from, FuelEnd to)
        {
            if (_s.Player.Vitals.IsDead) return "You are dead.";
            if (from.Point == to.Point && from.Point != FuelPoint.Jerrycan) return "That goes nowhere.";
            if (to.Point == FuelPoint.Pump) return "The pump only gives fuel.";
            if (from.Point == FuelPoint.Jerrycan && to.Point == FuelPoint.Jerrycan) return "Pour it into a tank instead.";
            if (_s.Player.InVehicle) return "Get out first.";
            string reach = ReachProblem(from, to);
            if (reach.Length > 0) return reach;
            if (from.Point == FuelPoint.Pump)
            {
                ResourceNodeState p = Pump(from.Id);
                if (p == null) return "There is no pump there.";
                string pp = FuelRules.PumpProblem(p);
                if (pp.Length > 0) return pp;
            }
            Level(from, out float have, out _);
            if (from.Point == FuelPoint.Jerrycan && !FuelRules.IsJerrycan(SlotItem(from.Slot))) return "You need a jerrycan.";
            if (from.Point == FuelPoint.Vehicle && !ToolActions.Find(SiphonAction, new[] { Bag }).Found)
                return "You need a hose to siphon a tank: one end in the tank, a suck, and the other in the jerrycan.";
            if (have < 0.1f) return from.Point == FuelPoint.Vehicle ? "Its tank is empty." : from.Point == FuelPoint.Jerrycan ? "The jerrycan is empty." : "The pump is dry.";
            if (to.Point == FuelPoint.Jerrycan && !FuelRules.IsJerrycan(SlotItem(to.Slot))) return "You need an empty or part-full jerrycan.";
            Level(to, out float now, out float cap);
            if (cap - now < 0.1f) return to.Point == FuelPoint.Vehicle ? "The tank is full." : "The jerrycan is full.";
            return "";
        }

        private string SlotItem(int slot) => slot >= 0 && slot < Bag.SlotsAtHand ? Bag.GetSlot(slot).ItemId : null;

        private string ReachProblem(FuelEnd from, FuelEnd to)
        {
            Vec3 me = _s.Player.Position;
            if (from.Point == FuelPoint.Pump)
            {
                ResourceNodeState p = Pump(from.Id);
                if (p == null) return "There is no pump there.";
                if (Vec3.DistanceXZ(me, p.Position) > PumpReach) return "Stand at the pump.";
                if (to.Point == FuelPoint.Vehicle)
                {
                    VehicleState v = _s.Vehicles.Get(to.Id);
                    VehicleDefinition def = _s.Vehicles.Def(v);
                    if (v == null || def == null) return "There is no vehicle there.";
                    float d = Vec3.DistanceXZ(VehicleRules.FillerPosition(v, def), p.Position);
                    if (d > HoseReach) return $"The hose does not reach its filler ({d:0.0} m away; park with the filler within {HoseReach:0.#} m of the pump).";
                }
                return "";
            }
            EntityId vid = from.Point == FuelPoint.Vehicle ? from.Id : to.Id;
            VehicleState veh = _s.Vehicles.Get(vid);
            VehicleDefinition vdef = _s.Vehicles.Def(veh);
            if (veh == null || vdef == null) return "There is no vehicle there.";
            if (Vec3.DistanceXZ(me, VehicleRules.FillerPosition(veh, vdef)) > FillerReach) return "Stand at its fuel filler.";
            return "";
        }

        // ------------------------------------------------------------ commands

        /// <summary>Starts moving fuel from one end to the other (replacing any transfer under way).</summary>
        public OpResult Start(FuelEnd from, FuelEnd to)
        {
            string problem = Problem(from, to);
            if (problem.Length > 0) return OpResult.Fail("fuel", problem);
            Active = true;
            From = from;
            To = to;
            Moved = 0f;
            _carryDl = 0f;
            ThroughFunnel = from.Point == FuelPoint.Jerrycan && ToolActions.Find(PourAction, new[] { Bag }).Found;
            if (from.Point == FuelPoint.Pump && World.ResourceNodes.TryGetValue(from.Id, out ResourceNodeState pump)) pump.Touched = true;
            _s.EmitNoise(_s.Player.Position, 6f, "fuel");
            string verb = from.Point == FuelPoint.Pump ? "You crank the pump" : from.Point == FuelPoint.Vehicle ? "You siphon the tank"
                : ThroughFunnel ? "You pour through the funnel" : "You pour";
            return OpResult.Success($"{verb} into {Describe(to)}…");
        }

        public void Stop(string why = null)
        {
            if (!Active) return;
            Active = false;
            string msg = $"{Moved:0.0} L into {Describe(To)}" + (string.IsNullOrEmpty(why) ? "." : $" — {why}");
            _s.Events.Publish(new Notification(char.ToUpperInvariant(msg[0]) + msg.Substring(1), Severity.Info));
        }

        public float Rate => !Active ? 0f : From.Point == FuelPoint.Pump ? PumpRate : From.Point == FuelPoint.Vehicle ? SiphonRate
            : ThroughFunnel ? FunnelRate : PourRate;

        public void Tick(double dt)
        {
            if (!Active) return;
            string problem = Problem(From, To);
            if (problem.Length > 0)
            {
                Stop(problem.TrimEnd('.').ToLowerInvariant() + ".");
                return;
            }
            _carryDl += (float)(Rate * dt * FuelRules.Dl);
            int want = (int)Math.Floor(_carryDl);
            if (want <= 0) return;
            _carryDl -= want;
            Level(From, out float have, out _);
            Level(To, out float now, out float cap);
            int dl = Math.Min(want, Math.Min((int)Math.Floor(have * FuelRules.Dl + 1e-3f), (int)Math.Floor((cap - now) * FuelRules.Dl + 1e-3f)));
            if (dl <= 0) return;
            // Take first, then give exactly what was taken.
            int taken = Take(From, dl);
            if (taken <= 0) return;
            int given = Give(To, taken);
            if (given < taken) Give(From, taken - given); // never happens (room was checked), but nothing is lost if it does
            Moved += given / (float)FuelRules.Dl;
            Level(To, out now, out cap);
            Level(From, out have, out _);
            if (cap - now < 0.1f) Stop(To.Point == FuelPoint.Vehicle ? "the tank is full." : "the jerrycan is full.");
            else if (have < 0.1f) Stop(From.Point == FuelPoint.Pump ? "the pump has run dry." : "nothing left to pour.");
        }

        private int Take(FuelEnd e, int dl)
        {
            switch (e.Point)
            {
                case FuelPoint.Pump:
                    ResourceNodeState p = Pump(e.Id);
                    int pumpDl = (int)Math.Floor(p.FuelLitres * FuelRules.Dl + 1e-3f);
                    int t = Math.Min(dl, pumpDl);
                    p.FuelLitres = (pumpDl - t) / (float)FuelRules.Dl;
                    p.Touched = true;
                    return t;
                case FuelPoint.Vehicle:
                    VehicleState v = _s.Vehicles.Get(e.Id);
                    int vDl = (int)Math.Floor(v.Fuel * FuelRules.Dl + 1e-3f);
                    int tv = Math.Min(dl, vDl);
                    v.Fuel = Math.Max(0f, v.Fuel - tv / (float)FuelRules.Dl);
                    return tv;
                default:
                    return -FuelRules.ChangeCan(Bag, e.Slot, -dl);
            }
        }

        private int Give(FuelEnd e, int dl)
        {
            switch (e.Point)
            {
                case FuelPoint.Pump:
                    ResourceNodeState p = Pump(e.Id);
                    p.FuelLitres += dl / (float)FuelRules.Dl;
                    return dl;
                case FuelPoint.Vehicle:
                    VehicleState v = _s.Vehicles.Get(e.Id);
                    VehicleDefinition def = _s.Vehicles.Def(v);
                    float tank = VehicleFitRules.FuelCapacity(v, def, _s.Content.Items);
                    float room = tank - v.Fuel;
                    int g = Math.Min(dl, (int)Math.Floor(room * FuelRules.Dl + 1e-3f));
                    v.Fuel = Math.Min(tank, v.Fuel + g / (float)FuelRules.Dl);
                    return g;
                default:
                    return FuelRules.ChangeCan(Bag, e.Slot, dl);
            }
        }
    }
}
