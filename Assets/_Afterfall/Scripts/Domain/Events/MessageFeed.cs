using System;
using System.Collections.Generic;
using Afterfall.Domain.Survival;

namespace Afterfall.Domain.Events
{
    /// <summary>A message on the screen, or waiting for room on it.</summary>
    public sealed class FeedLine
    {
        internal readonly List<Wound> Wounds = new List<Wound>();
        internal long Order;

        public string Text { get; internal set; } = "";
        public Severity Severity { get; internal set; }

        /// <summary>How often the same message came while it stood there.</summary>
        public int Count { get; internal set; } = 1;

        /// <summary>When it was last added to.</summary>
        public double At { get; internal set; }

        /// <summary>When it first appeared on the screen (below 0: it still waits for room) and when it goes.</summary>
        public double Since { get; internal set; } = -1;

        public double Until { get; internal set; }

        /// <summary>It is about the file, not the world, and still has to be read when the game is over.</summary>
        public bool Outlasts { get; internal set; }

        /// <summary>The text with the number of repeats behind it.</summary>
        public string Shown => Count > 1 ? $"{Text}  ×{Count}" : Text;
    }

    /// <summary>A message as it was told, kept to read again.</summary>
    public sealed class LoggedMessage
    {
        public string Text { get; internal set; } = "";
        public Severity Severity { get; internal set; }

        /// <summary>The game time it came ("Day 1, 07:20").</summary>
        public string When { get; internal set; } = "";

        public int Count { get; internal set; } = 1;
    }

    /// <summary>
    /// The messages at the edge of the screen: a few at a time, dangers first and the newest before older ones; a message
    /// that comes again is counted instead of repeated, and the wounds of one fight are told in one line. Whatever finds no
    /// room in time is dropped from the screen; the log keeps every message in full.
    /// </summary>
    public sealed class MessageFeed
    {
        /// <summary>Lines on the screen at once, when there is room.</summary>
        public const int MostShown = 4;

        /// <summary>Wounds this close together (s) are told together.</summary>
        public const double WoundSeconds = 6;

        /// <summary>A message that found no room for this long (s) is only in the log.</summary>
        public const double MostWait = 8;

        /// <summary>Messages the log keeps.</summary>
        public const int LogSize = 120;

        private readonly List<FeedLine> _lines = new List<FeedLine>();
        private readonly List<FeedLine> _shown = new List<FeedLine>();
        private readonly List<LoggedMessage> _log = new List<LoggedMessage>();
        private int _room = MostShown;
        private long _order;
        private bool _bitten;

        /// <summary>What is on the screen, from the top.</summary>
        public IReadOnlyList<FeedLine> Shown => _shown;

        /// <summary>Everything told in this game, oldest first (the last <see cref="LogSize"/>).</summary>
        public IReadOnlyList<LoggedMessage> Log => _log;

        /// <summary>Changes whenever a line on the screen, or its text, changes.</summary>
        public int Version { get; private set; }

        /// <summary>Changes whenever the log does.</summary>
        public int LogVersion { get; private set; }

        /// <summary>How many lines there is room for (fewer beside an open window).</summary>
        public int Room
        {
            get => _room;
            set => _room = Math.Max(0, Math.Min(MostShown, value));
        }

        /// <summary>
        /// Adds a message at <paramref name="now"/> (s, real time). With <paramref name="when"/> it is logged under that game
        /// time. A <paramref name="wound"/> joins the line of the wounds just before it. One that <paramref name="outlasts"/> the
        /// game says something about its file.
        /// </summary>
        public void Post(string text, Severity severity, double now, string when = null, Wound wound = null, bool outlasts = false)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (when != null) Keep(text, severity, when);
            // What a bite means has to be read once in full.
            bool alone = wound != null && wound.Kind == WoundKind.Bite && !_bitten;
            if (alone) _bitten = true;
            FeedLine line = null;
            foreach (FeedLine l in _lines)
            {
                if (wound != null ? !alone && l.Wounds.Count > 0 && now - l.At <= WoundSeconds : l.Wounds.Count == 0 && l.Severity == severity && l.Text == text) line = l;
            }
            if (line == null)
            {
                line = new FeedLine { Text = text, Severity = severity };
                if (wound != null && !alone) line.Wounds.Add(wound);
                _lines.Add(line);
            }
            else if (wound != null)
            {
                line.Wounds.Add(wound);
                line.Text = Tell(line.Wounds);
                if (Rank(severity) > Rank(line.Severity)) line.Severity = severity;
            }
            else line.Count++;
            line.Outlasts |= outlasts;
            line.At = now;
            line.Order = ++_order;
            if (line.Since >= 0) line.Until = Math.Max(line.Until, now + Seconds(line));
            Version++;
            Tick(now);
        }

