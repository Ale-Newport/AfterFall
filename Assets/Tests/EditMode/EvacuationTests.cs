using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Progress;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>The evacuation posts of Kessel Coast (docs/OUTBREAK.md): when they stand, what they give, and the way out.</summary>
    public sealed class EvacuationTests
    {
        private static GameSession Start(OutbreakMode mode = OutbreakMode.FirstDays, int seed = 20261107)
        {
            GameSession g = OutbreakTests.Start(mode, seed);
            g.Threats.SpawningEnabled = false;
            return g;
        }

        private static EvacuationPost Post(GameSession g, string name) => g.EvacuationPosts.Single(p => p.Name == name);

        private static void Stand(GameSession g, Vec3 at) => g.Player.Position = g.World.Layout.Ground(at.X, at.Z);

        private static void Until(GameSession g, double hour)
        {
            if (g.Outbreak.Hours(g.Now) < hour) OutbreakTests.At(g, hour);
        }

        /// <summary>The ground a post stands on, generated here and now: a worker takes as long as the machine is busy, whatever the game's clock says.</summary>
        private static void Load(GameSession g, EvacuationPost post)
        {
            for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++) g.World.Layout.EnsureChunk(WorldLayout.ChunkOf(post.At.X + i * 9f), WorldLayout.ChunkOf(post.At.Z + j * 9f));
        }

        /// <summary>Goes to a post, lets the streets load and the tents be put up, and steps to the table.</summary>
        private static Structure Visit(GameSession g, EvacuationPost post, double hour)
        {
            Vec3 way = WorldGenerator.Rotate(new Vec3(0f, 0f, 1f), post.Yaw);
            Until(g, hour);
            Stand(g, post.At + way * 40f);
            Load(g, post);
            Structure table = null;
            for (int i = 0; i < 45 && table == null; i++)
            {
                TestSupport.Run(g, 1);
                table = g.World.StructureAtKey(post.Key + EvacuationRules.Table);
            }
            if (table != null) Stand(g, table.Position + way * 1.5f);
            return table;
        }

        [Test]
        public void ThreePostsCloseOneAfterTheOther_EachAnHourBeforeItsPlaceFalls()
        {
            foreach (int seed in new[] { 20261107, 5, 77 })
            {
                GameSession g = Start(seed: seed);
                Assert.AreEqual(3, g.EvacuationPosts.Count);
                double last = 0;
                foreach (EvacuationPost post in g.EvacuationPosts)
                {
                    Assert.Greater(post.LeavesAt, last);
                    last = post.LeavesAt;
                    Assert.Less(post.LeavesAt, post.Place.FallsAt);
                    Assert.Greater(post.OpensAt, 0, "Nobody can be there before the first morning: " + post.Name);
                    Assert.AreEqual(PostStage.Open, post.StageAt(post.LeavesAt - 1));
                    Assert.AreEqual(PostStage.Closed, post.StageAt(post.LeavesAt + .1));
                    Assert.AreEqual(PostStage.Abandoned, post.StageAt(post.Place.FallsAt + OutbreakTimeline.FallingHours));
                    Assert.Less(Vec3.DistanceXZ(post.At, post.Stop.Position), 60f, "Beside the bus stop everybody knows");
                }
            }
            Assert.IsEmpty(Start(OutbreakMode.Off).EvacuationPosts);
        }

        [Test]
        public void APostIsPutUpOnOpenGround_Once()
        {
            foreach (string name in new[] { "Northbridge", "Gullhaven", "Greater Millbrook" })
            {
                GameSession g = Start();
                EvacuationPost post = Post(g, name);
                Assert.IsNull(Visit(g, post, post.OpensAt - 1), "Not before it opens");
                Structure table = Visit(g, post, post.OpensAt + 1);
                Assert.IsNotNull(table, name);
                List<Structure> pieces = g.World.Structures.Values.Where(s => s.SeedKey.StartsWith(post.Key)).ToList();
                Assert.GreaterOrEqual(pieces.Count, 5, name);
                foreach (Structure s in pieces)
                {
                    Assert.AreEqual(BuildingFootprints.Outside, g.Buildings.At(g.World.Layout, s.Position, .4f), s.SeedKey);
                    Assert.IsFalse(s.PlayerBuilt);
                    foreach (Structure o in g.World.StructuresNear(s.Position, 6f))
                        if (o != s) Assert.Greater(Vec3.DistanceXZ(o.Position, s.Position), .9f, s.SeedKey + " / " + o.SeedKey);
                }
                TestSupport.Run(g, 5);
                Assert.AreEqual(pieces.Count, g.World.Structures.Values.Count(s => s.SeedKey.StartsWith(post.Key)));
            }
        }

        [Test]
        public void NothingAppearsWhileTheSurvivorLooks()
        {
            GameSession g = Start();
            EvacuationPost post = Post(g, "Gullhaven");
            g.PlaceInView = _ => true;
            Assert.IsNull(Visit(g, post, post.OpensAt + 1));
            g.PlaceInView = _ => false;
            Assert.IsNotNull(Visit(g, post, post.OpensAt + 1));
        }

        [Test]
        public void NobodyIsToldTheBusHasGone_WhileTheyLookAtIt()
        {
            GameSession g = Start();
            EvacuationPost post = Post(g, "Gullhaven");
            Assert.IsNotNull(Visit(g, post, post.OpensAt + 1));
            TestSupport.Run(g, 2);
            var told = new List<string>();
            g.Events.Subscribe<Notification>(n => told.Add(n.Message));
            int Gone() => told.Count(t => t.StartsWith("The last bus from Gullhaven has left."));
            // Only its far end is in sight, where the bus stands.
            Vec3 bus = post.At + WorldGenerator.Rotate(new Vec3(0f, 0f, -BasinWorld.PostHalfDepth), post.Yaw);
            g.PlaceInView = at => Vec3.DistanceXZ(at, bus) < 3f;
            OutbreakTests.At(g, post.LeavesAt + .01);
            TestSupport.Run(g, 5);
            Assert.AreEqual(PostStage.Closed, g.StageOf(post));
            Assert.IsTrue(g.PostInView(post));
            Assert.AreEqual(0, Gone());
            Assert.AreEqual("closed", g.CheckLeave(post).Code, "It takes nobody any more, seen or not");
            g.PlaceInView = _ => false;
            TestSupport.Run(g, 5);
            Assert.AreEqual(1, Gone(), string.Join("\n", told));
        }

        [Test]
        public void ANameOnTheListGivesRationsOnce_AndASeatOnAnyBus()
        {
            GameSession g = Start();
            EvacuationPost north = Post(g, "Northbridge");
            Assert.IsNotNull(Visit(g, north, north.OpensAt + 1));
            Assert.AreEqual("unlisted", g.CheckLeave(north).Code);
            int food = g.Player.Inventory.Count("canned_food"), deeds = g.World.Deeds.TryGetValue(Deeds.Register, out int n) ? n : 0;
            OpResult r = g.Register(north);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(food + 2, g.Player.Inventory.Count("canned_food"));
            Assert.AreEqual(deeds + 1, g.World.Deeds[Deeds.Register]);
            Assert.AreEqual("listed", g.Register(north).Code);
            Assert.IsTrue(g.CheckLeave(north).Ok);
            TestSupport.Run(g, 2);
            Assert.IsTrue(g.World.ObjectivesMet.ContainsKey("evacuate"));

            // Another town, another day, the same list.
            GameSession later = OutbreakTests.Reload(g);
            Assert.IsTrue(later.Registered);
            EvacuationPost gull = Post(later, "Gullhaven");
            Visit(later, gull, gull.LeavesAt - .5);
            Assert.IsTrue(later.CheckLeave(gull).Ok, later.CheckLeave(gull).Message);
        }

        [Test]
        public void LeavingEndsTheRun_AndNothingIsSavedOverIt()
        {
            GameSession g = Start();
            EvacuationPost post = Post(g, "Gullhaven");
            Visit(g, post, post.OpensAt + 1);
            g.Register(post);
            int left = 0;
            g.Events.Subscribe<SurvivorEvacuated>(e => left += e.From == post ? 1 : 100);
            OpResult r = g.LeaveRegion(post);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(1, left);
            Assert.IsTrue(g.GameOver);
            Assert.AreSame(post, g.LeftFrom);
            Assert.IsFalse(g.Player.Vitals.IsDead);
            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "afterfall-evacuation-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var saves = new SaveService(new SaveFileStore(dir));
                Assert.IsFalse(saves.Save(g, "one", 0, out string message));
                StringAssert.Contains("over", message);
            }
            finally
            {
                if (System.IO.Directory.Exists(dir)) System.IO.Directory.Delete(dir, true);
            }
        }

        [Test]
        public void TheLastBusDoesNotWait_TheInfectedAreTurnedAway_AndNobodyBoardsWithThemOnTheirHeels()
        {
            GameSession g = Start();
            EvacuationPost post = Post(g, "Gullhaven");
            Visit(g, post, post.OpensAt + 1);
            Assert.IsTrue(g.Register(post).Ok);
            g.Player.Condition.InfectedHours = 1f;
            Assert.AreEqual("bitten", g.CheckLeave(post).Code);
            g.Player.Condition.ClearInfection();
            ZombieStateNear(g);
            Assert.AreEqual("hunted", g.CheckLeave(post).Code);
            g.World.Zombies.Clear();
            Assert.IsTrue(g.CheckLeave(post).Ok);
            Stand(g, post.At + new Vec3(20f, 0f, 0f));
            Assert.AreEqual("far", g.CheckLeave(post).Code);
            Visit(g, post, post.LeavesAt + .05);
            OpResult late = g.LeaveRegion(post);
            Assert.AreEqual("closed", late.Code);
            StringAssert.Contains("last bus left", late.Message);
            Assert.IsFalse(g.GameOver);
        }

        private static void ZombieStateNear(GameSession g)
        {
            var z = g.Zombies.Spawn(g.Player.Position + new Vec3(6f, 0f, 0f), "wanderer", new DeterministicRandom(3));
            z.Awareness = 1f;
            z.Mode = Afterfall.Domain.AI.ZombieMode.Chase;
        }

        [Test]
        public void TheRadioTellsOfAPostAndCallsForTheLastBus_AndMarksItOnTheMap()
        {
            GameSession g = Start();
            // One whose battery does not run down with the days this test skips.
            Assert.IsTrue(g.Player.Inventory.TryAdd("radio", 1));
            Assert.IsTrue(g.ToggleRadio(Enumerable.Range(0, g.Player.Inventory.SlotCount).First(n => g.Player.Inventory.GetSlot(n).ItemId == "radio")).Ok);
            EvacuationPost post = Post(g, "Gullhaven");
            Stand(g, post.At + new Vec3(-300f, 0f, 200f));
            var heard = new List<string>();
            g.Events.Subscribe<BulletinHeard>(e => heard.Add(e.Bulletin.Text));
            int marks = g.World.Navigation.Markers.Count;
            OutbreakTests.At(g, post.OpensAt - EvacuationRules.ToldAhead - 1);
            TestSupport.Run(g, 2);
            Assert.IsFalse(heard.Any(t => t.Contains("Gullhaven")));
            OutbreakTests.At(g, post.OpensAt - 3);
            TestSupport.Run(g, 60);
            Assert.AreEqual(1, heard.Count(t => t.Contains("The post at Gullhaven opens")), string.Join("\n", heard));
            Assert.IsTrue(g.World.Navigation.Markers.Any(m => m.Name == "Evacuation: Gullhaven" && Vec3.DistanceXZ(m.Position, post.At) < 1f));
            Assert.Greater(g.World.Navigation.Markers.Count, marks);
            OutbreakTests.At(g, post.LeavesAt - 1.5);
            TestSupport.Run(g, 60);
            Assert.AreEqual(1, heard.Count(t => t.StartsWith("Last call") && t.Contains("Gullhaven")), string.Join("\n", heard));
            OutbreakTests.At(g, post.LeavesAt + .2);
            TestSupport.Run(g, 60);
            Assert.AreEqual(1, heard.Count(t => t.StartsWith("The last bus from Gullhaven has left.")), string.Join("\n", heard));

            GameSession deaf = Start();
            Stand(deaf, post.At + new Vec3(-300f, 0f, 200f));
            OutbreakTests.At(deaf, post.OpensAt + 1);
            TestSupport.Run(deaf, 2);
            Assert.IsEmpty(deaf.World.Evacuation.Told, "Without a radio nobody knows");
            Stand(deaf, post.At + new Vec3(0f, 0f, 30f));
            TestSupport.Run(deaf, 12);
            Assert.AreEqual(PostNews.Opening, deaf.World.Evacuation.Told["Gullhaven"], "The tents speak for themselves");
        }

        [Test]
        public void AnAbandonedPostKeepsItsStores_AndTheInfectedWhoCameForTheCrowd()
        {
            GameSession g = Start();
            EvacuationPost post = Post(g, "Northbridge");
            g.World.Zombies.Clear();
            g.Threats.SpawningEnabled = true;
            var warnings = new List<string>();
            g.Events.Subscribe<ThreatWarningIssued>(e => warnings.Add(e.Message));
            OutbreakTests.At(g, post.Place.FallsAt + OutbreakTimeline.FallingHours + 1);
            Vec3 way = WorldGenerator.Rotate(new Vec3(0f, 0f, 1f), post.Yaw);
            Stand(g, post.At + way * 90f);
            Vec3 from = g.Player.Position;
            Load(g, post);
            for (int i = 0; i < 45 && g.World.StructureAtKey(post.Key + "medicine") == null; i++) TestSupport.Run(g, 1);
            TestSupport.Run(g, 5);
            Structure medicine = g.World.StructureAtKey(post.Key + "medicine");
            Assert.IsNotNull(medicine);
            Assert.GreaterOrEqual(medicine.Storage.Count("medkit"), 2);
            Assert.GreaterOrEqual(g.World.StructureAtKey(post.Key + "rations").Storage.Count("canned_food"), 4);
            var about = g.World.Zombies.Values.Where(z => Vec3.DistanceXZ(z.Position, post.At) < 16f).ToList();
            Assert.GreaterOrEqual(about.Count, 3);
            foreach (var z in about) Assert.Greater(Vec3.DistanceXZ(z.Position, from), 30f);
            Assert.IsTrue(warnings.Any(w => w.Contains("evacuation post")), string.Join("\n", warnings));
            GameSession again = OutbreakTests.Reload(g);
            Assert.IsTrue(again.World.Evacuation.Overrun.Contains("Northbridge"), "They come once");
            again.World.Zombies.Clear();
            Visit(again, Post(again, "Northbridge"), 0);
            Assert.AreEqual("closed", again.Register(Post(again, "Northbridge")).Code);
        }

        [Test]
        public void TheFoodInItsStoresHasLainThereSinceTheLastBus()
        {
            // What lies between the tins is up to the seed, and in one post it can all be food that keeps.
            int spoils = 0;
            foreach (int seed in new[] { 20261107, 7, 4242 })
            {
                GameSession g = Start(OutbreakMode.FirstDays, seed);
                EvacuationPost post = Post(g, "Gullhaven");
                Visit(g, post, post.Place.FallsAt + OutbreakTimeline.FallingHours + 1);
                Structure rations = g.World.StructureAtKey(post.Key + "rations");
                Assert.IsNotNull(rations);
                double closed = g.Outbreak.TimeOf(post.LeavesAt) / g.World.Clock.SecondsPerGameHour;
                Assert.Less(closed, g.World.Clock.GameHours);
                foreach (ItemStack st in Enumerable.Range(0, rations.Storage.SlotCount).Select(i => rations.Storage.GetSlot(i)).Where(st => st.State != null && st.State.HasCreated))
                {
                    spoils++;
                    Assert.AreEqual(closed, st.State.Created, 1e-6, st.ItemId);
                }
            }
            Assert.Greater(spoils, 0, "Something in there spoils");
        }

        [Test]
        public void TheEvacuationIsSavedAndASaveFromBeforeItLoads()
        {
            GameSession g = Start();
            OutbreakTests.CarryRadio(g);
            EvacuationPost post = Post(g, "Gullhaven");
            Visit(g, post, post.OpensAt + 1);
            g.Register(post);
            string first = OutbreakTests.Payload(g);
            GameSession again = OutbreakTests.Reload(g);
            Assert.AreEqual("Gullhaven", again.World.Evacuation.Registered);
            CollectionAssert.AreEqual(g.World.Evacuation.Told, again.World.Evacuation.Told);
            CollectionAssert.AreEqual(g.World.Evacuation.Built, again.World.Evacuation.Built);
            Assert.AreEqual(first, OutbreakTests.Payload(again));
            Assert.IsFalse(first.Contains("\"Evacuation\":null") && first.Contains("evac:"));

            GameSession old = Start(OutbreakMode.Off);
            Assert.IsFalse(old.World.Evacuation.Marked);
            Assert.IsFalse(old.Journal.All.Any(o => o.Id == "evacuate"), "No buses, no such goal");
            Assert.IsTrue(g.Journal.All.Any(o => o.Id == "evacuate"));
        }

        [Test]
        public void TheJournalAsksForAPostOnlyWhileABusIsStillToCome()
        {
            GameSession g = Start();
            Journal j = g.Journal;
            ObjectiveDefinition evacuate = j.All.Single(o => o.Id == "evacuate");
            foreach (ObjectiveDefinition o in j.All)
                if (o != evacuate) g.World.ObjectivesMet[o.Id] = 1;
            Assert.IsFalse(j.Missed(evacuate));
            Assert.AreSame(evacuate, j.Next);
            EvacuationPost last = g.EvacuationPosts[g.EvacuationPosts.Count - 1];
            OutbreakTests.At(g, last.LeavesAt - .5);
            Assert.AreSame(evacuate, j.Next, "Half an hour is enough");
            OutbreakTests.At(g, last.LeavesAt + .1);
            Assert.IsTrue(j.Missed(evacuate));
            Assert.IsNull(j.Next, "Nobody takes names any more");
            // What comes after it is not held up by it.
            var later = new ObjectiveDefinition { Id = "later", After = new[] { "evacuate" } };
            Assert.IsTrue(j.Offered(later));
            GameSession again = OutbreakTests.Reload(g);
            Assert.IsNull(again.Journal.Next);
            // Whoever got their name down keeps it.
            g.World.ObjectivesMet["evacuate"] = 5;
            Assert.IsFalse(j.Missed(evacuate));
            Assert.IsTrue(j.Met(evacuate));
        }

        [Test]
        public void AnOutbreakBegunByHandOpensTheWayOutInTheJournal()
        {
            GameSession g = Start(OutbreakMode.Off);
            int before = g.Journal.All.Count;
            Assert.IsFalse(g.Journal.All.Any(o => o.Id == "evacuate"));
            Assert.IsTrue(g.StartOutbreak(OutbreakMode.FirstDays).Ok);
            Assert.AreEqual(before + 1, g.Journal.All.Count);
            Assert.IsFalse(g.Journal.Missed(g.Journal.All.Single(o => o.Id == "evacuate")));
            g.Did(Deeds.Register);
            TestSupport.Run(g, 2);
            Assert.IsTrue(g.World.ObjectivesMet.ContainsKey("evacuate"));

            GameSession late = Start(OutbreakMode.Off);
            Assert.IsTrue(late.StartOutbreak(OutbreakMode.WeeksLater).Ok);
            Assert.IsFalse(late.Journal.All.Any(o => o.Id == "evacuate"), "Those buses left long ago");
        }

        [Test]
        public void TheCreativeToolsBringTheEndOfTheMainsAndTheBuses()
        {
            GameSession g = Start();
            Assert.IsFalse(g.Creative.FailPowerHere().Ok, "Locked until the tools are on");
            Assert.IsTrue(g.Creative.EnableDeveloperTools().Ok);
            Vec3 here = g.Player.Position;
            Assert.IsTrue(g.Creative.CutPowerHere().Ok);
            Assert.AreEqual(1f, g.MainsAt(here));
            TestSupport.Run(g, 12);
            Assert.AreEqual(0f, g.MainsAt(here));
            Assert.IsTrue(g.Creative.FailPowerHere().Ok);
            TestSupport.Run(g, 12);
            Assert.AreEqual(0f, g.MainsAt(here));
            Assert.IsTrue(g.Outbreak.WaterRuns(here, g.Now));
            Assert.IsTrue(g.Creative.DrainTapsHere().Ok);
            TestSupport.Run(g, 12);
            Assert.IsFalse(g.Outbreak.WaterRuns(here, g.Now));
            Assert.IsTrue(g.Creative.EvacuationHere(false).Ok);
            TestSupport.Run(g, 6);
            EvacuationPost post = Post(g, "Gullhaven");
            Assert.AreEqual(PostStage.Open, g.StageOf(post));
            Assert.IsTrue(g.Creative.EvacuationHere(true).Ok);
            Assert.AreEqual(PostStage.Open, g.StageOf(post));
            TestSupport.Run(g, 6);
            Assert.AreEqual(PostStage.Closed, g.StageOf(post));
        }
    }
}
