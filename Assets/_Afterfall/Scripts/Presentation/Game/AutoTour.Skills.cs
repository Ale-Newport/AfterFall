using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Who the survivor is: every page of the New Game screen (also at the largest interface scale, where nothing may be cut
    /// off), and in the world the character window, a level gained by building, a manual read, put down and taken up again, the
    /// world's rules from the pause menu, and time stopped in the strategic view.
    /// </summary>
    public sealed partial class AutoTour
    {
        partial void RegisterSkillsScenes() => _scenes["skills"] = SkillsScene;

        private IEnumerator NewGamePages(UiManager ui)
        {
            var screen = new NewGameScreen(ui);
            ui.ReplaceMainMenuContent(screen);
            yield return Seconds(0.4f);
            CheckFits(screen, "New Game, the world");
            yield return Capture("01b_new_game");
            screen.ShowPage(1);
            yield return Seconds(0.3f);
            CheckFits(screen, "New Game, the survivor");
            yield return Capture("01b_new_game_survivor");
            var picker = screen.Q<SurvivorPicker>();
            Check(picker != null, "The survivor page offers occupations and traits");
            picker?.Take(CharacterRules.Presets[1].Choice);
            yield return Seconds(0.3f);
            yield return Capture("01b_new_game_survivor_burglar");
            screen.ShowPage(2);
            yield return Seconds(0.3f);
            CheckFits(screen, "New Game, the sandbox");
            yield return Capture("01b_new_game_sandbox");
            var rules = screen.Q<WorldOptionList>();
            Check(rules != null && rules.Changed == 0, "The sandbox starts as the difficulty has it");
            Check(rules != null && rules.Pick(OneRule, 4) && rules.Pick(OtherRule, 3) && rules.Changed == 2, "Two rules changed are marked as changed");
            yield return Seconds(0.3f);
            yield return ChangedRules(rules);
            yield return Capture("01b_new_game_sandbox_changed");

            // The largest interface scale leaves the least room (1200 × 675 at any 16:9 resolution, less than 1280 × 720 has).
            ui.ApplyScale(1.6f);
            for (int page = 0; page < 3; page++)
            {
                screen.ShowPage(page);
                yield return Seconds(0.3f);
                CheckFits(screen, $"New Game page {page + 1} at interface scale 1.6");
                if (page == 2) yield return ChangedRules(rules);
                yield return Capture($"01b_new_game_large_{page + 1}");
            }
            ui.ApplyScale(_boot.Settings.UiScale);
            yield return Seconds(0.2f);
        }

        // They stand one after the other, so that one picture shows both marks.
        private const string OneRule = "How many infected", OtherRule = "How hard they hit";

        /// <summary>Brings the two rules that were changed into sight.</summary>
        private IEnumerator ChangedRules(WorldOptionList rules)
        {
            foreach (string rule in new[] { OtherRule, OneRule })
            {
                rules?.ScrollTo(rule);
                yield return null;
                yield return null;
            }
        }

        /// <summary>Everything in sight lies inside the screen, and nothing sticks out sideways where it could not be scrolled to.</summary>
        private void CheckFits(VisualElement screen, string what)
        {
            Rect all = screen.panel.visualTree.worldBound;
            string outside = null;
            var todo = new Stack<VisualElement>();
            todo.Push(screen);
            while (todo.Count > 0 && outside == null)
            {
                VisualElement e = todo.Pop();
                if (e.resolvedStyle.display == DisplayStyle.None) continue;
                Rect r = e.worldBound;
                bool scrolled = e.GetFirstAncestorOfType<ScrollView>() != null;
                if (r.width > 0f && (r.xMin < all.xMin - 1f || r.xMax > all.xMax + 1f || (!scrolled && (r.yMin < all.yMin - 1f || r.yMax > all.yMax + 1f))))
                    outside = $"{e.GetType().Name} '{(e as TextElement)?.text}' at {r}";
                // The scrollers' own parts may lie outside while hidden.
                if (e is Scroller) continue;
                foreach (VisualElement child in e.hierarchy.Children()) todo.Push(child);
            }
            Check(outside == null, outside == null ? $"{what}: nothing is cut off" : $"{what}: cut off: {outside}");
        }

        private IEnumerator SkillsScene(GameController gc)
        {
            GameSession s = gc.Session;
            Inventory bag = s.Player.Inventory;
            CharacterState who = s.Player.Character;
            if (who.IsBlank)
            {
                SurvivorChoice choice = CharacterRules.Presets[0].Choice.Copy();
                choice.Name = "Mara Bell";
                OpResult begun = s.BeginAs(choice);
                Check(begun.Ok && s.SkillLevel(SkillIds.Building) == 3 && bag.Count("hammer") > 0, "A builder begins with Building 3 and a hammer" + (begun.Ok ? "" : ": " + begun.Message));
            }
            gc.Ui.ToggleCharacter();
            yield return Seconds(0.6f);
            Check(gc.Ui.CurrentWindow is CharacterWindow, "The character window opens");
            CheckFits(gc.Ui.CurrentWindow.Root, "The character window");
            yield return Capture("skills_a_character");
            gc.Ui.CloseWindow();

            // A level gained by finishing a piece of work.
            int level = s.SkillLevel(SkillIds.Building);
            who.Skills.Set(SkillIds.Building, SkillRules.PracticeFor(level + 1) - 0.5f);
            Structure wall = null;
            yield return Construct(gc, "storage_crate", gc.Player.transform.position + gc.Player.transform.forward * 3f, x => wall = x);
            yield return Seconds(0.4f);
            Check(wall != null && s.SkillLevel(SkillIds.Building) == level + 1, $"Finishing it brings Building to {s.SkillLevel(SkillIds.Building)}");
            yield return Capture("skills_b_level_up");

            // A manual, read to its end.
            Grant(bag, "book_carpentry", 1);
            float practice = who.Skills.Practice(SkillIds.Building), learning = s.LearningFactor(SkillIds.Building);
            yield return Until(() => !s.Player.Activity.Moving, 3f);
            OpResult reading = s.Read(SlotOf(bag, "book_carpentry"));
            Check(reading.Ok, reading.Message);
            if (s.Player.Reading != null) s.Player.Reading.Minutes = s.Content.Items.Get("book_carpentry").Readable.Minutes - 5f;
            yield return Seconds(0.8f);
            yield return Capture("skills_c_reading");
            yield return Until(() => s.Player.Reading == null, 40f);
            Check(s.Player.Reading == null && who.Skills.Practice(SkillIds.Building) > practice && s.LearningFactor(SkillIds.Building) > learning,
                $"The manual taught Building: practice {practice:0} to {who.Skills.Practice(SkillIds.Building):0}, learnt ×{s.LearningFactor(SkillIds.Building):0.##}");

            // Another, put down half way: the backpack says how much is left.
            Grant(bag, "book_fishing", 1);
            int slot = SlotOf(bag, "book_fishing");
            Check(s.Read(slot).Ok, "Reading a second manual");
            if (s.Player.Reading != null) s.Player.Reading.Minutes = 150f;
            ReadingRules.Stop(s.Player);
            Check(ReadingRules.HalfRead(s.Player, "book_fishing") >= 150f, "A book put down keeps its place");
            var backpack = new InventoryWindow(gc.Ui, gc);
            gc.Ui.OpenWindow(backpack);
            backpack.SelectSlot(slot);
            yield return Seconds(0.5f);
            yield return Capture("skills_d_half_read_book");
            gc.Ui.ToggleCharacter();
            yield return Seconds(0.5f);
            yield return Capture("skills_e_character_after");
            gc.Ui.CloseWindow();

            // The rules of a running world.
            float density = s.World.Settings.EnemyDensity;
            gc.Ui.OpenPause();
            yield return Seconds(0.3f);
            yield return Capture("skills_f_pause_menu");
            gc.Ui.OpenWindow(new WorldRulesWindow(gc.Ui, gc));
            yield return Seconds(0.4f);
            Check(s.Paused, "The world stands still while its rules are changed");
            var rules = gc.Ui.CurrentWindow.Root.Q<WorldOptionList>();
            Check(rules != null && rules.Pick("How many infected", 1) && Mathf.Approximately(s.World.Settings.EnemyDensity, 0.5f), $"Fewer infected from now on (×{s.World.Settings.EnemyDensity:0.##})");
            yield return Seconds(0.3f);
            CheckFits(gc.Ui.CurrentWindow.Root, "The world rules");
            yield return Capture("skills_g_world_rules");
            gc.Ui.CloseWindow();
            s.World.Settings.EnemyDensity = density;

            // Time stopped in the strategic view.
            bool allowed = s.World.Settings.TacticalPause;
            s.World.Settings.TacticalPause = true;
            gc.SetTactical(true);
            yield return Seconds(0.8f);
            gc.ToggleTacticalPause();
            yield return null;
            yield return null;
            double before = s.Now;
            yield return Seconds(1f);
            Check(s.Paused && s.Now == before, "Time stands still in the strategic view");
            float off = Vector3.Distance(gc.CameraRig.Camera.transform.position, gc.CameraRig.Tactical.transform.position);
            Check(off < 0.5f, $"The camera has risen all the way although time stopped under it ({off:0.0} m short)");
            yield return Capture("skills_h_time_stopped");
            gc.SetTactical(false);
            yield return Seconds(0.6f);
            Check(!s.Paused && s.Now > before && !gc.TacticalPaused, "Time runs on when the survivor is back");
            s.World.Settings.TacticalPause = allowed;
        }
    }
}
