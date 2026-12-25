using System;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Survival;

namespace Afterfall.Services
{
    /// <summary>
    /// Where the larger gameplay areas plug into the session. Each area lives in its own
    /// <c>GameSession.&lt;Area&gt;.cs</c> and implements the hooks it needs; an unimplemented hook compiles to nothing.
    /// </summary>
    public sealed partial class GameSession
    {
        // Built in this order, after every older system and before the saved tick phases are restored.
        partial void CreateOutbreak();
        partial void CreatePopulation();
        partial void CreateCombat();
        partial void CreateSkills();
        partial void CreateCondition();
        partial void CreateScavenging();
        partial void CreateCorpses();
        partial void CreateMains();
        partial void CreateCityEvents();
        partial void CreateWindows();

        private void CreateAreas()
        {
            Scheduler.SystemFailed += (entry, ex) => Events.Publish(new SystemFailed(entry.System.Name, ex, entry.Failures));
            CreateOutbreak();
            CreatePopulation();
            CreateCombat();
            CreateSkills();
            CreateCondition();
            CreateScavenging();
            CreateCorpses();
            CreateMains();
            CreateCityEvents();
            CreateWindows();
        }

        // Ten times a second while the survivor is alive (PlayerSystem).
        partial void TickCombat(double dt);
        partial void TickSkills(double dt);
        partial void TickCondition(double dt);
        partial void TickScavenging(double dt);
        partial void TickWindows(double dt);

        internal void TickAreas(double dt)
        {
            TickCombat(dt);
            TickSkills(dt);
            TickCondition(dt);
            TickScavenging(dt);
            TickWindows(dt);
        }

        // ------------------------------------------------------------------ what skills, traits and condition change

        partial void SkillModifier(string name, ref float factor);
        partial void ConditionModifier(string name, ref float factor);
        partial void SkillBonus(string name, ref float bonus);
        partial void ConditionBonus(string name, ref float bonus);

        /// <summary>The product of everything that scales <paramref name="name"/> (see <see cref="Mod"/>); 1 when nothing does.</summary>
        public float Modifier(string name)
        {
            float factor = 1f;
            SkillModifier(name, ref factor);
            ConditionModifier(name, ref factor);
            return Math.Max(0f, factor);
        }

        /// <summary>The sum of everything added to <paramref name="name"/> (see <see cref="Mod"/>); 0 when nothing is.</summary>
        public float Bonus(string name)
        {
            float bonus = 0f;
            SkillBonus(name, ref bonus);
            ConditionBonus(name, ref bonus);
            return bonus;
        }

        partial void GainSkill(string skill, float amount);
        partial void ReadSkill(string skill, ref int level);

        /// <summary>The survivor did something that trains <paramref name="skill"/> (<see cref="SkillIds"/>). Call it from player commands only.</summary>
        public void Practise(string skill, float amount)
        {
            if (amount > 0f) GainSkill(skill, amount);
        }

        /// <summary>The survivor's level in a skill, 0 to 10.</summary>
        public int SkillLevel(string skill)
        {
            int level = 0;
            ReadSkill(skill, ref level);
            return level;
        }

        partial void OutbreakIntensity(Vec3 at, ref float intensity);

        /// <summary>How much of a place's full infected population is out (0 none, 1 all of it); 1 without an outbreak story.</summary>
        public float InfectedIntensity(Vec3 at)
        {
            float intensity = 1f;
            OutbreakIntensity(at, ref intensity);
            return Math.Max(0f, Math.Min(1f, intensity));
        }

        partial void FeelStress(float amount);

        /// <summary>Something that weighs on the survivor's mind (positive) or eases it (negative), 0..100 scale.</summary>
        public void Stress(float amount) => FeelStress(amount);
    }
}
