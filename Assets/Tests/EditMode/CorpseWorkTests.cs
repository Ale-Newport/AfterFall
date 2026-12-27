using System;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What is done with the dead: moved, buried or burnt, and what happens where they are left to rot.</summary>
    public class CorpseWorkTests
    {
        private static GameSession Session(int seed)
        {
            GameSession s = CorpseTests.Session(seed);
            s.Player.Inventory.ClearAll();
            return s;
        }

        private static OpResult Hold(Func<double, OpResult> work, double seconds)
        {
            OpResult r = OpResult.Success();
            for (double t = 0; t < seconds && r.Ok && r.Message.Length == 0; t += 0.2) r = work(0.2);
            return r;
        }

        /// <summary>Walks the survivor to a place in small steps, the world running.</summary>
        private static void Walk(GameSession s, Vec3 to)
        {
            for (int i = 0; i < 400 && Vec3.DistanceXZ(s.Player.Position, to) > 0.01f; i++)
            {
                Vec3 at = s.Player.Position, way = to - at;
                float d = Vec3.DistanceXZ(at, to), step = Math.Min(d, 0.15f);
                s.Player.Position = at + way * (step / d);
                TestSupport.Run(s, 0.1, 0.1);
            }
        }

        // ------------------------------------------------------------------ moving

        [Test]
        public void ABodyInTow_FollowsByTheAnkles_AndStaysWhereItIsLetGo()
        {
            GameSession s = Session(9301);
            CorpseState c = CorpseTests.Body(s, 1f);
            c.OnFace = true;
            c.Yaw = 90f;
            Vec3 head = c.Position + CorpseRules.Along(c) * CorpseRules.Length;
            float pace = s.SpeedMultiplier;
            Assert.IsTrue(s.TakeHold(c.Id).Ok);
            Assert.IsFalse(c.OnFace, "turned on its back");
            Assert.AreEqual(head.X, (c.Position + CorpseRules.Along(c) * CorpseRules.Length).X, 0.01f, "where it lay");
            Assert.AreEqual(pace * CorpseRules.DragPace, s.SpeedMultiplier, 0.001f);
            Assert.IsFalse(s.CanSprint);
            Assert.AreEqual("in_hand", s.SearchBody(c.Id, 1).Code);

            Walk(s, s.Player.Position + new Vec3(-6f, 0f, 0f));
            Assert.AreEqual(CorpseRules.DragReach, Vec3.DistanceXZ(c.Position, s.Player.Position), 0.05f);
            Assert.Greater(CorpseRules.Along(c).X, 0.99f, "the head trails behind");
            Walk(s, s.Player.Position + new Vec3(0f, 0f, 6f));
            Assert.Less(CorpseRules.Along(c).Z, -0.9f, "and comes round after the feet");

            GameSession t = CorpseTests.Reload(s);
            Assert.AreEqual(c.Id, t.DraggedBody);
            s.LetGo();
            Vec3 lies = c.Position;
            Walk(s, s.Player.Position + new Vec3(3f, 0f, 0f));
            Assert.AreEqual(lies, c.Position);
            Assert.AreEqual(pace, s.SpeedMultiplier, 0.001f);
        }

        [Test]
        public void TheHoldSlips_WhenTheSurvivorIsSuddenlyElsewhere()
        {
            GameSession s = Session(9302);
            CorpseState far = CorpseTests.Body(s, 2.4f), c = CorpseTests.Body(s, 1f);
            Assert.AreEqual("too_far", s.TakeHold(far.Id).Code);
            Assert.IsTrue(s.TakeHold(c.Id).Ok);
            Assert.AreEqual("busy", s.TakeHold(far.Id).Code);
            s.Player.Position += new Vec3(-10f, 0f, 0f);
            TestSupport.Run(s, 0.3, 0.1);
            Assert.IsFalse(s.DraggedBody.IsValid);
            Assert.IsFalse(c.Held);
        }

        // ------------------------------------------------------------------ burying

        [Test]
        public void ABurial_TakesAShovelAndOpenGround_AndLeavesAGrave()
        {
            GameSession s = Session(9303);
            CorpseState c = CorpseTests.Body(s, 1f);
            Assert.AreEqual("tool_required", s.BuryBody(c.Id, 0.2).Code);
            s.Player.Inventory.AddUpTo("shovel", 1);
            s.GroundGives = at => false;
            Assert.AreEqual("hard_ground", s.BuryBody(c.Id, 0.2).Code);
            s.GroundGives = null;
            c.Position += new Vec3(0.2f, 0f, 0f);
            int wear = s.Player.Inventory.GetSlot(0).Durability;
            Vec3 middle = CorpseRules.Middle(c);
            Assert.AreEqual("", Hold(dt => s.BuryBody(c.Id, dt), 3).Message, "not done yet");
            s.Player.Vitals.Stamina = 100f;
            Assert.IsNotEmpty(Hold(dt =>
            {
                s.Player.Vitals.Stamina = 100f;
                return s.BuryBody(c.Id, dt);
            }, 60).Message);
            Assert.IsEmpty(s.World.Corpses);
            GraveState g = s.World.Graves.Single();
            Assert.AreEqual(GraveKind.Mound, g.Kind);
            Assert.AreEqual(middle, g.Position);
            Assert.Less(s.Player.Inventory.GetSlot(0).Durability, wear);

            Assert.AreEqual("missing_items", s.MarkGrave(g.Position).Code);
            s.Player.Inventory.AddUpTo("planks", 2);
            s.Player.Inventory.AddUpTo("nails", 3);
            Assert.IsTrue(s.MarkGrave(g.Position).Ok);
            Assert.AreEqual(1, s.Player.Inventory.Count("planks"));
            Assert.AreEqual(1, s.Player.Inventory.Count("nails"));
            Assert.AreEqual(GraveKind.Marked, CorpseTests.Reload(s).World.Graves.Single().Kind);
            Assert.AreEqual("missing", s.MarkGrave(g.Position).Code);
        }

        [Test]
        public void NobodyDigsThroughARoadOrAFloor()
        {
            GameSession s = Session(9304);
            WorldLayout l = s.World.Layout;
            RoadPath road = l.Roads.First(r => r.Paved && !r.Rail && r.Points.Count > 1);
            Vec3 on = Vec3.Lerp(road.Points[0], road.Points[1], 0.5f);
            Assert.IsFalse(CorpseRules.SoftGround(l, on));
            Assert.IsTrue(CorpseRules.SoftGround(l, s.Player.Position));
        }

        [Test]
        public void Settlers_RememberThatTheDeadWereBuried()
        {
            GameSession s = Session(9305);
            ColonistState c = s.World.Colonists.Values.First();
            c.Recruited = true;
            c.Position = s.Player.Position + new Vec3(0f, 0f, 5f);
            s.Player.Inventory.AddUpTo("shovel", 1);
            CorpseState body = CorpseTests.Body(s, 1f);
            body.Name = "Marta";
            Hold(dt =>
            {
                s.Player.Vitals.Stamina = 100f;
                return s.BuryBody(body.Id, dt);
            }, 60);
            Assert.IsTrue(c.MoraleMemories.Exists(m => m.Reason == "Marta was buried" && m.Amount > 0f));
        }

        // ------------------------------------------------------------------ burning

        [Test]
        public void APyre_TakesPetrolAndAFlame_SpreadsAndLeavesAshes()
        {
            GameSession s = Session(9306);
            CorpseState c = CorpseTests.Body(s, 1f), beside = CorpseTests.Body(s, 2f), apart = CorpseTests.Body(s, 7f);
            Assert.AreEqual("no_flame", s.BurnBody(c.Id, 3).Code);
            s.Player.Inventory.AddUpTo("matches", 1);
            OpResult bare = s.BurnBody(c.Id, 3);
            Assert.AreEqual("no_fuel", bare.Code);
            StringAssert.EndsWith($"or {s.Content.Items.NameOf(CorpseRules.PyreWood)} ×{CorpseRules.PyreWoods}.", bare.Message);
            s.Player.Inventory.SetSlotRaw(5, new Domain.Items.ItemStack(FuelRules.Jerrycan, 1, 30));
            Assert.AreEqual("petrol", s.PyreWith());
            OpResult r = OpResult.Success();
            for (int i = 0; i < 12 && !c.Burning; i++) r = s.BurnBody(c.Id, CorpseRules.DouseSeconds + 0.1);
            Assert.IsTrue(c.Burning, r.Message);
            Assert.AreEqual(30 - CorpseRules.PetrolDl, s.Player.Inventory.GetSlot(5).Durability, "only what caught was used");
            Assert.AreEqual("burning", s.SearchBody(c.Id, 1).Code);

            s.Player.Position += new Vec3(-4f, 0f, 0f);
            TestSupport.Run(s, CorpseRules.CatchAfter + 0.5, 0.1);
            Assert.IsTrue(beside.Burning, "it lies against it");
            Assert.IsFalse(apart.Burning);
            GameSession t = CorpseTests.Reload(s);
            TestSupport.Run(s, CorpseRules.BurnSeconds + 2, 0.1);
            TestSupport.Run(t, CorpseRules.BurnSeconds + 2, 0.1);
            Assert.AreEqual(1, s.World.Corpses.Count);
            Assert.AreEqual(2, s.World.Graves.Count(g => g.Kind == GraveKind.Ashes));
            Assert.AreEqual(CorpseTests.Payload(s), CorpseTests.Payload(t));
        }

        [Test]
        public void NobodyBurnsABodyIndoors_AndThePromptKnowsIt()
        {
            GameSession s = Session(9310);
            CorpseState c = CorpseTests.Body(s, 1f);
            s.Player.Inventory.AddUpTo("matches", 1);
            s.Player.Inventory.SetSlotRaw(5, new Domain.Items.ItemStack(FuelRules.Jerrycan, 1, 30));
            Assert.IsTrue(s.BurnsHere(CorpseRules.Middle(c)), "under the open sky");
            Assert.IsTrue(s.BurnBody(c.Id, 0.2).Ok);
            PlacedPlan house = s.World.Layout.Plans.First(p => p.Plan.Rooms.Any(r => r.Floor == 0));
            PlanRoom room = house.Plan.Rooms.First(r => r.Floor == 0);
            c.Position = house.ToWorld((room.X0 + room.X1) * 0.5f, (room.Z0 + room.Z1) * 0.5f, 0);
            s.Player.Position = c.Position;
            Assert.IsNotNull(s.World.Layout.RoomAt(CorpseRules.Middle(c), out _));
            Assert.IsFalse(s.BurnsHere(CorpseRules.Middle(c)));
            Assert.AreEqual("indoors", s.BurnBody(c.Id, 0.2).Code);
        }

        [Test]
        public void AGraveOrAPyreOutOfReach_SaysToComeCloser()
        {
            GameSession s = Session(9311);
            CorpseState c = CorpseTests.Body(s, GameSession.InteractRange + 2f);
            Assert.AreEqual("Move closer.", s.BuryBody(c.Id, 0.2).Message);
            Assert.AreEqual("Move closer.", s.BurnBody(c.Id, 0.2).Message);
        }

        [Test]
        public void AFire_BurnsWhoeverStandsInIt()
        {
            GameSession s = Session(9307);
            CorpseState c = CorpseTests.Body(s, 1f);
            c.FireLeft = CorpseRules.BurnSeconds;
            s.World.CorpsesChanged();
            ZombieState z = s.Zombies.Spawn(CorpseRules.Middle(c), "wanderer", new DeterministicRandom(1));
            z.Mode = ZombieMode.Idle;
            float health = z.Health;
            s.Player.Position += new Vec3(-30f, 0f, 0f);
            float own = s.Player.Vitals.Health;
            TestSupport.Run(s, CorpseRules.FlareSeconds + 1.5, 0.1);
            Assert.Less(z.Health, health);
            Assert.AreEqual(own, s.Player.Vitals.Health, 0.01f, "far off");
            s.Player.Position = CorpseRules.Middle(c);
            TestSupport.Run(s, 1, 0.1);
            Assert.Less(s.Player.Vitals.Health, own);
        }

        [TestCase("wanderer")]
        [TestCase("runner")]
        [TestCase("bloated")]
        public void WhoeverFollowsANoise_GoesOnThroughTheFire(string archetype)
        {
            GameSession s = Session(9312);
            CorpseState c = CorpseTests.Body(s, 50f);
            c.Yaw = 90f;
            c.FireLeft = CorpseRules.BurnSeconds - CorpseRules.FlareSeconds;
            s.World.CorpsesChanged();
            Vec3 fire = CorpseRules.Middle(c), noise = fire + new Vec3(0f, 0f, 6f);
            ZombieState z = s.Zombies.Spawn(fire + new Vec3(0f, 0f, -4f), archetype, new DeterministicRandom(1));
            float health = z.Health;
            z.Mode = ZombieMode.Investigate;
            z.MoveTarget = noise;
            float past = 0f;
            for (int i = 0; i < 180 && !z.IsDead; i++)
            {
                TestSupport.Run(s, 0.1, 0.1);
                Assert.AreNotEqual(ZombieMode.Chase, z.Mode, "nobody is there to hunt");
                past = Math.Max(past, z.Position.Z - fire.Z);
            }
            Assert.IsFalse(z.IsDead, "it did not stay in the fire");
            Assert.Less(z.Health, health, "which burnt it");
            Assert.Greater(past, 6f - ZombieBrain.InvestigateArrival - 0.2f, "it came to where the noise was");
        }

        [Test]
        public void Firewood_DoesWithoutPetrol()
        {
            GameSession s = Session(9308);
            s.Player.Inventory.AddUpTo("matches", 1);
            s.Player.Inventory.AddUpTo(CorpseRules.PyreWood, CorpseRules.PyreWoods - 1);
            Assert.AreEqual("", s.PyreWith());
            s.Player.Inventory.AddUpTo(CorpseRules.PyreWood, 1);
            Assert.AreEqual("wood", s.PyreWith());
            CorpseState c = CorpseTests.Body(s, 1f);
            for (int i = 0; i < 12 && !c.Burning; i++) s.BurnBody(c.Id, CorpseRules.DouseSeconds + 0.1);
            Assert.IsTrue(c.Burning);
            Assert.AreEqual(0, s.Player.Inventory.Count(CorpseRules.PyreWood));
        }

        // ------------------------------------------------------------------ the smell

        private static float SickAfter(GameSession s, double hours)
        {
            s.Player.Vitals.Sickness = 0f;
            TestSupport.Run(s, hours * s.World.Clock.SecondsPerGameHour, 0.25);
            return s.Player.Vitals.Sickness;
        }

        [Test]
        public void RottingBodies_MakeIll_FreshOnesAndASingleOneDoNot()
        {
            GameSession s = Session(9309);
            CorpseTests.Body(s, 4f, CorpseRules.RipeHours + 1);
            Assert.AreEqual(0f, SickAfter(s, 1), "one alone");
            CorpseTests.Body(s, 5f, 1);
            Assert.AreEqual(0f, SickAfter(s, 1), "a fresh one beside it");
            for (int i = 0; i < 4; i++) CorpseTests.Body(s, 5f + i, CorpseRules.RipeHours + 1);
            int warned = 0;
            s.Events.Subscribe<Notification>(n =>
            {
                if (n.Message.Contains("rotting")) warned++;
            });
            Assert.Greater(SickAfter(s, 1), 5f);
            Assert.AreEqual(1, warned, "said once");
            s.Player.Position += new Vec3(-60f, 0f, 0f);
            Assert.AreEqual(0f, SickAfter(s, 1));
        }

        [Test]
        public void AMaskWithAFilter_KeepsTheSmellOff()
        {
            GameSession s = Session(9310);
            for (int i = 0; i < 6; i++) CorpseTests.Body(s, 4f + i, CorpseRules.RipeHours + 1);
            s.Player.Inventory.AddUpTo("hat_gas_mask", 1);
            Assert.IsTrue(s.Wear(0).Ok);
            Assert.AreEqual(0f, SickAfter(s, 1));
        }

        [Test]
        public void BodiesByTheCamp_WeighOnTheSettlers_UntilTheyAreGone()
        {
            GameSession s = Session(9311);
            ColonistState c = s.World.Colonists.Values.First();
            c.Recruited = true;
            for (int i = 0; i < 6; i++)
            {
                CorpseState body = CorpseTests.Body(s, 0f, CorpseRules.RipeHours + 1);
                body.Position = c.Position + new Vec3(3f + i * 0.2f, 0f, 0f);
            }
            TestSupport.Run(s, 21, 0.1);
            Assert.AreEqual(CorpseRules.CampMoraleMost, c.MoraleMemories.Single(m => m.Reason == "bodies near the camp").Amount);
            Assert.Greater(c.Vitals.Sickness, 0f);
            foreach (EntityId id in s.World.Corpses.Keys.ToList()) s.World.RemoveCorpse(id);
            TestSupport.Run(s, 3 * s.World.Clock.SecondsPerGameHour, 0.25);
            Assert.IsFalse(c.MoraleMemories.Exists(m => m.Reason == "bodies near the camp" && m.Until > s.Now));
        }

        [Test]
        public void SicknessFromTheSmell_IsNeverFasterThanAHeapAllows()
        {
            Assert.AreEqual(0f, CorpseRules.SicknessPerHour(1));
            Assert.Greater(CorpseRules.SicknessPerHour(2), TestSupport.Content.Survival.SicknessRecoveryPerHour, "two are just too many");
            Assert.LessOrEqual(CorpseRules.SicknessPerHour(200), 26f);
        }

        [Test]
        public void Graves_AreKeptInBounds_AndMarkedOnesStay()
        {
            GameSession s = Session(9312);
            s.World.AddGrave(new GraveState { Kind = GraveKind.Marked, Position = s.Player.Position });
            for (int i = 0; i < CorpseRules.MostGraves + 5; i++) s.World.AddGrave(new GraveState { Kind = i % 2 == 0 ? GraveKind.Mound : GraveKind.Ashes });
            Assert.AreEqual(CorpseRules.MostGraves, s.World.Graves.Count);
            Assert.IsTrue(s.World.Graves.Exists(g => g.Kind == GraveKind.Marked));
        }
    }
}
