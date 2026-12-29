using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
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
    /// <summary>Windows: naming them, opening, breaking, boarding and climbing through, and the infected that come in by them.</summary>
    public class WindowTests
    {
        private const int Seed = 20261107;

        /// <summary>A coast game whose survivor stands in their own house, with its plan in the layout, nobody about and nothing in their way.</summary>
        private static GameSession AtHome(out PlacedPlan house)
        {
            GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            GameSession g = NewGameFactory.Create(TestSupport.Content, Seed, settings);
            house = BuildingPlans.LocateCityBlock(g.World.Layout, g.World.Home.Plan);
            g.City.Activate(house);
            Alone(g);
            return g;
        }

        private static void Alone(GameSession g)
        {
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
        }

        private static WorldState Reload(WorldState w)
        {
            var warnings = new List<string>();
            WorldState loaded = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "windows", 1), TestSupport.Content, warnings);
            Assert.IsEmpty(warnings);
            Assert.IsEmpty(SaveValidator.Validate(loaded));
            return loaded;
        }

        /// <summary>A window of the ground floor that a body gets through, with the room or the dress asked for.</summary>
        private static WindowSite Site(GameSession g, PlacedPlan house, Func<PlanWindow, bool> want = null)
        {
            foreach (PlanWindow w in PlanWindows.On(house.Plan, 0))
            {
                var site = new WindowSite(house, w);
                if (!w.Fixed && (want == null || want(w)) && g.Windows.TryWay(site, true, g.Windows.Ground, out _, out _, out _)) return site;
            }
            Assert.Fail("No such window in " + house.Plan.Id);
            return default;
        }

        private static void Stand(GameSession g, WindowSite site, bool inside, float away = 0.9f)
        {
            Vec3 at = site.At(0f, 0f, (site.Window.Wall.Thickness * 0.5f + away) * (inside ? -1f : 1f));
            if (!inside) at.Y = g.World.Layout.HeightAt(at.X, at.Z);
            g.Player.Position = at;
        }

        private static OpResult Keep(Func<OpResult> step, GameSession g, int most = 100)
        {
            OpResult r = OpResult.Fail("none", "");
            for (int i = 0; i < most; i++)
            {
                r = step();
                if (!r.Ok || r.Message.Length > 0) return r;
                g.World.Clock.Advance(0.2);
                g.Player.Vitals.Stamina = g.Player.Vitals.MaxStamina;
            }
            return r;
        }

        private static OpResult Open(GameSession g, string key) => Keep(() => g.OpenWindow(key, 0.2), g);

        private static OpResult Smash(GameSession g, string key)
        {
            g.Player.Vitals.Stamina = g.Player.Vitals.MaxStamina;
            g.Player.NextActionTime = 0;
            return g.StrikeWindow(key);
        }

        private static void Give(GameSession g, string item, int n) => Assert.IsTrue(g.Player.Inventory.TryAdd(item, n), item);

        private static bool Heard(GameSession g, float radius) => g.Zombies.Noise.Events.Any(n => Math.Abs(n.Radius - radius) < 0.01f);

        /// <summary>
        /// The house as the infected meet it: they see in through its windows but not through its walls, reach nobody through a
        /// pane or planks, and walk straight on until a wall holds them up.
        /// </summary>
        private sealed class HouseAdapter : IZombieWorldAdapter, IReachAdapter
        {
            private readonly GameSession _g;
            private readonly PlacedPlan _house;
            private readonly DirectZombieAdapter _direct = new DirectZombieAdapter();

            /// <summary>Every blow that was begun, and what it was meant for.</summary>
            public readonly List<ZombieDecision> Blows = new List<ZombieDecision>();

            public HouseAdapter(GameSession g, PlacedPlan house)
            {
                _g = g;
                _house = house;
            }

            public bool HasLineOfSight(ZombieState z, Vec3 target) => Clear(z.Position, target, 1.6f, 1.3f, w => true);
            public bool CanReach(ZombieState z, Vec3 target) => Clear(z.Position, target, 1.6f, 1.3f, w => WindowRules.Passable(_g.World.WindowAt(w.Key)));
            public ZombieNavStatus GetNavStatus(ZombieState z) => new ZombieNavStatus { ReachedDestination = _direct.GetNavStatus(z).ReachedDestination };

            public void Apply(ZombieState z, ZombieArchetype a, ZombieDecision d, float dt)
            {
                if (d.Attack) Blows.Add(d);
                Vec3 before = z.Position;
                _direct.Apply(z, a, d, dt);
                if (Clear(before, z.Position, 0.5f, 0.5f, w => false)) return;
                z.Position = before;
            }

            private bool Clear(Vec3 from, Vec3 to, float fromUp, float toUp, Func<PlanWindow, bool> passes)
            {
                _house.ToPlan(from, out float x0, out float z0, out _);
                _house.ToPlan(to, out float x1, out float z1, out _);
                float y0 = from.Y + fromUp - _house.Origin.Y - _house.Plan.GroundFloorY, y1 = to.Y + toUp - _house.Origin.Y - _house.Plan.GroundFloorY;
                foreach (PlanWall w in _house.Plan.Walls)
                {
                    if (w.Floor != 0 || !w.Exterior) continue;
                    float a = w.AlongX ? z0 - w.Z0 : x0 - w.X0, b = w.AlongX ? z1 - w.Z0 : x1 - w.X0;
                    if (a * b > 0f || Math.Abs(a - b) < 1e-5f) continue;
                    float t = a / (a - b), u = w.AlongX ? x0 + (x1 - x0) * t - Math.Min(w.X0, w.X1) : z0 + (z1 - z0) * t - Math.Min(w.Z0, w.Z1), y = y0 + (y1 - y0) * t;
                    if (u < 0f || u > w.Length) continue;
                    PlanOpening o = w.Openings.Find(x => x.Kind == PlanOpeningKind.Window && Math.Abs(u - x.Center) < x.Width * 0.5f && y > x.Bottom && y < x.Top);
                    if (o == null || !passes(PlanWindows.Of(_house.Plan, w, o))) return false;
                }
                return true;
            }
        }

        [Test]
        public void PlanksAndDrawnCurtains_KeepTheDaylightOut()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house, w => w.Dress == WindowDress.Curtains && !w.DrawnAtFirst);
            float bare = WindowRules.Light(site.Window, null), drawn = WindowRules.Light(site.Window, new WindowState { Drawn = true }),
                two = WindowRules.Light(site.Window, new WindowState { PlankHealth = 2 * PlankRules.PlankHealth }), four = WindowRules.Light(site.Window, new WindowState { PlankHealth = 4 * PlankRules.PlankHealth });
            Assert.AreEqual(1f, bare, 1e-4f);
            Assert.Less(drawn, 0.3f);
            Assert.Less(two, 0.7f);
            Assert.Less(four, two);
            Assert.Greater(four, 0f, "slits between them");
            var changed = new Dictionary<string, WindowState>();
            foreach (PlanWindow w in PlanWindows.On(house.Plan, 0)) changed[w.Key] = new WindowState { PlankHealth = 4 * PlankRules.PlankHealth };
            Assert.Less(Total(RoomLight.Daylight(house.Plan, 0, changed)), Total(RoomLight.Daylight(house.Plan, 0)) * 0.6f);
        }

        [Test]
        public void ABoardedUpFloor_IsDimAndNotBlack()
        {
            AtHome(out PlacedPlan house);
            var changed = new Dictionary<string, WindowState>();
            foreach (PlanWindow w in PlanWindows.On(house.Plan, 0)) changed[w.Key] = new WindowState { PlankHealth = 4 * PlankRules.PlankHealth };
            RoomLightMap bare = RoomLight.Daylight(house.Plan, 0), shut = RoomLight.Daylight(house.Plan, 0, changed);
            foreach (PlanWindow w in PlanWindows.On(house.Plan, 0))
            {
                float x = w.X - w.OutX * 1.2f, z = w.Z - w.OutZ * 1.2f, before = bare.At(x, z, out _, out _), after = shut.At(x, z, out _, out _);
                Assert.Less(after, before * 0.45f, w.Key + " lets too much in");
                Assert.Greater(after, 0.08f, w.Key + " leaves nothing to see by");
            }
        }

        [Test]
        public void ACrouchingSurvivor_IsLookedForLower_AndOnlyTheSurvivor()
        {
            GameSession g = AtHome(out PlacedPlan _);
            float standing = g.SeenHeight(g.Player.Position);
            g.ReportPlayerTransform(g.Player.Position, 0f, new PlayerActivity { Crouching = true });
            Assert.Less(g.SeenHeight(g.Player.Position), 0.9f, "under a sill");
            Assert.AreEqual(standing, g.SeenHeight(g.Player.Position + new Vec3(3f, 0f, 0f)), 1e-4f);
        }

        // All the light on a map (its first value; the others are where it comes from).
        private static double Total(RoomLightMap map)
        {
            double sum = 0;
            for (int i = 0; i < map.Data.Length; i += 4) sum += map.Data[i] * map.Data[i];
            return sum;
        }

        private static ZombieState Hunter(GameSession g, PlacedPlan house, WindowSite site, float away = 2.2f)
        {
            g.Zombies.Adapter = new HouseAdapter(g, house);
            g.World.Settings.Nerves = false;
            Vec3 at = site.At(0f, 0f, site.Window.Wall.Thickness * 0.5f + away);
            at.Y = g.World.Layout.HeightAt(at.X, at.Z);
            ZombieState z = g.Zombies.Spawn(at, "wanderer", new DeterministicRandom(7));
            // Its first thought would make up for a wait that depends on its id: the seconds here count from now.
            z.Lag = 0f;
            Vec3 to = site.Middle - at;
            z.Yaw = (float)(Math.Atan2(to.X, to.Z) * 180.0 / Math.PI);
            return z;
        }

        private static void Think(GameSession g, double seconds, Func<bool> until = null)
        {
            for (double t = 0; t < seconds && (until == null || !until()); t += 0.1)
            {
                g.World.Clock.Advance(0.1);
                g.Zombies.Tick(0.1);
            }
        }

        // ------------------------------------------------------------------ names

        private static List<BuildingPlan> SomeOfEachKind()
        {
            var plans = new List<BuildingPlan> { BuildingPlans.MillbrookApartments(), BuildingPlans.Get(BuildingPlans.CityPlanId(BuildingPlans.SupermarketKind, "test", "Test Supermarket", 1)) };
            for (int floors = 3; floors <= 6; floors++) plans.Add(BuildingPlans.Get(BuildingPlans.CityPlanId(BuildingPlans.FlatsKind, "test" + floors, "Test Flats", floors)));
            foreach (bool coast in new[] { false, true })
            {
                WorldLayout l = coast ? WorldGenerator.Generate(Seed, 3, WorldGenerator.CurrentBasinParcelRevision, coast: true, northbridge: true, hillside: true) : WorldGenerator.Generate(Seed, 3);
                int cx = WorldLayout.ChunkOf(l.PlayerSpawn.X), cz = WorldLayout.ChunkOf(l.PlayerSpawn.Z);
                foreach ((int x, int z) in coast ? new[] { (cx, cz), (cx + 1, cz), (cx, cz + 1) } : new[] { (78, 59), (65, 66), (60, 58) })
                {
                    ChunkContent c = l.EnsureChunk(x, z);
                    plans.AddRange(c.Plans.Select(p => p.Plan));
                    plans.AddRange(c.Blocks.Select(BuildingPlans.PlaceCityBlock).Where(p => p != null).Select(p => p.Plan));
                }
            }
            return plans.GroupBy(p => p.Id).Select(p => p.First()).ToList();
        }

        [Test]
        public void EveryWindowHasANameOfItsOwn_WhateverOrderThePlanListsItsWallsIn()
        {
            int windows = 0, dressed = 0;
            foreach (BuildingPlan plan in SomeOfEachKind())
            {
                List<PlanWindow> all = Enumerable.Range(0, plan.Floors).SelectMany(f => PlanWindows.On(plan, f)).ToList();
                windows += all.Count;
                dressed += all.Count(w => w.Dress != WindowDress.None);
                Assert.AreEqual(plan.Walls.Where(w => w.Exterior).Sum(w => w.Openings.Count(o => o.Kind == PlanOpeningKind.Window)), all.Count, plan.Id);
                Assert.AreEqual(all.Count, all.Select(w => w.Key).Distinct().Count(), plan.Id);
                foreach (PlanWindow w in all)
                {
                    Assert.IsTrue(PlanWindows.TryKey(w.Key, out string id, out int floor), w.Key);
                    Assert.AreEqual(plan.Id, id);
                    Assert.AreEqual(w.Floor, floor);
                    Assert.AreSame(w, PlanWindows.Find(plan, w.Key));
                    Assert.AreEqual(plan.Id, AlarmRules.BuildingOf(w.Key));
                    if (!plan.DomesticRevision) Assert.AreEqual(WindowDress.None, w.Dress);
                }
                BuildingPlan again = BuildingPlans.Get(plan.Id);
                if (ReferenceEquals(again, plan) || all.Any(w => w.Key.Contains(".2"))) continue;
                again.Walls.Reverse();
                foreach (PlanWall w in again.Walls) w.Openings.Reverse();
                CollectionAssert.AreEquivalent(all.Select(w => w.Key), Enumerable.Range(0, plan.Floors).SelectMany(f => PlanWindows.On(again, f)).Select(w => w.Key));
            }
            Assert.Greater(windows, 1000);
            Assert.Greater(dressed, 100);
        }

        [Test]
        public void ABodyLandsInTheRoomBehindMostWindows_ClearOfWhatStandsThere()
        {
            WorldState world = TestSupport.BareWorld();
            var map = new WindowMap(world, TestSupport.Content);
            int through = 0, all = 0;
            var reasons = new HashSet<string>();
            foreach (BuildingPlan plan in SomeOfEachKind())
            {
                var placed = new PlacedPlan { Plan = plan, Origin = new Vec3(500f, 10f, 700f), Yaw = 30f };
                foreach (PlanWindow w in PlanWindows.On(plan, 0))
                {
                    var site = new WindowSite(placed, w);
                    all++;
                    if (!map.TryWay(site, true, p => placed.Origin.Y, out Vec3 from, out Vec3 to, out string problem))
                    {
                        reasons.Add(problem);
                        Assert.IsFalse(problem.Contains("A dining stands") || problem.Contains("_"), problem);
                        Assert.IsNotEmpty(problem);
                        continue;
                    }
                    through++;
                    Assert.Greater(site.Outward(from), 0f);
                    Assert.Less(site.Outward(to), 0f);
                    placed.ToPlan(to, out float x, out float z, out int floor);
                    PlanRoom room = plan.RoomAt(0, x, z);
                    Assert.IsNotNull(room, w.Key);
                    Assert.AreEqual(0, floor);
                    foreach (PlanDecor d in plan.Decor.Where(d => d.Floor == 0 && d.TryBody(out _)))
                    {
                        d.TryBody(out Vec3 size);
                        Vec3 local = WorldGenerator.Rotate(new Vec3(x - d.X, 0f, z - d.Z), -d.Yaw);
                        Assert.IsFalse(Math.Abs(local.X) < size.X * 0.5f + 0.2f && Math.Abs(local.Z) < size.Z * 0.5f + 0.2f, $"{w.Key} lands in a {d.Kind}");
                    }
                }
            }
            TestContext.WriteLine($"{through} of {all} ground-floor windows can be climbed through; the others: {string.Join(" / ", reasons)}");
            Assert.Greater(through, all * 0.75f);
        }

        [Test]
        public void NobodyClimbsThroughATelevision_ButItCanBeTakenAway()
        {
            WorldState world = TestSupport.BareWorld();
            var map = new WindowMap(world, TestSupport.Content);
            int found = 0;
            foreach (BuildingPlan plan in SomeOfEachKind())
            {
                var placed = new PlacedPlan { Plan = plan, Origin = new Vec3(500f, 10f, 700f), Yaw = 30f };
                foreach (PlanWindow w in PlanWindows.On(plan, 0))
                {
                    // Right behind the middle of the pane, with its back to it.
                    int tv = plan.Decor.FindIndex(d => d.Kind == "tv" && d.Floor == 0 && Math.Abs((d.X - w.X) * w.OutZ + (d.Z - w.Z) * w.OutX) < 0.3f && (d.X - w.X) * w.OutX + (d.Z - w.Z) * w.OutZ < 0f && (d.X - w.X) * w.OutX + (d.Z - w.Z) * w.OutZ > -0.6f);
                    if (tv < 0 || w.Width > 2f || w.Opening.Bottom > 0.95f) continue;
                    found++;
                    var site = new WindowSite(placed, w);
                    Assert.IsFalse(map.TryWay(site, true, p => placed.Origin.Y, out _, out _, out string problem), w.Key);
                    Assert.AreEqual("A television stands in the way inside.", problem);
                    world.RemovedFittings.Add(WorldState.FittingKey(plan.Id, tv, "tv"));
                    if (map.TryWay(site, true, p => placed.Origin.Y, out _, out _, out problem)) return;
                }
            }
            Assert.Greater(found, 0, "a television before a window somewhere");
            Assert.Fail("no window is free once its television is gone");
        }

        // ------------------------------------------------------------------ the survivor

        [Test]
        public void OpeningAWindow_IsQuietButALatchKeepsStrangersOut()
        {
            GameSession g = AtHome(out PlacedPlan house);
            int latched = 0, all = 0;
            foreach (PlanWindow w in PlanWindows.On(house.Plan, 0))
            {
                if (w.Fixed) continue;
                var site = new WindowSite(house, w);
                Stand(g, site, false);
                bool locked = WindowRules.Latched(g.World.Seed, w, null);
                OpResult r = Open(g, w.Key);
                Assert.AreEqual(!locked, r.Ok, r.Message);
                if (locked)
                {
                    StringAssert.Contains("latched", r.Message);
                    latched++;
                }
                all++;
                Stand(g, site, true);
                if (locked) Assert.IsTrue(Open(g, w.Key).Ok, "From inside a latch is no matter.");
                Assert.IsFalse(Heard(g, WindowRules.BreakNoise));
                Assert.IsTrue(g.World.WindowAt(w.Key).Open);
                Assert.IsTrue(g.CloseWindow(w.Key).Ok);
                Stand(g, site, false);
                Assert.AreEqual("latched", g.OpenWindow(w.Key, 0.2).Code, "Shut from inside it is latched.");
            }
            Assert.Greater(all, 2);
            Assert.Less(latched, all);
            var plan = new PlanWindow { Opening = new PlanOpening { Width = 1.6f, Bottom = 0.9f, Top = 2.3f } };
            int share = 0;
            for (int i = 0; i < 1000; i++)
            {
                plan.Key = "x:window:0:n" + i;
                if (WindowRules.Latched(1, plan, null)) share++;
            }
            Assert.That(share, Is.InRange(250, 350));
        }

        [Test]
        public void BreakingAWindow_IsLoudAndCutsABareHand_AndTheSplintersCutAClimber()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            Stand(g, site, false);
            Assert.AreEqual("shut", g.CanClimb(site.Key, out _, out _).Code);
            Assert.AreEqual("clear", g.ClearWindow(site.Key, 0.2).Code);
            int cuts = 0;
            for (int i = 0; i < 400; i++)
            {
                g.World.Windows.Clear();
                g.Player.Vitals.Wounds.Clear();
                Assert.IsTrue(Smash(g, site.Key).Ok);
                cuts += g.Player.Vitals.Wounds.Count(w => w.Kind == WoundKind.Shard);
                g.Player.Vitals.Health = g.Player.Vitals.MaxHealth;
            }
            Assert.That(cuts, Is.InRange(100, 180), "About a third of bare-handed blows.");
            Assert.IsTrue(Heard(g, WindowRules.BreakNoise));
            Give(g, "hammer", 1);
            for (int i = 0; i < 60; i++)
            {
                g.World.Windows.Clear();
                g.Player.Vitals.Wounds.Clear();
                Assert.IsTrue(Smash(g, site.Key).Ok);
                Assert.IsEmpty(g.Player.Vitals.Wounds, "A hammer keeps the hand out of it.");
            }
            int climbs = 0;
            for (int i = 0; i < 400; i++)
            {
                g.Player.Vitals.Wounds.Clear();
                g.Player.Vitals.Stamina = 100f;
                g.ClimbedThrough(site.Key);
                climbs += g.Player.Vitals.Wounds.Count;
            }
            Assert.That(climbs, Is.InRange(65, 135), "About a quarter of the climbs over splinters.");
            Assert.IsTrue(g.CanClimb(site.Key, out Vec3 from, out Vec3 to).Ok);
            Assert.Greater(site.Outward(from), 0f);
            Assert.Less(site.Outward(to), 0f);
            OpResult cleared = Keep(() => g.ClearWindow(site.Key, 0.2), g);
            Assert.IsTrue(cleared.Ok, cleared.Message);
            Assert.IsTrue(g.World.WindowAt(site.Key).Cleared);
            g.Player.Vitals.Wounds.Clear();
            for (int i = 0; i < 100; i++) g.ClimbedThrough(site.Key);
            Assert.IsEmpty(g.Player.Vitals.Wounds);
        }

        [Test]
        public void PlanksGoUpAndComeDown_AsOnADoor()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            Stand(g, site, true);
            StringAssert.Contains("plank", g.BoardWindow(site.Key, 0.2).Message);
            Give(g, DismantleRules.PlankItem, 6);
            Give(g, DismantleRules.NailItem, 12);
            Assert.AreEqual("tool_required", g.BoardWindow(site.Key, 0.2).Code);
            Give(g, "hammer", 1);
            Assert.IsTrue(Open(g, site.Key).Ok);
            StringAssert.Contains("Close", g.BoardWindow(site.Key, 0.2).Message);
            Assert.IsTrue(g.CloseWindow(site.Key).Ok);
            for (int i = 1; i <= PlankRules.MaxPlanks; i++)
            {
                OpResult r = Keep(() => g.BoardWindow(site.Key, 0.2), g);
                Assert.IsTrue(r.Ok, r.Message);
                Assert.AreEqual(i, WindowRules.Planks(g.World.WindowAt(site.Key)));
            }
            Assert.AreEqual(2, g.Player.Inventory.Available(DismantleRules.PlankItem));
            Assert.AreEqual(4, g.Player.Inventory.Available(DismantleRules.NailItem));
            Assert.IsFalse(Keep(() => g.BoardWindow(site.Key, 0.2), g).Ok, "No room for a fifth.");
            Assert.AreEqual("boarded", g.CanClimb(site.Key, out _, out _).Code);
            Assert.AreEqual("boarded", g.OpenWindow(site.Key, 0.2).Code);
            Assert.AreEqual("tool_required", Smash(g, site.Key).Code);
            OpResult off = Keep(() => g.UnboardWindow(site.Key, 0.2), g);
            Assert.IsTrue(off.Ok, off.Message);
            Assert.AreEqual(4, g.Player.Inventory.Available(DismantleRules.PlankItem));
            Assert.AreEqual(8, g.Player.Inventory.Available(DismantleRules.NailItem));
            Assert.AreEqual(0, WindowRules.Planks(g.World.WindowAt(site.Key)));
        }

        [Test]
        public void UpstairsNobodyClimbsOut_UnlessSomethingStandsUnderTheWindow()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = default;
            foreach (PlanWindow w in PlanWindows.On(house.Plan, 1))
            {
                var s = new WindowSite(house, w);
                if (!w.Fixed && g.Windows.TryWay(s, false, p => house.Origin.Y + house.Plan.FloorY(1), out _, out _, out _)) site = s;
            }
            Assert.IsTrue(site.Valid);
            Stand(g, site, true);
            Assert.IsTrue(Open(g, site.Key).Ok);
            OpResult r = g.CanClimb(site.Key, out _, out _);
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("down to the ground", r.Message);
            // A truck, a stack of crates: whatever the game finds under the window.
            g.Footing = at => site.SillY - 1.2f;
            Assert.IsTrue(g.CanClimb(site.Key, out _, out Vec3 to).Ok);
            Assert.AreEqual(site.SillY - 1.2f, to.Y, 0.01f);
        }

        [Test]
        public void AWindowPutBackAsItWas_IsForgotten()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house, w => w.Dress == WindowDress.Curtains);
            var seen = new List<WindowChange>();
            g.Events.Subscribe<WindowChanged>(e => seen.Add(e.Change));
            Stand(g, site, false);
            Assert.AreEqual("outside", g.DrawCurtain(site.Key).Code);
            Stand(g, site, true);
            Assert.IsEmpty(g.World.Windows);
            Assert.IsTrue(g.DrawCurtain(site.Key).Ok);
            Assert.IsTrue(WindowRules.Hides(site.Window, g.World.WindowAt(site.Key)));
            Assert.AreEqual(1, g.World.Windows.Count);
            Assert.IsTrue(g.DrawCurtain(site.Key).Ok);
            Assert.IsEmpty(g.World.Windows);
            CollectionAssert.AreEqual(new[] { WindowChange.Curtain, WindowChange.Curtain }, seen);
        }

        [Test]
        public void AShopWindowBrokenFromOutside_SetsOffItsAlarm()
        {
            GameSession g = AtHome(out PlacedPlan house);
            g.World.Settings.Outbreak = Domain.Outbreak.OutbreakMode.Off;
            WindowSite site = Site(g, house);
            int seed = Enumerable.Range(1, 4000).First(s => AlarmRules.Armed(s, house.Plan.Id, AlarmRules.IsShop(house.Plan, true)));
            var w = new WorldState(seed, g.World.Settings, new SimulationClock(), new IdAllocator()) { Layout = g.World.Layout, Player = g.Player };
            var armed = new GameSession(TestSupport.Content, w);
            armed.City.Activate(house);
            Stand(armed, site, true);
            Assert.IsTrue(Smash(armed, site.Key).Ok);
            Assert.IsEmpty(w.Alarms, "From inside nobody breaks in.");
            w.Windows.Clear();
            Stand(armed, site, false);
            Assert.IsTrue(Smash(armed, site.Key).Ok);
            Assert.AreEqual(1, w.Alarms.Count);
            Assert.Less(site.Outward(w.Alarms[0].Position), 0f, "Its panel hangs inside.");
        }

        // ------------------------------------------------------------------ sight and sound

        [Test]
        public void CurtainsAndThreePlanksHide_GlassAndTwoPlanksDoNot()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house, w => w.Dress == WindowDress.Curtains);
            Stand(g, site, true, 1.5f);
            ZombieState z = Hunter(g, house, site, 4f);
            Assert.IsTrue(g.Zombies.Sees(z, g.Player.Position), "Glass hides nobody.");
            g.World.Windows[site.Key] = new WindowState { Drawn = true };
            Assert.IsFalse(g.Zombies.Sees(z, g.Player.Position));
            g.World.Windows[site.Key] = new WindowState { Drawn = true, Broken = true };
            Assert.IsFalse(g.Zombies.Sees(z, g.Player.Position), "A curtain hides behind a broken pane too.");
            g.World.Windows[site.Key] = new WindowState { PlankHealth = 2 * PlankRules.PlankHealth };
            Assert.IsTrue(g.Zombies.Sees(z, g.Player.Position));
            g.World.Windows[site.Key] = new WindowState { PlankHealth = 3 * PlankRules.PlankHealth };
            Assert.IsFalse(g.Zombies.Sees(z, g.Player.Position));
        }

        [Test]
        public void ANoiseCarriesFurtherThroughABrokenWindow()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            Stand(g, site, true);
            Vec3 outside = site.At(0f, 0f, 15f);
            bool Hears()
            {
                g.Zombies.Noise.Expire(1e9);
                g.EmitNoise(g.Player.Position, 21f, "test");
                return g.Zombies.Noise.TryHear(outside, 1f, out _);
            }
            Assert.IsFalse(Hears());
            g.World.Windows[site.Key] = new WindowState { Broken = true };
            Assert.IsTrue(Hears());
            g.World.Windows[site.Key].PlankHealth = 3 * PlankRules.PlankHealth;
            Assert.IsFalse(Hears(), "Boards keep it in.");
        }

        // ------------------------------------------------------------------ the infected

        [Test]
        public void TheInfectedBreakThePlanksThenTheGlass_AndClimbIn()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            g.World.Windows[site.Key] = new WindowState { PlankHealth = PlankRules.PlankHealth };
            Stand(g, site, true, 3f);
            ZombieState z = Hunter(g, house, site);
            var told = new List<string>();
            var seen = new List<WindowChange>();
            g.Events.Subscribe<Notification>(n => told.Add(n.Message));
            g.Events.Subscribe<WindowChanged>(e => seen.Add(e.Change));
            Think(g, 5);
            Assert.AreEqual(site.Key, z.AtWindow, "It is held up at the window and starts on it.");
            WindowState s = g.World.WindowAt(site.Key);
            Assert.IsFalse(s.Broken);
            Think(g, 30, () => s.PlankHealth <= 0f);
            Assert.LessOrEqual(s.PlankHealth, 0f);
            Assert.IsFalse(s.Broken, "The planks take the blows first.");
            Think(g, 30, () => s.Broken);
            Assert.IsTrue(s.Broken);
            Assert.Greater(site.Outward(z.Position), 0f, "Still outside.");
            Think(g, 6, () => z.IsClimbing);
            Assert.IsTrue(z.IsClimbing);
            Assert.IsTrue(g.Zombies.SomeoneIn(site.Key));
            Stand(g, site, true);
            Assert.AreEqual("blocked", g.CanClimb(site.Key, out _, out _).Code);
            Stand(g, site, true, 3f);
            double began = g.Now;
            Think(g, 6, () => !z.IsClimbing);
            Assert.AreEqual(WindowRules.InfectedClimbSeconds, g.Now - began, 0.25);
            Assert.Less(site.Outward(z.Position), 0f, "It is in the room.");
            Assert.AreEqual("", z.AtWindow);
            CollectionAssert.Contains(seen, WindowChange.Unboarded);
            CollectionAssert.Contains(seen, WindowChange.Broken);
            Assert.IsTrue(told.Any(t => t.Contains("climbing in")), string.Join("\n", told));
        }

        [Test]
        public void WhileOneBeatsAtIt_AWindowIsOfferedBoardedUpAndShut_AndRefusesWithAReasonOnceItIsInIt()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            Give(g, "hammer", 1);
            Give(g, DismantleRules.PlankItem, 4);
            Give(g, DismantleRules.NailItem, 12);
            Stand(g, site, true);
            ZombieState z = Hunter(g, house, site);
            Reached Taken() => ReachRules.InFight(KeyTarget.Window, true, false, false, false, g.WindowBlocked(site.Key, z.Id));
            Think(g, 5, () => z.AtWindow == site.Key && site.DistanceTo(z.Position) <= ZombieSystem.StrikeReach);
            Assert.AreEqual(site.Key, z.AtWindow);
            Assert.IsTrue(StealthRules.Pressed(g.World, g.Player.Position, ReachRules.FightRange), "It is after the survivor, a step from the glass.");
            Assert.AreEqual(Reached.Offered, Taken());
            OpResult nailed = Keep(() => g.BoardWindow(site.Key, 0.2), g);
            Assert.IsTrue(nailed.Ok, nailed.Message);
            Assert.AreEqual(1, WindowRules.Planks(g.World.WindowAt(site.Key)), "A plank goes up in its face.");

            WindowState s = g.World.WindowAt(site.Key);
            s.PlankHealth = 0f;
            s.Open = true;
            Assert.AreEqual(Reached.Offered, Taken());
            OpResult shut = g.CloseWindow(site.Key);
            Assert.IsTrue(shut.Ok, shut.Message);

            s = g.World.WindowAt(site.Key);
            if (s == null) g.World.Windows[site.Key] = s = new WindowState();
            s.Open = true;
            Assert.IsTrue(g.Zombies.ClimbThrough(z, site.Key));
            Assert.AreEqual(Reached.Unnamed, Taken(), "Its name gives way to what climbs in,");
            foreach (OpResult r in new[] { g.CloseWindow(site.Key), g.CanClimb(site.Key, out _, out _) }) Assert.AreEqual("blocked", r.Code, "and its keys say why not.");
            s.Open = false;
            s.Broken = true;
            StringAssert.Contains("climbing", g.BoardWindow(site.Key, 0.2).Message);

            Think(g, 6, () => !z.IsClimbing);
            Assert.Less(site.Outward(z.Position), 0f);
            Assert.AreEqual(Reached.Unnamed, Taken(), "It stands in the room before the window.");
            Assert.IsFalse(g.WindowBlocked(site.Key, EntityId.None), "With nobody in front of the survivor the window is free again.");
            Stand(g, site, false);
            Assert.IsFalse(g.WindowBlocked(site.Key, z.Id), "From outside it is behind the window, not before it.");
        }

        [Test]
        public void APlankBegunAtTheFirstBlow_IsUpBeforeTheGlassGives([Values(0.9f, 1.05f, 1.3f)] float away)
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            Give(g, "hammer", 1);
            Give(g, DismantleRules.PlankItem, 4);
            Give(g, DismantleRules.NailItem, 12);
            Stand(g, site, true, away);
            Hunter(g, house, site);
            Think(g, 10, () => (g.World.WindowAt(site.Key)?.GlassHealth ?? WindowRules.GlassHealth) < WindowRules.GlassHealth);
            Assert.Less(g.World.WindowAt(site.Key).GlassHealth, WindowRules.GlassHealth, "It beats at the glass.");
            OpResult nailed = Keep(() =>
            {
                OpResult r = g.BoardWindow(site.Key, 0.2);
                g.Zombies.Tick(0.2);
                return r;
            }, g, 20);
            Assert.IsTrue(nailed.Ok, nailed.Message);
            Assert.AreEqual(1, WindowRules.Planks(g.World.WindowAt(site.Key)));
            Assert.IsFalse(WindowRules.Broken(g.World.WindowAt(site.Key)), "Three blows break it, the plank takes less.");
        }

        [Test]
        public void OneThrownBack_ComesUpToTheWindowBeforeItStrikesAgain()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            g.World.Windows[site.Key] = new WindowState { PlankHealth = PlankRules.PlankHealth };
            Stand(g, site, true, 3f);
            ZombieState z = Hunter(g, house, site);
            Think(g, 5);
            Assert.AreEqual(site.Key, z.AtWindow);
            WindowState s = g.World.WindowAt(site.Key);
            Vec3 thrown = site.At(0f, 0f, 3.1f);
            thrown.Y = z.Position.Y;
            z.Position = thrown;
            z.AttackCooldown = 0f;
            float planks = s.PlankHealth, struckFrom = -1f;
            Think(g, 10, () =>
            {
                if (s.PlankHealth < planks && struckFrom < 0f) struckFrom = site.DistanceTo(z.Position);
                return struckFrom >= 0f;
            });
            Assert.AreEqual(site.Key, z.AtWindow, "It stays with its window.");
            Assert.GreaterOrEqual(struckFrom, 0f, "It strikes again,");
            Assert.LessOrEqual(struckFrom, ZombieSystem.StrikeReach + 0.01f, "and not from where it was thrown to.");
        }

        [Test]
        public void OneThatCannotGetQuiteThere_StrikesAllTheSame_OrGivesUp()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            g.World.Windows[site.Key] = new WindowState { PlankHealth = PlankRules.PlankHealth };
            Stand(g, site, true, 3f);
            ZombieState z = Hunter(g, house, site);
            Think(g, 5);
            Assert.AreEqual(site.Key, z.AtWindow);
            WindowState s = g.World.WindowAt(site.Key);
            // Something stands under the window: a step out of reach, and no nearer.
            Vec3 kept = site.At(0f, 0f, 1.9f);
            kept.Y = z.Position.Y;
            Assert.Greater(site.DistanceTo(kept), ZombieSystem.StrikeReach);
            Assert.Less(site.DistanceTo(kept), ZombieSystem.BreachReach);
            z.StallTime = 0f;
            z.LastGoalDistance = -1f;
            z.AttackCooldown = 0f;
            float planks = s.PlankHealth;
            for (int i = 0; i < 60 && s.PlankHealth >= planks; i++)
            {
                z.Position = kept;
                g.Zombies.Tick(0.1);
            }
            Assert.Less(s.PlankHealth, planks, "It does not stand there for good.");
        }

        [Test]
        public void OneKeptOffAnOpenWindow_ClimbsFromWhereItIs_OrGoesElsewhere()
        {
            foreach (float off in new[] { 2.25f, 2.8f })
            {
                GameSession g = AtHome(out PlacedPlan house);
                WindowSite site = Site(g, house);
                g.World.Windows[site.Key] = new WindowState { PlankHealth = PlankRules.PlankHealth };
                Stand(g, site, true, 3f);
                ZombieState z = Hunter(g, house, site);
                Think(g, 5);
                Assert.AreEqual(site.Key, z.AtWindow);
                WindowState s = g.World.WindowAt(site.Key);
                s.PlankHealth = 0f;
                s.Broken = true;
                z.StallTime = 0f;
                z.LastGoalDistance = -1f;
                // Something stands under the window and keeps it from the sill.
                Vec3 kept = site.At(0f, 0f, off + site.Window.Wall.Thickness * 0.5f);
                kept.Y = z.Position.Y;
                bool there = true;
                for (int i = 0; i < 60 && there; i++)
                {
                    z.Position = kept;
                    g.Zombies.Tick(0.1);
                    there = z.AtWindow == site.Key && !z.IsClimbing;
                }
                Assert.IsFalse(there, off + " m off it still stands before the open window");
                Assert.AreEqual(off <= ZombieSystem.BreachReach, z.IsClimbing);
            }
        }

        [Test]
        public void OneThatCrawls_LeavesTheWindowsAlone()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            g.World.Windows[site.Key] = new WindowState { Open = true };
            Stand(g, site, true, 3f);
            ZombieState z = Hunter(g, house, site);
            g.Zombies.Become(z, InfectedKinds.Crawler);
            Think(g, 20, () => z.IsClimbing || z.AtWindow.Length > 0);
            Assert.IsFalse(z.IsClimbing);
            Assert.AreEqual("", z.AtWindow, "A sill is out of its reach.");
            Assert.IsFalse(g.Zombies.ClimbThrough(z, site.Key));
        }

        [Test]
        public void NobodyIsStruckThroughAPane()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            Stand(g, site, true, 0.3f);
            float health = g.Player.Vitals.Health;
            ZombieState z = Hunter(g, house, site, 0.5f);
            List<ZombieDecision> blows = ((HouseAdapter)g.Zombies.Adapter).Blows;
            Assert.Less(Vec3.Distance(z.Position, g.Player.Position), 1.7f);
            Think(g, 3);
            Assert.AreEqual(health, g.Player.Vitals.Health, "Its arms do not go through glass.");
            Assert.AreEqual(site.Key, z.AtWindow, "It goes for the pane at once.");
            Think(g, 20, () => WindowRules.Broken(g.World.WindowAt(site.Key)));
            Assert.IsTrue(WindowRules.Broken(g.World.WindowAt(site.Key)));
            Assert.IsNotEmpty(blows);
            Assert.IsTrue(blows.All(b => b.Breaks && Vec3.Distance(b.FacePosition, site.Middle) < 0.01f), "Every one of them was meant for the window, the last one as well.");
            blows.Clear();
            Think(g, 6, () => g.Player.Vitals.Health < health);
            Assert.IsTrue(blows.Count > 0 && blows.All(b => !b.Breaks), "and this one for the survivor.");
            Assert.Less(g.Player.Vitals.Health, health, "Through the hole it reaches them.");
        }

        [Test]
        public void BehindACurtain_NobodyIsNoticedAndNoWindowBroken()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house, w => w.Dress == WindowDress.Curtains);
            foreach (PlanWindow w in PlanWindows.On(house.Plan, 0)) g.World.Windows[w.Key] = new WindowState { Drawn = w.Dress != WindowDress.None, PlankHealth = w.Dress == WindowDress.None ? 400f : 0f };
            Stand(g, site, true, 0.6f);
            ZombieState z = Hunter(g, house, site, 1.2f);
            z.IdleTimer = 1000f;
            Think(g, 20);
            Assert.AreEqual(ZombieMode.Idle, z.Mode);
            Assert.IsFalse(g.World.Windows.Values.Any(s => s.Broken));
        }

        [Test]
        public void HeldUpOutsideForSomethingThatIsNotInTheHouse_NoWindowIsTouched()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            Stand(g, site, false, 30f);
            ZombieState z = Hunter(g, house, site, 0.8f);
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = site.At(0f, 0f, 12f);
            z.StallTime = ZombieSystem.StallSeconds;
            Vec3 at = z.Position;
            Think(g, 1.0);
            Assert.AreEqual("", z.AtWindow);
            z.BreachTarget = EntityId.None;
            z.Position = at;
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = site.At(0f, 0f, -2f);
            z.LastGoalDistance = 0.1f;
            z.StallTime = ZombieSystem.StallSeconds;
            Think(g, 1.5, () => z.AtWindow.Length > 0);
            Assert.AreEqual(site.Key, z.AtWindow, "For a noise inside it does.");
        }

        [Test]
        public void AClimberThatIsStaggered_DropsBackOnTheNearerSide()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            g.World.Windows[site.Key] = new WindowState { Broken = true };
            Stand(g, site, true, 3f);
            ZombieState z = Hunter(g, house, site, 1f);
            Assert.IsTrue(g.Zombies.ClimbThrough(z, site.Key));
            ZombieState other = Hunter(g, house, site, 1.2f);
            Assert.IsFalse(g.Zombies.ClimbThrough(other, site.Key), "One after the other.");
            g.World.Zombies.Remove(other.Id);
            Think(g, 0.8);
            g.Zombies.Push(z.Id, g.Player.Position, new HitImpact { Kind = HitKind.Blunt, Force = 1f, MinStagger = 0.4f, ByPlayer = true });
            Assert.IsFalse(z.IsClimbing);
            Assert.Greater(site.Outward(z.Position), 0f);
        }

        [Test]
        public void AClimberShotInTheLegs_DropsBackOnTheNearerSide_AndCrawls()
        {
            foreach (double climbed in new[] { 0.8, 1.8 })
            {
                GameSession g = AtHome(out PlacedPlan house);
                WindowSite site = Site(g, house);
                g.World.Windows[site.Key] = new WindowState { Broken = true };
                Stand(g, site, true, 3f);
                ZombieState z = Hunter(g, house, site, 1f);
                Assert.IsTrue(g.Zombies.ClimbThrough(z, site.Key));
                Think(g, climbed);
                Assert.IsTrue(z.IsClimbing);
                Vec3 side = climbed < WindowRules.InfectedClimbSeconds * 0.5 ? z.ClimbFrom : z.ClimbTo;
                g.Zombies.Damage(z.Id, z.Health * 0.7f, g.Player.Position, new HitImpact { Kind = HitKind.Shot, Zone = HitZone.Legs, ByPlayer = true });
                Assert.AreEqual(InfectedKinds.Crawler, z.Archetype);
                Assert.IsTrue(z.IsDown);
                Assert.IsFalse(z.IsClimbing, "It does not crawl over the sill");
                Assert.AreEqual("", z.AtWindow);
                Assert.AreEqual(side, z.Position);
            }
        }

        // ------------------------------------------------------------------ saves

        [Test]
        public void WindowsAreSaved_AndALoadedGameGoesOnTheSame()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            List<PlanWindow> windows = PlanWindows.On(house.Plan, 0).ToList();
            g.World.Windows[windows[0].Key] = new WindowState { Drawn = true, Latch = true, GlassHealth = 12.5f };
            g.World.Windows[windows[1].Key] = new WindowState { Broken = true, Cleared = true, GlassHealth = 0f, PlankHealth = 130f };
            g.World.Windows[windows[2].Key] = new WindowState { Open = true, Latch = false };
            g.World.Windows[site.Key] = new WindowState { Broken = true, GlassHealth = 0f };
            g.World.WindowRolls = 17;
            g.World.Safehouse = new Safehouse { Plan = house.Plan.Id, Name = "Here", Position = house.Origin };
            Stand(g, site, true, 3f);
            ZombieState z = Hunter(g, house, site, 1f);
            Assert.IsTrue(g.Zombies.ClimbThrough(z, site.Key));
            Think(g, 0.7);
            string first = SaveSerializer.Serialize(g.World, "a", 1);
            WorldState loaded = Reload(g.World);
            foreach (KeyValuePair<string, WindowState> kv in g.World.Windows)
            {
                WindowState l = loaded.WindowAt(kv.Key), s = kv.Value;
                Assert.AreEqual((s.Broken, s.Cleared, s.Open, s.Drawn, s.Latch, s.GlassHealth, s.PlankHealth), (l.Broken, l.Cleared, l.Open, l.Drawn, l.Latch, l.GlassHealth, l.PlankHealth), kv.Key);
            }
            Assert.AreEqual(17, loaded.WindowRolls);
            Assert.AreEqual("Here", loaded.Safehouse.Name);
            string World(string save) => JObject.Parse(save)["payload"]["World"].ToString();
            Assert.AreEqual(World(first), World(SaveSerializer.Serialize(loaded, "a", 1)), "Saved again it is the same.");
            var h = new GameSession(TestSupport.Content, loaded);
            h.Threats.SpawningEnabled = false;
            h.City.Activate(house);
            h.Zombies.Adapter = new HouseAdapter(h, house);
            ZombieState y = loaded.Zombies[z.Id];
            for (int i = 0; i < 60; i++)
            {
                Think(g, 0.1);
                Think(h, 0.1);
                Assert.AreEqual(z.Position, y.Position, "Tick " + i);
                Assert.AreEqual(z.Climb, y.Climb);
                Assert.AreEqual(z.Mode, y.Mode);
            }
        }

        // ------------------------------------------------------------------ blasts

        /// <summary>Throws a pipe bomb to a place and waits until it has gone off; the survivor stands out of its reach.</summary>
        private static void Bomb(GameSession g, Vec3 at, string item = "pipe_bomb")
        {
            g.Player.Position = at + new Vec3(9f, 0f, 0f);
            g.Player.Vitals.Stamina = g.Player.Vitals.MaxStamina;
            g.Player.Inventory.ClearAll();
            Give(g, item, 1);
            OpResult r = g.ThrowItem(0, at, EntityId.None);
            Assert.IsTrue(r.Ok, r.Message);
            Structure bomb = g.World.Structures.Values.Single(s => s.DefId == DeviceRules.PlacedDevice);
            while (bomb.EndsAt < 0.0 && g.Now < bomb.FuseAt + 1.0)
            {
                g.World.Clock.Advance(0.1);
                g.Devices.Tick(0.1);
            }
            Assert.GreaterOrEqual(bomb.EndsAt, 0.0, "It went off.");
        }

        private static void TakeAway(GameSession g, Func<Structure, bool> which)
        {
            foreach (Structure s in g.World.Structures.Values.Where(which).ToList()) g.World.RemoveStructure(s.Id);
        }

        private static bool Whole(GameSession g, PlanWindow w) => !WindowRules.Broken(g.World.WindowAt(w.Key));

        [Test]
        public void ABlastBeforeAHouse_BreaksThePanesThatFaceIt_AndNoneBehindAWall()
        {
            GameSession g = AtHome(out PlacedPlan house);
            float radius = g.Content.Items.Get("pipe_bomb").Device.Radius;
            WindowSite site = Site(g, house, w => !g.Windows.ShutterDown(w));
            Vec3 at = site.At(0f, 0f, 2f);
            at.Y = g.World.Layout.HeightAt(at.X, at.Z);
            Bomb(g, at, "smoke_bomb");
            Assert.IsEmpty(g.World.Windows, "Smoke breaks nothing.");
            TakeAway(g, s => s.DefId == DeviceRules.PlacedDevice);
            Bomb(g, at);
            Assert.IsFalse(Whole(g, site.Window), "The pane two metres from it.");
            Assert.IsTrue(Heard(g, WindowRules.BreakNoise), "It is heard breaking.");
            int broken = 0, kept = 0;
            for (int f = 0; f < house.Plan.Floors; f++)
                foreach (PlanWindow w in PlanWindows.On(house.Plan, f))
                {
                    var other = new WindowSite(house, w);
                    if (Whole(g, w))
                    {
                        kept++;
                        continue;
                    }
                    broken++;
                    Assert.Greater(other.Outward(at), 0f, w.Key + " looks away from the blast.");
                    Assert.Less(other.DistanceTo(at), radius, w.Key);
                }
            Assert.Greater(kept, broken);
            WorldState loaded = Reload(g.World);
            Assert.IsTrue(WindowRules.Broken(loaded.WindowAt(site.Key)), "It is still broken in a game that was loaded.");
        }

        [Test]
        public void ABlast_GoesThroughNoWallAndNoFloor()
        {
            GameSession g = AtHome(out PlacedPlan house);
            BuildingPlan plan = house.Plan;
            TakeAway(g, s => true);
            const float radius = 6f;
            var reached = new List<WindowSite>();
            int hits = 0, walls = 0;
            for (int f = 0; f < plan.Floors; f++)
                for (float x = -plan.Width * 0.5f - 3f; x < plan.Width * 0.5f + 3f; x += 1.7f)
                    for (float z = -plan.Depth * 0.5f - 3f; z < plan.Depth * 0.5f + 3f; z += 1.7f)
                    {
                        // Not in a wall itself.
                        if (Solid(plan, x, z, f * plan.FloorHeight + 0.5f, null, 0.05f)) continue;
                        reached.Clear();
                        Vec3 at = house.ToWorld(x, z, f);
                        BlastReach.Windows(g.World, g.Content, g.Windows, at, radius, reached);
                        for (int k = 0; k < plan.Floors; k++)
                            foreach (PlanWindow w in PlanWindows.On(plan, k))
                            {
                                float middle = k * plan.FloorHeight + (w.Opening.Bottom + w.Opening.Top) * 0.5f, half = w.Width * 0.5f - 0.15f;
                                float along = Math.Max(-half, Math.Min(half, w.OutX != 0f ? z - w.Z : x - w.X));
                                bool Way(float a) => FreeWay(plan, w, x, z, f * plan.FloorHeight + 0.5f, w.X + (w.OutX != 0f ? 0f : a), w.Z + (w.OutX != 0f ? a : 0f), middle);
                                bool near = Vec3.Distance(at + new Vec3(0f, 0.5f, 0f), new WindowSite(house, w).At(along, middle - k * plan.FloorHeight, 0f)) < radius - 0.01f;
                                bool isReached = reached.Exists(s => s.Window == w);
                                if (isReached) hits++;
                                if (isReached) Assert.IsTrue(Way(along) || Way(0f), $"{w.Key} from {x:0.0} {z:0.0} on floor {f}: something is in between.");
                                else if (near) walls++;
                            }
                    }
            Assert.Greater(hits, 40);
            Assert.Greater(walls, 40, "Windows near enough but behind a wall or a floor.");
        }

        // Walks the way to a window in small steps; whether it meets a wall or a floor.
        private static bool FreeWay(BuildingPlan plan, PlanWindow to, float x0, float z0, float y0, float x1, float z1, float y1)
        {
            float length = (float)Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0) + (z1 - z0) * (z1 - z0));
            int steps = Math.Max(2, (int)(length / 0.01f));
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps, x = x0 + (x1 - x0) * t, y = y0 + (y1 - y0) * t, z = z0 + (z1 - z0) * t, before = y0 + (y1 - y0) * (i - 1) / steps;
                if (Solid(plan, x, z, y, to.Wall, 0.006f)) return false;
                int storey = (int)Math.Floor(y / plan.FloorHeight), last = (int)Math.Floor(before / plan.FloorHeight), level = Math.Max(storey, last);
                if (storey != last && (plan.RoomAt(level, x, z) != null || plan.RoomAt(level - 1, x, z) != null)) return false;
            }
            return true;
        }

        // Whether a point is within so much of the middle of a wall, beside its openings: every window of the house is whole.
        private static bool Solid(BuildingPlan plan, float x, float z, float y, PlanWall but, float reach)
        {
            foreach (PlanWall w in plan.Walls)
            {
                float up = y - w.Floor * plan.FloorHeight;
                if (w == but || up < 0f || up > plan.FloorHeight) continue;
                if (Math.Abs(w.AlongX ? z - w.Z0 : x - w.X0) > reach) continue;
                float u = w.AlongX ? x - Math.Min(w.X0, w.X1) : z - Math.Min(w.Z0, w.Z1);
                if (u < 0.02f || u > w.Length - 0.02f) continue;
                if (!w.Openings.Exists(o => o.Kind == PlanOpeningKind.Door && Math.Abs(u - o.Center) < o.Width * 0.5f + 0.02f && up < o.Top + 0.02f)) return true;
            }
            return false;
        }

        [Test]
        public void AWallBuiltBeforeAWindow_AndAShutter_KeepABlastOff_AndAnOpenOneLetsItIn()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WindowSite site = Site(g, house);
            Vec3 at = site.At(0f, 0f, 2.5f);
            at.Y = site.At(0f, 0f, 0f).Y;
            bool Reached(Vec3 from, float radius, string key)
            {
                var list = new List<WindowSite>();
                BlastReach.Windows(g.World, g.Content, g.Windows, from, radius, list);
                return list.Exists(s => s.Key == key);
            }
            Assert.IsTrue(Reached(at, 4f, site.Key));
            Assert.IsFalse(Reached(at, 2f, site.Key), "Too far off.");
            Vec3 between = site.At(0f, 0f, 1.2f);
            BuildingDefinition def = g.Content.Building("wall");
            float yaw = house.Yaw + (site.Window.OutX != 0f ? 90f : 0f);
            Structure wall = StructureFactory.Create(g.World, def, between, yaw, StructureState.Complete);
            wall.PlayerBuilt = true;
            g.World.AddStructure(wall);
            Assert.IsFalse(Reached(at, 4f, site.Key), "A wall stands between them.");
            g.World.RemoveStructure(wall.Id);

            g.Windows.Shuttered = w => w.Key == site.Key;
            Bomb(g, at);
            Assert.IsTrue(Whole(g, site.Window), "Its shutter was down.");
            g.Windows.Shuttered = null;
            g.World.Windows.Clear();
            TakeAway(g, s => s.DefId == DeviceRules.PlacedDevice);

            // Through a whole pane it reaches no window that looks away from it; through one that is open it does, from the height of its sill.
            int Behind(WindowSite before)
            {
                Vec3 from = before.At(0f, 1f, 0.6f);
                var list = new List<WindowSite>();
                BlastReach.Windows(g.World, g.Content, g.Windows, from, 9f, list);
                return list.Count(s => s.Outward(from) < 0f);
            }
            int through = 0;
            foreach (PlanWindow w in PlanWindows.On(house.Plan, 0))
            {
                var other = new WindowSite(house, w);
                Assert.AreEqual(0, Behind(other), "Nothing behind a whole pane: " + w.Key);
                g.World.Windows[w.Key] = new WindowState { Open = true };
                through += Behind(other);
                g.World.Windows.Clear();
            }
            Assert.Greater(through, 0, "In through one window and out through another.");
            g.World.Windows[site.Key] = new WindowState { Open = true };
            Bomb(g, site.At(0f, 0f, 0.6f));
            Assert.IsTrue(Whole(g, site.Window), "A window that stands open is left whole.");
        }

        [Test]
        public void ADoorThatIsShut_KeepsABlastOff()
        {
            GameSession g = AtHome(out PlacedPlan house);
            List<Structure> doors = g.World.Structures.Values.Where(s => g.Content.Building(s.DefId).IsDoor && Vec3.DistanceXZ(s.Position, house.Origin) < house.Plan.Width + house.Plan.Depth).ToList();
            foreach (Structure s in doors) s.DoorOpen = false;
            HashSet<string> From(Vec3 at)
            {
                var list = new List<WindowSite>();
                BlastReach.Windows(g.World, g.Content, g.Windows, at, 9f, list);
                return new HashSet<string>(list.Select(w => w.Key));
            }
            int through = 0;
            foreach (Structure door in doors)
                foreach (float side in new[] { 1.2f, -1.2f })
                {
                    double turned = door.Yaw * Math.PI / 180.0;
                    Vec3 at = door.Position + new Vec3((float)Math.Sin(turned) * side, 0f, (float)Math.Cos(turned) * side);
                    HashSet<string> shut = From(at);
                    door.DoorOpen = true;
                    HashSet<string> open = From(at);
                    door.DoorOpen = false;
                    Assert.IsTrue(shut.IsSubsetOf(open), "It only lets more through.");
                    through += open.Count - shut.Count;
                }
            Assert.Greater(through, 0, $"Windows reached through {doors.Count} doorways only while they stand open.");
        }

        [Test]
        public void ASaveFromBeforeWindows_LoadsWithEveryWindowWhole()
        {
            GameSession g = AtHome(out _);
            string save = SaveSerializer.Serialize(g.World, "old", 1);
            var world = (JObject)JObject.Parse(save)["payload"]["World"];
            Assert.IsNull(world["Windows"], "Nothing is written while nothing has changed, so an old save looks the same.");
            Assert.IsNull(world["WindowRolls"]);
            Assert.IsNull(world["Safehouse"]);
            WorldState loaded = SaveSerializer.Deserialize(save, TestSupport.Content, new List<string>());
            Assert.IsEmpty(loaded.Windows);
            Assert.IsNull(loaded.Safehouse);
        }
    }
}
