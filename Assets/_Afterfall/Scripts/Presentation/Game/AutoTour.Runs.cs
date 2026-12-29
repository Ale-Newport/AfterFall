using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UIElements;

namespace Afterfall.Presentation
{
    // Scene "runs": the frame around the game. Several runs on the load screen, typing in a search field, the pause at the
    // wheel, waking up 2 km away, the gamepad, and the end of a run with one life. The tour's saves live in its own folder.
    public sealed partial class AutoTour
    {
        partial void RegisterRunsScenes()
        {
            _scenes["runs"] = RunsScene;
            _scenes["menu"] = MenuScene;
            _scenes["screens"] = ScreensScene;
        }

        private IEnumerator RunsScene(GameController gc)
        {
            string home = gc.CurrentSlot;
            yield return RunsLoadScreen(gc);
            yield return RunsTyping(gc);
            yield return RunsPauseAtTheWheel(gc);
            yield return RunsWakingUp(gc);
            yield return RunsGamepad(gc);
            Check(gc.Save(home), "The run is saved before leaving it");
            yield return RunsEnd();
            // Other scenes go on in the world the tour started in.
            _boot.LoadGame(home);
            yield return RunsUntilPlaying(gc);
            gc = _boot.Game;
            Check(gc != null && gc.Running && gc.CurrentSlot == home, "Back in the first run, loaded from its own save");
            if (gc == null || !gc.Running) yield break;
            gc.Session.Threats.SpawningEnabled = false;
            gc.Session.Weather.Hold(WeatherKind.Clear);
        }

        private IEnumerator RunsUntilPlaying(GameController before)
        {
            float until = Time.realtimeSinceStartup + P(240f);
            while ((_boot.Game == null || _boot.Game == before || !_boot.Game.Running || _boot.Game.Respawning) && Time.realtimeSinceStartup < until)
            {
                float began = Time.realtimeSinceStartup;
                yield return null;
                // Loading a world has its own limit and does not use up the scene's.
                _sceneEnd += Time.realtimeSinceStartup - began;
            }
        }

        // ------------------------------------------------------------------ the load screen

        private IEnumerator RunsLoadScreen(GameController gc)
        {
            SaveFileStore store = _boot.Saves.Store;
            Check(gc.Save(gc.CurrentSlot), "Saved the run");
            for (int i = 0; i < 2; i++)
            {
                gc.SaveInBackground(SaveService.AutoSlot);
                Check(gc.ShowSaving, "The saving sign shows while an autosave is written");
                if (i == 0)
                {
                    // It comes up with the next frame.
                    yield return Seconds(0.1f);
                    yield return Capture("runs_00_saving_sign");
                }
                yield return Until(() => !_boot.Saves.Writing, 20f);
            }
            Check(gc.SaveCopy(), "Kept a separate copy");
            string mill = RunsOther("The mill by the lake", DifficultyPreset.Exploration, 4711, 5.3);
            string winter = RunsOther("One winter", DifficultyPreset.Hardcore, 4712, 1.6);
            // One made by a version that does not exist yet.
            string path = store.PathFor(RunSlots.Main(winter));
            File.WriteAllText(path, new Regex("\"schema\"\\s*:\\s*\\d+").Replace(File.ReadAllText(path), "\"schema\":99", 1));

            List<SavedRun> runs = store.Runs();
            SavedRun mine = runs.FirstOrDefault(r => r.Id == gc.Session.World.RunId);
            Check(runs.Count == 3 && mine != null && mine.Saves.Count >= 4, $"{runs.Count} runs, this one with {mine?.Saves.Count} saves (its own, the autosaves and a copy)");
            gc.Ui.OpenWindow(new LoadWindow(gc.Ui));
            yield return Seconds(0.6f);
            VisualElement window = gc.Ui.CurrentWindow.Root;
            int cards = window.Query<VisualElement>(className: "run").ToList().Count;
            Check(cards == runs.Count, $"The load screen shows {cards} runs, each with its day, place and time played");
            Check(window.Query<Label>(className: "warn").ToList().Any(l => l.text.Contains("newer version")), "The run whose save cannot be loaded says why on its card");
            yield return Capture("runs_01_load_screen");
            RunsClick(window, b => b.text == $"All saves ({mine?.Saves.Count})");
            yield return Seconds(0.4f);
            Check(window.Query<VisualElement>(className: "run-save").ToList().Count == mine?.Saves.Count, "All the saves of the run are listed");
            yield return Capture("runs_02_all_saves_of_a_run");
            RunsClick(window, b => b.text == "Delete run");
            yield return Seconds(0.4f);
            Check(gc.Ui.Asking && store.Runs().Count == 3, "Deleting a run asks first");
            yield return Capture("runs_03_delete_asks");
            gc.Ui.CancelQuestion();
            yield return Seconds(0.3f);
            LoadResult newer = _boot.Saves.Load(RunSlots.Main(winter), _boot.Content);
            Check(!newer.Ok && newer.Error.Contains("newer version"), $"A save of a newer version says so: \"{newer.Error}\"");
            gc.Ui.CloseWindow();
            store.DeleteRun(winter);
            store.DeleteRun(mill);
        }

