using System;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>What a vehicle, its cargo space and the thing that closes it are called in a sentence.</summary>
    public static class VehicleWords
    {
        /// <summary>The kind in the middle of a sentence: "cargo van", "SUV".</summary>
        public static string Noun(VehicleDefinition def) => Names.Common(def.Name);

        public static string Enter(VehicleDefinition def) => def.Category == VehicleCategory.Atv ? "get on" : "get into";

        public static string Exit(VehicleDefinition def) => def.Category == VehicleCategory.Atv ? "get off" : "get out";

        /// <summary>"A hatchback", "An ambulance"; in the middle of a sentence without the capital.</summary>
        public static string A(VehicleDefinition def, bool starts = true)
        {
            string words = Names.Article(def.Name);
            return starts ? char.ToUpperInvariant(words[0]) + words.Substring(1) : words;
        }

        public static string WithArticle(string noun) => (noun.Length > 0 && "aeiou".IndexOf(char.ToLowerInvariant(noun[0])) >= 0 ? "an " : "a ") + noun;

        /// <summary>What the button for the lock says, by the key in the backpack: a car with its key in the ignition is not one without a key.</summary>
        public static string LockChoice(VehicleState v, VehicleDefinition def, bool hasKey) =>
            def.Doors == 0 ? "No doors to lock" : hasKey ? (v.Locked ? "Unlock with the key" : "Lock with the key")
            : v.Locked ? (v.KeyInIgnition ? "Locked, with the key in the ignition" : "Locked, and you have no key") : v.KeyInIgnition ? "The key is in the ignition: nothing to lock it with" : "No key to lock it with";

        /// <summary>A part of a vehicle: "engine", "tires".</summary>
        public static string Part(VehicleComponent c) => c == VehicleComponent.Tyres ? "tires" : c.ToString().ToLowerInvariant();

        /// <summary>The space for cargo: trunk, bed, rack, or the name its definition gives it.</summary>
        public static string Cargo(VehicleDefinition def) =>
            !string.IsNullOrEmpty(def.CargoName) ? def.CargoName : def.Cargo == VehicleCargo.Rack ? "rack" : def.Cargo == VehicleCargo.Bed ? "bed" : "trunk";

        /// <summary>What closes that space.</summary>
        public static string TrunkDoor(VehicleDefinition def) =>
            def.Cargo == VehicleCargo.Bed || def.TrunkDoor == Vehicles.TrunkDoor.Hatch ? "tailgate" : def.TrunkDoor == Vehicles.TrunkDoor.Doors ? "rear doors" : "trunk";

        /// <summary>"lift the trunk lid", "drop the tailgate", "open the rear doors".</summary>
        public static string OpenTrunk(VehicleDefinition def) =>
            def.Cargo == VehicleCargo.Bed ? "drop the tailgate" : def.TrunkDoor == Vehicles.TrunkDoor.Hatch ? "lift the tailgate" : def.TrunkDoor == Vehicles.TrunkDoor.Doors ? "open the rear doors" : "lift the trunk lid";

        public static string ShutTrunk(VehicleDefinition def) =>
            def.Cargo == VehicleCargo.Bed ? "raise the tailgate" : def.TrunkDoor == Vehicles.TrunkDoor.Hatch ? "pull the tailgate shut" : def.TrunkDoor == Vehicles.TrunkDoor.Doors ? "shut the rear doors" : "shut the trunk";
    }
}
