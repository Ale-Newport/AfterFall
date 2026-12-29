using System;
using System.Collections.Generic;

namespace Afterfall.Services
{
    /// <summary>
    /// Where the names of people, machines and places stand in the strategic view: over what they name, else moved aside or by
    /// a line or two, and never one over another or over a panel. What matters most has its place first; up to a machine that
    /// stands still, a name goes as far as it must to be read, and a line leads back from every name that was moved
    /// (<see cref="Lead"/>), past the other names wherever there is a way and never through the text of a panel. The rest is
    /// left out where it is crowded, until the view is closer. Once all have a place, those that a line still runs behind, or
    /// whose own line does, look for a clearer one. A name keeps its place from picture to picture as long as that is free.
    /// Panel units.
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

        /// <summary>How often all names are gone through again in one picture; what is left then has the next one.</summary>
        private const int Rounds = 3;

        private struct Name
        {
            public long Key;
            public float X, Y, Wide, Left, Top;
            public Rank Rank;
            public bool Shown;

            /// <summary>Which of the given places is its own.</summary>
            public int At;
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
        // The line of each of these names, in the same order; a name without one has it far outside.
        private readonly List<(float X, float Y, float ToX, float ToY)> _lines = new List<(float, float, float, float)>();
        // Where a name stood last, and how many lines ran behind names on its account there.
        private readonly Dictionary<long, (int Spot, int Crossed)> _spot = new Dictionary<long, (int, int)>();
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
            // The first ones knew nothing of the names that came after them. What matters least moves first.
            bool moved = true;
            for (int round = 0; round < Rounds && moved; round++)
            {
                moved = false;
                for (int rank = (int)Rank.Place; rank >= 0; rank--)
                    for (int i = 0; i < _names.Count; i++)
                        if ((int)_names[i].Rank == rank && _names[i].Shown) moved |= Again(i);
            }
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
            bool known = _spot.TryGetValue(n.Key, out (int Spot, int Crossed) last);
            // Where it stood it stays, unless something new is in the way: whether there is a better place is seen once all have theirs.
            if (known && Fits(ref n, last.Spot, 0f) && Crossed(n, 0f) <= last.Crossed) return Given(n, last.Spot, last.Crossed);
            int at = Search(ref n, known && last.Spot >= Near ? Settle : 0f, known ? Past : 0f, Goes(n), int.MaxValue, out int crossed);
            // No room for one more name here until the view is closer; that of a place would only cross out the others.
            return at < 0 || (n.Rank >= Rank.Area && crossed > 0) ? n : Given(n, at, crossed);
        }

        /// <summary>
        /// Looks round once more for a name that has its place, now that the others have theirs: for a clearer one if a line runs
        /// behind a name on its account, for a nearer one if it stands far off. Whether it has moved.
        /// </summary>
        private bool Again(int name)
        {
            Name n = _names[name];
            int spot = _spot[n.Key].Spot;
            // The survivor, somebody in trouble and the infected are named where they are: the others make way.
            if (spot == 0 && n.Rank < Rank.Stopped) return false;
            _taken[n.At] = Nowhere;
            _lines[n.At - _named] = NoLine;
            int crossed = Crossed(n, 0f);
            Name now = n;
            int at = crossed > 0 ? Search(ref now, 0f, Past, Goes(n), crossed, out int left) : spot >= Near ? Search(ref now, Settle, Past, Near, 1, out left) : Nothing(out left);
            _names[name] = at >= 0 ? Given(now, at, left) : Given(n, spot, crossed);
            return at >= 0;
        }

        private static int Nothing(out int crossed)
        {
            crossed = 0;
            return -1;
        }

        /// <summary>How many of the spots a name may go to.</summary>
        private static int Goes(in Name n) => n.Rank <= Rank.Person && n.Rank != Rank.Threat ? Spots.Length : Near;

        /// <summary>
        /// Moves a name to the first spot without a line behind a name on its account, or else to the one with the fewest, if they are
        /// fewer than <paramref name="limit"/>. The spot, or -1.
        /// </summary>
        /// <param name="spare">Room to spare around it at the near spots.</param>
        private int Search(ref Name n, float spare, float clear, int spots, int limit, out int crossed)
        {
            Name best = n, tried = n;
            int at = -1;
            crossed = limit;
            for (int i = 0; i < spots && crossed > 0; i++)
            {
                if (!Fits(ref tried, i, i < Near ? spare : 0f)) continue;
                int lines = Crossed(tried, clear, crossed);
                if (lines >= crossed) continue;
                best = tried;
                at = i;
                crossed = lines;
            }
            n = best;
            return at;
        }

