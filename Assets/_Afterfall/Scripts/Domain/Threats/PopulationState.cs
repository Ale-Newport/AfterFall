using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Threats
{
    /// <summary>What has changed in one square of land since the world began.</summary>
    public struct InfectedCell
    {
        /// <summary>
        /// Infected more (or fewer, when negative) than the land holds by itself. Whoever steps out into the world as a body
        /// is taken from here, so a kill is simply never given back.
        /// </summary>
        public int Change;

        /// <summary>Game hour at which the survivor was last near (respawning waits for it).</summary>
        public float SeenHour;
    }

    /// <summary>Why a group of infected is on the move.</summary>
    public enum InfectedGroupKind
    {
        /// <summary>Drawn out of their streets by a loud noise.</summary>
        Drawn,

        /// <summary>A roaming horde.</summary>
        Horde,

        /// <summary>On their way to the survivor's base.</summary>
        Raid
    }

    /// <summary>
    /// Infected moving together. Away from the survivor it is only a number that moves; near the survivor its members step
    /// out of cover as bodies and walk on to the same goal.
    /// </summary>
    public sealed class InfectedGroup
    {
        public int Id { get; set; }
        public InfectedGroupKind Kind { get; set; }
        public Vec3 Position { get; set; }
        public Vec3 Goal { get; set; }

        /// <summary>Members that are not bodies in the world now.</summary>
        public int Count { get; set; }

        /// <summary>Everyone who set out, for warnings.</summary>
        public int Size { get; set; }

        /// <summary>The survivor has been told about it.</summary>
        public bool Warned { get; set; }

        /// <summary>Simulation time before which it stands still (a raid still gathering, a horde resting).</summary>
        public double MovesAt { get; set; }

        /// <summary>Simulation time at which it falls apart into the streets it has reached.</summary>
        public double EndsAt { get; set; }

        /// <summary>Metres per second.</summary>
        public float Speed { get; set; } = 1.2f;
    }

    /// <summary>A loud noise that has emptied the streets around it. Whatever goes on sounding there is the same noise.</summary>
    public sealed class DrawingNoise
    {
        public Vec3 From { get; set; }
        public float Radius { get; set; }

        /// <summary>Simulation time at which it counts as over, unless it is heard again before.</summary>
        public double Until { get; set; }
    }

    /// <summary>
    /// The infected of the whole world as numbers: squares that differ from what the land holds by itself, and the groups on
    /// the move. Only infected near the survivor are bodies (<see cref="Afterfall.Domain.AI.ZombieState"/>).
    /// </summary>
    public sealed class PopulationState
    {
        public PopulationState(int seed)
        {
            Rng = DeterministicRandom.Derive(seed, "population");
        }

        /// <summary>Everything this system draws, in a stream of its own.</summary>
        public DeterministicRandom Rng { get; }

        /// <summary>Changed squares by key (see <see cref="InfectedLand"/>).</summary>
        public Dictionary<long, InfectedCell> Cells { get; } = new Dictionary<long, InfectedCell>();

        public List<InfectedGroup> Groups { get; } = new List<InfectedGroup>();
        public int NextGroupId { get; set; } = 1;

        /// <summary>The bodies already in the world have been taken out of their squares.</summary>
        public bool Adopted { get; set; }

        /// <summary>Whole game hours whose drift has been worked out (-1 before the first).</summary>
        public int DriftedHours { get; set; } = -1;

        /// <summary>Simulation time up to which the groups have moved.</summary>
        public double MovedAt { get; set; } = -1;

        /// <summary>Simulation time of the next roaming horde (negative until the first one is planned).</summary>
        public double NextHordeAt { get; set; } = -1;

        /// <summary>The noises that have emptied streets and may still be going on: each draws only once.</summary>
        public List<DrawingNoise> Noises { get; } = new List<DrawingNoise>();

        /// <summary>Simulation time before which no further group is announced.</summary>
        public double WarnedUntil { get; set; } = -1;

        /// <summary>Day on which the survivor was told that nobody is left to come (0: never).</summary>
        public int QuietNightDay { get; set; }
    }
}

namespace Afterfall.Domain.World
{
    public sealed partial class WorldState
    {
        private Afterfall.Domain.Threats.PopulationState _population;

        /// <summary>The infected of the whole world as numbers per square, and the groups on the move.</summary>
        public Afterfall.Domain.Threats.PopulationState Population => _population ??= new Afterfall.Domain.Threats.PopulationState(Seed);
    }

    /// <summary>What becomes of a cleared street once nobody has been near it for days.</summary>
    public enum InfectedReturn
    {
        /// <summary>A few drift in from outside after about a week.</summary>
        Slow,

        /// <summary>Streets fill again within days.</summary>
        Normal,

        /// <summary>Nobody new ever comes: whoever is dead stays dead.</summary>
        Off
    }

    public sealed partial class GameSettings
    {
        /// <summary>Whether cleared streets fill again with newcomers (see <see cref="InfectedReturn"/>).</summary>
        public InfectedReturn InfectedRespawn { get; set; } = InfectedReturn.Slow;
    }
}

namespace Afterfall.Domain.AI
{
    public sealed partial class ZombieState
    {
        /// <summary>Seconds of simulation it has not thought through yet (distant infected think less often, in longer steps).</summary>
        public float Lag { get; set; }

        /// <summary>Simulation time before which it does not call the others again.</summary>
        public double MoansAt { get; set; }

        /// <summary>The group it belongs to (0: none), and where that group is going.</summary>
        public int Group { get; set; }

        public Vec3 March { get; set; }
    }
}
