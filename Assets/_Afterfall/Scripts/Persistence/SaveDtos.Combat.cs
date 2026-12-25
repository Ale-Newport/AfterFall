using Afterfall.Core;

namespace Afterfall.Persistence
{
    public sealed partial class ZombieDto
    {
        /// <summary>Its part in a fight; absent while it is in none.</summary>
        public ZombieFightDto Fight { get; set; }
    }

    public sealed class ZombieFightDto
    {
        public float WindUp { get; set; }
        public long Target { get; set; }
        public int Prey { get; set; } = -1;
        public float Stagger { get; set; }
        public float Down { get; set; }
        public float PushX { get; set; }
        public float PushZ { get; set; }
        public int Staggers { get; set; }
        public float StaggerClock { get; set; }
        public float Awareness { get; set; }
    }

    public sealed partial class PlayerDto
    {
        /// <summary>How far the last shots threw the aim off, and when; absent until the first one.</summary>
        public float? GunBloom { get; set; }

        public double? GunBloomAt { get; set; }
    }

    public sealed partial class WorldDto
    {
        /// <summary>State of the random stream of fights; absent in saves from before it existed.</summary>
        public ulong? CombatRngState { get; set; }
    }
}
