using Afterfall.Domain.Events;
using Afterfall.Domain.Survival;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The messages at the edge of the screen (MessageFeed decides which), and where they and the readouts go while a window
    // is open: never over its title or its buttons, and nothing half behind it.
    public sealed partial class UiManager
    {
        /// <summary>Height of a line of the row under a window, with its gap (panel units).</summary>
        private const float RowLine = 30f;

        /// <summary>Room the vitals need under a window, and the column of messages takes at the right edge.</summary>
        private const float VitalsRow = 42f, ColumnWidth = 470f, ColumnHeight = 270f;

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

        /// <summary>Shows a message at the edge of the screen; in a game it is also kept in the journal's log.</summary>
        public void Toast(string message, Severity severity = Severity.Info, Wound wound = null)
        {
            if (string.IsNullOrEmpty(message)) return;
            string when = Game != null && Game.Session != null ? Game.Session.World.Clock.Stamp() : null;
            Feed.Post(message, severity, Time.unscaledTime, when, wound);
        }

        private void UpdateMessages()
        {
            Arrange();
            // Nothing is told over the loading page; it is told when there is something to see again.
            bool loading = _loading.style.display != DisplayStyle.None;
            if (loading != _toastsHeld)
            {
                _toastsHeld = loading;
                UiKit.Show(_toastColumn, !loading);
            }
            if (loading)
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
            bool help = window.width > 0f && _padHelp.resolvedStyle.display != DisplayStyle.None;
            if (window.width > 0f) _hud?.Clear(window);
            if (_arranged && window == _arrangedFor && screen == _arrangedOn && help == _arrangedHelp) return;
            _arranged = true;
            if (screen != _arrangedOn) UiKit.SetClass(_windowLayer, "tight", screen.width < TightBelow);
            _arrangedFor = window;
            _arrangedOn = screen;
            _arrangedHelp = help;

            var corner = new Rect(screen.xMax - ColumnWidth, screen.yMin + 40f, ColumnWidth, ColumnHeight);
            bool cut = window.width > 0f && window.Overlaps(corner);
            float free = screen.xMax - window.xMax - 30f;
            bool beside = !cut || free >= LeastColumn;
            float strip = window.width > 0f ? screen.yMax - window.yMax : 0f, foot = help ? 40f : 8f;
            int lines = Mathf.FloorToInt((strip - foot - 2f) / RowLine);
            float vitals = Mathf.Clamp(window.width * 0.42f, 570f, 700f);
            _hud?.SetWindow(window, screen, strip >= VitalsRow + 6f, vitals);
            UiKit.SetClass(_toastColumn, "toasts--row", !beside && lines > 0);
            UiKit.SetClass(_toastColumn, "toasts--over", !beside && lines <= 0);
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
            // Over a page of the main menu it stands between the buttons of the foot row, not on them.
            s.right = screen.xMax - window.xMax + (lines > 0 ? 0f : _window != null ? 24f : window.width * 0.25f);
            s.bottom = lines > 0 ? foot : strip + 14f;
            // Right of the vitals, or of the hotbar where a low window leaves it standing.
            float from = Mathf.Max(window.xMin + (_hud != null && _hud.VitalsInRow ? vitals + 20f : 0f), _hud != null ? _hud.HotbarEnd + 14f : 0f);
            s.width = Mathf.Clamp(lines > 0 ? window.xMax - from : window.width * 0.5f, 200f, 900f);
            Feed.Room = lines > 0 ? lines : 1;
        }
    }
}
