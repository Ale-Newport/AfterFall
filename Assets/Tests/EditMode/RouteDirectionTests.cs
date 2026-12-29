using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>"Turn around": who travels against their route is told so, soon, once, and nobody else is.</summary>
    public sealed class RouteDirectionTests
    {
        private const float Tick = 1f / 30f;

        private static RoadPath Road(IEnumerable<Vec3> points, bool oneWay = false)
        {
            var r = new RoadPath { Width = 8f, Paved = true, OneWay = oneWay };
            r.Points.AddRange(points);
            return r;
        }

        private static IEnumerable<Vec3> Line(Vec3 a, Vec3 b)
        {
            int n = Math.Max(1, (int)(Vec3.DistanceXZ(a, b) / 20f));
            for (int i = 0; i <= n; i++) yield return Vec3.Lerp(a, b, i / (float)n);
        }

        private static Vec3 P(float x, float z) => new Vec3(x, 0f, z);

        /// <summary>Somebody on the move: what they were told, how often it changed, and how far they had come when it was said.</summary>
        private sealed class Mover
        {
            private readonly RouteDirection _d = new RouteDirection();
            public Vec3 At;
            public int Changes;
            public float Covered, SaidAfter = -1f, TakenBackAfter = -1f;

            public Mover(Vec3 at)
            {
                At = at;
                _d.Move(at, Tick);
            }

            public bool Against => _d.Against;

            public void Take(RoadRoute r) => Tell(() => _d.Take(r));

            public void Go(Vec3 to, float speed, bool backing = false, bool driving = false)
            {
                while (Vec3.DistanceXZ(At, to) > 0.01f)
                {
                    float left = Vec3.DistanceXZ(At, to), step = Math.Min(left, speed * Tick);
                    Vec3 way = (to - At) * (1f / left);
                    At = At + way * step;
                    Covered += step;
                    Vec3? nose = driving || backing ? way * (backing ? -1f : 1f) : (Vec3?)null;
                    Tell(() => _d.Move(At, Tick, nose));
                }
            }

            public void Stand(float seconds)
            {
                for (float t = 0f; t < seconds; t += Tick) Tell(() => _d.Move(At, Tick));
            }

            private void Tell(Action a)
            {
                bool was = _d.Against;
                a();
                if (_d.Against == was) return;
                Changes++;
                if (_d.Against) SaidAfter = Covered;
                else TakenBackAfter = Covered;
            }
        }

        /// <summary>A straight road along X with the destination at its west end.</summary>
        private static RoadNetwork Straight() => RoadNetwork.Build(new List<RoadPath> { Road(Line(P(0f, 0f), P(3000f, 0f))) });

        [TestCase(0.7f, TestName = "Straying at half a stick")]
        [TestCase(1.6f, TestName = "Straying at a walk")]
        [TestCase(5f, TestName = "Straying at a run")]
        [TestCase(12f, TestName = "Straying at 43 km/h")]
        [TestCase(36f, TestName = "Straying at 130 km/h")]
        public void WhoLeavesTheWrongWay_IsTold_AndWhoTurnsRoundIsNotToldAnyMore(float speed)
        {
            var m = new Mover(P(1000f, 2.4f));
            m.Take(Straight().Route(m.At, P(10f, 0f)));
            Assert.IsFalse(m.Against, "nothing is said before anybody has moved");
            m.Go(P(1300f, 2.4f), speed, driving: speed > 6f);
            Assert.IsTrue(m.Against);
            Assert.AreEqual(1, m.Changes, "said once and not taken back while they go on");
            Assert.That(m.SaidAfter, Is.InRange(11f, Math.Max(15f, speed * 1.4f)), "soon, but not at the first step");
            float turned = m.Covered;
            m.Go(P(1300f, -2.4f), Math.Min(speed, 5f));
            m.Go(P(1100f, -2.4f), speed, driving: speed > 6f);
            Assert.IsFalse(m.Against);
            Assert.AreEqual(2, m.Changes);
            Assert.Less(m.TakenBackAfter - turned, Math.Max(12f, speed * 0.8f), "taken back a few steps after turning round");
        }

        [Test]
        public void WhoFollowsTheRoute_IsNeverTold_NotEvenWeavingOrStandingOrCrossingTheRoad()
        {
            var m = new Mover(P(1000f, 3f));
            m.Take(Straight().Route(m.At, P(10f, 0f)));
            for (int i = 1; i <= 40; i++) m.Go(P(1000f - i * 6f, i % 2 == 0 ? 3f : -3f), 1.6f);
            m.Stand(30f);
            // To the shop on the other side and back, and a few steps back for something seen on the way.
            m.Go(m.At + P(0f, 9f), 1.6f);
            m.Go(m.At + P(8f, 0f), 1.6f);
            m.Go(m.At + P(0f, -9f), 1.6f);
            m.Go(m.At + P(-200f, 0f), 4f);
            Assert.AreEqual(0, m.Changes);
        }

        [Test]
        public void OnABendingRoad_TheRoadCountsAndNotTheCompass()
        {
            // Bends of 25 m, each back on itself, and too close to one another for a short cut to pay.
            var bends = new List<Vec3>();
            for (int k = 0; k < 12; k++)
            {
                float x = k * 50f;
                bool up = k % 2 == 0;
                bends.AddRange(Line(P(x, up ? 0f : 30f), P(x, up ? 30f : 0f)));
                for (int a = 1; a < 8; a++)
                {
                    double at = Math.PI * a / 8;
                    bends.Add(P(x + 25f - 25f * (float)Math.Cos(at), up ? 30f + 25f * (float)Math.Sin(at) : -25f * (float)Math.Sin(at)));
                }
            }
            RoadNetwork net = RoadNetwork.Build(new List<RoadPath> { Road(bends) });
            var right = new Mover(bends[0]);
            right.Take(net.Route(bends[0], bends[bends.Count - 1]));
            foreach (Vec3 p in bends) right.Go(p, 14f, driving: true);
            Assert.AreEqual(0, right.Changes, "who follows the road round its bends goes the right way");

            int middle = bends.Count / 2;
            var wrong = new Mover(bends[middle]);
            wrong.Take(net.Route(bends[middle], bends[bends.Count - 1]));
            for (int i = middle - 1; i >= 0; i--)
            {
                // Out of reach of the old route the planner makes a new one from where they are.
                if (i % 6 == 0) wrong.Take(net.Route(wrong.At, bends[bends.Count - 1]));
                wrong.Go(bends[i], 14f, driving: true);
            }
            Assert.IsTrue(wrong.Against);
            Assert.AreEqual(1, wrong.Changes, "said once, whatever the bends and however often the route is planned again");
        }

        [Test]
        public void ANewRoute_IsJudgedByTheWayTheyCame()
        {
            RoadNetwork net = Straight();
            var car = new Mover(P(1000f, 2f));
            car.Go(P(1100f, 2f), 15f, driving: true);
            car.Take(net.Route(car.At, P(10f, 0f)));
            Assert.IsTrue(car.Against, "told at once and not after the next turn has been named");
            car.Take(net.Route(car.At, P(2900f, 0f)));
            Assert.IsFalse(car.Against, "another destination that lies ahead");

            var rested = new Mover(P(1000f, 2f));
            rested.Go(P(1100f, 2f), 1.6f);
            rested.Stand(5f);
            rested.Take(net.Route(rested.At, P(10f, 0f)));
            Assert.IsFalse(rested.Against, "who has stood for a while may go either way");
            rested.Take(null);
            rested.Go(P(1200f, 2f), 1.6f);
            Assert.IsFalse(rested.Against, "without a route there is no wrong way");
        }

        [Test]
        public void ARoutePlannedAgain_DoesNotCountTheSameStepsTwice()
        {
            RoadNetwork net = Straight();
            var m = new Mover(P(1000f, 2f));
            m.Take(net.Route(m.At, P(10f, 0f)));
            // Eight metres back for something left behind, while the streets of three new chunks come in one after the other.
            for (int i = 1; i <= 4; i++)
            {
                m.Go(P(1000f + i * 2f, 2f), 1.6f);
                m.Take(net.Route(m.At, P(10f, 0f)));
            }
            Assert.IsFalse(m.Against, "eight metres are eight metres");
            m.Go(P(1016f, 2f), 1.6f);
            Assert.IsTrue(m.Against);
            Assert.That(m.SaidAfter, Is.InRange(11f, 15f));
            m.Go(P(1013.5f, 2f), 1.6f);
            for (int i = 0; i < 4; i++) m.Take(net.Route(m.At, P(10f, 0f)));
            Assert.IsTrue(m.Against, "nor does one step back along the route become two");
            Assert.AreEqual(1, m.Changes);
        }

        [Test]
        public void StandingStillChangesNothing()
        {
            RoadNetwork net = Straight();
            var m = new Mover(P(1000f, 2f));
            m.Take(net.Route(m.At, P(10f, 0f)));
            m.Go(P(1050f, 2f), 12f, driving: true);
            m.Stand(60f);
            m.Take(net.Route(m.At, P(10f, 0f)));
            Assert.IsTrue(m.Against);
            Assert.AreEqual(1, m.Changes, "at a red light, or while streets are added to the network");
        }

        [Test]
        public void WhoBacksOut_DoesNotHaveToTurnRound()
        {
            var car = new Mover(P(1000f, 2f));
            car.Take(Straight().Route(car.At, P(10f, 0f)));
            car.Go(P(1040f, 2f), 3f, backing: true);
            Assert.IsFalse(car.Against, "the nose already points the right way");
            car.Go(P(900f, 2f), 12f, driving: true);
            Assert.AreEqual(0, car.Changes);
        }

        [Test]
        public void AcrossCountry_ThereIsMoreRoomToFindAWayRound()
        {
            RoadNetwork net = Straight();
            var m = new Mover(P(1000f, 200f));
            RoadRoute r = net.Route(m.At, P(10f, 0f));
            Assert.AreEqual(200f, r.ToRoad, 25f);
            m.Take(r);
            m.Go(P(1000f, 222f), 1.6f);
            Assert.IsFalse(m.Against, "round the back of the house");
            m.Go(P(1000f, 260f), 1.6f);
            Assert.IsTrue(m.Against, "but not on into the hills");
            m.Go(P(1000f, 230f), 1.6f);
            Assert.IsFalse(m.Against);

            // Beside the road in the right direction: the road is not what they walk on, but the way is right.
            var beside = new Mover(P(1000f, 25f));
            beside.Take(net.Route(beside.At, P(10f, 0f)));
            beside.Go(P(700f, 25f), 1.6f);
            Assert.AreEqual(0, beside.Changes);
        }

        [Test]
        public void WhoIsCarriedOff_StartsAnew()
        {
            var m = new Mover(P(1000f, 2f));
            m.Take(Straight().Route(m.At, P(10f, 0f)));
            m.Stand(20f);
            m.Go(P(1050f, 2f), 5f);
            Assert.IsTrue(m.Against);
            m.At = P(2000f, 2f);
            m.Stand(0.1f);
            Assert.IsFalse(m.Against);
        }

        [Test]
        public void AMissedTurn_CountsOnceTheCornerLiesWellBehind()
        {
            RoadNetwork net = RoadNetwork.Build(new List<RoadPath> { Road(Line(P(0f, 0f), P(1000f, 0f))), Road(Line(P(500f, 0f), P(500f, 600f))) });
            var car = new Mover(P(200f, -2f));
            car.Take(net.Route(car.At, P(500f, 590f)));
            car.Go(P(510f, -2f), 12f, driving: true);
            Assert.IsFalse(car.Against, "over the crossing a little: there is still time to turn");
            car.Go(P(545f, -2f), 12f, driving: true);
            Assert.IsTrue(car.Against);
            car.Take(net.Route(car.At, P(500f, 590f)));
            Assert.IsTrue(car.Against, "and from there the way leads back too");
            Assert.AreEqual(1, car.Changes);

            // The corner itself, cut or driven wide, is no wrong way.
            foreach (float wide in new[] { -4f, 0f, 6f })
            {
                var turning = new Mover(P(200f, -2f));
                turning.Take(net.Route(turning.At, P(500f, 590f)));
                turning.Go(P(500f + wide, -2f), 10f, driving: true);
                turning.Go(P(500f + wide, 300f), 10f, driving: true);
                Assert.AreEqual(0, turning.Changes);
            }
        }

        [Test]
        public void OnARoadWithOneDirection_TheWayOnIsNotTheWrongWay()
        {
            // Two carriageways far apart, joined at both ends: from the northern one the way to a place behind leads on, round the end.
            var roads = new List<RoadPath>
            {
                Road(Line(P(0f, 400f), P(1500f, 400f)), true), Road(Line(P(1500f, 0f), P(0f, 0f)), true),
                Road(Line(P(1500f, 400f), P(1500f, 0f))), Road(Line(P(0f, 0f), P(0f, 400f)))
            };
            RoadNetwork net = RoadNetwork.Build(roads);
            var car = new Mover(P(1200f, 400f));
            car.Go(P(1300f, 400f), 20f, driving: true);
            RoadRoute r = net.Route(car.At, P(200f, 0f));
            Assert.Greater(r.At(30f).X, 1310f, "the way leads on");
            car.Take(r);
            car.Go(P(1500f, 400f), 20f, driving: true);
            car.Go(P(1500f, 0f), 10f, driving: true);
            car.Go(P(1300f, 0f), 20f, driving: true);
            Assert.AreEqual(0, car.Changes);
        }

        [Test]
        public void ThePlanner_SaysTurnAround_InsteadOfATurnThatLiesBehind_AndKeepsSayingIt()
        {
            GameSession s = TestSupport.NewSession();
            WorldLayout l = s.World.Layout;
            RoadPath road = l.Roads.Where(r => !r.Rail && !r.FootOnly && !r.Airside && !r.OneWay).OrderByDescending(Length).First();
            // From the middle of the longest road along it, with the destination a little way behind.
            float half = Length(road) * 0.5f;
            Vec3 start = Along(road, half);
            Assert.IsTrue(s.SetWaypoint(Along(road, half - 220f), "Back there").Ok);
            Assert.NotNull(s.Routes.PlanNow(start));
            Assert.That(s.Routes.Guidance(), Does.Not.Contain(RoutePlanner.Back), "nobody has moved yet");
            const float speed = 12f;
            string last = null;
            int changes = 0;
            float said = -1f;
            for (float at = 0f; at < 200f; at += speed * Tick)
            {
                s.Routes.Update(Along(road, half + at), Tick);
                s.Routes.Guide(out string turn, out string left);
                Assert.IsNotEmpty(left);
                bool back = turn == RoutePlanner.Back;
                if (back && said < 0f) said = at;
                string kind = back ? "back" : "turn";
                if (last != null && kind != last) changes++;
                last = kind;
                Settle(s);
            }
            Assert.That(said, Is.InRange(10f, 40f), "said within three seconds at 43 km/h");
            Assert.AreEqual(1, changes, "and it stays, over every new route on the way");
            Assert.IsTrue(s.Routes.TurnAround);
            Assert.That(s.Routes.Guidance(), Does.StartWith(RoutePlanner.Back + " · "));

            for (float at = 200f; at > 150f; at -= speed * Tick)
            {
                s.Routes.Update(Along(road, half + at), Tick);
                Settle(s);
            }
            Assert.IsFalse(s.Routes.TurnAround, "turned round");
            Assert.That(s.Routes.Guidance(), Does.Not.Contain(RoutePlanner.Back));
            Assert.IsTrue(s.ClearWaypoint().Ok);
            s.Routes.Update(start, Tick);
            Assert.IsFalse(s.Routes.TurnAround);
        }

        [Test]
        public void ThePlanner_ForgetsNothingWhileTheGameIsPaused()
        {
            GameSession s = TestSupport.NewSession();
            RoadPath road = s.World.Layout.Roads.Where(r => !r.Rail && !r.FootOnly && !r.Airside && !r.OneWay).OrderByDescending(Length).First();
            float half = Length(road) * 0.5f;
            for (float at = 0f; at < 60f; at += 0.4f) s.Routes.Update(Along(road, half + at), Tick);
            // The map is open for a while: the car stands still in it, but it is on its way.
            s.Paused = true;
            for (int i = 0; i < 300; i++) s.Routes.Update(Along(road, half + 60f), Tick);
            Assert.IsTrue(s.SetWaypoint(Along(road, half - 220f), "Back there").Ok);
            s.Routes.PlanNow(Along(road, half + 60f));
            Assert.IsTrue(s.Routes.TurnAround, "the map says it before it is closed");
        }

        /// <summary>The planner's own thread keeps its pace in a test that runs faster than the clock.</summary>
        private static void Settle(GameSession s)
        {
            if (s.Routes.Planning) Thread.Sleep(10);
        }

        private static float Length(RoadPath road)
        {
            float sum = 0f;
            for (int i = 0; i + 1 < road.Points.Count; i++) sum += Vec3.DistanceXZ(road.Points[i], road.Points[i + 1]);
            return sum;
        }

        private static Vec3 Along(RoadPath road, float at)
        {
            for (int i = 0; i + 1 < road.Points.Count; i++)
            {
                float d = Vec3.DistanceXZ(road.Points[i], road.Points[i + 1]);
                if (at <= d) return Vec3.Lerp(road.Points[i], road.Points[i + 1], d <= 0f ? 0f : Math.Max(0f, at) / d);
                at -= d;
            }
            return road.Points[road.Points.Count - 1];
        }
    }
}
