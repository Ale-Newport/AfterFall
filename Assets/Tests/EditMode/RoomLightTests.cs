using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The light in rooms, worked out from a building's plan (<see cref="RoomLight"/>).</summary>
    public class RoomLightTests
    {
        // Two rooms side by side, 10 by 6 m in all: a window on the left's outer wall, a doorway between them.
        private static BuildingPlan TwoRooms(bool doorway)
        {
            var p = new BuildingPlan { Id = "test", Width = 10f, Depth = 6f, Floors = 1 };
            p.Rooms.Add(new PlanRoom { Name = "bright", X0 = -4.7f, X1 = -0.1f, Z0 = -2.7f, Z1 = 2.7f });
            p.Rooms.Add(new PlanRoom { Name = "dark", X0 = 0.1f, X1 = 4.7f, Z0 = -2.7f, Z1 = 2.7f });
            var outer = new PlanWall { X0 = -4.85f, X1 = -4.85f, Z0 = -3f, Z1 = 3f, Thickness = 0.3f, Exterior = true };
            outer.Openings.Add(new PlanOpening { Kind = PlanOpeningKind.Window, Center = 3f, Width = 1.6f, Bottom = 0.9f, Top = 2.3f });
            p.Walls.Add(outer);
            var middle = new PlanWall { X0 = 0f, X1 = 0f, Z0 = -3f, Z1 = 3f, Thickness = 0.15f };
            if (doorway) middle.Openings.Add(new PlanOpening { Kind = PlanOpeningKind.Door, Center = 3f, Width = 1.6f, Bottom = 0f, Top = 2.3f });
            p.Walls.Add(middle);
            return p;
        }

        private static float At(RoomLightMap m, float x, float z) => m.At(x, z, out _, out _);

        [Test]
        public void DaylightFallsOffFromTheWindow()
        {
            RoomLightMap m = RoomLight.Daylight(TwoRooms(false), 0);
            float near = At(m, -4f, 0f), middle = At(m, -2.4f, 0f), far = At(m, -0.5f, 0f);
            Assert.That(near, Is.GreaterThan(middle * 1.5f));
            Assert.That(middle, Is.GreaterThan(far * 1.3f));
            Assert.That(far, Is.GreaterThan(0.05f), "the far wall of a room with a window is not black");
            m.At(-2.4f, 0f, out float towardsX, out float towardsZ);
            Assert.That(towardsX, Is.LessThan(-0.3f), "it comes from the window");
            Assert.That(towardsZ, Is.EqualTo(0f).Within(0.1f));
        }

        /// <summary>The light at a wall's foot and over a window comes from no single point of the glass: a wall lit so would be black.</summary>
        [Test]
        public void RightBesideAWindowTheLightComesFromAllRound()
        {
            RoomLightMap m = RoomLight.Daylight(TwoRooms(false), 0);
            float last = 0f;
            foreach (float x in new[] { -4.7f, -4.4f, -4.1f })
            {
                m.At(x, 0f, out float towardsX, out float towardsZ);
                float way = (float)Math.Sqrt(towardsX * towardsX + towardsZ * towardsZ);
                Assert.That(way, Is.GreaterThan(last - 0.02f), $"{x}");
                Assert.That(way, Is.LessThan(1.2f * (x + 5f) + 0.1f), $"{x}");
                last = way;
            }
            m.At(-3.4f, 0f, out float into, out _);
            Assert.That(into, Is.LessThan(-0.4f), "and farther in from the window");
        }

        [Test]
        public void WallsKeepLightInAndDoorwaysLetSomeThrough()
        {
            float shut = At(RoomLight.Daylight(TwoRooms(false), 0), 1.5f, 0f), open = At(RoomLight.Daylight(TwoRooms(true), 0), 1.5f, 0f);
            Assert.That(open, Is.GreaterThan(shut * 1.5f));
            // Hard against the wall the dark room stays as dark as in its middle.
            RoomLightMap m = RoomLight.Daylight(TwoRooms(false), 0);
            Assert.That(At(m, 0.3f, 2f), Is.EqualTo(At(m, 2.5f, 2f)).Within(0.03f));
            Assert.That(shut, Is.GreaterThan(0f), "nobody walks in the pitch dark");
        }

        [Test]
        public void ALampLightsItsRoomOnly()
        {
            BuildingPlan p = TwoRooms(false);
            List<RoomLamp> lamps = RoomLight.Lamps(p, 0);
            Assert.That(lamps.Select(l => l.Room.Name), Is.EquivalentTo(new[] { "bright", "dark" }));
            RoomLightMap m = RoomLight.Lamplight(p, 0, lamps, lamps.Select(l => l.Room.Name == "dark" ? 1f : 0f).ToArray(), new[] { 1f, 1f });
            Assert.That(At(m, 2.4f, 0f), Is.GreaterThan(0.5f));
            Assert.That(At(m, 4.2f, 2.2f), Is.LessThan(At(m, 2.4f, 0f)));
            Assert.That(At(m, -2.4f, 0f), Is.LessThan(0.01f));
            m.At(2.4f, 0f, out _, out _, out float warmth);
            Assert.That(warmth, Is.EqualTo(1f).Within(0.02f));
            Assert.That(RoomLight.Lamplight(p, 0, lamps, new float[2], new float[2]).Data.Where((b, i) => i % 4 == 0).Max(), Is.Zero, "no lamp burns");
        }

        [Test]
        public void AnEyeUnderTheCeilingIsOnItsOwnStorey()
        {
            foreach (float height in new[] { 3.2f, BuildingPlans.CityFloorHeight })
            {
                BuildingPlan p = TwoRooms(true);
                p.Floors = 4;
                p.FloorHeight = height;
                var placed = new PlacedPlan { Plan = p, Origin = new Vec3(40f, 12f, -7f), Yaw = 30f };
                for (int f = 0; f < p.Floors; f++)
                {
                    Vec3 floor = placed.ToWorld(2f, 1f, f);
                    // From the soles to where the shoulder camera stops: a quarter of a metre under the slab.
                    for (float up = 0f; up < height - p.SlabThickness - 0.24f; up += 0.05f)
                    {
                        Assert.That(placed.ToStorey(floor + new Vec3(0f, up + 0.001f, 0f), out float x, out float z, out int storey), Is.True, $"{up:0.00} m above floor {f} of {p.Floors}");
                        Assert.That(storey, Is.EqualTo(f), $"{up:0.00} m above floor {f}, storeys of {height} m");
                        Assert.That(x, Is.EqualTo(2f).Within(0.01f));
                        Assert.That(z, Is.EqualTo(1f).Within(0.01f));
                    }
                    // Feet may still be a step below their floor.
                    Assert.That(placed.ToPlan(floor - new Vec3(0f, 0.5f, 0f), out _, out _, out int stands), Is.True);
                    Assert.That(stands, Is.EqualTo(f));
                }
                Assert.That(placed.ToStorey(placed.ToWorld(2f, 1f, p.Floors) + new Vec3(0f, 0.1f, 0f), out _, out _, out _), Is.False, "on the roof one is outside");
            }
        }

        [Test]
        public void TheStoreyLeftByLiftKeepsItsLightUntilTheSurvivorStepsOut()
        {
            const int floors = 14;
            for (int from = 0; from < floors; from++)
                for (int to = 0; to < floors; to++)
                {
                    LitStoreys lit = LitStoreys.Riding(floors, from, to);
                    for (int f = Math.Max(0, from - 1); f <= Math.Min(floors - 1, from + 1); f++)
                        Assert.That(f, Is.InRange(lit.From, lit.To), $"{from} to {to}: storey {f} is still in sight");
                    Assert.That(lit.To - lit.From, Is.LessThan(3), "there are maps for three storeys");
                    LitStoreys there = LitStoreys.Riding(floors, to, to);
                    Assert.That(there.NextTo, Is.LessThan(there.NextFrom), "arrived, nothing more is on the way");
                    for (int f = there.From; f <= there.To; f++)
                        Assert.That((f >= lit.From && f <= lit.To) || (f >= lit.NextFrom && f <= lit.NextTo), Is.True, $"{from} to {to}: storey {f} is worked out before the survivor sees it");
                }
        }

        [Test]
        public void AStoreyIsLitInTheRoomOfTheLastOne()
        {
            BuildingPlan large = BuildingPlans.Get(BuildingPlans.MillbrookApartmentsId), small = TwoRooms(true);
            List<RoomLamp> lamps = RoomLight.Lamps(small, 0);
            float[] on = lamps.Select(l => 1f).ToArray(), warm = lamps.Select(l => 0.5f).ToArray();
            RoomLightMap day = RoomLight.Daylight(small, 0), night = RoomLight.Lamplight(small, 0, lamps, on, warm);
            RoomLight.Daylight(large, 0);
            // What a larger storey left behind does not shine into a smaller one.
            CollectionAssert.AreEqual(day.Data, RoomLight.Daylight(small, 0).Data);
            CollectionAssert.AreEqual(night.Data, RoomLight.Lamplight(small, 0, lamps, on, warm).Data);

            // A street of houses goes by in seconds: nothing but the finished maps is new.
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 4; i++) RoomLight.Daylight(large, 0);
            long each = (GC.GetAllocatedBytesForCurrentThread() - before) / 4;
            Assert.That(each, Is.LessThan(2 * RoomLight.Size * RoomLight.Size * 4), "bytes a storey");
        }

        [Test]
        public void EveryKindOfBuildingHasItsLight()
        {
            foreach (string id in new[] { BuildingPlans.MillbrookApartmentsId, BuildingPlans.EastgateApartmentsId })
            {
                BuildingPlan p = BuildingPlans.Get(id);
                for (int f = 0; f < p.Floors; f++)
                {
                    RoomLightMap m = RoomLight.Daylight(p, f);
                    CollectionAssert.AreEqual(m.Data, RoomLight.Daylight(p, f).Data, "the same plan is lit alike");
                    foreach (PlanWall w in p.Walls.Where(w => w.Floor == f && w.Exterior))
                        foreach (PlanOpening o in w.Openings.Where(o => o.Kind == PlanOpeningKind.Window))
                        {
                            BuildingPlanValidator.OpeningCentre(w, o, out float x, out float z);
                            float inX = w.AlongX ? 0f : -System.Math.Sign(w.X0), inZ = w.AlongX ? -System.Math.Sign(w.Z0) : 0f;
                            Assert.That(At(m, x + inX, z + inZ), Is.GreaterThan(0.3f), $"{id} floor {f}: light at the window {x:0.0}, {z:0.0}");
                        }
                    List<RoomLamp> lamps = RoomLight.Lamps(p, f);
                    foreach (RoomLamp l in lamps)
                    {
                        Assert.That(p.RoomAt(f, l.X, l.Z), Is.SameAs(l.Room), $"{id} floor {f}: a lamp hangs in its room");
                        Assert.That(p.Holes.Any(h => h.Floor == f + 1 && l.X > System.Math.Min(h.X0, h.X1) && l.X < System.Math.Max(h.X0, h.X1) && l.Z > System.Math.Min(h.Z0, h.Z1) && l.Z < System.Math.Max(h.Z0, h.Z1)), Is.False, "no lamp hangs in a stairwell's opening");
                    }
                    foreach (PlanRoom r in p.Rooms.Where(r => r.Floor == f && System.Math.Min(System.Math.Abs(r.X1 - r.X0), System.Math.Abs(r.Z1 - r.Z0)) > 2f && !p.Holes.Any(h => h.Floor == f + 1)))
                        Assert.That(lamps.Any(l => l.Room == r), Is.True, $"{id} floor {f}: {r.Name} has a lamp");
                }
            }
        }
    }
}
