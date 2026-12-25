using System.Collections.Generic;
using Afterfall.Domain.Items;

namespace Afterfall.Persistence
{
    public sealed partial class PlayerDto
    {
        /// <summary>Who the survivor is (absent while nothing is known about them, and in saves from before skills).</summary>
        public CharacterDto Character { get; set; }
    }

    /// <summary>Name, occupation, traits, practice by skill id, and the books put down before their end.</summary>
    public sealed class CharacterDto
    {
        public string Name { get; set; }
        public string Occupation { get; set; }
        public List<string> Traits { get; set; }
        public SortedDictionary<string, float> Skills { get; set; }
        public List<ReadingState> HalfRead { get; set; }
    }
}
