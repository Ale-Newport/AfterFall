using System.Collections.Generic;
using Afterfall.Domain.Progress;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>The journal (J): every objective of this world under its heading, ticked when met, with what it teaches.</summary>
    public sealed class JournalWindow : WindowBase
    {
        private sealed class Row
        {
            public ObjectiveDefinition Objective;
            public VisualElement Root, Mark;
            public Label Text, When, Teach;
            public int Progress = -1;
            public bool Met, Next;
        }

        private readonly Journal _journal;
        private readonly Label _summary;
        private readonly List<Row> _rows = new List<Row>();
        private float _next;

        public JournalWindow(UiManager ui, GameController gc) : base(ui, gc, "Journal")
        {
            _journal = gc.Session.Journal;
            var head = Root.Put(UiKit.Div("row"));
            _summary = head.Put(UiKit.Text("", "muted"));
            head.Add(UiKit.Div("spacer"));
            var line = head.Put(new Toggle("Show the next step on the screen") { value = gc.Settings.ShowObjective });
            line.RegisterValueChangedCallback(e =>
            {
                gc.Settings.ShowObjective = e.newValue;
                gc.Settings.Save();
            });
            var scroll = Root.Put(new ScrollView(ScrollViewMode.Vertical));
            scroll.style.flexGrow = 1;
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            string group = null;
            foreach (ObjectiveDefinition o in _journal.All)
            {
                if (o.Group != group)
                {
                    group = o.Group;
                    scroll.Add(UiKit.Text(group, "subtitle"));
                }
                var row = new Row { Objective = o, Root = scroll.Put(UiKit.Div("journal-row")) };
                row.Mark = row.Root.Put(UiKit.Div("journal-mark"));
                var text = row.Root.Put(UiKit.Div("col", "grow"));
                text.style.flexShrink = 1;
                var title = text.Put(UiKit.Div("row"));
                row.Text = title.Put(UiKit.Text("", "journal-text"));
                row.When = title.Put(UiKit.Text("", "muted"));
                row.Teach = text.Put(UiKit.Text("", "muted"));
                _rows.Add(row);
            }
        }

        public override void Refresh()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            ObjectiveDefinition next = _journal.Next;
            int met = 0;
            foreach (Row r in _rows)
            {
                ObjectiveDefinition o = r.Objective;
                r.Teach.text = Gc.Input.Hint(o.Teach);
                bool done = _journal.Met(o), isNext = o == next;
                int progress = _journal.Progress(o);
                if (done) met++;
                if (progress == r.Progress && done == r.Met && isNext == r.Next) continue;
                r.Progress = progress;
                r.Met = done;
                r.Next = isNext;
                r.Text.text = o.Text + (o.Count > 1 && !done ? $" ({progress}/{o.Count})" : "");
                r.When.text = done && Gc.Session.World.ObjectivesMet.TryGetValue(o.Id, out double at) && at >= 0.0 ? "  day " + Gc.Session.World.Clock.DayAt(at) : "";
                UiKit.SetClass(r.Mark, "journal-mark--done", done);
                UiKit.SetClass(r.Root, "journal-row--done", done);
                UiKit.SetClass(r.Root, "journal-row--next", isNext);
                UiKit.SetClass(r.Root, "journal-row--later", !done && !_journal.Offered(o));
            }
            _summary.text = met == _rows.Count ? "Everything here is done. What comes next is yours to decide."
                : $"Day {Gc.Session.World.Clock.Day} · {met} of {_rows.Count} done. None of it is compulsory, and there is no reward but knowing how.";
        }
    }
}
