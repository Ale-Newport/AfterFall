using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    /// <summary>
    /// A voice that follows a text: a syllable for every vowel, hisses and stops where the consonants are, the melody of a
    /// sentence. Through a radio's small loudspeaker it is a murmur with the rhythm of the words; the words themselves are in
    /// the caption.
    /// </summary>
    public static class Speech
    {
        private struct Part
        {
            public float At, Length, Level, Pitch;
            public Vowel Mouth;

            /// <summary>0 = voiced, 1 = a hiss, 2 = a stop, 3 = silence.</summary>
            public int Kind;

            public float Low, High;
        }

        /// <summary>The speakers: pitch, throat and pace.</summary>
        private static readonly (float Hz, float Size, float Breath, float Lively)[] Speakers =
        {
            (112f, 0.98f, 0.1f, 0.16f), // the announcer of the emergency broadcast
            (196f, 1.15f, 0.14f, 0.26f), // the host of the talk station
            (98f, 0.94f, 0.2f, 0.12f), // the tired voice of the free station
            (128f, 1f, 0.12f, 0.34f), // the disc jockey
            (212f, 1.17f, 0.2f, 0.4f) // a caller
        };

        public static int Voices => Speakers.Length;

        private const float Lead = 0.12f;

        /// <summary>How long a text takes to say.</summary>
        public static float Seconds(string text)
        {
            List<Part> parts = Parts(text);
            Part last = parts.Count > 0 ? parts[parts.Count - 1] : default;
            return (float)Math.Round(Math.Max(0.6f, last.At + last.Length + 0.25f), 2);
        }

        private static Part Voiced(float at, float length, Vowel mouth, float level) => new Part { At = at, Length = length, Mouth = mouth, Level = level };

        private static List<Part> Parts(string text)
        {
            var parts = new List<Part>();
            float at = Lead;
            string s = text.ToLowerInvariant();
            int start = parts.Count, syllable = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i], next = i + 1 < s.Length ? s[i + 1] : ' ';
                float length = 0f;
                if (c >= '0' && c <= '9')
                {
                    // A figure is said as a word of about two syllables.
                    parts.Add(Voiced(at, 0.13f, c % 2 == 0 ? Vowel.Ae : Vowel.Oh, 1f));
                    parts.Add(Voiced(at + 0.13f, 0.09f, Vowel.Ee, 0.6f));
                    length = 0.24f;
                    syllable++;
                }
                else if ("aeiouy".IndexOf(c) >= 0)
                {
                    Vowel v = c == 'a' ? (next == 'r' || next == 'l' ? Vowel.Ah : Vowel.Ae) : c == 'e' ? (next == 'e' || next == 'a' ? Vowel.Ee : next == 'r' ? Vowel.Er : Vowel.Eh) : c == 'i' || c == 'y' ? Vowel.Ee :
                        c == 'o' ? (next == 'o' ? Vowel.Oo : Vowel.Oh) : Vowel.Uh;
                    // A silent e, and the second letter of a pair, only lengthen what came before.
                    bool pair = i > 0 && "aeiou".IndexOf(s[i - 1]) >= 0, silent = c == 'e' && !char.IsLetter(next) && i > 1 && char.IsLetter(s[i - 1]) && !pair;
                    if (silent) continue;
                    length = pair ? 0.05f : 0.105f + (syllable % 3 == 0 ? 0.035f : 0f);
                    parts.Add(Voiced(at, length, v, pair ? 0.85f : syllable % 3 == 0 ? 1f : 0.8f));
                    if (!pair) syllable++;
                }
                else if ("szcxf".IndexOf(c) >= 0 || (c == 's' && next == 'h'))
                {
                    length = 0.075f;
                    parts.Add(new Part { At = at, Length = length, Kind = 1, Level = c == 'f' ? 0.2f : 0.5f, Low = c == 'f' ? 1200f : 3200f, High = 8000f });
                }
                else if ("tkpqh".IndexOf(c) >= 0)
                {
                    if (c == next) continue;
                    length = c == 'h' ? 0.04f : 0.06f;
                    parts.Add(new Part { At = at + (c == 'h' ? 0f : 0.03f), Length = 0.03f, Kind = 2, Level = c == 'h' ? 0.2f : 0.6f, Low = c == 'p' ? 500f : 1500f, High = c == 'k' ? 3500f : 6500f });
                }
                else if ("mnlrwvjgbd".IndexOf(c) >= 0)
                {
                    if (c == next) continue;
                    length = 0.05f;
                    parts.Add(Voiced(at, length, c == 'r' || c == 'l' ? Vowel.Er : new Vowel(280f, 1100f, 2200f), "bdg".IndexOf(c) >= 0 ? 0.25f : 0.5f));
                }
                else if (c == ' ') length = 0.035f;
                else if (c == ',' || c == ';' || c == ':' || c == '-') length = 0.22f;
                else if (c == '.' || c == '!' || c == '?')
                {
                    length = 0.42f;
                    Melody(parts, start, at, c == '?');
                    start = parts.Count;
                    syllable = 0;
                }
                at += length;
            }
            Melody(parts, start, at, false);
            return parts;
        }

        /// <summary>A sentence starts high, sinks, and lands (or rises, when it asks).</summary>
        private static void Melody(List<Part> parts, int from, float end, bool asks)
        {
            if (from >= parts.Count) return;
            float begin = parts[from].At, span = Math.Max(0.2f, end - begin);
            for (int i = from; i < parts.Count; i++)
            {
                Part p = parts[i];
                float k = (p.At - begin) / span;
                p.Pitch = 0.9f - 1.6f * k + (k > 0.82f ? (asks ? 2.2f : -0.7f) * (k - 0.82f) / 0.18f : 0f) + 0.55f * (float)Math.Sin(i * 1.7f);
                parts[i] = p;
            }
        }

        /// <summary>Says a text from the beginning of the sound.</summary>
        public static void Say(SynthVoice v, string text, int speaker)
        {
            (float hz, float size, float breath, float lively) = Speakers[((speaker % Speakers.Length) + Speakers.Length) % Speakers.Length];
            List<Part> parts = Parts(text);
            var voiced = new List<Part>();
            foreach (Part p in parts)
            {
                if (p.Kind == 0) voiced.Add(p);
                else v.Burst(p.At, p.Kind == 1 ? 0.02f : 0.001f, p.Kind == 1 ? p.Length * 0.35f : 0.011f, p.Low, Math.Min(p.High, v.Rate * 0.42f), p.Level * 0.55f);
            }
            if (voiced.Count == 0) return;
            // One breath of the voice for the whole text; the tables below say what the mouth does when.
            int now = 0;
            float held = 0f, pitch = 0f;
            Vowel mouth = voiced[0].Mouth;
            float lastT = 0f;
            v.Speak(0f, new Throat
            {
                Seconds = v.Seconds,
                Size = size,
                Breath = breath,
                Effort = 0.6f,
                Jitter = 0.012f,
                Shimmer = 0.05f,
                Drive = 1.2f,
                Pitch = t =>
                {
                    while (now + 1 < voiced.Count && voiced[now + 1].At <= t) now++;
                    pitch += (voiced[now].Pitch - pitch) * 0.0006f * (22050f / v.Rate) * 2f;
                    return hz * (1f + lively * pitch);
                },
                Level = t =>
                {
                    Part p = voiced[now];
                    bool on = t >= p.At && t < p.At + p.Length;
                    held += ((on ? p.Level : 0f) - held) * (on ? 0.006f : 0.004f) * (22050f / v.Rate);
                    return held;
                },
                Mouth = t =>
                {
                    // The tongue needs about thirty milliseconds from one place to the next.
                    float k = Math.Min(1f, Math.Max(0f, t - lastT) * 32f);
                    lastT = t;
                    mouth = Vowel.Between(mouth, voiced[now].Mouth, k);
                    return mouth;
                }
            }, 1f);
        }

        /// <summary>A radio's small loudspeaker: neither lows nor highs, and a little hard.</summary>
        public static void ThroughSpeaker(SynthVoice v)
        {
            v.Pass(330f, 3600f);
            v.Through((t, x) => SynthVoice.Soft(x * 2.2f) * 0.6f);
            v.Pass(300f, 3900f);
        }
    }
}
