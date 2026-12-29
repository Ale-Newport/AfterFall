using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Services;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    /// <summary>The table of an evacuation post: a name on the list, and a seat on the bus. Later, what still lies on it.</summary>
    public sealed class EvacuationWindow : WindowBase
    {
        private readonly EvacuationPost _post;
        private readonly Label _status, _text, _why;
        private readonly Button _register, _board;

        public EvacuationWindow(UiManager ui, GameController gc, EvacuationPost post)
            : base(ui, gc, "Evacuation post", "window--one")
        {
            _post = post;
            // On a large interface the head of the window has no room for the name of the town.
            Root.Add(UiKit.Text(post.Name, "muted"));
            _status = Root.Put(UiKit.Text("", "muted"));
            _text = Root.Put(UiKit.Text("", "wrap"));
            var row = Root.Put(UiKit.Div("row"));
            _register = row.Put(UiKit.Btn("Put your name down", () =>
            {
                OpResult r = gc.Session.Register(post);
                if (r.Ok) gc.Player.Act(BodyAction.Reach, post.At.ToUnity());
                Report(r);
                Refresh();
            }));
            _board = row.Put(UiKit.Btn("Board the bus", Board));
            _why = Root.Put(UiKit.Text("", "muted", "wrap"));
        }

        internal static string PromptOf(GameSession session, EvacuationPost post) =>
            session.StageOf(post) == PostStage.Open ? $"[E] Evacuation post · {(session.Registered ? "Board the bus" : "Put your name down")}" : "[E] Look at the table";

        private void Board()
        {
            OpResult check = Gc.Session.CheckLeave(_post);
            if (!check.Ok)
            {
                Report(check);
                return;
            }
            Ui.Ask("Leave Kessel Coast?", "The bus takes you out of the region for good, and this run ends here. Everything and everyone you leave behind stays behind." +
                (Gc.Session.World.Settings.Permadeath ? " Its saves are deleted, as at the end of every run with one life." : " Your saves stay, so you can go back to before this."),
                "Get on the bus", () =>
                {
                    OpResult r = Gc.Session.LeaveRegion(_post);
                    if (!r.Ok) Report(r);
                }, "Stay");
        }

        public override void Refresh()
        {
            GameSession session = Gc.Session;
            string leaves = session.Outbreak.When(session.Outbreak.TimeOf(_post.LeavesAt));
            PostStage stage = session.StageOf(_post);
            bool open = stage == PostStage.Open;
            UiKit.Show(_register, open);
            UiKit.Show(_board, open);
            if (!open)
            {
                _status.text = $"{session.World.Clock.FormatTime()} · The last bus left {leaves}";
                _text.text = stage == PostStage.Abandoned
                    ? "The list still lies on the table, held down by a stone. The names on the last page are not crossed out. Behind the tents stand the crates that did not fit on the bus."
                    : Gc.Evacuation.StillThere(_post) ? "The soldier at the table has shut the list. \"The last bus is full. Nobody else gets a seat.\""
                    : "The table is empty. In the dust of the yard are the tracks of a bus.";
                _why.text = session.Registered ? "Your name is on the first page." : "";
                return;
            }
            _status.text = $"{session.World.Clock.FormatTime()} · Buses leave when they are full · The last one leaves on {leaves}";
            _text.text = session.Registered
                ? "Your name is on the list: there is a seat for you on any bus, here or at another post, until the last one has gone."
                : "\"Name? Any bites?\" The soldier at the table looks you over. Whoever is on the list gets a ration pack and a seat on any bus, today or later.";
            _register.SetEnabled(!session.Registered);
            OpResult check = session.CheckLeave(_post);
            _board.SetEnabled(check.Ok);
            _why.text = check.Ok ? "Boarding ends this run." : check.Message;
        }
    }
}
