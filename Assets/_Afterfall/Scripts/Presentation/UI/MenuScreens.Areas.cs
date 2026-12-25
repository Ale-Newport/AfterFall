using System;
using System.Collections.Generic;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>One rule of the world the player can choose at New Game, and change later when <see cref="Live"/>.</summary>
    public sealed class WorldOption
    {
        public string Group;
        public string Label;

        /// <summary>One plain sentence on what it changes.</summary>
        public string Hint;

        /// <summary>What each choice is called, in order.</summary>
        public string[] Choices;

        /// <summary>The index in <see cref="Choices"/> that the settings hold now.</summary>
        public Func<GameSettings, int> Read;

        public Action<GameSettings, int> Write;

        /// <summary>Whether changing it in a running game takes effect at once.</summary>
        public bool Live;

        /// <summary>Whether it means anything for this world and mode (null: always).</summary>
        public Func<NewGameSetup, bool> Applies;
    }

    /// <summary>What the New Game screen has chosen so far, and what its sections add to it.</summary>
    public sealed class NewGameSetup
    {
        public DifficultyPreset Preset = DifficultyPreset.Survival;
        public GameMode Mode = GameMode.Survival;

        /// <summary>World version (3 for both the basin and the coast).</summary>
        public int World = 3;

        public bool Coast = true;

        /// <summary>Run in order on the settings before the world is generated.</summary>
        public readonly List<Action<GameSettings>> Settings = new List<Action<GameSettings>>();

        /// <summary>Run in order on the new session before its first tick.</summary>
        public readonly List<Action<GameSession>> Survivor = new List<Action<GameSession>>();

        /// <summary>Every rule offered for this world, in display order.</summary>
        public readonly List<WorldOption> Options = MenuScreens.WorldOptions();

        /// <summary>Each gives the reason the game cannot start yet, or null.</summary>
        public readonly List<Func<string>> Checks = new List<Func<string>>();

        /// <summary>Raised when the difficulty, mode or world changes, so sections can show or hide themselves.</summary>
        public event Action Changed;

        public void Refresh() => Changed?.Invoke();

        public string Problem()
        {
            foreach (Func<string> check in Checks)
            {
                string why = check();
                if (!string.IsNullOrEmpty(why)) return why;
            }
            return null;
        }

        public void Configure(GameSettings settings)
        {
            foreach (Action<GameSettings> a in Settings) a(settings);
        }

        public void Begin(GameSession session)
        {
            foreach (Action<GameSession> a in Survivor) a(session);
        }

        /// <summary>A world seed for a word, the same on every machine and version.</summary>
        public static int SeedOf(string text)
        {
            uint hash = 2166136261;
            foreach (char c in text ?? "") hash = (hash ^ c) * 16777619;
            return (int)(hash & 0x7fffffff);
        }
    }

    public static partial class MenuScreens
    {
        static partial void OutbreakSection(VisualElement column, NewGameSetup setup);
        static partial void SurvivorSection(VisualElement column, NewGameSetup setup);
        static partial void SandboxSection(VisualElement column, NewGameSetup setup);

        // Each area adds the rules it owns.
        static partial void OutbreakOptions(List<WorldOption> options);
        static partial void PopulationOptions(List<WorldOption> options);
        static partial void ConditionOptions(List<WorldOption> options);
        static partial void ScavengingOptions(List<WorldOption> options);
        static partial void SkillsOptions(List<WorldOption> options);

        /// <summary>The rules of the world the areas offer, for New Game and (the live ones) for the pause menu.</summary>
        public static List<WorldOption> WorldOptions()
        {
            var options = new List<WorldOption>();
            OutbreakOptions(options);
            PopulationOptions(options);
            ConditionOptions(options);
            ScavengingOptions(options);
            SkillsOptions(options);
            return options;
        }

        /// <summary>What the areas add to each page of the New Game screen: the world, the survivor and the sandbox.</summary>
        internal static void AddNewGameAreas(VisualElement world, VisualElement survivor, VisualElement sandbox, NewGameSetup setup)
        {
            OutbreakSection(world, setup);
            SurvivorSection(survivor, setup);
            SandboxSection(sandbox, setup);
        }
    }

    public sealed partial class SettingsWindow
    {
        // Each area adds its rows to _body, the page that scrolls.
        partial void CombatSettings(AppSettings s);
        partial void ConditionSettings(AppSettings s);
        partial void ScavengingSettings(AppSettings s);
        partial void SoundSettings(AppSettings s);
        partial void GraphicsSettings(AppSettings s);
        partial void DrivingSettings(AppSettings s);
        partial void RunsSettings(AppSettings s);

        private void AddAreaSettings(AppSettings s)
        {
            GraphicsSettings(s);
            SoundSettings(s);
            CombatSettings(s);
            ConditionSettings(s);
            ScavengingSettings(s);
            DrivingSettings(s);
            RunsSettings(s);
        }
    }
}
