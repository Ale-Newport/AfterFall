using Afterfall.Core;

namespace Afterfall.Domain.Events
{
    /// <summary>The survivor coughs in smoke or gas: whoever is near hears it, the player as well as the infected.</summary>
    public sealed class SurvivorCoughs : IGameEvent
    {
        public SurvivorCoughs(Vec3 position)
        {
            Position = position;
        }

        public Vec3 Position { get; }

        public override string ToString() => "SurvivorCoughs";
    }
}
