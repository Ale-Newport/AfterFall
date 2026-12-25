using Afterfall.Core;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>Something heard in the street: people and cars react through <c>NoiseBoard</c>, the player through this.</summary>
    public sealed class StreetSound : IGameEvent
    {
        public const string Scream = "scream", Crowd = "crowd_panic", Horn = "horn";

        public StreetSound(string clip, Vec3 at)
        {
            Clip = clip;
            At = at;
        }

        public string Clip { get; }
        public Vec3 At { get; }
        public override string ToString() => $"StreetSound {Clip} at {At}";
    }
}
