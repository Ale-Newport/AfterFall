using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Persistence;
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

        /// <summary>One that has come up to a door at a place beside or before it (door axes: along the leaf, out from its middle) and batters it for a few seconds.</summary>
        private static ZombieState Battering(GameSession s, Structure door, float along, float outward, ulong seed, float seconds = 6f)
        {
            double r = door.Yaw * System.Math.PI / 180.0;
            var ahead = new Vec3((float)System.Math.Sin(r), 0f, (float)System.Math.Cos(r));
            var right = new Vec3((float)System.Math.Cos(r), 0f, -(float)System.Math.Sin(r));
            ZombieState z = s.Zombies.Spawn(door.Position + right * along + ahead * outward, "wanderer", new DeterministicRandom(seed));
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = door.Position - ahead * (3f * System.Math.Sign(outward));
            z.BreachTarget = door.Id;
            for (int i = 0; i < seconds * 10f; i++) s.Zombies.Tick(0.1);
            return z;
        }

        /// <summary>Where a body stands before a door: along the leaf from its middle, and out from the face of its frame.</summary>
        private static void At(Structure door, Vec3 p, out float along, out float off)
        {
            double r = door.Yaw * System.Math.PI / 180.0;
            float dx = p.X - door.Position.X, dz = p.Z - door.Position.Z;
            along = (float)(dx * System.Math.Cos(r) - dz * System.Math.Sin(r));
            off = System.Math.Abs((float)(dx * System.Math.Sin(r) + dz * System.Math.Cos(r))) - TestSupport.Content.Building(door.DefId).SizeZ * 0.5f;
        }

        [Test]
        public void BeforeItStrikesADoor_ItStandsStraightBeforeTheLeaf_AtArmsLength()
        {
            GameSession s = Quiet(5153);
            Structure door = TestSupport.Build(s.World, "door_interior", s.Player.Position + new Vec3(0f, 0f, 60f));
            float half = TestSupport.Content.Building(door.DefId).SizeX * 0.5f;
            // Right up against it, beside the opening, and two steps off; on both sides of a door that is turned.
            foreach (float yaw in new[] { 0f, 90f, 215f })
                foreach (float side in new[] { 1f, -1f })
                    foreach (var from in new[] { new Vec3(0.1f, 0f, 0.25f), new Vec3(1.08f, 0f, 0.59f), new Vec3(-1.3f, 0f, 0.4f), new Vec3(0.2f, 0f, 1.6f) })
                    {
                        door.Yaw = yaw;
                        door.Health = 1e6f;
                        ZombieState z = Battering(s, door, from.X, from.Z * side, 5);
                        string what = $"turned {yaw}, from {from.X} m along and {from.Z * side} m out";
                        Assert.Less(door.Health, 1e6f, "it batters the door: " + what);
                        Assert.AreEqual(door.Id, z.BreachTarget);
                        At(door, z.Position, out float along, out float off);
                        Assert.AreEqual(ZombieSystem.ArmsRoom, off, 0.05f, "at arm's length from the leaf, or the hands end in the air before it: " + what);
                        Assert.LessOrEqual(System.Math.Abs(along), half - ZombieSystem.LeafSide + 0.1f, "before the leaf and not beside it: " + what);
                        Assert.AreEqual(side > 0f, DoorRules.InFront(door, z.Position), "on its own side: " + what);
                        // It faces the leaf square on.
                        double toLeaf = (yaw + (side > 0f ? 180.0 : 0.0) - z.Yaw) * System.Math.PI / 180.0;
                        Assert.Greater(System.Math.Cos(toLeaf), 0.97, "its face to the leaf: " + what);
                        s.World.Zombies.Remove(z.Id);
                    }
        }

        [Test]
        public void WithNoRoomBeforeTheDoor_ItStrikesFromWhereItGotTo()
        {
            GameSession s = Quiet(5163);
            Structure door = TestSupport.Build(s.World, "door_interior", s.Player.Position + new Vec3(0f, 0f, 60f));
            door.Health = 1e6f;
            // A wall at its back, half a step from the leaf.
            s.Zombies.Adapter = new Ways { Way = WayToGoal.Short, Reached = place => false, Blocked = place => place.Z > door.Position.Z + 0.4f };
            ZombieState z = Battering(s, door, 0f, 0.3f, 5);
            Assert.Less(door.Health, 1e6f);
            Assert.AreEqual(door.Id, z.BreachTarget);

            // One stands before the leaf: the next one strikes over it from behind and does not push into it.
            s.Zombies.Adapter = new Ways { Way = WayToGoal.Short, Reached = place => false };
            float before = door.Health;
            ZombieState behind = Battering(s, door, 0f, 1.5f, 6);
            Assert.Less(door.Health, before);
            Assert.GreaterOrEqual(Vec3.DistanceXZ(z.Position, behind.Position), 0.5f, "they do not stand in each other");
        }

        [Test]
        public void ThrownBackFromADoor_ItComesUpToItAgain()
        {
            GameSession s = Quiet(5164);
            Structure door = TestSupport.Build(s.World, "door_interior", s.Player.Position + new Vec3(0f, 0f, 60f));
            door.Health = 1e6f;
            ZombieState z = Battering(s, door, 1.0f, 0.5f, 5);
            z.Position = door.Position + new Vec3(0f, 0f, 4.5f);
            float health = door.Health;
            for (int i = 0; i < 100 && door.Health >= health; i++) s.Zombies.Tick(0.1);
            Assert.Less(door.Health, health);
            At(door, z.Position, out _, out float off);
            Assert.AreEqual(ZombieSystem.ArmsRoom, off, 0.1f, "it is up at the leaf again before it strikes");
        }

        [Test]
        public void ABrokenDoor_HangsAwayFromWhoeverBrokeIt_AlsoInAReloadedGame()
        {
            GameSession s = Quiet(5154);
            Vec3 p = s.Player.Position + new Vec3(0f, 0f, 60f);
            Structure door = TestSupport.Build(s.World, "door_interior", p);
            BuildingDefinition def = s.Content.Building(door.DefId);
            foreach (float yaw in new[] { 0f, 90f })
                foreach (float side in new[] { 1f, -1f })
                {
                    door.Yaw = yaw;
                    door.Health = def.MaxHealth;
                    door.DoorOpen = false;
                    Vec3 front = yaw == 0f ? new Vec3(0f, 0f, 1f) : new Vec3(1f, 0f, 0f);
                    ZombieState z = s.Zombies.Spawn(p + front * (0.7f * side), "wanderer", new DeterministicRandom(5));
                    z.Mode = ZombieMode.Investigate;
                    z.MoveTarget = p - front * (3f * side);
                    z.BreachTarget = door.Id;
                    for (int i = 0; i < 600 && !DoorRules.IsBroken(door, def); i++) s.Zombies.Tick(0.1);
                    Assert.IsTrue(DoorRules.IsBroken(door, def));
                    Assert.AreEqual(side > 0f, door.HangsBack, $"turned {yaw}, struck from {side}");
                    s.World.Zombies.Remove(z.Id);
                    WorldState w = SaveSerializer.Deserialize(SaveSerializer.Serialize(s.World, "door", 0), TestSupport.Content, new List<string>());
                    Assert.AreEqual(door.HangsBack, w.Structures[door.Id].HangsBack);
                }

            // One that stood open hangs the way it was opened.
            door.Yaw = 0f;
            door.Health = def.MaxHealth;
            door.DoorOpen = true;
            s.Construction.Damage(door, def.MaxHealth * 0.8f, "the infected", p + new Vec3(0f, 0f, 1f));
            Assert.IsFalse(door.HangsBack);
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

        /// <summary>One turn of thinking for an infected so far from the survivor that it only gets one every few ticks.</summary>
        private static void Turn(GameSession s, ZombieState z)
        {
            z.Lag = 1f;
            s.Zombies.Tick(0.1);
        }

        /// <summary>Knows the ways of a house: which doors a body gets to, and whether the way to the goal is whole.</summary>
        private sealed class Ways : IZombieWorldAdapter, IWayAdapter
        {
            private readonly DirectZombieAdapter _straight = new DirectZombieAdapter();
            public WayToGoal Way = WayToGoal.Short;
            public System.Func<Vec3, bool> Reached = place => true;

            /// <summary>Where no body can go: into walls, or anywhere when others stand all round it.</summary>
            public System.Func<Vec3, bool> Blocked { set => _straight.IsBlocked = value; }

            /// <summary>The bends of the only way there is, for a body that cannot go straight at its goal.</summary>
            public Vec3[] Bends = new Vec3[0];

            /// <summary>What it has clear before its eyes, and how often it was asked for a way.</summary>
            public System.Func<Vec3, bool> Seen = place => true;
            public int Asked;
            private int _bend;

            public bool HasLineOfSight(ZombieState zombie, Vec3 target) => Seen(target);

            public WayToGoal WayTo(ZombieState zombie, Vec3 place)
            {
                Asked++;
                return Reached(place) ? WayToGoal.Whole : WayToGoal.Short;
            }

            public void Apply(ZombieState z, ZombieArchetype a, ZombieDecision d, float dt)
            {
                if (!d.Move || _bend >= Bends.Length)
                {
                    _straight.Apply(z, a, d, dt);
                    return;
                }
                Vec3 leg = Bends[_bend] - z.Position;
                float step = d.Speed * dt;
                if (leg.Magnitude <= step) z.Position = Bends[_bend++];
                else z.Position += leg.Normalized * step;
            }

            public ZombieNavStatus GetNavStatus(ZombieState zombie)
            {
                ZombieNavStatus s = _straight.GetNavStatus(zombie);
                s.Way = Way;
                // As the bodies in the game say it: the end of a way that stops short is not the goal.
                if (Way == WayToGoal.Short) s.ReachedDestination = false;
                return s;
            }
        }

        [Test]
        public void HeldUpByOthers_ItStaysWithItsPrey_AndLeavesTheDoorsBesideItAlone()
        {
            GameSession s = Quiet(5155);
            var ways = new Ways { Way = WayToGoal.Whole, Blocked = place => true, Reached = place => false };
            s.Zombies.Adapter = ways;
            Vec3 p = s.Player.Position;
            Structure near = TestSupport.Build(s.World, "door_entrance", p + new Vec3(1.5f, 0f, 60f));
            ZombieState z = s.Zombies.Spawn(p + new Vec3(0f, 0f, 60f), "wanderer", new DeterministicRandom(5));
            void Stalled()
            {
                z.Mode = ZombieMode.Investigate;
                z.MoveTarget = p + new Vec3(0f, 0f, 64f);
                z.StallTime = ZombieSystem.StallSeconds + 0.1f;
                Turn(s, z);
            }
            Stalled();
            Assert.IsFalse(z.BreachTarget.IsValid, "a crowd is in its way, not a wall");
            ways.Way = WayToGoal.Pending;
            Stalled();
            Assert.IsFalse(z.BreachTarget.IsValid, "nobody knows yet");
            Assert.GreaterOrEqual(z.StallTime, ZombieSystem.StallSeconds, "so it asks again at once");
            ways.Way = WayToGoal.Short;
            Stalled();
            Assert.AreEqual(near.Id, z.BreachTarget, "a wall is");
        }

        [Test]
        public void OnceThereIsAWayIn_ItLeavesTheWallItBatters()
        {
            GameSession s = Quiet(5159);
            var ways = new Ways { Reached = place => false, Blocked = place => s.Zombies.IsInsideBlocker(place, 0.35f) };
            s.Zombies.Adapter = ways;
            ZombieState z = AtTheBarricade(s, out Structure barricade);
            TestSupport.Run(s, 4.0, 0.1);
            Assert.AreEqual(barricade.Id, z.BreachTarget, "it goes on while there is no other way");
            // Somebody opened the door beside it.
            float health = barricade.Health;
            ways.Reached = place => true;
            ways.Way = WayToGoal.Whole;
            for (int i = 0; i < 30 && z.BreachTarget.IsValid; i++) TestSupport.Run(s, 0.1, 0.1);
            Assert.IsFalse(z.BreachTarget.IsValid);
            Assert.AreEqual(health, barricade.Health, "without another blow");
            Assert.AreEqual(ZombieMode.Chase, z.Mode, "and goes after the survivor");
        }

        [Test]
        public void ItGoesToADoorItCanWalkUpTo_NotToOneBehindTheWall()
        {
            GameSession s = Quiet(5156);
            var ways = new Ways();
            s.Zombies.Adapter = ways;
            Vec3 p = s.Player.Position;
            // From the corridor (z below 60) the bedroom door is nearer to the prey, but only the flat's own door can be got to.
            Structure flat = TestSupport.Build(s.World, "door_entrance", p + new Vec3(-4f, 0f, 60f));
            Structure bedroom = TestSupport.Build(s.World, "door_interior", p + new Vec3(2f, 0f, 63.7f));
            ways.Reached = at => at.Z < p.Z + 60f;
            ZombieState z = s.Zombies.Spawn(p + new Vec3(0f, 0f, 59.3f), "wanderer", new DeterministicRandom(5));
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = p + new Vec3(0f, 0f, 63.5f);
            z.StallTime = ZombieSystem.StallSeconds + 0.1f;
            s.Zombies.Tick(0.1);
            Assert.AreEqual(flat.Id, z.BreachTarget);

            z.BreachTarget = EntityId.None;
            ways.Reached = at => true;
            z.StallTime = ZombieSystem.StallSeconds + 0.1f;
            z.Position = p + new Vec3(0f, 0f, 59.3f);
            Turn(s, z);
            Assert.AreEqual(bedroom.Id, z.BreachTarget, "without the wall the nearer one would do");
        }

        [Test]
        public void OfTwoDoorsAtItsElbow_ItTakesTheOneThatLeadsToItsPrey()
        {
            GameSession s = Quiet(5160);
            Vec3 p = s.Player.Position;
            // A closet beside it, and three steps on the door of the room the noise came from.
            Structure closet = TestSupport.Build(s.World, "door_interior", p + new Vec3(-1.6f, 0f, 60f));
            Structure room = TestSupport.Build(s.World, "door_interior", p + new Vec3(2.4f, 0f, 60f));
            ZombieState z = s.Zombies.Spawn(p + new Vec3(0f, 0f, 59.3f), "wanderer", new DeterministicRandom(5));
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = p + new Vec3(3f, 0f, 64f);
            z.StallTime = ZombieSystem.StallSeconds + 0.1f;
            Assert.Less(Vec3.DistanceXZ(closet.Position, z.Position), Vec3.DistanceXZ(room.Position, z.Position));
            Turn(s, z);
            Assert.AreEqual(room.Id, z.BreachTarget, "though the closet is nearer");
        }

        /// <summary>One on its way to a noise that has been getting no nearer for long enough to look for something to break.</summary>
        private static ZombieState Stalled(GameSession s, Vec3 at, Vec3 noise, ulong seed)
        {
            ZombieState z = s.Zombies.Spawn(at, "wanderer", new DeterministicRandom(seed));
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = noise;
            z.StallTime = ZombieSystem.StallSeconds + 0.1f;
            return z;
        }

        [Test]
        public void WhenOneDoorIsFull_TheNextOneTriesTheOther()
        {
            GameSession s = Quiet(5162);
            s.Zombies.Adapter = new Ways();
            Vec3 p = s.Player.Position, noise = p + new Vec3(0f, 0f, 64f);
            Structure front = TestSupport.Build(s.World, "door_entrance", p + new Vec3(0.5f, 0f, 60f));
            Structure side = TestSupport.Build(s.World, "door_entrance", p + new Vec3(5f, 0f, 60f));
            front.Health = side.Health = 1e6f;
            for (int i = 0; i < ZombieSystem.MostBatterers; i++)
                Stalled(s, p + new Vec3(-0.6f + i * 0.6f, 0f, 59.2f), noise, 10ul + (ulong)i).BreachTarget = front.Id;
            ZombieState fifth = Stalled(s, p + new Vec3(0.4f, 0f, 58.4f), noise, 20);
            Turn(s, fifth);
            Assert.AreEqual(side.Id, fifth.BreachTarget);
        }

        [Test]
        public void ANoiseJustBehindTheDoor_IsStillBehindIt()
        {
            GameSession s = Quiet(5163);
            var ways = new Ways { Blocked = place => true, Reached = place => false };
            s.Zombies.Adapter = ways;
            Vec3 p = s.Player.Position;
            Structure door = TestSupport.Build(s.World, "door_entrance", p + new Vec3(0f, 0f, 60f));
            ZombieState z = Stalled(s, p + new Vec3(0f, 0f, 59.4f), p + new Vec3(0f, 0f, 60.6f), 5);
            z.StallTime = 0f;
            for (int i = 0; i < 40 && !z.BreachTarget.IsValid; i++) Turn(s, z);
            Assert.AreEqual(door.Id, z.BreachTarget, "a step away on the map, but on the other side");
        }

        [Test]
        public void TheBlowsAtADoor_DoNotTurnRoundThoseWhoAreAfterAnotherNoise()
        {
            GameSession s = Quiet(5164);
            var ways = new Ways { Reached = place => false };
            s.Zombies.Adapter = ways;
            Vec3 p = s.Player.Position, noise = p + new Vec3(0f, 0f, 68f);
            Structure door = TestSupport.Build(s.World, "door_entrance", p + new Vec3(0f, 0f, 60f));
            door.Health = 1e6f;
            ZombieState one = Stalled(s, p + new Vec3(-0.4f, 0f, 59.3f), noise, 5), two = Stalled(s, p + new Vec3(0.4f, 0f, 59.3f), noise, 6);
            one.BreachTarget = two.BreachTarget = door.Id;
            two.AttackCooldown = 0.8f;
            for (int i = 0; i < 30; i++) s.Zombies.Tick(0.1);
            Assert.Less(door.Health, 1e6f);
            // Somebody opened another way in: both go on to where the noise was, not to where the blows fell.
            ways.Reached = place => true;
            ways.Way = WayToGoal.Whole;
            for (int i = 0; i < 25; i++) s.Zombies.Tick(0.1);
            foreach (ZombieState z in new[] { one, two })
            {
                Assert.IsFalse(z.BreachTarget.IsValid);
                Assert.AreEqual(ZombieMode.Investigate, z.Mode);
                Assert.AreEqual(noise, z.MoveTarget);
            }
        }

        [Test]
        public void ANoiseUpstairs_TakesThemToTheDoorUpThere_AndNotToOneBelowIt()
        {
            GameSession s = Quiet(5165);
            Vec3 p = s.Player.Position, up = new Vec3(0f, 3.2f, 0f);
            Structure below = TestSupport.Build(s.World, "door_interior", p + new Vec3(1f, 0f, 60f));
            Structure above = TestSupport.Build(s.World, "door_interior", p + new Vec3(1.5f, 0f, 63f) + up);
            above.Health = 1e6f;
            s.Zombies.Adapter = new Ways { Reached = at => at.Z < p.Z + 63f };
            ZombieState z = Stalled(s, p + new Vec3(0f, 0f, 59.3f), p + new Vec3(0f, 0f, 65f) + up, 5);
            Turn(s, z);
            Assert.AreEqual(above.Id, z.BreachTarget);
            // Right under it there is nothing to strike.
            z.Position = p + new Vec3(1.5f, 0f, 62.6f);
            for (int i = 0; i < 20; i++) s.Zombies.Tick(0.1);
            Assert.AreEqual(1e6f, above.Health);
            for (int i = 0; i < 20 && z.BreachTarget.IsValid; i++) Turn(s, z);
            Assert.IsFalse(z.BreachTarget.IsValid, "nor does it stand there for good");
            z.BreachTarget = above.Id;
            z.Position = p + new Vec3(1.5f, 0f, 62.4f) + up;
            z.AttackCooldown = 0f;
            for (int i = 0; i < 20; i++) s.Zombies.Tick(0.1);
            Assert.Less(above.Health, 1e6f, "once up the stairs it batters it");
            Assert.AreEqual(TestSupport.Content.Building(below.DefId).MaxHealth, below.Health);
        }

        [TestCase("wanderer", ZombieMode.Investigate)]
        [TestCase("wanderer", ZombieMode.Chase)]
        [TestCase("runner", ZombieMode.Investigate)]
        [TestCase("bloated", ZombieMode.Investigate)]
        [TestCase("crawler", ZombieMode.Investigate)]
        public void TheWayUp_LeadsAwayFromTheDoorFirst_AndIsWalkedToTheEnd(string archetype, ZombieMode mode)
        {
            GameSession s = Quiet(5166);
            Vec3 p = s.Player.Position, up = new Vec3(0f, 3.2f, 0f);
            Structure above = TestSupport.Build(s.World, "door_interior", p + new Vec3(1.5f, 0f, 63f) + up);
            above.Health = 1e6f;
            s.Zombies.Adapter = new Ways
            {
                Reached = at => at.Z < p.Z + 63f,
                // Out of the room, along the hall to the stairs, up them, and back along the landing.
                Bends = new[] { p + new Vec3(-8f, 0f, 59f), p + new Vec3(-8f, 0f, 65f) + up, p + new Vec3(-5f, 0f, 66f) + up, p + new Vec3(1.5f, 0f, 62.3f) + up }
            };
            ZombieState z = s.Zombies.Spawn(p + new Vec3(0f, 0f, 59.3f), archetype, new DeterministicRandom(5));
            Assert.AreEqual(archetype, z.Archetype);
            z.Mode = mode;
            z.MoveTarget = z.LastKnownTarget = p + new Vec3(0f, 0f, 65f) + up;
            z.StallTime = ZombieSystem.StallSeconds + 0.1f;
            Turn(s, z);
            Assert.AreEqual(above.Id, z.BreachTarget);
            for (int i = 0; i < 900 && z.BreachTarget.IsValid && above.Health >= 1e6f; i++) s.Zombies.Tick(0.1);
            Assert.Less(above.Health, 1e6f, "it gave up on the way");
        }

        [Test]
        public void AnOuterRowOfWire_HoldsThemUpBeforeTheWallBehindItDoes()
        {
            GameSession s = Quiet(5167);
            s.Zombies.Adapter = new Ways { Reached = place => false };
            Vec3 p = s.Player.Position, noise = p + new Vec3(0f, 0f, 71f);
            Structure wire = TestSupport.Build(s.World, "barbed_wire_fence", p + new Vec3(1f, 0f, 60.5f));
            Structure wall = TestSupport.Build(s.World, "wall", p + new Vec3(1f, 0f, 62f));
            wire.Health = wall.Health = 1e6f;
            ZombieState first = Stalled(s, p + new Vec3(0f, 0f, 59.3f), noise, 5);
            Turn(s, first);
            Assert.AreEqual(wire.Id, first.BreachTarget);
            for (int i = 1; i < ZombieSystem.MostBatterers; i++) Stalled(s, p + new Vec3(i * 0.5f, 0f, 59.4f), noise, 10ul + (ulong)i).BreachTarget = wire.Id;
            ZombieState fifth = Stalled(s, p + new Vec3(0.2f, 0f, 58.6f), noise, 20);
            Turn(s, fifth);
            Assert.IsFalse(fifth.BreachTarget.IsValid, "over the heads of those at the wire it does not reach the wall");
        }

        [Test]
        public void ABurningBodyAtTheDoor_DoesNotTakeThemOffTheDoor()
        {
            GameSession s = Quiet(5170);
            Vec3 p = s.Player.Position, noise = p + new Vec3(0f, 0f, 66f);
            Structure door = TestSupport.Build(s.World, "door_entrance", p + new Vec3(0f, 0f, 60f));
            door.Health = 1e6f;
            s.Zombies.Adapter = new Ways { Seen = at => false, Reached = at => at.Z < door.Position.Z, Blocked = at => s.Zombies.IsInsideBlocker(at, 0.35f) };
            var body = new CorpseState { Id = s.World.Ids.Allocate(), Position = p + new Vec3(0.6f, 0f, 59f), Yaw = 90f, DiedAt = s.Now, FireLeft = CorpseRules.BurnSeconds - CorpseRules.FlareSeconds };
            s.World.AddCorpse(body);
            ZombieState z = Stalled(s, p + new Vec3(0f, 0f, 59.1f), noise, 5);
            z.Health = 1000f;
            Assert.Less(Vec3.Distance(CorpseRules.Middle(body), z.Position), CorpseRules.FireRange);
            TestSupport.Run(s, 9.0, 0.1);
            Assert.Less(z.Health, 990f, "it stands in the flames");
            Assert.AreEqual(door.Id, z.BreachTarget, "and batters on");
            Assert.AreEqual(noise, z.LastKnownTarget, "after what it heard behind the door");
            Assert.Less(door.Health, 1e6f - 4f * 12f, "blow after blow");
        }

        // Over the NavMesh the way to a wire ends at its foot, on this side of it or on the other.
        [TestCase(true)]
        [TestCase(false)]
        public void TheWireThatCutsThem_DoesNotMakeThemForgetWhatTheyAreAfter(bool footOnThisSide)
        {
            GameSession s = Quiet(5171);
            Vec3 p = s.Player.Position, noise = p + new Vec3(0f, 0f, 70f);
            Structure wire = TestSupport.Build(s.World, "barbed_wire_fence", p + new Vec3(0f, 0f, 60f));
            s.Zombies.Adapter = new Ways { Seen = at => false, Reached = at => footOnThisSide && at.Z < wire.Position.Z + 0.1f, Blocked = at => s.Zombies.IsInsideBlocker(at, 0.35f) };
            ZombieState z = Stalled(s, p + new Vec3(0f, 0f, 59.1f), noise, 5);
            z.Health = 1000f;
            for (int i = 0; i < 400 && s.World.Structures.ContainsKey(wire.Id); i++) TestSupport.Run(s, 0.1, 0.1);
            Assert.IsFalse(s.World.Structures.ContainsKey(wire.Id), "it tears the wire down");
            Assert.Less(z.Health, 1000f, "and is cut");
            float nearest = float.MaxValue;
            for (int i = 0; i < 100; i++)
            {
                TestSupport.Run(s, 0.1, 0.1);
                nearest = System.Math.Min(nearest, Vec3.DistanceXZ(z.Position, noise));
            }
            Assert.Less(nearest, ZombieBrain.InvestigateArrival + 0.2f, "then it goes on to where the noise was");
        }

        [Test]
        public void OnlyADoorNearTheSurvivor_IsReported()
        {
            GameSession s = Quiet(5172);
            Vec3 p = s.Player.Position;
            var told = new System.Collections.Generic.List<string>();
            s.Events.Subscribe<Notification>(n => told.Add(n.Message));
            var ways = new Ways { Seen = at => false, Blocked = at => s.Zombies.IsInsideBlocker(at, 0.35f) };
            s.Zombies.Adapter = ways;
            void Battered(float off)
            {
                ways.Reached = at => at.Z < p.Z + off;
                Structure door = TestSupport.Build(s.World, "door_entrance", p + new Vec3(0f, 0f, off));
                door.PlayerBuilt = false;
                float whole = door.Health;
                ZombieState z = Stalled(s, p + new Vec3(0f, 0f, off - 0.9f), p + new Vec3(0f, 0f, off + 6f), 5);
                for (int i = 0; i < 100; i++) s.Zombies.Tick(0.1);
                Assert.Less(door.Health, whole, "it batters the door");
                s.World.Zombies.Remove(z.Id);
            }
            Battered(120f);
            Assert.IsEmpty(told, "a hundred metres off nobody knows of it");
            Battered(20f);
            Assert.AreEqual(new[] { "The infected are breaking through an entrance door nearby!" }, told);

            // Of what they built themselves they hear wherever they are.
            told.Clear();
            ways.Reached = at => at.Z < p.Z + 140f;
            Structure own = TestSupport.Build(s.World, "barricade", p + new Vec3(0f, 0f, 140f));
            Stalled(s, p + new Vec3(0f, 0f, 138.8f), p + new Vec3(0f, 0f, 146f), 5);
            for (int i = 0; i < 60 && told.Count == 0; i++) s.Zombies.Tick(0.1);
            Assert.IsTrue(own.PlayerBuilt);
            Assert.AreEqual(new[] { "The infected are breaking through your Log Barricade!" }, told);
        }

        [Test]
        public void ADoorRoundTheCorner_IsNotStruckThroughTheWall()
        {
            GameSession s = Quiet(5168);
            Vec3 p = s.Player.Position;
            Structure door = TestSupport.Build(s.World, "door_interior", p + new Vec3(0f, 0f, 61f));
            door.Health = 1e6f;
            // It comes along the back of a wall, a step from the door, and round its end.
            Vec3 corner = p + new Vec3(4f, 0f, 60f);
            bool round = false;
            s.Zombies.Adapter = new Ways { Reached = at => at.Z < p.Z + 61f, Seen = at => round, Bends = new[] { p + new Vec3(0f, 0f, 59.8f), corner, p + new Vec3(0f, 0f, 60.3f) } };
            ZombieState z = Stalled(s, p + new Vec3(-2f, 0f, 59.8f), p + new Vec3(0f, 0f, 65f), 5);
            z.BreachTarget = door.Id;
            z.StallTime = 0f;
            z.Mode = ZombieMode.Chase;
            z.LastKnownTarget = z.MoveTarget;
            for (int i = 0; i < 100 && door.Health >= 1e6f; i++)
            {
                s.Zombies.Tick(0.1);
                round |= Vec3.DistanceXZ(z.Position, corner) < 0.5f;
            }
            Assert.IsTrue(round, "it struck from behind the wall");
            Assert.Less(door.Health, 1e6f);
        }

        [Test]
        public void ManyHeldUpAtOnce_TakeTurnsToLookForAWayIn()
        {
            GameSession s = Quiet(5169);
            var ways = new Ways { Reached = place => false, Blocked = place => true, Seen = place => false };
            s.Zombies.Adapter = ways;
            Vec3 p = s.Player.Position, noise = p + new Vec3(0f, 0f, 70f);
            for (int i = 0; i < 4; i++) TestSupport.Build(s.World, "door_interior", p + new Vec3(-3f + i * 2f, 0f, 62f));
            var crowd = Enumerable.Range(0, 60).Select(i => Stalled(s, p + new Vec3(-3f + i % 10 * 0.6f, 0f, 57f + i / 10 * 0.5f), noise, 30ul + (ulong)i)).ToList();
            var waiting = new System.Collections.Generic.HashSet<EntityId>(crowd.Select(z => z.Id));
            int most = 0;
            for (int i = 0; i < 150 && waiting.Count > 0; i++)
            {
                int before = ways.Asked;
                foreach (ZombieState z in crowd) z.ModeTime = 0f;
                s.Zombies.Tick(0.1);
                most = System.Math.Max(most, ways.Asked - before);
                foreach (ZombieState z in crowd) if (z.StallTime < 1f) waiting.Remove(z.Id);
            }
            Assert.LessOrEqual(most, 24, "searches in one tick");
            Assert.IsEmpty(waiting, "somebody never had a turn");
        }

        [Test]
        public void BlowsAtADoor_DoNotDrownAShot_ForThoseWhoAreOnTheirWay()
        {
            var board = new NoiseBoard();
            board.Emit(new Vec3(3f, 0f, 0f), 14f, 1.0, "breach");
            board.Emit(new Vec3(0f, 0f, 20f), 45f, 1.0, "gunshot");
            Assert.IsTrue(board.TryHear(Vec3.Zero, 1f, out NoiseEvent heard));
            Assert.AreEqual("breach", heard.Source);
            Assert.IsTrue(board.TryHear(Vec3.Zero, 1f, out heard, "breach"));
            Assert.AreEqual("gunshot", heard.Source);
        }

        [Test]
        public void SomebodyUpstairs_StandsOnTheirFloor_AndOutsideOnTheGround()
        {
            GameSession s = Quiet(5161);
            WorldLayout layout = s.World.Layout;
            PlacedPlan flats = layout.Plans.First(b => b.Plan.Floors > 1);
            for (int floor = 0; floor < flats.Plan.Floors; floor++)
            {
                Vec3 at = flats.ToWorld(1.5f, 1f, floor);
                Assert.AreEqual(floor == 0 ? layout.HeightAt(at.X, at.Z) : at.Y, layout.FootingAt(at), 0.01f, "floor " + floor);
            }
            Vec3 out_ = flats.ToWorld(flats.Plan.Width * 0.5f + 1f, 0f, 1);
            Assert.AreEqual(layout.HeightAt(out_.X, out_.Z), layout.FootingAt(out_), 0.01f);
        }

        [Test]
        public void WhatItCannotGetTo_ItGivesUp_AndThinksForItselfAgain()
        {
            GameSession s = Quiet(5157);
            s.Zombies.Adapter = new Ways();
            Vec3 p = s.Player.Position;
            Structure door = TestSupport.Build(s.World, "door_interior", p + new Vec3(6f, 0f, 60f));
            ZombieState z = s.Zombies.Spawn(p + new Vec3(0f, 0f, 60f), "wanderer", new DeterministicRandom(5));
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = p + new Vec3(7f, 0f, 60f);
            z.BreachTarget = door.Id;
            z.StallTime = ZombieSystem.StallSeconds + 0.1f;
            float before = z.ModeTime;
            s.Zombies.Tick(0.1);
            Assert.IsFalse(z.BreachTarget.IsValid);
            Assert.Less(z.StallTime, 0.2f, "it does not pick the same door again at once");
            for (int i = 0; i < 10; i++) s.Zombies.Tick(0.1);
            Assert.Greater(z.ModeTime, before + 0.9f, "its interest runs out meanwhile");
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

        [Test]
        public void PreySeenOverTheNextBarrier_IsNotOut()
        {
            GameSession s = Quiet(5158);
            ZombieState z = AtTheBarricade(s, out Structure barricade);
            Vec3 b = barricade.Position;
            float size = TestSupport.Content.Building(barricade.DefId).SizeX;
            Structure next = TestSupport.Build(s.World, "barricade", b + new Vec3(0f, 0f, size));
            next.Yaw = 90f;
            z.Position = b + new Vec3(1.8f, 0f, 0f);
            // It has moved along behind the row: the straight way to it passes over the piece beside the one that is battered.
            Vec3 along = b + new Vec3(-1.8f, 0f, size * 2f);
            Vec3 over = z.Position + (along - z.Position) * 0.5f;
            Assert.Less(System.Math.Abs(over.Z - next.Position.Z), size * 0.5f);
            s.Player.Position = along;
            z.LastKnownTarget = b + new Vec3(-1.8f, 0f, 0f);
            z.Yaw = -45f;
            s.Zombies.Tick(0.1);
            Assert.AreEqual(barricade.Id, z.BreachTarget);
            // With that piece gone it is.
            s.World.RemoveStructure(next.Id);
            z.Yaw = -45f;
            s.Zombies.Tick(0.1);
            Assert.IsFalse(z.BreachTarget.IsValid);
        }
    }
}
