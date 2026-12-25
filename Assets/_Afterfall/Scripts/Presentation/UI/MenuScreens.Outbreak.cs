using System.Collections.Generic;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The fall of Kessel Coast on the New Game screen.
    public static partial class MenuScreens
    {
        private static readonly float[] Paces = { .5f, 1f, 2f };

        private static bool HasOutbreak(NewGameSetup setup) => setup.Coast && setup.World == 3;

        static partial void OutbreakSection(VisualElement column, NewGameSetup setup)
        {
            OutbreakMode chosen = OutbreakMode.FirstDays;
            var box = column.Put(UiKit.Div("col"));
            var row = box.Put(UiKit.Div("row"));
            row.Add(UiKit.Text("Outbreak", "muted"));
            var buttons = new Dictionary<OutbreakMode, Button>();
            Label about = null;
            void Select(OutbreakMode mode)
            {
                chosen = mode;
                foreach (KeyValuePair<OutbreakMode, Button> kv in buttons) UiKit.SetClass(kv.Value, "btn--selected", kv.Key == mode);
                about.text = mode == OutbreakMode.FirstDays
                    ? "First days: you arrive while the cities still live. They fall one district at a time over the first week, and you choose where to be when they do."
                    : mode == OutbreakMode.WeeksLater
                    ? "Weeks later: nearly everywhere has fallen. No buses, few survivors, and the streets are full of infected."
                    : "No story: traffic, people and infected share the city for as long as you play.";
            }
            foreach ((OutbreakMode mode, string name) in new[]
                { (OutbreakMode.FirstDays, "First days"), (OutbreakMode.WeeksLater, "Weeks later"), (OutbreakMode.Off, "No story") })
            {
                OutbreakMode m = mode;
                buttons[m] = row.Put(UiKit.Btn(name, () => Select(m)));
            }
            about = box.Put(UiKit.Text("", "muted", "wrap"));
            Select(chosen);
            void Show() => UiKit.Show(box, HasOutbreak(setup));
            setup.Changed += Show;
            Show();
            setup.Settings.Add(s => s.Outbreak = HasOutbreak(setup) ? chosen : OutbreakMode.Off);
        }

        static partial void OutbreakOptions(List<WorldOption> options)
        {
            options.Add(new WorldOption
            {
                Group = "Outbreak",
                Label = "How fast it spreads",
                Hint = "How soon each district of Kessel Coast falls after the first day. Slow takes twice as long, fast half.",
                Choices = new[] { "Slow", "Normal", "Fast" },
                Read = s => s.OutbreakPace < .75f ? 0 : s.OutbreakPace > 1.5f ? 2 : 1,
                Write = (s, i) => s.OutbreakPace = Paces[i < 0 ? 0 : i > 2 ? 2 : i],
                Applies = HasOutbreak
            });
            options.Add(new WorldOption
            {
                Group = "Outbreak",
                Label = "Power and water",
                Hint = "When they fail for good. Normal: a district's power goes 8 to 30 hours after it has fallen, its taps run dry one to three days later. A village that holds out keeps both.",
                Choices = new[] { "Already off", "Normal", "Two weeks later", "Never" },
                Read = s => s.Mains == MainsEnd.FromTheStart ? 0 : s.Mains == MainsEnd.WeeksLater ? 2 : s.Mains == MainsEnd.Never ? 3 : 1,
                Write = (s, i) => s.Mains = i == 0 ? MainsEnd.FromTheStart : i == 2 ? MainsEnd.WeeksLater : i == 3 ? MainsEnd.Never : MainsEnd.AfterTheFall,
                Applies = HasOutbreak
            });
            options.Add(new WorldOption
            {
                Group = "Outbreak",
                Label = "City events",
                Hint = "Helicopters, sirens, shots, church bells and house fires that nobody asked for. Each is a real noise: the infected near it go there.",
                Choices = new[] { "Off", "Rare", "Normal" },
                Read = s => s.CityEvents == CityEventRate.Off ? 0 : s.CityEvents == CityEventRate.Rare ? 1 : 2,
                Write = (s, i) => s.CityEvents = i == 0 ? CityEventRate.Off : i == 1 ? CityEventRate.Rare : CityEventRate.Normal,
                Applies = HasOutbreak
            });
        }
    }
}
