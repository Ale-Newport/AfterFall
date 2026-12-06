using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The survivor's body in the world: how each pace is heard (walking quieter than running, crouching
    /// silent, sprinting loud), and throwing a stone as a distraction or a weak hit.
    /// </summary>
    public sealed class LocomotionTests
    {
        private static float FootstepRadius(PlayerActivity activity)
        {
            GameSession s = TestSupport.NewSession();
            s.Zombies.Noise.Expire(double.MaxValue);
            TestSupport.Run(s, 1.0);
            Vec3 at = s.Player.Position;
            s.ReportPlayerTransform(at, 0f, activity);
            var steps = s.Zombies.Noise.Events.Where(e => e.Source == "footsteps").ToList();
            return steps.Count == 0 ? 0f : steps[steps.Count - 1].Radius;
        }

        [Test]
        public void Footsteps_CarryByPace()
        {
            float run = FootstepRadius(new PlayerActivity { Moving = true });
            float walk = FootstepRadius(new PlayerActivity { Moving = true, Walking = true });
            float sprint = FootstepRadius(new PlayerActivity { Moving = true, Sprinting = true });
            float crouch = FootstepRadius(new PlayerActivity { Moving = true, Crouching = true });
            Assert.AreEqual(GameSession.RunNoiseRadius, run, 1e-3);
            Assert.AreEqual(GameSession.WalkNoiseRadius, walk, 1e-3);
            Assert.Less(walk, run);
            Assert.Greater(sprint, run);
            Assert.AreEqual(0f, crouch);
        }

        private static int StoneSlot(GameSession s)
        {
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == "stone") return i;
            return -1;
        }

        [Test]
        public void ThrowingAStone_LandsAsADrop_MakesANoiseThere_AndCanHitAnInfected()
        {
            GameSession s = TestSupport.NewSession();
            s.Threats.SpawningEnabled = false;
            foreach (var z0 in s.World.Zombies.Values.ToList()) s.World.Zombies.Remove(z0.Id);
            s.Player.Inventory.ClearAll();
            Assert.IsTrue(s.Player.Inventory.TryAdd("stone", 3));
            int slot = StoneSlot(s);
            Vec3 me = s.Player.Position;
            Vec3 landing = s.World.Layout.Ground(me.X + 12f, me.Z);
            s.Zombies.Noise.Expire(double.MaxValue);

            OpResult r = s.ThrowItem(slot, landing, EntityId.None);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(2, s.Player.Inventory.Count("stone"));
            Assert.IsTrue(s.World.Drops.Values.Any(d => d.Contents.Count("stone") == 1 && Vec3.DistanceXZ(d.Position, landing) < 0.5f), "the stone lies where it landed");
            Assert.IsTrue(s.Zombies.Noise.Events.Any(e => e.Source == "thrown" && Vec3.DistanceXZ(e.Position, landing) < 0.1f && e.Radius >= GameSession.ThrowNoise - 0.01f), "its landing is heard there");

            Assert.IsFalse(s.ThrowItem(slot, s.World.Layout.Ground(me.X + 40f, me.Z), EntityId.None).Ok, "out of range");
            Assert.IsFalse(s.ThrowItem(s.Player.Inventory.FirstEmptySlot(), landing, EntityId.None).Ok, "nothing to throw in an empty slot");

            var z = s.Zombies.Spawn(s.World.Layout.Ground(me.X + 8f, me.Z), "wanderer", s.Rng);
            float health = z.Health;
            s.Player.NextActionTime = 0;
            r = s.ThrowItem(StoneSlot(s), z.Position, z.Id);
            Assert.IsTrue(r.Ok, r.Message);
            Assert.AreEqual(health - GameSession.ThrowDamage, z.Health, 1e-3, "a stone that lands on an infected hurts it");
        }
    }
}
