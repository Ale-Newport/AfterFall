using Afterfall.Core;

namespace Afterfall.Domain.Outbreak
{
    /// <summary>The power or the water of the district the survivor is in went off or came back.</summary>
    public sealed class MainsChanged : IGameEvent
    {
        public MainsChanged(string placeId, string name, bool water, bool on, bool forGood)
        {
            PlaceId = placeId;
            Name = name;
            Water = water;
            On = on;
            ForGood = forGood;
        }

        public string PlaceId { get; }
        public string Name { get; }

        /// <summary>The water; otherwise the power.</summary>
        public bool Water { get; }
        public bool On { get; }

        /// <summary>It will not come back.</summary>
        public bool ForGood { get; }
        public override string ToString() => $"MainsChanged {Name} {(Water ? "water" : "power")} {(On ? "on" : "off")}";
    }
}
