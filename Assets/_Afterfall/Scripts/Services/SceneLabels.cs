using System;
using System.Collections.Generic;

namespace Afterfall.Services
{
    /// <summary>
    /// Where the names of people, machines and places stand in the strategic view: over what they name, else moved aside or by
    /// a line or two, and never one over another or over a panel. What matters most has its place first; up to a machine that
    /// stands still, a name goes as far as it must to be read, and a line leads back from every name that was moved
    /// (<see cref="Lead"/>), past the other names wherever there is a way and never through the text of a panel. The rest is
    /// left out where it is crowded, until the view is closer. A name keeps its place from picture to picture as long as that
    /// is free. Panel units.
    /// </summary>
    public sealed class SceneLabels
    {
        /// <summary>How much a name matters; the lower the sooner it gets its place.</summary>
        public enum Rank
        {
            /// <summary>What the player has chosen, and the survivor.</summary>
            Chosen,

            /// <summary>One of the player's people who is down or runs.</summary>
            Trouble,
            Threat,

            /// <summary>A machine that stands still for want of something.</summary>
            Stopped,

            /// <summary>One of the player's people: they walk about and are easy to tell apart, so their names move aside for a machine's.</summary>
            Person,
            Machine,
            Area,
            Place
        }

        /// <summary>Height of a name, and what is kept free between two.</summary>
        public const float Line = 20f, Gap = 2f;

        /// <summary>A name far off comes back only to where there is this much room to spare, so that it does not hop.</summary>
        private const float Settle = 8f;

        /// <summary>A name that has a place leaves it for one with a clearer line only if that line misses the others by this much.</summary>
        private const float Past = 3f;

        /// <summary>A name this near to its place, as one right beside it, needs no line back.</summary>
        private const float Shortest = 14f;

        /// <summary>The part of the width kept for a name that its letters are sure to fill: a line begins no further along.</summary>
        private const float Filled = 0.75f;

        private struct Name
        {
            public long Key;
            public float X, Y, Wide, Left, Top;
            public Rank Rank;
            public bool Shown;
        }

        // How far a name moves: lines up or down, and parts of its width to the side. Down comes late: there stands what it names. After the first ones, only what matters goes on.
        private const int Near = 13;

        private static readonly (int Rows, float Aside)[] Spots =
        {
            (0, 0f), (-1, 0f), (0, 0.55f), (0, -0.55f), (-1, 0.55f), (-1, -0.55f), (-2, 0f), (1, 0f), (2, 0f), (1, 0.55f), (1, -0.55f), (-3, 0f), (3, 0f),
            (-2, 0.55f), (-2, -0.55f), (2, 0.55f), (2, -0.55f), (-4, 0f), (4, 0f), (-3, 0.55f), (-3, -0.55f), (3, 0.55f), (3, -0.55f), (0, 1.1f), (0, -1.1f),
            (-1, 1.1f), (-1, -1.1f), (1, 1.1f), (1, -1.1f), (-5, 0f), (5, 0f), (-2, 1.1f), (-2, -1.1f), (2, 1.1f), (2, -1.1f), (-4, 0.55f), (-4, -0.55f), (4, 0.55f), (4, -0.55f),
            (-3, 1.1f), (-3, -1.1f), (3, 1.1f), (3, -1.1f), (-6, 0f), (6, 0f), (-5, 1.1f), (-5, -1.1f), (5, 1.1f), (5, -1.1f), (-7, 0f), (7, 0f), (0, 1.7f), (0, -1.7f), (-2, 1.7f), (-2, -1.7f), (2, 1.7f), (2, -1.7f)
        };

        private readonly List<Name> _names = new List<Name>();
        // The panels, then from _named on the names that have their place.
        private readonly List<PanelRect> _taken = new List<PanelRect>();
        private readonly List<PanelRect> _panels = new List<PanelRect>();
        private readonly List<(float X, float Y, float ToX, float ToY)> _lines = new List<(float, float, float, float)>();
        private readonly Dictionary<long, int> _spot = new Dictionary<long, int>();
        private float _width, _height;
        private int _named;

