using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    public sealed partial class GameSettings
    {
        /// <summary>The story of the fall on Kessel Coast. Saves written before it existed load as Off.</summary>
        public OutbreakMode Outbreak { get; set; } = OutbreakMode.Off;

        /// <summary>How fast the districts fall: 0.5 slow, 1 normal, 2 fast.</summary>
        public float OutbreakPace { get; set; } = 1f;
    }
}
