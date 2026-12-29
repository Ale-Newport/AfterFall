using System;
using System.Numerics;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The lenses of the traffic signals as the finished picture shows them, by day and by night.</summary>
    public sealed class SignalColourTests
    {
        private static readonly (string Name, (float, float, float, float, float) Look)[] Hours =
        {
            ("noon", PictureModel.Noon), ("a lit street at night", PictureModel.Street), ("a dark one", PictureModel.Alley)
        };

        // A lens shines by itself and gives back some of the light that falls on its glass (a colour in sRGB).
        private static Vector3 Lens(int phase, (float Exposure, float, float, float, float) look, float light)
        {
            (float r, float g, float b) = SignalColours.Lit[phase];
            (float gr, float gg, float gb) = SignalColours.Glass[phase];
            double Linear(float c) => c <= 0.04045f ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            float share = SignalColours.Share(look.Exposure);
            return PictureModel.Shown(r * share + Linear(gr) * light, g * share + Linear(gg) * light, b * share + Linear(gb) * light, look);
        }

        [Test]
        public void TheModelShowsWhatWasMeasured()
        {
            // The green lens of the first pictures, 2.8 times (0.02, 1, 0.34), was 215, 245, 225 there: nearly white.
            Vector3 green = PictureModel.Shown(0.02 * 2.8, 2.8, 0.34 * 2.8, PictureModel.Noon);
            Assert.That(green.X, Is.EqualTo(215f).Within(6f), green.ToString());
            Assert.That(green.Y, Is.EqualTo(245f).Within(6f), green.ToString());
            Assert.That(green.Z, Is.EqualTo(225f).Within(6f), green.ToString());
            // The red one, 2.8 times (1, 0.022, 0.01) and some daylight on its red glass, was 255, 152, 95: orange.
            Vector3 red = PictureModel.Shown(2.8 + 0.4, 0.022 * 2.8, 0.01 * 2.8, PictureModel.Noon);
            Assert.That(red.X, Is.EqualTo(255f).Within(6f), red.ToString());
            Assert.That(red.Y, Is.EqualTo(152f).Within(12f), red.ToString());
            Assert.That(red.Z, Is.EqualTo(95f).Within(16f), red.ToString());
        }

        [Test]
        public void RedIsRedAndGreenIsGreen_ByDayAndByNight()
        {
            foreach ((string hour, (float, float, float, float, float) look) in Hours)
            {
                float light = hour == "noon" ? 1f : 0.1f;
                Vector3 red = Lens(0, look, light), amber = Lens(1, look, light), green = Lens(2, look, light);
                TestContext.WriteLine($"{hour}: red {red}, amber {amber}, green {green}");
                Assert.That(red.X, Is.GreaterThan(185f), $"{hour}: red shines ({red})");
                Assert.That(Math.Max(red.Y, red.Z), Is.LessThan(red.X * 0.5f), $"{hour}: and is no orange ({red})");
                Assert.That(green.Y, Is.GreaterThan(165f), $"{hour}: green shines ({green})");
                Assert.That(green.X, Is.LessThan(green.Y * 0.68f), $"{hour}: and is not white ({green})");
                Assert.That(green.Z, Is.LessThan(green.Y * 0.88f), $"{hour}: nor blue ({green})");
                Assert.That(amber.X, Is.GreaterThan(190f), $"{hour}: amber shines ({amber})");
                Assert.That(amber.Y, Is.InRange(amber.X * 0.55f, amber.X * 0.88f), $"{hour}: between the two ({amber})");
                Assert.That(amber.Z, Is.LessThan(amber.X * 0.56f), $"{hour}: and not white ({amber})");
            }
        }

        [Test]
        public void ALensKeepsItsLightWhileTheEyeOpens()
        {
            Assert.That(SignalColours.Share(SignalColours.Noon), Is.EqualTo(1f));
            Assert.That(SignalColours.Share(-1f), Is.EqualTo(1f), "never more than by day");
            for (float stops = SignalColours.Noon; stops < 2f; stops += 0.1f)
                Assert.That(SignalColours.Share(stops) * (float)Math.Pow(2, stops - SignalColours.Noon), Is.EqualTo(1f).Within(1e-4f));
        }
    }
}
