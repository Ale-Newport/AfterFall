using Afterfall.Core;

namespace Afterfall.Domain.Events
{
    /// <summary>A screaming infected draws breath (<see cref="Out"/> false) or screams (true).</summary>
    public sealed class InfectedScreamed : IGameEvent
    {
        public InfectedScreamed(EntityId id, Vec3 position, bool isOut)
        {
            Id = id;
            Position = position;
            Out = isOut;
        }

        public EntityId Id { get; }
        public Vec3 Position { get; }
        public bool Out { get; }

        public override string ToString() => $"InfectedScreamed {Id}{(Out ? "" : " draws breath")}";
    }

    /// <summary>A bloated body lies there and swells: it is about to burst.</summary>
    public sealed class BodySwells : IGameEvent
    {
        public BodySwells(EntityId id, Vec3 position)
        {
            Id = id;
            Position = position;
        }

        public EntityId Id { get; }
        public Vec3 Position { get; }

        public override string ToString() => $"BodySwells {Id}";
    }

    /// <summary>It has burst, and its gas hangs there.</summary>
    public sealed class BodyBurst : IGameEvent
    {
        public BodyBurst(Vec3 position, float radius)
        {
            Position = position;
            Radius = radius;
        }

        public Vec3 Position { get; }
        public float Radius { get; }

        public override string ToString() => $"BodyBurst {Position}";
    }
}
