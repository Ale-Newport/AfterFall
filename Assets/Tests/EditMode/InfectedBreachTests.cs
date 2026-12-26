using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Which barrier the infected batter, from where, and when they leave it alone.</summary>
    public sealed class InfectedBreachTests
    {
        private static GameSession Quiet(int seed)
        {
            GameSession s = TestSupport.NewSession(seed);
            s.Threats.SpawningEnabled = false;
            foreach (EntityId id in s.World.Zombies.Keys.ToList()) s.World.Zombies.Remove(id);
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.2);
            return s;
        }

        /// <summary>An infected battering a barricade 4 m from the survivor, who does not move.</summary>
        private static ZombieState AtTheBarricade(GameSession s, out Structure barricade)
        {
            Vec3 p = s.Player.Position;
            barricade = TestSupport.Build(s.World, "barricade", new Vec3(p.X + 4f, p.Y, p.Z));
            barricade.Yaw = 90f;
            barricade.Health = 1e6f;
            ZombieState z = s.Zombies.Spawn(new Vec3(p.X + 7f, p.Y, p.Z), "wanderer", new DeterministicRandom(3));
            z.Yaw = -90f;
            float whole = barricade.Health;
            for (int i = 0; i < 150 && barricade.Health >= whole; i++) TestSupport.Run(s, 0.1, 0.1);
            Assert.Less(barricade.Health, whole, "it batters the barricade");
            return z;
        }

        [Test]
        public void ThrownBack_ItWalksUpToTheBarrierAgain_BeforeItStrikes()
        {
            GameSession s = Quiet(5150);
            ZombieState z = AtTheBarricade(s, out Structure barricade);
            z.Position = barricade.Position + new Vec3(3.4f, 0f, 0f);
            float health = barricade.Health;
            TestSupport.Run(s, 0.3, 0.1);
            Assert.AreEqual(health, barricade.Health, "nothing is hit from three metres off");
            float reach = 0f;
            for (int i = 0; i < 100 && barricade.Health >= health; i++)
            {
                TestSupport.Run(s, 0.1, 0.1);
                reach = Vec3.DistanceXZ(z.Position, barricade.Position);
            }
            Assert.Less(barricade.Health, health, "it is back at the barricade");
            Assert.LessOrEqual(reach, ZombieSystem.StrikeReach + 0.5f);
        }

        [Test]
        public void StuckAtAWall_ItGoesToTheDoorThatLeadsToTheNoise()
        {
            GameSession s = Quiet(5152);
            Vec3 p = s.Player.Position;
            Structure door = TestSupport.Build(s.World, "door_interior", p + new Vec3(4.8f, 0f, 60f));
            door.Health = 1e6f;
            Structure other = TestSupport.Build(s.World, "door_interior", p + new Vec3(-6f, 0f, 60f));
            // The noise came from behind the wall it stands at; the way in is the door five metres on.
            ZombieState z = s.Zombies.Spawn(p + new Vec3(0f, 0f, 59f), "wanderer", new DeterministicRandom(5));
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = p + new Vec3(3.6f, 0f, 62f);
            z.StallTime = ZombieSystem.StallSeconds + 0.1f;
            s.Zombies.Tick(0.1);
            Assert.AreEqual(door.Id, z.BreachTarget, "the door on the way, not the one behind it");
            Assert.AreEqual(1e6f, door.Health, "it has to get there first");
            for (int i = 0; i < 120 && door.Health >= 1e6f; i++) s.Zombies.Tick(0.1);
            Assert.Less(door.Health, 1e6f, "then it batters the door");
            Assert.LessOrEqual(Vec3.DistanceXZ(z.Position, door.Position), ZombieSystem.StrikeReach + 0.7f);
            Assert.AreEqual(TestSupport.Content.Building(other.DefId).MaxHealth, other.Health);

            door.DoorOpen = true;
            s.Zombies.Tick(0.1);
            Assert.IsFalse(z.BreachTarget.IsValid, "nobody batters a door that stands open");
        }

        [Test]
        public void ADoorFarOutOfTheWay_IsLeftAlone()
        {
            GameSession s = Quiet(5153);
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "door_interior", p + new Vec3(-7f, 0f, 60f));
            ZombieState z = s.Zombies.Spawn(p + new Vec3(0f, 0f, 60f), "wanderer", new DeterministicRandom(5));
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = p + new Vec3(6f, 0f, 60f);
            z.StallTime = ZombieSystem.StallSeconds + 0.1f;
            s.Zombies.Tick(0.1);
            Assert.IsFalse(z.BreachTarget.IsValid);
        }

        [Test]
        public void PreyThatCameOut_IsHunted_AndTheBarrierLeftAlone()
        {
            GameSession s = Quiet(5154);
            ZombieState z = AtTheBarricade(s, out Structure barricade);
            // Moving about behind the barricade changes nothing.
            s.Player.Position = new Vec3(barricade.Position.X - 6.5f, s.Player.Position.Y, barricade.Position.Z);
            s.Zombies.Tick(0.1);
            Assert.AreEqual(barricade.Id, z.BreachTarget, "it is still in the way");
            // Coming round it does.
            s.Player.Position = barricade.Position + new Vec3(3.5f, 0f, 4f);
            z.Yaw = 0f;
            s.Zombies.Tick(0.1);
            Assert.IsFalse(z.BreachTarget.IsValid);
            Assert.That(z.Mode, Is.EqualTo(ZombieMode.Chase).Or.EqualTo(ZombieMode.Attack));
        }
    }
}
