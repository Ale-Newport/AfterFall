using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    public static partial class MenuScreens
    {
        static partial void ConditionOptions(List<WorldOption> options)
        {
            string[] offOn = { "Off", "On" };
            options.Add(new WorldOption
            {
                Group = "Survivor", Label = "Sleep needed", Choices = offOn, Live = true,
                Hint = "You grow tired over the day and need a night's sleep. Off: you can still sleep to pass the time.",
                Read = s => s.SleepNeeded ? 1 : 0, Write = (s, i) => s.SleepNeeded = i == 1
            });
            options.Add(new WorldOption
            {
                Group = "Survivor", Label = "Panic and stress", Choices = offOn, Live = true,
                Hint = "Pain, panic, stress and boredom affect how you move, fight, aim and work.",
                Read = s => s.Nerves ? 1 : 0, Write = (s, i) => s.Nerves = i == 1
            });
            options.Add(new WorldOption
            {
                Group = "Survivor", Label = "The infection", Choices = new[] { "Off", "Bites", "Bites and scratches" }, Live = true,
                Hint = "A bite kills within three days, and nothing cures it. What you become keeps your belongings until you put it down. Scratches can carry it too if you choose so.",
                Read = s => (int)s.Infection, Write = (s, i) => s.Infection = (InfectionMode)i
            });
        }
    }

    public sealed partial class SettingsWindow
    {
        partial void ConditionSettings(AppSettings s)
        {
            var panic = _body.Put(new Slider("Panic effects (dark edges, heartbeat)", 0f, 1f) { fill = true, value = s.PanicEffects });
            panic.RegisterValueChangedCallback(e => { s.PanicEffects = e.newValue; Apply(); });
        }
    }
}