        /// <summary>Begins a picture of this size.</summary>
        public void Clear(float width, float height)
        {
            _width = width;
            _height = height;
            _names.Clear();
            _taken.Clear();
            _panels.Clear();
            _lines.Clear();
            // Those of the infected met since; the rest find their places again.
            if (_spot.Count > 400) _spot.Clear();
        }

        /// <summary>Keeps every name off a place, and the lines as well where it is a panel with something to read on it.</summary>
        public void KeepFree(PanelRect place, bool panel = true)
        {
            if (place.Empty) return;
            _taken.Add(place);
            if (panel) _panels.Add(place);
        }

        /// <summary>Asks for a place for a name over a point; the number it is asked for by afterwards.</summary>
        /// <param name="key">What is named, the same in every picture.</param>
        public int Add(long key, string text, float x, float y, Rank rank)
        {
            // The text is not measured before it is laid out; its length is near enough for this.
            _names.Add(new Name { Key = key, X = x, Y = y, Wide = text.Length * 7.4f + 10f, Rank = rank });
            return _names.Count - 1;
        }

        /// <summary>Gives out the places.</summary>
        public void Place()
        {
            _named = _taken.Count;
            for (int rank = 0; rank <= (int)Rank.Place; rank++)
                for (int i = 0; i < _names.Count; i++)
                    if ((int)_names[i].Rank == rank) _names[i] = Placed(_names[i]);
        }

        /// <summary>Whether a name has a place, and where its upper left corner is.</summary>
        public bool Find(int name, out float left, out float top)
        {
            left = _names[name].Left;
            top = _names[name].Top;
            return _names[name].Shown;
        }

        /// <summary>
        /// The line from a name that was moved to what it names: from under it (<paramref name="x"/>, <paramref name="y"/>) to
        /// <paramref name="toX"/>, <paramref name="toY"/>, or to the edge of the panel that hides it. False for one that stands
        /// where it belongs, or right beside that.
        /// </summary>
        public bool Lead(int name, out float x, out float y, out float toX, out float toY)
        {
            return _names[name].Shown & Drawn(_names[name], out x, out y, out toX, out toY);
        }

        // As much of a line as is drawn: up to the first panel.
        private bool Drawn(in Name n, out float x, out float y, out float toX, out float toY)
        {
            if (!Lead(n, out x, out y, out toX, out toY)) return false;
            foreach (PanelRect panel in _panels)
            {
                if (!Cuts(x, y, toX, toY, panel, 0f, out float until)) continue;
                toX = x + (toX - x) * until;
                toY = y + (toY - y) * until;
            }
            return Long(x, y, toX, toY);
        }

        private static bool Lead(in Name n, out float x, out float y, out float toX, out float toY)
        {
            // What is named lies under the place its name has when nothing is in the way.
            toX = n.X;
            toY = n.Y + Line;
            x = Math.Max(n.Left, Math.Min(toX, n.Left + n.Wide * Filled));
            y = Math.Max(n.Top, Math.Min(toY, n.Top + Line));
            return Long(x, y, toX, toY);
        }

        private static bool Long(float x, float y, float toX, float toY) => (toX - x) * (toX - x) + (toY - y) * (toY - y) > Shortest * Shortest;

