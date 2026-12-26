using System.Collections.Generic;

namespace Afterfall.Services
{
    /// <summary>
    /// Where the names of people, machines and places stand in the strategic view: over what they name, else moved aside or by
    /// a line or two, and never one over another or over a panel. Where there is no room for all of them, what matters most
    /// has its place first. A name keeps its place from picture to picture as long as that is free. Panel units.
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

        private struct Name
        {
            public long Key;
            public float X, Y, Wide, Left, Top;
            public Rank Rank;
            public bool Shown;
        }

        // How far a name moves: lines up or down, and parts of its width to the side.
        private static readonly (int Rows, float Aside)[] Spots =
        {
            (0, 0f), (-1, 0f), (1, 0f), (0, 0.55f), (0, -0.55f), (-2, 0f), (2, 0f), (-1, 0.55f), (-1, -0.55f), (1, 0.55f), (1, -0.55f), (-3, 0f), (3, 0f)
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

        private Name Placed(Name n)
        {
            if (n.X < 0f || n.Y < 0f || n.X > _width || n.Y > _height) return n;
            bool known = _spot.TryGetValue(n.Key, out int last);
            if (known && Fits(ref n, last)) return n;
            for (int i = 0; i < Spots.Length; i++)
            {
                if (!Fits(ref n, i)) continue;
                _spot[n.Key] = i;
                return n;
            }
            // No room for one more name here until the view is closer.
            return n;
        }

        private bool Fits(ref Name n, int spot)
        {
            (int rows, float aside) = Spots[spot];
            float left = n.X - n.Wide * 0.5f + n.Wide * aside, top = n.Y + rows * (Line + Gap);
            if (left < 0f || top < 0f || left + n.Wide > _width || top + Line > _height) return false;
            var r = new PanelRect(left, top, n.Wide, Line);
            foreach (PanelRect place in _taken)
                if (!place.Within(new PanelRect(r.X - Gap, r.Y - Gap * 0.5f, r.Width + 2f * Gap, r.Height + Gap)).Empty) return false;
            n.Left = left;
            n.Top = top;
            n.Shown = true;
            _taken.Add(r);
            return true;
        }
    }
}
