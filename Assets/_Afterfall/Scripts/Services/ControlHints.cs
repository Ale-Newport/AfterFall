using System;
using System.Text;

namespace Afterfall.Services
{
    /// <summary>
    /// Hints and prompts are written with the default keys ("[E] Open", "hold E to build", "LMB place"). Before they are
    /// shown, each key is replaced by what the player presses for it now: a rebound key, or a button of the gamepad.
    /// </summary>
    public static class ControlHints
    {
        private const int LongestKey = 24;
        private static readonly string[] Verbs = { "press", "hold", "holding" };

        // Words that are never anything but a key; single letters count only in brackets or after a verb.
        private static readonly string[] Words = { "LMB", "RMB", "WASD", "Esc", "Tab", "F1", "F3", "F5", "F6", "F7", "F9" };

        /// <summary>
        /// <paramref name="text"/> with its keys named by <paramref name="nameOf"/>, which gives null for a key that keeps
        /// its name and "" for one that the device in use does not have: "Show the overlay (F3)" and "(F1 for help)" lose their
        /// bracket then.
        /// The same string comes back when nothing changes.
        /// </summary>
        public static string Translate(string text, Func<string, string> nameOf)
        {
            if (string.IsNullOrEmpty(text)) return text;
            StringBuilder made = null;
            int copied = 0;
            int i = 0;
            while (i < text.Length)
            {
                int start = i, end = i;
                string name = null;
                if (text[i] == '[')
                {
                    int close = text.IndexOf(']', i, Math.Min(LongestKey, text.Length - i));
                    if (close > i + 1)
                    {
                        string inside = Bracket(text.Substring(i + 1, close - i - 1), nameOf);
                        if (inside != null) name = "[" + inside + "]";
                        end = close + 1;
                    }
                }
                else if (StartsWord(text, i))
                {
                    int stop = WordEnd(text, i);
                    if (IsKeyWord(text, i, stop))
                    {
                        name = nameOf(text.Substring(i, stop - i));
                        end = stop;
                    }
                    else if (IsVerb(text, i, stop) && stop + 1 < text.Length && text[stop] == ' ')
                    {
                        int keyEnd = WordEnd(text, stop + 1);
                        // "hold E", never "hold a door": a key is one capital letter on its own.
                        if (keyEnd == stop + 2 && text[stop + 1] >= 'A' && text[stop + 1] <= 'Z')
                        {
                            start = stop + 1;
                            name = nameOf(text.Substring(start, 1));
                            end = keyEnd;
                        }
                        else end = stop;
                    }
                    else end = stop;
                }
                if (name != null && name.Length == 0)
                {
                    int shut = start > 1 && text[start - 1] == '(' && text[start - 2] == ' ' ? text.IndexOf(')', end) : -1;
                    if (shut >= 0)
                    {
                        start -= 2;
                        end = shut + 1;
                    }
                    else name = null;
                }
                if (name != null)
                {
                    made ??= new StringBuilder(text.Length + 16);
                    made.Append(text, copied, start - copied).Append(name);
                    copied = end;
                }
                i = Math.Max(end, i + 1);
            }
            return made == null ? text : made.Append(text, copied, text.Length - copied).ToString();
        }

        /// <summary>The words inside the brackets: "E", "Hold X", "E / LMB", "W/S"; null when they are not keys.</summary>
        private static string Bracket(string inside, Func<string, string> nameOf)
        {
            const string hold = "Hold ";
            string prefix = inside.StartsWith(hold, StringComparison.Ordinal) ? hold : "";
            string keys = inside.Substring(prefix.Length);
            string whole = nameOf(keys);
            if (!string.IsNullOrEmpty(whole)) return prefix + whole;
            if (keys.IndexOf('/') < 0) return null;
            string between = keys.Contains(" / ") ? " / " : "/";
            string[] parts = keys.Split('/');
            bool any = false;
            for (int i = 0; i < parts.Length; i++)
            {
                string key = parts[i].Trim();
                string name = nameOf(key);
                any |= !string.IsNullOrEmpty(name);
                parts[i] = string.IsNullOrEmpty(name) ? key : name;
            }
            return any ? prefix + string.Join(between, parts) : null;
        }

        private static bool StartsWord(string text, int i) => char.IsLetter(text[i]) && (i == 0 || !char.IsLetterOrDigit(text[i - 1]));

        private static int WordEnd(string text, int i)
        {
            while (i < text.Length && char.IsLetterOrDigit(text[i])) i++;
            return i;
        }

        private static bool IsKeyWord(string text, int start, int end)
        {
            foreach (string w in Words)
                if (w.Length == end - start && string.CompareOrdinal(text, start, w, 0, w.Length) == 0) return true;
            return false;
        }

        private static bool IsVerb(string text, int start, int end)
        {
            foreach (string v in Verbs)
                if (v.Length == end - start && string.Compare(text, start, v, 0, v.Length, StringComparison.OrdinalIgnoreCase) == 0) return true;
            return false;
        }
    }
}
