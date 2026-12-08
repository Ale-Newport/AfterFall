using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Comforts: games, toys, tableware, decorations and things to wash with kept in a settlement's storage cheer its
    /// colonists, each kind once. Also the household odds and ends that gained another use: money and pinecones burn,
    /// a magnifying glass inspects, a T-square measures, a magnesium block lights fires.
    /// </summary>
    public sealed class ComfortTests
    {
        private static GameSession Home(out ColonistState c, out Structure crate)
        {
            GameSession s = TestSupport.NewSession(7070);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            c = s.World.Colonists.Values.First();
            c.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            return s;
        }

        private static float Points(ColonistState c, string reason) => c.MoraleReasons.Where(m => m.Reason == reason).Sum(m => m.Points);

        [Test]
        public void Rules_EachComfortKind_AddsItsPointsOnce()
        {
            var c = new ColonistState { Name = "Test" };
            c.Vitals.Hunger = 50f;
            c.Vitals.Thirst = 50f;
            c.Vitals.Warmth = 50f;
            var plain = new MoraleCircumstances { HasBed = true, Companions = 1, StoredFood = 5 };
            float without = MoraleRules.Target(c, plain, 0, null);
            var reasons = new List<(string Reason, float Points)>();
            var cheered = plain;
            cheered.Comforts = new HashSet<string> { "games", "hygiene", "toys" };
            float with = MoraleRules.Target(c, cheered, 0, reasons);
            Assert.AreEqual(without + 3f + 3f + 1f, with, 0.01f);
            Assert.AreEqual(1, reasons.Count(r => r.Reason == "games for the evenings"));
            Assert.AreEqual(37, ComfortStats.Kinds.Length);
            Assert.IsNull(ComfortStats.KindOf("jewellery"));
        }

        [Test]
        public void ComfortsInTheCrate_CheerTheColonist_EachKindOnce_AndNotFromTheBackpack()
        {
            GameSession s = Home(out ColonistState c, out Structure crate);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(0f, Points(c, "games for the evenings"));

            s.Player.Inventory.TryAdd("card_deck", 1);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(0f, Points(c, "games for the evenings"), "a deck in the survivor's backpack is not the settlement's");

            crate.Storage.TryAdd("card_deck", 2);
            crate.Storage.TryAdd("dice", 1);
            crate.Storage.TryAdd("toothbrush", 1);
            crate.Storage.TryAdd("plate", 1);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(3f, Points(c, "games for the evenings"), "two decks and dice are one kind: games");
            Assert.AreEqual(3f, Points(c, "things to wash and groom with"));
            Assert.AreEqual(2f, Points(c, "plates and cutlery"));

            crate.Storage.ClearAll();
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(0f, Points(c, "games for the evenings"), "taken away, they are missed");
        }

        [Test]
        public void TheCatalogue_HasEveryComfortKind_AndOnlyKnownKinds()
        {
            ContentDatabase db = TestSupport.Content;
            var kinds = new Dictionary<string, int>();
            foreach (ItemDefinition d in db.Items.All)
            {
                // Furniture cheers set down rather than stored: its kind comes from what the piece is.
                string kind = d.Comfort?.Kind ?? (d.Furniture != null ? FurnitureRules.ComfortOf(d.Furniture) : null);
                if (kind == null) continue;
                Assert.IsNotNull(ComfortStats.KindOf(kind), d.Id);
                kinds[kind] = kinds.TryGetValue(kind, out int n) ? n + 1 : 1;
            }
            // Kept animals cheer from the pasture, not from an item (LivestockTests): a bow tie makes one a prize.
            kinds[LivestockRules.Comforts.Animals] = 1;
            if (db.Items.All.Any(d => d.Animal?.Use == AnimalSupplyStats.Dress)) kinds[LivestockRules.Comforts.PrizeAnimal] = 1;
            foreach (ComfortKind k in ComfortStats.Kinds) Assert.Greater(kinds.TryGetValue(k.Id, out int n) ? n : 0, 0, k.Id);
            Assert.Greater(kinds.Values.Sum(), 100, "the household odds and ends are comforts");
            Assert.IsEmpty(ContentValidator.Validate(db));
        }

        [Test]
        public void ScreensAndMusic_CheerOnlyWithPower_AndFilmsNeedAScreen()
        {
            GameSession s = Home(out ColonistState c, out Structure crate);
            Structure gen = TestSupport.Build(s.World, "generator", crate.Position + new Vec3(6f, 0f, 0f));
            ComfortKind screens = ComfortStats.KindOf("screens"), films = ComfortStats.KindOf("films");
            Assert.IsTrue(screens.Powered && films.Powered && films.Needs == "screens");
            crate.Storage.TryAdd("vhs_retail", 1);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(0f, Points(c, films.Reason), "a film with no screen to play it is no comfort");
            crate.Storage.TryAdd("tv", 1);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(0f, Points(c, screens.Reason), "a television without power is a box");
            gen.Generator.Fuel.TryAdd("fuel_can", 2);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(screens.Points, Points(c, screens.Reason), 0.01f, "with the generator running, the screen cheers them");
            Assert.AreEqual(films.Points, Points(c, films.Reason), 0.01f, "and so do the films");
            gen.Generator.Fuel.ClearAll();
            gen.Generator.BufferJoules = 0;
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(0f, Points(c, screens.Reason), "when the fuel runs out, the screens go dark");
            ItemDefinition pager = s.Content.Items.Get("pager");
            Assert.IsNull(pager.Comfort, "a pager is no comfort");
            Assert.IsTrue(pager.IsSalvageable, "its use is its parts");
        }

        [Test]
        public void MakeupAndInstruments_Cheer_AndElectricGuitarsNeedPower()
        {
            GameSession s = Home(out ColonistState c, out Structure crate);
            ComfortKind looks = ComfortStats.KindOf("cosmetics"), instruments = ComfortStats.KindOf("instruments");
            ComfortKind band = ComfortStats.KindOf("band"), kit = ComfortStats.KindOf("instrument_kit");
            Assert.IsTrue(band.Powered && kit.Needs == "instruments" && !instruments.Powered);
            crate.Storage.TryAdd("guitar_pick", 1);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(0f, Points(c, kit.Reason), "a pick with nothing to play is no comfort");
            foreach (string id in new[] { "lipstick", "violin", "guitar_electric" }) Assert.IsTrue(crate.Storage.TryAdd(id, 1), id);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(looks.Points, Points(c, looks.Reason), 0.01f, "make-up cheers them");
            Assert.AreEqual(instruments.Points, Points(c, instruments.Reason), 0.01f, "so does a violin to play");
            Assert.AreEqual(kit.Points, Points(c, kit.Reason), 0.01f, "and the pick, now there is something to play");
            Assert.AreEqual(0f, Points(c, band.Reason), "an electric guitar with no power is quiet");
            Structure gen = TestSupport.Build(s.World, "generator", crate.Position + new Vec3(6f, 0f, 0f));
            gen.Generator.Fuel.TryAdd("fuel_can", 2);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(band.Points, Points(c, band.Reason), 0.01f, "plugged in with the generator running, it cheers them");
            Assert.IsNull(s.Content.Items.Get("whistle").Comfort, "a whistle is no instrument for the evenings");
        }

        [Test]
        public void Tobacco_CheersTheSmokers_AndAPipeNeedsIt()
        {
            GameSession s = Home(out ColonistState c, out Structure crate);
            ComfortKind tobacco = ComfortStats.KindOf("tobacco"), pipes = ComfortStats.KindOf("pipes");
            crate.Storage.TryAdd("pipe", 1);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(0f, Points(c, pipes.Reason), "an empty pipe is no comfort");
            crate.Storage.TryAdd("cigarette_pack", 1);
            TestSupport.Run(s, 2.0, 0.25);
            Assert.AreEqual(tobacco.Points, Points(c, tobacco.Reason), 0.01f, "the smokers have their tobacco");
            Assert.AreEqual(pipes.Points, Points(c, pipes.Reason), 0.01f, "and the pipe has something to smoke");
            Assert.IsNull(s.Content.Items.Get("cigarette_rolling_papers").Comfort, "papers are for rolling");
            Assert.IsNotNull(s.Content.Recipe("roll_cigarettes"), "loose tobacco and papers roll cigarettes");
        }

        [Test]
        public void HouseholdOddsAndEnds_HaveTheirOtherUses()
        {
            ContentDatabase db = TestSupport.Content;
            Assert.Greater(db.Items.Get("money").BurnSeconds, 0f, "paper money burns");
            Assert.Greater(db.Items.Get("pinecone").BurnSeconds, 0f);
            Assert.IsTrue(db.Items.Get("magnifying_glass").Tool.Can("inspect"));
            Assert.IsTrue(db.Items.Get("tsquare").Tool.Can("measure"));
            Assert.IsNotNull(db.Items.Get("magnesium_firestarter").FireStarter, "a magnesium block lights fires");
            Assert.IsNotNull(db.Items.Get("goblet").Fluid, "a goblet holds a drink");
            Assert.AreEqual("Large Plush Raccoon", db.Items.Get("big").Name);
        }
    }
}
