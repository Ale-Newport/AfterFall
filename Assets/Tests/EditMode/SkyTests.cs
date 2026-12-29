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

        // What earth and leaf litter throw back, the shade between the leaves counted in, and what is left of it where rain has soaked
        // it (AfterfallWetGround); and how much of the sky low over the land it mirrors to the eye, which counts by day. Measured in
        // the pictures of the tour: a storm at ten in the evening showed (4, 4, 6) of 255.
        private const double Litter = 0.022, Soaked = 0.7, Sheen = 0.02;

        // A white shirt, and what is left of it in the rain (AfterfallWetSurface over the smoothness of cloth in CharacterModels).
        private const double Shirt = 0.757, Drenched = 0.7;

        private static SkyLook Look(double hour, WeatherKind sky, float wet) =>
            SkyPalette.ApplyWeather(SkyPalette.Evaluate(Elevation(hour)), WeatherTuning.Cloud(sky), WeatherTuning.Rain(sky), WeatherTuning.Storm(sky), 0f, wet);

        // How wet a sky leaves the ground in the end; it stays so for hours after the rain.
        private static float Film(WeatherKind sky)
        {
            var wet = new GroundWetness();
            wet.Settle(WeatherTuning.Rain(sky));
            return wet.Film;
        }

        /// <summary>
        /// What leaf litter on the ground looks like in the picture, from 0 to 255, darker where the rain has soaked it: the light of
        /// the sky and of the sun or the moon, or in the shade what the shadows leave of them (<paramref name="shining"/>: not even that).
        /// <paramref name="film"/>: as wet as an earlier rain has left it.
        /// </summary>
        private static double Ground(double hour, WeatherKind sky, bool open = false, bool shining = true, float film = 0f)
        {
            film = Math.Max(film, Film(sky));
            SkyLook look = Look(hour, sky, film);
            float day = (float)(hour / 24.0 % 1.0);
            double sun = Math.Max(0.0, SkyPalette.SunDirection(day).y), moon = Math.Max(0.0, SkyPalette.MoonDirection(day).y);
            double shine = look.SunIntensity * sun * Light(look.SunLight);
            if (look.SunIntensity <= 0.005f) shine = look.MoonIntensity * Math.Min(1.0, moon * 6.0) * moon * Light(SkyPalette.MoonLight);
            double falls = Light(look.AmbientSky) + (shining ? shine * (open ? 1.0 : 1.0 - look.ShadowStrength) : 0.0);
            return Shown(look, Litter * (1.0 - (1.0 - Soaked) * film) * falls + Sheen * Light(look.Horizon));
        }

        /// <summary>The back of whoever stands on it, away from the moon: most of its light comes from the side, as in the tour's pictures.</summary>
        private static double Back(double hour, WeatherKind sky)
        {
            SkyLook look = Look(hour, sky, Film(sky));
            return Shown(look, Shirt * (1.0 - (1.0 - Drenched) * Film(sky)) * (0.86 * Light(look.AmbientEquator) + 0.14 * Light(look.AmbientSky)));
        }

        // Exposure, contrast and lift, and the film curve the picture ends with (AcesTonemap of the render pipeline): it takes a little
        // off everything, so what is dark enough is black.
        private static double Shown(SkyLook look, double light)
        {
            light *= Math.Pow(2.0, look.Exposure);
            light = Math.Pow(2.0, (Math.Log(light, 2.0) + 2.47) * (1.0 + look.Contrast / 100.0) - 2.47);
            light = Math.Pow(light, 1.0 / (1.0 + look.Lift));
            light = Math.Pow(Math.Max(0.0, (light * (light + 0.0245786) - 0.000090537) / (light * (0.983729 * light + 0.432951) + 0.238081)), 0.9811);
            return 255.0 * (light <= 0.0031308 ? light * 12.92 : 1.055 * Math.Pow(light, 1.0 / 2.4) - 0.055);
        }

        private static double Linear(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);

        private static double Light(Color c)
        {
            return 0.2126 * Linear(c.r) + 0.7152 * Linear(c.g) + 0.0722 * Linear(c.b);
        }

        [Test]
        public void ItGetsDarkerUntilNightUnderEverySkyAndLighterFromThereToSunrise([ValueSource(nameof(Skies))] WeatherKind sky)
        {
            double least = double.MaxValue, last = 0.0, night = Ground(24.5, sky);
            foreach (double hour in Evening)
            {
                double sees = Ground(hour, sky, shining: false);
                Assert.That(sees, Is.LessThan(least * 1.01), $"{sky}, {hour:0.00}: the sky gives more light than before");
                least = Math.Min(least, sees);
                // The moon that rises may give some of it back, but dusk is no dark gap between the day and the night.
                Assert.That(Ground(hour, sky), Is.GreaterThan(night * 0.8), $"{sky}, {hour:0.00}: darker than midnight");
            }
            for (double hour = 0.5; hour < 5.75; hour += 0.05)
            {
                double sees = Ground(hour, sky, shining: false);
                Assert.That(sees, Is.GreaterThan(last * 0.99), $"{sky}, {hour:0.00}: darker than before, towards the morning");
                last = Math.Max(last, sees);
            }
        }

        [Test]
        public void NoNightIsLighterForItsClouds([Values("in the open", "in the shade", "under a crown the moon does not shine through")] string where)
        {
            bool open = where == "in the open", shining = open || where == "in the shade";
            foreach (double hour in Evening.Where(h => Elevation(h) <= -1.5f))
                for (int i = 1; i < Skies.Length; i++)
                    Assert.That(Ground(hour, Skies[i], open, shining), Is.LessThan(Ground(hour, Skies[i - 1], open, shining) * 1.03), $"{hour:0.00}, {where}: {Skies[i]} against {Skies[i - 1]}");
            Assert.That(Ground(23.0, WeatherKind.Storm, true), Is.LessThan(Ground(23.0, WeatherKind.Clear, true) * 0.8), "in the open the moon is missing");
        }

        [Test]
        public void TheGroundUnderTreesIsNeverBlack([ValueSource(nameof(Skies))] WeatherKind sky)
        {
            double darkest = Evening.Min(h => Ground(h, sky));
            TestContext.WriteLine($"{sky}: {darkest:0.0} at the darkest, {Ground(22.4, sky, true):0.0} in the open at ten, {Ground(19.5, sky):0.0} at dusk");
            Assert.That(darkest, Is.GreaterThan(9.0), "dry or wet: below that earth, roots and stones run together");
            Assert.That(Ground(24.5, sky, shining: false), Is.LessThan(Ground(18.0, sky) * 0.8), "It is a night all the same");
        }

        [Test]
        public void TheGroundIsNoDarkerForTheRainThatIsOver([Values(WeatherKind.Clear, WeatherKind.Overcast)] WeatherKind sky)
        {
            // Wet earth is darker than dry one until it has dried, which takes most of a night.
            foreach (double hour in Evening.Where(h => Elevation(h) <= -1.5f))
                foreach (float film in new[] { 0.25f, 0.5f, 1f })
                {
                    double under = Ground(hour, sky, film: film), open = Ground(hour, sky, true, film: film);
                    Assert.That(under, Is.GreaterThan(9.0).And.LessThan(Ground(hour, sky) * 1.05), $"{hour:0.00}, under trees, {film:0.00} wet");
                    Assert.That(open, Is.GreaterThan(Ground(hour, WeatherKind.Storm, true) * 0.97).And.LessThan(Ground(hour, sky, true) * 1.05), $"{hour:0.00}, in the open, {film:0.00} wet");
                }
        }

        [Test]
        public void NobodyStandsCutOutAgainstBlackGround([ValueSource(nameof(Skies))] WeatherKind sky)
        {
            double Times(double hour, WeatherKind under) => Linear(Back(hour, under) / 255.0) / Linear(Ground(hour, under, true) / 255.0);
            double night = Times(22.4, sky), evening = Times(20.1, sky), dusk = Times(19.5, sky);
            TestContext.WriteLine($"{sky}: a white shirt is {dusk:0} times as light as the ground at dusk, {evening:0} at eight and {night:0} by night");
            // The shirt throws back 34 times as much of the light that falls on it: the picture may not make much more of it than that.
            Assert.That(night, Is.LessThan(27.0));
            Assert.That(evening, Is.LessThan(34.0));
            Assert.That(dusk, Is.LessThan(40.0));
            Assert.That(night, Is.LessThan(Times(22.4, WeatherKind.Clear) * 2.0), "against a clear night");
            Assert.That(Back(22.4, sky), Is.GreaterThan(55.0).And.LessThan(95.0), "one still sees who it is");
        }
    }
}
