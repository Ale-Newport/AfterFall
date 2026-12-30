using System.Linq;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    public class StrideTests
    {
        private GameObject _body;

        [TearDown]
        public void Clean() => Object.DestroyImmediate(_body);

        private HumanoidRig Make(bool woman)
        {
            _body = new GameObject("On foot");
            var palette = PlayerCharacter.SurvivorPalette;
            palette.Female = woman;
            return HumanoidRig.Create(_body.transform, palette, false);
        }

        [Test]
        public void FollowLooksThroughTheOpeningOnEitherFlight([Values(0f, 90f, 143f, 270f)] float yaw)
        {
            var block = new PlacedPlan { Plan = BuildingPlans.MillbrookApartments(), Yaw = yaw };
            foreach (PlanStair stair in block.Plan.Stairs)
            {
                float heading = yaw + (stair.ZStart < stair.ZEnd ? 0f : 180f);
                float mid = (stair.X0 + stair.X1) * .5f;
                Vector3 on = block.ToWorld(mid, (stair.ZStart + stair.ZEnd) * .5f, stair.FromFloor).ToUnity() +
                    Vector3.up * (block.Plan.FloorHeight * .5f);
                Assert.Greater(StairRails.Framing(block, on, heading, out float up), .99f);
                Assert.Less(up, 0f);
                Assert.Greater(StairRails.Framing(block, on, heading + 180f, out float down), .99f);
                Assert.Greater(down, 30f);
                Assert.AreEqual(0f, StairRails.Framing(block, on, heading + 90f, out _));
                Assert.AreEqual(0f, StairRails.Framing(block, on + Vector3.up * block.Plan.FloorHeight, heading, out _));
                Vector3 exit = block.ToWorld(mid, stair.ZEnd, stair.FromFloor + 1).ToUnity();
                Assert.Greater(StairRails.Framing(block, exit, heading, out _), .99f);
            }
        }

        [Test]
        public void TheHandReleasesTheEndOfTheRailWithoutReachingBack(
            [Values(false, true)] bool woman, [Values(false, true)] bool right, [Values(30, 90)] int rate)
        {
            var rig = Make(woman);
            float dt = 1f / rate;
            float peak = 0f, remaining = 0f, gap = 0f;
            Vector3 side = right ? Vector3.right : Vector3.left;
            Vector3 velocity = Vector3.forward * 2.4f;
            for (int phase = 0; phase < 8; phase++)
            {
                Vector3 previous = Vector3.zero;
                int count = rate + phase * rate / 15;
                for (int i = 0; i < count + rate / 2; i++)
                {
                    float z = .18f + (i - count + 1) * 2.4f * dt;
                    Vector3 feet = new Vector3(0, Mathf.Max(0, -z * .59f), z);
                    _body.transform.position = feet;
                    float at = Mathf.Min(z + .18f, 0);
                    var point = side * .725f + new Vector3(0, .94f - at * .59f, at);
                    rig.SetMoveDirection(velocity, dt);
                    if (i < count) rig.SetRail(right, new HandHold(point, Vector3.down, side), stair: true);
                    rig.Animate(velocity.magnitude, false, true, dt);
                    Vector3 hand = rig.GripPoint(right) - feet;
                    if (i < count && rig.RailWeight(right) > .95f) gap = Mathf.Max(gap, Vector3.Distance(feet + hand, point));
                    if (i >= count) peak = Mathf.Max(peak, Vector3.Distance(previous, hand));
                    previous = hand;
                }
                remaining = Mathf.Max(remaining, rig.RailWeight(right));
            }
            TestContext.WriteLine($"{rig.ModelName} right {right} {rate} Hz, release peak {peak * 100:F1} cm, gap {gap * 100:F1} cm");
            Assert.Less(gap, .01f);
            Assert.AreEqual(0f, remaining);
            Assert.Less(peak, rate == 30 ? .16f : .065f);
        }

        [TestCase(false, 30)]
        [TestCase(true, 30)]
        [TestCase(false, 90)]
        [TestCase(true, 90)]
        public void AnkleAndToeStayStillThroughSupport(bool woman, int rate)
        {
            var rig = Make(woman);
            var bones = rig.GetComponentsInChildren<Transform>();
            Transform[] feet = { bones.First(t => t.name == "foot_l"), bones.First(t => t.name == "foot_r"),
                bones.First(t => t.name == "ball_l"), bones.First(t => t.name == "ball_r") };
            Vector3[] start = new Vector3[4];
            float dt = 1f / rate;
            void Move(Vector3 velocity, bool crouch = false)
            {
                int[] frames = new int[2];
                int steps = 0, loaded = 0;
                float worst = 0f;
                for (int i = 0; i < rate * 2; i++)
                {
                    _body.transform.position += velocity * dt;
                    rig.SetMoveDirection(velocity, dt);
                    rig.Animate(velocity.magnitude, crouch, true, dt);
                    for (int foot = 0; foot < 2; foot++)
                    {
                        if (!rig.Supporting(foot == 1))
                        {
                            frames[foot] = 0;
                            continue;
                        }
                        if (++frames[foot] == 2) steps++;
                        loaded++;
                        for (int j = foot; j < 4; j += 2)
                        {
                            Vector3 point = feet[j].position;
                            if (frames[foot] == 1) start[j] = point;
                            worst = Mathf.Max(worst, Vector3.Distance(start[j], point));
                        }
                    }
                }
                string label = $"{rig.ModelName} {rate} Hz {velocity} crouch {crouch}, {steps} steps, {loaded} samples, {worst * 1000f:F2} mm";
                TestContext.WriteLine(label);
                Assert.That(steps, Is.GreaterThanOrEqualTo(2), label);
                Assert.That(loaded, Is.GreaterThan(rate / 2), label);
                Assert.That(worst, Is.LessThan(.03f), label);
            }
            Move(Vector3.forward * PlayerCharacter.WalkSpeed);
            Move(Vector3.forward * PlayerCharacter.RunSpeed);
            Move(Vector3.forward * PlayerCharacter.SprintSpeed);
            Move(Vector3.left * 2f);
            Move(Vector3.back * 2f);
            Move(Vector3.back * PlayerCharacter.CrouchSpeed, true);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void KeepTheFootThroughAStairPitchAndAReversal(bool woman)
        {
            var rig = Make(woman);
            var bones = rig.GetComponentsInChildren<Transform>();
            Transform[] feet = { bones.First(t => t.name == "ball_l"), bones.First(t => t.name == "ball_r") };
            Vector3[] start = new Vector3[2];
            bool[] down = new bool[2];
            var ramp = new GameObject("Stair collision", typeof(BoxCollider));
            try
            {
                var slope = Quaternion.Euler(-30f, 0f, 0f);
                ramp.transform.rotation = slope;
                ramp.transform.position = slope * Vector3.down * .5f;
                ramp.transform.localScale = new Vector3(3f, 1f, 20f);
                Physics.SyncTransforms();
                rig.GroundFeet = true;
                int contacts = 0;
                float worst = 0f;
                for (int i = 0; i < 130; ++i)
                {
                    Vector3 v = slope * Vector3.forward * ((i < 65 ? 1f : -1f) * 2.4f / Mathf.Cos(Mathf.PI / 6));
                    _body.transform.position += v / 30f;
                    rig.SetMoveDirection(v, 1f / 30f);
                    rig.Animate(2.4f, false, true, 1f / 30f);
                    for (int foot = 0; foot < 2; ++foot)
                    {
                        bool planted = rig.Supporting(foot == 1);
                        if (planted && down[foot])
                        {
                            contacts++;
                            worst = Mathf.Max(worst, Vector3.Distance(feet[foot].position, start[foot]));
                        }
                        else start[foot] = feet[foot].position;
                        down[foot] = planted;
                    }
                }
                Assert.That(contacts, Is.GreaterThan(60));
                Assert.That(worst, Is.LessThan(.03f));
            }
            finally { Object.DestroyImmediate(ramp); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FatigueAndLoadLowerTheShoulders(bool woman)
        {
            var rig = Make(woman);
            var shoulder = rig.GetComponentsInChildren<Transform>().First(t => t.name == "upperarm_l");
            for (int i = 0; i < 40; i++) rig.Animate(0f, false, true, 1f / 30f);
            float upright = shoulder.position.y;
            rig.Exertion(1f, 1f, 1f);
            for (int i = 0; i < 40; i++) rig.Animate(0f, false, true, 1f / 30f);
            Assert.That(shoulder.position.y, Is.LessThan(upright - .03f));
        }
    }
}
