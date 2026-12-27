using System;
using System.Collections.Generic;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>Main menu, new game, load game, death screen.</summary>
    public static partial class MenuScreens
    {
        public static VisualElement MainMenu(UiManager ui)
        {
            var root = UiKit.Div("layer", "menu-bg");
            root.Add(ui.MenuShade());
            root.Add(Home(ui));
            return root;
        }

        private static VisualElement Home(UiManager ui)
        {
            var col = UiKit.Div("col", "menu-home");
            col.Add(UiKit.Text("AFTERFALL", "logo"));
            col.Add(UiKit.Text("From Survival to Civilization", "tagline"));
            AddContinue(col, ui);
            col.Add(UiKit.Btn("New Game", () => ui.ReplaceMainMenuContent(NewGame(ui)), "menu-btn"));
            col.Add(UiKit.Btn("Load Game", () => ui.ReplaceMainMenuContent(LoadGame(ui)), "menu-btn"));
            col.Add(UiKit.Btn("Settings", () => ui.OpenSettings(), "menu-btn"));
            col.Add(UiKit.Btn("Controls", () => ui.OpenHelp(), "menu-btn"));
            col.Add(UiKit.Btn("Quit", () => ui.App.Quit(), "menu-btn"));
            var footer = col.Put(UiKit.Text($"Prototype {SaveSerializer.GameVersion.Split('-')[0]} · Unity {Application.unityVersion}", "muted"));
            footer.AddToClassList("menu-footer");
            return col;
        }

        public static VisualElement NewGame(UiManager ui) => new NewGameScreen(ui);

        public static VisualElement LoadGame(UiManager ui)
        {
            var wrap = UiKit.Div("col");
            wrap.style.alignItems = Align.Center;
            wrap.Add(RunList(ui, () => ui.ShowMainMenu()));
            return wrap;
        }

        public static VisualElement DeathScreen(UiManager ui) => Death(ui);

        /// <summary>The same list inside a window of the running game.</summary>
        public static VisualElement LoadGame(UiManager ui, Action back) => RunList(ui, back);
    }

    public sealed partial class PauseWindow : IWindow
    {
        private readonly UiManager _ui;

        public PauseWindow(UiManager ui, GameController gc)
        {
            _ui = ui;
            Root = UiKit.Div("window", "window--fit", "window--menu");
            Root.Add(UiKit.Text("Paused", "title"));
            Build(gc);
            Root.Add(UiKit.Btn("Settings", () => ui.OpenSettings()));
            Root.Add(UiKit.Btn("World rules", () => ui.OpenWindow(new WorldRulesWindow(ui, gc))));
            Root.Add(UiKit.Btn("Controls & goals", () => ui.OpenHelp()));
            Root.Add(UiKit.Btn("Save & return to main menu", () => Leave(gc, ui.App.ReturnToMainMenu)));
            Root.Add(UiKit.Btn("Quit to desktop (saves first)", () => Leave(gc, ui.App.Quit), "btn--danger"));
            Root.Add(UiKit.Text("The world keeps simulating only while this menu is closed.", "muted"));
        }

        /// <summary>Saves, then leaves. A save that failed never ends the game on its own.</summary>
        private void Leave(GameController gc, Action leave)
        {
            if (gc.Save(gc.CurrentSlot))
            {
                leave();
                return;
            }
            _ui.Ask("The game could not be saved", "Free some disk space and try again, or leave and lose everything since the last save.",
                "Leave without saving", leave, "Stay");
        }

        public VisualElement Root { get; }
        public void Refresh() { }
        public void OnClose() { }
    }

    public sealed class LoadWindow : IWindow
    {
        public LoadWindow(UiManager ui)
        {
            Root = UiKit.Div("window", "window--fit", "window--wide", "runs-window");
            Root.Add(MenuScreens.LoadGame(ui, () => ui.OpenPause()));
        }

        public VisualElement Root { get; }
        public void Refresh() { }
        public void OnClose() { }
    }

    public sealed partial class SettingsWindow : IWindow
    {
        private readonly UiManager _ui;
        private readonly VisualElement _bindings;

        /// <summary>Every setting and the key bindings, on one scrolling page between the title and the way back: rows go here, not into <see cref="Root"/>.</summary>
        private readonly ScrollView _body;

        public SettingsWindow(UiManager ui)
        {
            _ui = ui;
            AppSettings s = ui.App.Settings;
            Root = UiKit.Div("window", "window-center", "settings");
            Root.Add(UiKit.Text("Settings", "title"));
            _body = Root.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            _body.style.flexGrow = 1;
            NewGameScreen.FollowKeyboard(Root, () => _body);
            var quality = _body.Put(new DropdownField("Graphics quality", new List<string>(QualitySettings.names), QualitySettings.GetQualityLevel()));
            quality.RegisterValueChangedCallback(e => { s.GraphicsQuality = e.newValue; Apply(); });
#if AFTERFALL_URP && UNITY_STANDALONE_OSX && !UNITY_EDITOR
            var adaptive = _body.Put(new Toggle("Adapt 3D resolution under GPU load (High)") { value = s.AdaptiveScale });
            adaptive.RegisterValueChangedCallback(e => { s.AdaptiveScale = e.newValue; Apply(); });
#endif
            var sens = _body.Put(new Slider("Mouse sensitivity", 0.1f, 4f) { fill = true, value = s.MouseSensitivity });
            sens.RegisterValueChangedCallback(e => { s.MouseSensitivity = e.newValue; Apply(); });
            var fov = _body.Put(new Slider("Field of view", 40f, 80f) { fill = true, value = s.FieldOfView });
            fov.RegisterValueChangedCallback(e => { s.FieldOfView = e.newValue; Apply(); });
            var scale = _body.Put(new Slider("Interface scale", 0.7f, 1.6f) { fill = true, value = s.UiScale });
            scale.RegisterValueChangedCallback(e => { s.UiScale = e.newValue; Apply(); });
            var volume = _body.Put(new Slider("Master volume", 0f, 1f) { fill = true, value = s.MasterVolume });
            volume.RegisterValueChangedCallback(e => { s.MasterVolume = e.newValue; Apply(); });
            var captions = _body.Put(new Toggle("Sound captions (subtitles for important sounds)") { value = s.Captions });
            captions.RegisterValueChangedCallback(e => { s.Captions = e.newValue; Apply(); });
            var invert = _body.Put(new Toggle("Invert vertical look") { value = s.InvertY });
            invert.RegisterValueChangedCallback(e => { s.InvertY = e.newValue; Apply(); });
            var shake = _body.Put(new Toggle("Camera shake") { value = s.CameraShake });
            shake.RegisterValueChangedCallback(e => { s.CameraShake = e.newValue; Apply(); });
            var fps = _body.Put(new Toggle("Show performance overlay") { value = s.ShowFps });
            fps.labelElement.Keyed(() => ui.App.Input.Hint("Show performance overlay (F3)"));
            fps.RegisterValueChangedCallback(e => { s.ShowFps = e.newValue; Apply(); });
            AddAreaSettings(s);
            var head = _body.Put(UiKit.Div("row"));
            head.Add(UiKit.Text("Key bindings", "subtitle"));
            head.Add(UiKit.Btn("Reset to defaults", () => { ui.App.Input.ResetBindings(); BuildBindings(); }, "btn--small"));
            _bindings = _body.Put(UiKit.Div("col"));
            BuildBindings();
            Root.Add(UiKit.Btn("Back", () =>
            {
                ui.CloseWindow();
                if (ui.Game != null) ui.OpenPause();
            }, "btn--primary"));
        }

        private void Apply()
        {
            _ui.App.Settings.Save();
            _ui.App.ApplySettings();
        }

        public VisualElement Root { get; }
        public void Refresh() { }
        public void OnClose()
        {
            _ui.App.Input.StopListening();
            _ui.App.Settings.Save();
        }
    }

    public sealed class HelpWindow : IWindow
    {
        public HelpWindow(UiManager ui)
        {
            Root = UiKit.Div("window", "window-center");
            var head = Root.Put(UiKit.Div("row", "window-head"));
            head.Add(UiKit.Text("Controls", "title"));
            head.Add(UiKit.Div("spacer"));
            head.Add(UiKit.Btn("", () => ui.CloseWindow(), "btn--small", "window-close").Keyed(() => ui.App.Input.Hint("Close (Esc)")));
            var cols = Root.Put(UiKit.Div("row"));
            cols.AddToClassList("help-columns");
            // The keys as bound now (rebinding shows here at once), with how to use them.
            var keys = cols.Put(new ScrollView(ScrollViewMode.Vertical).Reading());
            keys.AddToClassList("help-keys");
            keys.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            keys.Add(ControlsReference.Build(ui.App.Input));
            var guideBox = cols.Put(new ScrollView(ScrollViewMode.Vertical).Reading());
            guideBox.AddToClassList("help-guide");
            guideBox.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            // Each part begins with what it is about, on a line of its own or before a colon.
            foreach (string part in HelpGuide.Text(ui.Game?.Session).Split(new[] { "\n\n" }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                int end = part.IndexOfAny(new[] { ':', '\n' });
                string about = part.Substring(0, end);
                guideBox.Add(UiKit.Text("", "subtitle").Keyed(() => ui.App.Input.Hint(about)));
                foreach (string line in part.Substring(end + 1).Trim().Split('\n'))
                    guideBox.Add(UiKit.Text("", "guide-line").Keyed(() => Sentence(ui.App.Input.Hint(line))));
            }
        }

        private static string Sentence(string text) => char.ToUpperInvariant(text[0]) + text.Substring(1);

        public VisualElement Root { get; }
        public void Refresh() { }
        public void OnClose() { }
    }
}
