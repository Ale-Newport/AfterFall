using Afterfall.Core;

namespace Afterfall.Domain.Events
{
    /// <summary>What has just happened to a window.</summary>
    public enum WindowChange
    {
        Opened,
        Closed,

        /// <summary>The panes were knocked out.</summary>
        Broken,

        /// <summary>The splinters were knocked out of the frame.</summary>
        Cleared,

        /// <summary>Its curtains or blind were drawn or opened.</summary>
        Curtain,

        /// <summary>A plank went up.</summary>
        Boarded,

        /// <summary>Planks were taken off or broken away.</summary>
        Unboarded,

        /// <summary>It took a blow and holds.</summary>
        Struck
    }

    /// <summary>A window of a building was changed.</summary>
    public sealed class WindowChanged : IGameEvent
    {
        public WindowChanged(string key, WindowChange change, Vec3 position)
        {
            Key = key;
            Change = change;
            Position = position;
        }

        public string Key { get; }
        public WindowChange Change { get; }

        /// <summary>The middle of the glass.</summary>
        public Vec3 Position { get; }

        public override string ToString() => $"WindowChanged {Key} {Change}";
    }

    /// <summary>One of the infected has begun to climb through a window.</summary>
    public sealed class InfectedClimbs : IGameEvent
    {
        public InfectedClimbs(EntityId infected, string window)
        {
            Infected = infected;
            Window = window;
        }

        public EntityId Infected { get; }
        public string Window { get; }
        public override string ToString() => $"InfectedClimbs {Infected} {Window}";
    }
}
