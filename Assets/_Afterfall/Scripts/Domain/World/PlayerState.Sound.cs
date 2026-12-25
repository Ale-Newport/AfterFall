namespace Afterfall.Domain.World
{
    // The radio the survivor carries.
    public sealed partial class PlayerState
    {
        /// <summary>The station the carried radio is tuned to, counted from 1 (it starts on the emergency broadcast).</summary>
        public int RadioStation { get; set; } = 1;
    }
}
