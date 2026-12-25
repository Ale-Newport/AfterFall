using System;

namespace Afterfall.Domain.Audio
{
    /// <summary>Finished samples of one sound, interleaved when it has two channels.</summary>
    public sealed class SoundBuffer
    {
        public SoundBuffer(float[] samples, int rate, int channels = 1)
        {
            Samples = samples ?? throw new ArgumentNullException(nameof(samples));
            Rate = rate;
            Channels = channels;
        }

        public float[] Samples { get; }
        public int Rate { get; }
        public int Channels { get; }
        public int Frames => Samples.Length / Channels;
        public float Seconds => Frames / (float)Rate;

        /// <summary>One channel mixed down, for measuring.</summary>
        public float[] Mono()
        {
            if (Channels == 1) return Samples;
            var mono = new float[Frames];
            for (int i = 0; i < mono.Length; i++)
            {
                float sum = 0f;
                for (int c = 0; c < Channels; c++) sum += Samples[i * Channels + c];
                mono[i] = sum / Channels;
            }
            return mono;
        }
    }
}
