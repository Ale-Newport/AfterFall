using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Technology;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Reading books, magazines and documents (docs/items/ITEM_SYSTEM.md, ReadingRules).</summary>
    public class ReadingTests
    {
        private static GameSession Session()
        {
            GameSession s = TestSupport.NewSession(37);
            s.Threats.SpawningEnabled = false;
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static int Give(GameSession s, ItemDefinition def)
        {
            s.Player.Inventory.TryAdd(def.Id, 1, -1, NewItems.StateOf(def));
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++) if (s.Player.Inventory.GetSlot(i).ItemId == def.Id) return i;
            return -1;
        }

        /// <summary>The shortest relaxing read without a technology, and the manual of a technology.</summary>
        private static ItemDefinition Find(GameSession s, bool relaxing, string teaches)
        {
            ItemDefinition best = null;
            foreach (ItemDefinition d in s.Content.Items.All)
            {
                ReadableStats r = d.Readable;
                if (r == null) continue;
                if (teaches != null ? r.Teaches != teaches : !string.IsNullOrEmpty(r.Teaches) || (relaxing && r.Relax <= 0f)) continue;
                if (best == null || r.Minutes < best.Readable.Minutes) best = d;
            }
            Assert.IsNotNull(best, teaches ?? "a relaxing read");
            return best;
        }

        [Test]
        public void WorkWithTheHands_PutsTheBookDown_AndKeepsThePlaceInIt()
        {
            GameSession s = Session();
            ItemDefinition manual = Find(s, false, null);
            void Read()
            {
                Assert.IsTrue(s.Read(Give(s, manual)).Ok);
                s.Player.Reading.Minutes = 2f;
            }
            Structure door = TestSupport.Build(s.World, "door_interior", s.Player.Position + new Vec3(1f, 0f, 0f));
            foreach (string id in new[] { "hammer_stone", "planks", "nails" }) Assert.IsTrue(s.Player.Inventory.TryAdd(id, id == "nails" ? 10 : 1), id);
            Read();
            OpResult r = s.BoardDoor(door.Id, 0.2);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsNull(s.Player.Reading, "nobody nails up a plank with an open book in the hands");
            Assert.AreEqual(2f, ReadingRules.HalfRead(s.Player, manual.Id), 1e-3f);

            BuildingDefinition crate = s.Content.Building("storage_crate");
            Structure plan = StructureFactory.Create(s.World, crate, s.Player.Position + new Vec3(0f, 0f, 1f), 0f, StructureState.Blueprint);
            s.World.AddStructure(plan);
            foreach (ItemAmount a in s.Construction.RemainingCost(plan)) Assert.IsTrue(s.Player.Inventory.TryAdd(a.ItemId, a.Quantity), a.ItemId);
            Read();
            r = s.BuildStep(plan.Id, 0.2f);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsNull(s.Player.Reading);
        }

        [Test]
        public void Reading_TakesItsGameTime_Relaxes_AndIsRemembered()
        {
            GameSession s = Session();
            ItemDefinition magazine = Find(s, true, null);
            int slot = Give(s, magazine);
            s.Player.Vitals.Stamina = 10f;

            OpResult r = s.UseItem(slot);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(magazine.Id, s.Player.Reading?.ItemId, "right-click starts reading");

            double hour = s.World.Clock.SecondsPerGameHour;
            float minutes = magazine.Readable.Minutes;
            Assert.IsNull(ReadingRules.Tick(s.Player, s.Content.Items, minutes / 120.0 * hour, hour, out _), "half the time is half the read");
            Assert.AreEqual(0.5f, ReadingRules.Progress(s.Player, s.Content.Items), 0.01f);
            ItemDefinition done = ReadingRules.Tick(s.Player, s.Content.Items, minutes / 60.0 * hour, hour, out _);
            Assert.AreSame(magazine, done);
            Assert.IsNull(s.Player.Reading);
            Assert.AreEqual(System.Math.Min(s.Player.Vitals.MaxStamina, 10f + magazine.Readable.Relax), s.Player.Vitals.Stamina, 0.01f, "the read relaxes");
            Assert.AreEqual(1, s.Player.Inventory.Count(magazine.Id), "reading does not use the item up");

            ReadingRules.Finish(done, s.Tech);
            Assert.AreEqual(1, s.World.Tech.GetProgress(UnlockTrigger.ReadItem, magazine.Id), "the read is remembered");

            // Through the game's own tick: a short read finishes while standing still.
            Assert.IsTrue(s.Read(slot).Ok);
            TestSupport.Run(s, minutes / 60.0 * hour + 1.0, 0.25);
            Assert.IsNull(s.Player.Reading);
            Assert.AreEqual(2, s.World.Tech.GetProgress(UnlockTrigger.ReadItem, magazine.Id));
        }

        [Test]
        public void Moving_GettingHurt_OrLosingTheItem_PutsTheBookDown()
        {
            GameSession s = Session();
            ItemDefinition book = Find(s, false, null);
            int slot = Give(s, book);
            double hour = s.World.Clock.SecondsPerGameHour;

            Assert.IsTrue(s.Read(slot).Ok);
            s.Player.Activity = new PlayerActivity { Moving = true };
            Assert.IsNull(ReadingRules.Tick(s.Player, s.Content.Items, 1.0, hour, out string stopped));
            Assert.IsNotNull(stopped, "moving explains why the read stopped");
            Assert.IsNull(s.Player.Reading);
            Assert.IsFalse(s.Read(slot).Ok, "cannot start reading on the move");
            s.Player.Activity = default;

            Assert.IsTrue(s.Read(slot).Ok);
            s.DamagePlayer(1f, "test");
            Assert.IsNull(s.Player.Reading, "a hit puts the book down");

            Assert.IsTrue(s.Read(slot).Ok);
            s.Player.Inventory.ClearAll();
            Assert.IsNull(ReadingRules.Tick(s.Player, s.Content.Items, 1.0, hour, out stopped));
            Assert.IsNotNull(stopped);
            Assert.IsNull(s.Player.Reading, "the item is gone");

            s.Player.Inventory.TryAdd("stone", 1);
            Assert.IsFalse(s.Read(0).Ok, "a stone has nothing to read");
        }

        [Test]
        public void AManual_TeachesItsTechnology_OnlyWithItsPrerequisites()
        {
            GameSession s = Session();
            ItemDefinition manual = Find(s, false, "electricity");
            // Nothing done in the world yet, so nothing else can unlock metalworking behind the test's back.
            s.World.Tech.Progress.Clear();
            s.World.Tech.Unlocked.Remove("water_works");
            s.World.Tech.Unlocked.Remove("electricity");
            s.World.Tech.Unlocked.Remove("metalworking");

            OpResult early = ReadingRules.Finish(manual, s.Tech);
            Assert.IsFalse(s.World.Tech.IsUnlocked("electricity"), "without metalworking the manual makes little sense");
            StringAssert.Contains("Metalworking", early.Message);

            s.World.Tech.Unlocked.Add("metalworking");
            OpResult later = ReadingRules.Finish(manual, s.Tech);
            Assert.IsTrue(s.World.Tech.IsUnlocked("electricity"), later.Message);
        }

        [Test]
        public void AReadInProgress_IsSaved_AndOldSavesLoadNotReading()
        {
            GameSession s = Session();
            ItemDefinition book = Find(s, false, null);
            int slot = Give(s, book);
            Assert.IsTrue(s.Read(slot).Ok);
            double hour = s.World.Clock.SecondsPerGameHour;
            ReadingRules.Tick(s.Player, s.Content.Items, book.Readable.Minutes / 240.0 * hour, hour, out _);

            WorldDto dto = WorldStateMapper.ToDto(s.World);
            string json = JsonConvert.SerializeObject(dto, JsonDefaults.Create(false));
            var warnings = new List<string>();
            WorldState back = WorldStateMapper.FromDto(JsonConvert.DeserializeObject<WorldDto>(json, JsonDefaults.Create(false)), s.Content, warnings);
            Assert.AreEqual(book.Id, back.Player.Reading?.ItemId);
            Assert.AreEqual(s.Player.Reading.Minutes, back.Player.Reading.Minutes, 1e-3f);

            dto.Player.Reading = null;
            Assert.IsNull(WorldStateMapper.FromDto(dto, s.Content, warnings).Player.Reading, "a save from before reading has no read in progress");

            dto.Player.Reading = new ReadingState { ItemId = "no_such_item", Minutes = 3f };
            Assert.IsNull(WorldStateMapper.FromDto(dto, s.Content, warnings).Player.Reading, "a read of a removed item is dropped");
        }
    }
}
