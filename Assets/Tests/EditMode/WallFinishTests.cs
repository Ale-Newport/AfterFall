using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Wall finishes: paint needs a brush and a tin per wall, wallpaper a bucket of paste as well (the bucket comes back),
    /// plaster a trowel (and it mends a cracked wall); finishes go on the inside face, from inside the room; they are kept
    /// in the save; and a colonist whose bed stands among finished walls feels at home.
    /// </summary>
    public sealed class WallFinishTests
    {
        private static GameSession Session(int seed)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            foreach (ZombieState z in s.World.Zombies.Values.ToList()) s.World.Zombies.Remove(z.Id);
            s.Player.Inventory.ClearAll();
            s.Weather.ForceFront(WeatherKind.Clear, 48, true);
            return s;
        }

        private static int SlotOf(Inventory inv, string id)
        {
            for (int i = 0; i < inv.SlotCount; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == id) return i;
            return -1;
        }

        /// <summary>A foundation with walls on the edges named (0: +z, 1: +x, 2: −z, 3: −x), their inside faces toward its middle.</summary>
        private static List<Structure> Room(GameSession s, Vec3 at, params int[] edges)
        {
            Structure f = TestSupport.Build(s.World, "foundation", at);
            float top = at.Y + s.Content.Building("foundation").SizeY, h = s.Content.Building("foundation").SizeX * 0.5f;
            var walls = new List<Structure>();
            foreach (int e in edges)
            {
                Vec3 offset = e == 0 ? new Vec3(0f, 0f, h) : e == 1 ? new Vec3(h, 0f, 0f) : e == 2 ? new Vec3(0f, 0f, -h) : new Vec3(-h, 0f, 0f);
                Structure w = TestSupport.Build(s.World, "wall", new Vec3(at.X + offset.X, top, at.Z + offset.Z));
                w.Yaw = e * 90f;
                walls.Add(w);
            }
            return walls;
        }

        /// <summary>Stands the survivor inside the room, a metre in front of <paramref name="wall"/>.</summary>
        private static void StandBefore(GameSession s, Structure wall)
        {
            double r = wall.Yaw * System.Math.PI / 180.0;
            // The wall's local −z in the world: (−sin, 0, −cos).
            s.Player.Position = new Vec3(wall.Position.X - (float)System.Math.Sin(r), wall.Position.Y, wall.Position.Z - (float)System.Math.Cos(r));
            s.Player.NextActionTime = 0;
        }

        [Test]
        public void PaintingAWall_NeedsABrush_UsesUpATin_WearsTheBrush_AndIsKeptInTheSave()
        {
            GameSession s = Session(9201);
            Inventory bag = s.Player.Inventory;
            Structure wall = Room(s, s.Player.Position + new Vec3(6f, 0f, 0f), 0)[0];
            StandBefore(s, wall);
            Assert.IsTrue(bag.TryAdd("paint", 2));

            OpResult noBrush = s.FinishWall(wall.Id, SlotOf(bag, "paint"));
            Assert.IsFalse(noBrush.Ok);
            StringAssert.Contains("brush", noBrush.Message);
            Assert.AreEqual("", wall.Finish);

            Assert.IsTrue(bag.TryAdd("paintbrush", 1));
            int brushBefore = bag.GetSlot(SlotOf(bag, "paintbrush")).Durability;
            OpResult painted = s.FinishWall(wall.Id, SlotOf(bag, "paint"));
            Assert.IsTrue(painted.Ok, painted.Message);
            StringAssert.Contains("painted", painted.Message);
            Assert.AreEqual("paint", wall.Finish);
            Assert.AreEqual(1, bag.Count("paint"), "a tin paints one wall");
            Assert.Less(bag.GetSlot(SlotOf(bag, "paintbrush")).Durability, brushBefore, "the brush wears");

            // The same finish again is refused; a second coat in another colour is not.
            s.Player.NextActionTime = 0;
            Assert.IsFalse(s.FinishWall(wall.Id, SlotOf(bag, "paint")).Ok);
            Assert.IsTrue(bag.TryAdd("paint_light", 1));
            s.Player.NextActionTime = 0;
            Assert.IsTrue(s.FinishWall(wall.Id, SlotOf(bag, "paint_light")).Ok);
            Assert.AreEqual("paint_light", wall.Finish);

            string text = SaveSerializer.Serialize(s.World, "finishes", 0);
            WorldState loaded = SaveSerializer.Deserialize(text, TestSupport.Content, new List<string>());
            Assert.AreEqual("paint_light", loaded.Structures[wall.Id].Finish);
        }

        [Test]
        public void SprayPaint_NeedsNoBrush()
        {
            GameSession s = Session(9202);
            Inventory bag = s.Player.Inventory;
            Structure wall = Room(s, s.Player.Position + new Vec3(6f, 0f, 0f), 1)[0];
            StandBefore(s, wall);
            Assert.IsTrue(bag.TryAdd("spray_paint", 1));
            OpResult sprayed = s.FinishWall(wall.Id, SlotOf(bag, "spray_paint"));
            Assert.IsTrue(sprayed.Ok, sprayed.Message);
            Assert.AreEqual("spray_paint", wall.Finish);
            Assert.AreEqual(0, bag.Count("spray_paint"));
        }

        [Test]
        public void Wallpaper_NeedsABucketOfPaste_AndTheBucketComesBack()
        {
            GameSession s = Session(9203);
            Inventory bag = s.Player.Inventory;
            Structure wall = Room(s, s.Player.Position + new Vec3(6f, 0f, 0f), 2)[0];
            StandBefore(s, wall);
            Assert.IsTrue(bag.TryAdd("wallpaper_stripe", 1));
            Assert.IsTrue(bag.TryAdd("paintbrush", 1));

            OpResult noPaste = s.FinishWall(wall.Id, SlotOf(bag, "wallpaper_stripe"));
            Assert.IsFalse(noPaste.Ok);
            StringAssert.Contains("paste", noPaste.Message.ToLowerInvariant());

            Assert.IsTrue(bag.TryAdd("bucket_wallpaper_paste", 1));
            OpResult papered = s.FinishWall(wall.Id, SlotOf(bag, "wallpaper_stripe"));
            Assert.IsTrue(papered.Ok, papered.Message);
            Assert.AreEqual("wallpaper_stripe", wall.Finish);
            StringAssert.Contains("papered with stripes", papered.Message);
            Assert.AreEqual(0, bag.Count("wallpaper_stripe"));
            Assert.AreEqual(0, bag.Count("bucket_wallpaper_paste"));
            Assert.AreEqual(1, bag.Count("bucket"), "the empty bucket is left");
        }

        [Test]
        public void Plaster_NeedsATrowel_AndFillsTheCracksOfADamagedWall()
        {
            GameSession s = Session(9204);
            Inventory bag = s.Player.Inventory;
            Structure wall = Room(s, s.Player.Position + new Vec3(6f, 0f, 0f), 3)[0];
            float max = s.Content.Building("wall").MaxHealth;
            s.Construction.Damage(wall, max * 0.4f, "the infected");
            Assert.Less(wall.Health, max);
            StandBefore(s, wall);
            Assert.IsTrue(bag.TryAdd("bucket_plaster", 1));

            OpResult noTrowel = s.FinishWall(wall.Id, SlotOf(bag, "bucket_plaster"));
            Assert.IsFalse(noTrowel.Ok);
            StringAssert.Contains("trowel", noTrowel.Message);

            Assert.IsTrue(bag.TryAdd("plaster_trowel", 1));
            OpResult plastered = s.FinishWall(wall.Id, SlotOf(bag, "bucket_plaster"));
            Assert.IsTrue(plastered.Ok, plastered.Message);
            StringAssert.Contains("cracks", plastered.Message);
            Assert.AreEqual("plaster", wall.Finish);
            Assert.AreEqual(max, wall.Health, 0.01f);
            Assert.AreEqual(1, bag.Count("bucket"));
        }

        [Test]
        public void Finishes_GoOnTheInsideFace_FromInsideTheRoom_AndOnlyOnWalls()
        {
            GameSession s = Session(9205);
            Inventory bag = s.Player.Inventory;
            Structure wall = Room(s, s.Player.Position + new Vec3(6f, 0f, 0f), 0)[0];
            Assert.IsTrue(bag.TryAdd("spray_paint", 2));

            // Outside, a metre beyond the wall's outside face.
            s.Player.Position = new Vec3(wall.Position.X, wall.Position.Y, wall.Position.Z + 1f);
            Assert.IsNull(s.WallToFinishNear(s.Player.Position));
            OpResult outside = s.FinishWall(wall.Id, SlotOf(bag, "spray_paint"));
            Assert.IsFalse(outside.Ok);
            StringAssert.Contains("inside", outside.Message);

            StandBefore(s, wall);
            Assert.AreEqual(wall.Id, s.WallToFinishNear(s.Player.Position)?.Id);

            Structure crate = TestSupport.Build(s.World, "storage_crate", s.Player.Position + new Vec3(0.5f, 0f, -0.5f));
            Assert.IsFalse(s.FinishWall(crate.Id, SlotOf(bag, "spray_paint")).Ok, "only walls take a finish");
        }

        [Test]
        public void AColonist_WhoseBedStandsAmongFinishedWalls_FeelsAtHome()
        {
            GameSession s = Session(9206);
            Inventory bag = s.Player.Inventory;
            Vec3 at = s.Player.Position + new Vec3(8f, 0f, 0f);
            List<Structure> walls = Room(s, at, 0, 1, 2, 3);
            float floor = walls[0].Position.Y;
            Structure bed = TestSupport.Build(s.World, "bed", new Vec3(at.X + 0.6f, floor, at.Z + 0.4f));
            ColonistState c = s.World.Colonists.Values.First();
            c.Position = new Vec3(s.Player.Position.X + 1f, s.Player.Position.Y, s.Player.Position.Z + 1f);
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            Assert.AreEqual(bed.Id, c.HomeBed);
            string reason = WallFinishRules.HomeReason;
            float Points() => c.MoraleReasons.Where(m => m.Reason == reason).Sum(m => m.Points);

            TestSupport.Run(s, 1.0, 0.25);
            Assert.AreEqual(0f, Points(), "bare walls");

            Assert.IsTrue(bag.TryAdd("spray_paint", 4));
            StandBefore(s, walls[0]);
            Assert.IsTrue(s.FinishWall(walls[0].Id, SlotOf(bag, "spray_paint")).Ok);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.AreEqual(0f, Points(), "one painted wall is not yet a home");

            StandBefore(s, walls[1]);
            Assert.IsTrue(s.FinishWall(walls[1].Id, SlotOf(bag, "spray_paint")).Ok);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.AreEqual(WallFinishRules.HomeMorale, Points(), 0.01f);
        }
    }
}
