using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>Which way the people of the calm city look while they stand about.</summary>
    public class StreetLooksTests
    {
        private static readonly Vec3 Market = new Vec3(1465, 0, 7069);

        private static GameSession Calm(Vec3 at)
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.FirstDays, 20261107, .25f);
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
            g.World.Outbreak.IncidentDone = true;
            return OutbreakTests.StandAt(g, at);
        }

        private static bool Stands(ColonistState c) => !c.Recruited && !c.HasMoveTarget && c.Activity != ColonistActivity.Down && SurvivorSeeds.OfTheStreets(c.SeedKey);

        private static double Toward(Vec3 from, Vec3 to) => Math.Atan2(to.X - from.X, to.Z - from.Z) * 180 / Math.PI;

        [Test]
        public void NobodyInTheCalmCityStandsLookingAtAWall()
        {
            GameSession g = Calm(new Vec3(1383, 0, 6965));
            var streets = new StreetMap(g.World.Layout);
            var since = new Dictionary<ColonistState, double>();
            int looked = 0, shops = 0;
            var wrong = new List<string>();
            for (int i = 0; i < 900; i++)
            {
                TestSupport.Run(g, .25, .25);
                foreach (ColonistState c in g.World.Colonists.Values)
                {
                    float away = Vec3.DistanceXZ(c.Position, g.Player.Position);
                    if (!Stands(c) || away < 6f || away > ColonySystem.RoutineNear || c.SeedKey.StartsWith("survivor:market:"))
                    {
                        since.Remove(c);
                        continue;
                    }
                    if (!since.TryGetValue(c, out double from)) since[c] = from = g.Now;
                    if (g.Now - from < 2.5) continue;
                    looked++;
                    double r = c.Yaw * Math.PI / 180;
                    Vec3 ahead = new Vec3((float)Math.Sin(r), 0, (float)Math.Cos(r));
                    if (!streets.Blocked(c.Position, c.Position + ahead * 4)) continue;
                    var doors = new List<StreetMap.Door>();
                    streets.DoorsNear(c.Position, 12, doors);
                    // Into its window, and not at the wall beside it or at a block of homes.
                    bool shop = doors.Any(d => d.Window != 0f && Math.Abs((Toward(c.Position, d.At(d.Window, 0f)) - c.Yaw + 900.0) % 360 - 180) < 2);
                    bool company = g.World.Colonists.Values.Any(o => o != c && Vec3.DistanceXZ(o.Position, c.Position) < 3.3f);
                    if (shop || company) shops++;
                    else wrong.Add($"{c.SeedKey} at {c.Position} looks {c.Yaw:0}: {c.Status}");
                }
            }
            TestContext.WriteLine($"{looked} looks, {shops} at a shop or a companion, {wrong.Count} at a wall");
            Assert.Greater(looked, 1000);
            Assert.IsEmpty(wrong.Distinct().Take(8));
        }

        [Test]
        public void ATraderFacesTheCounterAtWorkAndTheLaneInBetween()
        {
            GameSession g = Calm(new Vec3(Market.X, 0, Market.Z - 32));
            int atWork = 0, watching = 0;
            var since = new Dictionary<ColonistState, (double Since, string Status)>();
            for (int i = 0; i < 600; i++)
            {
                TestSupport.Run(g, .25, .25);
                foreach (ColonistState c in g.World.Colonists.Values.Where(c => c.SeedKey.StartsWith("survivor:market:")))
                {
                    float away = Vec3.DistanceXZ(c.Position, g.Player.Position);
                    if (!Stands(c) || away < 6f || away > ColonySystem.RoutineNear || g.World.Clock.IsNight)
                    {
                        since.Remove(c);
                        continue;
                    }
                    if (!since.TryGetValue(c, out var from) || from.Status != c.Status) since[c] = from = (g.Now, c.Status);
                    if (g.Now - from.Since < 2.5) continue;
                    Vec3 stall = g.World.StructureAtKey(c.SeedKey.Substring("survivor:".Length)).Position;
                    float toward = stall.Z < c.Position.Z ? 180f : 0f;
                    float off = Math.Abs((c.Yaw - toward + 540f) % 360f - 180f);
                    if (c.Activity == ColonistActivity.Working)
                    {
                        atWork++;
                        Assert.Less(off, 5f, $"{c.Name} sorts goods with their back to the counter");
                    }
                    else
                    {
                        watching++;
                        Assert.Greater(off, 120f, $"{c.Name} watches the lane, not the stall");
                    }
                }
            }
            Assert.Greater(atWork, 40);
            Assert.Greater(watching, 40);
        }

        [Test]
        public void WhoeverIsCrossingAStreetGetsThereWhenTheSurvivorGoesAway()
        {
            GameSession g = Calm(new Vec3(1383, 0, 6965));
            ColonistState walker = null;
            for (int i = 0; i < 400 && walker == null; i++)
            {
                TestSupport.Run(g, .25, .25);
                walker = g.World.Colonists.Values.FirstOrDefault(c => !c.Recruited && c.HasMoveTarget && c.SeedKey.StartsWith("survivor:walk:") && Vec3.DistanceXZ(c.Position, c.MoveTarget) > 8f);
            }
            Assert.IsNotNull(walker);
            Vec3 goal = walker.MoveTarget;
            g.Player.Position = g.World.Layout.Ground(walker.Position.X + ColonySystem.RoutineNear + 40, walker.Position.Z);
            TestSupport.Run(g, 90, .25);
            Assert.IsFalse(walker.HasMoveTarget);
            Assert.Less(Vec3.DistanceXZ(walker.Position, goal), 1f, "Not left standing on the way");
        }

        [Test]
        public void WhereTheyLookIsTheSameAfterLoading()
        {
            GameSession g = Calm(new Vec3(1383, 0, 6965));
            TestSupport.Run(g, 30, .25);
            GameSession copy = OutbreakTests.Reload(g);
            TestSupport.Run(g, 30, .25);
            TestSupport.Run(copy, 30, .25);
            foreach (ColonistState c in g.World.Colonists.Values) Assert.AreEqual(c.Yaw, copy.World.Colonists[c.Id].Yaw, .001f, c.SeedKey);
        }
    }
}
