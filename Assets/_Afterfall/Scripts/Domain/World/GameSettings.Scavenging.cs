namespace Afterfall.Domain.World
{
    // Scavenging rules of a game. Absent from older saves, which keep playing as they did.
    public sealed partial class GameSettings
    {
        /// <summary>Taking things from a container costs time and a little noise, by weight.</summary>
        public bool TimedLooting { get; set; }

        /// <summary>Some front doors on the coast are locked; without this every front door is open.</summary>
        public bool LockedHouses { get; set; }
    }
}
