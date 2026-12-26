using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Afterfall.Services
{
    /// <summary>What a part of the interface is to the check of its layout.</summary>
    public enum PanelKind
    {
        /// <summary>An area with an edge of its own (a window, a panel, a card): what is in it has to stay in it.</summary>
        Frame,
        Text,

        /// <summary>A button, a field, a bar: whatever is one thing to the eye.</summary>
        Control,
        Slot,

        /// <summary>The visible part of a scrolling list; <see cref="PanelBox.Content"/> is how far it can be scrolled.</summary>
        List
    }

    /// <summary>A rectangle in panel units, y growing downwards.</summary>
    public struct PanelRect
    {
        public float X, Y, Width, Height;

        public PanelRect(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float Right => X + Width;
        public float Bottom => Y + Height;
        public bool Empty => !(Width > 0f) || !(Height > 0f);

        public PanelRect Within(PanelRect o)
        {
            float x = Math.Max(X, o.X), y = Math.Max(Y, o.Y);
            return new PanelRect(x, y, Math.Min(Right, o.Right) - x, Math.Min(Bottom, o.Bottom) - y);
        }

        public override string ToString() => FormattableString.Invariant($"{X:0},{Y:0} {Width:0}x{Height:0}");
    }

    /// <summary>One visible part of a window as it was laid out.</summary>
    public struct PanelBox
    {
        public string Name;
        public PanelKind Kind;

        /// <summary>Index of the part it is in; -1 for the window itself, which comes first.</summary>
        public int Parent;
        public PanelRect Place;

        /// <summary>Where the letters are, for a text; the whole place otherwise.</summary>
        public PanelRect Ink;

        /// <summary>What it needs to be read or used (0: does not matter).</summary>
        public float NeedsWidth, NeedsHeight;

        /// <summary>Lies over others on purpose, as the words on a bar do.</summary>
        public bool Floats;

        /// <summary>A map or an image: a message may lie over it, there is nothing on it to press or to read.</summary>
        public bool Picture;

        /// <summary>For a list: all that is in it, at the place it is scrolled to now, and which ways it scrolls.</summary>
        public PanelRect Content;
        public bool ScrollsAcross, ScrollsDown;
    }

    /// <summary>
    /// Whether a window is laid out so that all of it can be read and used: nothing squeezed below its height, nothing outside the
    /// window or the screen that no list scrolls to, and no text or control over another.
    /// </summary>
    public static class PanelCheck
    {
        /// <summary>Rounding of the layout to whole pixels stays below this many units, at every scale of the interface.</summary>
        public const float Slack = 2f;

        /// <summary>A list lower than this shows less than one row of slots and cannot be used.</summary>
        public const float LeastList = 56f;

        /// <summary>Everything wrong with a window, in words; empty for a sound one. The first box is the window itself.</summary>
        public static List<string> Find(IReadOnlyList<PanelBox> boxes, PanelRect screen)
        {
            var wrong = new List<string>();
            for (int i = 0; i < boxes.Count; i++)
            {
                Squeezed(boxes[i], wrong);
                Outside(boxes, i, screen, wrong);
            }
            wrong.AddRange(Overlaps(boxes));
            return wrong;
        }

        /// <summary>Which texts, controls and slots lie over each other.</summary>
        public static List<string> Overlaps(IReadOnlyList<PanelBox> boxes)
        {
            var wrong = new List<string>();
            var seen = new PanelRect[boxes.Count];
            for (int i = 0; i < boxes.Count; i++)
            {
                PanelBox b = boxes[i];
                // What a list hides is not on the screen; what is left of a part is what can cover others.
                seen[i] = b.Kind == PanelKind.Text ? b.Ink : b.Place;
                for (int p = b.Parent; p >= 0; p = boxes[p].Parent)
                    if (boxes[p].Kind == PanelKind.List) seen[i] = seen[i].Within(boxes[p].Place);
            }
            for (int i = 0; i < boxes.Count; i++)
            {
                if (!Solid(boxes[i]) || seen[i].Empty) continue;
                for (int k = i + 1; k < boxes.Count; k++)
                {
                    if (!Solid(boxes[k]) || seen[k].Empty) continue;
                    PanelRect both = seen[i].Within(seen[k]);
                    if (both.Width <= Slack || both.Height <= Slack || IsIn(boxes, k, i) || IsIn(boxes, i, k)) continue;
                    wrong.Add($"{boxes[i].Name} and {boxes[k].Name} lie over each other ({both.Width:0}x{both.Height:0})");
                }
            }
            return wrong;
        }

        /// <summary>
        /// The readouts of the screen that a window covers in part: they should be beside it or gone. One wholly behind it is out of sight.
        /// </summary>
        public static List<string> Beside(IReadOnlyList<PanelBox> readouts, PanelRect window)
        {
            var wrong = new List<string>();
            foreach (PanelBox b in readouts)
            {
                // The layer they stand on is the whole screen.
                if (b.Parent < 0) continue;
                PanelRect r = b.Kind == PanelKind.Text ? b.Ink : b.Place, both = r.Within(window);
                if (r.Empty || both.Width <= Slack || both.Height <= Slack) continue;
                if (both.Width >= r.Width - Slack && both.Height >= r.Height - Slack) continue;
                wrong.Add($"{b.Name} is half behind the window");
            }
            return wrong;
        }

        /// <summary>
        /// The texts and controls of a window that a message lies over: messages stand in front of the windows, so they need a free place.
        /// </summary>
        public static List<string> Under(IReadOnlyList<PanelBox> window, IReadOnlyList<PanelBox> messages)
        {
            var wrong = new List<string>();
            foreach (PanelBox m in messages)
            {
                if (m.Kind != PanelKind.Text) continue;
                for (int i = 0; i < window.Count; i++)
                {
                    PanelBox b = window[i];
                    if (!Solid(b) || b.Kind == PanelKind.List || b.Picture) continue;
                    PanelRect r = b.Kind == PanelKind.Text ? b.Ink : b.Place;
                    for (int p = b.Parent; p >= 0; p = window[p].Parent)
                        if (window[p].Kind == PanelKind.List) r = r.Within(window[p].Place);
                    PanelRect both = r.Within(m.Ink);
                    if (!r.Empty && both.Width > Slack && both.Height > Slack) wrong.Add($"the message {m.Name} lies over {b.Name}");
                }
            }
            return wrong;
        }

        /// <summary>Whether a text speaks to somebody with a mouse and a keyboard: it asks for a click, or names what only they press.</summary>
        public static bool ForTheMouse(string text) =>
            text.IndexOf("click", StringComparison.OrdinalIgnoreCase) >= 0 || text.Contains("(Esc)") || text.Contains("LMB") || text.Contains("RMB")
            || text.StartsWith("Cursor:", StringComparison.Ordinal) || text.Contains("mouse wheel") || FunctionKey.IsMatch(text);

        private static readonly Regex FunctionKey = new Regex(@"\bF\d{1,2}\b", RegexOptions.CultureInvariant);

        /// <summary>
        /// The share of a window's height that its largest empty band takes: from edge to edge no text, control or slot. Over a
        /// quarter at the ordinary size looks as if something had failed to load.
        /// </summary>
        public static float Bare(IReadOnlyList<PanelBox> boxes)
        {
            if (boxes.Count == 0 || boxes[0].Place.Empty) return 0f;
            var holds = new bool[boxes.Count];
            for (int i = 1; i < boxes.Count; i++)
                if (boxes[i].Parent >= 0 && !boxes[i].Floats) holds[boxes[i].Parent] = true;
            PanelRect all = boxes[0].Place;
            var used = new List<PanelRect>();
            for (int i = 1; i < boxes.Count; i++)
            {
                if (holds[i] || !Solid(boxes[i]) || boxes[i].Kind == PanelKind.List) continue;
                PanelRect r = (boxes[i].Kind == PanelKind.Text ? boxes[i].Ink : boxes[i].Place).Within(all);
                for (int p = boxes[i].Parent; p >= 0; p = boxes[p].Parent)
                    if (boxes[p].Kind == PanelKind.List) r = r.Within(boxes[p].Place);
                if (!r.Empty) used.Add(r);
            }
            used.Sort((a, b) => a.Y.CompareTo(b.Y));
            float down = all.Y, most = 0f;
            foreach (PanelRect r in used)
            {
                most = Math.Max(most, r.Y - down);
                down = Math.Max(down, r.Bottom);
            }
            return Math.Max(most, all.Bottom - down) / all.Height;
        }

        private static bool Solid(PanelBox b) => b.Kind != PanelKind.Frame && !b.Floats;

        private static bool IsIn(IReadOnlyList<PanelBox> boxes, int part, int whole)
        {
            for (int p = boxes[part].Parent; p >= 0; p = boxes[p].Parent)
                if (p == whole) return true;
            return false;
        }

        private static void Squeezed(PanelBox b, List<string> wrong)
        {
            if (b.Kind == PanelKind.List)
            {
                float hidden = b.Content.Height - b.Place.Height;
                if (hidden > Slack && b.Place.Height < LeastList) wrong.Add($"{b.Name} shows {b.Place.Height:0} of {b.Content.Height:0}");
                return;
            }
            if (b.NeedsHeight - b.Place.Height > Slack) wrong.Add($"{b.Name} is {b.Place.Height:0} high and needs {b.NeedsHeight:0}");
            if (b.NeedsWidth - b.Place.Width > Slack) wrong.Add($"{b.Name} is {b.Place.Width:0} wide and needs {b.NeedsWidth:0}");
        }

        /// <summary>A part must lie in every frame around it; a list on the way takes the whole of its content instead.</summary>
        private static void Outside(IReadOnlyList<PanelBox> boxes, int index, PanelRect screen, List<string> wrong)
        {
            PanelBox b = boxes[index];
            PanelRect r = b.Kind == PanelKind.Text ? b.Ink : b.Place;
            for (int p = b.Parent; p >= 0; p = boxes[p].Parent)
            {
                PanelBox around = boxes[p];
                if (around.Kind == PanelKind.List)
                {
                    PanelRect reach = around.Place;
                    if (around.ScrollsAcross) (reach.X, reach.Width) = (around.Content.X, Math.Max(around.Content.Width, around.Place.Width));
                    if (around.ScrollsDown) (reach.Y, reach.Height) = (around.Content.Y, Math.Max(around.Content.Height, around.Place.Height));
                    if (Leaves(r, reach, out string side)) wrong.Add($"{b.Name} cannot be scrolled to in {around.Name} ({side})");
                    // Where the list stands is the list's own matter.
                    return;
                }
                if (around.Kind != PanelKind.Frame && around.Kind != PanelKind.Control) continue;
                if (!Leaves(r, around.Place, out string way)) continue;
                wrong.Add($"{b.Name} runs out of {around.Name} ({way})");
                return;
            }
            if (Leaves(r, screen, out string off)) wrong.Add($"{b.Name} is off the screen ({off})");
        }

        private static bool Leaves(PanelRect r, PanelRect of, out string side)
        {
            float left = of.X - r.X, right = r.Right - of.Right, above = of.Y - r.Y, below = r.Bottom - of.Bottom;
            float most = Math.Max(Math.Max(left, right), Math.Max(above, below));
            side = most <= Slack ? "" : $"{most:0} {(most == below ? "below" : most == above ? "above" : most == right ? "to the right" : "to the left")}";
            return most > Slack;
        }
    }
}
