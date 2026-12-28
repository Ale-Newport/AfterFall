using System;
using System.Collections.Generic;

namespace Afterfall.Core
{
    /// <summary>What a line of a prompt is.</summary>
    public enum PromptKind
    {
        /// <summary>What stands there, or how it is: "Locked".</summary>
        Title,

        /// <summary>A key and what it does.</summary>
        Action,

        /// <summary>What there is to know about the line above.</summary>
        Note
    }

    /// <summary>One short line of a prompt.</summary>
    public readonly struct PromptLine
    {
        public readonly PromptKind Kind;

        /// <summary>The key or button, without brackets; only for an <see cref="PromptKind.Action"/>.</summary>
        public readonly string Key;

        public readonly string Text;

        /// <summary>How far held work has come, 0..1, or -1 when the line tells of none.</summary>
        public readonly float Progress;

        public PromptLine(PromptKind kind, string key, string text, float progress = -1f)
        {
            Kind = kind;
            Key = key ?? "";
            Text = text ?? "";
            Progress = progress;
        }

        public override string ToString() => Key.Length > 0 ? $"[{Key}] {Text}" : Text;
    }

    /// <summary>
    /// Takes the one-line prompts of doors, cars and people apart into short lines: what it is, one line for each key, and what
    /// there is to know. Parts are told apart by " · ", an explanation by " — ", a key by its brackets.
    /// </summary>
    public static class PromptText
    {
        /// <summary>A remark in brackets longer than this gets a line of its own.</summary>
        public const int LongRemark = 24;

        public static void Split(string prompt, List<PromptLine> into)
        {
            into.Clear();
            if (string.IsNullOrEmpty(prompt)) return;
            string facts = null;
            foreach (string part in prompt.Split(new[] { " · ", "\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                string s = part.Trim();
                if (s.Length == 0) continue;
                int end = s[0] == '[' ? s.IndexOf(']') : -1;
                if (end < 0)
                {
                    // Short facts one after another share a line: "fed 80% · water 60%".
                    if (into.Count > 0) facts = facts == null ? s : facts + " · " + s;
                    else Tell(into, PromptKind.Title, "", s);
                    continue;
                }
                Flush(into, ref facts);
                Tell(into, PromptKind.Action, s.Substring(1, end - 1), s.Substring(end + 1).Trim());
            }
            Flush(into, ref facts);
        }

        /// <summary>
        /// The prompt with <paramref name="does"/> said of a key instead of what it says of it, or without the key when that is null.
        /// The same prompt when it does not name the key.
        /// </summary>
        public static string Instead(string prompt, string key, string does)
        {
            if (string.IsNullOrEmpty(prompt)) return prompt;
            int at = Part(prompt, "[" + key + "]");
            if (at < 0) return prompt;
            int end = at;
            while (end < prompt.Length && prompt[end] != '\n' && !Parts(prompt, end)) end++;
            while (end > at && prompt[end - 1] == ' ') end--;
            if (does != null) return prompt.Substring(0, at) + "[" + key + "] " + does + prompt.Substring(end);
            if (at == 0) return prompt.Substring(end).TrimStart(' ', '·', '\n');
            // With what parts it from the line before.
            return prompt.Substring(0, at).TrimEnd(' ', '·', '\n') + prompt.Substring(end);
        }

        /// <summary>What stands there and the first key alone, without the other keys and what follows them.</summary>
        public static string First(string prompt)
        {
            if (string.IsNullOrEmpty(prompt)) return prompt;
            for (int i = 1; i < prompt.Length; i++)
                if (prompt[i] == '[' && Begins(prompt, i)) return prompt.Substring(0, i).TrimEnd(' ', '·', '\n');
            return prompt;
        }

        private static int Part(string prompt, string starts)
        {
            int at = prompt.IndexOf(starts, StringComparison.Ordinal);
            while (at >= 0 && !Begins(prompt, at)) at = prompt.IndexOf(starts, at + 1, StringComparison.Ordinal);
            return at;
        }

        private static bool Begins(string prompt, int at) => at == 0 || prompt[at - 1] == '\n' || at >= 3 && Parts(prompt, at - 3);

        private static bool Parts(string prompt, int at) => string.CompareOrdinal(prompt, at, " · ", 0, 3) == 0;

        private static void Flush(List<PromptLine> into, ref string facts)
        {
            if (facts != null) Tell(into, PromptKind.Note, "", facts);
            facts = null;
        }

        private static void Tell(List<PromptLine> into, PromptKind kind, string key, string text)
        {
            string[] told = text.Split(new[] { " — " }, StringSplitOptions.RemoveEmptyEntries);
            string head = told.Length > 0 ? told[0].Trim() : "", remark = null;
            int open = head.EndsWith(")", StringComparison.Ordinal) ? head.LastIndexOf(" (", StringComparison.Ordinal) : -1;
            if (open > 0 && head.Length - open > LongRemark)
            {
                remark = head.Substring(open + 2, head.Length - open - 3);
                head = head.Substring(0, open);
            }
            float progress = Progress(ref head);
            if (head.Length > 0) into.Add(new PromptLine(kind, key, Capital(head), progress));
            if (remark != null) into.Add(new PromptLine(PromptKind.Note, "", Capital(remark)));
            for (int i = 1; i < told.Length; i++) into.Add(new PromptLine(PromptKind.Note, "", Capital(told[i].Trim())));
        }

        /// <summary>"Smashing a window… 40%" is a line and a bar.</summary>
        private static float Progress(ref string text)
        {
            int at = text.LastIndexOf("… ", StringComparison.Ordinal);
            if (at < 0 || !text.EndsWith("%", StringComparison.Ordinal)) return -1f;
            if (!int.TryParse(text.Substring(at + 2, text.Length - at - 3).Trim(), out int percent)) return -1f;
            text = text.Substring(0, at + 1);
            return Math.Max(0f, Math.Min(1f, percent / 100f));
        }

        /// <summary>The same words at the start of a line.</summary>
        public static string Capital(string s) => s.Length > 0 && char.IsLower(s[0]) ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
    }
}