        /// <summary>Lets lines go and brings waiting ones in; true when the screen has to be drawn again.</summary>
        public bool Tick(double now)
        {
            bool changed = _lines.RemoveAll(l => l.Since >= 0 ? l.Until <= now : now - l.At > MostWait) > 0;
            _lines.Sort(Before);
            int n = Math.Min(_room, _lines.Count);
            changed |= n != _shown.Count;
            for (int i = 0; i < n && !changed; i++) changed = _shown[i] != _lines[i];
            if (!changed) return false;
            _shown.Clear();
            for (int i = 0; i < n; i++)
            {
                FeedLine l = _lines[i];
                _shown.Add(l);
                if (l.Since >= 0) continue;
                l.Since = now;
                l.Until = now + Seconds(l);
            }
            Version++;
            return true;
        }

        /// <summary>The screen is covered: every line keeps the time it has left, for <paramref name="seconds"/> more.</summary>
        public void Hold(double seconds)
        {
            foreach (FeedLine l in _lines)
            {
                l.At += seconds;
                if (l.Since < 0) continue;
                l.Since += seconds;
                l.Until += seconds;
            }
        }

        /// <summary>
        /// The game is over: its log and its messages go; only one about its file (why it could not be saved) still runs out,
        /// however long the page of a death held it back. How the survivor died stood on that page.
        /// </summary>
        public void Forget()
        {
            _log.Clear();
            _lines.RemoveAll(l => !l.Outlasts);
            _bitten = false;
            LogVersion++;
        }

        /// <summary>How long a line stands (s): long enough to read it, and a danger longer.</summary>
        public static double Seconds(FeedLine line)
        {
            double read = 2.5 + line.Text.Length * 0.05;
            return Math.Max(line.Severity == Severity.Danger ? 7 : 4.5, Math.Min(10, read));
        }

        /// <summary>
        /// Several wounds in one line: "Two scratches and a bite on the right forearm. Bleeding.", or place by place;
        /// spread over many places they are only counted.
        /// </summary>
        public static string Tell(IReadOnlyList<Wound> wounds)
        {
            var places = new List<string>();
            bool bleeding = false, broken = false;
            foreach (Wound w in wounds)
            {
                if (!places.Contains(w.Place)) places.Add(w.Place);
                bleeding |= w.Bleeding;
                broken |= w.Kind == WoundKind.Fracture;
            }
            string told;
            if (places.Count > 3) told = Kinds(wounds, null);
            else
            {
                var parts = new List<string>();
                foreach (string place in places)
                {
                    string kinds = Kinds(wounds, place);
                    if (kinds.Length > 0) parts.Add($"{kinds} on the {place}");
                    foreach (Wound w in wounds)
                    {
                        if (w.Place == place && w.Kind == WoundKind.Fracture) parts.Add("a broken " + place);
                    }
                }
                told = Listed(parts);
            }
            told = char.ToUpperInvariant(told[0]) + told.Substring(1) + ".";
            return told + (bleeding ? " Bleeding." : "") + (broken && places.Count > 3 ? " See to the broken bone." : "");
        }

        // "two scratches and a bite": the wounds of one place (without breaks, which name the place themselves), or of all.
        private static string Kinds(IReadOnlyList<Wound> wounds, string place)
        {
            var parts = new List<string>();
            foreach (WoundKind kind in new[] { WoundKind.Scratch, WoundKind.Cut, WoundKind.Shard, WoundKind.Deep, WoundKind.Fracture, WoundKind.Bite })
            {
                if (kind == WoundKind.Fracture && place != null) continue;
                int n = 0;
                foreach (Wound w in wounds)
                {
                    if (w.Kind == kind && (place == null || w.Place == place)) n++;
                }
                if (n == 0) continue;
                string word = WoundRules.KindWord(kind);
                parts.Add(n == 1 ? "a " + word : Number(n) + " " + word + (word.EndsWith("h", StringComparison.Ordinal) ? "es" : "s"));
            }
            return Listed(parts);
        }

        private static string Number(int n)
        {
            string[] words = { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten" };
            return n < words.Length ? words[n] : n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Listed(List<string> parts)
        {
            if (parts.Count == 0) return "";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1)) + " and " + parts[parts.Count - 1];
        }

        /// <summary>Notes a message in the log only.</summary>
        public void Keep(string text, Severity severity, string when)
        {
            LoggedMessage last = _log.Count > 0 ? _log[_log.Count - 1] : null;
            if (last != null && last.Text == text && last.Severity == severity)
            {
                last.Count++;
                last.When = when;
            }
            else
            {
                if (_log.Count >= LogSize) _log.RemoveAt(0);
                _log.Add(new LoggedMessage { Text = text, Severity = severity, When = when });
            }
            LogVersion++;
        }

        private static int Before(FeedLine a, FeedLine b)
        {
            int rank = Rank(b.Severity).CompareTo(Rank(a.Severity));
            return rank != 0 ? rank : b.Order.CompareTo(a.Order);
        }

        private static int Rank(Severity s) => s == Severity.Danger ? 2 : s == Severity.Warning ? 1 : 0;
    }
}
