using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Vehicles
{
    public enum VehicleCategory
    {
        Car,
        Pickup,
        Atv
    }

    /// <summary>Where a vehicle carries cargo: a lidded trunk, an open pickup bed, or a quad bike's rack.</summary>
    public enum VehicleCargo
    {
        Trunk,
        Bed,
        Rack
    }

    /// <summary>What closes a trunk: a lid, a tailgate hinged at the roof, or a pair of doors at the back.</summary>
    public enum TrunkDoor
    {
        Lid,
        Hatch,
        Doors
    }

    /// <summary>The parts of a vehicle someone outside it can use (each has its own place on the body).</summary>
    public enum VehiclePart
    {
        Body,
        Door,
        Trunk,
        Hood,
        FuelFiller,
        Glovebox,
        Seat
    }

    /// <summary>Static description of a vehicle type (content: vehicles.json).</summary>
    public sealed class VehicleDefinition
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Description { get; set; } = "";
        public VehicleCategory Category { get; set; }

        /// <summary>Kilograms (physics).</summary>
        public float Mass { get; set; } = 1300f;

        /// <summary>Total drive torque at the driven wheels (N·m) and brake torque per wheel.</summary>
        public float MotorTorque { get; set; } = 1400f;
        public float BrakeTorque { get; set; } = 2600f;
        public float MaxSpeedKmh { get; set; } = 120f;
        public float MaxSteerDegrees { get; set; } = 32f;
        public bool FourWheelDrive { get; set; }

        /// <summary>Litres in a full tank; litres per kilometre at a steady cruise; litres per hour idling.</summary>
        public float FuelCapacity { get; set; } = 45f;
        public float FuelPerKm { get; set; } = 0.09f;
        public float IdleFuelPerHour { get; set; } = 0.8f;

        public int Seats { get; set; } = 4;
        public int Doors { get; set; } = 4;
        public int StorageSlots { get; set; } = 12;
        public float StorageMaxWeight { get; set; } = 120f;

        /// <summary>How the cargo space is reached (a lidded trunk must be opened; a bed or rack is open).</summary>
        public VehicleCargo Cargo { get; set; } = VehicleCargo.Trunk;

        /// <summary>What closes the trunk, and what the space is called where "trunk" is not the word for it ("load bay").</summary>
        public TrunkDoor TrunkDoor { get; set; }
        public string CargoName { get; set; } = "";

        /// <summary>The glovebox: a few small things (0 slots: none, as on a quad bike).</summary>
        public int GloveboxSlots { get; set; } = 4;
        public float GloveboxMaxWeight { get; set; } = 3f;

        /// <summary>Heaviest single item the glovebox takes (kg): papers, keys, small tools.</summary>
        public float GloveboxItemWeight { get; set; } = 1.5f;

        /// <summary>The fuel filler in the vehicle's frame (x right, z forward, metres from its centre at ground level).</summary>
        public float FillerX { get; set; } = 0.9f;
        public float FillerY { get; set; } = 0.85f;
        public float FillerZ { get; set; } = -1.0f;

        public bool HasHood => Category != VehicleCategory.Atv;
        public bool HasGlovebox => GloveboxSlots > 0;

        /// <summary>Body size in metres (X width, Y height, Z length) and the wheel layout.</summary>
        public float SizeX { get; set; } = 1.8f;
        public float SizeY { get; set; } = 1.45f;
        public float SizeZ { get; set; } = 4.5f;
        public float WheelFrontZ { get; set; } = 1.35f;
        public float WheelRearZ { get; set; } = -1.35f;
        public float WheelHalfTrack { get; set; } = 0.78f;
        public float WheelRadius { get; set; } = 0.32f;

        /// <summary>Seconds of work for one hotwiring attempt and how hard it is (0 easy … 1 very hard).</summary>
        public float HotwireSeconds { get; set; } = 8f;
        public float HotwireDifficulty { get; set; } = 0.4f;

        /// <summary>How far the running engine can be heard by the infected (m).</summary>
        public float EngineNoise { get; set; } = 26f;

        /// <summary>The engine one hears: "four" cylinders, "six" or a "single" (<see cref="Audio.EngineSoundRules.KindOf"/>).</summary>
        public string EngineSound { get; set; } = "four";

        /// <summary>
        /// How it holds the road: its tyres' share of a car tyre's grip, metres of its centre of mass above the ground, and how far
        /// it leans in a bend (1: a car).
        /// </summary>
        public float TyreGrip { get; set; } = 1f;
        public float MassHeight { get; set; } = 0.45f;
        public float Lean { get; set; } = 1f;

        /// <summary>How much of what loose ground holds a car back with it feels (1: all of it; less with big wheels and clearance).</summary>
        public float SoftGround { get; set; } = 1f;

        /// <summary>Kilograms of the heaviest vehicle it pulls on a tow chain (<see cref="TowRules"/>).</summary>
        public float TowMass { get; set; } = 1500f;

        /// <summary>Parts it leaves the factory with that are not on every vehicle (slot → item id): the light bar of a police cruiser.</summary>
        public Dictionary<string, string> Factory { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Presentation key that selects the procedural model.</summary>
        public string Visual { get; set; } = "sedan";

        public string[] Paints { get; set; } = Array.Empty<string>();
    }

    /// <summary>
    /// A vehicle in the world (saved): where it stands, its fuel and condition, its lock and the
    /// lock's name (shared with its key), whether it was hotwired, what its trunk holds, and what
    /// the player knows about it. The physical body only visualises this; its transform is
    /// written back while it moves.
    /// </summary>
    public sealed partial class VehicleState
    {
        public EntityId Id { get; set; }
        public string DefId { get; set; } = "";
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public int Paint { get; set; }

        public float Fuel { get; set; }

        /// <summary>Component condition, 0–100.</summary>
        public float Engine { get; set; } = 100f;
        public float Body { get; set; } = 100f;
        public float Tyres { get; set; } = 100f;
        public float Battery { get; set; } = 100f;

        public bool Locked { get; set; }

        /// <summary>The lock's name, written on its key ("Blue sedan · MB-2187").</summary>
        public string LockId { get; set; } = "";

        /// <summary>The key is in the ignition (it starts without carrying a key).</summary>
        public bool KeyInIgnition { get; set; }

        /// <summary>Started by hotwiring: it starts without a key from now on.</summary>
        public bool Hotwired { get; set; }

        /// <summary>A side window was smashed to get in; the doors can no longer be locked.</summary>
        public bool WindowBroken { get; set; }

        /// <summary>Its alarm rings until this moment of the game (0: it is quiet; <see cref="CarAlarmRules"/>).</summary>
        public double AlarmUntil { get; set; }

        /// <summary>The marks crashes have left, one number each (<see cref="DentRules"/>).</summary>
        public List<int> Dents { get; } = new List<int>();

        public bool EngineOn { get; set; }

        /// <summary>Doors standing open (bit per door: front-left, front-right, rear-left, rear-right).</summary>
        public int DoorsOpen { get; set; }

        /// <summary>The trunk lid (or a pickup's tailgate) is open.</summary>
        public bool TrunkOpen { get; set; }

        public bool HoodOpen { get; set; }
        public bool GloveboxOpen { get; set; }

        /// <summary>The player has been in it or inspected it: it shows on the map.</summary>
        public bool Known { get; set; }

        /// <summary>Marked as the settlement's vehicle.</summary>
        public bool Claimed { get; set; }

        public double OdometerMetres { get; set; }

        /// <summary>Spawned from the creative panel (can be deleted or reset there).</summary>
        public bool DebugSpawned { get; set; }

        /// <summary>Stable key of the layout seed that placed it ("" otherwise).</summary>
        public string SeedKey { get; set; } = "";

        /// <summary>The trunk, bed or rack.</summary>
        public Inventory Storage { get; set; }

        /// <summary>The glovebox (null on vehicles without one): a separate, small inventory.</summary>
        public Inventory Glovebox { get; set; }

        /// <summary>Parts fitted in the slots that change its figures or its look (slot → item id; <see cref="VehicleFitRules"/>).</summary>
        public Dictionary<string, string> Fitted { get; set; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>The fitted light bar is flashing: a lure for the infected that drains the battery.</summary>
        public bool LightbarOn { get; set; }

        /// <summary>The station its radio is tuned to, counted from 1 (0: the radio is off).</summary>
        public int RadioStation { get; set; }

        /// <summary>The battery charger clipped to its battery ("" none), and the powered structure it is plugged into (None: not charging).</summary>
        public string Charger { get; set; } = "";

        public EntityId ChargingFrom { get; set; }

        /// <summary>The vehicle this one is hitched behind with a tow chain (None: not towed; <see cref="TowRules"/>).</summary>
        public EntityId TowedBy { get; set; }

        /// <summary>The vehicle hitched behind this one (None: towing nothing). Not saved: rebuilt from <see cref="TowedBy"/> on load.</summary>
        public EntityId Towing { get; set; }

        /// <summary>The tow chain item hitching this vehicle ("" none) and its durability, given back when it is unhitched.</summary>
        public string TowChain { get; set; } = "";

        public int TowChainDurability { get; set; }

        public bool DoorOpen(int door) => (DoorsOpen & (1 << door)) != 0;

        /// <summary>A front door is open (the glovebox can be reached from outside).</summary>
        public bool FrontDoorOpen => (DoorsOpen & 3) != 0;

        /// <summary>Worst of the components needed to run (engine, tyres): below 10 it will not drive.</summary>
        public bool Drivable => Engine >= 10f && Tyres >= 5f;
    }

    public enum VehicleComponent
    {
        Engine,
        Body,
        Tyres,
        Battery
    }

    /// <summary>
    /// Rules for vehicles: getting in, keys and locks, starting, an abstract hotwiring skill check,
    /// fuel use, refuelling, repairs and damage. Every refusal explains itself.
    /// </summary>
    public static class VehicleRules
    {
        public const string KeyItem = "key";
        public const string HotwireTool = "screwdriver";
        public const string HotwireWire = "copper_wire";
        public const string FuelItem = "fuel_can";
        public const float LitresPerCan = 12f;

        /// <summary>A car's own key, found in its glovebox or given with a spawned car (any key labelled for the car opens it).</summary>
        public const string CarKeyItem = "car_key";

        /// <summary>The item a new car key is: a car key where the content has one, else the plain key.</summary>
        public static string CarKeyFor(ItemCatalog items) => items != null && items.Contains(CarKeyItem) ? CarKeyItem : KeyItem;

        public static bool HasKey(Inventory inv, VehicleState v) => LockRules.HasKey(inv, inv?.Catalog, v.LockId);

        /// <summary>Opens the doors for someone outside: with the key it unlocks, without it a locked vehicle stays shut.</summary>
        public static OpResult Enter(VehicleState v, VehicleDefinition def, Inventory keys)
        {
            if (v.Locked)
            {
                if (!HasKey(keys, v)) return OpResult.Fail("locked", $"Locked. It needs the key to {Name(v, def)}, or a smashed window.");
                v.Locked = false;
                v.Known = true;
                return OpResult.Success($"Unlocked {Name(v, def)} with its key.");
            }
            v.Known = true;
            return OpResult.Success($"You {VehicleWords.Enter(def)} the {VehicleWords.Noun(def)}.");
        }

        /// <summary>Locks or unlocks the doors with the key (from inside or out).</summary>
        public static OpResult SetLocked(VehicleState v, VehicleDefinition def, Inventory keys, bool locked)
        {
            if (def.Doors == 0) return OpResult.Fail("no_doors", $"{VehicleWords.A(def)} has no doors to lock.");
            if (v.Locked == locked) return OpResult.Success(locked ? "Already locked." : "Already unlocked.");
            if (locked && v.WindowBroken) return OpResult.Fail("window", "With a smashed window, locking it is pointless.");
            if (!HasKey(keys, v)) return OpResult.Fail("no_key", $"You need the key to {Name(v, def)}.");
            v.Locked = locked;
            if (locked)
            {
                // Locking shuts it up: the doors, the glovebox and a lidded trunk.
                bool wasOpen = v.DoorsOpen != 0 || (v.TrunkOpen && def.Cargo == VehicleCargo.Trunk);
                v.DoorsOpen = 0;
                v.GloveboxOpen = false;
                if (def.Cargo == VehicleCargo.Trunk) v.TrunkOpen = false;
                return OpResult.Success(wasOpen ? $"You shut it and lock {Name(v, def)}." : $"Locked {Name(v, def)}.");
            }
            return OpResult.Success($"Unlocked {Name(v, def)}.");
        }

        /// <summary>Unlocks with the key if it is locked; fails (with why) if it stays locked.</summary>
        private static OpResult UnlockForUse(VehicleState v, VehicleDefinition def, Inventory keys, out bool unlocked)
        {
            unlocked = false;
            if (!v.Locked) return OpResult.Success();
            if (!HasKey(keys, v)) return OpResult.Fail("locked", $"Locked. It needs the key to {Name(v, def)}, or a smashed window.");
            v.Locked = false;
            unlocked = true;
            return OpResult.Success();
        }

        public static string DoorName(VehicleDefinition def, int door)
        {
            if (def.Doors <= 2) return door == 0 ? "driver's door" : "passenger door";
            return door < 2 ? $"front {(door == 0 ? "driver's" : "passenger")} door" : $"rear {(door == 2 ? "left" : "right")} door";
        }

        /// <summary>Opens or closes one door; opening a locked door uses its key (and unlocks it).</summary>
        public static OpResult SetDoor(VehicleState v, VehicleDefinition def, int door, bool open, Inventory keys)
        {
            if (def.Doors == 0) return OpResult.Fail("no_doors", $"{VehicleWords.A(def)} has no doors.");
            if (door < 0 || door >= def.Doors) return OpResult.Fail("no_door", "There is no such door.");
            if (v.DoorOpen(door) == open) return OpResult.Success(open ? "It is already open." : "It is already shut.");
            if (open)
            {
                OpResult r = UnlockForUse(v, def, keys, out bool unlocked);
                if (!r.Ok) return r;
                v.DoorsOpen |= 1 << door;
                v.Known = true;
                return OpResult.Success(unlocked ? $"You unlock it with its key and open the {DoorName(def, door)}." : $"You open the {DoorName(def, door)}.");
            }
            v.DoorsOpen &= ~(1 << door);
            return OpResult.Success($"You shut the {DoorName(def, door)}.");
        }

        /// <summary>Opens or closes what shuts the trunk (or drops and raises a pickup's tailgate). A quad bike's rack has nothing to open.</summary>
        public static OpResult SetTrunk(VehicleState v, VehicleDefinition def, bool open, Inventory keys)
        {
            if (def.Cargo == VehicleCargo.Rack) return OpResult.Fail("rack", "An ATV's rack is open: just reach in.");
            if (v.TrunkOpen == open) return OpResult.Success(open ? "It is already open." : "It is already shut.");
            if (open && def.Cargo == VehicleCargo.Trunk)
            {
                OpResult r = UnlockForUse(v, def, keys, out bool unlocked);
                if (!r.Ok) return r;
                v.TrunkOpen = true;
                v.Known = true;
                return OpResult.Success(unlocked ? $"You unlock it with its key and {VehicleWords.OpenTrunk(def)}." : $"You {VehicleWords.OpenTrunk(def)}.");
            }
            v.TrunkOpen = open;
            v.Known = true;
            return OpResult.Success($"You {(open ? VehicleWords.OpenTrunk(def) : VehicleWords.ShutTrunk(def))}.");
        }

        /// <summary>Opens or closes the hood (its release is inside: a locked vehicle needs its key).</summary>
        public static OpResult SetHood(VehicleState v, VehicleDefinition def, bool open, Inventory keys)
        {
            if (!def.HasHood) return OpResult.Fail("no_hood", $"{VehicleWords.A(def)} has no hood: the engine is in plain sight.");
            if (v.HoodOpen == open) return OpResult.Success(open ? "It is already open." : "It is already shut.");
            if (open)
            {
                OpResult r = UnlockForUse(v, def, keys, out bool unlocked);
                if (!r.Ok) return OpResult.Fail("locked", "The hood release is inside, and it is locked.");
                v.HoodOpen = true;
                v.Known = true;
                return OpResult.Success(unlocked ? "You unlock it, pull the release and prop the hood open." : "You pull the release and prop the hood open.");
            }
            v.HoodOpen = false;
            return OpResult.Success("You drop the hood shut.");
        }

        /// <summary>Opens or closes the glovebox: from the seat, or through an open front door.</summary>
        public static OpResult SetGlovebox(VehicleState v, VehicleDefinition def, bool open, bool inside)
        {
            if (!def.HasGlovebox) return OpResult.Fail("no_glovebox", $"{VehicleWords.A(def)} has no glovebox.");
            if (v.GloveboxOpen == open) return OpResult.Success(open ? "It is already open." : "It is already shut.");
            if (!inside && !v.FrontDoorOpen) return OpResult.Fail("reach", "Open a front door to reach the glovebox.");
            v.GloveboxOpen = open;
            v.Known = true;
            return OpResult.Success(open ? "You open the glovebox." : "You shut the glovebox.");
        }

        /// <summary>Why the cargo space cannot be reached now ("" if it can).</summary>
        public static string CargoProblem(VehicleState v, VehicleDefinition def, bool inside)
        {
            if (inside && def.Cargo != VehicleCargo.Rack) return def.Cargo == VehicleCargo.Bed ? "Get out to reach the bed." : $"You cannot reach the {VehicleWords.Cargo(def)} from the seat.";
            if (def.Cargo == VehicleCargo.Trunk && !v.TrunkOpen) return $"The {VehicleWords.Cargo(def)} is {(v.Locked ? "locked" : "shut")}.";
            return "";
        }

        /// <summary>Why the glovebox cannot be reached now ("" if it can).</summary>
        public static string GloveboxProblem(VehicleState v, VehicleDefinition def, bool inside)
        {
            if (!def.HasGlovebox || v.Glovebox == null) return "There is no glovebox.";
            if (!inside && !v.FrontDoorOpen) return v.Locked ? "It is locked." : "Open a front door to reach the glovebox.";
            if (!v.GloveboxOpen) return "The glovebox is shut.";
            return "";
        }

        /// <summary>Where the fuel filler is in the world (it moves with the vehicle).</summary>
        public static Vec3 FillerPosition(VehicleState v, VehicleDefinition def) => Local(v, def.FillerX, def.FillerY, def.FillerZ);

        /// <summary>A point in the vehicle's frame (x right, z forward) in world space.</summary>
        public static Vec3 Local(VehicleState v, float x, float y, float z)
        {
            double a = v.Yaw * Math.PI / 180.0;
            float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
            return new Vec3(v.Position.X + x * c + z * s, v.Position.Y + y, v.Position.Z - x * s + z * c);
        }

        /// <summary>Smashes a side window to get into a locked vehicle without its key (noisy, damages the body).</summary>
        public static OpResult SmashWindow(VehicleState v, VehicleDefinition def)
        {
            if (!v.Locked) return OpResult.Fail("unlocked", "It is not locked.");
            if (def.Doors == 0) return OpResult.Fail("no_doors", "There is no window to smash.");
            v.Locked = false;
            v.WindowBroken = true;
            v.Body = Math.Max(0f, v.Body - 4f);
            v.Known = true;
            return OpResult.Success("You smash the side window and unlock the door from inside. That was loud.");
        }

        /// <summary>Why the engine would not start, or "" if it would.</summary>
        public static string StartProblem(VehicleState v, VehicleDefinition def, Inventory keys)
        {
            if (!HasKey(keys, v) && !v.KeyInIgnition && !v.Hotwired) return "No key. Find its key, or hotwire it (screwdriver and copper wire).";
            if (v.Battery < 5f) return "The battery is flat. Charge it with a battery charger, or swap in a charged car battery.";
            if (v.Engine < 10f) return "The engine is wrecked. Repair it with mechanical parts and a hammer.";
            if (v.Fuel <= 0.01f) return "The tank is empty. Pour in a fuel can.";
            return "";
        }

        public static OpResult StartEngine(VehicleState v, VehicleDefinition def, Inventory keys)
        {
            if (v.EngineOn) return OpResult.Success("The engine is already running.");
            string problem = StartProblem(v, def, keys);
            if (problem.Length > 0) return OpResult.Fail("cannot_start", problem);
            v.EngineOn = true;
            v.Battery = Math.Max(0f, v.Battery - 0.5f);
            return OpResult.Success(v.Hotwired && !HasKey(keys, v) && !v.KeyInIgnition ? "The hotwired engine coughs into life." : "The engine starts.");
        }

        public static OpResult StopEngine(VehicleState v)
        {
            if (!v.EngineOn) return OpResult.Success("The engine is off.");
            v.EngineOn = false;
            return OpResult.Success("Engine off.");
        }

        /// <summary>Chance (0–1) that one hotwiring attempt works: practice with electrics, a charged battery and a sound vehicle help.</summary>
        public static float HotwireChance(VehicleState v, VehicleDefinition def, bool knowsElectrics, float skill = 0f)
        {
            float p = 0.45f + skill + (knowsElectrics ? 0.25f : 0f) + (v.Battery - 50f) / 400f + (v.Engine - 50f) / 500f - def.HotwireDifficulty * 0.35f;
            return Math.Max(0.1f, Math.Min(0.95f, p));
        }

        /// <summary>
        /// One abstract hotwiring attempt (the player has already spent <see cref="VehicleDefinition.HotwireSeconds"/>
        /// working under the dashboard). Needs a screwdriver; uses up a length of copper wire whether it
        /// works or not. Success lets the vehicle start without a key; failure sparks, sets the horn off
        /// (the caller makes the noise) and chips the ignition.
        /// </summary>
        public static OpResult Hotwire(VehicleState v, VehicleDefinition def, Inventory inv, bool knowsElectrics, DeterministicRandom rng, out bool loudFailure, float skill = 0f)
        {
            loudFailure = false;
            if (v.Hotwired || v.KeyInIgnition || HasKey(inv, v)) return OpResult.Fail("not_needed", "No need: it starts with its key.");
            if (v.Locked) return OpResult.Fail("locked", "Get inside first.");
            if (inv == null || inv.Available(HotwireTool) <= 0) return OpResult.Fail("no_tool", "You need a screwdriver to get at the ignition.");
            if (inv.Available(HotwireWire) <= 0) return OpResult.Fail("no_wire", "You need a length of copper wire.");
            if (v.Battery < 5f) return OpResult.Fail("flat", "Nothing happens: the battery is flat.");
            inv.TryRemove(HotwireWire, 1);
            float chance = HotwireChance(v, def, knowsElectrics, skill);
            if (rng.NextFloat() < chance)
            {
                v.Hotwired = true;
                v.Known = true;
                return OpResult.Success($"You get the ignition to turn over without a key ({chance * 100f:0}% chance). It will start from now on.");
            }
            loudFailure = true;
            v.Engine = Math.Max(0f, v.Engine - 4f);
            v.Battery = Math.Max(0f, v.Battery - 6f);
            return OpResult.Fail("failed", $"Sparks — and the horn blares. It did not take ({chance * 100f:0}% chance). Try again with another length of wire.");
        }

        /// <summary>
        /// Burns fuel for <paramref name="metres"/> driven at <paramref name="throttle"/> (0–1), times <paramref name="haul"/> (towing), plus
        /// idling time. Stalls when empty.
        /// </summary>
        public static float BurnFuel(VehicleState v, VehicleDefinition def, float metres, float throttle, double seconds, float haul = 1f)
        {
            if (!v.EngineOn) return 0f;
            float load = 0.6f + 0.4f * Math.Max(0f, Math.Min(1f, throttle));
            float wear = 1f + (100f - v.Engine) / 200f; // a worn engine drinks more
            float litres = (float)(metres / 1000.0 * def.FuelPerKm * load * wear * haul + seconds / 3600.0 * def.IdleFuelPerHour);
            litres = Math.Min(litres, v.Fuel);
            v.Fuel -= litres;
            v.OdometerMetres += metres;
            if (v.Fuel <= 0.0001f)
            {
                v.Fuel = 0f;
                v.EngineOn = false;
            }
            return litres;
        }

        public static OpResult Refuel(VehicleState v, VehicleDefinition def, Inventory from)
        {
            if (from == null || from.Available(FuelItem) <= 0) return OpResult.Fail("no_fuel", "You need a fuel can.");
            float capacity = VehicleFitRules.FuelCapacity(v, def, from.Catalog);
            float room = capacity - v.Fuel;
            if (room < 1f) return OpResult.Fail("full", "The tank is full.");
            from.TryRemove(FuelItem, 1);
            float added = Math.Min(room, LitresPerCan);
            v.Fuel += added;
            return OpResult.Success($"Poured in {added:0} L ({v.Fuel:0}/{capacity:0} L).");
        }

        /// <summary>What repairing a component costs (a hammer is always needed).</summary>
        public static ItemAmount[] RepairCost(VehicleComponent c)
        {
            switch (c)
            {
                case VehicleComponent.Engine: return new[] { new ItemAmount("mechanical_parts", 2) };
                case VehicleComponent.Body: return new[] { new ItemAmount("scrap_metal", 4) };
                case VehicleComponent.Tyres: return new[] { new ItemAmount("mechanical_parts", 1), new ItemAmount("scrap_metal", 2) };
                default: return new[] { new ItemAmount("battery", 1) };
            }
        }

        public static float Condition(VehicleState v, VehicleComponent c)
        {
            switch (c)
            {
                case VehicleComponent.Engine: return v.Engine;
                case VehicleComponent.Body: return v.Body;
                case VehicleComponent.Tyres: return v.Tyres;
                default: return v.Battery;
            }
        }

        /// <summary>Why a component cannot be repaired whatever is carried ("" when it can): it is sound, or the hood is shut over it.</summary>
        public static string RepairProblem(VehicleState v, VehicleComponent c, VehicleDefinition def) =>
            Condition(v, c) >= 99.5f ? $"The {VehicleWords.Part(c)} {(c == VehicleComponent.Tyres ? "need" : "needs")} no repair."
            : (c == VehicleComponent.Engine || c == VehicleComponent.Battery) && def != null && def.HasHood && !v.HoodOpen
                ? $"Open the hood first to get at the {VehicleWords.Part(c)}." : "";

        /// <summary>One repair of a component with materials from <paramref name="from"/>; <paramref name="skill"/> scales the condition it brings back.</summary>
        public static OpResult Repair(VehicleState v, VehicleComponent c, Inventory from, bool hasHammer, VehicleDefinition def = null, float skill = 1f)
        {
            string problem = RepairProblem(v, c, def);
            if (problem.Length > 0) return OpResult.Fail(Condition(v, c) >= 99.5f ? "fine" : "hood", problem);
            if (!hasHammer && c != VehicleComponent.Battery) return OpResult.Fail("tool", "Repairs need a hammer.");
            if (c == VehicleComponent.Battery && from != null && RadioRules.FullestCarBattery(from) is int swap && swap >= 0)
                return SwapBattery(v, from, swap);
            ItemAmount[] cost = RepairCost(c);
            if (from == null || !from.TryConsume(cost))
            {
                var parts = new System.Collections.Generic.List<string>();
                foreach (ItemAmount m in from?.Missing(cost) ?? new System.Collections.Generic.List<ItemAmount>(cost)) parts.Add(Names.Counted(m.Quantity, from?.Catalog.NameOf(m.ItemId) ?? m.ItemId));
                return OpResult.Fail("materials", "Repair needs " + string.Join(", ", parts) + ".");
            }
            switch (c)
            {
                case VehicleComponent.Engine: v.Engine = Math.Min(100f, v.Engine + 40f * skill); break;
                case VehicleComponent.Body: v.Body = Math.Min(100f, v.Body + 35f * skill); DentRules.Hammer(v); break;
                case VehicleComponent.Tyres: v.Tyres = Math.Min(100f, v.Tyres + 50f * skill); break;
                default: v.Battery = 100f; break;
            }
            return OpResult.Success($"Repaired the {VehicleWords.Part(c)} ({Condition(v, c):0}%).");
        }

        /// <summary>
        /// Swaps the car battery in <paramref name="slot"/> into the vehicle: it takes the battery's charge, and its old battery
        /// comes out into <paramref name="bag"/> holding the vehicle's old charge.
        /// </summary>
        private static OpResult SwapBattery(VehicleState v, Inventory bag, int slot)
        {
            ItemStack fresh = bag.GetSlot(slot);
            float charge = RadioRules.Charge(fresh);
            float old = v.Battery;
            ItemState was = (fresh.State ?? ItemState.Default).WithSpent(Math.Min(1f, Math.Max(0f, 1f - old / 100f)));
            bag.SetSlotRaw(slot, fresh.WithState(was));
            v.Battery = charge;
            return OpResult.Success($"You swap the battery: it takes one at {charge:0}%, and its old one ({old:0}%) is in your {(slot < bag.SlotCount ? "backpack" : "bag")}.");
        }

        /// <summary>
        /// Damage from a hit at <paramref name="speed"/> m/s: the body takes most, the engine some once the body is weak.
        /// <paramref name="damageFactor"/> is what the fitted suspension lets through (<see cref="VehicleFitRules.CrashFactor"/>).
        /// </summary>
        public static void Crash(VehicleState v, float speed, float damageFactor = 1f)
        {
            if (speed < 4f) return;
            float dmg = (speed - 4f) * 2.2f * damageFactor;
            v.Body = Math.Max(0f, v.Body - dmg);
            if (v.Body < 40f) v.Engine = Math.Max(0f, v.Engine - dmg * 0.5f);
            if (v.Engine < 10f) v.EngineOn = false;
        }

        public static string Name(VehicleState v, VehicleDefinition def) => string.IsNullOrEmpty(v.LockId) ? "this " + VehicleWords.Noun(def) : AddressWords.Shown(v.LockId);

        /// <summary>One line of condition for prompts and the inspect window (the tank as fitted when <paramref name="items"/> is given).</summary>
        public static string Summary(VehicleState v, VehicleDefinition def, ItemCatalog items = null) =>
            $"fuel {v.Fuel:0}/{(items != null ? VehicleFitRules.FuelCapacity(v, def, items) : def.FuelCapacity):0} L · engine {v.Engine:0}% · body {v.Body:0}% · tires {v.Tyres:0}% · battery {v.Battery:0}%";
    }
}
