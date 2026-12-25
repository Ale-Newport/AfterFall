using System;
using System.Collections.Generic;
using System.Text;

namespace Afterfall.Services
{
    /// <summary>When an action listens. Two actions may share a key only when they never listen together.</summary>
    [Flags]
    public enum ControlUse
    {
        OnFoot = 1,
        Driving = 2,
        Strategic = 4,
        InWindows = 8,
        Playing = OnFoot | Driving,
        Always = Playing | Strategic | InWindows
    }

    /// <summary>One key or button an action listens to.</summary>
    public sealed class ControlSlot
    {
        public string Map = "";
        public string Action = "";

        /// <summary>The direction, for actions made of several keys ("up").</summary>
        public string Part = "";

        /// <summary>The button that must be held with it ("" for none).</summary>
        public string With = "";

        /// <summary>The key it comes with, and the one it has now.</summary>
        public string Default = "";
        public string Path = "";
        public ControlUse Use = ControlUse.Always;

        /// <summary>The same in every session and version, as long as the action keeps its name and default.</summary>
        public string Id => $"{Map}/{Action}|{Part}|{With}|{Default}";
    }

    /// <summary>The rules of rebinding: which key is taken, exchanging two, and the text the choices are kept as.</summary>
    public static class ControlBindings
    {
        /// <summary>The action that already uses <paramref name="path"/> while <paramref name="wants"/> listens, or null.</summary>
        public static ControlSlot TakenBy(IEnumerable<ControlSlot> all, ControlSlot wants, string path)
        {
            foreach (ControlSlot s in all)
            {
                if (s == wants || (s.Use & wants.Use) == 0) continue;
                if (Same(s.Path, path) && Same(s.With, wants.With)) return s;
            }
            return null;
        }

        /// <summary>Every pair of actions that listens to the same key at the same time.</summary>
        public static List<(ControlSlot, ControlSlot)> Clashes(IReadOnlyList<ControlSlot> all)
        {
            var found = new List<(ControlSlot, ControlSlot)>();
            for (int i = 0; i < all.Count; i++)
                for (int j = i + 1; j < all.Count; j++)
                    if ((all[i].Use & all[j].Use) != 0 && Same(all[i].Path, all[j].Path) && Same(all[i].With, all[j].With)) found.Add((all[i], all[j]));
            return found;
        }

        /// <summary>Gives <paramref name="wants"/> the key; the action that had it takes the old one in exchange.</summary>
        public static void Give(ControlSlot wants, string path, ControlSlot had)
        {
            if (had != null) had.Path = wants.Path;
            wants.Path = path;
        }

        public static string Write(IEnumerable<ControlSlot> all)
        {
            var text = new StringBuilder();
            foreach (ControlSlot s in all)
                if (!Same(s.Path, s.Default)) text.Append(s.Id).Append('\t').Append(s.Path).Append('\n');
            return text.ToString();
        }

        /// <summary>Applies what <see cref="Write"/> made; lines of actions that no longer exist are passed over.</summary>
        public static int Read(string text, IEnumerable<ControlSlot> all)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            var chosen = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in text.Split('\n'))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0 && tab < line.Length - 1 && line[tab + 1] == '<') chosen[line.Substring(0, tab)] = line.Substring(tab + 1);
            }
            int applied = 0;
            foreach (ControlSlot s in all)
            {
                if (!chosen.TryGetValue(s.Id, out string path)) continue;
                s.Path = path;
                applied++;
            }
            return applied;
        }

        private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
