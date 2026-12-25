using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Afterfall.Domain.Audio;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The sounds are computed, so what can be measured about them is checked: faults, loudness, and what each resembles.</summary>
    public sealed class AudioSynthTests
    {
        // Every name another part of the game asks for.
        private static readonly string[] Asked =
        {
            "step0", "step1", "step2", "impact_wood", "impact_stone", "impact_metal", "impact_soft", "swing", "hit_flesh", "player_hurt", "groan0", "groan1", "groan2", "zombie_attack", "zombie_death", "build",
            "complete", "pickup", "level_up", "door", "pump", "click", "gunshot", "reload", "match_strike", "loop_alarm", "alert", "warning", "loop_generator", "loop_workshop", "loop_fire", "loop_rain",
            "thunder", "thunder_crack", "loop_engine", "engine_start", "scream", "radio_static", "radio_voice", "crowd_panic", "horn", "loop_wind", "loop_night", "swing_light", "swing_heavy", "swing_blade",
            "hit_blunt0", "hit_blunt1", "hit_blade0", "hit_blade1", "hit_stab0", "hit_stab1", "hit_kill0", "hit_kill1", "hit_metal", "hit_wood", "hit_stone", "body_fall", "shove0", "shove1",
            "gunshot_pistol0", "gunshot_pistol1", "gunshot_magnum0", "gunshot_magnum1", "gunshot_shotgun0", "gunshot_shotgun1", "gunshot_rifle0", "gunshot_rifle1", "explosion", "explosion_far", "heartbeat",
            "casing", "window", "curtain", "glass_break", "glass_clear", "glass_tap", "screamer_breath", "screamer_scream", "body_hiss", "body_burst", "cough", "mains_off", "mains_on", "tap", "church_bell",
            "far_shots", "transformer", "loop_rotor", "loop_siren", "loop_blaze"
        };

        [Test]
        public void EveryNameTheGameAsksForHasASound()
        {
            foreach (string name in Asked) Assert.IsNotNull(SoundCatalogue.Find(name), name);
            Assert.IsNull(SoundCatalogue.Find("no_such_sound"));
            Assert.IsNull(SoundCatalogue.Find(""));
        }

        [Test]
        public void EverySoundIsCleanAndMeasuresLikeWhatItStandsFor()
        {
            var faults = new List<string>();
            // The first version of each; the others differ by chance only, and the audio preview measures all of them.
            SoundRecipe[] all = SoundCatalogue.All.ToArray();
            Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = 4 }, r =>
            {
                string name = SoundCatalogue.Names(r).First();
                SoundBuffer s = r.Render(name);
                SoundMeasure m = SoundMeasure.Of(s);
                string fault = m.Broken ? "not a number" : r.Shape.Fault(m);
                if (m.Peak > 0.96f || m.Peak < 0.02f) fault += $" peak {m.Peak:0.00}";
                if (Math.Abs(m.Offset) > 0.004f) fault += $" offset {m.Offset:0.0000}";
                if (Math.Abs(m.Loudness - r.Loudness) > 2.5f) fault += $" loudness {m.Loudness:0.0}, wanted {r.Loudness:0.0}";
                if (r.Loop && m.Seam > 1.5f) fault += $" seam {m.Seam:0.00}";
                if (!r.Loop && (Math.Abs(s.Samples[0]) > 0.02f || Math.Abs(s.Samples[s.Samples.Length - 1]) > 0.01f)) fault += " starts or ends with a click";
                if (fault.Length > 0)
                    lock (faults) faults.Add(name + ": " + fault);
            });
            Assert.IsEmpty(faults, string.Join("\n", faults));
        }

        [Test]
        public void ANameAlwaysGivesTheSameSamples()
        {
            foreach (string name in new[] { "groan3", "gunshot_rifle1", "step_gravel2", SoundCatalogue.SpeechClip("Keep the doors shut.", 0) })
                CollectionAssert.AreEqual(SoundCatalogue.Find(name).Render(name).Samples, SoundCatalogue.Find(name).Render(name).Samples, name);
            CollectionAssert.AreNotEqual(SoundCatalogue.Find("groan0").Render("groan0").Samples, SoundCatalogue.Find("groan1").Render("groan1").Samples);
        }

        [Test]
        public void ALengthIsKnownBeforeTheSoundIsMade()
        {
            foreach (string name in new[] { "groan0", "loop_engine_four_900_load", "bed_room", "calm_day" })
            {
                SoundRecipe r = SoundCatalogue.Find(name);
                SoundBuffer s = r.Render(name);
                Assert.AreEqual(r.Frames, s.Frames, name);
                Assert.AreEqual(r.Channels, s.Channels, name);
            }
        }

        [Test]
        public void TheMeasuresTellToneFromNoiseAndLoudFromSoft()
        {
            const int rate = 44100;
            var tone = new float[rate];
            var noise = new SynthVoice(rate, 1f, "white");
            for (int i = 0; i < rate; i++)
            {
                tone[i] = 0.5f * (float)Math.Sin(2.0 * Math.PI * 1000.0 * i / rate);
                noise.Samples[i] = noise.Noise() * 0.5f;
            }
            SoundMeasure a = SoundMeasure.Of(new SoundBuffer(tone, rate)), b = SoundMeasure.Of(new SoundBuffer(noise.Samples, rate));
            Assert.AreEqual(1000f, a.Centroid, 25f);
            Assert.Less(a.Flatness, 0.01f);
            Assert.Greater(b.Flatness, 0.4f);
            // The standard's own reference: a 997 Hz tone of full scale on one channel is -3 LUFS; at half the amplitude 6 dB less, on two speakers 3 dB more.
            Assert.AreEqual(-6.0f, a.Loudness, 0.3f);
        }

        [Test]
        public void AVoiceHasItsPitchAndItsMouth()
        {
            var v = new SynthVoice(22050, 1.5f, "vowel");
            v.Speak(0f, new Throat { Seconds = 1.5f, Pitch = t => 120f, Mouth = t => Vowel.Ah, Breath = 0.05f, Jitter = 0f, Shimmer = 0f }, 0.5f);
            double[] p = SoundMeasure.PowerSpectrum(v.Samples);
            double hz = 22050 * 0.5 / p.Length;
            // The harmonic nearest the first resonance (730 Hz) is stronger than its neighbours far from it.
            double At(double f)
            {
                double best = 0.0;
                for (int i = (int)(f / hz) - 2; i <= (int)(f / hz) + 2; i++) best = Math.Max(best, p[i]);
                return best;
            }
            Assert.Greater(At(720), 4.0 * At(1800));
            Assert.Greater(At(720), 20.0 * At(780));
        }

        [Test]
        public void AnEngineFiresAsOftenAsItsSpeedSays()
        {
            // Four cylinders at 3500 rpm: 116.7 firings a second.
            string name = SoundCatalogue.EngineLoop("four", 2, true);
            SoundBuffer s = SoundCatalogue.Find(name).Render(name);
            double[] p = SoundMeasure.PowerSpectrum(s.Samples, 8192);
            double hz = s.Rate * 0.5 / p.Length;
            int top = 0;
            for (int i = (int)(50 / hz); i < 400 / hz; i++)
                if (p[i] > p[top] || top == 0) top = i;
            double strongest = top * hz, ratio = strongest / (3500.0 / 60.0 * 2.0);
            Assert.AreEqual(Math.Round(ratio * 2.0) / 2.0, ratio, 0.06, $"strongest at {strongest:0} Hz");
        }

        [Test]
        public void MusicKeepsToItsScale()
        {
            // The key of the quiet night piece is A minor: nearly all of its energy lies on those seven notes.
            SoundBuffer s = SoundCatalogue.Find("calm_night").Render("calm_night");
            double[] p = SoundMeasure.PowerSpectrum(s.Samples, 16384);
            double hz = s.Rate * 0.5 / p.Length, inside = 0.0, all = 0.0;
            var scale = new HashSet<int> { 9, 11, 0, 2, 4, 5, 7 };
            for (int i = (int)(100 / hz); i < 1500 / hz; i++)
            {
                int note = (int)Math.Round(69 + 12 * Math.Log(i * hz / 440.0, 2.0));
                all += p[i];
                if (scale.Contains(((note % 12) + 12) % 12)) inside += p[i];
            }
            Assert.Greater(inside / all, 0.9, "share on the scale");
        }
    }
}
