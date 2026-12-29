using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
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

        // A colour of somebody in the light of its lamps (MeshFactory.BusPassengers).
        private static Vector3 Under(double r, double g, double b, float light)
        {
            float Linear(double c) => (float)Math.Pow((c + 0.055) / 1.055, 2.4);
            return new Vector3(Linear(r) * light, Linear(g) * light * 0.92f, Linear(b) * light * 0.8f);
        }

        // A lens that follows the eye (SignalLenses).
        private static Vector3 Lens(int lens, float elevation, float exposure)
        {
            SkyLook look = SkyPalette.Evaluate(elevation);
            (float r, float g, float b) = SignalColours.Lit[lens];
            float share = SignalColours.Share(look.Exposure + exposure);
            return PictureModel.Shown(r * share, g * share, b * share, (look.Exposure + exposure, look.Contrast, look.Saturation, look.Temperature, look.Lift));
        }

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
        public void ItsDriverStandsOutBehindTheWindscreen([Values(-3f, -6f, -12f, -30f)] float elevation)
        {
            // What lies behind the head and behind the shoulders.
            Vector3 Behind(float up) => Shown(Vector3.Lerp(BusSaloon.FrontLow, BusSaloon.FrontHigh, (up - 1.56f) / 0.94f), elevation);
            Vector3 face = Shown(Under(.44, .32, .25, BusSaloon.OnDriver), elevation), coat = Shown(Under(.16, .19, .25, BusSaloon.OnDriver), elevation), hair = Shown(Under(.09, .07, .06, BusSaloon.OnDriver), elevation);
            TestContext.WriteLine($"face {face}, coat {coat}, hair {hair}, behind them {Behind(2.02f)} and {Behind(1.75f)}");
            Assert.Greater(face.X, Behind(2.02f).X + 20f, "a face before the dim front of the saloon");
            Assert.Less(Mean(coat), Mean(Behind(1.75f)) - 12f, "dark shoulders");
            Assert.Less(Mean(hair), Mean(face) - 50f, "hair around the face");
            Assert.Less(Mean(face), Mean(Shown(BusSaloon.Wall, elevation)), "and darker than in the saloon behind");
        }

        [Test]
        public void ItsLampsHaveTheirColour([Values(30f, 4f, -3f, -6f, -12f, -30f)] float elevation)
        {
            // In a lit street and in a dark one: the eye opens a little more there.
            foreach (float opens in new[] { -0.3f, 0f })
            {
                Vector3 indicator = Lens(SignalColours.Indicator, elevation, opens), brake = Lens(SignalColours.Brake, elevation, opens);
                TestContext.WriteLine($"{elevation} degrees: indicator {indicator}, brake {brake}, tail {Shown(BusSaloon.Tail, elevation)}, marker {Shown(BusSaloon.Marker, elevation)}");
                Assert.Greater(indicator.X, 185f, "an indicator shines");
                Assert.That(indicator.Y / indicator.X, Is.InRange(0.4f, 0.75f), "orange, neither red nor cream");
                Assert.Less(indicator.Z, indicator.X * 0.5f);
                Assert.Greater(brake.X, 225f, "a brake lamp burns");
                Assert.Less(Math.Max(brake.Y, brake.Z), brake.X * 0.55f, "red and not white");
                if (elevation > -2f) continue;
                Vector3 tail = Shown(BusSaloon.Tail, elevation), marker = Shown(BusSaloon.Marker, elevation);
                Assert.Less(tail.X, brake.X - 25f, "a tail lamp is weaker than a brake lamp");
                Assert.Greater(tail.X, 150f);
                Assert.Less(Math.Max(tail.Y, tail.Z), tail.X * 0.45f, "and as red");
                Assert.Greater(marker.X, 160f);
                Assert.That(marker.Y / marker.X, Is.InRange(0.4f, 0.75f), "the marker lamps are orange");
                Assert.Less(marker.Z, marker.X * 0.5f);
            }
        }

        [Test]
        public void ItsLampsStayRedUnderTheirGlare([Values(-3f, -6f, -12f, -30f)] float elevation)
        {
            // The halo in CityGlow.shader, with its numbers, seen straight on from ten metres; it is added to the lens.
            string shader = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Resources", "CityGlow.shader"));
            Match grows = Regex.Match(shader, @"float grow = \(1\.0 \+ away \* ([\d.]+)\) \* \(([\d.]+) \+ ([\d.]+) \* _AfterfallNightAir\.x\);"),
                wide = Regex.Match(shader, @"half wide = exp\(-sqrt\(r2\) \* ([\d.]+)h\) \* edge \* \(([\d.]+)h \+ ([\d.]+)h \* \(half\)_AfterfallNightAir\.x\);"),
                core = Regex.Match(shader, @"half halo = wide \+ exp\(-r2 \* ([\d.]+)h\) \* ([\d.]+)h;");
            Assert.IsTrue(grows.Success && wide.Success && core.Success);
            float Number(Match m, int i) => float.Parse(m.Groups[i].Value, CultureInfo.InvariantCulture);
            SkyLook look = SkyPalette.Evaluate(elevation);
            // On a clear night and in heavy rain, in a lit street and in a dark one.
            foreach (float air in new[] { 0.1f, 0.65f })
                foreach (float opens in new[] { -0.3f, 0f })
                {
                    Vector3 Glare(Vector4 light, float size, float off)
                    {
                        float r = off / (size * (1f + 10f * Number(grows, 1)) * (Number(grows, 2) + Number(grows, 3) * air));
                        double halo = Math.Exp(-r * Number(wide, 1)) * Math.Max(0f, 1f - r * r) * (Number(wide, 2) + Number(wide, 3) * air) + Math.Exp(-r * r * Number(core, 1)) * Number(core, 2);
                        return new Vector3(light.X, light.Y, light.Z) * (light.W * Night(elevation) * (float)halo);
                    }
                    Vector3 Seen(Vector3 light) => PictureModel.Shown(light.X, light.Y, light.Z, (look.Exposure + opens, look.Contrast, look.Saturation, look.Temperature, look.Lift));
                    (float R, float G, float B) burns = SignalColours.Lit[SignalColours.Brake];
                    Vector3 lens = new Vector3(burns.R, burns.G, burns.B) * SignalColours.Share(look.Exposure + opens);
                    foreach (float off in new[] { 0f, 0.05f, 0.1f, 0.15f })
                    {
                        Vector3 before = Glare(BusSaloon.TailGlare, BusSaloon.TailGlareSize, off), tail = Seen(BusSaloon.Tail * (BusSaloon.Strength * BusSaloon.Code * Night(elevation)) + before),
                            brake = Seen(lens + before + Glare(BusSaloon.BrakeGlare, BusSaloon.BrakeGlareSize, off));
                        TestContext.WriteLine($"{elevation} degrees, air {air}, {off * 100:0} cm from the middle: tail {tail}, brake {brake}");
                        Assert.Less(Math.Max(tail.Y, tail.Z), tail.X * 0.6f, "a red tail lamp");
                        Assert.Less(Math.Max(brake.Y, brake.Z), brake.X * 0.72f, "a red brake lamp, hot in its middle");
                        Assert.Greater(Mean(brake), Mean(tail) + 25f, "one sees it brake");
                    }
                    // Around the lens the back of the bus is red, too.
                    Assert.Greater(Glare(BusSaloon.BrakeGlare, BusSaloon.BrakeGlareSize, 0.22f).X, 0.04f * Night(elevation));
                }
        }

        [Test]
        public void ItsLightLiesBesideTheWholeRowOfWindows()
        {
            // The band in CityGlow.shader, with its numbers: soft ends, a soft edge, and how strong it is.
            string shader = File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Resources", "CityGlow.shader"));
            Match m = Regex.Match(shader, @"shape = smoothstep\(0\.0h, ([\d.]+)h, 1\.0h - abs\(input\.corner\.x\)\) \* across \* across \* ([\d.]+)h;");
            Assert.IsTrue(m.Success);
            float soft = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), strong = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            float Light(float aside, float along)
            {
                float x = along / BusSaloon.SpillHalf, y = (aside - BusSaloon.SpillAside) / BusSaloon.SpillWide, end = Math.Max(0f, Math.Min(1f, (1f - Math.Abs(x)) / soft)), across = Math.Max(0f, 1f - y * y);
                return end * end * (3f - 2f * end) * across * across * strong;
            }
            float middle = Light(2.4f, 0f);
            Assert.AreEqual(Light(2.4f, -2.9f), Light(2.4f, 2.9f), 1e-6f, "as much before the first window as before the last");
            Assert.Greater(Light(2.4f, 2.9f), middle * 0.85f);
            Assert.Greater(Light(2.4f, 1.25f), middle * 0.95f, "and at the door");
            Assert.Less(Light(2.4f, -4.5f), middle * 0.01f, "none lies behind the bus");
            Assert.Greater(Light(1.4f, 0f), middle * 0.4f, "it begins at the foot of the bus");
            Assert.Less(Light(4.3f, 0f), middle * 0.01f);
            // Seen on dark asphalt it is a glow, and no lamp of its own.
            Vector3 road = PictureModel.Shown(0.01, 0.01, 0.009, PictureModel.Street), lit = PictureModel.Shown(0.01 + 0.24 * middle, 0.01 + 0.184 * middle, 0.009 + 0.112 * middle, PictureModel.Street);
            Assert.That(Mean(lit) - Mean(road), Is.InRange(18f, 45f), $"{road} becomes {lit}");
        }

        [Test]
        public void TheBoardOverTheDoorCanBeRead()
        {
            // In the picture from where one walks up to the post a metre is 42 pixels long, and a stroke is 0.155 of a letter's height.
            foreach (string name in new[] { "EVACUATION", "NORTHBRIDGE", "GULLHAVEN", "MILLBROOK", "FREIGHT END" })
                Assert.Greater(SignLetters.Fit(name, BusSaloon.DoorSign, BusSaloon.SignCap) * 0.155f * 42f, 1f, name);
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
