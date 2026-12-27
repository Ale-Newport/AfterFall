using System;
using System.Collections.Generic;

namespace Afterfall.Services
{
    /// <summary>
    /// Where the names of people, machines and places stand in the strategic view: over what they name, else moved aside or by
    /// a line or two, and never one over another or over a panel. What matters most has its place first; up to a machine that
    /// stands still, a name goes as far as it must to be read, and a line leads back from every name that was moved
    /// (<see cref="Lead"/>). The rest is left out where it is crowded, until the view is closer. A name keeps its place from
    /// picture to picture as long as that is free. Panel units.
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
            Person,

            /// <summary>A machine that stands still for want of something.</summary>
            Stopped,
            Machine,
            Area,
            Place
        }

        /// <summary>Height of a name, and what is kept free between two.</summary>
        public const float Line = 20f, Gap = 2f;

        /// <summary>A name far off comes back only to where there is this much room to spare, so that it does not hop.</summary>
        private const float Settle = 8f;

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

        // How far a name moves: lines up or down, and parts of its width to the side. After the first ones, only what matters goes on.
        private const int Near = 13;

        private static readonly (int Rows, float Aside)[] Spots =
        {
            (0, 0f), (-1, 0f), (1, 0f), (0, 0.55f), (0, -0.55f), (-2, 0f), (2, 0f), (-1, 0.55f), (-1, -0.55f), (1, 0.55f), (1, -0.55f), (-3, 0f), (3, 0f),
            (-2, 0.55f), (-2, -0.55f), (2, 0.55f), (2, -0.55f), (-4, 0f), (4, 0f), (-3, 0.55f), (-3, -0.55f), (3, 0.55f), (3, -0.55f), (0, 1.1f), (0, -1.1f),
            (-1, 1.1f), (-1, -1.1f), (1, 1.1f), (1, -1.1f), (-5, 0f), (5, 0f), (-2, 1.1f), (-2, -1.1f), (2, 1.1f), (2, -1.1f), (-4, 0.55f), (-4, -0.55f), (4, 0.55f), (4, -0.55f),
            (-3, 1.1f), (-3, -1.1f), (3, 1.1f), (3, -1.1f), (-6, 0f), (6, 0f), (-5, 1.1f), (-5, -1.1f), (5, 1.1f), (5, -1.1f), (-7, 0f), (7, 0f), (0, 1.7f), (0, -1.7f), (-2, 1.7f), (-2, -1.7f), (2, 1.7f), (2, -1.7f)
        };

        private readonly List<Name> _names = new List<Name>();
        private readonly List<PanelRect> _taken = new List<PanelRect>();
        private readonly Dictionary<long, int> _spot = new Dictionary<long, int>();
        private float _width, _height;

        /// <summary>Begins a picture of this size.</summary>
        public void Clear(float width, float height)
        {
            _width = width;
            _height = height;
            _names.Clear();
            _taken.Clear();
            // Those of the infected met since; the rest find their places again.
            if (_spot.Count > 400) _spot.Clear();
        }

        /// <summary>Keeps every name off a place.</summary>
        public void KeepFree(PanelRect place)
        {
            if (!place.Empty) _taken.Add(place);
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
        /// <paramref name="toX"/>, <paramref name="toY"/>. False for one that stands where it belongs, or right beside that.
        /// </summary>
        public bool Lead(int name, out float x, out float y, out float toX, out float toY)
        {
            Name n = _names[name];
            // What is named lies under the place its name has when nothing is in the way.
            toX = n.X;
            toY = n.Y + Line;
            x = Math.Max(n.Left, Math.Min(toX, n.Left + n.Wide * Filled));
            y = Math.Max(n.Top, Math.Min(toY, n.Top + Line));
            return n.Shown && (toX - x) * (toX - x) + (toY - y) * (toY - y) > Shortest * Shortest;
        }

        private Name Placed(Name n)
        {
            if (n.X < 0f || n.Y < 0f || n.X > _width || n.Y > _height) return n;
            bool known = _spot.TryGetValue(n.Key, out int last);
            if (known && last < Near && Fits(ref n, last, 0f)) return n;
            // One far off comes back as soon as there is room to spare.
            for (int i = 0; i < Near; i++)
                if (Fits(ref n, i, known && last >= Near ? Settle : 0f)) return Keeps(n, i);
            if (n.Rank > Rank.Stopped || n.Rank == Rank.Threat) return n;
            if (known && last >= Near && Fits(ref n, last, 0f)) return n;
            for (int i = Near; i < Spots.Length; i++)
                if (Fits(ref n, i, 0f)) return Keeps(n, i);
            // No room for one more name here until the view is closer.
            return n;
        }

        private Name Keeps(Name n, int spot)
        {
            _spot[n.Key] = spot;
            return n;
        }

        private bool Fits(ref Name n, int spot, float spare)
        {
            (int rows, float aside) = Spots[spot];
            float left = n.X - n.Wide * 0.5f + n.Wide * aside, top = n.Y + rows * (Line + Gap);
            if (left < 0f || top < 0f || left + n.Wide > _width || top + Line > _height) return false;
            var r = new PanelRect(left, top, n.Wide, Line);
            float x0 = left - Gap - spare, x1 = left + n.Wide + Gap + spare, y0 = top - Gap * 0.5f - spare, y1 = top + Line + Gap * 0.5f + spare;
            foreach (PanelRect place in _taken)
                if (place.X < x1 && place.Right > x0 && place.Y < y1 && place.Bottom > y0) return false;
            n.Left = left;
            n.Top = top;
            n.Shown = true;
            _taken.Add(r);
            return true;
        }
    }
}
