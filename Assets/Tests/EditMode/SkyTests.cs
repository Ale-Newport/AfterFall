using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Weather;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests
{
    /// <summary>How much one sees through the evening and the night under every sky (<see cref="SkyPalette"/>).</summary>
    public class SkyTests
    {
        // From the lightest at night to the darkest.
        private static readonly WeatherKind[] Skies = { WeatherKind.Clear, WeatherKind.Overcast, WeatherKind.Rain, WeatherKind.Storm };

        private static float Elevation(double hour) => Mathf.Asin(SkyPalette.SunDirection((float)(hour / 24.0 % 1.0)).y) * Mathf.Rad2Deg;

        /// <summary>From sunset until half past midnight, when the moon stands highest, every three minutes.</summary>
        private static IEnumerable<double> Evening => Enumerable.Range(0, 105).Select(i => 19.25 + i * 0.05);

        /// <summary>
        /// What leaf litter on the ground looks like in the picture, from 0 to 255, darker where the rain has soaked it: the light of
        /// the sky and of the moon, or in the shade what the shadows leave of the moon's, then exposure, contrast and lift, and the
        /// film curve the picture ends with.
        /// </summary>
        private static double Litter(double hour, WeatherKind sky, bool open = false, bool moon = true)
        {
            SkyLook look = SkyPalette.ApplyWeather(SkyPalette.Evaluate(Elevation(hour)), WeatherTuning.Cloud(sky), WeatherTuning.Rain(sky), WeatherTuning.Storm(sky), 0f);
            var wet = new GroundWetness();
            wet.Settle(WeatherTuning.Rain(sky));
            double up = Math.Max(0.0, SkyPalette.MoonDirection((float)(hour / 24.0 % 1.0)).y), shine = look.MoonIntensity * Math.Min(1.0, up * 6.0) * up * 0.47;
            double light = 0.06 * (1.0 - 0.38 * wet.Film) * (Light(look.AmbientSky) + (moon ? shine * (open ? 1.0 : 1.0 - look.ShadowStrength) : 0.0)) * Math.Pow(2.0, look.Exposure);
            light = Math.Pow(2.0, (Math.Log(light, 2.0) + 2.47) * (1.0 + look.Contrast / 100.0) - 2.47);
            light = Math.Pow(light, 1.0 / (1.0 + look.Lift));
            light = light * (278.5085 * light + 10.7772) / (light * (293.6045 * light + 88.7122) + 80.6889);
            return 255.0 * (light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1.0 / 2.4) - 0.055);
        }

        private static double Light(Color c)
        {
            double Linear(float v) => v <= 0.04045f ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
            return 0.2126 * Linear(c.r) + 0.7152 * Linear(c.g) + 0.0722 * Linear(c.b);
        }

        [Test]
        public void ItGetsDarkerUntilNightUnderEverySkyAndLighterFromThereToSunrise([ValueSource(nameof(Skies))] WeatherKind sky)
        {
            double least = double.MaxValue, last = 0.0, night = Litter(24.5, sky);
            foreach (double hour in Evening)
            {
                double sees = Litter(hour, sky, moon: false);
                Assert.That(sees, Is.LessThan(least * 1.01), $"{sky}, {hour:0.00}: the sky gives more light than before");
                least = Math.Min(least, sees);
                // The moon that rises may give some of it back, but dusk is no dark gap between the day and the night.
                Assert.That(Litter(hour, sky), Is.GreaterThan(night * 0.8), $"{sky}, {hour:0.00}: darker than midnight");
            }
            for (double hour = 0.5; hour < 5.75; hour += 0.05)
            {
                double sees = Litter(hour, sky, moon: false);
                Assert.That(sees, Is.GreaterThan(last * 0.99), $"{sky}, {hour:0.00}: darker than before, towards the morning");
                last = Math.Max(last, sees);
            }
        }

        [Test]
        public void NoNightIsLighterForItsClouds([Values("in the open", "in the shade", "under a crown the moon does not shine through")] string where)
        {
            bool open = where == "in the open", moon = open || where == "in the shade";
            foreach (double hour in Evening.Where(h => Elevation(h) <= -1.5f))
                for (int i = 1; i < Skies.Length; i++)
                    Assert.That(Litter(hour, Skies[i], open, moon), Is.LessThan(Litter(hour, Skies[i - 1], open, moon) * 1.03), $"{hour:0.00}, {where}: {Skies[i]} against {Skies[i - 1]}");
            Assert.That(Litter(23.0, WeatherKind.Storm, true), Is.LessThan(Litter(23.0, WeatherKind.Clear, true) * 0.8), "in the open the moon is missing");
        }

        [Test]
        public void TheGroundUnderTreesIsNeverBlack([ValueSource(nameof(Skies))] WeatherKind sky)
        {
            double darkest = Evening.Min(h => Litter(h, sky));
            TestContext.WriteLine($"{sky}: {darkest:0.0} at the darkest");
            Assert.That(darkest, Is.GreaterThan(WeatherTuning.Rain(sky) > 0f ? 14.0 : 18.0), "dry or wet");
            Assert.That(Litter(24.5, sky, moon: false), Is.LessThan(Litter(18.0, sky) * 0.8), "It is a night all the same");
        }
    }
}
