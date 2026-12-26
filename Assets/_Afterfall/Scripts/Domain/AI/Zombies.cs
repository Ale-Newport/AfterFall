using Afterfall.Core;

namespace Afterfall.Domain.AI
{
    public enum ZombieMode
    {
        Idle,
        Wander,
        Investigate,
        Chase,
        Attack,
        Search,
        Dead
    }

    /// <summary>Tunable behaviour profile. Only the Wanderer is used in the prototype.</summary>
    public sealed class ZombieArchetype
    {
        public string Id { get; set; } = "wanderer";
        public string Name { get; set; } = "Wanderer";
        public float MaxHealth { get; set; } = 60f;
        public float WalkSpeed { get; set; } = 0.9f;
        public float InvestigateSpeed { get; set; } = 1.4f;
        public float ChaseSpeed { get; set; } = 3.1f;
        public float SightRange { get; set; } = 22f;
        public float SightFovDegrees { get; set; } = 130f;

        /// <summary>Within this distance the target is sensed regardless of facing.</summary>
        public float ProximitySense { get; set; } = 2.5f;

        public float HearingMultiplier { get; set; } = 1f;
        public float AttackRange { get; set; } = 1.7f;
        public float AttackDamage { get; set; } = 12f;
        public float AttackCooldown { get; set; } = 1.6f;

        /// <summary>Seconds from the arms going up to the blow landing.</summary>
        public float AttackWindup { get; set; } = 0.5f;

        /// <summary>How firmly it stands: the lower, the more easily a blow staggers it.</summary>
        public float Poise { get; set; } = 1f;

        public float LoseTargetSeconds { get; set; } = 5f;
        public float SearchSeconds { get; set; } = 12f;
        public float WanderRadius { get; set; } = 14f;

        /// <summary>The loot table of what one of these wears and carries, found on its body ("" for plain clothes).</summary>
        public string Gear { get; set; } = "";

        /// <summary>It drags itself along the ground: low, never knocked down, and stamped on where it is.</summary>
        public bool Crawls { get; set; }

        /// <summary>Swollen with gas: its body bursts a moment after it has fallen (<see cref="GasCloud"/>).</summary>
        public bool Bursts { get; set; }

        /// <summary>It keeps its distance and calls the others.</summary>
        public bool Screams { get; set; }

        /// <summary>The share of a blow that the vest and the helmet take (<see cref="ZombieSystem.Guard"/>).</summary>
        public float BodyArmour { get; set; }

        public float HeadArmour { get; set; }

        /// <summary>What the survivor makes of the first one they meet ("" for those everybody knows).</summary>
        public string Hint { get; set; } = "";

        public static ZombieArchetype Wanderer() => new ZombieArchetype();
    }

    public sealed partial class ZombieState
    {
        public EntityId Id { get; set; }
        public string Archetype { get; set; } = "wanderer";
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public float Health { get; set; }
        public ZombieMode Mode { get; set; } = ZombieMode.Idle;
        public Vec3 Home { get; set; }
        public Vec3 MoveTarget { get; set; }
        public Vec3 LastKnownTarget { get; set; }
        public float ModeTime { get; set; }
        public float TimeSinceSeen { get; set; } = 999f;

        /// <summary>Seconds until it can strike again; below 0, how long it has been waiting for its turn (<see cref="ZombiePerception.NoRoom"/>).</summary>
        public float AttackCooldown { get; set; }
        public float IdleTimer { get; set; }

        /// <summary>Seconds since death (corpse cleanup).</summary>
        public float DeadTime { get; set; }

        /// <summary>Player structure this zombie is currently battering (transient).</summary>
        public EntityId BreachTarget { get; set; }

        /// <summary>Seconds without meaningful progress toward its goal (transient).</summary>
        public float StallTime { get; set; }

        public float LastGoalDistance { get; set; } = -1f;

        public bool IsDead => Mode == ZombieMode.Dead;
    }

    /// <summary>What a zombie perceived this tick (computed by the perception provider).</summary>
    public struct ZombiePerception
    {
        public bool TargetVisible;
        public bool TargetAlive;
        public Vec3 TargetPosition;
        public float TargetDistance;
        public bool HeardNoise;
        public Vec3 NoisePosition;

        /// <summary>Enough others are striking at the same prey: it waits for its turn with its arms down.</summary>
        public bool NoRoom;

        /// <summary>The navigation layer could not find a path to the current destination.</summary>
        public bool PathFailed;

        /// <summary>The zombie is within arrival distance of its current destination.</summary>
        public bool ReachedDestination;
    }

    /// <summary>Brain output consumed by the movement layer.</summary>
    public struct ZombieDecision
    {
        public bool Move;
        public Vec3 Destination;
        public float Speed;
        public bool Attack;

        /// <summary>The blow goes at a door, a wall or a window (<see cref="FacePosition"/>) and not at somebody.</summary>
        public bool Breaks;

        public bool FaceTarget;
        public Vec3 FacePosition;
    }
}
