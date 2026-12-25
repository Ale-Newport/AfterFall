using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>The kinds of music the stations play.</summary>
    public enum MusicStyle
    {
        Country,
        Rock,
        Synth,
        Jazz
    }

    /// <summary>
    /// Plays music on a <see cref="SynthVoice"/>: chords from a progression, a melody built from a motif that comes back changed,
    /// and the instruments of each style. Notes are MIDI numbers (69 = the A of 440 Hz).
    /// </summary>
    public sealed class Musician
    {
        private readonly SynthVoice _v;
        private readonly float _beat;

        public Musician(SynthVoice v, float beatsPerMinute)
        {
            _v = v;
            _beat = 60f / beatsPerMinute;
        }

        public static float Hz(int note) => 440f * (float)Math.Pow(2.0, (note - 69) / 12.0);

        /// <summary>The bars of a song and its tempo; every song is a little different.</summary>
        public static (int Bars, float Tempo) FormOf(MusicStyle style, int take)
        {
            switch (style)
            {
                case MusicStyle.Country: return (20, 98f + take * 7f);
                case MusicStyle.Rock: return (24, 122f + take * 8f);
                case MusicStyle.Synth: return (24, 102f + take * 6f);
                default: return (16, 70f + take * 6f);
            }
        }

        public static float SecondsOf(MusicStyle style, int take)
        {
            (int bars, float tempo) = FormOf(style, take);
            return bars * 4f * 60f / tempo + 3f;
        }

        private static readonly int[] Major = { 0, 2, 4, 5, 7, 9, 11 }, Minor = { 0, 2, 3, 5, 7, 8, 10 };

        private static int Degree(int key, int[] scale, int degree)
        {
            int octave = (int)Math.Floor(degree / 7.0);
            return key + 12 * octave + scale[degree - octave * 7];
        }

        // ------------------------------------------------------------------ songs

        /// <summary>A whole piece for the radio: an opening, verses and choruses, and a last chord that rings out.</summary>
        public static void Song(SynthVoice v, MusicStyle style, int take)
        {
            (int bars, float tempo) = FormOf(style, take);
            var m = new Musician(v, tempo);
            int[][] verse, chorus;
            int key;
            int[] scale;
            switch (style)
            {
                case MusicStyle.Country:
                    verse = new[] { new[] { 0, 0, 3, 0, 0, 0, 4, 4 }, new[] { 0, 3, 0, 4, 0, 3, 4, 0 }, new[] { 0, 5, 3, 4, 0, 5, 4, 0 } };
                    chorus = new[] { new[] { 3, 3, 0, 0, 4, 4, 0, 0 }, new[] { 3, 0, 4, 0, 3, 0, 4, 0 } };
                    key = 55 + new[] { 0, 2, -3 }[take % 3];
                    scale = Major;
                    break;
                case MusicStyle.Rock:
                    verse = new[] { new[] { 0, 0, 5, 6, 0, 0, 5, 6 }, new[] { 0, 6, 5, 5, 0, 6, 3, 4 }, new[] { 0, 3, 0, 6, 0, 3, 5, 6 } };
                    chorus = new[] { new[] { 5, 6, 0, 0, 5, 6, 0, 4 }, new[] { 2, 6, 0, 5, 2, 6, 0, 0 } };
                    key = 52 + new[] { 0, 5, 2 }[take % 3];
                    scale = Minor;
                    break;
                case MusicStyle.Synth:
                    verse = new[] { new[] { 0, 0, 5, 5, 2, 2, 6, 6 }, new[] { 0, 5, 2, 6, 0, 5, 3, 4 }, new[] { 0, 0, 3, 3, 5, 5, 6, 6 } };
                    chorus = new[] { new[] { 5, 6, 0, 2, 5, 6, 0, 0 }, new[] { 3, 0, 5, 6, 3, 0, 6, 6 } };
                    key = 57 + new[] { 0, -4, 3 }[take % 3];
                    scale = Minor;
                    break;
                default:
                    verse = new[] { new[] { 1, 4, 0, 5, 1, 4, 0, 0 }, new[] { 0, 5, 1, 4, 2, 5, 1, 4 }, new[] { 0, 3, 2, 5, 1, 4, 0, 4 } };
                    chorus = new[] { new[] { 3, 3, 2, 5, 1, 4, 0, 0 }, new[] { 5, 1, 4, 0, 3, 1, 4, 4 } };
                    key = 58 + new[] { 0, 5, -5 }[take % 3];
                    scale = Major;
                    break;
            }
            int[] a = verse[take % verse.Length], b = chorus[take % chorus.Length];
            Motif first = m.Invent(style), second = m.Invent(style);
            for (int bar = 0; bar < bars; bar++)
            {
                // Four bars to open, then verse and chorus of eight bars in turn.
                int part = bar < 4 ? 0 : (bar - 4) / 8 % 2 == 0 ? 1 : 2, chord = part == 2 ? b[(bar - 4) % 8] : a[bar < 4 ? bar : (bar - 4) % 8];
                bool last = bar == bars - 1;
                if (last) chord = 0;
                m.Bar(style, bar, part, key, scale, chord, last);
                if (part > 0 && !last) m.Melody(style, bar, part == 2 ? second : first, key, scale, chord, (bar - 4) % 4);
            }
            m.Ending(style, bars, key, scale);
            switch (style)
            {
                case MusicStyle.Country:
                    v.Tail(0.7f, 0.16f, 3800f);
                    break;
                case MusicStyle.Rock:
                    v.Tail(0.8f, 0.14f, 4200f);
                    break;
                case MusicStyle.Synth:
                    v.Tail(1.9f, 0.3f, 4600f);
                    break;
                default:
                    v.Tail(1.4f, 0.22f, 3200f);
                    break;
            }
        }

        /// <summary>A short idea: where its notes fall in two bars, how long they are, and how it moves over the scale.</summary>
        private struct Motif
        {
            public float[] At, Length;
            public int[] Step;
        }

        private Motif Invent(MusicStyle style)
        {
            float[][] rhythms = style == MusicStyle.Jazz
                ? new[] { new[] { 0.67f, 1f, 1.67f, 2.67f, 4f, 5.67f }, new[] { 0f, 1.67f, 2f, 3.67f, 4.67f, 6f }, new[] { 1f, 1.67f, 2.67f, 3f, 5f, 5.67f } }
                : style == MusicStyle.Country
                    ? new[] { new[] { 0f, 1f, 1.5f, 2f, 3f, 4f, 5f, 6f }, new[] { 0.5f, 1f, 2f, 2.5f, 3f, 4.5f, 6f }, new[] { 0f, 1.5f, 2f, 3.5f, 4f, 5.5f } }
                    : new[] { new[] { 0f, 1.5f, 3f, 4f, 5.5f }, new[] { 0f, 0.5f, 1.5f, 2.5f, 4f, 6f }, new[] { 0f, 2f, 3.5f, 4f, 4.5f, 5.5f } };
            float[] at = rhythms[_v.Pick(rhythms.Length)];
            var m = new Motif { At = at, Length = new float[at.Length], Step = new int[at.Length] };
            int where = 0;
            for (int i = 0; i < at.Length; i++)
            {
                m.Length[i] = Math.Min(2f, (i + 1 < at.Length ? at[i + 1] : 7.6f) - at[i]) * 0.92f;
                m.Step[i] = where;
                // Mostly neighbours, now and then a leap that is answered by a step back.
                where += _v.Chance(0.22f) ? (where > 1 ? -3 : 3) : _v.Chance(where > 2 ? 0.25f : where < -2 ? 0.75f : 0.5f) ? 1 : -1;
            }
            return m;
        }

        private void Melody(MusicStyle style, int bar, Motif motif, int key, int[] scale, int chord, int inPhrase)
        {
            for (int i = 0; i < motif.At.Length; i++)
            {
                bool second = motif.At[i] >= 4f;
                // Two bars of the idea, the same idea over the next chords, and the last bar comes to rest.
                if (second != (inPhrase % 2 == 1)) continue;
                float at = (motif.At[i] % 4f + bar * 4f) * _beat;
                int step = motif.Step[i];
                float beatIn = motif.At[i] % 4f;
                bool strong = beatIn == 0f || beatIn == 2f;
                int degree = chord + step;
                if (strong) degree = NearestChordTone(chord, degree);
                if (inPhrase == 3 && i == motif.At.Length - 1) degree = NearestChordTone(chord, chord);
                int note = Degree(key + 12, scale, degree);
                while (note > key + 28) note -= 12;
                while (note < key + 9) note += 12;
                Lead(style, at + _v.Range(-0.008f, 0.012f), note, motif.Length[i] * _beat);
            }
        }

        private static int NearestChordTone(int chord, int degree)
        {
            int best = degree, off = 99;
            for (int d = degree - 2; d <= degree + 2; d++)
            {
                int k = ((d - chord) % 7 + 7) % 7;
                if (k != 0 && k != 2 && k != 4) continue;
                if (Math.Abs(d - degree) >= off) continue;
                off = Math.Abs(d - degree);
                best = d;
            }
            return best;
        }

        // ------------------------------------------------------------------ one bar of the band

        private void Bar(MusicStyle style, int bar, int part, int key, int[] scale, int chord, bool last)
        {
            float t0 = bar * 4f * _beat;
            int root = Degree(key, scale, chord), low = root - 24;
            while (low < 33) low += 12;
            while (low > 47) low -= 12;
            int fifth = low + (style == MusicStyle.Jazz ? 7 : Degree(key, scale, chord + 4) - root);
            if (last) return;
            switch (style)
            {
                case MusicStyle.Country:
                    for (int half = 0; half < 2; half++)
                    {
                        float at = t0 + half * 2f * _beat;
                        _v.Pluck(at, Hz(half == 0 ? low : fifth > 43 ? fifth - 12 : fifth), 0.85f, 1.1f, 0.75f);
                        Strum(at + _beat, key, scale, chord, 0.3f, 0.8f, 0.35f, true);
                        if (part > 0) Strum(at + 1.5f * _beat, key, scale, chord, 0.16f, 0.5f, 0.3f, false);
                        _v.Burst(at + _beat, 0.002f, 0.045f, 1200f, 6500f, 0.2f);
                        if (part == 2) _v.Thump(at, 95f, 52f, 0.03f, 0.002f, 0.07f, 0.5f);
                    }
                    for (int e = 0; e < 8; e++) _v.Burst(t0 + e * 0.5f * _beat, 0.004f, 0.02f, 4000f, 9500f, e % 2 == 0 ? 0.05f : 0.08f);
                    break;
                case MusicStyle.Rock:
                    for (int e = 0; e < 8; e++)
                    {
                        float at = t0 + e * 0.5f * _beat;
                        Bass(at, Hz(e == 7 && part == 2 ? fifth : low), 0.5f * _beat, 0.5f);
                        _v.Burst(at, 0.001f, part == 2 ? 0.06f : 0.02f, 5000f, 10500f, e % 2 == 0 ? 0.18f : 0.11f);
                    }
                    Drum(t0, part == 0 ? 0.5f : 0.95f);
                    Drum(t0 + (bar % 2 == 0 ? 2.5f : 2f) * _beat, 0.85f);
                    if (part == 2) Drum(t0 + 1.5f * _beat, 0.6f);
                    if (part > 0)
                    {
                        Snare(t0 + _beat, 0.8f, 0.09f);
                        Snare(t0 + 3f * _beat, 0.8f, 0.09f);
                    }
                    Power(t0, low + 12, part == 2 ? 3.9f * _beat : 1.4f * _beat, part == 2 ? 0.34f : 0.26f);
                    if (part != 2) Power(t0 + 2f * _beat, low + 12, 1.4f * _beat, 0.24f);
                    break;
                case MusicStyle.Synth:
                    int[] arp = { 0, 2, 4, 7, 4, 2, 7, 4 };
                    for (int s = 0; s < 16; s++)
                        Blip(t0 + s * 0.25f * _beat, Hz(Degree(key, scale, chord + arp[s % 8]) + (part == 2 ? 12 : 0)), 0.22f * _beat, 0.13f + (s % 4 == 0 ? 0.05f : 0f));
                    for (int e = 0; e < 8; e++) Bass(t0 + e * 0.5f * _beat, Hz(e % 2 == 0 ? low : low + 12), 0.42f * _beat, 0.45f);
                    Pad(t0, key, scale, chord, 4.05f * _beat, 0.12f);
                    if (part > 0)
                        for (int b = 0; b < 4; b++) Drum(t0 + b * _beat, 0.8f);
                    if (part > 0)
                    {
                        Snare(t0 + _beat, 0.75f, 0.16f);
                        Snare(t0 + 3f * _beat, 0.75f, 0.16f);
                        for (int e = 0; e < 4; e++) _v.Burst(t0 + (e + 0.5f) * _beat, 0.001f, 0.02f, 6000f, 10500f, 0.14f);
                    }
                    break;
                default:
                    // A walking bass, brushes in circles, and chords off the beat.
                    int next = low + (_v.Chance(0.5f) ? 2 : -1);
                    int third = low + (Degree(key, scale, chord + 2) - root);
                    int[] walk = { low, third, fifth, next };
                    for (int b = 0; b < 4; b++)
                    {
                        _v.Pluck(t0 + b * _beat, Hz(walk[b]), 0.8f, 0.9f, 0.85f);
                        _v.Burst(t0 + b * _beat, 0.08f, 0.12f, 1800f, 7000f, 0.05f);
                        if (b % 2 == 1)
                        {
                            _v.Burst(t0 + b * _beat, 0.002f, 0.03f, 6000f, 10500f, 0.1f);
                            _v.Burst(t0 + (b + 0.67f) * _beat, 0.002f, 0.02f, 6000f, 10500f, 0.07f);
                        }
                    }
                    float[][] comps = { new[] { 0.67f, 2.67f }, new[] { 0f, 1.67f }, new[] { 1f, 2.67f }, new[] { 0f, 2f, 3.67f } };
                    foreach (float c in comps[_v.Pick(comps.Length)])
                        for (int i = 1; i < 4; i++)
                            _v.Fm(t0 + c * _beat + i * 0.004f, Hz(Degree(key, scale, chord + i * 2)), 1f, 1.1f, 0.25f, 0.004f, 0.35f, 0.13f);
                    break;
            }
        }

        private void Ending(MusicStyle style, int bars, int key, int[] scale)
        {
            float at = (bars - 1) * 4f * _beat;
            int low = key - 24;
            while (low < 33) low += 12;
            switch (style)
            {
                case MusicStyle.Country:
                    _v.Pluck(at, Hz(low), 0.9f, 3.2f, 0.7f);
                    Strum(at + 0.02f, key, scale, 0, 0.4f, 3.4f, 0.25f, true);
                    break;
                case MusicStyle.Rock:
                    Power(at, low + 12, 3.2f, 0.36f);
                    Drum(at, 1f);
                    _v.Burst(at, 0.002f, 0.7f, 3000f, 10500f, 0.3f);
                    break;
                case MusicStyle.Synth:
                    Pad(at, key, scale, 0, 4.4f, 0.2f);
                    Bass(at, Hz(low), 3f, 0.4f);
                    Drum(at, 0.9f);
                    break;
                default:
                    _v.Pluck(at, Hz(low), 0.8f, 3f, 0.8f);
                    for (int i = 0; i < 5; i++) _v.Fm(at + i * 0.05f, Hz(Degree(key, scale, i * 2)), 1f, 1f, 0.6f, 0.005f, 1f, 0.15f);
                    break;
            }
        }

        // ------------------------------------------------------------------ instruments

        private void Strum(float at, int key, int[] scale, int chord, float amp, float ring, float dull, bool down)
        {
            int[] voices = { -7, -3, 0, 2, 4 };
            for (int i = 0; i < voices.Length; i++)
            {
                int d = voices[down ? i : voices.Length - 1 - i];
                // Root, third and fifth over an octave and a half.
                int degree = chord + (d == -7 ? -7 : d == -3 ? -3 : d);
                _v.Pluck(at + i * 0.011f, Hz(Degree(key, scale, degree)), amp * _v.Range(0.85f, 1.1f), ring, dull);
            }
        }

        private void Drum(float at, float amp)
        {
            _v.Thump(at, 145f, 47f, 0.025f, 0.001f, 0.085f, amp);
            _v.Burst(at, 0.0004f, 0.004f, 1200f, 6000f, amp * 0.35f);
        }

        private void Snare(float at, float amp, float tail)
        {
            _v.Burst(at, 0.0006f, tail, 900f, 8500f, amp * 0.8f);
            _v.Mode(at, 188f, amp * 0.55f, 0.13f);
            _v.Mode(at, 331f, amp * 0.3f, 0.08f);
        }

        private void Tone(float at, float seconds, Func<float, float> sample)
        {
            int start = (int)(at * _v.Rate), count = (int)(seconds * _v.Rate), n = _v.Samples.Length;
            for (int i = 0; i < count; i++)
            {
                int k = start + i;
                if (k < 0) continue;
                if (k >= n)
                {
                    if (!_v.Loop) return;
                    k %= n;
                }
                _v.Samples[k] += sample(i / (float)_v.Rate);
            }
        }

        private void Bass(float at, float hz, float seconds, float amp)
        {
            double p = 0.0, q = 0.0;
            var f = new Svf(700f, 1.1, _v.Rate);
            Tone(at, seconds + 0.03f, t =>
            {
                f.Tune(260f + 900f * Math.Exp(-t * 14f), 1.1, _v.Rate);
                return (f.Low(_v.Saw(ref p, hz)) * 0.7f + _v.Sine(ref q, hz) * 0.6f) * SynthVoice.Hold(t, seconds + 0.03f, 0.004f, 0.04f) * amp;
            });
        }

        /// <summary>Two strings a fifth apart through an amplifier that is turned up too far.</summary>
        private void Power(float at, int note, float seconds, float amp)
        {
            double a = 0.0, b = 0.0, c = 0.0;
            var f = new Svf(2300f, 0.7, _v.Rate);
            var g = new Svf(90f, 0.7, _v.Rate);
            float hz = Hz(note);
            Tone(at, seconds, t =>
            {
                float x = _v.Saw(ref a, hz) + _v.Saw(ref b, hz * 1.4983f) + 0.6f * _v.Saw(ref c, hz * 2.003f);
                return g.High(f.Low(SynthVoice.Soft(x * 2.6f))) * SynthVoice.Hold(t, seconds, 0.004f, 0.05f) * amp;
            });
        }

        private void Blip(float at, float hz, float seconds, float amp)
        {
            double p = 0.0;
            var f = new Svf(1500f, 1.6, _v.Rate);
            Tone(at, seconds, t =>
            {
                f.Tune(700f + 3000f * Math.Exp(-t * 18f), 1.6, _v.Rate);
                return f.Low(_v.Saw(ref p, hz)) * SynthVoice.Hold(t, seconds, 0.003f, 0.05f) * amp;
            });
        }

        private void Pad(float at, int key, int[] scale, int chord, float seconds, float amp)
        {
            for (int i = 0; i < 3; i++)
            {
                double p = 0.0, q = 0.0;
                float hz = Hz(Degree(key, scale, chord + i * 2));
                var f = new Svf(1100f, 0.7, _v.Rate);
                Tone(at, seconds, t => f.Low(_v.Saw(ref p, hz * 1.003f) + _v.Saw(ref q, hz * 0.997f)) * SynthVoice.Hold(t, seconds, 0.3f, 0.4f) * amp * 0.6f);
            }
        }

        private void Lead(MusicStyle style, float at, int note, float seconds)
        {
            double p = 0.0, q = 0.0;
            float hz = Hz(note);
            switch (style)
            {
                case MusicStyle.Country:
                    // A steel guitar: it slides up to the note and trembles.
                    Tone(at, seconds + 0.2f, t =>
                    {
                        float bend = 1f - 0.055f * (float)Math.Exp(-t * 16f), vib = 1f + 0.006f * SynthVoice.Smooth((t - 0.15f) / 0.2f) * (float)Math.Sin(2.0 * Math.PI * 5.6 * t);
                        float w = hz * bend * vib;
                        return (_v.Sine(ref p, w) + 0.3f * _v.Sine(ref q, w * 2f)) * SynthVoice.Hold(t, seconds + 0.2f, 0.012f, 0.18f) * (float)Math.Exp(-t * 1.1f) * 0.42f;
                    });
                    _v.Pluck(at, hz, 0.22f, 0.7f, 0.3f);
                    break;
                case MusicStyle.Rock:
                    var amp = new Svf(2600f, 0.8, _v.Rate);
                    Tone(at, seconds, t =>
                    {
                        float vib = 1f + 0.007f * SynthVoice.Smooth((t - 0.12f) / 0.15f) * (float)Math.Sin(2.0 * Math.PI * 6.1 * t);
                        return amp.Low(SynthVoice.Soft(3f * _v.Saw(ref p, hz * vib))) * SynthVoice.Hold(t, seconds, 0.006f, 0.05f) * 0.27f;
                    });
                    break;
                case MusicStyle.Synth:
                    var soft = new Svf(2400f, 1.2, _v.Rate);
                    Tone(at, seconds, t =>
                    {
                        float vib = 1f + 0.004f * (float)Math.Sin(2.0 * Math.PI * 5.2 * t);
                        return soft.Low(_v.Square(ref p, hz * vib, 0.32) + 0.6f * _v.Saw(ref q, hz * vib * 1.005f)) * SynthVoice.Hold(t, seconds, 0.015f, 0.09f) * 0.2f;
                    });
                    break;
                default:
                    // A muted horn: a narrow, nasal band and a late tremble.
                    var mute = new Svf(1250f, 2.4, _v.Rate);
                    var body = new Svf(1900f, 0.7, _v.Rate);
                    Tone(at, seconds, t =>
                    {
                        float vib = 1f + 0.007f * SynthVoice.Smooth((t - 0.25f) / 0.25f) * (float)Math.Sin(2.0 * Math.PI * 5.1 * t);
                        float x = _v.Saw(ref p, hz * vib) + 0.04f * _v.Noise();
                        return (mute.Band(x) * 0.9f + body.Low(x) * 0.25f) * SynthVoice.Hold(t, seconds, 0.035f, 0.08f) * 0.34f;
                    });
                    break;
            }
        }

        // ------------------------------------------------------------------ the music of danger

        public const float TensionTempo = 84f;
        public const int TensionBars = 8;
        public static float TensionSeconds => TensionBars * 4f * 60f / TensionTempo;

        /// <summary>One layer of the tension music. All of them are eight bars in D minor at the same tempo, so they fit on top of each other.</summary>
        public static void Stem(SynthVoice v, string stem)
        {
            var m = new Musician(v, TensionTempo);
            float b = m._beat;
            switch (stem)
            {
                case "drone":
                    double p1 = 0.0, p2 = 0.0, p3 = 0.0, p4 = 0.0;
                    float d1 = v.Whole(Hz(26)), d2 = v.Whole(Hz(38) * 1.004f), a2 = v.Whole(Hz(45)), sub = v.Whole(Hz(38) * 0.996f);
                    var low = new Svf(300f, 0.9, v.Rate);
                    v.Layer(t =>
                    {
                        float breathe = 0.5f - 0.5f * (float)Math.Cos(2.0 * Math.PI * t / (v.Seconds / 4f));
                        low.Tune(160f + 330f * breathe, 0.9, v.Rate);
                        return low.Low(v.Saw(ref p1, d1) + 0.8f * v.Saw(ref p2, d2) + 0.8f * v.Saw(ref p3, sub) + 0.35f * v.Saw(ref p4, a2)) * (0.65f + 0.35f * breathe);
                    }, 0.05f, true);
                    var air = new Svf(900f, 0.8, v.Rate);
                    v.Layer(t => air.Band(v.Noise()) * 0.05f, 1f);
                    break;
                case "pulse":
                    int[] roots = { 38, 38, 38, 38, 41, 41, 36, 37 };
                    for (int bar = 0; bar < TensionBars; bar++)
                        for (int e = 0; e < 8; e++)
                            m.Bass((bar * 4f + e * 0.5f) * b, Hz(roots[bar] - (e == 6 ? 0 : 12) + 0), 0.3f * b, e % 4 == 0 ? 0.75f : e == 6 ? 0.5f : 0.42f);
                    break;
                case "percussion":
                    for (int bar = 0; bar < TensionBars; bar++)
                    {
                        float t0 = bar * 4f * b;
                        foreach (float at in bar % 4 == 3 ? new[] { 0f, 1.5f, 2.5f, 3f, 3.25f, 3.5f, 3.75f } : new[] { 0f, 1.5f, 2.5f })
                        {
                            v.Thump(t0 + at * b, 118f, 52f, 0.04f, 0.0015f, 0.16f, at == 0f ? 1f : 0.7f);
                            v.Burst(t0 + at * b, 0.001f, 0.03f, 150f, 1800f, at == 0f ? 0.55f : 0.35f);
                        }
                        for (int s = 0; s < 16; s++)
                            if (s % 4 != 0) v.Burst(t0 + s * 0.25f * b, 0.0008f, 0.012f, 2500f, 8500f, s % 2 == 0 ? 0.13f : 0.07f);
                        if (bar % 2 == 1) v.Strike(t0 + 3f * b, 0.22f, 0.02f, (311f, 1f, 1.1f), (737f, 0.8f, 0.9f), (1487f, 0.5f, 0.6f));
                    }
                    v.Tail(1.5f, 0.2f, 2600f);
                    break;
                default:
                    // Bows that tremble on notes a half step apart and climb towards the end.
                    int[][] chords = { new[] { 62, 69, 74 }, new[] { 62, 70, 74 }, new[] { 62, 69, 75 }, new[] { 61, 70, 76 } };
                    for (int c = 0; c < 4; c++)
                        foreach (int note in chords[c])
                        {
                            double p = 0.0, q = 0.0;
                            float hz = Hz(note), length = 8f * b + 0.4f;
                            var f = new Svf(1700f, 0.8, v.Rate);
                            m.Tone(c * 8f * b, length, t =>
                            {
                                float bow = 0.55f + 0.45f * (float)Math.Abs(Math.Sin(2.0 * Math.PI * 5.6 * t)), grow = 0.5f + 0.5f * t / length;
                                return f.Low(v.Saw(ref p, hz * 1.002f) + v.Saw(ref q, hz * 0.997f)) * bow * grow * SynthVoice.Hold(t, length, 0.5f, 0.5f) * 0.2f;
                            });
                        }
                    v.Tail(2.2f, 0.3f, 3200f);
                    break;
            }
        }

        // ------------------------------------------------------------------ quiet pieces

        public const float CalmSeconds = 58f;

        /// <summary>A quiet piece for a safe hour: a piano far away over a soft chord, in major by day and minor at night.</summary>
        public static void Calm(SynthVoice v, bool night)
        {
            var m = new Musician(v, night ? 56f : 64f);
            float b = m._beat;
            int key = night ? 57 : 60;
            int[] scale = night ? Minor : Major;
            int[] chords = night ? new[] { 0, 5, 2, 6, 0, 3, 5, 4 } : new[] { 0, 3, 5, 4, 0, 5, 3, 0 };
            int bars = (int)((CalmSeconds - 6f) / (4f * b));
            for (int bar = 0; bar < bars; bar++)
            {
                float t0 = bar * 4f * b;
                int chord = chords[bar % chords.Length];
                if (bar % 2 == 0 || bar > 3) m.Pad(t0, key - 12, scale, chord, 4.3f * b, 0.09f);
                v.Fm(t0 + v.Range(0f, 0.03f), Hz(Degree(key - 12, scale, chord)), 1f, 0.8f, 0.4f, 0.008f, 1.3f, 0.28f);
                int notes = 1 + v.Pick(3);
                float at = v.Chance(0.4f) ? 1f : 0.5f;
                int degree = NearestChordTone(chord, chord + v.Pick(5) + 2);
                for (int i = 0; i < notes && at < 3.9f; i++)
                {
                    v.Fm(t0 + at * b + v.Range(-0.01f, 0.02f), Hz(Degree(key + (night ? 0 : 12), scale, degree)), 2f, 0.55f, 0.2f, 0.006f, 0.9f, v.Range(0.2f, 0.3f));
                    degree += v.Chance(0.5f) ? 1 : -1;
                    at += v.Chance(0.5f) ? 1f : 1.5f;
                }
            }
            v.Tail(3.2f, 0.45f, 2600f);
            v.Through((t, x) => x * SynthVoice.Hold(t, CalmSeconds, 0.5f, 5f));
        }
    }
}
