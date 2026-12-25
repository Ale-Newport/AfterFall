namespace Afterfall.Domain.World
{
    /// <summary>How often something happens in the city that nobody asked for (only in a game with an outbreak).</summary>
    public enum CityEventRate
    {
        /// <summary>About every six hours of the game.</summary>
        Normal,

        /// <summary>Once or twice a day.</summary>
        Rare,

        /// <summary>Never, except from the creative panel.</summary>
        Off
    }

    public sealed partial class GameSettings
    {
        /// <summary>Helicopters, sirens, shots, bells and fires. Saves from before the choice existed get the normal rate.</summary>
        public CityEventRate CityEvents { get; set; } = CityEventRate.Normal;
    }
}
