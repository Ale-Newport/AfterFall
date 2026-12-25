using System;
using Afterfall.Core;
using Afterfall.Domain.Audio;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>
    /// The radio in a vehicle. It plays off the battery: with the engine running that costs nothing, without it a night of
    /// music leaves the starter without strength. In the quiet of a parked car it is also heard outside.
    /// </summary>
    public static class CarRadio
    {
        /// <summary>Battery points a game hour with the engine off.</summary>
        public const float DrainPerHour = 1.1f;

        /// <summary>Below this charge it does not play (%).</summary>
        public const float LeastCharge = 3f;

        /// <summary>How far it draws infected with the engine off (m); a running engine is louder.</summary>
        public const float NoiseRadius = 14f;

        /// <summary>A quad bike has none.</summary>
        public static bool Has(VehicleDefinition def) => def != null && def.Category != VehicleCategory.Atv;

        /// <summary>The next position of the knob: off, then every station, then off again.</summary>
        public static OpResult Turn(VehicleState v, VehicleDefinition def)
        {
            if (!Has(def)) return OpResult.Fail("no_radio", "This one has no radio.");
            if (v.RadioStation == 0 && v.Battery < LeastCharge && !v.EngineOn) return OpResult.Fail("flat", "The radio stays dark: the battery is flat.");
            v.RadioStation = v.RadioStation >= RadioStations.All.Length ? 0 : v.RadioStation + 1;
            return OpResult.Success(v.RadioStation == 0 ? "Radio off." : "Radio: " + RadioStations.All[v.RadioStation - 1].Dial + ".");
        }

        /// <summary>Runs the radio off the battery for some game hours. Returns true if it went dark.</summary>
        public static bool Drain(VehicleState v, double hours)
        {
            if (v.RadioStation == 0 || v.EngineOn) return false;
            v.Battery = Math.Max(0f, v.Battery - (float)(DrainPerHour * hours));
            if (v.Battery >= LeastCharge) return false;
            v.RadioStation = 0;
            return true;
        }
    }
}
