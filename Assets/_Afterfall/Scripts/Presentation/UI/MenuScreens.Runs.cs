using System;
using System.Collections.Generic;
using System.Globalization;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Persistence;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>Continuing, loading, deleting and remembering runs, and the end of one.</summary>
    public static partial class MenuScreens
    {
        /// <summary>The main menu's way back into the game played last; nothing when there is no save to load.</summary>
        private static void AddContinue(VisualElement column, UiManager ui)
        {
            foreach (SavedRun run in ui.App.Saves.Store.Runs())
            {
                SaveSlotInfo latest = run.Newest;
                if (latest == null) continue;
                column.Add(UiKit.Btn("Continue", () => ui.App.LoadGame(latest.Slot), "menu-btn", "btn--primary"));
                Label where = column.Put(UiKit.Text(Joined(RunTitle(run), "day " + latest.Header.Day, latest.Header.Place), "muted"));
                where.style.marginBottom = 8;
                return;
            }
        }

        private static string RunTitle(SavedRun run) => run.Id.Length == 0 ? run.Newest?.Header.Slot ?? "Older saves" : run.Name.Length > 0 ? run.Name : "Unnamed run";

        internal static string Joined(params string[] parts) => string.Join(" · ", Array.FindAll(parts, p => !string.IsNullOrEmpty(p)));

        /// <summary>The survivor and what they did for a living: "Mara Bell, nurse", or only the trade when the run goes by their name.</summary>
        private static string Who(UiManager ui, SaveHeader h, string runName)
        {
            string job = ui.App.Content?.Occupation(h.Occupation)?.Name ?? "";
            if (string.IsNullOrEmpty(h.Survivor) || runName == h.Survivor) return job;
            return job.Length > 0 ? h.Survivor + ", " + job.ToLowerInvariant() : h.Survivor;
        }

        internal static string Playtime(double seconds)
        {
            int minutes = Mathf.Max(0, (int)(seconds / 60.0));
            return minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";
        }

        /// <summary>Every run with its saves, then the runs that death has ended.</summary>
        private static VisualElement RunList(UiManager ui, Action back)
        {
            var col = UiKit.Div("panel", "col", "runs");
            col.Add(UiKit.Text("Load Game", "title"));
            var list = col.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            list.AddToClassList("runs-list");
            var unfolded = new HashSet<string>(StringComparer.Ordinal) { "" };
            string playing = ui.Game != null ? ui.Game.Session.World.RunId : null;

            void Rebuild()
            {
                Vector2 at = list.scrollOffset;
                list.Clear();
                ui.App.Saves.Finish();
                List<SavedRun> runs = ui.App.Saves.Store.Runs();
                if (runs.Count == 0) list.Add(UiKit.Text("No saves yet.", "muted"));
                foreach (SavedRun run in runs) list.Add(RunCard(ui, run, playing, unfolded, Rebuild));
                List<Epitaph> past = ui.App.Saves.Store.Epitaphs();
                if (past.Count > 0) list.Add(UiKit.Text("Past runs", "subtitle"));
                foreach (Epitaph e in past) list.Add(PastRun(ui, e, Rebuild));
                list.schedule.Execute(() => list.scrollOffset = at);
            }

            Rebuild();
            col.Add(UiKit.Btn("Back", back));
            return col;
        }

        private static VisualElement RunCard(UiManager ui, SavedRun run, string playing, HashSet<string> unfolded, Action rebuild)
        {
            bool legacy = run.Id.Length == 0;
            SaveSlotInfo latest = run.Newest;
            var card = UiKit.Div("col", "run");
            var head = card.Put(UiKit.Div("row"));
            var about = head.Put(UiKit.Div("col", "grow", "run-about"));
            about.Add(UiKit.Text(legacy ? "Older saves" : RunTitle(run) + (run.Id == playing ? "  (playing now)" : ""), "subtitle"));
            if (legacy) about.Add(UiKit.Text("Made before each run kept its own saves. Loading one starts a run of its own; the old file stays as it is.", "muted"));
            else if (latest != null)
            {
                SaveHeader h = latest.Header;
                string mode = h.Mode == "Survival" ? "" : h.Mode?.Replace("Survival · ", "");
                about.Add(UiKit.Text(Joined(Who(ui, h, run.Name), SimulationClock.Stamp(h.Day, h.TimeOfDay), h.Place, h.World, h.Difficulty, mode), "wrap"));
                about.Add(UiKit.Text($"{Playtime(h.PlaytimeSeconds)} played · last on {When(latest)}", "muted"));
            }
            // None of its saves can be continued: the newest says why.
            else if (run.Saves.Count > 0) about.Add(UiKit.Text(run.Saves[0].Problem, "wrap", "warn"));
            if (!legacy)
            {
                if (latest != null) head.Add(UiKit.Btn("Continue", () => Load(ui, latest.Slot), "btn--small", "btn--primary"));
                bool open = unfolded.Contains(run.Id);
                head.Add(UiKit.Btn(open ? "Hide saves" : $"All saves ({run.Saves.Count})", () =>
                {
                    if (!unfolded.Remove(run.Id)) unfolded.Add(run.Id);
                    rebuild();
                }, "btn--small"));
                if (run.Id != playing)
                    head.Add(UiKit.Btn("Delete run", () => ui.Ask("Delete this run?",
                        $"“{RunTitle(run)}” and its {(run.Saves.Count == 1 ? "save" : run.Saves.Count + " saves")} will be gone for good.", "Delete", () =>
                        {
                            Try(ui, () =>
                            {
                                ui.App.Saves.Store.DeleteRun(run.Id);
                                // Saves of the run under a name of their own (kept from an earlier session).
                                foreach (SaveSlotInfo s in run.Saves) ui.App.Saves.Store.Delete(s.Slot);
                            });
                            rebuild();
                        }), "btn--small", "btn--danger"));
            }
            if (unfolded.Contains(run.Id))
                foreach (SaveSlotInfo s in run.Saves) card.Add(SaveRow(ui, s, rebuild));
            return card;
        }

        /// <summary>Loads a save; from inside a game only after a warning, since what happened there would be lost.</summary>
        private static void Load(UiManager ui, string slot)
        {
            if (ui.Game == null) ui.App.LoadGame(slot);
            else ui.Ask("Load this save?", "Everything since your last save in the game you are playing will be lost.", "Load", () => ui.App.LoadGame(slot));
        }

        // With the month as a word: figures alone are read day first in one country and month first in the next.
        private static string When(SaveSlotInfo s) => s.LastWriteUtc.ToLocalTime().ToString("MMM d, yyyy HH:mm", CultureInfo.InvariantCulture);

        private static VisualElement SaveRow(UiManager ui, SaveSlotInfo s, Action rebuild)
        {
            var row = UiKit.Div("list-item", "run-save");
            string label = RunSlots.Label(s.Slot);
            row.Add(UiKit.Text(label, "run-save-name"));
            string what = s.Problem.Length > 0 ? s.Problem
                : Joined(SimulationClock.Stamp(s.Header.Day, s.Header.TimeOfDay), s.Header.Place, string.IsNullOrEmpty(s.RunId) ? s.Header.Difficulty : "", Playtime(s.Header.PlaytimeSeconds), When(s));
            row.Add(UiKit.Text(what, "grow", "wrap", s.Problem.Length > 0 ? "warn" : "muted"));
            if (!s.FromNewerVersion) row.Add(UiKit.Btn("Load", () => Load(ui, s.Slot), "btn--small", "btn--primary"));
            row.Add(UiKit.Btn("Delete", () => ui.Ask("Delete this save?", $"{label}{(s.Readable ? $", day {s.Header.Day}" : "")}: it cannot be brought back.", "Delete", () =>
            {
                Try(ui, () => ui.App.Saves.Store.Delete(s.Slot));
                rebuild();
            }), "btn--small", "btn--danger"));
            return row;
        }

        private static VisualElement PastRun(UiManager ui, Epitaph e, Action rebuild)
        {
            var row = UiKit.Div("list-item", "run-past");
            var about = row.Put(UiKit.Div("col", "grow", "run-about"));
            about.Add(UiKit.Text($"{e.RunName} — {Days(e)}", "run-past-name"));
            foreach (string line in EpitaphLines(e)) about.Add(UiKit.Text(line, "muted"));
            row.Add(UiKit.Btn("Forget", () => ui.Ask("Forget this run?", $"“{e.RunName}” will no longer be listed.", "Forget", () =>
            {
                Try(ui, () => ui.App.Saves.Store.DeleteEpitaph(e.RunId));
                rebuild();
            }), "btn--small"));
            return row;
        }

        private static string Days(Epitaph e) => (e.Escaped ? "got out" : "died") + (e.Day <= 1 ? " on the first day" : $" on day {e.Day}");

        /// <summary>What there is to say about a run that ended: how, and what was done in it.</summary>
        internal static IEnumerable<string> EpitaphLines(Epitaph e)
        {
            yield return Joined(e.Escaped ? e.Cause : "Cause of death: " + (string.IsNullOrEmpty(e.Cause) ? "unknown" : e.Cause), e.Place, e.World, e.Difficulty);
            yield return Joined(Count(e.InfectedKilled, "infected killed", "infected killed"), Count(e.StructuresBuilt, "structure built", "structures built"),
                Count(e.ItemsCrafted, "item crafted", "items crafted"), Playtime(e.PlaytimeSeconds) + " played");
        }

        private static string Count(int n, string one, string many) => $"{n} {(n == 1 ? one : many)}";

        private static void Try(UiManager ui, Action files)
        {
            try
            {
                files();
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                ui.Toast("Could not delete: " + ex.Message, Severity.Danger);
            }
        }

        /// <summary>Death: waking up elsewhere, or the end of a run that allowed one life.</summary>
        private static VisualElement Death(UiManager ui)
        {
            var root = UiKit.Div("layer", "death");
            // Empty until it is known what happened: this page also ends the run of one who got out.
            Label heading = root.Put(UiKit.Text("", "death-title"));
            Label cause = root.Put(UiKit.Text("", "subtitle"));
            Label info = root.Put(UiKit.Text("", "wrap"));
            info.style.maxWidth = 760;
            info.style.unityTextAlign = TextAnchor.MiddleCenter;
            var row = root.Put(UiKit.Div("row", "death-row"));
            Button respawn = row.Put(UiKit.Btn("Wake up", () =>
            {
                var r = ui.Game.Session.Respawn();
                ui.Toast(r.Message, r.Ok ? Severity.Info : Severity.Danger);
                if (!r.Ok) return;
                heading.text = cause.text = info.text = "";
                UiKit.Show(row, false);
                ui.Game.OnRespawned();
            }, "menu-btn", "btn--primary"));
            row.Add(UiKit.Btn("Main Menu", () => ui.App.ReturnToMainMenu(), "menu-btn"));
            // The whole row, or a pad would take the first button there is before "Wake up" shows.
            UiKit.Show(row, false);
            GameController.Death shown = null;
            root.schedule.Execute(() =>
            {
                GameController.Death death = ui.Game != null ? ui.Game.LastDeath : null;
                if (death == null || death == shown) return;
                shown = death;
                UiKit.Show(row, true);
                if (death.EvacuatedFrom != null)
                {
                    GotOut(ui, death, root, heading, cause, info);
                    UiKit.Show(respawn, false);
                    return;
                }
                heading.text = "YOU DIED";
                // The lines of a run that ended begin with the cause.
                cause.text = SimulationClock.Stamp(death.Day, death.TimeOfDay) + (death.Epitaph != null ? "" : $". Cause of death: {death.Cause}.");
                if (death.EndsRun)
                {
                    string lines = death.Epitaph == null ? "" : string.Join("\n", EpitaphLines(death.Epitaph)) + "\n\n";
                    info.text = lines + "This run allowed one life." + (death.Epitaph == null ? "" : " Its saves are gone; it is remembered under Load Game, Past runs.");
                }
                else info.text = (death.Turned ? "You will not lie still: what you became has your belongings. " : death.LeftThings ? "Your carried belongings lie where you fell, marked on the map and by a blue beacon. " : "")
                    + "You will wake at your bed if you set one, otherwise where you first awoke.";
                UiKit.Show(respawn, !death.EndsRun);
            }).Every(100);
            return root;
        }
    }

    public sealed partial class PauseWindow
    {
        private void Build(GameController gc)
        {
            var world = gc.Session.World;
            Root.Add(UiKit.Text(MenuScreens.Joined(world.Clock.Stamp(), world.PlaceName(), MenuScreens.Playtime(gc.Playtime) + " played"), "muted"));
            Root.Add(UiKit.Btn("Resume", () => _ui.CloseWindow(), "btn--primary"));
            var name = Root.Put(new TextField("Run name") { value = world.RunName, maxLength = 40 });
            name.RegisterValueChangedCallback(e =>
            {
                if (!string.IsNullOrWhiteSpace(e.newValue)) world.RunName = e.newValue.Trim();
            });
            Root.Add(UiKit.Btn("Save game", () => gc.Save(gc.CurrentSlot)));
            Root.Add(UiKit.Btn("Save a separate copy", () => gc.SaveCopy()));
            Root.Add(UiKit.Btn("Load game…", () => _ui.OpenWindow(new LoadWindow(_ui))));
        }
    }
}
