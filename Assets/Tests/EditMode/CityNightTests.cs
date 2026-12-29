using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using Afterfall.Tests.EditMode;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The city after dark: the light of its lamps in the streets, its glow in the sky, and how the eye takes both.</summary>
    public class CityNightTests
    {
        private static StreetSource Post(float x, float z, float ground = 20f) => new StreetSource { X = x, Z = z, Ground = ground, Strength = 1f, Reach = 38f };

        private static StreetLightMap Map(List<StreetSource> lamps, params Footprint[] houses)
        {
            var map = new StreetLightMap();
            new StreetLight().Build(map, 0f, 0f, lamps, houses.ToList());
            return map;
        }

        private static float Night(StreetLightMap m, float x, float z) => m.At(x, z, 1f, 1f, 1f, 1f);

        private static Footprint House(float x, float z, float halfWidth, float halfDepth) =>
            new Footprint { X = x, Z = z, Cos = 1f, HalfWidth = halfWidth, HalfDepth = halfDepth };

        // ------------------------------------------------------------------ the streets

        [Test]
        public void ALampsLightFallsOffSoftlyToNothing()
        {
            StreetLightMap map = Map(new List<StreetSource> { Post(500f, 500f) });
            float last = Night(map, 500f, 500f);
            Assert.That(last, Is.GreaterThan(0.5f));
            for (float d = 2f; d < 50f; d += 2f)
            {
                float here = Night(map, 500f + d, 500f);
                Assert.That(here, Is.LessThanOrEqualTo(last + 0.012f), $"{d} m");
                Assert.That(last - here, Is.LessThan(0.17f), $"no edge at {d} m");
                last = here;
            }
            Assert.That(Night(map, 512f, 500f), Is.GreaterThan(0.15f), "it reaches the front across the street");
            Assert.That(last, Is.Zero);
        }

        [Test]
        public void ABuildingKeepsTheLightOutOfTheAlleyBehindIt_ButSomeComesRoundItsCorner()
        {
            // A lamp before a row of 40 m; behind the row an alley.
            Footprint row = House(500f, 520f, 20f, 8f);
            StreetLightMap map = Map(new List<StreetSource> { Post(500f, 506f) }, row);
            Assert.That(Night(map, 500f, 509f), Is.GreaterThan(0.4f), "the pavement before the front");
            Assert.That(Night(map, 500f, 533f), Is.Zero, "right behind the building");
            Assert.That(Night(map, 500f, 520f), Is.Zero, "in the middle of it");
            Assert.That(Night(map, 500f, 512.5f), Is.GreaterThan(0.2f), "the front itself, just inside its line");
            float corner = Night(map, 523f, 513f), round = Night(map, 523f, 519f);
            Assert.That(corner, Is.GreaterThan(round));
            Assert.That(round, Is.GreaterThan(0f), "thrown back round the corner");
        }

        [Test]
        public void AnAlleyHasLessOfTheNightSkyThanAStreet_AndTheOpenAllOfIt()
        {
            // Two rows with a street of 16 m between them, and a gap of 6 m through the upper one.
            StreetLightMap map = Map(new List<StreetSource>(), House(500f, 480f, 80f, 12f), House(457f, 520f, 40f, 12f), House(543f, 520f, 40f, 12f));
            float alley = map.SkyAt(500f, 520f), street = map.SkyAt(540f, 500f);
            Assert.That(street, Is.GreaterThan(0.85f), "the middle of the street");
            Assert.That(alley, Is.InRange(0.3f, street * 0.75f), "the alley");
            Assert.That(map.SkyAt(501f, 509f), Is.InRange(alley, 1f), "its mouth");
            Assert.That(map.SkyAt(500f, 600f), Is.EqualTo(1f), "a field");
            Assert.That(map.SkyAt(543f, 520f), Is.EqualTo(1f), "the middle of a house keeps its own light");
            Assert.That(map.SkyAt(-50f, 0f), Is.EqualTo(1f), "off the map");
        }

        [Test]
        public void AShopLightsThePavementBeforeItAndGoesOutWithItsHours()
        {
            var shop = new StreetSource { X = 500f, Z = 500f, Ground = 5f, Strength = 0.6f, Reach = 18f, TowardsX = 0f, TowardsZ = 1f, Hours = LampHours.Evening };
            StreetLightMap map = Map(new List<StreetSource> { shop }, House(500f, 492f, 9f, 7f));
            Assert.That(Night(map, 500f, 504f), Is.GreaterThan(0.25f));
            Assert.That(Night(map, 507f, 499.5f), Is.LessThan(Night(map, 500f, 506f)), "less to the side than straight out");
            Assert.That(map.At(500f, 504f, 1f, 0f, 1f, 1f), Is.Zero, "its own hours, nobody else's");
            Assert.That(NightStreets.Burning(LampHours.Evening, 21f), Is.GreaterThan(0.8f));
            Assert.That(NightStreets.Burning(LampHours.Evening, 23f), Is.Zero);
            Assert.That(NightStreets.Burning(LampHours.ShopHours, 21f), Is.Zero);
            Assert.That(NightStreets.Burning(LampHours.ShopHours, 19f), Is.GreaterThan(0.8f));
            Assert.That(NightStreets.Burning(LampHours.Night, 3f), Is.GreaterThan(0.8f));
        }

        [Test]
        public void ARedSignAndAWhiteShopColourTheirOwnPavement_AndStreetLampsNobodys()
        {
            StreetSource Lit(float x, float red, float green, float blue) => new StreetSource { X = x, Z = 500f, Ground = 5f, Strength = 0.3f, Reach = 15f, TowardsZ = 1f, Hours = LampHours.Evening, Red = red, Green = green, Blue = blue };
            StreetLightMap map = Map(new List<StreetSource> { Lit(460f, 1f, 0.3f, 0.16f), Lit(540f, 1f, 0.93f, 0.8f), Post(500f, 500f) });
            (float Red, float Green, float Blue) Hue(float x, float z)
            {
                int at = ((int)(z / 4f) * StreetLightMap.Coarse + (int)(x / 4f)) * 4;
                return (map.Hue[at] / 255f, map.Hue[at + 1] / 255f, map.Hue[at + 2] / 255f);
            }
            var red = Hue(460f, 504f);
            Assert.That(red.Red, Is.EqualTo(1f));
            Assert.That(red.Green, Is.LessThan(0.4f));
            Assert.That(red.Blue, Is.LessThan(0.25f));
            Assert.That(Hue(540f, 504f).Blue, Is.GreaterThan(0.7f));
            var plain = Hue(500f, 480f);
            Assert.That(plain.Green, Is.EqualTo(StreetLightMap.PlainGreen).Within(0.01f), "no shop near: the plain colour, whatever a street lamp does");
            Assert.That(plain.Blue, Is.EqualTo(StreetLightMap.PlainBlue).Within(0.01f));
            for (float x = 440f; x < 560f; x += 4f) Assert.That(Math.Abs(Hue(x, 504f).Blue - Hue(x + 4f, 504f).Blue), Is.LessThan(0.35f), $"no edge at {x}");
        }

        [Test]
        public void TheLightKnowsWhereItComesFromAndHowHighItsStreetLies()
        {
            StreetLightMap map = Map(new List<StreetSource> { Post(500f, 500f, 33f) });
            int At(float x, float z) => ((int)(z / 4f) * StreetLightMap.Coarse + (int)(x / 4f)) * 3;
            int east = At(515f, 500f);
            Assert.That(map.From[east], Is.LessThan(-0.85f), "to the east of the lamp the light comes from the west");
            Assert.That(Math.Abs(map.From[east + 1]), Is.LessThan(0.2f));
            Assert.That(map.From[east + 2], Is.EqualTo(33f).Within(0.01f));
            int below = At(501f, 501f);
            Assert.That(Math.Sqrt(map.From[below] * map.From[below] + map.From[below + 1] * map.From[below + 1]), Is.LessThan(0.5), "right below it from above");
            Assert.That(map.From.All(v => !float.IsNaN(v)));
        }

        [Test]
        public void TheMiddleOfNorthbridgeIsLitAndItsDarkCornersAreNot()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true);
            var lamps = new List<StreetSource>();
            var houses = new List<Footprint>();
            for (int cz = 12; cz <= 14; cz++)
                for (int cx = 1; cx <= 3; cx++)
                {
                    ChunkContent c = layout.EnsureChunk(cx, cz);
                    foreach (var side in c.StreetSides)
                        if (side.Detail == ChunkContent.Kerb.Lamp) lamps.Add(Post(side.Point.X, side.Point.Z, side.Point.Y));
                    foreach (var (p, _) in c.TownLamps) lamps.Add(Post(p.X, p.Z, p.Y));
                    foreach (PropPlacement b in c.Blocks)
                        if (BuildingPlans.IsCityBlock(b.Kind)) houses.Add(Footprint.Of(b));
                }
            var map = new StreetLightMap();
            var work = new StreetLight();
            work.Build(map, 1360f - 512f, 6970f - 512f, lamps, houses);
            var watch = Stopwatch.StartNew();
            work.Build(map, 1360f - 512f, 6970f - 512f, lamps, houses);
            TestContext.WriteLine($"{map.Lamps} lamps, {houses.Count} buildings: {watch.Elapsed.TotalMilliseconds:0.0} ms");
            int open = 0, dark = 0, lit = 0;
            for (float z = 6750f; z < 7200f; z += 2f)
                for (float x = 1150f; x < 1600f; x += 2f)
                {
                    if (map.Inside(x, z)) continue;
                    open++;
                    float light = Night(map, x, z);
                    if (light < 0.02f) dark++;
                    if (light > 0.12f) lit++;
                }
            TestContext.WriteLine($"open ground {open}, lit {100f * lit / open:0} %, dark {100f * dark / open:0} %");
            Assert.That(map.Lamps, Is.GreaterThan(60));
            Assert.That(lit, Is.GreaterThan(open * 0.15f));
            Assert.That(dark, Is.GreaterThan(open * 0.1f));
            Assert.That(watch.Elapsed.TotalMilliseconds, Is.LessThan(1500));
        }

        [Test]
        public void ABurningHouseLightsItsStreet_AndNothingBehindOrInsideTheHousesAround()
        {
            // The burning house, its front towards +Z at z 508; across the street a row from z 530 to 542; something small in the street.
            Footprint own = House(500f, 500f, 10f, 8f), row = House(500f, 536f, 22f, 6f), kiosk = House(520f, 515f, 2f, 2f);
            BlazeMap map = BlazeMap.Of(500f, 510f, 4f, 0f, new List<Footprint> { own, row, kiosk });
            Assert.That(map.At(500f, 512f), Is.GreaterThan(0.9f), "right before it");
            Assert.That(map.At(500f, 528f), Is.InRange(0.2f, 0.8f), "the front across the street");
            Assert.That(map.At(500f, 536f), Is.Zero, "the rooms behind that front");
            Assert.That(map.At(500f, 530.4f), Is.GreaterThan(0.15f), "the front itself, just inside its line");
            Assert.That(map.At(500f, 546f), Is.LessThan(0.03f), "the yard behind the row has only what the smoke gives");
            Assert.That(map.At(500f, 485f), Is.LessThan(0.06f), "behind the burning house");
            Assert.That(map.At(500f, 500f), Is.Zero, "in the middle of it");
            Assert.That(map.At(535f, 519f), Is.LessThan(map.At(535f, 509f) * 0.75f), "the kiosk throws a shadow");
            Assert.That(map.At(436.5f, 512f), Is.Zero);
            Assert.That(map.At(300f, 512f), Is.Zero, "off the map");
            float last = map.At(500f, 512f);
            for (float x = 501f; x < 562f; x++)
            {
                float here = map.At(x, 511.5f);
                Assert.That(here, Is.LessThanOrEqualTo(last + 0.012f), $"{x - 500f} m along the street");
                last = here;
            }
        }

        [Test]
        public void ALampIsSeenAcrossTheStreetAndNotThroughAHouse()
        {
            StreetLightMap map = Map(new List<StreetSource>(), House(500f, 520f, 20f, 8f));
            Assert.That(map.Open(500f, 480f, 540f, 500f), Is.True);
            Assert.That(map.Open(500f, 500f, 500f, 545f), Is.False);
            Assert.That(map.Open(500f, 500f, 500f, 513f), Is.True, "a lamp in the line of its own front");
        }

        [Test]
        public void EveryPlaceOfAWetStreetKnowsTheLampsBehindItAndFewOthers()
        {
            var rng = new DeterministicRandom(4711);
            var sides = new MirrorSides();
            var lights = new (float X, float Z, float AlongX, float AlongZ)[MirrorSides.Most];
            int asked = 0, places = 0, shown = 0;
            for (int round = 0; round < 40; round++)
            {
                sides.Clear();
                for (int i = 0; i < lights.Length; i++)
                {
                    float a = rng.Range(0f, 6.283f), r = rng.Range(1f, 150f), turn = rng.Range(0f, 6.283f), half = i % 3 == 0 ? WetStreak.WindowHalf : 0f;
                    lights[i] = ((float)Math.Cos(a) * r, (float)Math.Sin(a) * r, (float)Math.Cos(turn) * half, (float)Math.Sin(turn) * half);
                    sides.Add(lights[i].X, lights[i].Z, lights[i].AlongX, lights[i].AlongZ);
                }
                for (int n = 0; n < 300; n++, places++)
                {
                    // The eye has moved on a little since the sides were worked out.
                    float a = rng.Range(0f, 6.283f), r = rng.Range(3f, 90f), ex = rng.Range(-0.12f, 0.12f), ez = rng.Range(-0.12f, 0.12f);
                    float x = (float)Math.Cos(a) * r, z = (float)Math.Sin(a) * r, wx = x - ex, wz = z - ez, w = (float)Math.Sqrt(wx * wx + wz * wz);
                    int side = MirrorSides.Of(x - ex, z - ez);
                    for (int i = 0; i < lights.Length; i++)
                    {
                        bool has = sides.Has(side, i), needs = false;
                        for (int k = -4; k <= 4 && !needs; k++)
                        {
                            // As the shader has it, for each point of a front.
                            float tx = lights[i].X + lights[i].AlongX * k / 4f - x, tz = lights[i].Z + lights[i].AlongZ * k / 4f - z;
                            float aside = (tx * wz - tz * wx) / w;
                            needs = tx * wx + tz * wz > 0f && aside * aside < (tx * tx + tz * tz) * MirrorSides.Aside;
                        }
                        if (needs) shown++;
                        if (has) asked++;
                        Assert.That(has || !needs, $"round {round}, light {i} at {lights[i]} for ({x:0.0}, {z:0.0})");
                    }
                }
            }
            TestContext.WriteLine($"of 32 lamps a place asks {(float)asked / places:0.0} and shows {(float)shown / places:0.0}");
            Assert.That((float)asked / places, Is.LessThan(6f));
        }

        // The brightest that a wet street before the shops shows of them, by the two of them side by side as they stand: what shines, linear.
        private static float InTheWet(float front, float beside, float eye, float up)
        {
            float shown = 0f;
            for (int bay = -1; bay <= 1; bay++)
                shown += WetStreak.WindowLight * WetStreak.Shown(front, beside + bay * 7.2f, WetStreak.WindowHalf, WetStreak.WindowMiddle, WetStreak.WindowTall, eye, up);
            return shown + WetStreak.SignLight * WetStreak.Shown(front, beside, WetStreak.SignHalf, 3.5f, WetStreak.SignTall, eye, up);
        }

        [Test]
        public void TheWetGroundBeforeAShopNeverOutshinesItsWindows()
        {
            float most = 0f, windows = 0f, sign = 0f;
            foreach (float up in new[] { 1.2f, 1.7f, 2.5f, 4f, 6.2f, 9f, 14f, 25f, 40f })
                for (float eye = 1f; eye < 170f; eye *= 1.15f)
                    for (float front = 0.3f; front < 120f; front *= 1.15f)
                    {
                        most = Math.Max(most, InTheWet(front, 0f, eye, up));
                        windows = Math.Max(windows, WetStreak.Shown(front, 0f, WetStreak.WindowHalf, WetStreak.WindowMiddle, WetStreak.WindowTall, eye, up));
                        sign = Math.Max(sign, WetStreak.Shown(front, 0f, WetStreak.SignHalf, 3.5f, WetStreak.SignTall, eye, up));
                    }
            TestContext.WriteLine($"at most {windows:0.000} of the windows, {sign:0.000} of a sign, {most:0.000} of light together");
            Assert.That(windows, Is.InRange(0.15f, 0.35f), "a rough mirror shows a part of the windows, and one sees it");
            Assert.That(sign, Is.InRange(0.008f, 0.04f), "a narrow strip fills little of it");
            Assert.That(sign * WetStreak.SignLight, Is.InRange(0.04f, 0.08f), "its colour shows on a wet road, which has 0.03 to 0.06 of its own, and does not drown the windows'");
            // In pictures the lit windows have a mean of 0.08 to 0.15, their brightest twentieth 0.12 to 0.32; a street lamp's streak has 0.2 to 0.43.
            Assert.That(most, Is.LessThan(0.16f));
        }

        [Test]
        public void AFrontInTheWetIsSpreadOverItsHeight_AndNeighboursDoNotAddUp()
        {
            // Along the way to the eye it rises and falls without an edge; it begins some way before the front, where the ray meets the glass.
            const float whole = 24f;
            float last = 0f, best = 0f, at = 0f;
            for (float front = 0.4f; front < whole - 1f; front += 0.4f)
            {
                float here = InTheWet(front, 0f, whole - front, 1.7f);
                Assert.That(Math.Abs(here - last), Is.LessThan(0.04f), $"no edge {front:0.0} m before it");
                if (here > best) (best, at) = (here, front);
                last = here;
            }
            Assert.That(at, Is.InRange(5f, 20f), "where the eye finds the windows and the sign in it");
            Assert.That(InTheWet(0.4f, 0f, whole - 0.4f, 1.7f), Is.LessThan(best * 0.6f), "at its foot the ray runs into the wall below the glass");
            // Two shops side by side: where their streaks meet there is less than before either, never the sum. Right before them the pier
            // between their windows shows; from the kerb on it blurs.
            float Windows(float front, float beside) => WetStreak.Shown(front, beside, WetStreak.WindowHalf, WetStreak.WindowMiddle, WetStreak.WindowTall, front * 1.5f, 1.7f);
            foreach (float front in new[] { 3f, 5f, 12f, 25f })
                for (float beside = 0f; beside <= 3.6f; beside += 0.3f)
                    Assert.That(Windows(front, beside) + Windows(front, 7.2f - beside), Is.InRange(front < 4f ? 0f : Windows(front, 0f) * 0.15f, Windows(front, 0f) * 1.06f), $"{front} m before them, {beside:0.0} m aside");
            Assert.That(WetStreak.Filled(0f, 1f, 0.01f), Is.EqualTo(1f).Within(0.001f), "a still pool shows all of it");
            Assert.That(WetStreak.Filled(3f, 1f, 0.01f), Is.EqualTo(0f).Within(0.001f), "and nothing beside it");
        }

        // ------------------------------------------------------------------ the sky

        private static SkyGlow Glow(List<GlowSource> sources, float x, float z, float power = 1f, float cloud = 0f, float rain = 0f, float storm = 0f)
        {
            var glow = new SkyGlow();
            glow.Look(sources, sources.Select(_ => power).ToArray(), x, z, cloud, rain, storm);
            return glow;
        }

        private static readonly List<GlowSource> Town = new List<GlowSource> { new GlowSource { X = 10000f, Z = 10000f, Amount = 1f }, new GlowSource { X = 10400f, Z = 10000f, Amount = 1f } };

        [Test]
        public void FromOutsideTheGlowStandsOverTheTownAndFadesWithTheDistance()
        {
            SkyGlow near = Glow(Town, 7500f, 10000f), far = Glow(Town, 4500f, 10000f);
            int best = Array.IndexOf(near.Low, near.Low.Max());
            Assert.That(best == 0 || best == SkyGlow.Sides - 1, $"to the east, not side {best}");
            Assert.That(near.Low[SkyGlow.Sides / 2], Is.LessThan(near.Low[0] * 0.02f), "nothing behind one's back");
            Assert.That(near.Low.Max(), Is.GreaterThan(near.High.Max() * 3f), "over the land, not overhead");
            Assert.That(far.Low.Max(), Is.LessThan(near.Low.Max() * 0.5f));
        }

        [Test]
        public void WithinTheTownItIsOverhead()
        {
            SkyGlow glow = Glow(Town, 10200f, 10000f);
            Assert.That(glow.High.Min(), Is.GreaterThan(glow.High.Max() * 0.4f), "on all sides");
            Assert.That(glow.Overhead, Is.GreaterThan(glow.Low.Average() * 3f));
        }

        [Test]
        public void CloudsAndRainThrowMoreOfItBack_AndADownpourHidesAFarTown()
        {
            Assert.That(Glow(Town, 10200f, 10000f, cloud: 1f).Overhead, Is.GreaterThan(Glow(Town, 10200f, 10000f).Overhead * 2f));
            Assert.That(SkyGlow.Weather(1f, 1f, 0f), Is.GreaterThan(SkyGlow.Weather(1f, 0f, 0f)));
            float clear = Glow(Town, 4000f, 10000f).Low.Max(), pouring = Glow(Town, 4000f, 10000f, cloud: 1f, rain: 1f, storm: 1f).Low.Max();
            Assert.That(pouring / clear, Is.LessThan(SkyGlow.Weather(1f, 1f, 1f) * 0.4f));
        }

        [Test]
        public void ItGoesWithThePowerAndIsGoneAfterTheFall()
        {
            var power = new[] { 1f, 0f };
            Assert.That(SkyGlow.Share(Town, power), Is.EqualTo(0.5f).Within(1e-5f));
            var half = new SkyGlow();
            half.Look(Town, power, 7500f, 10000f, 0f, 0f, 0f);
            float whole = Glow(Town, 7500f, 10000f).Low.Max();
            Assert.That(half.Low.Max(), Is.InRange(whole * 0.35f, whole * 0.75f));
            SkyGlow gone = Glow(Town, 7500f, 10000f, 0f, 1f, 1f, 1f);
            Assert.That(gone.Low.Concat(gone.High), Has.All.Zero);
            Assert.That(SkyGlow.Share(Town, new float[2]), Is.Zero);
        }

        [Test]
        public void PutTogetherInStepsItIsTheSame()
        {
            SkyGlow whole = Glow(Town, 9000f, 9500f, cloud: 0.5f), steps = new SkyGlow();
            steps.Begin(9000f, 9500f, 0.5f, 0f, 0f);
            foreach (GlowSource s in Town) steps.Add(s, 1f);
            steps.Finish();
            Assert.That(steps.Low, Is.EqualTo(whole.Low));
            Assert.That(steps.High, Is.EqualTo(whole.High));
        }

        [Test]
        public void TheGlowChangesWithoutAJumpOnTheWayIntoTown()
        {
            SkyGlow last = null;
            for (float x = 5000f; x < 10200f; x += 10f)
            {
                SkyGlow here = Glow(Town, x, 10050f);
                for (int i = 0; last != null && i < SkyGlow.Sides; i++)
                {
                    Assert.That(Math.Abs(here.High[i] - last.High[i]), Is.LessThan(0.004f), $"{x}: side {i}");
                    Assert.That(Math.Abs(here.Low[i] - last.Low[i]), Is.LessThan(0.004f), $"{x}: side {i}");
                }
                last = here;
            }
        }

        [Test]
        public void TheCoastsLightIsItsCityFirst()
        {
            var layout = WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true);
            List<GlowSource> sources = ((BasinWorld)layout.Chunks).GlowSources();
            bool InCity(GlowSource s) => s.X > 440f && s.X < 2220f && s.Z > 6180f && s.Z < 7960f;
            float city = sources.Where(InCity).Sum(s => s.Amount), all = sources.Sum(s => s.Amount);
            TestContext.WriteLine($"{sources.Count} places, {all:0.0} in all, the city {city:0.0}");
            Assert.That(sources.Count, Is.InRange(20, 300));
            Assert.That(city, Is.GreaterThan(4f));
            var on = sources.Select(_ => 1f).ToArray();
            var glow = new SkyGlow();
            glow.Look(sources, on, 1360f, 6970f, 0f, 0f, 0f);
            float inside = glow.Overhead;
            glow.Look(sources, on, 3600f, 6000f, 0f, 0f, 0f);
            TestContext.WriteLine($"overhead in the middle {inside:0.00}; from the hills low {glow.Low.Max():0.00}, overhead {glow.Overhead:0.00}");
            Assert.That(inside, Is.InRange(0.15f, 0.7f));
            Assert.That(glow.Low.Max(), Is.InRange(0.08f, 0.8f));
            Assert.That(glow.Overhead, Is.LessThan(inside * 0.4f));

            // From the beach far south of it the sky says where the city is.
            glow.Look(sources, on, 2296f, 2090f, 1f, 0f, 0f);
            int city0 = (int)Math.Floor(Math.Atan2(6970 - 2090, 1360 - 2296) / (2 * Math.PI) * SkyGlow.Sides);
            string round = "by sides from the city: " + string.Join(" ", Enumerable.Range(-6, 13).Select(i => glow.Low[(city0 + i + SkyGlow.Sides) % SkyGlow.Sides].ToString("0.00")));
            float there = Math.Max(glow.Low[city0], glow.Low[city0 + 1]);
            Assert.That(there, Is.GreaterThan(glow.Low.Max() * 0.9f), round);
            Assert.That(glow.Low[city0 - 5], Is.LessThan(there * 0.4f), round);
            Assert.That(glow.Low[city0 + 7], Is.LessThan(there * 0.4f), round);
        }

        // ------------------------------------------------------------------ the eye

        [Test]
        public void TheEyeClosesUnderLampsAndOpensInAnAlley_AndNothingChangesOutsideTheCity()
        {
            Assert.That(NightStreets.Eye(0.6f, 1f, 1f), Is.LessThan(-0.25f).And.GreaterThanOrEqualTo(-NightStreets.Closes));
            Assert.That(NightStreets.Eye(0f, 1f, 1f), Is.GreaterThan(0.2f).And.LessThanOrEqualTo(NightStreets.Opens));
            Assert.That(NightStreets.Eye(0f, 1f, 1f, 1f), Is.InRange(0.01f, 0.06f), "less without the moon");
            Assert.That(NightStreets.Eye(0.6f, 1f, 1f, 1f), Is.EqualTo(NightStreets.Eye(0.6f, 1f, 1f)), "the lamps shine under clouds as well");
            foreach (float light in new[] { 0f, 0.1f, 1f })
            {
                Assert.That(NightStreets.Eye(light, 0f, 1f), Is.Zero, "in the country");
                Assert.That(NightStreets.Eye(light, 1f, 0f), Is.Zero, "by day");
            }
        }

        [Test]
        public void BeforeABurningHouseTheEyeCloses_WhereverItBurns()
        {
            // A dark plot between lit streets, 26 m before the fire; and the same after the fall, with no lamp about.
            foreach (float lamps in new[] { 1f, 0f })
            {
                float fire = 0.25f, about = NightStreets.About(lamps, fire);
                Assert.That(NightStreets.Eye(fire, about, 1f), Is.LessThan(-0.1f), $"lamps around {lamps}");
            }
            Assert.That(NightStreets.Eye(0f, NightStreets.About(1f, 0f), 1f), Is.EqualTo(NightStreets.Opens).Within(0.001f), "without the fire it is an alley");
            Assert.That(NightStreets.Eye(0f, NightStreets.About(0f, 0f), 1f), Is.Zero, "and the country stays as it is");
            Assert.That(NightStreets.Eye(0.002f, NightStreets.About(0f, 0.002f), 1f), Is.EqualTo(0f).Within(0.005f), "the last of a far fire changes nothing");
        }

        [Test]
        public void AmongLampsTheMoonsShadowsAreSoft_AndTheStreetIsAsBrightAsBefore()
        {
            // As at night: a shadow takes six tenths of the moonlight.
            const float deep = 0.6f;
            foreach (float lamps in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.4f })
            {
                (float moon, float shadow) = NightStreets.MoonAmong(lamps);
                float lit = moon, dark = moon * (1f - deep * shadow);
                Assert.That((lit + dark) / 2f, Is.EqualTo(1f - deep / 2f).Within(0.03f), $"{lamps}: half in the light, half in the shadow");
                Assert.That(lit - dark, Is.LessThanOrEqualTo(deep * (1f - 0.6f * Math.Min(1f, lamps)) + 0.05f), $"{lamps}: the edge");
            }
            Assert.That(NightStreets.MoonAmong(0f), Is.EqualTo((1f, 1f)), "an alley, the country and a fallen city keep their moon");
            (float m, float s) = NightStreets.MoonAmong(1f);
            Assert.That(m * deep * s, Is.LessThan(deep * 0.45f));
        }

        // A pavement on a clear night, on which lamps throw so much light: the moon and the sky of the hour, as the finished picture shows it.
        private static float Pavement(float hour, float lamps, bool city)
        {
            double Linear(float c) => c <= 0.04045f ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
            SkyLook look = SkyPalette.Evaluate((float)(Math.Asin(SkyPalette.SunDirection(hour / 24f).y) * 180 / Math.PI));
            float up = SkyPalette.MoonDirection(hour / 24f).y, high = city ? NightStreets.HighMoon(up) : 0f, eye = city ? NightStreets.Eye(lamps, 1f, 1f, 0f, high) : 0f;
            (float late, float sky) = NightStreets.Late(high);
            double moon = look.MoonIntensity * Math.Min(1f, up * 6f) * up * late * (city ? NightStreets.MoonAmong(1f).Moon : 1f);
            double r = 0.29 * (Linear(SkyPalette.MoonLight.r) * moon + Linear(look.AmbientSky.r) * sky + lamps);
            double g = 0.28 * (Linear(SkyPalette.MoonLight.g) * moon + Linear(look.AmbientSky.g) * sky + lamps * 0.53);
            double b = 0.26 * (Linear(SkyPalette.MoonLight.b) * moon + Linear(look.AmbientSky.b) * sky + lamps * 0.2);
            System.Numerics.Vector3 shown = PictureModel.Shown(r, g, b, (look.Exposure + eye, look.Contrast, look.Saturation, look.Temperature, look.Lift));
            return (shown.X + shown.Y + shown.Z) / 3f;
        }

        [Test]
        public void UnderAHighMoonTheLampsStillMakeTheStreet()
        {
            float Moon(float hour) => NightStreets.HighMoon(SkyPalette.MoonDirection(hour / 24f).y);
            Assert.That(Moon(20f), Is.Zero, "at eight it grazes the ground");
            Assert.That(Moon(5f), Is.Zero, "and at five again");
            Assert.That(Moon(21f), Is.LessThan(0.2f), "at nine hardly anything changes");
            Assert.That(Moon(1f), Is.EqualTo(1f));
            Assert.That(NightStreets.Late(0f), Is.EqualTo((1f, 1f)));
            for (float up = 0f; up < 0.7f; up += 0.01f)
                Assert.That(NightStreets.HighMoon(up + 0.01f) - NightStreets.HighMoon(up), Is.InRange(0f, 0.06f), "it comes gradually");
            float unlit = Pavement(1f, 0f, true), lit = Pavement(1f, 0.6f, true), before = Pavement(21f, 0f, true), country = Pavement(1f, 0f, false);
            TestContext.WriteLine($"at one: unlit {unlit:0}, under a lamp {lit:0}, unlit at nine {before:0}, the country {country:0}");
            Assert.That(unlit, Is.LessThan(before * 1.1f), "an unlit pavement at one is no brighter than at nine");
            Assert.That(unlit, Is.GreaterThan(35f), "one still makes out what lies there");
            Assert.That(lit, Is.GreaterThan(unlit * 1.5f), "and a lamp makes a pool of light");
            Assert.That(country, Is.GreaterThan(unlit), "where no lamp burns the moon keeps all of its light");
        }

        [Test]
        public void AnAlleyUnderAHighMoonNeedsAnEyeLessOpen()
        {
            Assert.That(NightStreets.Eye(0f, 1f, 1f, 0f, 1f), Is.InRange(NightStreets.Opens * 0.2f, NightStreets.Opens * 0.4f));
            Assert.That(NightStreets.Eye(0.6f, 1f, 1f, 0f, 1f), Is.EqualTo(NightStreets.Eye(0.6f, 1f, 1f)), "under lamps nothing changes");
            Assert.That(NightStreets.Eye(0f, 0f, 1f, 0f, 1f), Is.Zero, "nor in the country");
        }

        [Test]
        public void ANarrowShopIsMirroredNoWiderThanItsGlass()
        {
            Assert.That(WetStreak.BayHalf * 2f, Is.EqualTo(BuildingPlans.DisplayWidth).Within(0.01f));
            foreach (float front in new[] { 3f, 6f, 12f })
            {
                float Beside(float half, float beside) => WetStreak.Shown(front, beside, half, WetStreak.WindowMiddle, WetStreak.WindowTall, front * 1.5f, 1.7f);
                Assert.That(Beside(WetStreak.BayHalf, 2.9f), Is.LessThan(Beside(WetStreak.WindowHalf, 2.9f) * 0.75f), $"{front} m before it, beside its glass");
                Assert.That(Beside(WetStreak.BayHalf, 0f), Is.InRange(Beside(WetStreak.WindowHalf, 0f) * 0.55f, Beside(WetStreak.WindowHalf, 0f)), $"{front} m before it");
            }
        }

        [Test]
        public void TheStepFromALitStreetIntoADarkOneTakesAMoment()
        {
            float lit = NightStreets.Eye(0.6f, 1f, 1f), dark = NightStreets.Eye(0f, 1f, 1f), eye = lit;
            for (int i = 0; i < 60; i++) eye = NightStreets.Settle(eye, dark, 1f / 60f);
            Assert.That((eye - lit) / (dark - lit), Is.InRange(0.2f, 0.5f), "after a second in the alley");
            for (int i = 0; i < 480; i++) eye = NightStreets.Settle(eye, dark, 1f / 60f);
            Assert.That(eye, Is.EqualTo(dark).Within(0.03f), "after nine");
            for (int i = 0; i < 90; i++) eye = NightStreets.Settle(eye, lit, 1f / 60f);
            Assert.That((eye - lit) / (dark - lit), Is.LessThan(0.2f), "and back faster");
        }

        [Test]
        public void LampsBleedIntoFogAndRain()
        {
            Assert.That(NightStreets.Air(0f, 0f, 0f), Is.LessThan(0.15f));
            Assert.That(NightStreets.Air(0f, 1f, 0f), Is.GreaterThan(0.6f));
            Assert.That(NightStreets.Air(0.004f, 0f, 0f), Is.GreaterThan(0.6f));
            Assert.That(NightStreets.Air(1f, 1f, 1f), Is.EqualTo(1f));
            Assert.That(NightStreets.Colour(0.3f, 1f), Is.EqualTo(1f));
            Assert.That(NightStreets.Colour(0f, 1f), Is.Zero);
        }
    }
}
