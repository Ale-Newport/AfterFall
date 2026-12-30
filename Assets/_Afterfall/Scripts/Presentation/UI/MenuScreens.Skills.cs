using System;
using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The Sandbox page of the New Game screen, and the base rules every world has.
    public static partial class MenuScreens
    {
        /// <summary>The settings a new game would start with from its difficulty, mode and world alone.</summary>
        internal static GameSettings PresetSettings(NewGameSetup setup)
        {
            GameSettings s = GameSettings.FromPreset(setup.Preset);
            s.Mode = setup.Mode;
            s.WorldVersion = setup.World;
            if (setup.World == 3)
            {
                s.BasinParcelRevision = WorldGenerator.CurrentBasinParcelRevision;
                s.BasinContent = setup.Coast ? GameSettings.FurnishedCoastContent : GameSettings.ContentForRevision(s.BasinParcelRevision);
            }
            return s;
        }

        static partial void SandboxSection(VisualElement column, NewGameSetup setup)
        {
            // Only what the player changed is kept, so another difficulty still sets everything else.
            var picked = new Dictionary<WorldOption, int>();
            void Apply(GameSettings s)
            {
                foreach (WorldOption o in setup.Options)
                    if (picked.TryGetValue(o, out int choice) && (o.Applies == null || o.Applies(setup))) o.Write(s, choice);
            }
            GameSettings Now()
            {
                GameSettings s = PresetSettings(setup);
                Apply(s);
                return s;
            }

            var head = column.Put(UiKit.Div("row"));
            Label about = head.Put(UiKit.Text("", "wrap", "grow"));
            about.style.flexShrink = 1;
            WorldOptionList list = null;
            Button reset = null;
            reset = head.Put(UiKit.Btn("", () =>
            {
                picked.Clear();
                Show();
            }, "btn--small"));
            list = column.Put(new WorldOptionList(setup.Options, setup, Now, () => PresetSettings(setup), (o, choice) =>
            {
                if (choice == o.Read(PresetSettings(setup))) picked.Remove(o);
                else picked[o] = choice;
                Describe();
            }));

            void Describe()
            {
                int n = 0;
                GameSettings now = Now(), preset = PresetSettings(setup);
                foreach (WorldOption o in setup.Options)
                    if ((o.Applies == null || o.Applies(setup)) && o.Read(now) != o.Read(preset)) n++;
                about.text = n == 0
                    ? $"These are the rules of {setup.Preset}. Change any of them, or start as they are."
                    : $"{setup.Preset} with {n} {(n == 1 ? "rule" : "rules")} changed. {(n == 1 ? "It is" : "Each is")} marked with what it was changed from.";
                reset.text = $"Back to {setup.Preset}";
                reset.SetEnabled(n > 0);
            }
            void Show()
            {
                list.Refresh();
                Describe();
            }
            setup.Changed += Show;
            setup.Settings.Add(Apply);
            Show();
        }

        /// <summary>A rule with a fixed scale of values: it reads as the nearest one, so any saved number shows as something.</summary>
        internal static WorldOption Scale(string group, string label, string hint, bool live, Func<GameSettings, float> get, Action<GameSettings, float> set, params (string Name, float Value)[] scale)
        {
            var names = new string[scale.Length];
            for (int i = 0; i < scale.Length; i++) names[i] = scale[i].Name;
            return new WorldOption
            {
                Group = group,
                Label = label,
                Hint = hint,
                Live = live,
                Choices = names,
                Read = s =>
                {
                    int best = 0;
                    for (int i = 1; i < scale.Length; i++)
                        if (Math.Abs(scale[i].Value - get(s)) < Math.Abs(scale[best].Value - get(s))) best = i;
                    return best;
                },
                Write = (s, i) => set(s, scale[Math.Max(0, Math.Min(scale.Length - 1, i))].Value)
            };
        }

        static partial void SkillsOptions(List<WorldOption> options)
        {
            options.Add(Scale("World", "Length of a day", "Real time from one midnight to the next, while you play.", false, s => s.DayLengthMinutes, (s, v) => s.DayLengthMinutes = v,
                ("24 minutes", 24f), ("48 minutes", 48f), ("1½ hours", 90f), ("2 hours", 120f), ("3 hours", 180f)));
            options.Add(Scale("World", "Weather", "How often thunderstorms come, and how deep the cold snaps go.", true, s => s.WeatherSeverity, (s, v) => s.WeatherSeverity = v,
                ("Mild", 0.5f), ("Normal", 1f), ("Harsh", 1.5f), ("Extreme", 2f)));
            options.Add(new WorldOption
            {
                Group = "World",
                Label = "Stopping time in the strategic view",
                Hint = "Whether the strategic view has a button that stops time while you look around and give orders.",
                Live = true,
                Choices = new[] { "No", "Yes" },
                Read = s => s.TacticalPause ? 1 : 0,
                Write = (s, i) => s.TacticalPause = i == 1
            });
            options.Add(Scale("Infected", "How many infected", "How many roam around you, by day and by night. A noisy base still draws more.", true, s => s.EnemyDensity, (s, v) => s.EnemyDensity = v,
                ("Hardly any", 0.15f), ("Few", 0.5f), ("Normal", 1f), ("Many", 1.6f), ("Swarms", 2.5f), ("Overrun", 4f)));
            options.Add(Scale("Infected", "How hard they hit", "Harm to you, to your colonists and to what you have built.", true, s => s.EnemyDamage, (s, v) => s.EnemyDamage = v,
                ("Feeble", 0.3f), ("Weak", 0.6f), ("Normal", 1f), ("Strong", 1.5f), ("Deadly", 2.5f)));
            options.Add(Scale("Survivor", "Hunger and thirst", "How fast food and water run down, for you and your colonists.", true, s => s.SurvivalDrain, (s, v) => s.SurvivalDrain = v,
                ("Off", 0f), ("Slow", 0.6f), ("Normal", 1f), ("Fast", 1.4f), ("Very fast", 2.2f)));
            options.Add(Scale("Survivor", "Learning", "How fast practice improves your skills.", true, s => s.XpRate, (s, v) => s.XpRate = v,
                ("×¼", 0.25f), ("×½", 0.5f), ("Normal", 1f), ("×1½", 1.5f), ("×2", 2f), ("×3", 3f), ("×5", 5f)));
            options.Add(new WorldOption
            {
                Group = "Survivor",
                Label = "Death",
                Hint = "Wake up again without what you carried, or lose the game for good.",
                Live = true,
                Choices = new[] { "Wake up again", "Ends the run" },
                Read = s => s.Permadeath ? 1 : 0,
                Write = (s, i) => s.Permadeath = i == 1
            });
            options.Add(Scale("Supplies", "What is left to find", "How much cupboards, shops and crates still hold.", false, s => s.LootAbundance, (s, v) => s.LootAbundance = v,
                ("Next to nothing", 0.3f), ("Scarce", 0.6f), ("Normal", 1f), ("Generous", 1.5f), ("Plenty", 2.5f)));
        }
    }
}
