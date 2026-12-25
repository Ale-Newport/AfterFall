using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    // Throats: the infected, the living, and the survivor.
    public static partial class SoundCatalogue
    {
        /// <summary>A pitch that moves through three values, with an unsteady hand.</summary>
        private static Func<float, float> Line(float seconds, float from, float middle, float to, float at = 0.35f, float shake = 0f, float shakeHz = 5f) => t =>
        {
            float k = t / seconds;
            float hz = k < at ? SynthVoice.Mix(from, middle, SynthVoice.Smooth(k / at)) : SynthVoice.Mix(middle, to, SynthVoice.Smooth((k - at) / (1f - at)));
            return hz * (1f + shake * (float)(Math.Sin(2.0 * Math.PI * shakeHz * t) + 0.6 * Math.Sin(2.0 * Math.PI * shakeHz * 0.37 * t + 1.0)));
        };

        private static Func<float, Vowel> Mouth(float seconds, Vowel a, Vowel b, Vowel c, float at = 0.4f) => t =>
        {
            float k = t / seconds;
            return k < at ? Vowel.Between(a, b, SynthVoice.Smooth(k / at)) : Vowel.Between(b, c, SynthVoice.Smooth((k - at) / (1f - at)));
        };

        private static Throat Shout(float seconds, float from, float to, Vowel a, Vowel b) => new Throat
        {
            Seconds = seconds, Pitch = Line(seconds, from, Math.Max(from, to), to, 0.3f, 0.01f), Level = t => SynthVoice.Hold(t, seconds, 0.03f, 0.12f),
            Mouth = Mouth(seconds, a, a, b), Breath = 0.12f, Effort = 0.9f, Jitter = 0.012f, Shimmer = 0.05f, Drive = 1.5f
        };

        private static void AddInfected(List<SoundRecipe> all)
        {
            // Idle: a low complaint through a slack mouth. The folds creak and the throat rattles.
            One(all, "groan", SoundBus.Voices, 2.4f, -19f, (v, k) =>
            {
                float[] length = { 2.1f, 1.6f, 2.35f, 1.4f, 1.9f }, hz = { 96f, 112f, 84f, 121f, 103f };
                float s = length[k], f = hz[k];
                Vowel[] open = { Vowel.Uh, Vowel.Oh, Vowel.Ah, Vowel.Er, Vowel.Uh };
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, f * 0.86f, f * (k % 2 == 0 ? 1.12f : 1.28f), f * 0.72f, k == 2 ? 0.6f : 0.35f, 0.018f, 4.3f + 0.4f * k),
                    Level = t => SynthVoice.Hold(t, s, 0.35f * s, 0.5f * s) * (0.85f + 0.15f * (float)Math.Sin(9f * t + k)), Mouth = Mouth(s, Vowel.Oo, open[k], k == 3 ? Vowel.Oh : Vowel.Oo),
                    Size = 0.92f, Breath = 0.34f, Creak = 0.55f, Rattle = 0.5f, RattleHz = 24f + 3f * k, Jitter = 0.03f, Shimmer = 0.12f, Effort = 0.35f, Drive = 1.2f
                }, 1f);
            }, new SoundShape(250f, 2400f, 1.9f), takes: 5, priority: 40, reach: 60f);
            One(all, "infected_breath", SoundBus.Voices, 1.7f, -29f, (v, k) =>
            {
                float s = 1.2f + 0.12f * k;
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, 70f, 80f, 62f), Level = t => SynthVoice.Hold(t, s, 0.4f * s, 0.45f * s), Mouth = Mouth(s, Vowel.Er, Vowel.Uh, Vowel.Oh),
                    Size = 0.95f, Breath = 0.82f, Creak = 0.5f, Rattle = 0.7f, RattleHz = 19f + 4f * k, Jitter = 0.04f, Shimmer = 0.2f, Effort = 0.3f
                }, 1f);
            }, new SoundShape(500f, 4500f), takes: 4, priority: 25, reach: 18f);
            // It has noticed something: a rising snarl.
            One(all, "infected_snarl", SoundBus.Voices, 1.1f, -15f, (v, k) =>
            {
                float s = 0.8f + 0.07f * k, f = 118f + 14f * k;
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, f, f * 1.75f, f * 1.2f, 0.45f, 0.03f, 9f), Level = t => SynthVoice.Hold(t, s, 0.07f, 0.3f), Mouth = Mouth(s, Vowel.Uh, Vowel.Ae, Vowel.Ah),
                    Size = 0.95f, Breath = 0.28f, Creak = 0.6f, Rattle = 0.72f, RattleHz = 41f + 5f * k, Jitter = 0.05f, Shimmer = 0.18f, Effort = 0.8f, Drive = 1.9f
                }, 1f);
            }, new SoundShape(400f, 3600f, 0.7f), takes: 4, priority: 60, reach: 60f);
            // A runner after its prey: torn, high, on the edge of the voice.
            One(all, "infected_scream", SoundBus.Voices, 1.6f, -13f, (v, k) =>
            {
                float s = 1.15f + 0.1f * k, f = 330f + 38f * k;
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, f * 0.8f, f * 1.5f, f, 0.3f, 0.025f, 8f), Level = t => SynthVoice.Hold(t, s, 0.05f, 0.35f), Mouth = Mouth(s, Vowel.Uh, Vowel.Ae, Vowel.Ah, 0.25f),
                    Size = 1.02f, Breath = 0.3f, Creak = 0.5f, Rattle = 0.45f, RattleHz = 62f, Jitter = 0.05f, Shimmer = 0.2f, Effort = 1f, Drive = 2.6f
                }, 1f);
            }, new SoundShape(900f, 4600f, 0.9f), takes: 4, priority: 65, reach: 80f);
            One(all, "infected_growl", SoundBus.Voices, 1.7f, -16f, (v, k) =>
            {
                float s = 1.25f + 0.1f * k, f = 92f + 9f * k;
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, f, f * 1.4f, f * 0.9f, 0.5f, 0.02f, 6f), Level = t => SynthVoice.Hold(t, s, 0.15f, 0.45f), Mouth = Mouth(s, Vowel.Oh, Vowel.Ah, Vowel.Uh),
                    Size = 0.9f, Breath = 0.24f, Creak = 0.65f, Rattle = 0.8f, RattleHz = 31f + 3f * k, Jitter = 0.045f, Shimmer = 0.16f, Effort = 0.65f, Drive = 2f
                }, 1f);
            }, new SoundShape(250f, 2800f, 1.1f), takes: 4, priority: 55, reach: 60f);
            One(all, "zombie_attack", SoundBus.Voices, 0.75f, -13f, (v, k) =>
            {
                float s = 0.55f + 0.04f * k, f = 165f + 22f * k;
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, f, f * 1.7f, f * 1.05f, 0.35f, 0.03f, 11f), Level = t => SynthVoice.Hold(t, s, 0.03f, 0.22f), Mouth = Mouth(s, Vowel.Uh, Vowel.Ae, Vowel.Ah),
                    Breath = 0.26f, Creak = 0.55f, Rattle = 0.7f, RattleHz = 52f, Jitter = 0.05f, Shimmer = 0.2f, Effort = 0.95f, Drive = 2.4f
                }, 1f);
            }, new SoundShape(500f, 4000f, 0.45f), takes: 4, priority: 70, reach: 60f);
            One(all, "infected_hurt", SoundBus.Voices, 0.55f, -17f, (v, k) =>
            {
                float s = 0.36f + 0.04f * k, f = 150f + 20f * k;
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, f * 1.4f, f * 1.2f, f * 0.7f), Level = t => SynthVoice.Hold(t, s, 0.015f, 0.2f), Mouth = Mouth(s, Vowel.Ae, Vowel.Uh, Vowel.Oh),
                    Size = 0.95f, Breath = 0.35f, Creak = 0.6f, Rattle = 0.55f, RattleHz = 38f, Jitter = 0.05f, Shimmer = 0.2f, Effort = 0.7f, Drive = 1.7f
                }, 1f);
            }, new SoundShape(400f, 3800f, 0.3f), takes: 4, priority: 55, reach: 45f);
            One(all, "zombie_death", SoundBus.Voices, 2f, -17f, (v, k) =>
            {
                float s = 1.45f + 0.15f * k, f = 122f - 10f * k;
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, f * 1.5f, f, f * 0.45f, 0.2f, 0.02f, 5f), Level = t => SynthVoice.Hold(t, s, 0.03f, 0.9f), Mouth = Mouth(s, Vowel.Ah, Vowel.Uh, Vowel.Oo),
                    Size = 0.92f, Breath = 0.4f, Creak = 0.75f, Rattle = 0.75f, RattleHz = 23f, Jitter = 0.05f, Shimmer = 0.2f, Effort = 0.4f, Drive = 1.4f
                }, 1f);
                // The last air.
                v.Speak(s * 0.75f, new Throat
                {
                    Seconds = 0.5f, Pitch = t => 60f, Level = t => SynthVoice.Hold(t, 0.5f, 0.1f, 0.35f), Mouth = t => Vowel.Er, Breath = 0.95f, Rattle = 0.6f, RattleHz = 17f
                }, 0.4f);
            }, new SoundShape(250f, 3000f, 0.9f), takes: 4, priority: 60, reach: 55f);
            // Fists and shoulders on a door or a wall.
            One(all, "door_bang", SoundBus.Effects, 0.7f, -15f, (v, k) =>
            {
                float at = 0f;
                for (int i = 0; i < 2 + k % 2; i++)
                {
                    float amp = v.Range(0.7f, 1.1f);
                    v.Thump(at, 140f, 66f, 0.03f, 0.001f, 0.06f, amp);
                    v.Burst(at, 0.001f, 0.012f, 200f, 2400f, amp * 0.9f);
                    v.Strike(at, 0.6f * amp, 0.05f, (118f, 1f, 0.2f), (233f, 0.8f, 0.14f), (412f, 0.5f, 0.1f), (905f, 0.25f, 0.06f));
                    at += v.Range(0.14f, 0.24f);
                }
            }, new SoundShape(120f, 2200f, 0.5f), takes: 4, priority: 75, reach: 70f);
            // Many of them somewhere: no single voice stands out.
            One(all, "loop_horde", SoundBus.Voices, 9f, -24f, (v, k) =>
            {
                Vowel[] mouths = { Vowel.Uh, Vowel.Oh, Vowel.Ah, Vowel.Er, Vowel.Oo };
                for (int i = 0; i < 30; i++)
                {
                    float s = v.Range(1.3f, 3f), f = v.Range(72f, 165f), rattle = v.Range(18f, 40f);
                    Vowel a = mouths[v.Pick(5)], b = mouths[v.Pick(5)];
                    v.Speak(i * 0.3f, new Throat
                    {
                        Seconds = s, Pitch = Line(s, f * 0.9f, f * 1.2f, f * 0.75f, 0.4f, 0.02f), Level = t => SynthVoice.Hold(t, s, s * 0.35f, s * 0.45f), Mouth = Mouth(s, Vowel.Oo, a, b),
                        Size = 0.93f, Breath = 0.4f, Creak = 0.5f, Rattle = 0.55f, RattleHz = rattle, Jitter = 0.04f, Shimmer = 0.15f, Effort = 0.35f
                    }, v.Range(0.3f, 1f));
                }
                v.Pass(70f, 1800f);
            }, new SoundShape(200f, 2200f), priority: 60, reach: 110f, loop: true, rate: 22050);
        }

        private static void AddPeople(List<SoundRecipe> all)
        {
            // Someone in terror: the pitch leaps up, holds with a tremor and breaks as the breath runs out.
            One(all, "scream", SoundBus.Voices, 1.9f, -13f, (v, k) =>
            {
                float s = 1.3f + 0.18f * k, f = k == 2 ? 390f : 620f + 90f * k;
                v.Speak(0f, new Throat
                {
                    Seconds = s, Pitch = Line(s, f * 0.75f, f * 1.45f, f * 0.95f, 0.18f, 0.022f, 7.5f), Level = t => SynthVoice.Hold(t, s, 0.04f, 0.45f), Mouth = Mouth(s, Vowel.Eh, Vowel.Ae, Vowel.Ah, 0.2f),
                    Size = k == 2 ? 1f : 1.16f, Breath = 0.16f, Creak = 0.12f, Jitter = 0.02f, Shimmer = 0.08f, Effort = 1f, Drive = 1.8f
                }, 1f);
                v.Echoes((0.13f, 0.12f, 1800f), (0.31f, 0.07f, 1100f));
            }, new SoundShape(900f, 5000f, 1.5f), takes: 3, priority: 70, reach: 160f);
            One(all, "crowd_panic", SoundBus.Voices, 3.6f, -18f, (v, k) =>
            {
                Vowel[] mouths = { Vowel.Ah, Vowel.Eh, Vowel.Ae, Vowel.Oh, Vowel.Ee };
                for (int i = 0; i < 16; i++)
                {
                    float s = v.Range(0.35f, 1.1f), f = v.Chance(0.5f) ? v.Range(170f, 300f) : v.Range(330f, 620f);
                    v.Speak(v.Range(0f, 2.6f), new Throat
                    {
                        Seconds = s, Pitch = Line(s, f, f * 1.35f, f * 0.9f, 0.3f, 0.02f, 7f), Level = t => SynthVoice.Hold(t, s, 0.04f, 0.2f), Mouth = Mouth(s, mouths[v.Pick(5)], mouths[v.Pick(5)], Vowel.Uh),
                        Size = f > 320f ? 1.15f : 1f, Breath = 0.15f, Jitter = 0.02f, Shimmer = 0.07f, Effort = 0.9f, Drive = 1.4f
                    }, v.Range(0.25f, 0.9f));
                }
                // Feet running on paving.
                for (int i = 0; i < 60; i++) v.Burst(v.Range(0f, 3.3f), 0.001f, 0.012f, 200f, 2600f, v.Range(0.1f, 0.35f));
                v.Pass(150f, 3800f);
                v.Echoes((0.09f, 0.18f, 1500f), (0.22f, 0.1f, 900f));
                v.Through((t, x) => x * SynthVoice.Hold(t, 3.6f, 0.15f, 0.8f));
            }, new SoundShape(500f, 3400f), takes: 2, priority: 60, reach: 160f);
            One(all, "player_hurt", SoundBus.Voices, 0.55f, -19f, (v, k) =>
            {
                float s = 0.3f + 0.06f * k, f = 172f + 14f * k;
                v.Speak(0f, Grunt(s, f, 1f, k), 1f);
            }, new SoundShape(400f, 3400f, 0.25f), takes: 3, priority: 85);
            One(all, "player_hurt_f", SoundBus.Voices, 0.55f, -19f, (v, k) =>
            {
                float s = 0.3f + 0.06f * k, f = 282f + 20f * k;
                v.Speak(0f, Grunt(s, f, 1.16f, k), 1f);
            }, new SoundShape(500f, 3800f, 0.25f), takes: 3, priority: 85);
            // Out of breath: in through the nose and mouth, out again.
            One(all, "breath", SoundBus.Voices, 1.25f, -31f, (v, k) =>
            {
                var a = new Svf(1900f, 1.1, v.Rate);
                var b = new Svf(950f, 1.0, v.Rate);
                v.Layer(t => a.Band(v.Noise()) * SynthVoice.Hold(t, 0.48f, 0.2f, 0.16f) * 0.85f + b.Band(v.Noise()) * SynthVoice.Hold(t - 0.55f, 0.62f, 0.09f, 0.4f) * 1.2f);
            }, new SoundShape(900f, 4500f), takes: 3, priority: 30, reach: 10f);
            One(all, "cough", SoundBus.Voices, 0.8f, -20f, (v, k) =>
            {
                for (int i = 0; i < 2; i++)
                    v.Speak(i * 0.3f, new Throat
                    {
                        Seconds = 0.2f, Pitch = Line(0.2f, 190f, 160f, 120f), Level = t => SynthVoice.Decay(t, 0.006f, 0.05f), Mouth = t => Vowel.Uh, Breath = 0.62f, Jitter = 0.06f, Shimmer = 0.2f, Effort = 0.7f, Drive = 1.6f
                    }, 1f - 0.2f * i);
            }, new SoundShape(600f, 4200f), takes: 2, priority: 45, reach: 30f);
        }

        private static Throat Grunt(float s, float f, float size, int k) => new Throat
        {
            Seconds = s, Pitch = Line(s, f, f * 1.18f, f * 0.72f, 0.2f), Level = t => SynthVoice.Hold(t, s, 0.012f, s * 0.6f), Mouth = Mouth(s, Vowel.Uh, k == 1 ? Vowel.Ah : Vowel.Uh, Vowel.Oh), Size = size,
            Breath = 0.28f, Creak = 0.2f, Jitter = 0.025f, Shimmer = 0.1f, Effort = 0.75f, Drive = 1.4f
        };
    }
}
