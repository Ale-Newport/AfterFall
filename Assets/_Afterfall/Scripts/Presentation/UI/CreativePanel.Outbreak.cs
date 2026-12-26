using System.Globalization;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // Moving the fall of the coast along.
    public sealed partial class CreativePanel
    {
        private void OutbreakRow(VisualElement column)
        {
            if (!OutbreakTimeline.Supports(_gc.Session.World)) return;
            column.Add(UiKit.Text("Outbreak", "subtitle"));
            Label state = column.Put(UiKit.Text("", "muted", "wrap"));
            VisualElement begin = column.Put(UiKit.Div("row", "wrap-row"));
            begin.Add(UiKit.Btn("Start: first days", () => Report(_gc.Session.Creative.StartOutbreak(OutbreakMode.FirstDays)), "btn--small"));
            begin.Add(UiKit.Btn("Start: weeks later", () => Report(_gc.Session.Creative.StartOutbreak(OutbreakMode.WeeksLater)), "btn--small"));
            VisualElement move = column.Put(UiKit.Div("row", "wrap-row"));
            move.Add(UiKit.Btn("Next stage here", () => Report(_gc.Session.Creative.NextOutbreakStageHere()), "btn--small"));
            move.Add(UiKit.Text("Day", "muted"));
            var day = move.Put(new TextField { value = "1" });
            day.style.width = 70;
            move.Add(UiKit.Btn("Set", () =>
            {
                if (!int.TryParse(day.value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int d))
                    _gc.Toast("Type a day of the outbreak from 1 to 60.", Severity.Warning);
                else Report(_gc.Session.Creative.SetOutbreakDay(d));
            }, "btn--small"));
            void Show()
            {
                OutbreakTimeline timeline = _gc.Session.Outbreak;
                UiKit.Show(begin, timeline == null);
                UiKit.Show(move, timeline != null);
                if (timeline == null)
                {
                    state.text = "This game has no outbreak.";
                    return;
                }
                Afterfall.Core.Vec3 at = _gc.Session.Player.Position;
                double now = _gc.Session.Now;
                OutbreakTimeline.Place here = timeline.PlaceAt(at.X, at.Z), next = timeline.NextFall(now);
                state.text = $"Day {(int)System.Math.Floor(timeline.Hours(now) / 24) + 1} of the outbreak. {here.Name}: {OutbreakWords.Label(timeline.StageOf(here, now))}." +
                    (next == null ? "" : $" Next to fall: {next.Name}, {timeline.When(timeline.TimeOf(next.FallsAt))}.");
            }
            Show();
            column.schedule.Execute(Show).Every(500);
            CityEventRow(column);
        }
    }
}
