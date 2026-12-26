using System;
using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// New Game in three pages: the world and its difficulty, the survivor, and the sandbox rules. Each page scrolls on its own
    /// between a fixed heading and the buttons, so nothing is cut off on a small screen or with a large interface scale.
    /// Tab and the arrow keys move between choices, Enter picks one, Esc goes back a page.
    /// </summary>
    public sealed class NewGameScreen : VisualElement
    {
        private static readonly string[] Titles = { "World", "Survivor", "Sandbox" };

        private readonly UiManager _ui;
        private readonly NewGameSetup _setup = new NewGameSetup();
        private readonly ScrollView[] _pages = new ScrollView[Titles.Length];
        private readonly Button[] _steps = new Button[Titles.Length];
        private readonly Label _problem;
        private readonly Button _next, _start;
        private TextField _seed;

        public NewGameScreen(UiManager ui)
        {
            _ui = ui;
            AddToClassList("newgame");
            AddToClassList("panel");
            var head = this.Put(UiKit.Div("row"));
            head.Add(UiKit.Text("New Game", "title"));
            head.Add(UiKit.Div("spacer"));
            for (int i = 0; i < Titles.Length; i++)
            {
                int page = i;
                _steps[i] = head.Put(UiKit.Btn($"{i + 1}  {Titles[i]}", () => ShowPage(page), "newgame-step"));
                _pages[i] = this.Put(new ScrollView(ScrollViewMode.Vertical));
                _pages[i].AddToClassList("newgame-page");
                _pages[i].horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            }
            _pages[0].AddToClassList("newgame-world");
            WorldPage(_pages[0]);
            MenuScreens.AddNewGameAreas(_pages[0], _pages[1], _pages[2], _setup);
            Seed(_pages[0]);

            _problem = this.Put(UiKit.Text("", "warn", "wrap"));
            var actions = this.Put(UiKit.Div("row", "newgame-actions"));
            actions.Add(UiKit.Btn("Back", Back));
            actions.Add(UiKit.Div("spacer"));
            _start = actions.Put(UiKit.Btn("Start", Start));
            _next = actions.Put(UiKit.Btn("Next", () => ShowPage(Page + 1), "btn--primary"));

            FollowKeyboard(this, () => _pages[Page]);
            _setup.Refresh();
            ShowPage(0);
            // Whatever page is open, the reason the game cannot start yet stands by the buttons.
            schedule.Execute(() => ShowProblem()).Every(200);
        }

        private string ShowProblem()
        {
            string why = _setup.Problem();
            _problem.text = why ?? "";
            UiKit.SetClass(_start, "btn--disabled", why != null);
            return why;
        }

        /// <summary>
        /// Scrolls what the keyboard moves to into view. Not what the mouse presses: it would slide away under the pointer and
        /// the click would be lost.
        /// </summary>
        internal static void FollowKeyboard(VisualElement root, Func<ScrollView> page)
        {
            bool mouse = false;
            root.RegisterCallback<PointerDownEvent>(_ => mouse = true, TrickleDown.TrickleDown);
            root.RegisterCallback<KeyDownEvent>(_ => mouse = false, TrickleDown.TrickleDown);
            root.RegisterCallback<NavigationMoveEvent>(_ => mouse = false, TrickleDown.TrickleDown);
            root.RegisterCallback<FocusInEvent>(e =>
            {
                ScrollView scroll = page();
                if (!mouse && e.target is VisualElement v && scroll.contentContainer.Contains(v)) scroll.ScrollTo(v);
            });
        }

        /// <summary>The page in sight: 0 the world, 1 the survivor, 2 the sandbox.</summary>
        public int Page { get; private set; }

        public void ShowPage(int page)
        {
            Page = Math.Max(0, Math.Min(Titles.Length - 1, page));
            for (int i = 0; i < Titles.Length; i++)
            {
                UiKit.Show(_pages[i], i == Page);
                UiKit.SetClass(_steps[i], "btn--selected", i == Page);
            }
            bool last = Page == Titles.Length - 1;
            UiKit.Show(_next, !last);
            _next.text = last ? "" : "Next: " + Titles[Page + 1];
            _start.text = last ? "Start" : "Start now";
            UiKit.SetClass(_start, "btn--primary", last);
            // Keys work at once, from the button that carries on.
            (last ? _start : _next).schedule.Execute(() => (last ? _start : _next).Focus());
        }

        /// <summary>The page before; from the first one, the main menu. Also Esc and the gamepad's way back (<see cref="UiManager"/> hears those).</summary>
        internal void Back()
        {
            if (Page > 0) ShowPage(Page - 1);
            else _ui.ShowMainMenu();
        }

        private void Start()
        {
            if (ShowProblem() != null) return;
            int seed = int.TryParse(_seed.value, out int v) ? v : NewGameSetup.SeedOf(_seed.value);
            _ui.App.StartNewGame(_setup.Preset, seed, _setup.Mode, _setup.World, _setup.Coast, setup: _setup);
        }

        // ------------------------------------------------------------------ the world

        private void WorldPage(VisualElement page)
        {
            page.Add(UiKit.Text("How harsh is it?", "subtitle"));
            Cards(page, new[]
            {
                Preset(DifficultyPreset.Exploration, "Fewer infected, generous loot, slow hunger and thirst. Time can be stopped in the strategic view."),
                Preset(DifficultyPreset.Survival, "The intended experience. Death leaves what you carried where you fell; your base stays."),
                Preset(DifficultyPreset.Hardcore, "More and deadlier infected, scarce loot, fast needs. Death ends the run.")
            }, () => (int)_setup.Preset, v => _setup.Preset = (DifficultyPreset)v);
            page.Add(UiKit.Text("Every one of these rules can be changed on the Sandbox page, and most of them later from the pause menu.", "muted"));

            page.Add(UiKit.Text("Where?", "subtitle"));
            Cards(page, new[]
            {
                (4, "Kessel Coast", "10 × 10 km. Northbridge, coastal towns, farms, rail, ferries and flights. You start at a bus stop in Gullhaven, near your house. Geography © OpenStreetMap contributors · openstreetmap.org/copyright", ""),
                (3, "Kessel Basin", "64 × 64 km, made as you travel: snowy mountains, a high moor, a lake district, red badlands, marshes and a coast, a dozen towns, and the metropolis of Kesselmouth.", ""),
                (2, "Greater Millbrook", "2 × 2 km: the valley, a river and reservoir, the towns of Ashford and Eastgate, Pinecrest in the mountains, farms and a research station.", ""),
                (1, "Millbrook Valley", "The original 512 m valley: a small, dense start.", "")
            }, () => _setup.Coast && _setup.World == 3 ? 4 : _setup.World, v =>
            {
                _setup.World = v == 4 ? 3 : v;
                _setup.Coast = v == 4;
            });

            page.Add(UiKit.Text("Which game?", "subtitle"));
            Cards(page, new[]
            {
                ((int)GameMode.Survival, "Survival", _ui.App.Input.Hint("Every rule applies. Developer tools can be turned on later (F6), which marks the save."), ""),
                ((int)GameMode.Creative, "Creative", _ui.App.Input.Hint("Free, instant building with every blueprint, no harm, item and teleport tools (F6) and free flight (F7). Saves are marked Creative."), "")
            }, () => (int)_setup.Mode, v => _setup.Mode = (GameMode)v);
        }

        private void Seed(VisualElement page)
        {
            page.Add(UiKit.Text("World seed", "subtitle"));
            var row = page.Put(UiKit.Div("row"));
            _seed = row.Put(new TextField { value = NewSeed() });
            _seed.AddToClassList("newgame-seed");
            row.Add(UiKit.Btn("Another", () => _seed.value = NewSeed(), "btn--small"));
            row.Add(UiKit.Text("A number or a word. The same one makes the same world again.", "muted"));
        }

        private static string NewSeed() => UnityEngine.Random.Range(1, 99999).ToString();

        private static (int, string, string, string) Preset(DifficultyPreset p, string text)
        {
            GameSettings s = GameSettings.FromPreset(p);
            return ((int)p, p.ToString(), text, $"Infected\u00A0×{s.EnemyDensity:0.#} · loot\u00A0×{s.LootAbundance:0.#} · needs\u00A0×{s.SurvivalDrain:0.#} · harm\u00A0×{s.EnemyDamage:0.#}");
        }

        /// <summary>A row of cards of which one is chosen; choosing tells every section to look again.</summary>
        private void Cards(VisualElement page, (int Value, string Name, string Text, string Numbers)[] cards, Func<int> chosen, Action<int> choose)
        {
            var row = page.Put(UiKit.Div("cards"));
            UiKit.SetClass(row, "cards--four", cards.Length == 4);
            var buttons = new List<(int Value, Button Card)>();
            void Mark()
            {
                foreach ((int value, Button card) in buttons) UiKit.SetClass(card, "btn--selected", value == chosen());
            }
            foreach ((int value, string name, string text, string numbers) in cards)
            {
                int v = value;
                Button card = row.Put(Card(name, "", () =>
                {
                    choose(v);
                    Mark();
                    _setup.Refresh();
                }));
                card.Add(Quiet(UiKit.Text(text, "card-text")));
                if (numbers.Length > 0) card.Add(Quiet(UiKit.Text(numbers, "card-numbers")));
                buttons.Add((value, card));
            }
            Mark();
        }

        /// <summary>A button with a heading (and a short word at its right end) that more lines can be added to.</summary>
        internal static Button Card(string name, string right, Action onClick)
        {
            Button card = UiKit.Btn("", onClick, "card");
            var head = card.Put(UiKit.Div("row"));
            head.pickingMode = PickingMode.Ignore;
            head.Add(Quiet(UiKit.Text(name, "card-title")));
            if (!string.IsNullOrEmpty(right)) head.Add(Quiet(UiKit.Text(right, "card-right")));
            return card;
        }

        internal static Label Quiet(Label l)
        {
            l.pickingMode = PickingMode.Ignore;
            return l;
        }
    }
}
