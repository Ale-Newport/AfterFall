using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>What a sound belongs to: each has its own volume in the settings and gives way to louder things in its own way.</summary>
    public enum SoundBus
    {
        /// <summary>Blows, shots, doors, tools, steps.</summary>
        Effects,

        /// <summary>The infected and people.</summary>
        Voices,

        /// <summary>Engines, tyres, horns.</summary>
        Vehicles,

        /// <summary>Wind, rain, birds, the city.</summary>
        Ambience,

        /// <summary>The music that follows the danger.</summary>
        Music,

        /// <summary>What a radio plays.</summary>
        Radio,

        /// <summary>Clicks and signals of the interface.</summary>
        Interface
    }

    /// <summary>
    /// What the real thing measures like: bounds for where the energy of a sound lies, how fast it starts and how long it
    /// takes to fall by 20 dB. A sound outside them is reported by the audio preview and fails the tests.
    /// </summary>
    public struct SoundShape
    {
        public float CentroidLow, CentroidHigh, AttackMost, FallLeast, FallMost;

        public SoundShape(float centroidLow, float centroidHigh, float attackMost = 0f, float fallLeast = 0f, float fallMost = 0f)
        {
            CentroidLow = centroidLow;
            CentroidHigh = centroidHigh;
            AttackMost = attackMost;
            FallLeast = fallLeast;
            FallMost = fallMost;
        }

        /// <summary>What is wrong with a measured sound ("" if nothing is).</summary>
        public string Fault(SoundMeasure m)
        {
            if (CentroidHigh > 0f && (m.Centroid < CentroidLow || m.Centroid > CentroidHigh)) return $"centroid {m.Centroid:0} Hz, expected {CentroidLow:0}-{CentroidHigh:0}";
            if (AttackMost > 0f && m.Attack > AttackMost) return $"starts in {m.Attack * 1000f:0} ms, expected at most {AttackMost * 1000f:0}";
            if (FallMost > 0f && (m.Fall < FallLeast || m.Fall > FallMost)) return $"falls 20 dB in {m.Fall * 1000f:0} ms, expected {FallLeast * 1000f:0}-{FallMost * 1000f:0}";
            return "";
        }
    }

    /// <summary>
    /// How one named sound is made and how it behaves in the mix. Its length is known before it is computed, so a clip can be
    /// handed out at once and filled in when a worker has finished it.
    /// </summary>
    public sealed class SoundRecipe
    {
        private readonly Func<SoundRecipe, string, SoundBuffer> _render;

        internal SoundRecipe(string name, SoundBus bus, float seconds, float loudness, Func<SoundRecipe, string, SoundBuffer> render)
        {
            Name = name;
            Bus = bus;
            Seconds = seconds;
            Loudness = loudness;
            _render = render;
        }

        public string Name { get; }
        public SoundBus Bus { get; }
        public float Seconds { get; }

        /// <summary>The loudness it is brought to (LUFS over its loudest 0.4 s), so a call site's volume means the same for every sound.</summary>
        public float Loudness { get; }

        public int Rate { get; internal set; } = 44100;
        public int Channels { get; internal set; } = 1;
        public bool Loop { get; internal set; }

        /// <summary>How many versions there are ("name0", "name1", …); 1 = only "name".</summary>
        public int Takes { get; internal set; } = 1;

        /// <summary>What it is worth when all voices are busy (0..100).</summary>
        public int Priority { get; internal set; } = 40;

        /// <summary>Metres within which it is heard.</summary>
        public float Reach { get; internal set; } = 40f;

        /// <summary>Computed when it is first wanted and given up when it is not heard for a while (long beds and music).</summary>
        public bool OnDemand { get; internal set; }

        public SoundShape Shape { get; internal set; }

        public int Frames => Math.Max(1, (int)Math.Round(Seconds * Rate));

        /// <summary>Computes a version of the sound. Safe on any thread; the same name always gives the same samples.</summary>
        public SoundBuffer Render(string name)
        {
            SoundBuffer raw = _render(this, name);
            if (raw.Frames != Frames || raw.Channels != Channels || raw.Rate != Rate)
                throw new InvalidOperationException($"{name} came out as {raw.Frames} frames of {raw.Channels} channels at {raw.Rate} Hz instead of {Frames}, {Channels}, {Rate}.");
            SoundFinish.Finish(raw, Loudness, Loop);
            return raw;
        }
    }

    /// <summary>The last step of every sound: no offset, the loudness asked for, no clipping, silent ends.</summary>
    public static class SoundFinish
    {
        /// <summary>The highest sample a sound may have.</summary>
        public const float Ceiling = 0.95f;

        public static void Finish(SoundBuffer sound, float loudness, bool loop)
        {
            float[] x = sound.Samples;
            int ch = sound.Channels, n = sound.Frames;
            for (int c = 0; c < ch; c++)
            {
                double mean = 0.0;
                for (int i = 0; i < n; i++) mean += x[i * ch + c];
                mean /= n;
                // A one-shot fades to nothing, so an offset is taken out where it sounds and not as a step at the ends.
                if (loop)
                    for (int i = 0; i < n; i++) x[i * ch + c] -= (float)mean;
                else
                {
                    var hp = new Svf(18.0, 0.7, sound.Rate);
                    for (int i = 0; i < n; i++) x[i * ch + c] = hp.High(x[i * ch + c]);
                }
            }
            float now = SoundMeasure.Lufs(sound);
            float gain = now <= -100f ? 1f : (float)Math.Pow(10.0, (loudness - now) / 20.0);
            for (int i = 0; i < x.Length; i++) x[i] = Limit(x[i] * gain);
            if (loop) return;
            int fall = Math.Min(n / 4, (int)(0.012f * sound.Rate)), rise = Math.Min(n / 8, (int)(0.0005f * sound.Rate));
            for (int i = 0; i < n; i++)
            {
                float k = i < rise ? i / (float)rise : i >= n - fall ? (n - 1 - i) / (float)fall : 1f;
                if (k >= 1f) continue;
                for (int c = 0; c < ch; c++) x[i * ch + c] *= k;
            }
        }

        /// <summary>Straight through up to three quarters of the ceiling, then bent so it never passes it.</summary>
        public static float Limit(float x)
        {
            const float knee = 0.7f;
            float a = Math.Abs(x);
            if (a <= knee) return x;
            float y = knee + (Ceiling - knee) * (float)Math.Tanh((a - knee) / (Ceiling - knee));
            return x < 0f ? -y : y;
        }
    }
}
