using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The building the survivor marks as home: where, what is read of it, when, and that it changes nothing else.</summary>
    public class SafehouseTests
    {
        private static GameSession AtHome(out PlacedPlan house)
        {
            GameSettings settings = GameSettings.FromPreset(DifficultyPreset.Survival);
            settings.WorldVersion = 3;
            settings.BasinContent = GameSettings.HillsideContent;
            GameSession g = NewGameFactory.Create(TestSupport.Content, 20261107, settings);
            house = BuildingPlans.LocateCityBlock(g.World.Layout, g.World.Home.Plan);
            g.City.Activate(house);
            g.Threats.SpawningEnabled = false;
            g.World.Zombies.Clear();
            // In the hall behind the front door of their own half.
            PlanFixture door = Entrance(g, house);
            PlanRoom hall = house.Plan.RoomAt(0, door.X, door.Z - 1f) ?? house.Plan.RoomAt(0, door.X, door.Z + 1f);
            Stand(g, house.ToWorld((hall.X0 + hall.X1) * 0.5f, (hall.Z0 + hall.Z1) * 0.5f, 0));
            return g;
        }

        private static void Stand(GameSession g, Vec3 at) => g.ReportPlayerTransform(at, 0f, new PlayerActivity());

        private static PlanFixture Entrance(GameSession g, PlacedPlan house) =>
            house.Plan.Fixtures.Where(FrontDoors.IsStreetDoor).OrderBy(f => Vec3.DistanceXZ(house.ToWorld(f.X, f.Z, 0), g.World.Home.Door)).First();

        private static List<PlanWindow> Own(GameSession g, PlacedPlan house) => PlanWindows.On(house.Plan, 0)
            .Where(w => Safehouse.HouseholdOf(house.Plan.RoomAt(0, w.X - w.OutX * 0.5f, w.Z - w.OutZ * 0.5f)) == g.World.Safehouse.Household).ToList();

        [Test]
        public void AHomeIsMarkedFromInside_UnderTheAddressOfItsOwnHalf()
        {
            GameSession g = AtHome(out PlacedPlan house);
            Vec3 inside = g.Player.Position;
            Stand(g, g.World.Home.Door + new Vec3(0f, 0f, 40f));
            Assert.AreEqual("outside", g.MarkHome().Code);
            Stand(g, inside);
            Assert.IsFalse(g.AtMarkedHome);
            MapMarker start = g.World.Navigation.Markers.Single(m => m.Name == "Your house");
            Assert.IsFalse(StartingHouse.SaysHomeTwice(g.World, start));
            OpResult r = g.MarkHome();
            Assert.IsTrue(r.Ok, r.Message);
            Assert.IsTrue(g.AtMarkedHome);
            Assert.AreEqual(g.World.Home.Name, g.World.Safehouse.Name, "the address on its front door");
            Assert.AreEqual("home", g.MarkHome().Code);
            Assert.IsTrue(StartingHouse.SaysHomeTwice(g.World, start), "one name on the map for one house");
            Assert.IsFalse(StartingHouse.SaysHomeTwice(g.World, new MapMarker { Name = "Tools", Position = start.Position }), "a marker of the player's own stays");
            Assert.Less(Vec3.DistanceXZ(g.World.Safehouse.Position, house.Origin), house.Plan.Width);
            Assert.AreEqual(1, g.World.Safehouse.Reading.Doors, "its own street door and not next door's");
            Assert.Less(g.World.Safehouse.Reading.Windows, PlanWindows.On(house.Plan, 0).Length);
            Assert.IsTrue(g.ForgetHome().Ok);
            Assert.IsNull(g.World.Safehouse);
            Assert.AreEqual("none", g.ForgetHome().Code);
        }

        [Test]
        public void TheReadingFollowsPlanksGlassAndLocks()
        {
            GameSession g = AtHome(out PlacedPlan house);
            Assert.IsTrue(g.MarkHome().Ok);
            List<PlanWindow> windows = Own(g, house);
            Assert.GreaterOrEqual(windows.Count, 2);
            Structure door = g.World.StructureAtKey(Entrance(g, house).Key);
            Assert.IsNotNull(door);
            door.DoorOpen = false;
            door.DoorLocked = true;
            g.World.Windows[windows[0].Key] = new WindowState { PlankHealth = 2 * PlankRules.PlankHealth };
            TestSupport.Run(g, 1.5);
            HomeReading r = g.World.Safehouse.Reading;
            Assert.AreEqual(1, r.DoorsLocked);
            Assert.AreEqual(1, r.Boarded);
            Assert.IsTrue(r.Shut);
            StringAssert.Contains("The street door is locked.", r.Describe());
            StringAssert.Contains("1 boarded up", r.Describe());
            g.World.Windows[windows[1].Key] = new WindowState { Broken = true };
            door.DoorLocked = false;
            door.DoorOpen = true;
            TestSupport.Run(g, 1.5);
            r = g.World.Safehouse.Reading;
            Assert.IsFalse(r.Shut);
            Assert.AreEqual(1, r.Broken);
            StringAssert.Contains("The street door stands open.", r.Describe());
            StringAssert.Contains("1 broken", r.Describe());
            Assert.AreEqual(r.Windows, windows.Count);
        }

        [Test]
        public void WhatHappensAtHomeWhileTheyAreAway_IsNotKnownBeforeTheyAreBack()
        {
            GameSession g = AtHome(out PlacedPlan house);
            Assert.IsTrue(g.MarkHome().Ok);
            Vec3 inside = g.Player.Position;
            string window = Own(g, house)[0].Key;
            Stand(g, inside + new Vec3(0f, 0f, 90f));
            double left = g.World.Safehouse.SeenAt;
            g.World.Windows[window] = new WindowState { Broken = true };
            TestSupport.Run(g, 5.0);
            Assert.AreEqual(0, g.World.Safehouse.Reading.Broken);
            Assert.AreEqual(left, g.World.Safehouse.SeenAt, 1.01);
            Stand(g, inside);
            TestSupport.Run(g, 1.5);
            Assert.AreEqual(1, g.World.Safehouse.Reading.Broken);
        }

        [Test]
        public void AHomeIsSaved_WithWhatWasSeenOfIt_AndAnOldSaveHasNone()
        {
            GameSession g = AtHome(out PlacedPlan house);
            WorldState Reload(WorldState w) => SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "home", 1), TestSupport.Content, new List<string>());
            Assert.IsNull(Reload(g.World).Safehouse);
            Assert.IsFalse(SaveSerializer.Serialize(g.World, "home", 1).Contains("Safehouse\": {"));
            Assert.IsTrue(g.MarkHome().Ok);
            g.World.Windows[Own(g, house)[0].Key] = new WindowState { PlankHealth = 100f };
            TestSupport.Run(g, 1.5);
            Safehouse was = g.World.Safehouse, now = Reload(g.World).Safehouse;
            Assert.AreEqual(was.Plan, now.Plan);
            Assert.AreEqual(was.Name, now.Name);
            Assert.AreEqual(was.Household, now.Household);
            Assert.AreEqual(was.Position, now.Position);
            Assert.AreEqual(was.SeenAt, now.SeenAt);
            Assert.AreEqual(was.Reading, now.Reading);
            Assert.AreEqual(1, now.Reading.Boarded);
        }

        [Test]
        public void TheWordsFitWhatIsThere()
        {
            Assert.AreEqual("The street door is shut but not locked. The 4 ground floor windows are shut and in one piece, with nothing across them.", new HomeReading { Doors = 1, Windows = 4 }.Describe());
            Assert.AreEqual("Street doors: 1 open, 1 locked. Ground floor windows: 1 broken, 1 open, 2 with bare glass, 1 with the curtains drawn, 3 boarded up.",
                new HomeReading { Doors = 2, DoorsOpen = 1, DoorsLocked = 1, Windows = 8, Broken = 1, Open = 1, Drawn = 1, Boarded = 3 }.Describe());
            Assert.AreEqual("The street door is boarded up. Ground floor windows: 2 boarded up.", new HomeReading { Doors = 1, DoorsBoarded = 1, Windows = 2, Boarded = 2 }.Describe());
        }
    }
}
