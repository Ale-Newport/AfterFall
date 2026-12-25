using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    public static partial class MenuScreens
    {
        static partial void ScavengingOptions(List<WorldOption> options)
        {
            options.Add(new WorldOption
            {
                Group = "Scavenging", Label = "Looting takes time",
                Hint = "Taking things out of a container takes a moment for each, longer for heavy ones, and makes a little noise.",
                Choices = new[] { "Instant", "Timed" }, Live = true,
                Read = s => s.TimedLooting ? 1 : 0, Write = (s, i) => s.TimedLooting = i == 1
            });
            options.Add(new WorldOption
            {
                Group = "Scavenging", Label = "Locked houses",
                Hint = "Some street doors on the coast are locked. Find the key next door, slip the latch or force them, and mind the alarm.",
                Choices = new[] { "All open", "Some locked" },
                Read = s => s.LockedHouses ? 1 : 0, Write = (s, i) => s.LockedHouses = i == 1,
                Applies = setup => setup.World == 3 && setup.Coast
            });
        }
    }

    public sealed partial class SettingsWindow
    {
        partial void ScavengingSettings(AppSettings s)
        {
            var line = _body.Put(new Toggle("Show the journal's next step above the vitals") { value = s.ShowObjective });
            line.RegisterValueChangedCallback(e => { s.ShowObjective = e.newValue; Apply(); });
        }
    }
}
