using System.Collections.Generic;

namespace Afterfall.Services
{
    /// <summary>
    /// Which names on the map are shown, and where: under their symbols, or over them where another name stands, or a line or
    /// two further down, and nowhere cut off by the edge of the view. Where there is no room for all of them, the player's own
    /// (the waypoint, the home, the markers) come first, whatever order the symbols are drawn in.
    /// </summary>
    public sealed class MapLabels
    {
        /// <summary>How much a name matters; the lower the sooner it gets its place.</summary>
        public enum Rank
        {
            Waypoint,
            Home,
            Marker,

            /// <summary>What is going on: a ringing alarm, the survivor's people and vehicles.</summary>
            Own,
            Place
        }

        private struct Name
        {
            public string Text;
            public float X, Y, Size;
            public bool Town;
            public Rank Rank;
            public float Top, Aside;
            public bool Shown;
        }

        private readonly List<Name> _names = new List<Name>();
        private readonly List<int> _order = new List<int>();
        private readonly List<(PanelRect Place, string Text)> _taken = new List<(PanelRect, string)>();

        private float _width = float.PositiveInfinity, _height = float.PositiveInfinity;

        /// <param name="width">Width of the view: a name whose symbol stands near its edge is moved in from there.</param>
        /// <param name="height">Its height: at the foot a name stands over its symbol, not half below the edge.</param>
        public void Clear(float width = float.PositiveInfinity, float height = float.PositiveInfinity)
        {
            _names.Clear();
            _taken.Clear();
            _width = width;
            _height = height;
        }

        /// <summary>Keeps every name off a place.</summary>
        public void KeepFree(float x, float y, float width, float height) => _taken.Add((new PanelRect(x, y, width, height), ""));

        /// <summary>Asks for a place for a name; the number it is asked for by afterwards.</summary>
        /// <param name="size">Size of the symbol around (<paramref name="x"/>, <paramref name="y"/>).</param>
        /// <param name="town">Set in the larger letters of a town.</param>
        public int Add(string text, float x, float y, float size, bool town, Rank rank)
        {
            _names.Add(new Name { Text = text, X = x, Y = y, Size = size, Town = town, Rank = rank });
            return _names.Count - 1;
        }

        /// <summary>Gives out the places.</summary>
        public void Place()
        {
            _order.Clear();
            for (int i = 0; i < _names.Count; i++)
            {
                // In order of their rank, and those of one rank as they came; there are few of them.
                int at = _order.Count;
                while (at > 0 && _names[_order[at - 1]].Rank > _names[i].Rank) at--;
                _order.Insert(at, i);
            }
            foreach (int i in _order) _names[i] = Placed(_names[i]);
        }

        /// <summary>Whether a name has a place, and how far below the middle of its symbol it begins.</summary>
        public bool Find(int name, out float top) => Find(name, out top, out _);

        /// <param name="aside">How far to the right of its symbol the middle of the name stands.</param>
        public bool Find(int name, out float top, out float aside)
        {
            top = _names[name].Top;
            aside = _names[name].Aside;
            return _names[name].Shown;
        }

        private Name Placed(Name n)
        {
            // The text is not measured before it is laid out; its length is near enough for this.
            float line = n.Town ? 23f : 19f, w = n.Text.Length * (n.Town ? 9.2f : 7.4f) + 10f;
            // Whole inside the view, but never away from its symbol: with the last of that over the edge, the name goes too.
            if (n.X < -n.Size * 0.5f || n.X > _width + n.Size * 0.5f) return n;
            float left = System.Math.Max(System.Math.Min(n.X - w * 0.5f, _width - w), 0f), most = (w + n.Size) * 0.5f;
            n.Aside = float.IsInfinity(_width) ? 0f : System.Math.Min(most, System.Math.Max(-most, left + w * 0.5f - n.X));
            // A line or two further down only what is in sight is named: nobody would see what the name belongs to.
            int places = n.Y >= 0f && n.Y <= _height ? 4 : 2;
            for (int i = 0; i < places; i++)
            {
                n.Top = i == 1 ? -n.Size * 0.5f - line : n.Size * 0.5f + (i > 1 ? i - 1 : 0) * line;
                // The whole of it or none.
                if (n.Y + n.Top < 0f || n.Y + n.Top + line > _height) continue;
                var r = new PanelRect(n.X + n.Aside - w * 0.5f, n.Y + n.Top, w, line);
                bool free = true;
                foreach ((PanelRect place, string text) in _taken)
                {
                    if (place.Within(r).Empty) continue;
                    free = false;
                    // The waypoint and a marker on the same house need one name between them.
                    if (text == n.Text) return n;
                }
                if (!free) continue;
                n.Shown = true;
                _taken.Add((r, n.Text));
                return n;
            }
            // No room for one more name here: the symbol stands alone until the map is closer.
            return n;
        }
    }
}
