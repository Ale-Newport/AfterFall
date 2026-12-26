using Afterfall.Domain.Events;
using Afterfall.Domain.Survival;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The messages at the edge of the screen (MessageFeed decides which), and where they and the readouts go while a window
    // is open: never over its title or its buttons, and nothing half behind it. Under a wide window stand, from its edge down,
    // the row with the vitals and the messages and, with a gamepad, the line that says what its buttons do; the windows end
    // higher then ("helped" in the style sheet).
    public sealed partial class UiManager
    {
        /// <summary>Room the column of messages takes at the right edge.</summary>
        private const float ColumnWidth = 470f, ColumnHeight = 270f;

        /// <summary>A message longer than this many letters is set in smaller ones where all of them are small.</summary>
        private const int LongMessage = 105;

        /// <summary>The narrowest the column of messages gets, right of a window, before it goes under it.</summary>
        private const float LeastColumn = 300f;

        private readonly Label[] _toastLines = new Label[MessageFeed.MostShown];
        private readonly float[] _toastFade = new float[MessageFeed.MostShown];
        private VisualElement _toastColumn;
        private int _toastsDrawn = -1;
        private Rect _arrangedFor, _arrangedOn;
        private bool _arrangedHelp, _arranged, _toastsHeld;

        /// <summary>What the game has to say: the lines on the screen and the log of all of them.</summary>
        public MessageFeed Feed { get; } = new MessageFeed();

        private void BuildMessages()
        {
            _toastColumn = _toastLayer.Put(UiKit.Div("toasts"));
            _toastColumn.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < _toastLines.Length; i++)
            {
                _toastLines[i] = _toastColumn.Put(UiKit.Text("", "toast"));
                _toastLines[i].pickingMode = PickingMode.Ignore;
                UiKit.Show(_toastLines[i], false);
                _toastFade[i] = 1f;
            }
        }

        /// <summary>
        /// Shows a message at the edge of the screen; in a game it is also kept in the journal's log. One that
        /// <paramref name="outlasts"/> the game is about its file.
        /// </summary>
        public void Toast(string message, Severity severity = Severity.Info, Wound wound = null, bool outlasts = false)
        {
            if (string.IsNullOrEmpty(message)) return;
            string when = Game != null && Game.Session != null ? Game.Session.World.Clock.Stamp() : null;
            Feed.Post(message, severity, Time.unscaledTime, when, wound, outlasts);
        }

        /// <summary>What the game reports: on the screen and in the log, or only in the log when a page of its own says it.</summary>
        public void Tell(Notification n)
        {
            if (n.LogOnly) Feed.Keep(n.Message, n.Severity, Game.Session.World.Clock.Stamp());
            else Toast(n.Message, n.Severity, n.Wound);
        }

        private void UpdateMessages()
        {
            Arrange();
            // Nothing is told over the loading page or the page of a death; it is told when there is something to see again.
            bool page = _loading.style.display != DisplayStyle.None || (Game != null && Game.Session != null && Game.IsDead);
            if (page != _toastsHeld)
            {
                _toastsHeld = page;
                UiKit.Show(_toastColumn, !page);
            }
            if (page)
            {
                Feed.Hold(Time.unscaledDeltaTime);
                return;
            }
            float now = Time.unscaledTime;
            Feed.Tick(now);
            bool draw = _toastsDrawn != Feed.Version;
            _toastsDrawn = Feed.Version;
            for (int i = 0; i < _toastLines.Length; i++)
            {
                Label l = _toastLines[i];
                FeedLine line = i < Feed.Shown.Count ? Feed.Shown[i] : null;
                if (draw)
                {
                    UiKit.Show(l, line != null);
                    if (line != null)
                    {
                        l.text = App.Input != null ? App.Input.Hint(line.Shown) : line.Shown;
                        UiKit.SetClass(l, "toast--long", l.text.Length > LongMessage);
                        UiKit.SetClass(l, "toast--Success", line.Severity == Severity.Success);
                        UiKit.SetClass(l, "toast--Warning", line.Severity == Severity.Warning);
                        UiKit.SetClass(l, "toast--Danger", line.Severity == Severity.Danger);
                    }
                }
                if (line == null) continue;
                float fade = Mathf.Clamp01(Mathf.Min((float)(now - line.Since) / 0.15f, (float)(line.Until - now) / 0.5f));
                if (fade == _toastFade[i]) continue;
                _toastFade[i] = fade;
                l.style.opacity = fade;
            }
        }

        /// <summary>The window, or the page of the main menu, that has the screen now; empty without one.</summary>
        private Rect Covered()
        {
            Rect r = default;
            if (_window != null && !WindowsHidden) r = _window.Root.worldBound;
            else if (_menuPage && _mainMenu != null && _mainMenu.childCount > 0) r = _mainMenu[_mainMenu.childCount - 1].worldBound;
            return r.width > 1f && r.height > 1f ? r : default;
        }

        /// <summary>
        /// Lays the messages and the vitals out around an open window. Narrow windows leave the corners alone; a wide one has the
        /// vitals in one row under its left side and the messages under its right.
        /// </summary>
        private void Arrange()
        {
            Rect screen = _root.worldBound, window = Covered();
            if (!(screen.width > 1f)) return;
            // The line comes and goes with lists and focus; its place does not.
            bool help = UsingPad;
            if (window.width > 0f) _hud?.Clear(window, help);
            if (_arranged && window == _arrangedFor && screen == _arrangedOn && help == _arrangedHelp) return;
            _arranged = true;
            if (screen != _arrangedOn)
            {
                UiKit.SetClass(_windowLayer, "tight", screen.width < TightBelow);
            }
            UiKit.SetClass(_windowLayer, "helped", help);
            _arrangedFor = window;
            _arrangedOn = screen;
            _arrangedHelp = help;

            var corner = new Rect(screen.xMax - ColumnWidth, screen.yMin + 40f, ColumnWidth, ColumnHeight);
            bool cut = window.width > 0f && window.Overlaps(corner);
            float free = screen.xMax - window.xMax - 30f;
            bool beside = !cut || free >= LeastColumn;
            var foot = new WindowFoot(window.width > 0f ? screen.yMax - window.yMax : 0f, window.xMin - screen.xMin, window.width, screen.width, help,
                _hud != null && _hud.InCorner(window, screen), _hud != null && !help ? _hud.HotbarEnd(window) - screen.xMin : 0f, _hud != null ? _hud.MapStands(window, screen) : 0f);
            _hud?.SetWindow(window, screen, foot, !beside);
            UiKit.SetClass(_toastColumn, "toasts--row", !beside && foot.Row);
            UiKit.SetClass(_toastColumn, "toasts--over", !beside && !foot.Row);
            UiKit.SetClass(_toastColumn, "toasts--small", !beside && foot.Small);
            IStyle s = _toastColumn.style;
            if (beside)
            {
                s.left = s.right = s.top = s.bottom = s.width = StyleKeyword.Null;
                if (cut) s.width = free;
                Feed.Room = MessageFeed.MostShown;
                return;
            }
            s.top = StyleKeyword.Auto;
            s.left = StyleKeyword.Auto;
            // Over a page of the main menu they stand between the buttons of the foot row, not on them.
            s.right = !foot.Row && _window == null ? screen.xMax - window.xMax + window.width * 0.25f : foot.Right;
            s.bottom = foot.Bottom;
            s.width = foot.Width;
            Feed.Room = foot.Messages;
        }
    }
}
