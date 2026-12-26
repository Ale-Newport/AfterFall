using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    public sealed partial class WorldState
    {
        /// <summary>
        /// Ground the woodland leaves open: empty in a new world. A world saved before there was any gets it once, round what
        /// its survivor had built (<see cref="WoodlandRules.ClearingsOf"/>), and keeps it.
        /// </summary>
        public List<WoodlandClearing> WoodlandClearings { get; } = new List<WoodlandClearing>();
    }
}
