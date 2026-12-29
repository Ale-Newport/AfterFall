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
    /// <summary>What the radio says about the fall, and what the people of the coast say and do as it comes to them.</summary>
    public sealed class OutbreakNewsTests
    {
        private static GameSession Quiet(OutbreakMode mode = OutbreakMode.FirstDays, int seed = 20261107)
        {
            GameSession g = OutbreakTests.Start(mode, seed);
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
            g.World.Outbreak.IncidentDone = true;
            return g;
        }

        [Test]
        public void EveryBulletinIsACompleteSentenceForTheWholeStory()
        {
            var official = new HashSet<string>();
            var ham = new HashSet<string>();
            foreach (int seed in new[] { 1, 77, 20261107 })
            {
                OutbreakTimeline t = Quiet(OutbreakMode.FirstDays, seed).Outbreak;
                for (long slot = 0; slot < 600; slot++)
                    foreach (bool radio in new[] { false, true })
                    {
                        Bulletin b = Bulletins.Read(t, seed, slot, radio);
                        Assert.IsNotEmpty(b.Text);
                        Assert.IsFalse(b.Text.Contains("{") || b.Text.Contains("}"), b.Text);
                        Assert.Less(b.Text.Length, 170, b.Text);
                        StringAssert.IsMatch("[.\"?]$", b.Text);
                        Assert.AreEqual(b.Text, Bulletins.Read(t, seed, slot, radio).Text, "The same in every session");
                        foreach (string id in b.About) Assert.IsNotNull(t.Find(id));
                        (b.Survivor ? ham : official).Add(b.Text);
                    }
            }
            Assert.Greater(official.Count, 60);
            Assert.Greater(ham.Count, 30);
        }

        [Test]
        public void TheAuthoritiesAreRightMostOfTheTimeAndNeverNameAnHourThatHasPassed()
        {
            int right = 0, wrong = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                GameSession g = Quiet(OutbreakMode.FirstDays, seed);
                OutbreakTimeline t = g.Outbreak;
                double hour = g.World.Clock.SecondsPerGameHour;
                for (long slot = 0; slot < 60; slot++)
                {
                    Bulletin b = Bulletins.Read(t, seed, slot, false);
                    if (!b.Text.StartsWith("Evacuation order") && !b.Text.Contains("is being evacuated")) continue;
                    double at = g.World.Outbreak.StartedAt + slot * hour / 2;
                    OutbreakTimeline.Place place = t.Find(b.About.Single());
                    Assert.Greater(place.FallsAt, t.Hours(at), "Nobody is told to leave a place that has fallen");
                    if (b.Text.Contains(t.Hour(t.TimeOf(place.FallsAt)))) right++;
                    else wrong++;
                }
            }
            Assert.Greater(right, 20);
            Assert.That(wrong / (float)(right + wrong), Is.InRange(.05f, .4f), $"{wrong} of {right + wrong}");
        }

        [Test]
        public void ADeadStationReportsNoMorePlaces()
        {
            GameSession g = Quiet();
            g.World.Settings.SurvivalDrain = 0;
            // One whose battery does not run down with the days this test skips.
            Assert.IsTrue(g.Player.Inventory.TryAdd("radio", 1));
            Assert.IsTrue(g.ToggleRadio(Enumerable.Range(0, g.Player.Inventory.SlotCount).First(n => g.Player.Inventory.GetSlot(n).ItemId == "radio")).Ok);
            double silence = g.Outbreak.Find("northbridge").FallsAt + Bulletins.LoopHours;
            int before = 0, after = 0, changes = 0;
            g.Events.Subscribe<Afterfall.Domain.Events.Notification>(n =>
            {
                if (!n.Message.StartsWith("Radio: ")) return;
                if (g.Outbreak.Hours(g.Now) < silence) before++;
                else after++;
            });
            g.Events.Subscribe<DistrictStageChanged>(_ => changes += g.Outbreak.Hours(g.Now) >= silence ? 1 : 0);
            for (double h = 2; h < 142; h += 2) OutbreakTests.At(g, h);
            Assert.IsTrue(g.HearsBroadcast(), "The radio is still on");
            Assert.Greater(before, 20);
            Assert.Greater(changes, 0, "The last villages fall after the station has gone");
            Assert.AreEqual(0, after);
        }

        [Test]
        public void OnlyALitRadioTellsTheNewsAndNothingIsHeardTwice()
        {
            GameSession g = Quiet();
            var heard = new List<string>();
            using (g.Events.Subscribe<BulletinHeard>(e => heard.Add(e.Bulletin.Text)))
            {
                TestSupport.Run(g, 3);
                Assert.IsEmpty(heard, "No radio, no news");
                OutbreakTests.CarryRadio(g);
                TestSupport.Run(g, 3);
                Assert.AreEqual(1, heard.Count, "Switching on brings what is on the air now");
                TestSupport.Run(g, 20);
                Assert.AreEqual(1, heard.Count);
                OutbreakTests.At(g, 4.02);
                Assert.AreEqual(2, heard.Count);
                Assert.AreEqual(2, g.World.Outbreak.Radio.Count);
                StringAssert.AreEqualIgnoringCase(heard[1], g.World.Outbreak.Radio[1].Text);
            }
            GameSession copy = OutbreakTests.Reload(g);
            int again = 0;
            using (copy.Events.Subscribe<BulletinHeard>(_ => again++))
            {
                TestSupport.Run(copy, 5);
                Assert.AreEqual(0, again, "Not again after a reload");
                Assert.AreEqual(2, copy.World.Outbreak.Radio.Count);
                for (int i = 0; i < 14; i++) OutbreakTests.At(copy, 6.02 + 2 * i);
                Assert.GreaterOrEqual(again, 14);
                Assert.AreEqual(OutbreakState.LogSize, copy.World.Outbreak.Radio.Count, "The log keeps the last ten");
            }
        }

        [Test]
        public void TheStationGoesQuietInTheEndButHamRadiosDoNot()
        {
            GameSession g = Quiet(OutbreakMode.WeeksLater);
            long slot = Bulletins.SlotAt(g.Outbreak, g.Now);
            Assert.IsTrue(Bulletins.Read(g.Outbreak, g.World.Seed, slot, false).Silence);
            var ham = Enumerable.Range(0, 60).Select(i => Bulletins.Read(g.Outbreak, g.World.Seed, slot + i, true)).ToList();
            Assert.IsTrue(ham.All(b => b.Survivor && !b.Silence));
            Assert.IsTrue(ham.Any(b => b.Text.Contains("is still standing")));
            Assert.IsFalse(ham.Any(b => b.Text.Contains("go before")), "Nowhere is left to fall");
            Assert.Greater(Bulletins.Latest(g.Outbreak, g.Now, true), Bulletins.Latest(g.Outbreak, g.Now, false) - 1);
        }

        [Test]
        public void EveryStoryIsACleanSentenceAtEveryStage()
        {
            string[] trades = { "a builder", "a nurse" };
            string[] items = { "", "canned_food", "water_bottle", "bandage", "medkit", "snack_bar" };
            for (DistrictStage stage = DistrictStage.Calm; stage <= DistrictStage.Fallen; stage++)
                for (int who = 0; who < 40; who++)
                    foreach (string item in items)
                        foreach (string place in new[] { "St. Anne", "Northbridge" })
                        {
                            string key = (who % 2 == 0 ? "survivor:market:" : "survivor:ward:") + who;
                            StreetStories.Terms t = StreetStories.Of(5, key, trades[who % 2], stage, place, "The old story.", item, item == "" ? 0 : 2);
                            Assert.IsFalse(t.Story.Contains("{") || t.Story.Contains("  ") || t.Story.Contains(".."), t.Story);
                            StringAssert.IsMatch("[.?]$", t.Story);
                            Assert.AreEqual(stage == DistrictStage.Calm && item == "", t.Settled);
                            if (stage == DistrictStage.Evacuation || stage == DistrictStage.Falling) Assert.IsEmpty(t.Item, "A bed is all they want");
                            else Assert.AreEqual(item, t.Item);
                            if (stage == DistrictStage.Fallen) Assert.AreEqual("The old story.", t.Story);
                            if (place == "St. Anne") Assert.IsFalse(t.Story.Contains("heard about St. Anne"));
                        }
        }

        [Test]
        public void ThePorterAtAStopIsAPorterAndWaitsForNoBusOnceTheCityHasFallen()
        {
            for (DistrictStage stage = DistrictStage.Calm; stage <= DistrictStage.Fallen; stage++)
                for (int stop = 0; stop < 40; stop++)
                    foreach (int count in new[] { 1, 2 })
                    {
                        StreetStories.Terms t = StreetStories.Of(5, "bus:" + stop + ":porter", "a builder", stage, "Northbridge", "Keeping the coastal route open.", "bandage", count);
                        Assert.IsFalse(t.Story.Contains("builder") || t.Story.Contains("route open"), t.Story);
                        StringAssert.IsMatch("[.?]$", t.Story);
                        if (t.Item.Length == 0) continue;
                        Assert.AreEqual("bandage", t.Item);
                        Assert.AreEqual(count, t.Count);
                        StringAssert.Contains(count == 1 ? "One bandage," : "Two bandages,", t.Story);
                    }
            // And one of those the coast really has.
            GameSession g = Quiet(OutbreakMode.WeeksLater);
            Vec3 stopAt = ((BasinWorld)g.World.Layout.Chunks).Lines.Where(l => l.From.Mode == "Bus").Select(l => l.From.Position).First(p => g.Outbreak.PlaceAt(p.X, p.Z).Id == "northbridge");
            ChunkContent c = g.World.Layout.EnsureChunk(WorldLayout.ChunkOf(stopAt.X), WorldLayout.ChunkOf(stopAt.Z));
            SurvivorSeed porter = c.Survivors.First(s => s.Key.EndsWith(":porter"));
            Assert.AreEqual(1, porter.WantsCount);
        }

        [Test]
        public void TheOldStoriesReadProperly()
        {
            GameSession g = Quiet(OutbreakMode.Off);
            var stories = new HashSet<string>();
            for (int x = 1000; x <= 1600; x += 128)
                for (int z = 6800; z <= 7200; z += 128)
                    foreach (SurvivorSeed s in g.World.Layout.EnsureChunk(WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z)).Survivors) stories.Add(s.Story);
            Assert.Greater(stories.Count, 20);
            foreach (string s in stories)
                foreach (string broken in new[] { "MarketHall", "TownHall", "FireStation", "PoliceStation", "books stall", "waiting at the crossing", "walking the avenues", " on in ", " on on ", " on near " })
                    Assert.IsFalse(s.Contains(broken), s);
            foreach (string where in new[] { "on the coast", "in Ashford", "at Miller Farm" })
                for (int i = 0; i < 40; i++)
                {
                    string s = SurvivorSeeds.Make(i, "k" + i, default, "", where).Story;
                    Assert.IsFalse(s.Contains(" on on ") || s.Contains(" on in ") || s.Contains(" on at "), s);
                }
        }

        [Test]
        public void OnACalmMorningPeopleStayUnlessGivenWhatTheyNeedAndLaterTheyJoinReadily()
        {
            GameSession g = Quiet();
            ColonistState someone = g.World.Colonists.Values.Where(c => !c.Recruited && c.SeedKey.Length > 0).OrderBy(c => c.Id.Value).First();
            someone.WantsItem = "";
            someone.WantsCount = 0;
            g.Player.Position = someone.Position;
            OpResult no = g.Recruit(someone.Id);
            Assert.AreEqual("settled", no.Code, no.Message);
            StringAssert.StartsWith(someone.Name + ": \"", no.Message);
            someone.WantsItem = "canned_food";
            someone.WantsCount = 2;
            StringAssert.Contains("Two cans of food", g.Recruit(someone.Id).Message);

            OutbreakTimeline.Place place = g.Outbreak.PlaceAt(someone.Position.X, someone.Position.Z);
            g.World.Clock.Advance(g.Outbreak.TimeOf(place.FallsAt + 1) - g.Now);
            Assert.AreEqual("no_bed", g.Recruit(someone.Id).Code, "Now a bed is all they ask for");
            Assert.AreEqual("", g.Colony.TermsOf(someone).Item);
            someone.Recruited = true;
            g.World.Clock.Advance(20 * g.World.Clock.SecondsPerGameHour);
            g.Player.Position = g.World.Layout.Ground(someone.Position.X + 300, someone.Position.Z);
            TestSupport.Run(g, 3);
            Assert.IsTrue(g.World.Colonists.ContainsKey(someone.Id), "Nothing happens to someone who joined");
        }

        [Test]
        public void ThoseLeftBehindMeetTheirFateOutOfSightAndOnlyOnce()
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.FirstDays), new Vec3(1465, 0, 7060));
            List<ColonistState> before = g.World.Colonists.Values.Where(c => !c.Recruited && Vec3.DistanceXZ(c.Position, g.Player.Position) < 400).ToList();
            Assert.Greater(before.Count, 15);
            Vec3 here = g.Player.Position;
            // The city falls with the survivor in the middle of it: the people around them are still there.
            g.World.Clock.Advance(g.Outbreak.TimeOf(60) - g.Now);
            TestSupport.Run(g, 3, .25);
            Assert.IsTrue(before.Where(c => Vec3.DistanceXZ(c.Position, here) < 140).All(c => g.World.Colonists.ContainsKey(c.Id)), "Nobody vanishes nearby");
            // Then the survivor goes away for a while.
            g.Player.Position = g.World.Layout.Ground(here.X, here.Z - 1500);
            TestSupport.Run(g, 3, .25);
            int left = before.Count(c => g.World.Colonists.ContainsKey(c.Id));
            Assert.That(left, Is.InRange(1, before.Count / 2), $"{left} of {before.Count} are left");
            Assert.AreEqual(before.Count - left, before.Count(c => g.World.Outbreak.Gone.Contains(c.SeedKey)));

            GameSession copy = OutbreakTests.Reload(g);
            copy.Threats.SpawningEnabled = false;
            copy.Player.Position = here;
            TestSupport.Run(copy, 3, .25);
            foreach (ColonistState c in before)
                Assert.AreEqual(g.World.Colonists.ContainsKey(c.Id), copy.World.Colonists.Values.Any(o => o.SeedKey == c.SeedKey), c.SeedKey);
            // The ones who turned are met again in their own clothes.
            Assert.Greater(copy.World.Outbreak.Restless.Count, 0);
            string who = copy.World.Outbreak.Restless.Keys.First();
            Vec3 there = copy.World.Outbreak.Restless[who];
            copy.Threats.SpawningEnabled = true;
            copy.World.Zombies.Clear();
            copy.Player.Position = copy.World.Layout.Ground(there.X, there.Z - 100);
            TestSupport.Run(copy, 8, .25);
            Assert.IsTrue(copy.World.Zombies.Values.Any(z => z.Look.StartsWith("survivor:")), "Someone they knew");
        }
    }
}
