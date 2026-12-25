namespace Afterfall.Domain.World
{
    public sealed partial class PlayerState
    {
        /// <summary>Degrees the last shots have thrown the aim off, as it was at <see cref="GunBloomAt"/>; it settles from then on.</summary>
        public float GunBloom { get; set; }

        /// <summary>Game time of the last shot.</summary>
        public double GunBloomAt { get; set; }
    }
}
