using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    // Things struck, broken, opened and handled.
    public static partial class SoundCatalogue
    {
        private static void AddImpacts(List<SoundRecipe> all)
        {
            // An axe into a trunk: the bite of the edge, then the short knock of a thick log.
            One(all, "impact_wood", SoundBus.Effects, 0.45f, -18f, (v, k) =>
            {
                v.Burst(0f, 0.0008f, 0.009f, 900f, 7000f, 1.3f);
                v.Strike(0f, 0.9f, 0.05f, (138f, 1f, 0.16f), (262f, 0.8f, 0.13f), (471f, 0.6f, 0.1f), (840f, 0.4f, 0.07f), (1490f, 0.25f, 0.045f));
                v.Grains(0.03f, 0.2f, 60f, 1200f, 5200f, 0.02f, 0.12f);
            }, new SoundShape(300f, 3200f, 0.012f, 0.02f, 0.2f), takes: 3);
            // A pick on rock: a hard, high ring of the steel and chips falling.
            One(all, "impact_stone", SoundBus.Effects, 0.5f, -18f, (v, k) =>
            {
                v.Burst(0f, 0.0004f, 0.007f, 1500f, 12000f, 1.4f);
                v.Strike(0f, 0.55f, 0.06f, (1730f, 0.8f, 0.12f), (2960f, 0.7f, 0.1f), (4380f, 0.5f, 0.08f), (6900f, 0.3f, 0.05f));
                v.Thump(0f, 210f, 120f, 0.02f, 0.001f, 0.022f, 0.5f);
                v.Grains(0.04f, 0.35f, 90f, 1800f, 7500f, 0.014f, 0.16f);
            }, new SoundShape(1800f, 7000f, 0.008f, 0.01f, 0.2f), takes: 3);
            One(all, "impact_metal", SoundBus.Effects, 0.9f, -18f, (v, k) =>
            {
                v.Burst(0f, 0.0004f, 0.005f, 1200f, 11000f, 0.9f);
                v.Strike(0f, 0.6f, 0.05f, (410f, 0.7f, 0.5f), (867f, 0.9f, 0.62f), (1523f, 0.7f, 0.5f), (2391f, 0.5f, 0.36f), (3610f, 0.35f, 0.24f), (5240f, 0.22f, 0.14f));
            }, new SoundShape(900f, 5000f, 0.012f, 0.04f, 0.6f), takes: 3);
            // Earth, cloth, a hand in a bag.
            One(all, "impact_soft", SoundBus.Effects, 0.28f, -24f, (v, k) =>
            {
                v.Thump(0f, 120f, 70f, 0.03f, 0.003f, 0.035f, 0.7f);
                v.Burst(0f, 0.004f, 0.045f, 90f, 900f, 1.1f);
                v.Burst(0.02f, 0.015f, 0.05f, 1200f, 5200f, 0.16f);
            }, new SoundShape(200f, 2600f, 0.05f, 0.03f, 0.25f), takes: 3);
            One(all, "glass_break", SoundBus.Effects, 1.5f, -15f, (v, k) =>
            {
                // The pane gives way, then the pieces land and settle.
                v.Burst(0f, 0.0005f, 0.018f, 2200f, 14000f, 1.2f);
                v.Thump(0f, 240f, 150f, 0.02f, 0.001f, 0.03f, 0.5f);
                v.Grains(0f, 0.35f, 420f, 2400f, 11000f, 0.09f, 0.5f, 0.5f);
                v.Grains(0.28f, 1.1f, 110f, 2800f, 12500f, 0.12f, 0.35f, 0.35f);
            }, new SoundShape(3500f, 10500f, 0.08f, 0.1f, 1.1f), takes: 2, priority: 60, reach: 60f);
            One(all, "wood_break", SoundBus.Effects, 0.9f, -15f, (v, k) =>
            {
                for (int i = 0; i < 5; i++)
                {
                    float at = i == 0 ? 0f : v.Range(0.01f, 0.2f);
                    v.Burst(at, 0.0005f, 0.012f, 700f, 8000f, v.Range(0.6f, 1.2f));
                    v.Strike(at, 0.7f, 0.15f, (240f, 1f, 0.1f), (610f, 0.8f, 0.08f), (1180f, 0.5f, 0.05f));
                }
                v.Thump(0f, 130f, 60f, 0.03f, 0.001f, 0.07f, 0.9f);
                v.Grains(0.1f, 0.7f, 130f, 900f, 4800f, 0.03f, 0.3f);
            }, new SoundShape(500f, 4200f, 0.22f, 0.02f, 0.5f), takes: 2, priority: 60, reach: 50f);
        }

        private static void AddCombat(List<SoundRecipe> all)
        {
            void Swish(string name, float seconds, float from, float to, float q, float loud) =>
                One(all, name, SoundBus.Effects, seconds, loud, (v, k) =>
                {
                    var f = new Svf();
                    var g = new Svf();
                    v.Layer(t =>
                    {
                        // The pitch follows the speed of the tip: up to the middle of the swing and down again.
                        float speed = SynthVoice.Bell(t, seconds * 1.05f), hz = SynthVoice.Mix(from, to, speed);
                        f.Tune(hz, q, v.Rate);
                        g.Tune(hz * 1.9f, q, v.Rate);
                        float n = v.Noise();
                        return (f.Band(n) + 0.35f * g.Band(n)) * speed * speed;
                    });
                }, new SoundShape(from * 0.5f, to * 4f, seconds, 0f, 0f), takes: 2, priority: 45, reach: 25f);
            Swish("swing", 0.28f, 300f, 1100f, 1.5f, -26f);
            Swish("swing_light", 0.22f, 500f, 1900f, 1.6f, -26f);
            Swish("swing_heavy", 0.42f, 160f, 720f, 1.3f, -22f);
            Swish("swing_blade", 0.26f, 1500f, 5200f, 2.4f, -26f);

            One(all, "hit_flesh", SoundBus.Effects, 0.32f, -18f, (v, k) =>
            {
                v.Thump(0f, 170f, 82f, 0.03f, 0.001f, 0.04f, 0.6f);
                v.Burst(0f, 0.001f, 0.02f, 200f, 1700f, 1.1f);
                v.Grains(0.015f, 0.12f, 160f, 500f, 1700f, 0.018f, 0.25f);
            }, new SoundShape(150f, 1800f, 0.025f, 0.02f, 0.2f), takes: 3, priority: 60);
            One(all, "hit_blunt", SoundBus.Effects, 0.36f, -16f, (v, k) =>
            {
                v.Thump(0f, 190f, 74f, 0.035f, 0.0008f, 0.045f, 0.65f);
                v.Burst(0f, 0.0006f, 0.016f, 250f, 2600f, 1.2f);
                v.Strike(0.002f, 0.35f, 0.08f, (330f, 1f, 0.05f), (720f, 0.6f, 0.035f));
            }, new SoundShape(150f, 2200f, 0.02f, 0.02f, 0.22f), takes: 2, priority: 65);
            One(all, "hit_blade", SoundBus.Effects, 0.36f, -17f, (v, k) =>
            {
                v.Burst(0f, 0.0005f, 0.012f, 2200f, 9000f, 0.8f);
                v.Burst(0.01f, 0.004f, 0.045f, 250f, 1900f, 1.3f);
                v.Grains(0.02f, 0.16f, 230f, 700f, 2600f, 0.014f, 0.24f);
                v.Thump(0.006f, 120f, 58f, 0.04f, 0.001f, 0.045f, 0.8f);
            }, new SoundShape(300f, 3800f, 0.045f, 0.02f, 0.22f), takes: 2, priority: 65);
            One(all, "hit_stab", SoundBus.Effects, 0.26f, -19f, (v, k) =>
            {
                v.Burst(0f, 0.0008f, 0.012f, 900f, 4200f, 0.7f);
                v.Burst(0.012f, 0.006f, 0.035f, 180f, 1300f, 1.4f);
                v.Thump(0f, 110f, 60f, 0.03f, 0.001f, 0.035f, 0.7f);
            }, new SoundShape(200f, 2400f, 0.05f, 0.015f, 0.2f), takes: 2, priority: 65);
            // Bone and what is around it.
            One(all, "hit_kill", SoundBus.Effects, 0.6f, -15f, (v, k) =>
            {
                v.Thump(0f, 180f, 62f, 0.04f, 0.0008f, 0.065f, 0.75f);
                v.Burst(0f, 0.0006f, 0.02f, 300f, 3200f, 1.2f);
                for (int i = 0; i < 4; i++) v.Strike(v.Range(0f, 0.035f), 0.5f, 0.2f, (920f, 1f, 0.03f), (1650f, 0.8f, 0.022f), (2700f, 0.5f, 0.015f));
                v.Grains(0.04f, 0.4f, 190f, 500f, 2200f, 0.018f, 0.28f);
            }, new SoundShape(150f, 2600f, 0.05f, 0.02f, 0.4f), takes: 2, priority: 70);
            One(all, "hit_metal", SoundBus.Effects, 0.8f, -17f, (v, k) =>
            {
                v.Burst(0f, 0.0004f, 0.006f, 1500f, 12000f, 1f);
                v.Strike(0f, 0.55f, 0.05f, (620f, 0.8f, 0.42f), (1437f, 0.8f, 0.36f), (2281f, 0.6f, 0.26f), (3533f, 0.45f, 0.18f), (5900f, 0.25f, 0.09f));
            }, new SoundShape(1200f, 6000f, 0.012f, 0.02f, 0.5f), takes: 2);
            One(all, "hit_wood", SoundBus.Effects, 0.32f, -18f, (v, k) =>
            {
                v.Burst(0f, 0.0006f, 0.008f, 800f, 6500f, 1.1f);
                v.Strike(0f, 0.9f, 0.05f, (215f, 1f, 0.09f), (430f, 0.8f, 0.07f), (905f, 0.5f, 0.05f), (1700f, 0.3f, 0.03f));
            }, new SoundShape(300f, 3200f, 0.012f, 0.01f, 0.16f), takes: 2);
            One(all, "hit_stone", SoundBus.Effects, 0.34f, -18f, (v, k) =>
            {
                v.Burst(0f, 0.0004f, 0.01f, 900f, 9000f, 1.4f);
                v.Strike(0f, 0.4f, 0.08f, (980f, 0.8f, 0.05f), (2150f, 0.6f, 0.035f), (3900f, 0.4f, 0.03f));
                v.Grains(0.02f, 0.28f, 110f, 1400f, 6000f, 0.012f, 0.2f);
            }, new SoundShape(1300f, 6000f, 0.01f, 0.008f, 0.18f), takes: 2);
            One(all, "body_fall", SoundBus.Effects, 0.75f, -18f, (v, k) =>
            {
                // The hips, then the shoulders, then an arm.
                v.Thump(0f, 125f, 62f, 0.04f, 0.002f, 0.06f, 0.8f);
                v.Burst(0f, 0.003f, 0.04f, 60f, 700f, 1.4f);
                v.Thump(0.13f, 120f, 55f, 0.04f, 0.002f, 0.05f, 0.9f);
                v.Burst(0.13f, 0.003f, 0.035f, 80f, 900f, 1f);
                v.Burst(0.29f, 0.002f, 0.02f, 150f, 1500f, 0.45f);
                v.Burst(0.05f, 0.05f, 0.12f, 1500f, 6000f, 0.1f);
            }, new SoundShape(80f, 2000f, 0.2f, 0.05f, 0.5f), takes: 2, priority: 55);
            One(all, "shove", SoundBus.Effects, 0.34f, -20f, (v, k) =>
            {
                v.Thump(0f, 115f, 60f, 0.03f, 0.003f, 0.05f, 1f);
                v.Burst(0f, 0.005f, 0.04f, 120f, 800f, 1.4f);
                v.Burst(0.01f, 0.03f, 0.06f, 1600f, 6500f, 0.18f);
            }, new SoundShape(120f, 2600f, 0.06f, 0.03f, 0.25f), takes: 2, priority: 55);

            Shot(all, "gunshot_pistol", 1.6f, 0.014f, 170f, 0.05f, 0.32f, 2600f, -9.5f);
            Shot(all, "gunshot_magnum", 2.1f, 0.018f, 135f, 0.08f, 0.45f, 2100f, -8.5f);
            Shot(all, "gunshot_shotgun", 2.3f, 0.026f, 100f, 0.11f, 0.5f, 1600f, -8f);
            Shot(all, "gunshot_rifle", 2.8f, 0.011f, 150f, 0.07f, 0.7f, 3000f, -8f);
            Shot(all, "gunshot", 1.6f, 0.014f, 170f, 0.05f, 0.32f, 2600f, -9.5f);

            One(all, "explosion", SoundBus.Effects, 4f, -7f, (v, k) =>
            {
                v.Burst(0f, 0.0004f, 0.035f, 250f, 5500f, 1.6f);
                v.Burst(0f, 0.001f, 0.16f, 90f, 1500f, 1.6f);
                v.Thump(0f, 120f, 38f, 0.12f, 0.0015f, 0.3f, 1.1f);
                var f = new Svf();
                v.Layer(t =>
                {
                    f.Tune(SynthVoice.Mix(1800f, 130f, t / 0.8f), 0.7, v.Rate);
                    return f.Low(v.Noise()) * SynthVoice.Decay(t, 0.002f, 0.55f) * 3.4f;
                });
                v.Grains(0.35f, 2.8f, 70f, 500f, 5200f, 0.03f, 0.22f, 0.45f);
                v.Echoes((0.21f, 0.12f, 900f), (0.47f, 0.08f, 500f));
                v.Tail(2.4f, 0.22f, 900f);
                v.Through((t, x) => SynthVoice.Soft(x * 1.5f));
            }, new SoundShape(60f, 1800f, 0.12f, 0.25f, 2.2f), priority: 90, reach: 250f);
            One(all, "explosion_far", SoundBus.Effects, 4f, -13f, (v, k) =>
            {
                v.Thump(0f, 62f, 28f, 0.3f, 0.02f, 0.6f, 1.4f);
                var f = new Svf();
                v.Layer(t =>
                {
                    f.Tune(SynthVoice.Mix(300f, 85f, t), 0.7, v.Rate);
                    return f.Low(v.Noise()) * SynthVoice.Decay(t, 0.04f, 0.9f) * (1f + 0.35f * (float)Math.Sin(7f * t)) * 4f;
                });
                v.Echoes((0.4f, 0.4f, 260f), (0.95f, 0.25f, 180f));
            }, new SoundShape(30f, 600f, 0.8f, 0.4f, 3f), priority: 90, reach: 250f);
            One(all, "casing", SoundBus.Effects, 0.42f, -31f, (v, k) =>
            {
                float at = 0f, gap = 0.12f, amp = 1f;
                for (int i = 0; i < 5; i++)
                {
                    v.Strike(at, amp, 0.02f, (4150f, 0.8f, 0.09f), (6230f, 0.6f, 0.06f), (9400f, 0.3f, 0.04f));
                    at += gap;
                    gap *= 0.62f;
                    amp *= 0.62f;
                }
            }, new SoundShape(3500f, 9000f, 0.03f, 0.02f, 0.35f), takes: 2, priority: 15, reach: 20f);
            // Two beats: the valves at the bottom and at the top of the heart.
            One(all, "heartbeat", SoundBus.Interface, 0.5f, -22f, (v, k) =>
            {
                v.Thump(0f, 82f, 47f, 0.03f, 0.01f, 0.05f, 1f);
                v.Thump(0.2f, 96f, 56f, 0.025f, 0.008f, 0.035f, 0.65f);
                v.Burst(0f, 0.01f, 0.03f, 40f, 160f, 0.8f);
            }, new SoundShape(40f, 350f, 0.25f, 0.02f, 0.4f), priority: 80);
        }

        /// <summary>A shot: the crack at the muzzle, the push of air behind it, and what stands around giving it back.</summary>
        private static void Shot(List<SoundRecipe> all, string name, float seconds, float crack, float thump, float push, float tail, float hz, float loud) =>
            One(all, name, SoundBus.Effects, seconds, loud, (v, k) =>
            {
                float bend = k == 0 ? 1f : 0.9f;
                v.Burst(0f, 0.0002f, crack, 700f, 15000f, 2.2f);
                v.Burst(0.0006f, 0.0004f, crack * 2.6f, 180f, 3200f * bend, 1.7f);
                v.Thump(0f, thump * 1.5f * bend, 62f, 0.03f, 0.0008f, push * 0.7f, 0.7f);
                var f = new Svf();
                v.Layer(t =>
                {
                    f.Tune(SynthVoice.Mix(hz * bend, 260f, t / (tail * 1.6f)), 0.7, v.Rate);
                    return f.Low(v.Noise()) * SynthVoice.Decay(t - 0.008f, 0.012f, tail * 0.42f) * 0.55f;
                });
                // The nearest walls answer first and brightest.
                v.Echoes((0.062f, 0.1f, 2600f * bend), (0.137f, 0.08f, 1600f), (0.291f, 0.05f, 900f));
                v.Tail(tail * 2.4f, 0.2f, 1900f * bend);
                v.Through((t, x) => SynthVoice.Soft(x * 1.7f));
            }, new SoundShape(350f, 5200f, 0.02f, 0.03f, 0.9f), takes: name == "gunshot" ? 1 : 2, priority: 90, reach: 250f);

        private static void AddDoorsAndTools(List<SoundRecipe> all)
        {
            // A car door: the latch, then the panel against its seal.
            One(all, "door", SoundBus.Effects, 0.42f, -20f, (v, k) =>
            {
                v.Strike(0f, 0.3f, 0.03f, (1850f, 1f, 0.03f), (3100f, 0.7f, 0.02f));
                v.Thump(0.045f, 120f, 72f, 0.03f, 0.002f, 0.05f, 1.2f);
                v.Burst(0.045f, 0.002f, 0.028f, 90f, 1100f, 1.3f);
                v.Strike(0.047f, 0.35f, 0.04f, (310f, 1f, 0.1f), (560f, 0.6f, 0.07f), (1240f, 0.3f, 0.05f));
            }, new SoundShape(120f, 2200f, 0.08f, 0.03f, 0.25f), takes: 2);
            // The knob turns, the latch slips, the hinges speak a little.
            One(all, "door_wood_open", SoundBus.Effects, 0.95f, -24f, (v, k) =>
            {
                v.Strike(0f, 0.6f, 0.05f, (1350f, 1f, 0.03f), (2600f, 0.7f, 0.02f), (4200f, 0.4f, 0.015f));
                v.Strike(0.09f, 0.9f, 0.05f, (980f, 1f, 0.04f), (1900f, 0.7f, 0.03f), (260f, 0.8f, 0.06f));
                Creak(v, 0.18f, 0.62f, k == 0 ? 310f : 255f, 0.35f);
                v.Burst(0.12f, 0.12f, 0.2f, 120f, 700f, 0.12f);
            }, new SoundShape(400f, 3600f, 0.75f), takes: 2, priority: 45, reach: 30f);
            One(all, "door_wood_close", SoundBus.Effects, 0.6f, -20f, (v, k) =>
            {
                v.Thump(0.05f, 150f, 82f, 0.03f, 0.0015f, 0.06f, 1.1f);
                v.Burst(0.05f, 0.001f, 0.018f, 150f, 2400f, 1.1f);
                v.Strike(0.05f, 0.7f, 0.05f, (122f, 1f, 0.18f), (246f, 0.8f, 0.14f), (437f, 0.5f, 0.1f), (890f, 0.3f, 0.06f));
                v.Strike(0.075f, 0.5f, 0.04f, (1700f, 1f, 0.03f), (3300f, 0.6f, 0.02f));
            }, new SoundShape(150f, 2600f, 0.1f, 0.03f, 0.3f), takes: 2, priority: 45, reach: 30f);
            One(all, "door_metal_open", SoundBus.Effects, 1.1f, -21f, (v, k) =>
            {
                v.Strike(0f, 0.8f, 0.04f, (760f, 1f, 0.16f), (1580f, 0.8f, 0.12f), (2940f, 0.6f, 0.08f));
                Creak(v, 0.14f, 0.8f, k == 0 ? 520f : 440f, 0.5f);
                v.Burst(0.1f, 0.1f, 0.25f, 300f, 2200f, 0.1f);
            }, new SoundShape(700f, 4200f, 0.9f), takes: 2, priority: 45, reach: 35f);
            One(all, "door_metal_close", SoundBus.Effects, 1f, -18f, (v, k) =>
            {
                v.Burst(0.04f, 0.001f, 0.012f, 300f, 5000f, 1f);
                v.Thump(0.04f, 130f, 74f, 0.03f, 0.001f, 0.08f, 0.9f);
                v.Strike(0.04f, 0.6f, 0.04f, (188f, 1f, 0.55f), (392f, 0.9f, 0.48f), (711f, 0.7f, 0.36f), (1320f, 0.5f, 0.24f), (2480f, 0.3f, 0.14f));
            }, new SoundShape(250f, 3200f, 0.1f, 0.05f, 0.7f), takes: 2, priority: 45, reach: 40f);
            One(all, "build", SoundBus.Effects, 0.3f, -19f, (v, k) =>
            {
                // A hammer on a nail in wood: the head rings, the plank knocks.
                v.Burst(0f, 0.0004f, 0.005f, 1500f, 10000f, 0.9f);
                v.Strike(0f, 0.6f, 0.04f, (2350f + 260f * k, 0.7f, 0.05f), (4100f + 300f * k, 0.5f, 0.035f), (290f, 1f, 0.08f), (585f, 0.6f, 0.06f), (1120f, 0.4f, 0.04f));
            }, new SoundShape(500f, 4500f, 0.01f, 0.006f, 0.15f), takes: 3);
            One(all, "pump", SoundBus.Effects, 1f, -24f, (v, k) =>
            {
                for (int i = 0; i < 9; i++) v.Strike(0.02f + i * 0.105f + v.Range(-0.008f, 0.008f), 0.5f, 0.06f, (1900f, 1f, 0.02f), (3300f, 0.6f, 0.015f), (640f, 0.6f, 0.04f));
                // Fuel running through the hose: bubbles rise in pitch as they break.
                for (int i = 0; i < 46; i++)
                {
                    float at = v.Range(0.05f, 0.93f), hz = v.Range(260f, 900f);
                    v.Thump(at, hz * 0.8f, hz * 1.25f, 0.02f, 0.003f, 0.012f, 0.35f);
                }
            }, new SoundShape(500f, 4000f), takes: 2, reach: 25f);
            One(all, "reload", SoundBus.Effects, 0.55f, -23f, (v, k) =>
            {
                v.Strike(0f, 0.8f, 0.03f, (1650f, 1f, 0.03f), (2900f, 0.8f, 0.025f), (5200f, 0.4f, 0.015f));
                v.Burst(0f, 0.0008f, 0.01f, 700f, 7000f, 0.8f);
                v.Burst(0.06f, 0.06f, 0.06f, 1200f, 5200f, 0.12f);
                v.Strike(0.3f, 1f, 0.03f, (1220f, 1f, 0.05f), (2380f, 0.8f, 0.035f), (4600f, 0.5f, 0.02f));
                v.Burst(0.3f, 0.0006f, 0.012f, 500f, 8000f, 1f);
                v.Thump(0.3f, 190f, 120f, 0.02f, 0.001f, 0.02f, 0.5f);
            }, new SoundShape(1200f, 5500f, 0.33f, 0.01f, 0.5f), reach: 20f);
            One(all, "match_strike", SoundBus.Effects, 0.75f, -25f, (v, k) =>
            {
                var s = new Svf(4200f, 0.9, v.Rate);
                var f = new Svf(1500f, 0.7, v.Rate);
                float grit = 0f;
                v.Layer(t =>
                {
                    if (v.Chance(0.02f)) grit = v.Range(0.3f, 1f);
                    grit *= 0.985f;
                    float n = v.Noise(), scrape = SynthVoice.Hold(t, 0.13f, 0.02f, 0.03f) * grit * 1.6f, flare = SynthVoice.Decay(t - 0.12f, 0.03f, 0.13f);
                    return s.Band(n) * scrape + f.Low(n) * flare * 1.6f + s.Band(n) * flare * 0.5f;
                });
            }, new SoundShape(1500f, 7000f, 0.25f, 0.05f, 0.6f), reach: 12f);
            One(all, "drink", SoundBus.Effects, 0.8f, -27f, (v, k) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    float at = 0.03f + i * 0.25f;
                    v.Thump(at, 340f, 170f, 0.03f, 0.006f, 0.03f, 1f);
                    v.Thump(at + 0.05f, 260f, 520f, 0.03f, 0.004f, 0.02f, 0.6f);
                    v.Burst(at, 0.01f, 0.03f, 500f, 2200f, 0.2f);
                }
            }, new SoundShape(180f, 2000f), reach: 10f);
            One(all, "cloth", SoundBus.Effects, 0.45f, -31f, (v, k) =>
            {
                var f = new Svf(3200f, 0.7, v.Rate);
                float grain = 0f;
                v.Layer(t =>
                {
                    if (v.Chance(0.006f)) grain = v.Range(0.4f, 1f);
                    grain *= 0.997f;
                    return f.Band(v.Noise()) * grain * SynthVoice.Hold(t, 0.45f, 0.06f, 0.2f);
                });
            }, new SoundShape(1500f, 7000f), takes: 3, priority: 15, reach: 10f);
        }

        /// <summary>A dry hinge: the leaf sticks and slips, a pulse each time, faster in the middle of the swing.</summary>
        private static void Creak(SynthVoice v, float at, float seconds, float body, float amp)
        {
            float t = 0f;
            while (t < seconds)
            {
                float k = SynthVoice.Bell(t + 0.02f, seconds + 0.04f), rate = 26f + 75f * k;
                v.Mode(at + t, body * (1f + 0.5f * k), amp * k, 0.05f);
                v.Mode(at + t, body * 2.7f * (1f + 0.4f * k), amp * 0.55f * k, 0.035f);
                v.Mode(at + t, body * 5.1f, amp * 0.25f * k, 0.02f);
                t += (1f + v.Range(-0.2f, 0.2f)) / rate;
            }
        }

        private static void AddDevices(List<SoundRecipe> all)
        {
            // A burglar alarm: two tones of a piezo horn, four times a second, whole cycles so it loops.
            One(all, "loop_alarm", SoundBus.Effects, 1f, -15f, (v, k) =>
            {
                double p = 0.0;
                v.Exact(t => v.Square(ref p, (t * 4f) % 1f < 0.5f ? 1480f : 1120f) * 0.5f);
                v.Pass(700f, 6500f);
            }, new SoundShape(1200f, 5200f), priority: 85, reach: 160f, loop: true);
            // A car's alarm: the horn's reeds and an electronic warble in turn.
            One(all, "loop_car_alarm", SoundBus.Vehicles, 2f, -14f, (v, k) =>
            {
                double p = 0.0, q = 0.0, s = 0.0;
                v.Exact(t =>
                {
                    float beat = (t * 2f) % 1f, on = beat < 0.52f ? SynthVoice.Smooth(beat / 0.02f) * SynthVoice.Smooth((0.52f - beat) / 0.02f) : 0f;
                    float reeds = (v.Saw(ref p, 415f) + v.Saw(ref q, 523f)) * 0.5f * on;
                    float warble = v.Sine(ref s, 1500f + 700f * (float)Math.Sin(2.0 * Math.PI * 6.0 * t)) * (1f - on) * 0.45f;
                    return reeds + warble;
                });
                v.Pass(300f, 5000f);
            }, new SoundShape(900f, 4000f), priority: 85, reach: 140f, loop: true);
            Horn(all, "horn", 0.75f, false);
            Horn(all, "loop_horn", 1f, true);
            One(all, "whistle", SoundBus.Effects, 1.1f, -14f, (v, k) =>
            {
                // A pea whistle: the pea chops the note about thirty times a second.
                double p = 0.0, q = 0.0;
                var air = new Svf(3100f, 4.0, v.Rate);
                v.Layer(t =>
                {
                    float blow = SynthVoice.Hold(t, 1.05f, 0.05f, 0.09f), pea = (float)Math.Sin(2.0 * Math.PI * (30f + 5f * t) * t);
                    float hz = 2950f + 90f * pea + 120f * blow;
                    return (v.Sine(ref p, hz) + 0.35f * v.Sine(ref q, hz * 2.01f)) * blow * (0.62f + 0.38f * pea) + air.Band(v.Noise()) * blow * 0.5f;
                });
            }, new SoundShape(2400f, 5200f), priority: 80, reach: 120f);
            One(all, "bullhorn", SoundBus.Voices, 1.2f, -13f, (v, k) =>
            {
                // "Hey! Here!" through a small horn that clips.
                v.Speak(0.02f, Shout(0.42f, 210f, 300f, Vowel.Eh, Vowel.Ee), 1f);
                v.Speak(0.55f, Shout(0.55f, 260f, 190f, Vowel.Ee, Vowel.Er), 1f);
                v.Pass(600f, 3400f);
                v.Through((t, x) => SynthVoice.Soft(x * 6f) * 0.7f);
                v.Pass(500f, 4200f);
                v.Echoes((0.11f, 0.16f, 1800f), (0.26f, 0.08f, 1200f));
            }, new SoundShape(700f, 3200f), priority: 80, reach: 120f);
            One(all, "loop_alarm_clock", SoundBus.Effects, 0.5f, -17f, (v, k) =>
            {
                // A clapper between two small bells.
                for (int i = 0; i < 12; i++)
                    v.Strike(i / 24f, 0.6f, 0.004f, (i % 2 == 0 ? 2630f : 2890f, 1f, 0.35f), (i % 2 == 0 ? 5480f : 6020f, 0.7f, 0.22f), (8350f, 0.35f, 0.1f));
            }, new SoundShape(2400f, 8000f), priority: 75, reach: 60f, loop: true);
            One(all, "loop_noisemaker", SoundBus.Effects, 1.5f, -16f, (v, k) =>
            {
                // Tins and bolts shaken by a clockwork motor.
                for (int i = 0; i < 36; i++)
                    v.Strike(i / 24f + v.Range(-0.006f, 0.006f), v.Range(0.3f, 0.9f), 0.2f, (760f, 0.8f, 0.09f), (1540f, 1f, 0.07f), (2930f, 0.7f, 0.05f), (5100f, 0.4f, 0.03f));
            }, new SoundShape(1200f, 5500f), priority: 75, reach: 70f, loop: true);
            One(all, "extinguisher", SoundBus.Effects, 1.5f, -17f, (v, k) =>
            {
                var a = new Svf(2600f, 0.6, v.Rate);
                var b = new Svf(500f, 0.7, v.Rate);
                v.Layer(t =>
                {
                    float n = v.Noise(), on = SynthVoice.Hold(t, 1.45f, 0.03f, 0.5f);
                    return (a.Band(n) * 1.3f + b.Low(n) * 1.1f) * on * (0.9f + 0.1f * (float)Math.Sin(60f * t));
                });
                v.Strike(0f, 0.3f, 0.03f, (1900f, 1f, 0.04f), (3400f, 0.6f, 0.03f));
                v.Pass(120f, 7500f);
            }, new SoundShape(1800f, 5500f), priority: 55, reach: 40f);
            // The wail of a light bar's siren: up and down once every two seconds and a half.
            One(all, "loop_siren", SoundBus.Vehicles, 5f, -15f, (v, k) =>
            {
                double p = 0.0;
                v.Layer(t =>
                {
                    float u = (t / 2.5f) % 1f, sweep = u < 0.55f ? SynthVoice.Smooth(u / 0.55f) : 1f - SynthVoice.Smooth((u - 0.55f) / 0.45f);
                    return v.Square(ref p, 620f + 830f * sweep, 0.42) * 0.5f;
                }, 0.02f);
                v.Pass(500f, 5200f);
            }, new SoundShape(900f, 4200f), priority: 70, reach: 150f, loop: true, rate: 22050);
            One(all, "loop_smoke", SoundBus.Effects, 3f, -28f, (v, k) =>
            {
                var a = new Svf(1900f, 0.5, v.Rate);
                v.Layer(t => a.Band(v.Noise()));
            }, new SoundShape(1200f, 6500f), priority: 30, reach: 25f, loop: true, rate: 22050);
            One(all, "loop_generator", SoundBus.Effects, 2f, -18f, (v, k) =>
            {
                // A small four-stroke at 3000 rpm: 25 firings a second, the alternator's hum and the shaking frame.
                double hum = 0.0;
                var body = new Svf(210f, 1.6, v.Rate);
                var rattle = new Svf(1700f, 1.2, v.Rate);
                double fire = 0.0;
                v.Layer(t =>
                {
                    fire = t * 25.0 % 1.0;
                    float pulse = (float)(Math.Exp(-fire * 9.0) - Math.Exp(-fire * 40.0)), n = v.Noise();
                    return body.Low(pulse * (2f + 0.7f * n)) + v.Sine(ref hum, 100f) * 0.12f + rattle.Band(n) * (0.05f + 0.12f * pulse) + pulse * 0.35f;
                }, 0.4f, true);
            }, new SoundShape(90f, 2200f), priority: 60, reach: 50f, loop: true, rate: 22050);
            One(all, "loop_workshop", SoundBus.Effects, 2f, -23f, (v, k) =>
            {
                double a = 0.0, b = 0.0;
                var whir = new Svf(1300f, 2.0, v.Rate);
                float w1 = v.Whole(118f), w2 = v.Whole(236.5f);
                v.Exact(t => v.Saw(ref a, w1) * 0.14f + v.Sine(ref b, w2) * 0.16f);
                v.Layer(t => whir.Band(v.Noise()) * 0.22f);
                for (int i = 0; i < 4; i++) v.Strike(i * 0.5f + 0.02f, 0.5f, 0.02f, (640f, 1f, 0.07f), (1390f, 0.7f, 0.05f), (180f, 0.8f, 0.08f));
            }, new SoundShape(250f, 3500f), priority: 45, reach: 25f, loop: true, rate: 22050);
            One(all, "loop_fire", SoundBus.Effects, 6f, -26f, (v, k) =>
            {
                // The draught of the flames underneath, the crackle of sap and splitting wood on top.
                var low = new Svf(260f, 0.6, v.Rate);
                float gust = 0f;
                v.Layer(t =>
                {
                    gust += (v.Noise() - gust) * 0.0007f;
                    return low.Low(v.Noise()) * (0.8f + 14f * gust);
                });
                for (int i = 0; i < 70; i++)
                {
                    float at = v.Range(0f, 6f), size = v.Range(0f, 1f);
                    size *= size;
                    v.Burst(at, 0.0003f, 0.0015f + 0.004f * size, 900f, 9000f, 0.5f + 1.8f * size);
                    if (size > 0.4f) v.Mode(at, v.Range(500f, 1500f), 0.4f * size, 0.03f);
                }
            }, new SoundShape(700f, 6500f), priority: 40, reach: 25f, loop: true, rate: 22050);
        }

        private static void Horn(List<SoundRecipe> all, string name, float seconds, bool loop) =>
            One(all, name, SoundBus.Vehicles, seconds, -13f, (v, k) =>
            {
                double p = 0.0, q = 0.0;
                float a = loop ? v.Whole(415f) : 415f, b = loop ? v.Whole(523f) : 523f;
                v.Exact(t =>
                {
                    float x = v.Saw(ref p, a) * 0.5f + v.Saw(ref q, b) * 0.46f;
                    return SynthVoice.Soft(x * 1.6f) * (loop ? 1f : SynthVoice.Hold(t, seconds, 0.012f, 0.05f));
                });
                v.Pass(330f, 4200f);
            }, new SoundShape(700f, 3000f), priority: 80, reach: 140f, loop: loop);

        private static void AddSignals(List<SoundRecipe> all)
        {
            void Notes(string name, float seconds, float loud, SoundShape shape, params (float At, float Hz, float Amp, float Ring)[] notes) =>
                One(all, name, SoundBus.Interface, seconds, loud, (v, k) =>
                {
                    foreach ((float at, float hz, float amp, float ring) in notes)
                    {
                        v.Mode(at, hz, amp, ring, 0.004f);
                        v.Mode(at, hz * 2.003f, amp * 0.28f, ring * 0.6f, 0.004f);
                        v.Mode(at, hz * 3.01f, amp * 0.1f, ring * 0.35f, 0.004f);
                    }
                }, shape, priority: 100);
            Notes("pickup", 0.2f, -29f, new SoundShape(500f, 2600f), (0f, 740f, 0.6f, 0.12f), (0.045f, 1109f, 0.7f, 0.16f));
            Notes("complete", 0.8f, -25f, new SoundShape(400f, 2200f), (0f, 523f, 0.8f, 0.5f), (0.13f, 784f, 0.9f, 0.7f));
            Notes("level_up", 1.3f, -25f, new SoundShape(350f, 2000f), (0f, 440f, 0.7f, 0.7f), (0.13f, 554.4f, 0.7f, 0.8f), (0.26f, 659.3f, 0.9f, 1.1f));
            Notes("alert", 0.6f, -24f, new SoundShape(350f, 2200f), (0f, 660f, 0.8f, 0.35f), (0.2f, 440f, 1f, 0.5f));
            One(all, "click", SoundBus.Interface, 0.05f, -34f, (v, k) =>
            {
                v.Burst(0f, 0.0004f, 0.003f, 1200f, 8000f, 0.8f);
                v.Mode(0f, 1800f, 0.5f, 0.02f);
                v.Mode(0f, 3900f, 0.25f, 0.012f);
            }, new SoundShape(1500f, 6500f), priority: 100);
            One(all, "warning", SoundBus.Interface, 2.4f, -20f, (v, k) =>
            {
                double a = 0.0, b = 0.0, c = 0.0;
                var f = new Svf(240f, 0.8, v.Rate);
                v.Layer(t =>
                {
                    float swell = SynthVoice.Hold(t, 2.4f, 0.9f, 1.1f);
                    return (f.Low(v.Saw(ref a, 55f) + v.Saw(ref b, 58.3f)) * 0.8f + v.Sine(ref c, 82.4f) * 0.35f) * swell;
                });
            }, new SoundShape(50f, 900f), priority: 100);
            // The ears ring after a blast close by.
            One(all, "tinnitus", SoundBus.Interface, 5f, -30f, (v, k) =>
            {
                double a = 0.0, b = 0.0;
                v.Layer(t => (v.Sine(ref a, 5200f) + 0.6f * v.Sine(ref b, 5317f)) * SynthVoice.Decay(t, 0.25f, 1.3f));
            }, new SoundShape(4500f, 6500f), priority: 95, rate: 22050);
        }
    }
}
