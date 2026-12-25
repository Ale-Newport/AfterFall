using System;
using System.Linq;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The air of the hour and the weather (<see cref="AirModel"/>).</summary>
    public class AtmosphereTests
    {
        private static AirLook Dry(float hour) => AirModel.At(hour, hour > 6f && hour < 19f ? 1f : 0f, 0f, 0f, 0f);

        [Test]
        public void MistLiesAtDawnAndIsGoneByMidday()
        {
            Assert.That(Dry(7f).Mist, Is.EqualTo(0.0026f).Within(1e-5f));
            Assert.That(Dry(12f).Mist, Is.Zero);
            Assert.That(Dry(20.8f).Mist, Is.GreaterThan(0.0007f).And.LessThan(Dry(7f).Mist));
            Assert.That(Dry(1f).Mist, Is.GreaterThan(0f).And.LessThan(Dry(20.8f).Mist));
        }

        [Test]
        public void RainThickensTheHazeAndBreaksUpTheMistOfTheMorning()
        {
            AirLook rain = AirModel.At(7f, 0.6f, 1f, 0f, 1f);
            Assert.That(rain.Haze, Is.GreaterThan(Dry(7f).Haze * 1.4f));
            Assert.That(rain.Mist, Is.LessThan(Dry(7f).Mist));
            Assert.That(rain.MistDepth, Is.GreaterThan(Dry(7f).MistDepth), "what is left of it stands higher");
        }

        [Test]
        public void WetGroundSteamsInTheSunOnceTheRainIsOver()
        {
            Assert.That(AirModel.At(14f, 1f, 0f, 0f, 1f).Mist, Is.GreaterThan(0.001f));
            Assert.That(AirModel.At(2f, 0f, 0f, 0f, 1f).Mist, Is.EqualTo(Dry(2f).Mist), "not in the dark");
        }

        [Test]
        public void HazeLeavesTheStreetClearAndHidesWhereTheLandIsSimplified()
        {
            // What still comes through the haze, with the pipeline's own fog of the open world at midday.
            float Through(float metres, float haze) => (float)Math.Exp(-metres * haze - Math.Pow(metres * 0.0024 * 0.4, 2));
            for (float hour = 0f; hour < 24f; hour += 0.5f)
            {
                float haze = Dry(hour).Haze;
                Assert.That(Through(60f, haze), Is.GreaterThan(0.95f), $"{hour}: across a street");
                Assert.That(Through(600f, haze), Is.InRange(0.4f, 0.75f), $"{hour}: the far end of the avenue");
                Assert.That(Through(2600f, haze), Is.LessThan(0.01f), $"{hour}: where the skyline ends");
            }
        }

        [Test]
        public void TheAirChangesWithoutAJump()
        {
            float[] mist = Enumerable.Range(0, 24 * 60).Select(m => Dry(m / 60f).Mist).ToArray(), dust = Enumerable.Range(0, 24 * 60).Select(m => Dry(m / 60f).Dust).ToArray();
            for (int i = 1; i < mist.Length; i++)
            {
                Assert.That(Math.Abs(dust[i] - dust[i - 1]), Is.LessThan(0.0001f), $"dust at {i / 60f:0.00}");
                Assert.That(Math.Abs(mist[i] - mist[i - 1]), Is.LessThan(0.00075f), $"mist at {i / 60f:0.00}");
            }
        }

        [Test]
        public void EveryFittingOfACityBuildingKnowsTheStoreyItIsDrawnWith()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true);
            int buildings = 0, fittings = 0;
            foreach (PropPlacement block in layout.EnsureChunk(WorldLayout.ChunkOf(1360f), WorldLayout.ChunkOf(6970f)).Blocks)
            {
                PlacedPlan placed = BuildingPlans.PlaceCityBlock(block);
                if (placed == null) continue;
                buildings++;
                foreach (PlanFixture f in placed.Plan.Fixtures)
                {
                    fittings++;
                    Assert.That(CityInteriors.BuildingOf(f.Key, out string building), Is.True, f.Key);
                    Assert.That(building, Is.EqualTo(BuildingPlans.CityBlockPlanId(block)), f.Key);
                    placed.ToPlan(placed.ToWorld(f.X, f.Z, f.Floor), out _, out _, out int floor);
                    Assert.That(floor, Is.EqualTo(f.Floor), f.Key);
                }
            }
            Assert.That(buildings, Is.GreaterThan(5));
            Assert.That(fittings, Is.GreaterThan(100));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("cottage|3:f0:door:entrance")]
        [TestCase("cb|city_flats|1_2|9|9|9|3")]
        public void WhatIsNotInACityBuildingIsAlwaysDrawn(string key) => Assert.That(CityInteriors.BuildingOf(key, out _), Is.False);
    }
}
