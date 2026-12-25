namespace Afterfall.Domain.World
{
    public sealed partial class GameSettings
    {
        /// <summary>Multiplier on everything the survivor learns by doing or reading.</summary>
        public float XpRate { get; set; } = 1f;
    }
}
