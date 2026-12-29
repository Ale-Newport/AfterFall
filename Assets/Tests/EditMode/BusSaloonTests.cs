using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Afterfall.Presentation;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The lit saloon of a bus: a lit room and not a row of white sheets, in which the seats can be told apart.</summary>
    public sealed class BusSaloonTests
    {
        // As CityLights.Publish.
        private static float Night(float elevation)
        {
            float dusk = Math.Max(0f, Math.Min(1f, (2.5f - elevation) / 7f));
            return dusk * dusk * (3f - 2f * dusk);
        }

        // A colour of the saloon in the finished picture, by the height of the sun.
        private static Vector3 Shown(Vector3 light, float elevation)
        {
            SkyLook look = SkyPalette.Evaluate(elevation);
            light *= BusSaloon.Strength * BusSaloon.Code * Night(elevation);
            return PictureModel.Shown(light.X, light.Y, light.Z, (look.Exposure, look.Contrast, look.Saturation, look.Temperature, look.Lift));
        }

        private static float Mean(Vector3 c) => (c.X + c.Y + c.Z) / 3f;

        [Test]
        public void ItIsALitRoomAndNoWhiteSheet([Values(-3f, -6f, -12f, -30f)] float elevation)
        {
            foreach ((string name, Vector3 light) in new[]
            {
                ("wall", BusSaloon.Wall), ("ceiling", BusSaloon.Ceiling), ("tube", BusSaloon.Tube), ("across", BusSaloon.Across), ("seat low", BusSaloon.SeatLow), ("seat high", BusSaloon.SeatHigh),
                ("seat edge", BusSaloon.SeatEdge), ("step", BusSaloon.Step), ("front low", BusSaloon.FrontLow), ("front high", BusSaloon.FrontHigh), ("face", new Vector3(.163f, .084f * .92f, .051f * .8f) * BusSaloon.OnPeople),
                ("coat", new Vector3(.022f, .03f * .92f, .051f * .8f) * BusSaloon.OnPeople)
            })
                TestContext.WriteLine($"{name}: {Shown(light, elevation)}");
            Vector3 wall = Shown(BusSaloon.Wall, elevation), ceiling = Shown(BusSaloon.Ceiling, elevation), across = Shown(BusSaloon.Across, elevation);
            Assert.That(Mean(wall), Is.InRange(80f, 165f), "a lit wall, like the one of a home");
            Assert.That(Mean(ceiling), Is.InRange(Mean(wall) + 20f, 205f), "lighter under the lamps");
            Assert.Greater(wall.X, wall.Z + 15f, "warm");
            Assert.Greater(Mean(Shown(BusSaloon.Tube, elevation)), Mean(ceiling) + 20f, "the lamps are the brightest");
            Assert.Less(Mean(across), 40f, "the windows across the aisle are dark");
            Assert.Less(Mean(Shown(BusSaloon.FrontHigh, elevation)), Mean(wall), "the driver sits in the dark");
        }

        [Test]
        public void ItsSeatsReadAsSeats([Values(-3f, -6f, -12f, -30f)] float elevation)
        {
            float low = Mean(Shown(BusSaloon.SeatLow, elevation)), high = Mean(Shown(BusSaloon.SeatHigh, elevation)), edge = Mean(Shown(BusSaloon.SeatEdge, elevation));
            Assert.Less(high, Mean(Shown(BusSaloon.Wall, elevation)) - 45f, "dark before the wall");
            Assert.Greater(high, Mean(Shown(BusSaloon.Across, elevation)) + 20f, "and lighter than the night in the windows");
            Assert.Greater(high, low);
            Assert.Greater(edge, high + 25f, "with the light on their edge");
        }

        [Test]
        public void TheyStandInARowAndLeanBack()
        {
            foreach ((float from, float to, int most) in new[] { (-3.395f, -2.405f, 2), (-1.075f, -0.085f, 2), (0.065f, 0.575f, 1), (1.245f, 2.235f, 2), (2.405f, 3.395f, 0) })
            {
                List<BusSaloon.Sheet> all = BusSaloon.Window(from, to), backs = all.Where(s => s.Layer == 2 && s.Foot == BusSaloon.Sill).ToList();
                Assert.AreEqual(most, backs.Count, $"from {from}");
                foreach (BusSaloon.Sheet s in all)
                {
                    Assert.IsTrue(Math.Min(s.A, s.C) >= from - 1e-4f && Math.Max(s.B, s.D) <= to + 1e-4f, "within its window");
                    Assert.IsTrue(s.Foot >= BusSaloon.Sill && s.Top <= BusSaloon.Head && s.Top > s.Foot && s.B > s.A && s.D > s.C);
                }
                foreach (BusSaloon.Sheet s in backs)
                {
                    Assert.Less(s.C, s.A - 0.02f, "it leans back");
                    Assert.Less(s.D, s.B - 0.02f);
                    BusSaloon.Sheet head = all.Single(h => h.Layer == 2 && h.Foot == s.Top && h.A < s.D && h.B > s.C);
                    Assert.Less(head.B - head.A, s.D - s.C, "a head rest on it");
                    Assert.Greater(head.Top, 1.86f + 0.1f, "which stands before the window across the aisle");
                }
                for (int i = 1; i < backs.Count; i++) Assert.Greater(backs[i].C - backs[i - 1].B, 0.28f, "room to sit between them");
            }
        }
    }
}
