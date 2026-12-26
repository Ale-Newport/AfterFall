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

        // The pipeline's fog in the open world by night and by day (SkyPalette.FogDensity at the basin's scale).
        private static readonly float[] Fogs = { 0.006f * 0.33f, 0.0034f * 0.33f, 0.0024f * 0.33f };

        [Test]
        public void AClearDayShowsTheCityFromAHill_AndNothingOfWhereTheLandIsSimplified()
        {
            for (float hour = 0f; hour < 24f; hour += 0.5f)
            {
                AirLook air = Dry(hour);
                float fog = Fogs[hour < 5f || hour > 21f ? 0 : hour < 8f || hour > 17f ? 1 : 2];
                Assert.That(AirModel.Through(air, 60f, fog), Is.GreaterThan(0.97f), $"{hour}: across a street");
                Assert.That(AirModel.Through(air, 600f, fog), Is.GreaterThan(0.65f), $"{hour}: the far end of the avenue");
                Assert.That(AirModel.Through(air, 2600f, fog), Is.LessThan(0.01f), $"{hour}: where the skyline ends");
            }
            Assert.That(AirModel.Through(Dry(12f), 1500f, Fogs[2]), Is.InRange(0.38f, 0.6f), "the towers from a hill");
            Assert.That(AirModel.Through(Dry(18.6f), 1500f, Fogs[1]), Is.InRange(0.3f, 0.5f), "and against the evening");
        }

        [Test]
        public void ADownpourHidesTheSameCity()
        {
            // SkyPalette.ApplyWeather thickens the fog as well.
            AirLook rain = AirModel.At(12f, 0.6f, 1f, 0f, 1f);
            Assert.That(rain.Fog, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(AirModel.Through(rain, 1000f, Fogs[2] * 2.6f), Is.LessThan(0.02f));
            Assert.That(AirModel.Through(rain, 100f, Fogs[2] * 2.6f), Is.GreaterThan(0.88f));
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
        public void LandFarAwayIsDrawnWhereItsTreesStandAndNotUnderTheSea()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true);
            int land = 0;
            for (float z = 48f; z < layout.Size; z += 96f)
                for (float x = 48f; x < layout.Size; x += 96f)
                {
                    float real = layout.MapHeightAt(x, z), far = layout.FarHeightAt(x, z);
                    Assert.That(far, Is.LessThanOrEqualTo(real), "It never hides the ground close by");
                    Assert.That(real - far, Is.LessThan(2f), "The trees far away stand on it");
                    if (real <= layout.SeaLevel + 0.1f) continue;
                    land++;
                    Assert.That(far, Is.GreaterThan(layout.SeaLevel), $"{x:0}, {z:0}: the ground lies at {real:0.0} m");
                }
            Assert.That(land, Is.GreaterThan(5000));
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

        // Looks from places in the street through every window and outer door of the lower storeys, straight on through whatever stands
        // open behind it: every place the eye gets to must be one that is drawn for it.
        [Test]
        public void WhatCanBeSeenThroughAWindowIsDrawn()
        {
            WorldLayout layout = WorldGenerator.Generate(20261107, 3, coast: true, northbridge: true, hillside: true);
            var rng = new Afterfall.Core.DeterministicRandom(5);
            int looks = 0, hidden = 0, fittings = 0;
            foreach (int cz in new[] { 12, 13 })
                foreach (PropPlacement block in layout.EnsureChunk(2, cz).Blocks)
                {
                    BuildingPlan plan = BuildingPlans.PlaceCityBlock(block)?.Plan;
                    if (plan == null) continue;
                    for (int f = 0; f < Math.Min(3, plan.Floors); f++)
                    {
                        var sight = new RoomSight(plan, f);
                        PlanWall[] walls = plan.Walls.Where(w => w.Floor == f).ToArray();
                        foreach (PlanWall w in walls.Where(w => w.Exterior))
                            foreach (PlanOpening o in w.Openings)
                                for (int look = 0; look < 4; look++)
                                {
                                    float along = o.Center + (rng.Range(0f, 1f) - 0.5f) * o.Width * 0.9f;
                                    float x = w.AlongX ? w.X0 + Math.Sign(w.X1 - w.X0) * along : w.X0, z = w.AlongX ? w.Z0 : w.Z0 + Math.Sign(w.Z1 - w.Z0) * along;
                                    float angle = rng.Range(0f, 6.2831853f), away = rng.Range(0.4f, 22f);
                                    float dx = (float)Math.Cos(angle), dz = (float)Math.Sin(angle), ex = x - dx * away, ez = z - dz * away;
                                    float into = w.AlongX ? dz * Math.Sign(-z) : dx * Math.Sign(-x);
                                    if (into < 0.05f || Math.Abs(ex) < plan.Width * 0.5f && Math.Abs(ez) < plan.Depth * 0.5f) continue;
                                    looks++;
                                    int from = sight.From(ex, ez);
                                    float reach = Blocked(walls, plan, f, x + dx * 0.05f, z + dz * 0.05f, dx, dz);
                                    for (float t = 0.1f; t < reach - 0.05f; t += 0.3f)
                                        Assert.That(sight.At(x + dx * t, z + dz * t) & from, Is.Not.Zero,
                                            $"{plan.Id} floor {f}: from {ex:0.0}, {ez:0.0} through the opening at {x:0.0}, {z:0.0} one sees {x + dx * t:0.0}, {z + dz * t:0.0}");
                                }
                        // From the middle of the street in front a good part of the storey is out of sight.
                        foreach (PlanFixture fixture in plan.Fixtures.Where(q => q.Floor == f))
                        {
                            fittings++;
                            if ((sight.At(fixture.X, fixture.Z) & sight.From(0f, plan.Depth * 0.5f + 8f)) == 0) hidden++;
                        }
                        Assert.That(sight.From(0f, 0f), Is.EqualTo(RoomSight.All), "somebody in the building sees all of it");
                    }
                }
            Assert.That(looks, Is.GreaterThan(2000));
            Assert.That(hidden, Is.GreaterThan(fittings / 4), $"of {fittings} fittings");
        }

        // How far one sees from a place on a storey: up to a wall or a door, through windows and openings without one.
        private static float Blocked(PlanWall[] walls, BuildingPlan plan, int floor, float x, float z, float dx, float dz)
        {
            float reach = 60f;
            foreach (PlanWall w in walls)
            {
                float across = w.AlongX ? dz : dx, off = w.AlongX ? w.Z0 - z : w.X0 - x;
                if (Math.Abs(across) < 1e-4f) continue;
                float t = off / across;
                if (t <= 0f || t >= reach) continue;
                float at = w.AlongX ? x + dx * t : z + dz * t, start = w.AlongX ? w.X0 : w.Z0, end = w.AlongX ? w.X1 : w.Z1;
                if (at < Math.Min(start, end) - 0.2f || at > Math.Max(start, end) + 0.2f) continue; // it ends in the thickness of another
                float along = Math.Abs(at - start);
                bool open = w.Openings.Any(o => Math.Abs(along - o.Center) < o.Width * 0.5f &&
                    (w.Exterior || !plan.Fixtures.Any(d => d.Floor == floor && d.DefId.StartsWith("door", StringComparison.Ordinal) &&
                        Math.Abs((w.AlongX ? d.X : d.Z) - (start + Math.Sign(end - start) * o.Center)) < 0.8f && Math.Abs((w.AlongX ? d.Z : d.X) - (w.AlongX ? w.Z0 : w.X0)) < 0.8f)));
                if (!open) reach = t;
            }
            return reach;
        }

        [Test]
        public void TheSunShinesIntoARoomOnlyFromTheSidesItLooksOutOf()
        {
            var plan = new BuildingPlan { Id = "test", Width = 10f, Depth = 8f, Floors = 1 };
            plan.Rooms.Add(new PlanRoom { Floor = 0, Name = "shop", X0 = -5f, X1 = 5f, Z0 = 0f, Z1 = 4f });
            plan.Rooms.Add(new PlanRoom { Floor = 0, Name = "store", X0 = -5f, X1 = 5f, Z0 = -4f, Z1 = 0f });
            var front = new PlanWall { Floor = 0, X0 = -5f, X1 = 5f, Z0 = 4f, Z1 = 4f, Exterior = true };
            front.Openings.Add(new PlanOpening { Kind = PlanOpeningKind.Window, Center = 5f, Width = 3f, Bottom = 0.6f, Top = 2.4f });
            var middle = new PlanWall { Floor = 0, X0 = -5f, X1 = 5f, Z0 = 0f, Z1 = 0f };
            middle.Openings.Add(new PlanOpening { Kind = PlanOpeningKind.Door, Center = 5f, Width = 1.6f, Top = 2.1f });
            plan.Walls.Add(front);
            plan.Walls.Add(middle);

            // Without a door the shop's window also shows the store.
            var open = new RoomSight(plan, 0);
            Assert.That(open.At(0f, 2f) & RoomSight.Lit(0.2f, 1f), Is.Not.Zero);
            Assert.That(open.At(0f, -2f) & RoomSight.Lit(0.2f, 1f), Is.Not.Zero);
            Assert.That(open.At(0f, -2f) & RoomSight.Lit(0.2f, -1f) & RoomSight.Front, Is.Zero);
            Assert.That(open.Doors, Is.Empty);

            plan.Fixtures.Add(new PlanFixture { Key = "test:f0:door:store", Floor = 0, DefId = "door_room", X = 0f, Z = 0f });
            var shut = new RoomSight(plan, 0);
            Assert.That(shut.Doors, Is.EquivalentTo(new[] { "test:f0:door:store" }));
            Assert.That(shut.At(0f, 2f) & shut.From(0f, 12f), Is.Not.Zero);
            Assert.That(shut.At(0f, -2f) & shut.From(0f, 12f), Is.Zero, "behind the door");
            Assert.That(shut.At(0f, 2f) & shut.From(0f, -12f), Is.Zero, "from the back, which has no window");
            Assert.That(shut.At(0f, -2f) & shut.From(0f, -3f), Is.Not.Zero, "in the store itself");
            Assert.That(shut.At(0f, 0f) & shut.From(0f, 12f), Is.Not.Zero, "the door belongs to both rooms");
            Assert.That(shut.At(20f, 2f), Is.EqualTo(RoomSight.All), "outside the rooms");
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("cottage|3:f0:door:entrance")]
        [TestCase("cb|city_flats|1_2|9|9|9|3")]
        public void WhatIsNotInACityBuildingIsAlwaysDrawn(string key) => Assert.That(CityInteriors.BuildingOf(key, out _), Is.False);
    }
}
