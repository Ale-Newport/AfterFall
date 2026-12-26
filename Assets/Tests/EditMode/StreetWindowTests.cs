using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>
    /// Windows the fall nailed up or broke: a picture while their building is drawn from afar, the state of the window once it
    /// stands, and what the street shows of a window that was changed.
    /// </summary>
    public sealed class StreetWindowTests
    {
        private static readonly Vec3 Middle = new Vec3(1465, 0, 7069);

        private static List<ChunkContent> Chunks(GameSession g)
        {
            var list = new List<ChunkContent>();
            int cx = WorldLayout.ChunkOf(Middle.X), cz = WorldLayout.ChunkOf(Middle.Z);
            for (int z = cz - 1; z <= cz; z++)
                for (int x = cx - 1; x <= cx; x++) list.Add(g.World.Layout.EnsureChunk(x, z));
            return list;
        }

        private static double Moment(GameSession g, DistrictStage stage) =>
            g.Outbreak.TimeOf(OutbreakTimeline.HourOf(g.Outbreak.PlaceAt(Middle.X, Middle.Z), stage) + .05);

        /// <summary>A building of the city with at least so many boarded and so many broken windows, all of which the finished house has.</summary>
        private static (ChunkContent Chunk, PropPlacement Block, PlacedPlan Placed) House(GameSession g, double now, int boarded, int broken)
        {
            foreach (ChunkContent c in Chunks(g))
                foreach (IGrouping<int, DecorPiece> of in g.StreetDecor.For(c, now).Where(StreetDecor.OnWindow).GroupBy(p => p.Block))
                {
                    if (of.Count(p => p.Kind == DecorKind.BoardedWindow) < boarded || of.Count(p => p.Kind == DecorKind.BrokenGlass) < broken) continue;
                    PlacedPlan placed = BuildingPlans.PlaceCityBlock(c.Blocks[of.Key]);
                    if (of.All(p => StreetDecor.WindowOf(placed.Plan, p) != null)) return (c, c.Blocks[of.Key], placed);
                }
            Assert.Fail($"No house with {boarded} boarded and {broken} broken windows");
            return default;
        }

        private static void Visit(GameSession g, (ChunkContent Chunk, PropPlacement Block, PlacedPlan Placed) house, double now)
        {
            g.City.Activate(house.Placed);
            g.FrontStands(house.Placed, g.StreetDecor.WindowsOf(house.Chunk, house.Block, now));
        }

        private static void Leave(GameSession g, PlacedPlan placed)
        {
            g.City.Deactivate(placed.Plan.Id);
            g.FrontGone(placed.Plan.Id);
        }

        private static WindowSite Boarded(GameSession g, PlacedPlan placed) =>
            new WindowSite(placed, PlanWindows.On(placed.Plan, 0).First(w => WindowRules.Planks(g.World.WindowAt(w.Key)) == PlankRules.MaxPlanks));

        private static void StandBefore(GameSession g, WindowSite site)
        {
            Vec3 at = site.At(0f, 0f, 1.1f);
            at.Y = site.SillY - 1f;
            g.Player.Position = at;
        }

        private static OpResult Keep(GameSession g, Func<OpResult> step)
        {
            OpResult r = OpResult.Fail("none", "");
            for (int i = 0; i < 100; i++)
            {
                r = step();
                if (!r.Ok || r.Message.Length > 0) return r;
                g.World.Clock.Advance(.2);
                g.Player.Vitals.Stamina = g.Player.Vitals.MaxStamina;
            }
            return r;
        }

        private static string Text(WorldState w) =>
            string.Join("\n", w.Windows.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key} {k.Value.PlankHealth} {k.Value.Broken} {k.Value.Cleared} {k.Value.Open} {k.Value.Drawn} {k.Value.Latch} {k.Value.Found}"));

        // ------------------------------------------------------------------ what a window becomes

        [Test]
        public void ABoardedWindowIsBoardedAndABrokenOneBrokenOnceTheHouseStands()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            foreach ((int boarded, int broken) in new[] { (2, 0), (0, 1) })
            {
                g.World.Windows.Clear();
                var house = House(g, g.Now, boarded, broken);
                List<DecorPiece> pieces = g.StreetDecor.WindowsOf(house.Chunk, house.Block, g.Now);
                Visit(g, house, g.Now);
                Assert.AreEqual(pieces.Count, g.World.Windows.Count);
                foreach (DecorPiece p in pieces)
                {
                    PlanWindow w = StreetDecor.WindowOf(house.Placed.Plan, p);
                    var site = new WindowSite(house.Placed, w);
                    WindowState s = g.World.WindowAt(w.Key);
                    Vec3 outside = site.At(0f, 1.6f, 6f), room = site.At(0f, 1.6f, -1f);
                    StandBefore(g, site);
                    if (p.Kind == DecorKind.BoardedWindow)
                    {
                        Assert.IsTrue(WindowRules.Hides(w, s) && !WindowRules.Passable(s));
                        Assert.IsTrue(g.Windows.Hidden(outside, room), "Nobody sees through the planks");
                        Assert.AreEqual(w.Fixed ? "fixed" : "boarded", g.OpenWindow(w.Key, .2).Code);
                        Assert.AreEqual("boarded", g.CanClimb(w.Key, out _, out _).Code);
                        StringAssert.Contains("no room for another plank", WindowRules.BoardProblem(s, g.Player.Inventory));
                    }
                    else
                    {
                        Assert.IsTrue(WindowRules.Broken(s) && WindowRules.Splinters(s) && WindowRules.Passable(s));
                        Assert.AreEqual("broken", g.OpenWindow(w.Key, .2).Code);
                        Assert.AreNotEqual("shut", g.CanClimb(w.Key, out _, out _).Code);
                    }
                }
                Leave(g, house.Placed);
                Assert.IsEmpty(g.World.Windows, "A house nobody touched leaves nothing to save");
            }
        }

        [Test]
        public void AWindowSomebodyChangedAndOneBehindAShutterStayAsTheyAre()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var house = House(g, g.Now, 2, 0);
            List<DecorPiece> pieces = g.StreetDecor.WindowsOf(house.Chunk, house.Block, g.Now);
            PlanWindow mine = StreetDecor.WindowOf(house.Placed.Plan, pieces[0]), shut = StreetDecor.WindowOf(house.Placed.Plan, pieces[1]);
            g.World.Windows[mine.Key] = new WindowState { Broken = true, Cleared = true, GlassHealth = 0f };
            g.Windows.Shuttered = w => w.Key == shut.Key;
            Visit(g, house, g.Now);
            Assert.AreEqual(0, WindowRules.Planks(g.World.WindowAt(mine.Key)));
            Assert.IsTrue(g.World.WindowAt(mine.Key).Cleared);
            Assert.IsNull(g.World.WindowAt(shut.Key));
            Assert.AreEqual(pieces.Count - 1, g.World.Windows.Count);
        }

        [Test]
        public void PlanksTakenOffDoNotComeBackAndTheOthersDo()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var house = House(g, g.Now, 2, 0);
            Visit(g, house, g.Now);
            int all = g.World.Windows.Count;
            WindowSite site = Boarded(g, house.Placed);
            StandBefore(g, site);
            Assert.IsTrue(g.Player.Inventory.TryAdd("hammer", 1));
            OpResult off = Keep(g, () => g.UnboardWindow(site.Key, .2));
            Assert.IsTrue(off.Ok, off.Message);
            for (int visit = 0; visit < 2; visit++)
            {
                Leave(g, house.Placed);
                Assert.AreEqual(1, g.World.Windows.Count, "Only what was done to it is remembered");
                Assert.AreEqual(0, WindowRules.Planks(g.World.WindowAt(site.Key)));
                Visit(g, house, g.Now);
                Assert.AreEqual(all, g.World.Windows.Count);
                Assert.AreEqual(0, WindowRules.Planks(g.World.WindowAt(site.Key)), "The planks stay off");
            }
            // A blow counts as much as the survivor's hands.
            WindowSite other = Boarded(g, house.Placed);
            WindowRules.Hit(g.World.WindowAt(other.Key), 30f, out _);
            Leave(g, house.Placed);
            Visit(g, house, g.Now);
            Assert.AreEqual(PlankRules.MaxPlanks * PlankRules.PlankHealth - 30f, g.World.WindowAt(other.Key).PlankHealth, .01f);
        }

        // ------------------------------------------------------------------ while it stands

        [Test]
        public void NobodyNailsUpAHouseThatStands_NotEvenOverASave()
        {
            GameSession g = OutbreakTests.StandAt(OutbreakTests.Start(OutbreakMode.FirstDays, 20261107, .25f), Middle + new Vec3(-9, 0, 8));
            double before = Moment(g, DistrictStage.Uneasy), after = Moment(g, DistrictStage.Fallen);
            var house = House(g, after, 2, 0);
            Assert.IsEmpty(g.StreetDecor.WindowsOf(house.Chunk, house.Block, before));
            Visit(g, house, before);
            Assert.IsEmpty(g.World.Windows);
            // The district falls while the survivor is inside. Making the house again changes nothing, nor does a save.
            Visit(g, house, after);
            Assert.IsEmpty(g.World.Windows);
            g = OutbreakTests.Reload(g);
            Visit(g, house, after);
            Assert.IsEmpty(g.World.Windows);
            Leave(g, house.Placed);
            Visit(g, house, after);
            Assert.GreaterOrEqual(g.World.Windows.Count, 2, "By the next visit they have been");
            string left = Text(g.World);
            g = OutbreakTests.Reload(g);
            Assert.AreEqual(left, Text(g.World));
            Leave(g, house.Placed);
            Assert.IsEmpty(g.World.Windows, "A loaded game forgets them as the other would have");
        }

        [Test]
        public void TheFallLeavesTheSurvivorsOwnHouseAlone()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            Assert.IsTrue(g.World.IsOwnHouse(g.World.Home.Plan));
            var house = House(g, g.Now, 2, 0);
            string id = house.Placed.Plan.Id;
            Assert.IsFalse(g.World.IsOwnHouse(id));
            var home = new Safehouse { Plan = id, Name = "Here", Position = house.Placed.Origin };
            List<DecorPiece> pieces = g.StreetDecor.WindowsOf(house.Chunk, house.Block, g.Now);

            // As in a save from before windows knew about the fall: from inside they were whole all along.
            g.World.Safehouse = home;
            Assert.IsTrue(pieces.TrueForAll(p => !StreetWindows.In(g.World, house.Chunk).Due(id, p)), "It looks so from afar too");
            Visit(g, house, g.Now);
            Assert.IsEmpty(g.World.Windows);
            Leave(g, house.Placed);
            Visit(g, house, g.Now);
            Assert.IsEmpty(g.World.Windows);

            // Once it is no home any more it is a house like the others.
            g.World.Safehouse = null;
            Leave(g, house.Placed);
            Visit(g, house, g.Now);
            Assert.AreEqual(pieces.Count, g.World.Windows.Count);

            // One that was nailed up when it became a home stays nailed up.
            string text = Text(g.World);
            g.World.Safehouse = home;
            Leave(g, house.Placed);
            Assert.AreEqual(text, Text(g.World));
            Assert.AreEqual(pieces.Count, StreetWindows.In(g.World, house.Chunk).Of(id).Count);
        }

        [Test]
        public void AHouseTheSurvivorBuiltIn_IsLeftAloneToo()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var house = House(g, g.Now, 2, 0);
            string id = house.Placed.Plan.Id;
            List<DecorPiece> pieces = g.StreetDecor.WindowsOf(house.Chunk, house.Block, g.Now);
            bool Painted() => pieces.Exists(p => StreetWindows.In(g.World, house.Chunk).Due(id, p));
            Assert.IsFalse(g.World.IsOwnHouse(id));
            Assert.IsTrue(Painted());

            // A bedroll of its own on the upper floor, in a house nobody has called home: a base all the same.
            var bed = new Structure { Id = g.World.Ids.Allocate(), DefId = "bed", Position = house.Placed.ToWorld(0f, 0f, 1), Health = 50f, State = StructureState.Complete };
            g.World.AddStructure(bed);
            Assert.IsTrue(bed.IsComplete);
            Assert.IsTrue(g.World.IsOwnHouse(id));
            Assert.IsFalse(Painted(), "Nor does it look so from the street");
            Visit(g, house, g.Now);
            Assert.IsEmpty(g.World.Windows);
            Leave(g, house.Placed);

            // Beside the house is not in it.
            g.World.RemoveStructure(bed.Id);
            bed.Position = house.Placed.ToWorld(0f, house.Placed.Plan.Depth * 0.5f + 2f, 0);
            g.World.AddStructure(bed);
            Assert.IsFalse(g.World.IsOwnHouse(id));
            Leave(g, house.Placed);
            Visit(g, house, g.Now);
            Assert.AreEqual(pieces.Count, g.World.Windows.Count);
        }

        [Test]
        public void AHouseBuiltIn_KeepsWhatWasFoundThere_WhileItsStreetIsNotLoaded()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var house = House(g, g.Now, 2, 0);
            string id = house.Placed.Plan.Id;
            Visit(g, house, g.Now);
            int found = g.World.Windows.Count;
            Assert.Greater(found, 0);
            g.World.AddStructure(new Structure { Id = g.World.Ids.Allocate(), DefId = "bed", Position = house.Placed.ToWorld(0f, 0f, 1), Health = 50f, State = StructureState.Complete, PlayerBuilt = true });
            g.FrontGone(id);
            Assert.AreEqual(found, g.World.Windows.Count, "it is lived in");

            // Loaded again at the other end of the world: nobody can tell yet whose house that is.
            var warnings = new List<string>();
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(g.World, "windows", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            var again = new GameSession(TestSupport.Content, loaded);
            Assert.IsNull(loaded.Layout.GetChunk(house.Chunk.X, house.Chunk.Z), "its street is not there yet");
            Assert.IsFalse(loaded.KnowsHouse(id));
            again.FrontGone(id);
            Assert.AreEqual(found, loaded.Windows.Count, "so nothing is forgotten");
            Assert.IsTrue(loaded.StandingFronts.Contains(id));
            loaded.Layout.EnsureChunk(house.Chunk.X, house.Chunk.Z);
            Assert.IsTrue(loaded.KnowsHouse(id));
            again.FrontGone(id);
            Assert.AreEqual(found, loaded.Windows.Count);
        }

        [Test]
        public void ItIsSavedInOrder_AndSavesFromBeforeItLoad()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var house = House(g, g.Now, 2, 0);
            Visit(g, house, g.Now);
            g.World.StandingFronts.Add("cb|a");
            g.World.StandingFronts.Add("cb|B");
            string first = SaveSerializer.Serialize(g.World, "windows", 1);
            var warnings = new List<string>();
            WorldState loaded = SaveSerializer.Deserialize(first, TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            Assert.AreEqual(Text(g.World), Text(loaded));
            JToken world = SaveSerializer.ParseObject(first)["payload"]["World"], again = SaveSerializer.ParseObject(SaveSerializer.Serialize(loaded, "windows", 1))["payload"]["World"];
            foreach (string part in new[] { "Windows", "StandingFronts" }) Assert.AreEqual(world[part].ToString(), again[part].ToString());
            CollectionAssert.AreEqual(g.World.StandingFronts.OrderBy(x => x, StringComparer.Ordinal), world["StandingFronts"].Select(t => (string)t));

            // An old save knows neither: its houses get what the street has shown on them all along.
            GameSession old = OutbreakTests.Start(OutbreakMode.WeeksLater);
            JToken before = SaveSerializer.ParseObject(SaveSerializer.Serialize(old.World, "windows", 1))["payload"]["World"];
            Assert.IsTrue(before["StandingFronts"] == null || before["StandingFronts"].Type == JTokenType.Null);
            old = OutbreakTests.Reload(old);
            Assert.IsEmpty(old.World.StandingFronts);
            Visit(old, house, old.Now);
            Assert.AreEqual(Text(g.World), Text(old.World));
        }

        [Test]
        public void WithoutAnOutbreakNothingHappensToAWindow()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.Off);
            PropPlacement b = Chunks(g).SelectMany(c => c.Blocks).First(x => x.Kind == "city_semi");
            g.FrontStands(BuildingPlans.PlaceCityBlock(b), null);
            Assert.IsEmpty(g.World.StandingFronts);
            Assert.IsEmpty(g.World.Windows);
        }

        // ------------------------------------------------------------------ from the street

        [Test]
        public void TheStreetShowsWhatBecameOfAWindow()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var house = House(g, g.Now, 0, 1);
            string id = house.Placed.Plan.Id;
            DecorPiece broken = g.StreetDecor.WindowsOf(house.Chunk, house.Block, g.Now).First(p => p.Kind == DecorKind.BrokenGlass);
            StreetWindows Seen() => StreetWindows.In(g.World, house.Chunk);

            // Nobody has been there: the piece is what there is to see.
            Assert.IsTrue(Seen().Due(id, broken) && Seen().Shattered(id, broken));
            Assert.IsFalse(Seen().Any);

            // It stands, and is on its way back to a far view: the state is shown instead, and the glass still lies on the pavement.
            Visit(g, house, g.Now);
            string key = StreetDecor.WindowOf(house.Placed.Plan, broken).Key;
            StreetWindows standing = Seen();
            Assert.IsFalse(standing.Due(id, broken));
            Assert.IsTrue(standing.Shattered(id, broken));
            Assert.IsTrue(standing.Of(id)[key].Broken);
            g.World.Windows[key].Broken = false;
            Assert.IsTrue(standing.Of(id)[key].Broken, "A copy, for another thread");
            g.World.Windows[key].Broken = true;
            Leave(g, house.Placed);
            Assert.IsTrue(Seen().Due(id, broken) && Seen().Of(id) == null);

            // The survivor nailed it up before anybody could break it.
            g.World.Windows[key] = new WindowState { PlankHealth = 200f };
            Assert.IsFalse(Seen().Due(id, broken) || Seen().Shattered(id, broken));
            Assert.AreEqual(2, WindowRules.Planks(Seen().Of(id)[key]));
            foreach (ChunkContent c in Chunks(g))
                if (c.Key != house.Chunk.Key) Assert.IsNull(StreetWindows.In(g.World, c).Of(id));
        }

        [Test]
        public void AHouseGivesWayToItsFarView_UnlessThatShowsOtherWindows()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var house = House(g, g.Now, 2, 0);
            string id = house.Placed.Plan.Id;
            StreetWindows Seen() => StreetWindows.In(g.World, house.Chunk);
            PlanWindow upstairs = PlanWindows.On(house.Placed.Plan, 1).First();

            // Visited and left as it was: the far view from before is right.
            StreetWindows before = Seen();
            Visit(g, house, g.Now);
            Assert.IsTrue(before.StillRight(g.World, id, true));
            // One that was made while the house stood has nothing of the fall on it.
            StreetWindows during = Seen();
            Assert.IsFalse(during.StillRight(g.World, id, true));

            // Planks taken off are gone from the far view too, and once it was made again it is right.
            WindowSite site = Boarded(g, house.Placed);
            StandBefore(g, site);
            Assert.IsTrue(g.Player.Inventory.TryAdd("hammer", 1));
            Assert.IsTrue(Keep(g, () => g.UnboardWindow(site.Key, .2)).Ok);
            Assert.IsFalse(before.StillRight(g.World, id, true));
            Leave(g, house.Placed);
            StreetWindows after = Seen();
            Visit(g, house, g.Now);
            Assert.IsTrue(after.StillRight(g.World, id, true));

            // A window upstairs is seen from the street as well; how firmly it is latched is not.
            WindowState state = g.World.Windows[upstairs.Key] = new WindowState { Open = true };
            Assert.IsFalse(after.StillRight(g.World, id, true));
            Leave(g, house.Placed);
            after = Seen();
            Visit(g, house, g.Now);
            state.Latch = !(state.Latch ?? false);
            state.GlassHealth -= 1f;
            Assert.IsTrue(after.StillRight(g.World, id, true));
            state.Open = false;
            Assert.IsFalse(after.StillRight(g.World, id, true));
            g.World.Windows.Remove(upstairs.Key);
            Assert.IsFalse(after.StillRight(g.World, id, true));
        }

        [Test]
        public void TheFarViewOfAHomeIsRight_OnceItWasMadeForAHome()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            var house = House(g, g.Now, 2, 0);
            string id = house.Placed.Plan.Id;
            StreetWindows stranger = StreetWindows.In(g.World, house.Chunk);
            g.World.Safehouse = new Safehouse { Plan = id, Name = "Here", Position = house.Placed.Origin };
            Visit(g, house, g.Now);
            Assert.IsFalse(stranger.StillRight(g.World, id, true), "It is nailed up there");
            Assert.IsTrue(StreetWindows.In(g.World, house.Chunk).StillRight(g.World, id, true));
            Assert.IsTrue(stranger.StillRight(g.World, id, false), "Where the fall did nothing there is no difference");
        }

        [Test]
        public void OneHouseHasTheWindowsItHasInItsStreet()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.WeeksLater);
            string Name(DecorPiece p) => $"{p.Kind} {p.At} {p.Seed} {p.Along}";
            foreach (ChunkContent c in Chunks(g))
            {
                List<DecorPiece> all = g.StreetDecor.For(c, g.Now).Where(StreetDecor.OnWindow).ToList();
                for (int i = 0; i < c.Blocks.Count; i++)
                {
                    if (all.All(p => p.Block != i) && i % 25 != 0) continue;
                    CollectionAssert.AreEqual(all.Where(p => p.Block == i).Select(Name), g.StreetDecor.WindowsOf(c, c.Blocks[i], g.Now).Select(Name));
                }
                Assert.AreEqual(all.Count, all.Select(p => (p.Block, p.Along)).Distinct().Count(), "A window is boarded up or broken, not both");
                foreach (DecorPiece p in all)
                {
                    PropPlacement b = c.Blocks[p.Block];
                    Vec3 local = WorldGenerator.Rotate(p.At - b.Position, -b.Yaw);
                    Assert.AreEqual(p.Along, local.X, .02f);
                }
            }
        }

        [Test]
        public void AFrontKnowsHowLargeTheWindowsOfTheFinishedHouseAre()
        {
            GameSession g = OutbreakTests.Start(OutbreakMode.Off);
            int windows = 0, narrower = 0;
            foreach (PropPlacement b in Chunks(g).SelectMany(c => c.Blocks).Where(b => b.Kind != "city_shed" && b.Kind != "city_church" && BuildingPlans.IsCityBlock(b.Kind)))
            {
                StreetFront front = BuildingPlans.FrontOf(b);
                BuildingPlan plan = BuildingPlans.PlaceCityBlock(b).Plan;
                foreach (PlanWindow w in PlanWindows.On(plan, 0).Where(w => w.OutZ > 0f))
                {
                    Assert.IsTrue(PlanWindows.TryFront(w.Key, out float along));
                    Assert.AreEqual(w.X, along, .051f);
                    float bay = front.Bays.First(x => Math.Abs(x - w.X) < .1f);
                    PlanOpening o = BuildingPlans.OpeningAt(front, bay, b.InteriorRevision);
                    Assert.AreEqual(w.Opening.Bottom, o.Bottom, .001f, $"{plan.Id} {front.Trade} at {bay}");
                    Assert.AreEqual(w.Opening.Top, o.Top, .001f, $"{plan.Id} {front.Trade} at {bay}");
                    Assert.LessOrEqual(w.Width, o.Width + .001f, plan.Id);
                    windows++;
                    if (w.Width < o.Width - .1f) narrower++;
                }
                foreach (PlanWindow w in PlanWindows.On(plan, 0).Where(w => w.OutZ <= 0f).Concat(PlanWindows.On(plan, 1))) Assert.IsFalse(PlanWindows.TryFront(w.Key, out _), w.Key);
            }
            Assert.Greater(windows, 400);
            // An inner wall that meets the front keeps a few of them narrow.
            Assert.Less(narrower, windows * .06f, $"{narrower} of {windows}");
        }
    }
}