        private Name Placed(Name n)
        {
            if (n.X < 0f || n.Y < 0f || n.X > _width || n.Y > _height) return n;
            bool known = _spot.TryGetValue(n.Key, out int last), far = known && last >= Near;
            // The first place without a line behind a name; if there is none, the one with the fewest.
            Name best = n;
            int at = -1, fewest = int.MaxValue;
            bool Clean(int spot, float spare, float clear)
            {
                if (!Fits(ref n, spot, spare)) return false;
                int crossed = Crossed(n, clear);
                if (crossed >= fewest) return false;
                best = n;
                at = spot;
                fewest = crossed;
                return crossed == 0;
            }
            float past = known ? Past : 0f;
            bool found = known && !far && Clean(last, 0f, 0f);
            // One far off comes back as soon as there is room to spare.
            for (int i = 0; i < Near && !found; i++) found = Clean(i, far ? Settle : 0f, past);
            if (n.Rank <= Rank.Person && n.Rank != Rank.Threat)
            {
                if (!found && far) found = Clean(last, 0f, 0f);
                for (int i = Near; i < Spots.Length && !found; i++) found = Clean(i, 0f, past);
            }
            // No room for one more name here until the view is closer; that of a place would only cross out the others.
            if (at < 0 || (n.Rank >= Rank.Area && fewest > 0)) return n;
            _spot[n.Key] = at;
            best.Shown = true;
            _taken.Add(new PanelRect(best.Left, best.Top, best.Wide, Line));
            if (Drawn(best, out float x, out float y, out float toX, out float toY)) _lines.Add((x, y, toX, toY));
            return best;
        }

        /// <summary>Whether a name has room at a spot, with so much to spare; it is moved there.</summary>
        private bool Fits(ref Name n, int spot, float spare)
        {
            (int rows, float aside) = Spots[spot];
            float left = n.X - n.Wide * 0.5f + n.Wide * aside, top = n.Y + rows * (Line + Gap);
            if (left < 0f || top < 0f || left + n.Wide > _width || top + Line > _height) return false;
            float x0 = left - Gap - spare, x1 = left + n.Wide + Gap + spare, y0 = top - Gap * 0.5f - spare, y1 = top + Line + Gap * 0.5f + spare;
            foreach (PanelRect place in _taken)
                if (place.X < x1 && place.Right > x0 && place.Y < y1 && place.Bottom > y0) return false;
            n.Left = left;
            n.Top = top;
            return true;
        }

        /// <summary>
        /// How often a line would run behind a name if this one stood where it is: its own behind others or across a panel, theirs
        /// behind it, and those of all it would hide, which could only end behind it.
        /// </summary>
        private int Crossed(in Name n, float clear)
        {
            int crossed = 0;
            // The survivor, somebody in trouble and the infected are named where they are.
            if (n.Rank >= Rank.Stopped)
                foreach (Name other in _names)
                    if (other.Key != n.Key && other.X > n.Left && other.X < n.Left + n.Wide && other.Y + Line > n.Top + 1f && other.Y + 1f < n.Top) crossed++;
            if (Lead(n, out float x, out float y, out float toX, out float toY))
            {
                foreach (PanelRect panel in _panels)
                    if (Cuts(x, y, toX, toY, panel, clear, out _)) crossed++;
                for (int i = _named; i < _taken.Count; i++)
                    if (Cuts(x, y, toX, toY, _taken[i], clear, out _)) crossed++;
            }
            var own = new PanelRect(n.Left, n.Top, n.Wide, Line);
            foreach ((float X, float Y, float ToX, float ToY) line in _lines)
                if (Cuts(line.X, line.Y, line.ToX, line.ToY, own, clear, out _)) crossed++;
            return crossed;
        }

        /// <summary>
        /// Whether a line runs through a name or a panel, <paramref name="clear"/> panel units around it included, and from which
        /// part of its length on; one that only touches the edge does not.
        /// </summary>
        private static bool Cuts(float x, float y, float toX, float toY, PanelRect r, float clear, out float from)
        {
            float begins = 0f, to = 1f, room = clear - 1f;
            bool Within(float start, float way, float low, float high)
            {
                if (Math.Abs(way) < 1e-4f) return start > low && start < high;
                float a = (low - start) / way, b = (high - start) / way;
                begins = Math.Max(begins, Math.Min(a, b));
                to = Math.Min(to, Math.Max(a, b));
                return begins < to;
            }
            bool cuts = Within(x, toX - x, r.X - room, r.Right + room) && Within(y, toY - y, r.Y - room, r.Bottom + room);
            from = begins;
            return cuts;
        }
    }
}
