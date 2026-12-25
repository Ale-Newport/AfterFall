using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>The mouth's resonances for one vowel (Hz).</summary>
    public struct Vowel
    {
        public Vowel(float f1, float f2, float f3)
        {
            F1 = f1;
            F2 = f2;
            F3 = f3;
        }

        public float F1, F2, F3;

        // Averages of adult speakers (Peterson and Barney).
        public static readonly Vowel Ah = new Vowel(730f, 1090f, 2440f), Uh = new Vowel(640f, 1190f, 2390f), Oh = new Vowel(570f, 840f, 2410f),
            Oo = new Vowel(300f, 870f, 2240f), Er = new Vowel(490f, 1350f, 1690f), Eh = new Vowel(530f, 1840f, 2480f), Ee = new Vowel(270f, 2290f, 3010f), Ae = new Vowel(660f, 1720f, 2410f);

        public static Vowel Between(Vowel a, Vowel b, float k) => new Vowel(SynthVoice.Mix(a.F1, b.F1, k), SynthVoice.Mix(a.F2, b.F2, k), SynthVoice.Mix(a.F3, b.F3, k));
    }

    /// <summary>One sound of a throat: how the pitch, the loudness and the mouth move, and how healthy the voice is.</summary>
    public sealed class Throat
    {
        public float Seconds = 1f;

        /// <summary>Pitch and loudness over time (seconds from the start).</summary>
        public Func<float, float> Pitch = t => 110f, Level = t => 1f;

        /// <summary>The mouth over time.</summary>
        public Func<float, Vowel> Mouth = t => Vowel.Uh;

        /// <summary>Scales the resonances: under 1 a long, slack throat, over 1 a small one.</summary>
        public float Size = 1f;

        /// <summary>Air heard beside the voice, 0..1; at 1 there is no voice left.</summary>
        public float Breath = 0.15f;

        /// <summary>Every other pulse of the vocal folds is weaker by this much: a cracked, creaking voice.</summary>
        public float Creak;

        /// <summary>Depth and speed of a rattle in the throat.</summary>
        public float Rattle, RattleHz = 30f;

        /// <summary>How irregular the pulses are in time and in strength.</summary>
        public float Jitter = 0.01f, Shimmer = 0.04f;

        /// <summary>How hard the folds close: bright and pressed at 1, soft at 0.</summary>
        public float Effort = 0.5f;

        /// <summary>Strain: the voice overdrives.</summary>
        public float Drive = 1f;
    }

    public sealed partial class SynthVoice
    {
        /// <summary>
        /// A voice: pulses of the vocal folds (every one a little different) and breath through the resonances of the throat. The
        /// pitch is integrated sample by sample, so it moves as asked however long the sound is.
        /// </summary>
        public void Speak(float at, Throat v, float amp)
        {
            int start = (int)(at * Rate), count = (int)(v.Seconds * Rate);
            if (!Loop) count = Math.Min(count, Samples.Length - start);
            if (count <= 0) return;
            var f1 = new Svf();
            var f2 = new Svf();
            var f3 = new Svf();
            var f4 = new Svf();
            var tilt = new Svf(Mix(900f, 6500f, v.Effort), 0.6, Rate);
            var air = new Svf(500f, 0.6, Rate);
            double phase = 0.0, rattle = Range(0f, 1f);
            float jitter = 1f, shimmer = 1f, wander = 0f, lastFlow = 0f;
            bool weak = false;
            float close = Mix(0.72f, 0.5f, v.Effort), peak = close * 0.72f;
            // A strained voice carries in the upper resonances; that is what makes a scream pierce.
            float w2 = Mix(0.5f, 1.1f, v.Effort), w3 = Mix(0.24f, 0.95f, v.Effort), w4 = Mix(0.12f, 0.6f, v.Effort);
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)Rate;
                if ((i & 31) == 0)
                {
                    Vowel m = v.Mouth(t);
                    // Slack tissue swallows the resonances: the bands are wider than in a healthy speaker.
                    f1.Tune(m.F1 * v.Size, m.F1 * v.Size / 95.0, Rate);
                    f2.Tune(m.F2 * v.Size, m.F2 * v.Size / 130.0, Rate);
                    f3.Tune(m.F3 * v.Size, m.F3 * v.Size / 190.0, Rate);
                    f4.Tune(3500f * v.Size, 12.0, Rate);
                }
                float hz = Math.Max(20f, v.Pitch(t) * jitter);
                phase += hz / Rate;
                if (phase >= 1.0)
                {
                    phase -= Math.Floor(phase);
                    jitter = 1f + Range(-v.Jitter, v.Jitter) * 2f;
                    weak = !weak;
                    shimmer = (1f + Range(-v.Shimmer, v.Shimmer) * 2f) * (weak ? 1f - v.Creak : 1f);
                }
                // The flow of air through the folds; the ear hears its changes.
                float p = (float)phase, flow = p < peak ? 0.5f - 0.5f * (float)Math.Cos(Math.PI * p / peak) :
                    p < close ? (float)Math.Cos(Math.PI * 0.5 * (p - peak) / (close - peak)) : 0f;
                float pulse = (flow - lastFlow) * Rate / (hz * 9f) * shimmer;
                lastFlow = flow;
                float hiss = air.High(Noise()) * (0.35f + 0.65f * flow);
                float source = tilt.Low(pulse) * (1f - v.Breath) + hiss * v.Breath * 0.9f;
                float y = f1.Band(source) - w2 * f2.Band(source) + w3 * f3.Band(source) - w4 * f4.Band(source) + source * 0.05f;
                if (v.Rattle > 0f)
                {
                    wander += (Noise() - wander) * 0.002f;
                    rattle += v.RattleHz * (1f + wander * 6f) / Rate;
                    rattle -= Math.Floor(rattle);
                    float open = (float)Math.Pow(0.5 + 0.5 * Math.Cos(Tau * rattle), 1.6);
                    y *= 1f - v.Rattle * (1f - open);
                }
                Put(start + i, Soft(y * v.Drive * 2.2f) / Math.Max(0.6f, Math.Min(1.6f, v.Drive)) * v.Level(t) * amp);
            }
        }
    }
}
