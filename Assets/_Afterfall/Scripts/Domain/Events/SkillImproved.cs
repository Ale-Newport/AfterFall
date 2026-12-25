using Afterfall.Core;

namespace Afterfall.Domain.Events
{
    /// <summary>The survivor reached a new level in a skill (<see cref="Survival.SkillIds"/>).</summary>
    public sealed class SkillImproved : IGameEvent
    {
        public SkillImproved(string skill, int level)
        {
            Skill = skill;
            Level = level;
        }

        public string Skill { get; }
        public int Level { get; }
        public override string ToString() => $"SkillImproved {Skill} {Level}";
    }
}
