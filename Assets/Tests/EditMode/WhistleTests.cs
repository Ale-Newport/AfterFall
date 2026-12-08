using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Items;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    public sealed class WhistleTests
    {
        /// <summary>A session with no infected about but one of a wanderer placed <paramref name="metres"/> behind the survivor, looking away.</summary>
        private static GameSession Alone(float metres, out ZombieState z)
        {
            GameSession s = TestSupport.NewSession(4242);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in new System.Collections.Generic.List<EntityId>(s.World.Zombies.Keys)) s.World.Zombies.Remove(id);
            z = s.Zombies.Spawn(s.Player.Position + new Vec3(0f, 0f, metres), "wanderer", new DeterministicRandom(5));
            z.Yaw = 0f; // facing +Z, away from the survivor
            return s;
        }

        /// <summary>Whether it is on its way to (or already looking round) where the survivor blew the whistle.</summary>
        private static bool Coming(ZombieState z, GameSession s) =>
            (z.Mode == ZombieMode.Investigate || z.Mode == ZombieMode.Search) && Vec3.DistanceXZ(z.MoveTarget, s.Player.Position) < 0.5f;

        private static int Hold(GameSession s, string itemId)
        {
            s.Player.Inventory.ClearAll();
            Assert.IsTrue(s.Player.Inventory.TryAdd(itemId, 1));
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == itemId) return i;
            return -1;
        }

        [Test]
        public void AWhistle_DrawsTheInfectedWithinEarshot_ToTheSurvivor()
        {
            GameSession s = Alone(28f, out ZombieState z);
            TestSupport.Run(s, 1.0, 0.25);
            Assert.IsFalse(Coming(z, s) || z.Mode == ZombieMode.Chase, "out of sight and nothing heard, it is not coming");
            int slot = Hold(s, "whistle");
            s.Player.NextActionTime = 0;
            OpResult r = s.BlowWhistle(slot);
            Assert.IsTrue(r.Ok, r.Message);
            StringAssert.Contains("will come to look", r.Message);
            TestSupport.Run(s, 0.5, 0.25);
            Assert.IsTrue(Coming(z, s), $"it heard the blast 28 m away and comes to look ({z.Mode})");
            Assert.IsTrue(s.Player.NextActionTime > s.Now, "a blast takes a moment");
        }

        [Test]
        public void ABoneWhistle_CarriesLessFar()
        {
            ItemDefinition bone = TestSupport.Content.Items.Get("whistle_bone"), metal = TestSupport.Content.Items.Get("whistle");
            Assert.Less(bone.Whistle.Radius, metal.Whistle.Radius);
            GameSession s = Alone(bone.Whistle.Radius + 6f, out ZombieState z);
            TestSupport.Run(s, 1.0, 0.25);
            int slot = Hold(s, "whistle_bone");
            s.Player.NextActionTime = 0;
            Assert.IsTrue(s.BlowWhistle(slot).Ok);
            TestSupport.Run(s, 0.5, 0.25);
            Assert.IsFalse(Coming(z, s), "beyond a bone whistle's reach, it does not hear it");
        }

        [Test]
        public void AWhistle_NeedsBreath_AndIsNoUseForAnythingElse()
        {
            GameSession s = Alone(28f, out _);
            int slot = Hold(s, "whistle");
            s.Player.Vitals.Stamina = 0f;
            OpResult r = s.BlowWhistle(slot);
            Assert.IsFalse(r.Ok);
            StringAssert.Contains("out of breath", r.Message);
            ItemDefinition horn = s.Content.Items.Get("bullhorn");
            Assert.IsTrue(horn.Whistle.Voice && horn.Whistle.Radius > s.Content.Items.Get("whistle").Whistle.Radius, "a bullhorn carries further");
            s.Player.Vitals.Stamina = 100f;
            s.Player.NextActionTime = 0;
            StringAssert.StartsWith("You shout through the bullhorn", s.BlowWhistle(Hold(s, "bullhorn")).Message);
            int stone = Hold(s, "stone");
            StringAssert.Contains("not a whistle", s.BlowWhistle(stone).Message);
        }
    }
}
