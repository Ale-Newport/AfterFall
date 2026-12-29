using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What the living look like: enough of them to fill a street, and the same person from the street to the grave.</summary>
    public sealed class PersonLookTests
    {
        [Test]
        public void EveryBodyComesInEveryTintAndTheFirstThreeAreTheFiguresOfOldGames()
        {
            var all = Enumerable.Range(0, PersonLook.Count).Select(n => (PersonLook.Body(n), PersonLook.Tint(n))).ToList();
            Assert.AreEqual(PersonLook.Bodies * PersonLook.Tints, all.Distinct().Count());
            for (int n = 0; n < PersonLook.Count; n++) Assert.AreEqual(n, PersonLook.Of(PersonLook.Body(n), PersonLook.Tint(n)));
            for (int n = 0; n < 3; n++)
            {
                Assert.AreEqual(n, PersonLook.Body(n));
                Assert.AreEqual(n, PersonLook.Tint(n));
                Assert.AreEqual(n != 1, PersonLook.Female(n));
            }
            Assert.GreaterOrEqual(Enumerable.Range(0, PersonLook.Bodies).Count(b => !PersonLook.Female(b)), 3, "Not every man is the same man");
        }

        [Test]
        public void WhatIsKeptOfSomebodySaysWhoTheyWere()
        {
            Assert.AreEqual(33, PersonLook.Read("survivor:street:3:4:5#33"));
            Assert.AreEqual(17, PersonLook.Read("driver:4:17#17"));
            Assert.AreEqual(2, PersonLook.Read("settler#2"), "A body from before there were more");
            Assert.AreEqual(1, PersonLook.Read("driver:4:17"), "By the paint of the car, as it was");
            Assert.AreEqual(PersonLook.OfOldKey("survivor:street:3:4:5", 0), PersonLook.Read("survivor:street:3:4:5"));
            Assert.That(PersonLook.Read("survivor:street:3:4:5"), Is.InRange(0, 2));
            foreach (string odd in new[] { "", "#", "x#", "x#many", "driver:", "driver::" }) Assert.That(PersonLook.Read(odd), Is.InRange(0, PersonLook.Count - 1), odd);
        }

        [Test]
        public void SomebodyNewLooksAsTheirNameSaysAndUnlikeThoseAround()
        {
            var around = new List<int>();
            for (int i = 0; i < 3; i++) around.Add(PersonLook.Choose("man:" + i, false, around));
            Assert.IsFalse(around.Any(PersonLook.Female));
            Assert.AreEqual(3, around.Select(PersonLook.Body).Distinct().Count(), "Three men, three faces");
            for (int i = 0; i < 12; i++) around.Add(PersonLook.Choose("more:" + i, false, around));
            Assert.AreEqual(15, around.Distinct().Count(), "No two alike while there is another left");
            Assert.AreEqual(PersonLook.Choose("someone", null, around), PersonLook.Choose("someone", null, around));
            Assert.IsTrue(Enumerable.Range(0, 200).All(i => PersonLook.Female(PersonLook.Choose("w" + i, true, new List<int>()))));
            Assert.AreEqual(PersonLook.Count, Enumerable.Range(0, 2000).Select(i => PersonLook.Choose("k" + i, null, new List<int>())).Distinct().Count());
        }

        /// <summary>The two suits that two bodies share come in two shirts, so that a street does not look like a uniform. Nobody whose number was kept from before changes theirs.</summary>
        [Test]
        public void ASuitThatTwoBodiesShareComesInTwoShirtsAndNobodyFromBeforeIsRedressed()
        {
            for (int n = 0; n < PersonLook.Count; n++) Assert.IsFalse(PersonLook.OtherShirt(n), "Number " + n);
            Assert.IsFalse(PersonLook.OtherShirt(PersonLook.Read("survivor:street:3:4:5#33")));
            var dressed = new HashSet<int>();
            foreach (int look in Enumerable.Range(0, 2000).Select(i => PersonLook.Choose("k" + i, null, new List<int>())).Concat(Enumerable.Range(0, 300).Select(PersonLook.Driver)).Distinct())
            {
                int usual = PersonLook.Of(PersonLook.Body(look), PersonLook.Tint(look));
                Assert.That(usual, Is.InRange(0, PersonLook.Count - 1));
                Assert.AreEqual(PersonLook.Female(usual), PersonLook.Female(look));
                Assert.AreEqual(PersonLook.OtherShirt(look), look != usual, "The number says nothing else");
                Assert.AreEqual(look, PersonLook.Read("settler#" + look));
                if (PersonLook.OtherShirt(look)) dressed.Add(PersonLook.Body(look));
                Assert.AreEqual(look == usual && look < 3, PersonLook.OfOldGames(look));
            }
            CollectionAssert.AreEquivalent(new[] { 2, 5 }, dressed, "Alone, one of the two bodies has the one shirt and one the other");

            // A crowd: of each of the four bodies as many in the one as in the other.
            var around = new List<int>();
            for (int i = 0; i < 28; i++)
            {
                around.Add(PersonLook.Choose("crowd:" + i, null, around));
                foreach (int body in new[] { 1, 2, 4, 5 })
                    Assert.LessOrEqual(System.Math.Abs(around.Where(n => PersonLook.Body(n) == body).Sum(n => PersonLook.OtherShirt(n) ? 1 : -1)), 1, $"The shirts of body {body} among {i + 1} people");
            }
            CollectionAssert.AreEquivalent(new[] { 1, 2, 4, 5 }, around.Where(PersonLook.OtherShirt).Select(PersonLook.Body).Distinct());
            CollectionAssert.IsSubsetOf(new[] { 1, 2, 4, 5 }, around.Where(n => !PersonLook.OtherShirt(n)).Select(PersonLook.Body).Distinct());
        }

        [Test]
        public void NamesSayWhoIsAWoman()
        {
            Assert.AreEqual(true, SurvivorSeeds.IsWoman("Mara Voss"));
            Assert.AreEqual(false, SurvivorSeeds.IsWoman("Eli Brandt"));
            Assert.AreEqual(null, SurvivorSeeds.IsWoman("Quinn Hale"));
            Assert.AreEqual(null, SurvivorSeeds.IsWoman("Porter at Northbridge"));
            // Whoever is made from a key has the name that the look goes by.
            for (int i = 0; i < 300; i++)
            {
                string key = "survivor:street:test:" + i, name = SurvivorSeeds.Make(9, key, Vec3.Zero, "", "here").Name;
                Assert.AreEqual(name.Substring(0, name.IndexOf(' ')), SurvivorSeeds.FirstNameOf(9, key));
            }
        }

        [Test]
        public void TheFirstTwoLookTheSameInEveryWorld([Values(1, 2)] int version, [Values(1, 20261107)] int seed)
        {
            WorldState w = NewGameFactory.Create(TestSupport.Content, seed, new GameSettings { WorldVersion = version }).World;
            Assert.AreEqual(2, w.Colonists.Values.Single(c => c.Name == "Mara Voss").Outfit);
            Assert.AreEqual(1, w.Colonists.Values.Single(c => c.Name == "Eli Brandt").Outfit);
        }

        [Test]
        public void NeighboursInAStreetDiffer()
        {
            GameSession g = StreetPanicTests.City(out _);
            IReadOnlyList<StreetTraffic.District> all = g.Traffic.Districts;
            Assert.AreEqual(PersonLook.Count, all.Select(d => (PersonLook.Body(d.Outfit), PersonLook.Tint(d.Outfit))).Distinct().Count());
            Assert.That(all.Count(d => PersonLook.Female(d.Outfit)) / (float)all.Count, Is.InRange(.4f, .65f));
            int near = 0, sameFace = 0;
            foreach (StreetTraffic.District d in all)
            {
                StreetTraffic.District next = all.Where(o => o != d).OrderBy(o => Vec3.DistanceXZ(o.A, d.A)).First();
                if (Vec3.DistanceXZ(next.A, d.A) > PersonLook.Together) continue;
                near++;
                Assert.AreNotEqual(d.Outfit, next.Outfit, d.SurvivorKey);
                if (PersonLook.Body(d.Outfit) == PersonLook.Body(next.Outfit)) sameFace++;
                bool? woman = SurvivorSeeds.IsWoman(d.Name);
                if (woman != null) Assert.AreEqual(woman, PersonLook.Female(d.Outfit), d.Name);
            }
            Assert.Greater(near, 500);
            Assert.Less(sameFace, near / 50, "Hardly anybody has the face of whoever stands next to them");

            // A reload changes nobody.
            CollectionAssert.AreEqual(all.Select(d => d.Outfit), OutbreakTests.Reload(g).Traffic.Districts.Select(d => d.Outfit));
        }

        [Test]
        public void CarsBehindOneAnotherHaveDifferentDriversWhoStayTheSameOnFoot()
        {
            for (int slot = 0; slot < 300; slot++)
            {
                Assert.AreNotEqual(PersonLook.Body(PersonLook.Driver(slot)), PersonLook.Body(PersonLook.Driver(slot + 1)), "Slot " + slot);
                Assert.AreEqual(PersonLook.Driver(slot), PersonLook.Read($"driver:3:{slot}{StreetPerson.OutfitMark}{PersonLook.Driver(slot)}"));
            }
            Assert.AreEqual(PersonLook.Count, Enumerable.Range(0, 300).Select(PersonLook.Driver).Distinct().Count());
        }

        [Test]
        public void AWalkerKeepsTheirLookThroughSettlementInfectionDeathAndLoading()
        {
            GameSession g = StreetPanicTests.City(out _);
            StreetTraffic.District one = g.Traffic.Nearby.Where(d => d.OnStreet).OrderBy(d => Vec3.DistanceXZ(d.A, g.Player.Position)).First();
            int look = one.Outfit;
            Assert.AreEqual(look, PersonLook.Read(one.Look));
            g.Player.Position = g.World.Layout.Ground(one.Position.X, one.Position.Z);
            TestSupport.Build(g.World, "bed", g.Player.Position + new Vec3(4, 0, 0));
            if (one.WantsCount > 0) Assert.IsTrue(g.Player.Inventory.TryAdd(one.WantsItem, one.WantsCount));
            OpResult talk = g.RecruitPedestrian(one);
            Assert.IsTrue(talk.Ok, talk.Message);
            ColonistState someone = g.World.Colonists.Values.Single(c => c.SeedKey == one.SurvivorKey);
            Assert.AreEqual(look, someone.Outfit, "At the settlement");
            g = OutbreakTests.Reload(g);
            someone = g.World.Colonists[someone.Id];
            Assert.AreEqual(look, someone.Outfit, "After a load");

            string kept = CorpseRules.LookOf(someone);
            Assert.AreEqual(look, PersonLook.Read(kept), "As a body, or as one of the infected");
            someone.Vitals.Health = 0f;
            g.Colony.Down(someone, "injuries");
            for (int i = 0; i < 60 && !g.World.Corpses.ContainsKey(someone.Id); i++) TestSupport.Run(g, 1, .1);
            Assert.AreEqual(kept, g.World.Corpses[someone.Id].Look);
            Assert.AreEqual(look, PersonLook.Read(OutbreakTests.Reload(g).World.Corpses[someone.Id].Look));
        }

        [Test]
        public void PeopleOfAnOldSaveLookAsTheirNamesSayAndTheNextSaveKeepsIt()
        {
            GameSession g = StreetPanicTests.City(out _);
            Assert.Greater(g.World.Colonists.Count, 3);
            // A settlement of them, all in one place, away from everybody else.
            Vec3 home = g.World.Colonists.Values.First().Position + new Vec3(5000, 0, 0);
            foreach (string name in new[] { "Mara Quill", "Eli Stone", "Vera Pike", "Jonas Reed", "Quinn Hale", "Rosa Lind" }) g.Colony.CreateSurvivor(name, home, null).Recruited = true;
            Dictionary<EntityId, string> names = g.World.Colonists.ToDictionary(c => c.Key, c => c.Value.Name);
            JObject env = SaveSerializer.ParseObject(SaveSerializer.Serialize(g.World, "old", 1));
            foreach (JObject c in env["payload"]["World"]["Colonists"]) Assert.IsTrue(c.Remove("Outfit"));
            env["checksum"] = SaveSerializer.Checksum((JObject)env["payload"]);
            var warnings = new List<string>();
            WorldState old = SaveSerializer.Deserialize(env.ToString(), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            Assert.AreEqual(names.Count, old.Colonists.Count);
            int kept = 0;
            foreach (ColonistState c in old.Colonists.Values)
            {
                Assert.AreEqual(names[c.Id], c.Name, "The same people");
                Assert.AreEqual(SurvivorSeeds.IsWoman(c.Name) ?? PersonLook.Female(c.Outfit), PersonLook.Female(c.Outfit), c.Name);
                if (c.Outfit == PersonLook.OfOldKey(c.SeedKey, c.Id.Value)) kept++;
            }
            Assert.Greater(kept, 0, "Whoever the old figure fits still has it");
            List<int> settled = old.Colonists.Values.Where(c => c.Recruited).Select(c => PersonLook.Body(c.Outfit)).ToList();
            Assert.AreEqual(6, settled.Count);
            Assert.AreEqual(6, settled.Distinct().Count(), "No two of them have one face");
            string a = SaveSerializer.Serialize(old, "new", 1), b = SaveSerializer.Serialize(SaveSerializer.Deserialize(a, TestSupport.Content, null), "new", 1);
            Assert.AreEqual(SaveSerializer.ParseObject(a)["payload"]["World"].ToString(), SaveSerializer.ParseObject(b)["payload"]["World"].ToString());
        }

        /// <summary>The key alone, as the oldest games kept it, of somebody who had the figure of a woman or of a man in them.</summary>
        private static string OldKeyOf(bool woman) => Enumerable.Range(0, 99).Select(i => "survivor:street:1:2:" + i).First(k => PersonLook.Female(PersonLook.Read(k)) == woman);

        [Test]
        public void TheNamedDeadOfAnOldSaveLookAsTheirNamesSayAndNobodyElseChanges()
        {
            GameSession g = StreetPanicTests.City(out _);
            Vec3 at = g.Player.Position + new Vec3(4, 0, 0);
            // Name, what the old game kept of them, and whether it fits.
            var dead = new (string Name, string Look, bool Fits)[]
            {
                ("Mara Quill", "settler#1", false), ("Vera Pike", "settler#1", false), ("Eli Stone", "settler#2", false), ("Jonas Reed", "settler#1", true),
                ("Rosa Lind", "settler#0", true), ("Quinn Hale", "settler#1", true), ("Lena Bell", "survivor:street:3:4:5#1", false), ("Ada Moss", OldKeyOf(false), false), ("", "driver:4:16", true), ("", "survivor:street:7:1:2", true)
            };
            var ids = new List<EntityId>();
            foreach ((string name, string look, bool _) in dead)
            {
                CorpseState body = CorpseRules.Of(g.World.Ids.Allocate(), look, at + new Vec3(ids.Count, 0, 0), 30f * ids.Count, g.World);
                body.Name = name;
                g.World.AddCorpse(body);
                ids.Add(body.Id);
            }
            WorldState now = OutbreakTests.Reload(g).World;
            for (int i = 0; i < dead.Length; i++)
            {
                CorpseState body = now.Corpses[ids[i]];
                Assert.AreEqual(dead[i].Name, body.Name);
                if (dead[i].Fits) Assert.AreEqual(dead[i].Look, body.Look, "Whoever fits their name, or has none, stays");
                else
                {
                    Assert.AreEqual(SurvivorSeeds.IsWoman(body.Name), PersonLook.Female(PersonLook.Read(body.Look)), body.Name);
                    StringAssert.StartsWith(dead[i].Look.Split('#')[0] + "#", body.Look);
                }
            }
            Assert.AreEqual(4, new[] { 0, 1, 4, 6 }.Select(i => PersonLook.Body(PersonLook.Read(now.Corpses[ids[i]].Look))).Distinct().Count(), "Four women, four faces");
            string a = SaveSerializer.Serialize(now, "new", 1), b = SaveSerializer.Serialize(SaveSerializer.Deserialize(a, TestSupport.Content, null), "new", 1);
            Assert.AreEqual(SaveSerializer.ParseObject(a)["payload"]["World"].ToString(), SaveSerializer.ParseObject(b)["payload"]["World"].ToString());
        }
    }
}
