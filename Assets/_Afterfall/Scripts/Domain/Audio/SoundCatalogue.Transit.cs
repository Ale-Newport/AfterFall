using System;
using System.Collections.Generic;

namespace Afterfall.Domain.Audio
{
    public static partial class SoundCatalogue
    {
        /// <summary>The coast's services as they pass: the helicopter and the train (the bus and the ferry have a six-cylinder's loops, slowed down).</summary>
        private static void AddTransit(List<SoundRecipe> all)
        {
            One(all, "loop_rotor", SoundBus.Vehicles, 2f, -15f, (v, k) =>
            {
                // Eleven blade passes a second slap the air; the turbine sings above them.
                double sing = 0.0, over = 0.0;
                var wash = new Svf(240f, 0.8, v.Rate);
                var slap = new Svf(620f, 0.9, v.Rate);
                v.Layer(t =>
                {
                    double p = t * 11.0 % 1.0;
                    float beat = (float)(Math.Exp(-p * 7.0) - Math.Exp(-p * 45.0)), n = v.Noise();
                    return wash.Low(n) * (0.35f + 1.5f * beat) + slap.Band(n) * beat * 0.8f + beat * 0.4f;
                }, 0.3f, true);
                float w1 = v.Whole(1180f), w2 = v.Whole(2365f);
                v.Exact(t => v.Sine(ref sing, w1) * 0.05f + v.Sine(ref over, w2) * 0.03f);
            }, new SoundShape(80f, 2400f), priority: 45, reach: 700f, loop: true, rate: 22050);
            One(all, "loop_train", SoundBus.Vehicles, 4f, -17f, (v, k) =>
            {
                // Steel rolling on steel, and the two pairs of axles over every joint.
                var roar = new Svf(320f, 0.7, v.Rate);
                var sing = new Svf(1900f, 3.0, v.Rate);
                v.Layer(t =>
                {
                    float n = v.Noise();
                    return roar.Band(n) * 1.3f + sing.Band(n) * 0.25f;
                }, 0.5f);
                for (int i = 0; i < 4; i++)
                    foreach (float at in new[] { 0.05f, 0.17f, 0.5f, 0.62f })
                    {
                        v.Thump(i + at, 120f, 70f, 0.02f, 0.002f, 0.03f, 0.55f);
                        v.Strike(i + at, 0.3f, 0.02f, (760f, 1f, 0.06f), (1730f, 0.6f, 0.04f));
                    }
            }, new SoundShape(150f, 3000f), priority: 40, reach: 260f, loop: true, rate: 22050);
        }
    }
}
