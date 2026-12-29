using System;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Survival;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>How long to sleep, how well it will be, and why not now. Also a moment's rest, and making a bed the respawn point.</summary>
    public sealed class SleepWindow : WindowBase
    {
        private static readonly double[] Hours = { 1, 2, 4, 6, 8, 10 };

        private readonly SleepSpot _spot;
        private readonly Label _state, _quality, _problem;
        private readonly VisualElement _choices;
        private readonly Button _rested, _morning, _respawn;

        public SleepWindow(UiManager ui, GameController gc, SleepSpot spot)
            : base(ui, gc, "Sleep", "window--menu")
        {
            _spot = spot;
            // Under the title, where it can go on in a second line: a sleeping bag has a name longer than the head of so narrow a window.
            Root.Add(UiKit.Text(gc.Session.NameOf(spot), "muted"));
            _state = Root.Put(UiKit.Text("", "wrap"));
            _quality = Root.Put(UiKit.Text("", "muted", "wrap"));
            _problem = Root.Put(UiKit.Text("", "bad", "wrap"));
            _choices = Root.Put(UiKit.Div("col", "window-part"));
            _rested = _choices.Put(UiKit.Btn("", () => Sleep(0), "btn--primary"));
            _morning = _choices.Put(UiKit.Btn("", () => Sleep(gc.Session.HoursUntil(MorningHour))));
            var row = _choices.Put(UiKit.Div("row", "wrap-row"));
            foreach (double h in Hours)
            {
                double hours = h;
                row.Add(UiKit.Btn($"{h:0} h", () => Sleep(hours)));
            }
            Root.Add(UiKit.Btn("Sit down for a moment", Rest));
            if (spot.Bed.IsValid)
                _respawn = Root.Put(UiKit.Btn("Wake up here after a death", () =>
                {
                    Report(gc.Session.SetSpawnPoint(spot.Bed));
                    Refresh();
                }));
            Root.Add(UiKit.Text("Time passes while you sleep: fires burn down, colonists work, and the infected move. Danger wakes you.", "muted", "wrap"));
        }

        /// <summary>When "until morning" ends: first light, and never a sleep of minutes.</summary>
        public const double MorningHour = 7.0;

        private void Sleep(double hours)
        {
            OpResult r = Gc.StartSleep(_spot, hours);
            if (!r.Ok) Report(r);
        }

        private void Rest()
        {
            OpResult r = Gc.Session.RestOn(_spot);
            Report(r);
            if (r.Ok) Ui.CloseWindow();
        }

        public override void Refresh()
        {
            GameSession s = Gc.Session;
            float fatigue = s.Player.Condition?.Fatigue ?? 0f;
            bool needed = s.SleepNeeded;
            float quality = s.SleepQuality(_spot);
            int tired = ConditionRules.Level(fatigue, ConditionRules.FatigueSteps);
            string feels = tired > 0 ? ConditionIcons.Name(ConditionIcon.Tired, tired).ToLowerInvariant() : "rested";
            _state.text = $"{s.World.Clock.FormatTime()} · " + (needed ? $"Fatigue {fatigue:0}% ({feels})" : "You need no sleep in this game, but you can pass the time.");
            _quality.text = needed ? SleepRules.Describe(quality) : "";
            OpResult can = s.CanSleep(_spot);
            _problem.text = can.Ok ? "" : can.Message;
            UiKit.Show(_problem, !can.Ok);
            _choices.SetEnabled(can.Ok);
            UiKit.Show(_rested, needed);
            _rested.text = $"Until rested (about {SleepRules.FormatHours(SleepRules.HoursToRest(fatigue, quality))})";
            double morning = s.HoursUntil(MorningHour);
            _morning.text = $"Until {MorningHour:00}:00 ({SleepRules.FormatHours(morning)})";
            _morning.SetEnabled(morning >= 0.5 && morning <= SleepRules.MaxHours);
            if (_respawn == null) return;
            bool mine = s.Player.SpawnStructureId == _spot.Bed;
            _respawn.SetEnabled(!mine);
            _respawn.text = mine ? "You wake up here after a death" : "Wake up here after a death";
        }
    }

    /// <summary>The dark while the survivor sleeps: the time, how long is left, and a way to wake up. Closing it wakes them.</summary>
    public sealed class SleepOverlay : IWindow
    {
        private readonly GameController _gc;
        private readonly Label _clock, _left;

        public SleepOverlay(GameController gc)
        {
            _gc = gc;
            Root = UiKit.Div("layer", "sleep");
            _clock = Root.Put(UiKit.Text("", "sleep-clock"));
            _left = Root.Put(UiKit.Text("", "muted"));
            var wake = Root.Put(UiKit.Btn("Wake up", () => _gc.Session.WakeUp("You wake up.", false), "btn--primary"));
            wake.style.marginTop = 26;
            Darken(0f);
            Refresh();
        }

        /// <summary>From nothing (0) to a black screen with the clock on it (1).</summary>
        public void Darken(float share) => Root.style.opacity = share;

        public VisualElement Root { get; }

        public void Refresh()
        {
            SleepState s = _gc.Session.Sleep;
            _clock.text = _gc.Session.World.Clock.FormatTime();
            if (s == null) return;
            double now = _gc.Session.World.Clock.GameHours;
            string fatigue = _gc.Session.SleepNeeded ? $" · fatigue {_gc.Session.Player.Condition?.Fatigue ?? 0f:0}%" : "";
            _left.text = $"Asleep for {SleepRules.FormatHours(now - s.From)}, {SleepRules.FormatHours(Math.Max(0.0, s.Until - now))} to go{fatigue}";
        }

        public void OnClose() => _gc.Session?.WakeUp("You wake up.", false);
    }
}
