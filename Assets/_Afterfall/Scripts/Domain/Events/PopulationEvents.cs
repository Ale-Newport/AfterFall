using Afterfall.Core;

namespace Afterfall.Domain.Events
{
    /// <summary>An infected has found prey and calls the others around it.</summary>
    public sealed class InfectedMoaned : IGameEvent
    {
        public InfectedMoaned(EntityId zombieId, Vec3 position)
        {
            ZombieId = zombieId;
            Position = position;
        }

        public EntityId ZombieId { get; }
        public Vec3 Position { get; }
        public override string ToString() => $"InfectedMoaned {ZombieId}";
    }
}