        /// <summary>A second game on the disk, made without playing it.</summary>
        private string RunsOther(string name, DifficultyPreset preset, int seed, double days)
        {
            GameSession other = NewGameFactory.Create(_boot.Content, seed, GameSettings.FromPreset(preset));
            other.World.Clock.Advance(days * other.World.Clock.DayLengthSeconds);
            _boot.Saves.BeginRun(other.World);
            other.World.RunName = name;
            Check(_boot.Saves.Save(other, RunSlots.Main(other.World.RunId), days * other.World.Clock.DayLengthSeconds, out string message), $"Another run, “{name}”: {message}");
            return other.World.RunId;
        }

        private void RunsClick(VisualElement window, Func<Button, bool> which)
        {
            Button b = window.Query<Button>().ToList().FirstOrDefault(which);
            if (b == null)
            {
                Line("FAIL: the button to click is not there");
                return;
            }
            b.Focus();
            using (NavigationSubmitEvent e = NavigationSubmitEvent.GetPooled())
            {
                e.target = b;
                b.SendEvent(e);
            }
        }

        // ------------------------------------------------------------------ typing

        private IEnumerator RunsTyping(GameController gc)
        {
            // The keys have to arrive also when another window has the focus.
            InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Keyboard keys = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            try
            {
                gc.Ui.OpenInventory();
                yield return Seconds(0.4f);
                var search = gc.Ui.CurrentWindow.Root.Q<TextField>();
                search.Focus();
                yield return null;
                search.value = "axe";
                foreach (Key key in new[] { Key.I, Key.B, Key.M, Key.Tab, Key.F })
                {
                    InputSystem.QueueStateEvent(keys, new KeyboardState(key));
                    yield return Seconds(0.1f);
                    InputSystem.QueueStateEvent(keys, new KeyboardState());
                    yield return Seconds(0.1f);
                    // Tab may move on to the next control, as it does everywhere.
                    if (!gc.Ui.Typing) search.Focus();
                    yield return null;
                }
                Check(gc.Ui.CurrentWindow is InventoryWindow && !gc.CameraRig.TacticalActive, "I, B, M, Tab and F typed into the recipe search leave the backpack open and open nothing else");
                yield return Capture("runs_04_typing_in_the_search");
                gc.Ui.CloseWindow();
            }
            finally
            {
                InputSystem.QueueStateEvent(keys, new KeyboardState());
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        // ------------------------------------------------------------------ the pause at the wheel

        private IEnumerator RunsPauseAtTheWheel(GameController gc)
        {
            GameSession s = gc.Session;
            VehicleView view = null;
            yield return RunsCar(gc, v => view = v);
            if (view == null) yield break;
            gc.EnterVehicle(view);
            yield return UntilSeated(gc);
            Check(s.Vehicles.ToggleEngine().Ok && gc.Player.Vehicle == view, "At the wheel with the engine running");
            if (gc.Player.Vehicle != view) yield break;
            Time.timeScale = 2f;
            gc.ScriptedDriving = new Vector3(0f, 1f, 0f);
            yield return Until(() => view.Speed > 6f, 8f);
            float speed = view.Speed;
            gc.Ui.OpenPause();
            yield return null;
            yield return null;
            Vector3 at = view.transform.position;
            yield return Seconds(1f);
            Check(speed > 2f && Time.timeScale == 0f && Vector3.Distance(at, view.transform.position) < 0.01f, $"The pause menu holds the car still at {speed * 3.6f:0} km/h, in the middle of the road");
            yield return Capture("runs_05_pause_at_the_wheel");
            gc.Ui.CloseWindow();
            yield return null;
            yield return null;
            Check(Time.timeScale == 2f && view.Speed > speed * 0.7f, $"It rolls on at {view.Speed * 3.6f:0} km/h and at the speed of time it had ({Time.timeScale:0}x)");
            Time.timeScale = 1f;
            gc.ScriptedDriving = new Vector3(0f, 0.6f, 0f);
            yield return Seconds(0.5f);
            speed = view.Speed;
            gc.Ui.ToggleWorldMap();
            yield return null;
            yield return null;
            Check(!view.Handbrake || view.Speed < 0.5f, $"Looking at the map at {speed * 3.6f:0} km/h does not pull the handbrake");
            yield return Capture("runs_06_map_at_the_wheel");
            gc.Ui.CloseWindow();
            gc.ScriptedDriving = new Vector3(0f, 0f, 1f);
            yield return Until(() => view.Speed < 0.3f, 10f);
            yield return DrivingLeave(gc, view, true);
        }

        private IEnumerator RunsCar(GameController gc, Action<VehicleView> done)
        {
            WorldState w = gc.Session.World;
            var def = gc.Session.Content.Vehicle("sedan");
            Vector3 me = gc.Player.transform.position;
            // The way with the most room in front of it.
            Vector3 way = Vector3.forward, right = Vector3.right;
            float best = -1f;
            for (int i = 0; i < 24; i++)
            {
                Vector3 d = Quaternion.Euler(0f, i * 15f, 0f) * Vector3.forward;
                float room = Physics.SphereCast(me + Vector3.up * 1.4f, 1.1f, d, out RaycastHit hit, 60f, ~0, QueryTriggerInteraction.Ignore) ? hit.distance : 60f;
                float rise = Mathf.Abs(gc.GroundHeight(me + d * Mathf.Min(room, 30f)) - me.y);
                if (room - rise * 6f <= best) continue;
                best = room - rise * 6f;
                way = d;
                right = Vector3.Cross(Vector3.up, d);
            }
            Vec3 ground = Ground(gc, me + right * 2.4f + way * 2f).ToSim();
            var car = VehicleService.Create(w, gc.Session.Content, def, ground, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
            car.Fuel = def.FuelCapacity;
            car.KeyInIgnition = true;
            w.AddVehicle(car);
            VehicleView view = null;
            yield return Until(() => (view = gc.Sync.VehicleViewOf(car.Id)) != null, 10f);
            Check(view != null, "A sedan stands beside the survivor");
            yield return Seconds(1f);
            done(view);
        }

        // ------------------------------------------------------------------ waking up far away

        private IEnumerator RunsWakingUp(GameController gc)
        {
            GameSession s = gc.Session;
            WorldLayout l = s.World.Layout;
            Structure bed = null;
            Grant(s.Player.Inventory, "cloth", 4);
            Grant(s.Player.Inventory, "fiber", 10);
            Grant(s.Player.Inventory, "planks", 2);
            yield return Construct(gc, "bed", gc.Player.transform.position, x => bed = x);
            if (bed == null) yield break;
            Check(s.SetSpawnPoint(bed.Id).Ok, "Slept in the bed: it is where the survivor wakes up");
            Vec3 far = default;
            for (int i = 0; i < 48 && far.Equals(default(Vec3)); i++)
            {
                double a = i * Math.PI / 8;
                float r = 2000f + i / 16 * 250f;
                float x = bed.Position.X + (float)Math.Cos(a) * r, z = bed.Position.Z + (float)Math.Sin(a) * r;
                if (l.IsInsideMap(x, z, 100f) && l.CoarseHeightAt(x, z) > l.WaterLevel + 4f) far = new Vec3(x, l.CoarseHeightAt(x, z), z);
            }
            if (far.Equals(default(Vec3)))
            {
                Line("FAIL: no dry land 2 km from the bed");
                yield break;
            }
            yield return gc.TeleportTo(far.ToUnity(), "2 km away", false, P(90f));
            float away = Vec3.DistanceXZ(s.Player.Position, bed.Position);
            Check(away > 1500f, $"The survivor is {away:0} m from the bed");
            s.DamagePlayer(1000f, "a long fall");
            yield return Seconds(1.2f);
            Check(gc.IsDead && gc.LastDeath != null && gc.LastDeath.Cause == "a long fall", "The death screen says what happened, and when");
            yield return Capture("runs_07_died_far_away");
            OpResult up = s.Respawn();
            gc.OnRespawned();
            yield return null;
            Check(up.Ok && gc.Respawning, "The world around the bed is made before the survivor stands there");
            yield return Capture("runs_08_waking_up");
            float began = Time.realtimeSinceStartup;
            yield return Until(() => !gc.Respawning, 120f);
            float took = Time.realtimeSinceStartup - began;
            yield return Seconds(1.5f);
            Vector3 stands = gc.Player.transform.position;
            float gap = Vec3.Distance(s.Player.Position, bed.Position);
            bool floor = Physics.Raycast(stands + Vector3.up, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            Check(!gc.Respawning && gap < 5f && floor, $"Woke up {gap:0.0} m from the bed on solid ground, {took:0.0} s later");
            RoadRoute way = s.Routes.Route;
            if (way != null) Check(Vec3.DistanceXZ(way.Points[0], s.Player.Position) < 40f, $"The way to the waypoint begins {Vec3.DistanceXZ(way.Points[0], s.Player.Position):0} m from the bed, not where the survivor died");
            if (gc.CurrentPrompt != null && gc.CurrentPrompt.Contains("respawn")) HudPromptFits(gc, "At the bed one wakes up in");
            yield return Capture("runs_09_awake_beside_the_bed");
        }

        // ------------------------------------------------------------------ the gamepad

        private IEnumerator RunsGamepad(GameController gc)
        {
            InputSettings.BackgroundBehavior background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Gamepad pad = InputSystem.AddDevice<Gamepad>("Tour gamepad");
            try
            {
                IEnumerator Push(params GamepadButton[] buttons)
                {
                    var state = new GamepadState();
                    foreach (GamepadButton b in buttons) state = state.WithButton(b);
                    InputSystem.QueueStateEvent(pad, state);
                    yield return Seconds(0.15f);
                    InputSystem.QueueStateEvent(pad, new GamepadState());
                    yield return Seconds(0.15f);
                }

                Vector3 from = gc.Player.transform.position;
                InputSystem.QueueStateEvent(pad, new GamepadState { leftStick = Vector2.up });
                yield return Seconds(1.2f);
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                float walked = Vector3.Distance(Flat(from), Flat(gc.Player.transform.position));
                Check(gc.Input.UsingPad && walked > 1f, $"The left stick walks ({walked:0.0} m) and the prompts change to the pad's buttons");
                yield return Capture("runs_10_hud_with_a_gamepad");
                yield return Push(GamepadButton.North);
                yield return Seconds(0.4f);
                Check(gc.Ui.CurrentWindow is InventoryWindow, "Y opens the backpack");
                yield return Push(GamepadButton.DpadDown);
                yield return Push(GamepadButton.DpadRight);
                VisualElement root = gc.Ui.CurrentWindow?.Root;
                var focus = root?.panel?.focusController?.focusedElement as VisualElement;
                Check(focus != null && root.Contains(focus), "The D-pad moves the focus through the window, and a frame shows it");
                yield return Capture("runs_11_backpack_with_a_gamepad");
                yield return Push(GamepadButton.East);
                Check(!gc.Ui.WindowOpen, "B goes back");
                yield return Push(GamepadButton.LeftShoulder, GamepadButton.South);
                yield return Seconds(0.4f);
                Check(gc.Ui.CurrentWindow is BuildMenuWindow, "LB + A opens the construction menu");
                yield return Capture("runs_12_build_menu_with_a_gamepad");
                yield return Push(GamepadButton.East);
                gc.Ui.OpenHelp();
                yield return Seconds(0.4f);
                yield return Capture("runs_13_controls_with_a_gamepad");
                gc.Ui.OpenSettings();
                yield return Seconds(0.4f);
                // The bindings end the page of settings.
                ScrollView page = gc.Ui.CurrentWindow.Root.Q<ScrollView>();
                page.scrollOffset = new Vector2(0f, page[page.childCount - 1].layout.y);
                yield return Seconds(0.2f);
                yield return Capture("runs_14_key_bindings");
                gc.Ui.CloseWindow();
                yield return Seconds(0.2f);
                InputSystem.RemoveDevice(pad);
                pad = null;
                yield return Seconds(0.4f);
                Check(gc.Session.Paused && gc.Ui.WindowOpen, "Pulling out the controller pauses the game");
                yield return Capture("runs_15_controller_gone");
                gc.Ui.CloseWindow();
            }
            finally
            {
                if (pad != null) InputSystem.RemoveDevice(pad);
                InputSystem.settings.backgroundBehavior = background;
            }
        }

        // ------------------------------------------------------------------ the end of a run

        private IEnumerator RunsEnd()
        {
            GameController before = _boot.Game;
            _boot.StartNewGame(DifficultyPreset.Hardcore, 4713);
            yield return RunsUntilPlaying(before);
            GameController gc = _boot.Game;
            if (gc == null || gc == before || !gc.Running)
            {
                Line("FAIL: the run with one life did not start");
                yield break;
            }
            gc.Session.Threats.SpawningEnabled = false;
            SaveFileStore store = _boot.Saves.Store;
            string id = gc.Session.World.RunId;
            gc.Session.World.RunName = "Only one try";
            Check(gc.Save(gc.CurrentSlot) && store.Exists(RunSlots.Main(id)), "A run with one life is saved like any other");
            SkipTo(gc, 17.0);
            yield return Seconds(1f);
            gc.Session.DamagePlayer(1000f, "an infected");
            yield return Seconds(1.5f);
            Epitaph e = store.Epitaphs().FirstOrDefault(x => x.RunId == id);
            Check(gc.IsDead && gc.LastDeath.EndsRun && e != null && e.Cause == "an infected", "Death ends the run and leaves an epitaph");
            Check(!store.Exists(RunSlots.Main(id)) && !gc.Save(gc.CurrentSlot), "Its saves are gone, and it cannot be saved again");
            yield return Capture("runs_16_the_end_of_a_run");
            _boot.ReturnToMainMenu();
            yield return Seconds(0.5f);
            yield return Capture("runs_17_main_menu_continue");
            VisualElement page = MenuScreens.LoadGame(_boot.Ui);
            _boot.Ui.ReplaceMainMenuContent(page);
            yield return Seconds(0.5f);
            var list = page.Q<ScrollView>(className: "runs-list");
            if (list != null) list.scrollOffset = new Vector2(0f, 10000f);
            yield return Seconds(0.3f);
            Check(list != null && list.Query<VisualElement>(className: "run-past").ToList().Count == store.Epitaphs().Count, "The run is remembered under Past runs");
            yield return Capture("runs_18_past_runs");
        }
    }
}
