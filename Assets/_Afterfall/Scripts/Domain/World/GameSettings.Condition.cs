namespace Afterfall.Domain.World
{
    /// <summary>What the infected pass on. Off keeps every wound an ordinary wound.</summary>
    public enum InfectionMode
    {
        Off,

        /// <summary>A bite carries the infection, and it kills in three days.</summary>
        Bites,

        /// <summary>Bites always carry it; scratches and cuts from the infected sometimes do.</summary>
        BitesAndScratches
    }

    // The survivor's body and mind. Every field defaults to off, so a save from before it existed plays as it did.
    public sealed partial class GameSettings
    {
        /// <summary>The survivor tires over the day and has to sleep. Without it sleeping only passes the time.</summary>
        public bool SleepNeeded { get; set; }

        /// <summary>Panic, pain, stress and boredom weigh on what the survivor does.</summary>
        public bool Nerves { get; set; }

        /// <summary>Whether the infected can pass their infection on to the survivor.</summary>
        public InfectionMode Infection { get; set; }

        /// <summary>A new game's body and mind rules for its difficulty.</summary>
        private GameSettings WithCondition()
        {
            SleepNeeded = true;
            Nerves = true;
            Infection = Preset == DifficultyPreset.Exploration ? InfectionMode.Off : InfectionMode.Bites;
            return this;
        }
    }
}
