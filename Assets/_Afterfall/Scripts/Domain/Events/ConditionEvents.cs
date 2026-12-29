using Afterfall.Core;

namespace Afterfall.Domain.Events
{
    /// <summary>The survivor woke up: why, whether something disturbed them, and how long they slept (game hours).</summary>
    public sealed class SurvivorWoke : IGameEvent
    {
        public SurvivorWoke(string reason, bool disturbed, double hours)
        {
            Reason = reason;
            Disturbed = disturbed;
            Hours = hours;
        }

        public string Reason { get; }
        public bool Disturbed { get; }
        public double Hours { get; }
        public override string ToString() => $"SurvivorWoke after {Hours:0.0} h: {Reason}";
    }

    /// <summary>The survivor came down hard: from how high (m) and the health it cost.</summary>
    public sealed class SurvivorFell : IGameEvent
    {
        public SurvivorFell(float metres, float damage, bool brokeLeg)
        {
            Metres = metres;
            Damage = damage;
            BrokeLeg = brokeLeg;
        }

        public float Metres { get; }
        public float Damage { get; }
        public bool BrokeLeg { get; }
        public override string ToString() => $"SurvivorFell {Metres:0.0} m, {Damage:0} damage";
    }

    /// <summary>The survivor died with the infection and rose again: the infected they became carries their belongings.</summary>
    public sealed class SurvivorTurned : IGameEvent
    {
        public SurvivorTurned(EntityId zombieId, Vec3 position)
        {
            ZombieId = zombieId;
            Position = position;
        }

        public EntityId ZombieId { get; }
        public Vec3 Position { get; }
        public override string ToString() => $"SurvivorTurned {ZombieId}";
    }

    /// <summary>An infected was put somewhere else at once; its body, which otherwise tells where it is, has to follow.</summary>
    public sealed class InfectedPlaced : IGameEvent
    {
        public InfectedPlaced(EntityId zombieId, Vec3 position)
        {
            ZombieId = zombieId;
            Position = position;
        }

        public EntityId ZombieId { get; }
        public Vec3 Position { get; }
        public override string ToString() => $"InfectedPlaced {ZombieId}";
    }

    /// <summary>An infected's blow or bite has landed on somebody of the living, other than the survivor.</summary>
    public sealed class PersonStruck : IGameEvent
    {
        public PersonStruck(Vec3 position, Vec3 from, float amount, bool down)
        {
            Position = position;
            From = from;
            Amount = amount;
            Down = down;
        }

        /// <summary>Where they stood (their feet) and where the blow came from.</summary>
        public Vec3 Position { get; }

        public Vec3 From { get; }
        public float Amount { get; }

        /// <summary>It was their last.</summary>
        public bool Down { get; }

        public override string ToString() => $"PersonStruck {Amount:0.#}{(Down ? " down" : "")}";
    }

    /// <summary>One of the settlement died.</summary>
    public sealed class ColonistDown : IGameEvent
    {
        public ColonistDown(EntityId colonistId, string name)
        {
            ColonistId = colonistId;
            Name = name;
        }

        public EntityId ColonistId { get; }
        public string Name { get; }
        public override string ToString() => $"ColonistDown {Name}";
    }
}
