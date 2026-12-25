using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Threats;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What the stages of the fall mean in numbers of infected.</summary>
    public sealed class OutbreakCrowdTests
    {
        private const float Round = 300f;

        /// <summary>Infected the streets within <see cref="Round"/> of a point hold now.</summary>
        private static int About(GameSession g, Vec3 at)
        {
            int n = 0;
            for (int z = InfectedLand.Of(at.Z - Round); z <= InfectedLand.Of(at.Z + Round); z++)
                for (int x = InfectedLand.Of(at.X - Round); x <= InfectedLand.Of(at.X + Round); x++)
                {
                    long key = InfectedLand.Key(x, z);
                    if (Vec3.DistanceXZ(InfectedLand.Centre(key), at) <= Round) n += g.Population.Hidden(key);
                }
            return n;
        }

        [Test]
        public void ACalmDistrictHoldsAStrayOrTwoAndAFallenOneFullStreets()
        {
            string[] towns = { "northbridge", "stanne", "universityrow", "gullhaven" };
            foreach (int seed in new[] { 20261107, 5, 99 })
            {
                GameSession g = OutbreakTests.Start(OutbreakMode.FirstDays, seed);
                g.World.Zombies.Clear();
                var counts = towns.ToDictionary(t => t, _ => new List<int>());
                // The start, the last calm minute, the middle of each stage, and a day after the fall; the clock only goes forward.
                var moments = towns.Select(t => g.Outbreak.Find(t)).SelectMany(p => new[]
                {
                    0.0, p.FallsAt - OutbreakTimeline.UneasyLead - .02, p.FallsAt - 10, p.FallsAt - 3, p.FallsAt + 5, p.FallsAt + 32
                }.Select((hour, i) => (Place: p, Hour: System.Math.Max(0, hour), Index: i))).OrderBy(m => m.Hour).ThenBy(m => m.Index);
                foreach ((OutbreakTimeline.Place place, double hour, int _) in moments)
                {
                    double ahead = g.Outbreak.TimeOf(hour) - g.Now;
                    if (ahead > 0) g.World.Clock.Advance(ahead);
                    counts[place.Id].Add(About(g, place.Center));
                }
                foreach (string town in towns)
                {
                    List<int> n = counts[town];
                    string seen = $"{town}, seed {seed}: " + string.Join(", ", n);
                    TestContext.WriteLine(seen);
                    Assert.LessOrEqual(n[0], 2, seen);
                    Assert.LessOrEqual(n[1], 2, seen);
                    Assert.That(n[2], Is.InRange(n[1], 12), "Uneasy: a few. " + seen);
                    Assert.GreaterOrEqual(n[3], n[2], seen);
                    Assert.GreaterOrEqual(n[4], n[3] * 4, "It falls: " + seen);
                    Assert.Greater(n[5], n[4], seen);
                    // Gullhaven is a small harbour town, and the survivor's own streets stay clearer.
                    if (town == "gullhaven") continue;
                    Assert.Greater(n[2], n[1], seen);
                    Assert.That(n[3], Is.InRange(n[2] * 2, 50), "Evacuation: clearly more. " + seen);
                    Assert.Greater(n[4], 60, seen);
                    Assert.Greater(n[5], 150, seen);
                }
            }
        }

        [Test]
        public void NobodyWalksIntoACrowdOnACalmFirstMorning()
        {
            foreach (string town in new[] { "gullhaven", "northbridge" })
            {
                GameSession g = OutbreakTests.Start(OutbreakMode.FirstDays);
                OutbreakTimeline.Place place = g.Outbreak.Find(town);
                g.World.Outbreak.IncidentDone = true;
                InfectedPopulationTests.Move(g, place.Center.X, place.Center.Z);
                Assert.AreEqual(DistrictStage.Calm, g.Outbreak.StageOf(place, g.Now));
                InfectedPopulationTests.Run(g, 60);
                Assert.LessOrEqual(g.Threats.TargetPopulation, 2, town);
                Assert.LessOrEqual(g.Zombies.AliveCount, 2, town);
            }
        }

        [Test]
        public void WeeksLaterTheStreetsAreFullFromTheFirstHour()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            Vec3 city = g.Outbreak.Find("northbridge").Center;
            Assert.Less(g.World.Clock.GameHours, 12);
            Assert.AreEqual(g.World.Settings.EnemyDensity, g.Population.ShareAt(city), 1e-4f);
            int begun = About(g, city);
            Assert.Greater(begun, 400);
            g.World.Clock.Advance(100 * g.World.Clock.SecondsPerGameHour);
            Assert.AreEqual(begun, About(g, city), "There is nothing left to grow");

            // A game without an outbreak, and one that tells its first days, begin as gently as before.
            GameSession off = OutbreakTests.Start(OutbreakMode.Off);
            Assert.AreEqual(off.World.Settings.EnemyDensity * .2f, off.Population.ShareAt(city), 1e-4f);
            GameSession first = OutbreakTests.Start(OutbreakMode.FirstDays);
            first.Population.Intensity = _ => 1f;
            Assert.AreEqual(first.World.Settings.EnemyDensity * .2f, first.Population.ShareAt(city), 1e-4f);
            // Nor does an outbreak that begins in an old game set it back.
            off.World.Clock.Advance(80 * off.World.Clock.SecondsPerGameHour);
            Assert.IsTrue(off.StartOutbreak(OutbreakMode.FirstDays).Ok);
            off.Population.Intensity = _ => 1f;
            Assert.AreEqual(off.World.Settings.EnemyDensity, off.Population.ShareAt(city), 1e-4f);
        }
    }
}
