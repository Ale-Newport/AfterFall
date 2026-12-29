using System;
using System.Collections.Generic;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The rules of a world as a list: grouped, every choice in sight as a button, and a mark on each value that differs from
    /// the chosen difficulty. Used by the New Game screen and, for the live ones, by the pause menu.
    /// </summary>
    public sealed class WorldOptionList : VisualElement
    {
        private sealed class Row
        {
            public WorldOption Option;
            public VisualElement Root;
            public Label Mark;
            public Button[] Choices;
            public Action<int> Pick;
        }

        // How the groups follow each other; one an area adds that is not here comes last.
        private static readonly string[] GroupOrder = { "World", "Outbreak", "Infected", "Survivor", "Supplies", "Settlement" };

        private readonly List<Row> _rows = new List<Row>();
        private readonly List<(VisualElement Head, List<Row> Rows)> _groups = new List<(VisualElement, List<Row>)>();
        private readonly NewGameSetup _setup;
        private readonly Func<GameSettings> _now, _preset;

        /// <param name="setup">What the rules may depend on (<see cref="WorldOption.Applies"/>).</param>
        /// <param name="now">The settings as they are chosen now.</param>
        /// <param name="preset">What the difficulty would give.</param>
        /// <param name="pick">Called with the rule and the choice the player clicked.</param>
        public WorldOptionList(IEnumerable<WorldOption> options, NewGameSetup setup, Func<GameSettings> now, Func<GameSettings> preset, Action<WorldOption, int> pick)
        {
            _setup = setup;
            _now = now;
            _preset = preset;
            AddToClassList("rules");
            var groups = new List<string>();
            var byGroup = new Dictionary<string, List<WorldOption>>(StringComparer.Ordinal);
            foreach (WorldOption o in options)
            {
                string g = string.IsNullOrEmpty(o.Group) ? "Other" : o.Group;
                if (!byGroup.TryGetValue(g, out List<WorldOption> list))
                {
                    byGroup.Add(g, list = new List<WorldOption>());
                    groups.Add(g);
                }
                list.Add(o);
            }
            var ordered = new List<string>();
            foreach (string g in GroupOrder)
                if (byGroup.ContainsKey(g)) ordered.Add(g);
            foreach (string g in groups)
                if (!ordered.Contains(g)) ordered.Add(g);
            foreach (string g in ordered)
            {
                VisualElement head = this.Put(UiKit.Text(g, "subtitle"));
                var rows = new List<Row>();
                foreach (WorldOption o in byGroup[g]) rows.Add(Add(o, pick));
                _groups.Add((head, rows));
            }
            Refresh();
        }

        /// <summary>How many shown rules differ from the difficulty.</summary>
        public int Changed { get; private set; }

        private Row Add(WorldOption o, Action<WorldOption, int> pick)
        {
            var row = new Row { Option = o, Root = this.Put(UiKit.Div("rule")), Choices = new Button[o.Choices.Length] };
            var words = row.Root.Put(UiKit.Div("rule-words"));
            var name = words.Put(UiKit.Div("row"));
            name.Add(UiKit.Text(o.Label, "rule-label"));
            row.Mark = name.Put(UiKit.Text("changed", "rule-mark"));
            if (!string.IsNullOrEmpty(o.Hint)) words.Add(UiKit.Text(o.Hint, "muted"));
            var choices = row.Root.Put(UiKit.Div("rule-choices"));
            row.Pick = index =>
            {
                pick(o, index);
                Refresh();
            };
            for (int i = 0; i < o.Choices.Length; i++)
            {
                int index = i;
                row.Choices[i] = choices.Put(UiKit.Btn(o.Choices[i], () => row.Pick(index), "btn--small"));
            }
            _rows.Add(row);
            return row;
        }

        /// <summary>Clicks a choice by the rule's label (the scripted tour); false when there is no such rule in sight.</summary>
        internal bool Pick(string label, int choice)
        {
            foreach (Row r in _rows)
            {
                if (r.Option.Label != label || choice < 0 || choice >= r.Choices.Length || r.Root.style.display == DisplayStyle.None) continue;
                r.Pick(choice);
                return true;
            }
            return false;
        }

        /// <summary>Scrolls the list a rule stands in until it is in sight (the scripted tour).</summary>
        internal void ScrollTo(string label)
        {
            Row row = _rows.Find(r => r.Option.Label == label);
            if (row != null) GetFirstAncestorOfType<ScrollView>()?.ScrollTo(row.Root);
        }

        public void Refresh()
        {
            GameSettings now = _now(), preset = _preset();
            Changed = 0;
            foreach (Row r in _rows)
            {
                bool shown = r.Option.Applies == null || r.Option.Applies(_setup);
                UiKit.Show(r.Root, shown);
                if (!shown) continue;
                int chosen = r.Option.Read(now), usual = r.Option.Read(preset);
                for (int i = 0; i < r.Choices.Length; i++) UiKit.SetClass(r.Choices[i], "btn--selected", i == chosen);
                // What the difficulty would give is said in words: a second choice with an edge of its own looks chosen too.
                if (chosen != usual) r.Mark.text = usual >= 0 && usual < r.Option.Choices.Length ? "changed from " + r.Option.Choices[usual] : "changed";
                UiKit.Show(r.Mark, chosen != usual);
                if (chosen != usual) Changed++;
            }
            foreach ((VisualElement head, List<Row> rows) in _groups)
            {
                bool any = false;
                foreach (Row r in rows) any |= r.Option.Applies == null || r.Option.Applies(_setup);
                UiKit.Show(head, any);
            }
        }
    }

    /// <summary>The rules of the running world that take effect at once, from the pause menu.</summary>
    public sealed class WorldRulesWindow : IWindow
    {
        public WorldRulesWindow(UiManager ui, GameController gc)
        {
            GameSettings s = gc.Session.World.Settings;
            var setup = new NewGameSetup { Preset = s.Preset, Mode = s.Mode, World = s.WorldVersion, Coast = s.IsCoast() };
            GameSettings preset = MenuScreens.PresetSettings(setup);
            Root = UiKit.Div("window", "window-center");
            Root.Add(UiKit.Text("World rules", "title"));
            Root.Add(UiKit.Text($"This world began as {s.Preset}. A change counts from now on. The rules that shaped the world when it was made, such as its loot and the length of its days, stay as they are.", "muted"));
            var scroll = Root.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            scroll.style.flexGrow = 1;
            scroll.Add(new WorldOptionList(setup.Options.FindAll(o => o.Live), setup, () => s, () => preset, (o, i) =>
            {
                if (o.Read(s) == i) return;
                o.Write(s, i);
                ui.Toast($"{o.Label}: {o.Choices[i]}", Severity.Info);
            }));
            NewGameScreen.FollowKeyboard(Root, () => scroll);
            var row = Root.Put(UiKit.Div("row"));
            row.Add(UiKit.Btn("Back", () => ui.OpenPause(), "btn--primary"));
        }

        public VisualElement Root { get; }
        public void Refresh() { }
        public void OnClose() { }
    }
}
