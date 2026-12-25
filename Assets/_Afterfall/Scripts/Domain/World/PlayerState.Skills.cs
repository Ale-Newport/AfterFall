using Afterfall.Domain.Survival;

namespace Afterfall.Domain.World
{
    public sealed partial class PlayerState
    {
        /// <summary>Who the survivor is: name, occupation, traits and skills. Blank in older saves, which changes nothing.</summary>
        public CharacterState Character { get; } = new CharacterState();
    }
}
