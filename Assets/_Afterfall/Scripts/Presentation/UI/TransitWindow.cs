using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>Both buttons use the same clock and route distances. Freight leaves the player here.</summary>
    public sealed class TransitWindow : WindowBase
    {
        private readonly TransitStop _from;
        private readonly Structure _desk;
        private readonly Label _status;
        private readonly List<(TransitStop Stop, Label Text, Button Board, Button Ship)> _routes = new List<(TransitStop, Label, Button, Button)>();

        public TransitWindow(UiManager ui, GameController gc, TransitStop from, Structure desk)
            : base(ui, gc, from.Name + " · " + from.Mode, "window--one")
        {
            _from = from;
            _desk = desk;
            _status = Root.Put(UiKit.Text("", "muted"));
            Root.Add(UiKit.Text("Board on foot. Send ships what lies in the freight crate without you.", "muted"));
            var freight = Root.Put(UiKit.Div("row"));
            freight.Add(UiKit.Btn("Load or collect freight", () => ui.OpenContainer(desk.Storage.Id, from.Name, () =>
                gc.Player.Act(BodyAction.Reach, from.Position.ToUnity())), "btn--small"));
            Root.Add(UiKit.Text("Where to?", "subtitle"));
            var list = Root.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            foreach (var stop in ((BasinWorld)gc.Session.World.Layout.Chunks).Stops)
            {
                if (stop == from || stop.Mode != from.Mode) continue;
                var row = list.Put(UiKit.Div("list-item"));
                var words = row.Put(UiKit.Div("col", "list-words"));
                words.Add(UiKit.Text(stop.Name));
                var label = words.Put(UiKit.Text("", "muted", "list-about"));
                var board = row.Put(UiKit.Btn("Board", () => gc.StartCoroutine(gc.Travel(from, stop)), "btn--small", "btn--primary"));
                var send = row.Put(UiKit.Btn("Send", () => { Report(gc.Session.Dispatch(from, stop)); Refresh(); }, "btn--small"));
                _routes.Add((stop, label, board, send));
            }
        }

        public override void Refresh()
        {
            var session = Gc.Session;
            int waiting = 0;
            foreach (var load in session.World.Freight)
                if (load.Destination == _from.Key) waiting++;
            _status.text = $"{session.World.Clock.FormatTime()} · Every {_from.Interval} min · Crate {_desk.Storage.TotalWeight:0.0} kg · Incoming {waiting}";
            foreach (var row in _routes)
            {
                OpResult service = session.Timetable(_from, row.Stop, out int travel, out double wait);
                bool ended = service.Code == "ended";
                double left = session.LastDeparture(_from, row.Stop) - session.Now;
                row.Text.text = ended ? service.Message :
                    $"Wait {System.Math.Ceiling(wait)} min · ride {travel} min" +
                    (left < 6 * session.World.Clock.SecondsPerGameHour ? $" · last departure {session.Outbreak.Hour(session.Now + left)}" : "");
                row.Board.SetEnabled(!ended);
                row.Ship.SetEnabled(!ended && !_desk.Storage.IsEmpty);
            }
        }
    }
}
