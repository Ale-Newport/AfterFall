using System.Collections.Generic;
using Afterfall.Domain.Events;
using Afterfall.Domain.Progress;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// The journal (J): every objective of this world under its heading, ticked when met, with what it teaches, and beside
    /// them what the game has told the survivor so far.
    /// </summary>
    public sealed class JournalWindow : WindowBase
    {
        private sealed class Row
        {
            public ObjectiveDefinition Objective;
            public VisualElement Root, Mark, Heading;
            public Label Text, When, Teach;
            public int Progress = -1;
            public bool Met, Next;
        }

        private readonly Journal _journal;
        private readonly Label _summary;
        private readonly List<Row> _rows = new List<Row>();
        private readonly VisualElement _messages;
        private readonly HomeNote _home;
        private int _messagesShown = -1;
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
            _home = Root.Put(new HomeNote(gc, false));
            var pages = Root.Put(UiKit.Div("journal-pages"));
            var scroll = pages.Put(new ScrollView(ScrollViewMode.Vertical).Reading());
            scroll.AddToClassList("journal-objectives");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            var told = pages.Put(UiKit.Div("col", "journal-messages"));
            told.Add(UiKit.Text("Messages", "subtitle"));
            var log = told.Put(new ScrollView(ScrollViewMode.Vertical).Reading());
            log.AddToClassList("grow");
            log.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            _messages = log.contentContainer;
            string group = null;
            Label heading = null;
            foreach (ObjectiveDefinition o in _journal.All)
            {
                if (o.Group != group)
                {
                    group = o.Group;
                    heading = scroll.Put(UiKit.Text(group, "subtitle"));
                }
                var row = new Row { Objective = o, Heading = heading, Root = scroll.Put(UiKit.Div("journal-row")) };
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

        /// <summary>Everything told in this game, the newest first.</summary>
        private void ShowMessages()
        {
            MessageFeed feed = Ui.Feed;
            if (_messagesShown == feed.LogVersion) return;
            _messagesShown = feed.LogVersion;
            _messages.Clear();
            if (feed.Log.Count == 0) _messages.Add(UiKit.Text("Nothing yet.", "muted"));
            for (int i = feed.Log.Count - 1; i >= 0; i--)
            {
                LoggedMessage m = feed.Log[i];
                var row = _messages.Put(UiKit.Div("journal-message", "toast--" + m.Severity));
                row.Add(UiKit.Text(m.When + (m.Count > 1 ? $"  ·  {m.Count} times" : ""), "journal-message-when"));
                row.Add(UiKit.Text("", "wrap").Keyed(() => Gc.Input.Hint(m.Text)));
            }
        }

        public override void Refresh()
        {
            ShowMessages();
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.5f;
            _home.Refresh();
            ObjectiveDefinition next = _journal.Next;
            int met = 0, count = 0;
            // What can no longer be met is left out, and its heading with it when nothing else stands under it.
            VisualElement heading = null;
            bool any = false;
            foreach (Row r in _rows)
            {
                ObjectiveDefinition o = r.Objective;
                if (r.Heading != heading)
                {
                    if (heading != null) UiKit.Show(heading, any);
                    heading = r.Heading;
                    any = false;
                }
                bool missed = _journal.Missed(o);
                UiKit.Show(r.Root, !missed);
                if (missed) continue;
                any = true;
                count++;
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
            if (heading != null) UiKit.Show(heading, any);
            _summary.text = met == count ? "Everything here is done. What comes next is yours to decide."
                : $"Day {Gc.Session.World.Clock.Day} · {met} of {count} done. None of it is compulsory, and there is no reward but knowing how.";
        }
    }
}
