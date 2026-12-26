using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Going through the pockets of the dead.</summary>
    public class CorpseSearchTests
    {
        private static CorpseState Beside(GameSession s, string place = "town", string kind = "wanderer", string look = "")
        {
            CorpseState c = CorpseTests.Body(s, 1f, 1, kind);
            c.Place = place;
            c.Look = look;
            return c;
        }

        private static OpResult Search(GameSession s, EntityId id, double seconds)
        {
            OpResult r = OpResult.Success();
            for (double t = 0; t < seconds && r.Ok; t += 0.25) r = s.SearchBody(id, 0.25);
            return r;
        }

        private static List<string> Found(CorpseState c)
        {
            var list = new List<string>();
            for (int i = 0; i < c.Contents.SlotCount; i++)
                if (!c.Contents.GetSlot(i).IsEmpty) list.Add(c.Contents.GetSlot(i).ItemId + "×" + c.Contents.GetSlot(i).Quantity);
            return list;
        }

        [Test]
        public void SearchingABody_TakesHoldingOn_AndThenItsPocketsAreAContainer()
        {
            GameSession s = CorpseTests.Session(9201);
            s.World.Settings.TimedLooting = true;
            CorpseState c = Beside(s, "medical", look: "somebody");
            Assert.IsTrue(Search(s, c.Id, CorpseRules.SearchSeconds - 0.5).Ok);
            Assert.IsNull(c.Contents, "not known before the work is done");
            Assert.Greater(s.SearchedBody01(c.Id), 0.5f);
            Assert.IsTrue(Search(s, c.Id, 0.6).Ok);
            Assert.IsTrue(c.Searched);
            Assert.IsFalse(s.Unsearched(c.Contents.Id));
            Assert.IsTrue(s.CanAccess(c.Contents.Id, out string why), why);

            // What is in them moves like out of any container.
            c.Contents.ClearAll();
            c.Contents.AddUpTo("bandage", 2);
            int had = s.Player.Inventory.Count("bandage");
            Assert.IsTrue(s.LootAll(c.Contents.Id).Ok);
            TestSupport.Run(s, 6, 0.1);
            Assert.AreEqual(had + 2, s.Player.Inventory.Count("bandage"));
            Assert.IsTrue(s.World.Corpses.ContainsKey(c.Id), "an empty body stays where it is");

            s.Player.Position += new Vec3(-20f, 0f, 0f);
            Assert.IsFalse(s.CanAccess(c.Contents.Id, out _));
            Assert.AreEqual("too_far", s.SearchBody(c.Id, 1).Code);
        }

        /// <summary>How many of a thing there are anywhere the survivor can still get at them.</summary>
        private static int Left(GameSession s, string item) =>
            s.Player.Inventory.Count(item) + s.World.Drops.Values.Sum(d => d.Contents.Count(item)) + s.World.Corpses.Values.Sum(c => c.Contents?.Count(item) ?? 0);

        [TestCase(false)]
        [TestCase(true)]
        public void NothingOfTheSurvivorsGoesWithABodyThatIsClearedAway(bool timed)
        {
            GameSession s = CorpseTests.Session(9206);
            s.World.Settings.TimedLooting = timed;
            CorpseState c = CorpseTests.Body(s, 1f, CorpseRules.KeepHours - 1.5);
            Search(s, c.Id, CorpseRules.SearchSeconds + 0.3);
            c.Contents.ClearAll();
            Inventory bag = s.Player.Inventory;
            bag.AddUpTo("canned_food", 6);
            int slot = Enumerable.Range(0, bag.SlotCount).First(i => bag.GetSlot(i).ItemId == "canned_food"), had = Left(s, "canned_food");
            Assert.GreaterOrEqual(had, 6);
            OpResult put = s.Loot(bag.Id, slot, c.Contents.Id, 6);
            TestSupport.Run(s, 12, 0.1);
            s.Player.Position += new Vec3(-45f, 0f, 0f);
            TestSupport.Run(s, 2.0 * s.World.Clock.SecondsPerGameHour, 0.25);
            Assert.IsFalse(s.World.Corpses.ContainsKey(c.Id), "it has lain there long enough");
            Assert.AreEqual(had, Left(s, "canned_food"));
            Assert.AreEqual("body", put.Code, "and the survivor is told why");
            StringAssert.Contains("ground", put.Message);
        }

        [Test]
        public void LettingGo_StartsTheSearchOver()
        {
            GameSession s = CorpseTests.Session(9202);
            s.World.Settings.TimedLooting = true;
            CorpseState c = Beside(s);
            Search(s, c.Id, CorpseRules.SearchSeconds - 0.5);
            TestSupport.Run(s, 2, 0.1);
            Assert.AreEqual(0f, s.SearchedBody01(c.Id));
            Search(s, c.Id, 1);
            Assert.IsFalse(c.Searched);
        }

        [Test]
        public void ThePocketsAreRolledOnce_WhicheverWayTheyAreOpened_AndTheSameAfterAReload()
        {
            GameSession s = CorpseTests.Session(9203);
            s.World.Settings.TimedLooting = true;
            CorpseState c = Beside(s, "medical", look: "somebody");
            GameSession t = CorpseTests.Reload(s);
            CorpseState d = t.World.Corpses[c.Id];
            Search(s, c.Id, CorpseRules.SearchSeconds + 0.3);

            // The window of everything around the survivor looks through them in its own time.
            Assert.IsTrue(t.ReachBody(d.Id, out Inventory pockets).Ok);
            Assert.IsTrue(t.Unsearched(pockets.Id));
            Assert.AreEqual("unsearched", t.LootAll(pockets.Id).Code);
            Assert.IsTrue(t.OpenStore(pockets.Id).Ok);
            TestSupport.Run(t, 12, 0.1);
            Assert.IsFalse(t.Unsearched(pockets.Id));
            CollectionAssert.AreEqual(Found(c), Found(d));

            GameSession u = CorpseTests.Reload(s);
            CollectionAssert.AreEqual(Found(c), Found(u.World.Corpses[c.Id]));
            Assert.IsTrue(u.World.Corpses[c.Id].Searched);
            Assert.IsTrue(u.CanAccess(u.World.Corpses[c.Id].Contents.Id, out _));
            Assert.AreEqual(CorpseTests.Payload(s), CorpseTests.Payload(u));
        }

        [Test]
        public void WhatIsOnThem_FitsWhoTheyWereAndWhereTheyDied_AndIsLittle()
        {
            GameSession s = CorpseTests.Session(9204);
            double town = Average(s, "town", ""), ward = Average(s, "medical", ""), caught = Average(s, "town", "somebody");
            Assert.That(town, Is.InRange(0.4, 1.6), "stacks on an infected in the street");
            Assert.Greater(ward, town);
            Assert.Greater(caught, town + 1.0, "somebody only just caught still has their belongings");
            Assert.Less(caught, 5.0);
            foreach (string place in new[] { "medical", "service", "office", "work", "shop", "farm", "wild" }) Assert.IsTrue(TestSupport.Content.LootTables.ContainsKey("body_" + place), place);
            Assert.Greater(Finds(s, "medical", "bandage"), Finds(s, "town", "bandage") + 5);
            Assert.Greater(Finds(s, "farm", "twine"), 5);
        }

        private static List<List<string>> Many(GameSession s, string place, string look)
        {
            var all = new List<List<string>>();
            for (int i = 0; i < 120; i++)
            {
                var c = new CorpseState { Id = new EntityId(500000 + i), Kind = "wanderer", Place = place, Look = look };
                c.Contents = new Inventory(new EntityId(600000 + i), s.Content.Items, CorpseLoot.Slots);
                CorpseLoot.Fill(s.Content, c.Contents, c, s.World.Seed, 1f);
                all.Add(Found(c));
            }
            return all;
        }

        private static double Average(GameSession s, string place, string look) => Many(s, place, look).Average(l => l.Count);

        private static int Finds(GameSession s, string place, string item) => Many(s, place, "").Count(l => l.Any(x => x.StartsWith(item + "×")));

        [Test]
        public void TheLyingDead_WeighOnTheNerves_AsLongAsTheyLieThere()
        {
            GameSession s = CorpseTests.Session(9205);
            s.World.Settings.Nerves = true;
            s.Player.EnsureCondition();
            CorpseTests.Body(s, 4f);
            TestSupport.Run(s, 1.5, 0.1);
            Assert.IsTrue(s.Player.Condition.NearBodies);
            float before = s.Player.Condition.Stress;
            CorpseState c = Beside(s);
            Search(s, c.Id, CorpseRules.SearchSeconds + 0.3);
            Assert.Greater(s.Player.Condition.Stress, before);
        }
    }
}
