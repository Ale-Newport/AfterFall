using Afterfall.Domain.Events;
using Afterfall.Domain.Survival;

namespace Afterfall.Presentation
{
    // Skills in the running game: the character window's key, and the quiet word when a skill improves.
    public sealed partial class GameController
    {
        partial void InitializeSkills()
        {
            _subscriptions.Add(Session.Events.Subscribe<SkillImproved>(e =>
            {
                SkillInfo skill = SkillRules.Info(e.Skill);
                if (skill == null) return;
                string change = FirstChange(skill.Id, e.Level);
                Toast($"{skill.Name} {e.Level}{(change.Length > 0 ? " · " + change : "")}", Severity.Info);
                Audio?.Play2D("level_up", 0.35f);
            }));
        }

        /// <summary>The first thing a skill's level changes, in words.</summary>
        private static string FirstChange(string skill, int level)
        {
            foreach (SkillEffect e in SkillRules.Effects)
                if (e.Skill == skill) return ModText.Describe(e.Target, e.At(level), ModText.LabelFor(e));
            return "";
        }

        partial void SkillsKeys()
        {
            if (Input.Character.WasPressedThisFrame()) Ui.ToggleCharacter();
        }
    }
}
