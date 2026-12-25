using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The timeline of the fall: when districts go, who is told, and what a save keeps of it.</summary>
    public sealed class OutbreakTests
    {
        internal static GameSession Start(OutbreakMode mode, int seed = 20261107, float pace = 1f)
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            settings.Outbreak = mode;
            settings.OutbreakPace = pace;
            return NewGameFactory.Create(TestSupport.Content, seed, settings);
        }

        internal static GameSession Reload(GameSession g)
        {
            var warnings = new List<string>();
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(g.World, "outbreak", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            return new GameSession(TestSupport.Content, loaded);
        }

        /// <summary>
        /// The game with the survivor standing somewhere else, everything around them loaded and seeded, no infected and
        /// none coming.
        /// </summary>
        internal static GameSession StandAt(GameSession g, Vec3 at)
        {
            g.Player.Position = g.World.Layout.Ground(at.X, at.Z);
            g.World.Outbreak.IncidentDone = true;
            // A loaded game makes the streets around the survivor at once instead of over the next seconds.
            g = Reload(g);
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
            return g;
        }

        /// <summary>What a save keeps of the outbreak (a reloaded coast seeds nearby chunks at once, so whole worlds differ in ids).</summary>
        internal static string Payload(GameSession g) =>
            SaveSerializer.ParseObject(SaveSerializer.Serialize(g.World, "outbreak", 1))["payload"]["World"]["Outbreak"].ToString();

        private static double HourSeconds(GameSession g) => g.World.Clock.SecondsPerGameHour;

        /// <summary>Puts the clock at an hour of the outbreak and lets the system notice.</summary>
        internal static void At(GameSession g, double hours)
        {
            double to = g.Outbreak.TimeOf(hours) - g.Now;
            Assert.Greater(to, 0, "The clock only goes forward");
            g.World.Clock.Advance(to);
            TestSupport.Run(g, 1.2f);
        }

        /// <summary>A broadcast radio in the backpack, switched on.</summary>
        internal static void CarryRadio(GameSession g)
        {
            Assert.IsTrue(g.Player.Inventory.TryAdd("radio", 1, -1, NewItems.StateOf(g.Content.Items.Get("radio"))), "The radio fits in the backpack");
            int slot = Enumerable.Range(0, g.Player.Inventory.SlotCount).First(i => g.Player.Inventory.GetSlot(i).ItemId == "radio");
            OpResult on = g.ToggleRadio(slot);
            Assert.IsTrue(on.Ok, on.Message);
        }

        [Test]
        public void TheSameSeedGivesTheSameScheduleAndTheCityFallsFirst()
        {
            OutbreakTimeline a = Start(OutbreakMode.FirstDays).Outbreak, b = Start(OutbreakMode.FirstDays).Outbreak;
            Assert.AreEqual(23, a.Places.Count);
            CollectionAssert.AreEqual(a.Places.Select(p => p.FallsAt), b.Places.Select(p => p.FallsAt));
            Assert.Less(a.Find("stanne").FallsAt, a.Find("gullhaven").FallsAt);
            Assert.Less(a.Find("northbridge").FallsAt, a.Find("saltcombe").FallsAt);
            int holds = a.Places.Count(p => p.HoldsOut);
            Assert.That(holds, Is.InRange(1, 2), "At least one hill village holds out");
            // Nobody wakes up in a district that is already falling.
            Assert.IsTrue(a.Places.All(p => OutbreakTimeline.StageAfter(p, 0) <= DistrictStage.Uneasy));
        }

        [Test]
        public void StagesNeverGoBackAndTheInfectedOnlyGrow()
        {
            GameSession g = Start(OutbreakMode.FirstDays);
            foreach (OutbreakTimeline.Place p in g.Outbreak.Places)
            {
                DistrictStage last = DistrictStage.Calm;
                float crowd = 0;
                for (double h = 0; h < 160; h += .5)
                {
                    DistrictStage s = OutbreakTimeline.StageAfter(p, h);
                    Assert.GreaterOrEqual(s, last, p.Id);
                    float i = g.Outbreak.Intensity(p, g.Outbreak.TimeOf(h));
                    Assert.GreaterOrEqual(i, crowd - 1e-4f, p.Id);
                    last = s;
                    crowd = i;
                }
                Assert.AreEqual(p.HoldsOut ? DistrictStage.Uneasy : DistrictStage.Fallen, last, p.Id);
                Assert.AreEqual(p.HoldsOut ? .08f : 1f, crowd, 1e-3f, p.Id);
            }
        }

        [Test]
        public void OffKeepsTheWorldAsItWasAndWritesNothingWhileNobodyIsAfraid()
        {
            GameSession g = Start(OutbreakMode.Off);
            // The infected of the coast frighten people in any game; without them the streets have nothing to tell.
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
            Assert.IsNull(g.Outbreak);
            Assert.AreEqual(1f, g.InfectedIntensity(new Vec3(1360, 0, 6970)));
            TestSupport.Run(g, 2);
            Assert.IsFalse(g.World.TickPhases.ContainsKey("Outbreak"));
            JObject save = SaveSerializer.ParseObject(SaveSerializer.Serialize(g.World, "off", 1));
            var payload = (JObject)save["payload"];
            Assert.IsNull(payload["World"]["Outbreak"], "Nothing is written without an outbreak");
            // A save from before there was an outbreak has none of the fields.
            var rules = (JObject)payload["World"]["Settings"];
            Assert.IsTrue(rules.Remove("Outbreak") && rules.Remove("OutbreakPace"));
            save["checksum"] = SaveSerializer.Checksum(payload);
            WorldState w = SaveSerializer.Deserialize(save.ToString(), TestSupport.Content, new List<string>());
            Assert.AreEqual(OutbreakMode.Off, w.Settings.Outbreak);
            Assert.IsNull(new GameSession(TestSupport.Content, w).Outbreak);
        }

        [Test]
        public void OtherWorldsHaveNoOutbreakWhateverTheSettingSays()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.Outbreak = OutbreakMode.FirstDays;
            GameSession g = NewGameFactory.Create(TestSupport.Content, 5, settings);
            Assert.IsNull(g.Outbreak);
            Assert.AreEqual(1f, g.InfectedIntensity(g.Player.Position));
            Assert.AreEqual("world", g.StartOutbreak(OutbreakMode.FirstDays).Code);
        }

        [Test]
        public void WeeksLaterHasAlreadyFallenAndStaysQuietAboutIt()
        {
            GameSession g = Start(OutbreakMode.WeeksLater);
            var told = new List<string>();
            using (g.Events.Subscribe<Notification>(n => told.Add(n.Message)))
            using (g.Events.Subscribe<DistrictStageChanged>(e => told.Add(e.ToString())))
                TestSupport.Run(g, 3);
            Assert.AreEqual(DistrictStage.Fallen, g.Outbreak.StageAt(new Vec3(1360, 0, 6970), g.Now));
            Assert.AreEqual(1f, g.InfectedIntensity(new Vec3(1360, 0, 6970)), 1e-3f);
            Assert.IsNull(g.Outbreak.NextFall(g.Now));
            Assert.IsEmpty(told.Where(t => t.Contains("fallen") || t.Contains("Stage")), "Old news is no news");
            Assert.IsTrue(g.Outbreak.When(g.Outbreak.TimeOf(20)).EndsWith("ago"));
        }

        /// <summary>Perishable food lying in the world's cupboards, and when each was put there (game hours).</summary>
        private static List<double> FoodDates(GameSession g, Func<Structure, bool> of)
        {
            var dates = new List<double>();
            foreach (Structure s in g.World.Structures.Values.Where(s => s.Storage != null && of(s)))
                for (int i = 0; i < s.Storage.SlotCount; i++)
                {
                    ItemStack st = s.Storage.GetSlot(i);
                    if (!st.IsEmpty && g.Content.Items.Get(st.ItemId).Food?.Perishable == true) dates.Add(st.State.Created);
                }
            return dates;
        }

        [Test]
        public void FoodInTheCupboardsIsAsOldAsItsPeopleHaveBeenGone()
        {
            GameSession g = Start(OutbreakMode.WeeksLater);
            bool Found(Structure s) => s.SeedKey.Length > 0 && !s.SeedKey.StartsWith(g.World.Home.Plan, StringComparison.Ordinal);
            OutbreakTimeline.Place home = g.Outbreak.PlaceAt(g.Player.Position.X, g.Player.Position.Z);
            double left = g.Outbreak.TimeOf(OutbreakTimeline.HourOf(home, DistrictStage.Evacuation)) / HourSeconds(g);
            Assert.Less(left, -14 * 24, "Everybody left weeks ago");
            ChunkContent c = g.World.Layout.EnsureChunk(WorldLayout.ChunkOf(g.Player.Position.X), WorldLayout.ChunkOf(g.Player.Position.Z));
            foreach (PropPlacement b in c.Blocks.Where(b => BuildingPlans.IsCityBlock(b.Kind)).Take(12)) g.City.SeedFloors(BuildingPlans.PlaceCityBlock(b), 0, 1);
            List<double> dates = FoodDates(g, Found);
            Assert.Greater(dates.Count, 5);
            Assert.Less(dates.Max(), -14 * 24.0, "No fridge holds yesterday's bread");
            Assert.IsTrue(dates.Any(d => Math.Abs(d - left) < 1e-6));
            Assert.AreEqual(g.World.Clock.GameHours, ItemClock.Now, 1e-9, "What is made now is dated now");

            CollectionAssert.IsSubsetOf(dates, FoodDates(Reload(g), Found), "The dates stay in the save");
        }

        [Test]
        public void FoodStaysFreshWherePeopleStillLive()
        {
            GameSession g = Start(OutbreakMode.FirstDays);
            Vec3 at = g.Player.Position;
            OutbreakTimeline.Place here = g.Outbreak.PlaceAt(at.X, at.Z);
            foreach (string kind in new[] { "kitchen", "display" }) Assert.IsTrue(g.UseFitting(kind, "calm:" + kind, at, out _).Ok);
            Assert.AreEqual(g.World.Clock.GameHours, g.LootDate(at), 1e-9);
            At(g, here.FallsAt + 30);
            Assert.AreEqual(g.World.Clock.GameHours - 30 - OutbreakTimeline.EvacuationLead, g.LootDate(at), 0.1, "It has lain there since they were told to leave");
            OutbreakTimeline.Place safe = g.Outbreak.Places.First(p => p.HoldsOut);
            Assert.AreEqual(g.World.Clock.GameHours, g.LootDate(safe.Center), 1e-9);
        }

        [Test]
        public void TheSurvivorIsToldOnlyWhatTheyCanKnow()
        {
            GameSession g = Start(OutbreakMode.FirstDays);
            Assert.AreEqual("gullhaven", g.Outbreak.PlaceAt(g.Player.Position.X, g.Player.Position.Z).Id);
            var told = new List<string>();
            var changed = new List<DistrictStageChanged>();
            using (g.Events.Subscribe<Notification>(n => told.Add(n.Message)))
            using (g.Events.Subscribe<DistrictStageChanged>(e => changed.Add(e)))
            {
                OutbreakTimeline.Place city = g.Outbreak.Find("northbridge");
                At(g, city.FallsAt + .5);
                Assert.IsTrue(changed.Any(e => e.PlaceId == "northbridge" && e.To == DistrictStage.Falling));
                Assert.IsFalse(told.Any(t => t.Contains("Northbridge")), "Nobody told them, and they have no radio");
                Assert.IsFalse(g.World.Outbreak.Known.ContainsKey("northbridge"));

                // With a radio on, the next stage is heard.
                CarryRadio(g);
                Assert.IsTrue(g.HearsBroadcast());
                At(g, city.FallsAt + OutbreakTimeline.FallingHours + .5);
                Assert.IsTrue(told.Any(t => t.Contains("Northbridge") && t.StartsWith("Radio")));
                Assert.AreEqual(DistrictStage.Fallen, g.World.Outbreak.Known["northbridge"]);

                // Being there tells them the rest.
                Assert.IsFalse(g.World.Outbreak.Known.ContainsKey("cragholm"));
                g.Player.Position = g.World.Layout.Ground(266, 1998);
                TestSupport.Run(g, 1.2f);
                Assert.IsTrue(g.World.Outbreak.Known.ContainsKey("cragholm"));
            }
            Assert.AreEqual(changed.Count, changed.Select(e => e.PlaceId + e.To).Distinct().Count(), "Each stage is announced once");
        }

        [Test]
        public void AJumpOfTwoDaysEqualsWaitingThem()
        {
            GameSession jump = Start(OutbreakMode.FirstDays), wait = Start(OutbreakMode.FirstDays);
            jump.Threats.SpawningEnabled = wait.Threats.SpawningEnabled = false;
            double hours = 48;
            for (int i = 0; i < 96; i++) At(wait, (i + 1) * hours / 96 - .001);
            At(jump, hours - .001);
            Assert.AreEqual(jump.Outbreak.Places.Select(p => jump.Outbreak.StageOf(p, jump.Now)), wait.Outbreak.Places.Select(p => wait.Outbreak.StageOf(p, wait.Now)));
            CollectionAssert.AreEqual(jump.World.Outbreak.Announced, wait.World.Outbreak.Announced);
        }

        [Test]
        public void ASaveInTheMiddleOfTheFallGoesOnTheSame()
        {
            GameSession g = Start(OutbreakMode.FirstDays);
            At(g, g.Outbreak.Find("stanne").FallsAt + 1);
            GameSession copy = Reload(g);
            Assert.AreEqual(Payload(g), Payload(copy));
            Assert.AreEqual(g.World.Outbreak.StartedAt, copy.World.Outbreak.StartedAt);
            CollectionAssert.AreEqual(g.World.Outbreak.Announced, copy.World.Outbreak.Announced);
            CollectionAssert.AreEqual(g.World.Outbreak.Known, copy.World.Outbreak.Known);
            Assert.AreEqual(g.World.Outbreak.IncidentDone, copy.World.Outbreak.IncidentDone);
            var first = new List<string>();
            var second = new List<string>();
            using (g.Events.Subscribe<DistrictStageChanged>(e => first.Add(e.ToString())))
            using (copy.Events.Subscribe<DistrictStageChanged>(e => second.Add(e.ToString())))
            {
                At(g, g.Outbreak.Find("northbridge").FallsAt + 1);
                At(copy, copy.Outbreak.Find("northbridge").FallsAt + 1);
            }
            Assert.IsNotEmpty(first);
            CollectionAssert.AreEqual(first, second);
        }

        [Test]
        public void TheFirstInfectedComeWithAWarningAndOutOfReach()
        {
            GameSession g = Start(OutbreakMode.FirstDays);
            g.Threats.SpawningEnabled = false;
            At(g, 8 + .1);
            Assert.IsFalse(g.World.Outbreak.IncidentDone, "Nothing comes while spawning is off");
            g.Threats.SpawningEnabled = true;
            var before = new HashSet<EntityId>(g.World.Zombies.Keys);
            var told = new List<string>();
            var heard = new List<StreetSound>();
            using (g.Events.Subscribe<Notification>(n => told.Add(n.Message)))
            using (g.Events.Subscribe<StreetSound>(heard.Add))
                for (int i = 0; i < 40 && !g.World.Outbreak.IncidentDone; i++) TestSupport.Run(g, 1);
            Assert.IsTrue(g.World.Outbreak.IncidentDone);
            var came = g.World.Zombies.Values.Where(z => !before.Contains(z.Id) && Vec3.DistanceXZ(z.Home, heard[0].At) < 4).ToList();
            Assert.AreEqual(2, came.Count);
            foreach (var z in came) Assert.Greater(Vec3.DistanceXZ(z.Home, g.Player.Position), 40);
            Assert.IsTrue(told.Any(t => t.StartsWith("Someone is screaming")));
            Assert.AreEqual(StreetSound.Scream, heard[0].Clip);
            Assert.IsTrue(Reload(g).World.Outbreak.IncidentDone);
        }

        [Test]
        public void CreativeToolsMoveTheFallAndRefuseWithAReason()
        {
            GameSession g = Start(OutbreakMode.Off);
            Assert.AreEqual("locked", g.Creative.StartOutbreak(OutbreakMode.FirstDays).Code);
            g.Creative.EnableDeveloperTools();
            Assert.AreEqual("none", g.Creative.NextOutbreakStageHere().Code);
            Assert.IsTrue(g.Creative.StartOutbreak(OutbreakMode.FirstDays).Ok);
            Assert.AreEqual("running", g.Creative.StartOutbreak(OutbreakMode.WeeksLater).Code);
            OutbreakTimeline.Place here = g.Outbreak.Find("gullhaven");
            for (DistrictStage s = g.Outbreak.StageOf(here, g.Now) + 1; s <= DistrictStage.Fallen; s++)
            {
                OpResult r = g.Creative.NextOutbreakStageHere();
                Assert.IsTrue(r.Ok, r.Message);
                Assert.AreEqual(s, g.Outbreak.StageOf(here, g.Now));
                Assert.AreEqual(s, g.World.Outbreak.Known["gullhaven"], "They are standing in it");
            }
            Assert.AreEqual("fallen", g.Creative.NextOutbreakStageHere().Code);
            Assert.AreEqual("range", g.Creative.SetOutbreakDay(0).Code);
            Assert.IsTrue(g.Creative.SetOutbreakDay(1).Ok);
            Assert.AreEqual(DistrictStage.Calm, g.Outbreak.StageOf(here, g.Now));
            Assert.IsTrue(g.Creative.SetOutbreakDay(9).Ok);
            Assert.IsNull(g.Outbreak.NextFall(g.Now));
            Assert.AreEqual(DistrictStage.Fallen, Reload(g).Outbreak.StageOf(here, g.Now));
        }

        [Test]
        public void PaceStretchesTheWeek()
        {
            GameSession slow = Start(OutbreakMode.FirstDays, pace: .5f), fast = Start(OutbreakMode.FirstDays, pace: 2f);
            OutbreakTimeline.Place city = slow.Outbreak.Find("northbridge");
            double hour = HourSeconds(slow);
            Assert.AreEqual(city.FallsAt * 2 * hour, slow.Outbreak.TimeOf(city.FallsAt) - slow.World.Outbreak.StartedAt, 1);
            Assert.AreEqual(city.FallsAt / 2 * hour, fast.Outbreak.TimeOf(city.FallsAt) - fast.World.Outbreak.StartedAt, 1);
        }

        [Test]
        public void DatesReadLikeATimetable()
        {
            GameSession g = Start(OutbreakMode.FirstDays);
            Assert.AreEqual("day 1 at 07:10", g.Outbreak.When(0));
            Assert.AreEqual("day 2 at 18:00", g.Outbreak.When((1 + .75 - .3) * g.World.Clock.DayLengthSeconds));
            Assert.AreEqual("18:00", g.Outbreak.Hour((1 + .75 - .3) * g.World.Clock.DayLengthSeconds));
            Assert.AreEqual("yesterday", g.Outbreak.When(-.5 * g.World.Clock.DayLengthSeconds));
            Assert.AreEqual("3 weeks ago", g.Outbreak.When(-21 * g.World.Clock.DayLengthSeconds));
        }
    }
}
