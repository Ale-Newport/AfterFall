using Afterfall.Core;
using Afterfall.Domain.AI;

namespace Afterfall.Domain.Events
{
    /// <summary>A blow or a shot landed on an infected (published before <see cref="ZombieKilled"/> when it was the last one).</summary>
    public sealed class InfectedStruck : IGameEvent
    {
        public InfectedStruck(EntityId zombieId, Vec3 position, Vec3 from, float amount, HitImpact impact, bool killed, bool staggered, bool down)
        {
            ZombieId = zombieId;
            Position = position;
            From = from;
            Amount = amount;
            Impact = impact;
            Killed = killed;
            Staggered = staggered;
            Down = down;
        }

        public EntityId ZombieId { get; }

        /// <summary>Where the infected stood (its feet) and where the blow came from.</summary>
        public Vec3 Position { get; }

        public Vec3 From { get; }
        public float Amount { get; }
        public HitImpact Impact { get; }
        public HitKind Kind => Impact.Kind;
        public bool Killed { get; }

        /// <summary>It reels from this blow or one just before it.</summary>
        public bool Staggered { get; }

        /// <summary>It is on the ground (it may have been already).</summary>
        public bool Down { get; }

        public override string ToString() => $"InfectedStruck {ZombieId} {Amount:0.#} {Impact.Kind}{(Killed ? " killed" : Down ? " down" : Staggered ? " staggered" : "")}";
    }
}
