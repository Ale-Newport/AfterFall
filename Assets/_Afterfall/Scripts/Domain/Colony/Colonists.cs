using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;

namespace Afterfall.Domain.Colony
{
    public enum JobType
    {
        Haul,
        Build,
        Eat,
        Rest,
        Farm,

        /// <summary>Personal need: go and stand by a fire (or a sheltered bed) until warm again.</summary>
        WarmUp,

        /// <summary>Cut, mine or pick a resource node inside a work zone (fetching a tool from storage first if needed).</summary>
        Gather,

        /// <summary>
        /// Profession, not a board job: a guard who sees infected near the settlement goes for them and
        /// fights instead of fleeing (off unless set; a badly hurt guard still runs).
        /// </summary>
        Guard,

        /// <summary>Profession: repair your damaged buildings with materials from storage (off unless set).</summary>
        Mechanic,

        /// <summary>Profession: treat the wounded (colonists, and the survivor near the settlement) with bandages and medkits from storage (off unless set).</summary>
        Medic
    }

    public enum FarmAction
    {
        Plant,
        Water,
        Harvest
    }

    public enum JobState
    {
        Open,
        Claimed,
        Completed,
        Failed
    }

    /// <summary>Priority buckets (lower runs first).</summary>
    public static class JobPriority
    {
        public const int Emergency = 0;
        public const int Survival = 1;
        public const int Safety = 2;
        public const int Productive = 3;
        public const int Optional = 4;
    }

    public enum HaulStage
    {
        ToSource,
        ToDestination
    }

    /// <summary>
    /// A unit of work on the job board. Hauls hold a reservation at the source (items) and at
    /// the destination (capacity, or a blueprint delivery quota) from claim until completion;
    /// failures release them and record why.
    /// </summary>
    public sealed class Job
    {
        public EntityId Id { get; set; }
        public JobType Type { get; set; }
        public int Priority { get; set; } = JobPriority.Productive;
        public JobState State { get; set; } = JobState.Open;
        public EntityId AssigneeId { get; set; }
        public string Description { get; set; } = "";
        public string FailureReason { get; set; } = "";
        public double CreatedAt { get; set; }

        /// <summary>Build: the blueprint. Haul: the destination structure. Rest: the bed.</summary>
        public EntityId TargetStructure { get; set; }

        // Haul data
        public EntityId SourceInventory { get; set; }
        public EntityId DestinationInventory { get; set; }
        public string ItemId { get; set; } = "";
        public int Quantity { get; set; }
        public HaulStage Stage { get; set; }
        public ReservationToken SourceToken { get; set; }
        public ReservationToken DestinationToken { get; set; }

        /// <summary>True when the destination is a blueprint (materials are delivered, not stored).</summary>
        public bool DeliverToBlueprint { get; set; }

        /// <summary>Farm jobs: what to do at the planter bed.</summary>
        public FarmAction Farm { get; set; }

        /// <summary>Gather jobs: the resource node to work, seconds of work toward the next harvest, and harvests done.</summary>
        public EntityId TargetNode { get; set; }

        public float Progress { get; set; }
        public int Harvests { get; set; }

        /// <summary>Medic jobs: the colonist being treated; none means the survivor.</summary>
        public EntityId Patient { get; set; }

        public bool IsActive => State == JobState.Open || State == JobState.Claimed;
    }

    /// <summary>Per-colonist work settings: which job types they do and how eagerly (0 = never, 1 highest … 4 lowest).</summary>
    public sealed class WorkSettings
    {
        public Dictionary<JobType, int> Priorities { get; } = new Dictionary<JobType, int>
        {
            [JobType.Haul] = 3,
            [JobType.Build] = 3,
            [JobType.Farm] = 3,
            [JobType.Gather] = 3
        };

        public int PriorityFor(JobType t) => Priorities.TryGetValue(t, out int p) ? p : 0;
    }

    public enum ColonistActivity
    {
        Idle,
        Moving,
        Working,
        Eating,
        Resting,
        Down
    }

    public sealed class ColonistState
    {
        public EntityId Id { get; set; }
        public string Name { get; set; } = "";
        public bool Recruited { get; set; }
        public Vec3 Position { get; set; }
        public float Yaw { get; set; }
        public SurvivalState Vitals { get; set; } = new SurvivalState();
        public Inventory Carry { get; set; }
        public Dictionary<JobType, float> Skills { get; } = new Dictionary<JobType, float>();
        public WorkSettings Work { get; set; } = new WorkSettings();
        public EntityId CurrentJob { get; set; }
        public ColonistActivity Activity { get; set; }

        /// <summary>When they died (0 while they live): a moment later their body lies there as any other.</summary>
        public double DiedAt { get; set; }

        /// <summary>What brought them down, and whether they fell on their face: their body lies the same way.</summary>
        public BodyFall Fall { get; set; }

        public bool FellForward { get; set; }
        public string Status { get; set; } = "Waiting for work";
        public EntityId HomeBed { get; set; }

        /// <summary>Seconds until a guard's next blow (not saved).</summary>
        public float GuardCooldown { get; set; }

