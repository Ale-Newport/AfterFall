using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What the windows say: buttons that tell why they are gray, counts and measures that mean what they seem to.</summary>
    public class WindowWordsTests
    {
        // "Food 99 %" beside "Food 99%" on one page.
        [Test]
        public void APercentSign_StandsRightBehindItsNumber()
        {
            var wrong = new List<string>();
            var spaced = new Regex(@"[}\d] %(?=[ .,;:)""%<·]|$)");
            foreach (string file in Directory.GetFiles(TestSupport.ScriptsDirectory(), "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith("AutoTour", StringComparison.Ordinal) || name.StartsWith("ModelGallery", StringComparison.Ordinal)) continue;
                foreach (string line in File.ReadLines(file))
                {
                    if (line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                    foreach (Match m in Regex.Matches(line, @"""((?:[^""\\]|\\.)*)"""))
                        if (spaced.IsMatch(m.Groups[1].Value)) wrong.Add($"{name}: {m.Value}");
                }
            }
            foreach (string file in Directory.GetFiles(TestSupport.ContentDirectory(), "*.json", SearchOption.AllDirectories))
                foreach (string line in File.ReadLines(file))
                    if (Regex.IsMatch(line, @"\d %")) wrong.Add($"{Path.GetFileName(file)}: {line.Trim()}");
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void WithTheKeyInTheIgnition_TheLockButtonSaysSo()
        {
            VehicleDefinition car = TestSupport.Content.Vehicle("sedan");
            var v = new VehicleState { DefId = "sedan", KeyInIgnition = true };
            Assert.AreEqual("The key is in the ignition: nothing to lock it with", VehicleWords.LockChoice(v, car, false));
            Assert.AreEqual("Lock with the key", VehicleWords.LockChoice(v, car, true));
            v.KeyInIgnition = false;
            Assert.AreEqual("No key to lock it with", VehicleWords.LockChoice(v, car, false));
            v.Locked = true;
            Assert.AreEqual("Locked, and you have no key", VehicleWords.LockChoice(v, car, false));
            v.KeyInIgnition = true;
            Assert.AreEqual("Locked, with the key in the ignition", VehicleWords.LockChoice(v, car, false));
            Assert.AreEqual("No doors to lock", VehicleWords.LockChoice(v, TestSupport.Content.Vehicle("atv"), false));
        }

        [Test]
        public void AButtonThatCanDoNothing_SaysWhy_AndNoOtherOne()
        {
            GameSession s = TestSupport.NewSession(5521);
            Inventory bag = s.Player.Inventory;
            bag.ClearAll();
            VehicleState v = s.World.Vehicles.Values.First(x => x.DefId == "sedan");
            VehicleDefinition def = s.Vehicles.Def(v);
            foreach (VehicleState other in s.World.Vehicles.Values.Where(x => x != v)) other.Position += new Vec3(300f, 0f, 300f);
            s.Player.Position = v.Position + new Vec3(1.8f, 0f, 0f);

            v.Fuel = VehicleFitRules.FuelCapacity(v, def, s.Content.Items);
            Assert.IsTrue(bag.TryAdd(VehicleRules.FuelItem, 1));
            StringAssert.Contains("full", s.Vehicles.RefuelProblem(v, def));
            Assert.IsFalse(s.Vehicles.Refuel(v.Id).Ok);
            v.Fuel = 2f;
            Assert.AreEqual("", s.Vehicles.RefuelProblem(v, def));
            Assert.IsTrue(s.Vehicles.Refuel(v.Id).Ok);
            v.Fuel = 2f;
            StringAssert.Contains("No sealed fuel can", s.Vehicles.RefuelProblem(v, def));
            Assert.IsFalse(s.Vehicles.Refuel(v.Id).Ok);

            // Less room than a whole can: the rest needs a jerrycan, or nothing is poured at all.
            float tank = VehicleFitRules.FuelCapacity(v, def, s.Content.Items);
            v.Fuel = tank - 5f;
            Assert.IsTrue(bag.TryAdd(VehicleRules.FuelItem, 1));
            StringAssert.Contains($"Room for {5f:0.0} L", s.Vehicles.RefuelProblem(v, def));
            Assert.IsFalse(s.Vehicles.Refuel(v.Id).Ok);
            Assert.IsTrue(bag.TryAdd(FuelRules.JerrycanEmpty, 1));
            Assert.AreEqual("", s.Vehicles.RefuelProblem(v, def));
            Assert.IsTrue(s.Vehicles.Refuel(v.Id).Ok);
            Assert.AreEqual(tank, v.Fuel, 0.11f);

            StringAssert.Contains($"park a vehicle with its back within {TowRules.HitchReach:0.#} m", s.Vehicles.HitchProblem(v, def));
            VehicleState pickup = s.World.Vehicles.Values.First(x => x.DefId == "pickup");
            v.Yaw = pickup.Yaw = 0f;
            pickup.Position = v.Position + new Vec3(0f, 0f, (def.SizeZ + s.Vehicles.Def(pickup).SizeZ) * 0.5f + 1.5f);
            StringAssert.Contains("carry a heavy chain", s.Vehicles.HitchProblem(v, def));
            Assert.IsTrue(bag.TryAdd("heavy_chain", 1));
            Assert.AreEqual("", s.Vehicles.HitchProblem(v, def));
            Assert.IsTrue(s.Vehicles.Hitch(v.Id).Ok);
        }

        // "Burns 44 s more" beside four pieces of charcoal reads as if the furnace went out in 44 seconds.
        [Test]
        public void TheFurnace_CountsWhatIsLoadedToo()
        {
            Assert.AreEqual("Burns 44 s more, about 3 min 44 s with what is loaded", FuelWords.Furnace(44f, 180f));
            Assert.AreEqual("Burns 44 s more; no more fuel is loaded", FuelWords.Furnace(44f, 0f));
            Assert.AreEqual("Not lit; what is loaded would burn for 3 min", FuelWords.Furnace(0f, 180f));
            Assert.AreEqual("Nothing to burn", FuelWords.Furnace(0f, 0f));
            Assert.AreEqual("12 min", FuelWords.Lasts(731f));
            Assert.AreEqual("2 min", FuelWords.Lasts(119.7f));
            Assert.AreEqual("2.5 game hours", FuelWords.GameHours(2.5));
            Assert.AreEqual("1 game hour", FuelWords.GameHours(1.02));
        }

        [Test]
        public void TheScaleOfTheMap_IsARoundDistance()
        {
            for (float mpp = 0.12f; mpp < 90f; mpp *= 1.13f)
            {
                float metres = MapGeometry.ScaleBar(mpp, out float width);
                Assert.That(width, Is.InRange(59.9f, 150.1f), $"{mpp} m a pixel");
                Assert.AreEqual(metres, width * mpp, metres * 1e-3f);
                StringAssert.IsMatch("^[125]0*$", metres.ToString("0", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        [Test]
        public void WhoHasAHouse_IsToldItsNameOnThePageAboutHome()
        {
            WorldState w = TestSupport.BareWorld();
            Assert.AreEqual("None marked. Go into a building to mark it as home.", StartingHouse.NoHomeYet(w));
            w.Home = new StartingHome { Plan = "p", Name = "12 Harbor Street" };
            StringAssert.Contains("Your own house is 12 Harbor Street", StartingHouse.NoHomeYet(w));
        }

        [Test]
        public void TheGuide_PutsEveryKeyOfABodyInBrackets()
        {
            string guide = HelpGuide.Text(null);
            foreach (string key in new[] { "[Hold E] to search it", "[R] to drag it", "[Hold X] to bury it", "[Hold F] to burn it" }) StringAssert.Contains(key, guide);
            StringAssert.Contains("make gears in it", guide);
        }

        private static GameSession Coast()
        {
            GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            return NewGameFactory.Create(TestSupport.Content, 20261107, settings);
        }

        [Test]
        public void StopsAreOffered_TheShortestRideFirst()
        {
            GameSession g = Coast();
            var basin = (BasinWorld)g.World.Layout.Chunks;
            foreach (TransitStop from in basin.Stops)
            {
                List<TransitStop> to = g.Destinations(from);
                CollectionAssert.AreEquivalent(basin.Stops.Where(s => s != from && s.Mode == from.Mode), to, from.Name);
                int last = 0;
                foreach (TransitStop stop in to)
                {
                    g.Timetable(from, stop, out int ride, out _);
                    if (ride == 0) ride = int.MaxValue;
                    Assert.GreaterOrEqual(ride, last, $"{from.Name} to {stop.Name}");
                    last = ride;
                }
            }
        }

        // "Porter · Gullhaven" was written just as the label of the place beside them.
        [Test]
        public void ThePorters_HaveNamesOfTheirOwn_TheSameInEveryGameOfASeed()
        {
            GameSession g = Coast();
            var basin = (BasinWorld)g.World.Layout.Chunks;
            var names = new List<string>();
            foreach (TransitStop stop in basin.Stops.Where(s => s.Mode == "Bus"))
            {
                ChunkContent c = g.World.Layout.EnsureChunk(WorldLayout.ChunkOf(stop.Position.X), WorldLayout.ChunkOf(stop.Position.Z));
                SurvivorSeed porter = c.Survivors.Single(s => s.Key == stop.Key + ":porter");
                StringAssert.IsMatch(@"^\p{Lu}\S+ \p{Lu}\S+$", porter.Name);
                Assert.AreEqual(SurvivorSeeds.AnyName(DeterministicRandom.Derive(20261107, "porter:" + stop.Key)), porter.Name);
                names.Add(porter.Name);
            }
            Assert.Greater(names.Distinct().Count(), names.Count / 2, string.Join(", ", names));
        }
    }
}