        private static readonly PanelRect Nowhere = new PanelRect(-1e6f, -1e6f, 0f, 0f);
        private static readonly (float X, float Y, float ToX, float ToY) NoLine = (-1e6f, -1e6f, -1e6f, -1e6f);

        /// <summary>Gives a name the place it was moved to.</summary>
        private Name Given(Name n, int spot, int crossed)
        {
            _spot[n.Key] = (spot, crossed);
            if (!n.Shown)
            {
                n.Shown = true;
                n.At = _taken.Count;
                _taken.Add(default);
                _lines.Add(default);
            }
            _taken[n.At] = new PanelRect(n.Left, n.Top, n.Wide, Line);
            _lines[n.At - _named] = Drawn(n, out float x, out float y, out float toX, out float toY) ? (x, y, toX, toY) : NoLine;
            return n;
        }

        /// <summary>Whether a name has room at a spot, with so much to spare; it is moved there.</summary>
        private bool Fits(ref Name n, int spot, float spare)
        {
            (int rows, float aside) = Spots[spot];
            float left = n.X - n.Wide * 0.5f + n.Wide * aside, top = n.Y + rows * (Line + Gap);
            if (left < 0f || top < 0f || left + n.Wide > _width || top + Line > _height) return false;
            float x0 = left - Gap - spare, x1 = left + n.Wide + Gap + spare, y0 = top - Gap * 0.5f - spare, y1 = top + Line + Gap * 0.5f + spare;
            for (int i = 0; i < _taken.Count; i++)
            {
                PanelRect place = _taken[i];
                if (place.X < x1 && place.X + place.Width > x0 && place.Y < y1 && place.Y + place.Height > y0) return false;
            }
            n.Left = left;
            n.Top = top;
            return true;
        }

        /// <summary>
        /// How often a line would run behind a name if this one stood where it is: its own behind others or across a panel, theirs
        /// behind it, and those of all it would hide, which could only end behind it. Nothing is counted beyond <paramref name="limit"/>.
        /// </summary>
        private int Crossed(in Name n, float clear, int limit = int.MaxValue)
        {
            int crossed = 0;
            // The survivor, somebody in trouble and the infected are named where they are.
            if (n.Rank >= Rank.Stopped)
                for (int i = 0; i < _names.Count && crossed < limit; i++)
                {
                    Name other = _names[i];
                    if (other.X > n.Left && other.X < n.Left + n.Wide && other.Y + Line > n.Top + 1f && other.Y + 1f < n.Top && other.Key != n.Key) crossed++;
                }
            if (crossed < limit && Lead(n, out float x, out float y, out float toX, out float toY))
            {
                for (int i = 0; i < _panels.Count && crossed < limit; i++)
                    if (Cuts(x, y, toX, toY, _panels[i], clear, out _)) crossed++;
                for (int i = _named; i < _taken.Count && crossed < limit; i++)
                    if (Cuts(x, y, toX, toY, _taken[i], clear, out _)) crossed++;
            }
            var own = new PanelRect(n.Left, n.Top, n.Wide, Line);
            for (int i = 0; i < _lines.Count && crossed < limit; i++)
            {
                (float X, float Y, float ToX, float ToY) line = _lines[i];
                if (Cuts(line.X, line.Y, line.ToX, line.ToY, own, clear, out _)) crossed++;
            }
            return crossed;
        }

        /// <summary>
        /// Whether a line runs through a name or a panel, <paramref name="clear"/> panel units around it included, and from which
        /// part of its length on; one that only touches the edge does not.
        /// </summary>
        private static bool Cuts(float x, float y, float toX, float toY, in PanelRect r, float clear, out float from)
        {
            from = 0f;
            float room = clear - 1f, left = r.X - room, top = r.Y - room, right = r.X + r.Width + room, bottom = r.Y + r.Height + room;
            // Nearly all lie wholly to one side of it. This is asked some ten thousand times a picture in a large settlement.
            if ((x <= left && toX <= left) || (x >= right && toX >= right) || (y <= top && toY <= top) || (y >= bottom && toY >= bottom)) return false;
            float to = 1f;
            return Within(x, toX - x, left, right, ref from, ref to) && Within(y, toY - y, top, bottom, ref from, ref to);
        }

        /// <summary>Narrows the part of a line between <paramref name="from"/> and <paramref name="to"/> down to what lies between two edges.</summary>
        private static bool Within(float start, float way, float low, float high, ref float from, ref float to)
        {
            if (Math.Abs(way) < 1e-4f) return start > low && start < high;
            float a = (low - start) / way, b = (high - start) / way;
            from = Math.Max(from, Math.Min(a, b));
            to = Math.Min(to, Math.Max(a, b));
            return from < to;
        }
    }
}