        /// <summary>Where the colonist is walking to (set by the colony system, executed by the movement adapter).</summary>
        public Vec3 MoveTarget { get; set; }

        public bool HasMoveTarget { get; set; }
        public float Morale { get; set; } = 60f;

        /// <summary>Morale has fallen so low that the colonist refuses work (saved).</summary>
        public bool Striking { get; set; }

        /// <summary>Things that happened and still colour the colonist's mood (saved).</summary>
        public List<MoraleMemory> MoraleMemories { get; } = new List<MoraleMemory>();

        /// <summary>The mood morale is heading for and why, largest reasons first (derived each tick; not saved).</summary>
        public float MoraleTarget { get; set; } = 60f;

        public List<(string Reason, float Points)> MoraleReasons { get; } = new List<(string, float)>();

        /// <summary>The layout survivor this colonist was made from ("" for the valley's first two); keyed survivors are made once.</summary>
        public string SeedKey { get; set; } = "";

        /// <summary>Their body and clothes (<see cref="AI.PersonLook"/>), the same for as long as there is anything left of them (saved).</summary>
        public int Outfit { get; set; }

        /// <summary>An <see cref="Outfit"/> that has yet to be chosen: that of people from a game that kept none, while it is loaded.</summary>
        public const int NoOutfit = -1;

        /// <summary>What a survivor asks for before joining ("" for nothing but a bed), and how many.</summary>
        public string WantsItem { get; set; } = "";

        public int WantsCount { get; set; }

        /// <summary>What the survivor says about themself when you talk to them.</summary>
        public string Story { get; set; } = "";

        /// <summary>
        /// Where a survivor not yet found lives (their hideout: their day goes on around it), or where a
        /// colonist who is leaving is walking to. Set once <see cref="Anchored"/> (saved).
        /// </summary>
        public Vec3 Anchor { get; set; }

        public bool Anchored { get; set; }

        /// <summary>The survivor has heard them answer a ham radio call: they are marked on the map (saved).</summary>
        public bool HeardOnRadio { get; set; }

        /// <summary>Game hours a colonist has refused to work in a row; at <see cref="MoraleRules.LeaveAfterHours"/> they leave (saved).</summary>
        public float MiserableHours { get; set; }

        /// <summary>The colonist has given up on the settlement and is walking away to <see cref="Anchor"/> (saved).</summary>
        public bool Leaving { get; set; }

        /// <summary>Earliest simulation time of the next job assignment (saved so a loaded game assigns on the same beat).</summary>
        public double NextAssignAt { get; set; }

        /// <summary>Temperature the colonist feels where they stand (derived each tick; not saved).</summary>
        public float FeltTemperatureC { get; set; } = 15f;

        /// <summary>Most recent failure reasons for the strategic UI.</summary>
        public List<string> RecentFailures { get; } = new List<string>();

        public float Skill(JobType t) => Skills.TryGetValue(t, out float s) ? s : 1f;

        public void RecordFailure(string reason)
        {
            RecentFailures.Insert(0, reason);
            while (RecentFailures.Count > 5) RecentFailures.RemoveAt(RecentFailures.Count - 1);
        }
    }

    /// <summary>Moves colonists in the world. The game uses NavMesh agents; headless runs move in straight lines.</summary>
    public interface IColonistMovement
    {
        /// <summary>Advances movement toward <see cref="ColonistState.MoveTarget"/>; returns true when within <paramref name="arriveDistance"/>.</summary>
        bool Step(ColonistState c, float speed, float arriveDistance, float dt);

        /// <summary>True when there is no route to <see cref="ColonistState.MoveTarget"/> (the colonist has stalled short of it).</summary>
        bool CannotReach(ColonistState c);

        /// <summary>
        /// True when the colonist can walk where they are (in the game: their body stands on the NavMesh).
        /// Survivors not yet found only go about their day where they can, so nobody walks through walls unseen.
        /// </summary>
        bool CanWalk(ColonistState c);
    }

    /// <summary>For movements that know the walls around a colonist.</summary>
    public interface IColonistRoom
    {
        /// <summary>How far somebody who falls gets straight to <paramref name="place"/>, a step away.</summary>
        Vec3 Towards(ColonistState c, Vec3 place);
    }

    public sealed class DirectColonistMovement : IColonistMovement, IColonistRoom
    {
        public Func<Vec3, float> GroundHeight { get; set; }

        public bool Step(ColonistState c, float speed, float arriveDistance, float dt)
        {
            Vec3 delta = c.MoveTarget - c.Position;
            delta.Y = 0f;
            float dist = delta.Magnitude;
            if (dist <= arriveDistance) return true;
            float step = Math.Min(dist, speed * dt);
            Vec3 next = c.Position + delta.Normalized * step;
            if (GroundHeight != null) next.Y = GroundHeight(next);
            c.Position = next;
            c.Yaw = (float)(Math.Atan2(delta.X, delta.Z) * 180.0 / Math.PI);
            return dist - step <= arriveDistance;
        }

        public bool CannotReach(ColonistState c) => false;

        public bool CanWalk(ColonistState c) => true;

        public Vec3 Towards(ColonistState c, Vec3 place) => place;
    }
}
