namespace Afterfall.Domain.World
{
    /// <summary>When the city's power and water fail for good (only in a game with an outbreak).</summary>
    public enum MainsEnd
    {
        /// <summary>Each district goes dark some hours after it falls, and its taps run dry one to three days later.</summary>
        AfterTheFall,

        /// <summary>Both were off before the survivor woke up. A place that holds out keeps them.</summary>
        FromTheStart,

        /// <summary>Two weeks later than normal.</summary>
        WeeksLater,

        /// <summary>The power fails now and then while a district falls, and always comes back. The water never stops.</summary>
        Never
    }

    public sealed partial class GameSettings
    {
        /// <summary>When power and water fail. Saves from before the choice existed keep the normal time.</summary>
        public MainsEnd Mains { get; set; } = MainsEnd.AfterTheFall;
    }
}
