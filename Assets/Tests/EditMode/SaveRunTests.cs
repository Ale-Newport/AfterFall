using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>One set of saves per run, rotating autosaves, one life and what remains of it, and saves from other versions.</summary>
    public class SaveRunTests
    {
        private string _dir;
        private SaveFileStore _store;
        private SaveService _saves;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "afterfall_runs_" + Guid.NewGuid().ToString("N"));
            _store = new SaveFileStore(_dir);
            _saves = new SaveService(_store);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private GameSession NewRun(int seed = 5, DifficultyPreset preset = DifficultyPreset.Survival)
        {
            GameSession s = TestSupport.NewSession(seed, preset);
            _saves.BeginRun(s.World);
            return s;
        }

        private void Save(GameSession s, string slot = null, double playtime = 0)
        {
            Assert.IsTrue(_saves.Save(s, slot ?? RunSlots.Main(s.World.RunId), playtime, out string message), message);
        }

        private string[] Slots() => _store.List().Select(x => x.Slot).OrderBy(x => x, StringComparer.Ordinal).ToArray();

        [Test]
        public void TwoNewGames_KeepTheirOwnSaves()
        {
            GameSession a = NewRun(1), b = NewRun(2);
            Assert.AreNotEqual(a.World.RunId, b.World.RunId);
            foreach (GameSession s in new[] { a, b })
            {
                Save(s);
                Save(s, SaveService.AutoSlot);
                Save(s, SaveService.QuickSlot);
            }
            List<SavedRun> runs = _store.Runs();
            CollectionAssert.AreEqual(new[] { b.World.RunId, a.World.RunId }, runs.Select(r => r.Id), "The run saved last comes first.");
            foreach (SavedRun r in runs) Assert.AreEqual(3, r.Saves.Count);
            Assert.AreEqual(1, _saves.Load(RunSlots.Main(a.World.RunId), TestSupport.Content).Session.World.Seed);
            Assert.AreEqual(2, _saves.Load(RunSlots.Main(b.World.RunId), TestSupport.Content).Session.World.Seed);
        }

        [Test]
        public void ANewRun_IsNamedAfterItsWorld_AndNoTwoAlike()
        {
            GameSession a = NewRun(1);
            Save(a);
            GameSession b = NewRun(2);
            Assert.AreEqual("Millbrook Valley", a.World.RunName);
            Assert.AreEqual("Millbrook Valley 2", b.World.RunName);
            GameSession named = TestSupport.NewSession(3);
            named.World.RunName = "Ada";
            _saves.BeginRun(named.World);
            Assert.AreEqual("Ada", named.World.RunName);
        }

        [Test]
        public void Autosaves_Rotate_AndTheOldestIsReplaced()
        {
            GameSession s = NewRun();
            string id = s.World.RunId;
            for (int i = 1; i <= RunSlots.Autosaves; i++)
            {
                Save(s, SaveService.AutoSlot);
                Assert.IsTrue(_store.Exists(RunSlots.Auto(id, i)));
                File.SetLastWriteTimeUtc(_store.PathFor(RunSlots.Auto(id, i)), new DateTime(2030, 1, 1, 0, i, 0, DateTimeKind.Utc));
            }
            File.SetLastWriteTimeUtc(_store.PathFor(RunSlots.Auto(id, 2)), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            Assert.AreEqual(RunSlots.Auto(id, 2), _store.NextAutosave(id));
            Save(s, SaveService.AutoSlot);
            Assert.AreEqual(RunSlots.Autosaves, _store.List().Count);
            Assert.IsFalse(_store.Exists(SaveService.AutoSlot), "The shared name is never written by a run.");
        }

        [Test]
        public void Copies_NeverOverwriteEachOther()
        {
            GameSession s = NewRun();
            string first = _store.NextCopy(s.World.RunId);
            Save(s, first);
            string second = _store.NextCopy(s.World.RunId);
            Assert.AreNotEqual(first, second);
            Assert.AreEqual("Copy 1", RunSlots.Label(first));
            Assert.AreEqual(s.World.RunId, RunSlots.RunOf(second));
        }

        [Test]
        public void TheHeader_TellsTheRunWithoutReadingTheWorld()
        {
            GameSession s = NewRun();
            s.World.RunName = "The long winter";
            foreach (PoiInfo p in s.World.Layout.Pois) s.World.Exploration.DiscoveredPois.Add(p.Id);
            s.Player.Position = s.World.Layout.Poi("millbrook").Center;
            Save(s, null, 3723);
            string path = _store.PathFor(RunSlots.Main(s.World.RunId)), text = File.ReadAllText(path);
            // Cut in the middle of the world: the list must not need it.
            File.WriteAllText(path, text.Substring(0, text.Length / 2));
            SaveSlotInfo info = _store.List().Single();
            Assert.IsTrue(info.Readable);
            Assert.AreEqual(s.World.RunId, info.RunId);
            Assert.AreEqual("The long winter", info.Header.RunName);
            Assert.AreEqual("Millbrook", info.Header.Place);
            Assert.AreEqual("Millbrook Valley", info.Header.World);
            Assert.AreEqual(3723, info.Header.PlaytimeSeconds);
        }

        [Test]
        public void PlaceNames_OnlyComeFromWhatWasDiscovered()
        {
            GameSession s = TestSupport.NewSession(5);
            PoiInfo quarry = s.World.Layout.Poi("quarry");
            s.World.Exploration.DiscoveredPois.Clear();
            s.Player.Position = quarry.Center;
            Assert.AreEqual("", s.World.PlaceName());
            s.World.Exploration.DiscoveredPois.Add("quarry");
            Assert.AreEqual("Old Quarry", s.World.PlaceName());
            s.Player.Position = quarry.Center + new Core.Vec3(quarry.Radius + 60f, 0f, 0f);
            Assert.AreEqual("near Old Quarry", s.World.PlaceName());
        }

        [Test]
        public void OneLife_EndsTheRun_AndTouchesNothingElse()
        {
            GameSession doomed = NewRun(1, DifficultyPreset.Hardcore), other = NewRun(2), legacy = TestSupport.NewSession(3, DifficultyPreset.Hardcore);
            Assert.IsTrue(doomed.World.Settings.Permadeath, "This test needs a preset with one life.");
            Save(legacy, "save1");
            Save(other);
            Save(doomed);
            Save(doomed, SaveService.AutoSlot);
            Save(doomed, SaveService.QuickSlot);
            Save(doomed, _store.NextCopy(doomed.World.RunId));
            Epitaph written = null;
            doomed.Events.Subscribe<PlayerDied>(e => written = _saves.EndRun(doomed, e.Cause, 5400));
            doomed.World.Metrics.ZombiesKilled = 7;
            doomed.DamagePlayer(10000f, "the infected");

            Assert.IsNotNull(written);
            Assert.IsTrue(doomed.GameOver);
            CollectionAssert.AreEquivalent(new[] { "save1", RunSlots.Main(other.World.RunId) }, Slots());
            Assert.IsFalse(Directory.GetFiles(_dir).Any(f => f.Contains(doomed.World.RunId) && !f.EndsWith(".epitaph")), "Backups go as well.");
            Epitaph e = _store.Epitaphs().Single();
            Assert.AreEqual("the infected", e.Cause);
            Assert.AreEqual(7, e.InfectedKilled);
            Assert.AreEqual(1, e.Day);
            Assert.AreEqual(5400, e.PlaytimeSeconds);
            Assert.AreEqual(doomed.World.RunName, e.RunName);
            Assert.IsFalse(_saves.Save(doomed, SaveService.AutoSlot, 0, out string reason), "The dead do not save.");
            StringAssert.Contains("over", reason);
            Assert.AreEqual(2, Slots().Length);
        }

        [Test]
        public void ASaveOfAnEndedRun_IsNeitherOfferedNorLoaded()
        {
            GameSession s = NewRun(1, DifficultyPreset.Hardcore);
            string slot = RunSlots.Main(s.World.RunId);
            Save(s);
            string kept = File.ReadAllText(_store.PathFor(slot));
            s.Events.Subscribe<PlayerDied>(e => _saves.EndRun(s, e.Cause, 0));
            s.DamagePlayer(10000f, "a crash");
            File.WriteAllText(_store.PathFor(slot), kept);
            LoadResult r = _saves.Load(slot, TestSupport.Content);
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("death", r.Error);
            Assert.AreEqual(0, _store.Runs().Count);
            Assert.IsFalse(_store.Exists(slot), "The leftover is deleted when the saves are listed.");
        }

        [Test]
        public void ManyLives_LeaveNoEpitaph()
        {
            GameSession s = NewRun();
            Save(s);
            s.DamagePlayer(10000f, "the infected");
            Assert.IsNull(_saves.EndRun(s, "the infected", 0));
            Assert.IsTrue(_store.Exists(RunSlots.Main(s.World.RunId)));
            Assert.AreEqual(0, _store.Epitaphs().Count);
        }

        [Test]
        public void DeletingARun_NeedsAWholeId()
        {
            Save(NewRun());
            foreach (string bad in new[] { null, "", "*", "run_", "0", "0000000", "ZZZZZZZZ", "../../etc" }) Assert.AreEqual(0, _store.DeleteRun(bad));
            Assert.AreEqual(1, _store.List().Count);
            Assert.AreEqual("", RunSlots.RunOf("run_0123456789"), "A longer name is not the run it begins with.");
            Assert.AreEqual("01234567", RunSlots.RunOf("run_01234567-auto2"));
        }

        [Test]
        public void ASaveFromBeforeRuns_Loads_AndContinuesAsARunOfItsOwn()
        {
            GameSession old = TestSupport.NewSession(77);
            Save(old, "save1", 600);
            string before = File.ReadAllText(_store.PathFor("save1"));
            StringAssert.DoesNotContain("RunId", before, "A world without a run writes the file it always did.");
            Assert.AreEqual("", _store.Runs().Single().Id);

            LoadResult r = _saves.Load("save1", TestSupport.Content);
            Assert.IsTrue(r.Ok, r.Error);
            Assert.AreEqual(600, r.Header.PlaytimeSeconds);
            Assert.AreEqual("", r.Session.World.RunId);
            _saves.BeginRun(r.Session.World);
            Save(r.Session);
            Save(r.Session, SaveService.AutoSlot);
            Assert.AreEqual(before, File.ReadAllText(_store.PathFor("save1")), "The old file stays as it is.");
            Assert.AreEqual(2, _store.Runs().Count);
        }

        [Test]
        public void TheRun_SurvivesSaving()
        {
            GameSession s = NewRun();
            s.World.RunName = "Ada";
            Save(s);
            WorldState w = _saves.Load(RunSlots.Main(s.World.RunId), TestSupport.Content).Session.World;
            Assert.AreEqual(s.World.RunId, w.RunId);
            Assert.AreEqual("Ada", w.RunName);
            _saves.BeginRun(w);
            Assert.AreEqual(s.World.RunId, w.RunId, "A run keeps its id when it is loaded.");
        }

        [Test]
        public void ANewerSave_SaysSo_AndItsBackupIsNotLoadedInstead()
        {
            GameSession s = NewRun();
            string slot = RunSlots.Main(s.World.RunId);
            Save(s);
            Save(s); // now there is a backup this version could load
            string path = _store.PathFor(slot);
            JObject envelope = SaveSerializer.ParseObject(File.ReadAllText(path));
            envelope["schema"] = SaveSerializer.CurrentSchemaVersion + 1;
            File.WriteAllText(path, envelope.ToString());

            Assert.IsNotNull(_store.ReadBackup(slot));
            LoadResult r = _saves.Load(slot, TestSupport.Content);
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("newer version", r.Error);
            Assert.IsTrue(_store.Describe(slot).FromNewerVersion);
            Assert.IsNull(_store.Runs().Single().Newest, "It is listed, but not offered.");
            StringAssert.Contains("newer version", _store.Runs().Single().Saves[0].Problem, "and its card says why");
        }

        [Test]
        public void ADamagedSave_StillLoadsItsBackup()
        {
            GameSession s = NewRun();
            string slot = RunSlots.Main(s.World.RunId);
            Save(s);
            Save(s);
            File.WriteAllText(_store.PathFor(slot), "{ \"format\": \"afterfall-save\", \"schema\": 1, \"payl");
            Assert.IsFalse(_store.Describe(slot).Readable);
            StringAssert.Contains("Damaged", _store.Runs().Single().Saves[0].Problem);
            LoadResult r = _saves.Load(slot, TestSupport.Content);
            Assert.IsTrue(r.Ok, r.Error);
            Assert.IsTrue(r.RecoveredFromBackup);
            Save(s);
            Assert.AreEqual("", _store.Describe(slot).Problem);
        }
    }
}
