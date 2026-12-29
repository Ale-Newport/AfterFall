using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The survivor's home in the journal and beside the map: which building it is, how its street doors and ground floor windows
    /// stood when they were last there, and the button that marks the building they are in.
    /// </summary>
    internal sealed class HomeNote : VisualElement
    {
        private readonly GameController _gc;
        private readonly Label _title, _text;
        private readonly Button _mark, _forget, _way;

        public HomeNote(GameController gc, bool onMap)
        {
            _gc = gc;
            style.flexShrink = 0;
            if (!onMap) style.marginBottom = 8;
            _title = this.Put(UiKit.Text("Home", "subtitle"));
            _text = this.Put(UiKit.Text("", "wrap"));
            var row = this.Put(UiKit.Div("row"));
            row.style.flexWrap = Wrap.Wrap;
            _mark = row.Put(UiKit.Btn("Make this building my home", () => Do(_gc.Session.MarkHome()), "btn--small"));
            _way = row.Put(UiKit.Btn("Waypoint to it", () => Do(_gc.Session.SetWaypoint(_gc.Session.World.Safehouse.Position, "Home")), "btn--small"));
            _forget = row.Put(UiKit.Btn("No longer my home", () => Do(_gc.Session.ForgetHome()), "btn--small"));
            Refresh();
        }

        private void Do(OpResult r)
        {
            if (r.Message.Length > 0) _gc.Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
            Refresh();
        }

        public void Refresh()
        {
            Safehouse home = _gc.Session.World.Safehouse;
            bool there = _gc.Session.AtMarkedHome, inside = there || _gc.Session.HouseAround(out _) != null;
            Set(_title, home == null ? "Home" : "Home: " + home.Name);
            if (home == null) Set(_text, inside ? "You are in a building. Mark it to keep track of its doors and windows." : StartingHouse.NoHomeYet(_gc.Session.World));
            else
            {
                double ago = _gc.Session.Now - home.SeenAt;
                Set(_text, (there || ago < 5.0 ? "" : $"When you were last there (day {_gc.Session.World.Clock.DayAt(home.SeenAt)}): ") + home.Reading.Describe());
            }
            UiKit.Show(_mark, inside && !there);
            UiKit.Show(_way, home != null && !there);
            UiKit.Show(_forget, home != null);
        }

        // A label that is set is laid out again, changed or not.
        private static void Set(Label label, string text)
        {
            if (label.text != text) label.text = text;
        }
    }
}
