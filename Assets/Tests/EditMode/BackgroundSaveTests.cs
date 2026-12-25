using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Saving while the game goes on: the file holds the moment it was asked for, and nothing gets lost on the way.</summary>
    public class BackgroundSaveTests
    {
        private string _dir;
        private SaveFileStore _store;
        private SaveService _saves;

        [SetUp]
        public void SetUp()
        {
            _dir = Path.Combine(Path.GetTempPath(), "afterfall_background_" + Guid.NewGuid().ToString("N"));
            _store = new SaveFileStore(_dir);
            _saves = new SaveService(_store);
        }

        [TearDown]
        public void TearDown()
        {
            _saves.Finish();
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private static JToken WorldOf(string text) => SaveSerializer.ParseObject(text)["payload"]["World"];

        /// <summary>A lived-in valley: buildings, colonists, wounds, a craft under way and a night of simulation.</summary>
        private GameSession Lived(int seed = 41)
        {
            GameSession s = TestSupport.NewSession(seed);
            _saves.BeginRun(s.World);
            Vec3 at = s.Player.Position;
            foreach (string id in new[] { "furnace", "storage_crate", "campfire", "workbench" })
                if (TestSupport.Content.Building(id) != null) TestSupport.Build(s.World, id, new Vec3(at.X + 3f * s.World.Structures.Count % 40, at.Y, at.Z + 6f));
            s.Player.Inventory.TryAdd("planks", 20);
            s.Player.Inventory.TryAdd("wood", 20);
            foreach (var recipe in TestSupport.Content.Recipes.Values)
                if (s.Craft(recipe.Id).Ok) break;
            s.Player.Vitals.Wounds.Add(new Wound { Place = "left forearm", Severity = 60f, Bleeding = true });
            TestSupport.Run(s, 40, 0.1);
            return s;
        }

        [Test]
        public void TheFile_HoldsTheMomentItWasAskedFor()
        {
            GameSession s = Lived();
            JToken now = WorldOf(SaveSerializer.Serialize(s.World, "x", 0));
            now["Metrics"]["Saves"] = s.World.Metrics.Saves + 1;
            Assert.IsTrue(_saves.SaveInBackground(s, RunSlots.Main(s.World.RunId), 12));
            // The world goes on at once, and changes everything the picture could still have been holding on to.
            s.DamagePlayer(5f, "test");
            s.World.Threat.Heat += 1000f;
            s.World.Weather.Strikes += 9;
            s.World.Metrics.ZombiesKilled += 50;
            s.World.Settings.SurvivalDrain *= 3f;
            s.Player.Crafting.Jobs.Clear();
            s.Player.Vitals.Wounds.Clear();
            TestSupport.Run(s, 5, 0.1);
            _saves.Finish();
            JToken written = WorldOf(_store.ReadMain(RunSlots.Main(s.World.RunId)));
            Assert.IsTrue(JToken.DeepEquals(now, written), "A later change reached the file.");
        }

        [Test]
        public void NothingInThePicture_BelongsToTheWorld()
        {
            GameSession s = Lived();
            var world = new HashSet<object>(ReferenceComparer.Instance);
            Collect(s.World, world, new HashSet<Type> { typeof(WorldLayout), typeof(Domain.Content.ContentDatabase) }, null);
            var shared = new List<string>();
            var picture = new HashSet<object>(ReferenceComparer.Instance);
            Collect(DetachedSave.Capture(s.World, "x", 0), picture, new HashSet<Type>(), (path, o) =>
            {
                if (world.Contains(o)) shared.Add($"{path} ({o.GetType().Name})");
            });
            Assert.Greater(picture.Count, 500, "The walk must have reached the lists.");
            Assert.IsEmpty(shared, "Copy these in DetachedSave or the mapper: " + string.Join(", ", shared.Take(8)));
        }

        [Test]
        public void SuccessAndFailure_AreAnnouncedOnTheCallersThread()
        {
            GameSession s = Lived();
            var told = new List<SaveCompleted>();
            int thread = -1;
            s.Events.Subscribe<SaveCompleted>(e =>
            {
                told.Add(e);
                thread = Environment.CurrentManagedThreadId;
            });
            Assert.IsTrue(_saves.SaveInBackground(s, SaveService.AutoSlot, 0));
            Assert.IsTrue(_saves.Writing);
            Assert.IsEmpty(told, "Nothing is announced before the file is there.");
            var clock = Stopwatch.StartNew();
            while (_saves.Writing && clock.Elapsed.TotalSeconds < 60) _saves.Poll();
            Assert.AreEqual(1, told.Count);
            Assert.IsTrue(told[0].Success);
            Assert.AreEqual(Environment.CurrentManagedThreadId, thread);
            Assert.IsTrue(_saves.Load(RunSlots.Auto(s.World.RunId, 1), TestSupport.Content).Ok);

            // The folder is gone (an unplugged disk): said once, and the game goes on.
            Directory.Delete(_dir, true);
            _saves.SaveInBackground(s, SaveService.AutoSlot, 0);
            _saves.Finish();
            Assert.AreEqual(2, told.Count);
            Assert.IsFalse(told[1].Success);
            StringAssert.StartsWith("Save failed", told[1].Message);
            Assert.IsFalse(_saves.Writing);
            Directory.CreateDirectory(_dir);
        }

        [Test]
        public void SavesInARow_WaitForEachOther()
        {
            GameSession s = Lived();
            for (int i = 0; i < 5; i++) Assert.IsTrue(_saves.SaveInBackground(s, SaveService.AutoSlot, i));
            Assert.IsTrue(_saves.Save(s, RunSlots.Main(s.World.RunId), 9, out _));
            Assert.IsFalse(_saves.Writing);
            Assert.AreEqual(4, _store.List().Count);
            foreach (SaveSlotInfo slot in _store.List()) Assert.IsTrue(_saves.Load(slot.Slot, TestSupport.Content).Ok, slot.Slot);
            Assert.IsEmpty(Directory.GetFiles(_dir, "*.tmp"));
        }

        [Test]
        public void ARunThatEnds_TakesTheSaveUnderWayWithIt()
        {
            GameSession s = TestSupport.NewSession(8, DifficultyPreset.Hardcore);
            _saves.BeginRun(s.World);
            s.Events.Subscribe<PlayerDied>(e => _saves.EndRun(s, e.Cause, 0));
            Assert.IsTrue(_saves.SaveInBackground(s, SaveService.AutoSlot, 0));
            s.DamagePlayer(10000f, "the infected");
            Assert.AreEqual(0, _store.List().Count);
            Assert.IsFalse(_saves.SaveInBackground(s, SaveService.AutoSlot, 0));
            Assert.AreEqual(0, _store.List().Count);
        }

        [Test, Explicit("Timing on the coast; run it alone.")]
        public void CoastSave_WhereTheTimeGoes()
        {
            var settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            GameSession s = NewGameFactory.Create(TestSupport.Content, 20261107, settings);
            // A long game: what a thousand searched rooms leave behind.
            Vec3 c = s.Player.Position;
            for (int i = 0; i < 2500; i++)
            {
                var st = TestSupport.Build(s.World, "storage_crate", new Vec3(c.X + (i % 50) * 3f, c.Y, c.Z + (i / 50) * 3f));
                st.Storage.TryAdd("planks", 3 + i % 9);
                st.Storage.TryAdd("canned_food", 1 + i % 3);
            }
            TestSupport.Run(s, 5, 0.1);
            double[] best = { 1e9, 1e9, 1e9, 1e9, 1e9 };
            int bytes = 0;
            for (int round = 0; round < 8; round++)
            {
                double Time(Action a)
                {
                    var w = Stopwatch.StartNew();
                    a();
                    return w.Elapsed.TotalMilliseconds;
                }

                SaveFile file = null;
                string text = null;
                double plain = Time(() => SaveSerializer.Capture(s.World, "x", 0));
                double picture = Time(() => file = DetachedSave.Capture(s.World, "x", 0));
                double write = Time(() => text = SaveSerializer.Write(file));
                double disk = Time(() => _store.Write("x", text));
                bytes = text.Length;
                double[] now = { plain, picture, write, disk, picture + write + disk };
                for (int i = 0; i < best.Length; i++) best[i] = Math.Min(best[i], now[i]);
            }
            string report = $"Coast save: {bytes / 1024} KB, {s.World.Structures.Count} structures, {s.World.ResourceNodes.Count} nodes. Best of 8: " +
                $"mapping {best[0]:0.0} ms, with copies {best[1]:0.0} ms, text and checksum {best[2]:0.0} ms, disk {best[3]:0.0} ms; everything on one thread {best[4]:0.0} ms.";
            TestContext.WriteLine(report);
            Console.WriteLine(report);
            Assert.Less(best[1], best[4]);
        }

        // ------------------------------------------------------------------ walking an object graph

        private sealed class ReferenceComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceComparer Instance = new ReferenceComparer();
            bool IEqualityComparer<object>.Equals(object a, object b) => ReferenceEquals(a, b);
            int IEqualityComparer<object>.GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        private static void Collect(object root, HashSet<object> seen, HashSet<Type> skip, Action<string, object> visit)
        {
            var todo = new Stack<(string Path, object Value)>();
            todo.Push(("", root));
            while (todo.Count > 0)
            {
                (string path, object o) = todo.Pop();
                if (o == null || o is string || o is Type || o is Delegate || o is MemberInfo) continue;
                Type t = o.GetType();
                if (t.IsPrimitive || t.IsEnum || skip.Contains(t)) continue;
                if (!t.IsValueType)
                {
                    if (!seen.Add(o)) continue;
                    // An empty array is one shared object for everybody and cannot change.
                    if (!(o is Array empty && empty.Length == 0)) visit?.Invoke(path, o);
                }
                if (o is Array array)
                {
                    if (t.GetElementType().IsPrimitive) continue;
                    foreach (object e in array) todo.Push((path + "[]", e));
                    continue;
                }
                for (Type b = t; b != null && b != typeof(object); b = b.BaseType)
                    foreach (FieldInfo f in b.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        // Comparers are shared by design and have no state.
                        if (f.FieldType.IsPrimitive || f.FieldType.IsEnum || f.FieldType == typeof(string) || f.Name.IndexOf("comparer", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        todo.Push((path + "." + f.Name.Replace(">k__BackingField", "").TrimStart('<'), f.GetValue(o)));
                    }
            }
        }
    }
}
