using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    // Music, and what a radio makes between the stations.
    public static partial class SoundCatalogue
    {
        /// <summary>Songs of every style.</summary>
        public const int SongsPerStyle = 3;

        /// <summary>The layers of the tension music, from the quietest danger to the worst.</summary>
        public static readonly string[] TensionStems = { "tension_drone", "tension_pulse", "tension_percussion", "tension_strings" };

        public static string SongClip(MusicStyle style, int song) => "song_" + style.ToString().ToLowerInvariant() + song;

        private static void AddMusic(List<SoundRecipe> all)
        {
            float[] stemLoudness = { -25f, -23f, -21f, -23f };
            SoundShape[] stemShape = { new SoundShape(40f, 900f), new SoundShape(50f, 900f), new SoundShape(150f, 3500f), new SoundShape(300f, 2600f) };
            for (int i = 0; i < TensionStems.Length; i++)
            {
                string stem = TensionStems[i].Substring("tension_".Length);
                One(all, TensionStems[i], SoundBus.Music, Musician.TensionSeconds, stemLoudness[i], (v, k) => Musician.Stem(v, stem), stemShape[i], priority: 100, reach: 0f, loop: true, rate: 22050,
                    onDemand: true);
            }
            One(all, "calm_day", SoundBus.Music, Musician.CalmSeconds, -28f, (v, k) => Musician.Calm(v, false), new SoundShape(150f, 1800f), priority: 100, reach: 0f, rate: 22050, onDemand: true);
            One(all, "calm_night", SoundBus.Music, Musician.CalmSeconds, -28f, (v, k) => Musician.Calm(v, true), new SoundShape(120f, 1500f), priority: 100, reach: 0f, rate: 22050, onDemand: true);
            foreach (MusicStyle style in new[] { MusicStyle.Country, MusicStyle.Rock, MusicStyle.Synth, MusicStyle.Jazz })
                for (int song = 0; song < SongsPerStyle; song++)
                {
                    MusicStyle s = style;
                    int take = song;
                    One(all, SongClip(style, song), SoundBus.Radio, Musician.SecondsOf(style, song), -19f, (v, k) => Musician.Song(v, s, take), new SoundShape(250f, 3500f), priority: 70, reach: 35f, rate: 22050,
                        onDemand: true);
                }
            One(all, "radio_static", SoundBus.Radio, 1.2f, -24f, (v, k) => Static(v, 1f), new SoundShape(900f, 4200f), priority: 70, reach: 20f, rate: 22050);
            One(all, "loop_radio_static", SoundBus.Radio, 6f, -27f, (v, k) => Static(v, 0.8f), new SoundShape(900f, 4200f), priority: 70, reach: 35f, loop: true, rate: 22050);
            // The knob passing over the band: whistles that fall as a station is found.
            One(all, "radio_tune", SoundBus.Radio, 0.8f, -23f, (v, k) =>
            {
                Static(v, 1f);
                double p = 0.0;
                v.Layer(t => v.Sine(ref p, 2600f * (float)Math.Exp(-t * 4.5f) + 180f) * 0.3f * SynthVoice.Hold(t, 0.62f, 0.05f, 0.25f));
                v.Through((t, x) => x * SynthVoice.Hold(t, 0.8f, 0.01f, 0.25f));
            }, new SoundShape(700f, 4200f), takes: 2, priority: 70, reach: 20f, rate: 22050);
            // The two tones that come before a message of the authorities.
            One(all, "radio_attention", SoundBus.Radio, 3f, -19f, (v, k) =>
            {
                double a = 0.0, b = 0.0;
                v.Layer(t => (v.Sine(ref a, 853f) + v.Sine(ref b, 960f)) * 0.5f * SynthVoice.Hold(t, 2.8f, 0.01f, 0.03f));
                v.Through((t, x) => SynthVoice.Soft(x * 1.6f));
            }, new SoundShape(800f, 1600f), priority: 72, reach: 35f, rate: 22050);
            One(all, "radio_voice", SoundBus.Radio, 2.2f, -21f, (v, k) =>
            {
                Speech.Say(v, "Stay inside and keep the doors shut.", 0);
                Speech.ThroughSpeaker(v);
            }, new SoundShape(500f, 2600f), priority: 72, reach: 25f, rate: 22050);
        }

        private static void Static(SynthVoice v, float crackle)
        {
            var f = new Svf(1900f, 0.6, v.Rate);
            float sway = 0f;
            v.Layer(t =>
            {
                sway += (v.Noise() - sway) * 0.002f;
                return f.Band(v.Noise()) * (0.75f + 9f * sway);
            }, 0.3f);
            int pops = (int)(v.Seconds * 16f * crackle);
            for (int i = 0; i < pops; i++) v.Burst(v.Range(0f, v.Seconds * 0.95f), 0.0003f, 0.0015f, 900f, 7000f, v.Range(0.4f, 1.6f));
            v.Pass(320f, 4200f);
        }

        // ------------------------------------------------------------------ speech

        private const string SpeechPrefix = "speech:";

        /// <summary>The clip name of a line said on the radio by one of the speakers.</summary>
        public static string SpeechClip(string text, int speaker) => SpeechPrefix + speaker + ":" + text;

        private static SoundRecipe SpeechRecipe(string name)
        {
            int colon = name.IndexOf(':', SpeechPrefix.Length);
            if (colon < 0 || !int.TryParse(name.Substring(SpeechPrefix.Length, colon - SpeechPrefix.Length), out int speaker)) return null;
            string text = name.Substring(colon + 1);
            if (text.Length == 0) return null;
            return new SoundRecipe(name, SoundBus.Radio, Speech.Seconds(text), -19f, (self, clip) =>
            {
                var v = new SynthVoice(self.Rate, self.Seconds, clip);
                Speech.Say(v, text, speaker);
                Speech.ThroughSpeaker(v);
                return new SoundBuffer(v.Samples, self.Rate);
            })
            { Rate = 22050, Priority = 72, Reach = 35f, OnDemand = true, Shape = new SoundShape(450f, 2800f) };
        }
    }
}
