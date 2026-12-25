using Afterfall.Core;

namespace Afterfall.Domain.Events
{
    /// <summary>A piece of furniture that was part of a building was taken apart: its view goes.</summary>
    public sealed class FittingRemoved : IGameEvent
    {
        public FittingRemoved(string key)
        {
            Key = key;
        }

        public string Key { get; }
        public override string ToString() => $"FittingRemoved {Key}";
    }

    /// <summary>Planks went up on a door, came off or were broken away (<see cref="Planks"/> are left).</summary>
    public sealed class DoorBoarded : IGameEvent
    {
        public DoorBoarded(EntityId door, int planks)
        {
            Door = door;
            Planks = planks;
        }

        public EntityId Door { get; }
        public int Planks { get; }
        public override string ToString() => $"DoorBoarded {Door} {Planks}";
    }

    /// <summary>A locked door was broken open.</summary>
    public sealed class DoorForced : IGameEvent
    {
        public DoorForced(EntityId door)
        {
            Door = door;
        }

        public EntityId Door { get; }
        public override string ToString() => $"DoorForced {Door}";
    }

    /// <summary>A building's alarm started ringing.</summary>
    public sealed class AlarmRinging : IGameEvent
    {
        public AlarmRinging(string key, Vec3 position)
        {
            Key = key;
            Position = position;
        }

        public string Key { get; }
        public Vec3 Position { get; }
        public override string ToString() => $"AlarmRinging {Key}";
    }

    /// <summary>An objective in the journal was met.</summary>
    public sealed class ObjectiveMet : IGameEvent
    {
        public ObjectiveMet(string id, string text)
        {
            Id = id;
            Text = text;
        }

        public string Id { get; }
        public string Text { get; }
        public override string ToString() => $"ObjectiveMet {Id}";
    }
}
