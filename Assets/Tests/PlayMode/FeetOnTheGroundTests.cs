using System.Collections.Generic;
using Afterfall.Domain.Corpses;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>
    /// Whoever walks on the NavMesh, which lies a hand off the real ground, has the feet on the ground all the same while the camera
    /// is near.
    /// </summary>
    public class FeetOnTheGroundTests
    {
        private const float Near = 5f * 5f, Far = 40f * 40f, Step = 1f / 30f;

        // Out of the way of whatever another test has left.
        private static readonly Vector3 At = new Vector3(-2000f, 300f, -2000f);

        private GameObject _host;
        private readonly List<GameObject> _floors = new List<GameObject>();

        [SetUp]
        public void Prepare()
        {
            _host = new GameObject("Walker");
            _host.transform.position = At;
        }

        [TearDown]
        public void Gone()
        {
            Object.DestroyImmediate(_host);
            foreach (GameObject floor in _floors) Object.DestroyImmediate(floor);
            _floors.Clear();
        }

        private static HumanoidRig Rig(Transform host, bool infected) => HumanoidRig.Create(host, new HumanoidRig.Palette
        {
            Model = infected ? "infected_f1" : "survivor_m", Female = infected, Skin = Color.gray, Shirt = Color.gray, Accent = Color.gray, Pants = Color.gray
        }, infected);

        /// <summary>A floor <paramref name="top"/> above the place of the body.</summary>
        private void Floor(float top, float fromX = -2f, float toX = 2f)
        {
            var floor = new GameObject("Floor") { layer = Layers.Structure };
            floor.transform.position = At + new Vector3((fromX + toX) * 0.5f, top - 0.5f, 0f);
            floor.AddComponent<BoxCollider>().size = new Vector3(toX - fromX, 1f, 4f);
            _floors.Add(floor);
            Physics.SyncTransforms();
        }

        private static Vector2 Ankles(HumanoidRig rig, bool stands, float squaredRange, int steps = 45)
        {
            for (int i = 0; i < steps; i++)
            {
                rig.FeelGround(stands, squaredRange);
                rig.Animate(0f, false, true, Step);
            }
            return new Vector2(rig.AnklePosition(false).y, rig.AnklePosition(true).y);
        }

        [TestCase(true, -0.12f)]
        [TestCase(true, 0.08f)]
        [TestCase(false, -0.12f)]
        public void TheFeetOfThoseNearby_AreOnTheGround_AndTheBodyWithThem(bool infected, float ground)
        {
            HumanoidRig rig = Rig(_host.transform, infected);
            Vector2 posed = Ankles(rig, true, Far);
            Assert.AreEqual(0f, rig.Lifted, 1e-4f, "far away the feet are where the pose has them");
            Floor(ground);

            Vector2 first = Ankles(rig, true, Near, 1);
            Assert.Less(Mathf.Abs(first.x - posed.x), Mathf.Abs(ground) * 0.7f, "no jump when the camera comes near");
            Vector2 near = Ankles(rig, true, Near);
            Assert.AreEqual(posed.x + ground, near.x, 0.02f);
            Assert.AreEqual(posed.y + ground, near.y, 0.02f);
            Assert.AreEqual(ground, rig.Lifted, 0.01f, "the hips, and the hit volume, go with them");

            Vector2 leaving = Ankles(rig, true, Far, 1);
            Assert.Less(Mathf.Abs(leaving.x - near.x), Mathf.Abs(ground) * 0.7f, "nor when it goes");
            Vector2 far = Ankles(rig, true, Far);
            Assert.AreEqual(posed.x, far.x, 0.02f);
            Assert.AreEqual(0f, rig.Lifted, 1e-4f);

            Ankles(rig, true, Near);
            Ankles(rig, false, Near);
            Assert.AreEqual(0f, rig.Lifted, 1e-4f, "whoever flies through the air stands on nothing");
        }

        [Test]
        public void OnAStep_EachFootHasItsOwnHeight()
        {
            HumanoidRig rig = Rig(_host.transform, false);
            Vector2 posed = Ankles(rig, true, Far);
            Floor(-0.1f);
            Floor(0.06f, 0f);
            Vector2 near = Ankles(rig, true, Near);
            Assert.AreEqual(0.16f, Mathf.Abs(near.x - posed.x - (near.y - posed.y)), 0.03f, "one foot on the step, one below it");
            Assert.AreEqual(-0.1f, rig.Lifted, 0.01f, "the hips are low enough for the lower one");
        }

        // The NavMesh runs up the slope a hand above it: between one ray and the next the ground under a foot rises as well.
        [Test]
        public void UpASlope_TheBodyGoesEvenly()
        {
            const float Slope = 25f, Pace = 0.02f;
            HumanoidRig rig = Rig(_host.transform, true);
            Quaternion lean = Quaternion.Euler(-Slope, 0f, 0f);
            var floor = new GameObject("Slope") { layer = Layers.Structure };
            floor.transform.SetPositionAndRotation(At + lean * new Vector3(0f, -0.6f, 0f), lean);
            floor.AddComponent<BoxCollider>().size = new Vector3(4f, 1f, 12f);
            _floors.Add(floor);
            Physics.SyncTransforms();
            Ankles(rig, true, Near);
            int rays = HumanoidRig.GroundRays;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < 60; i++)
            {
                _host.transform.position += lean * Vector3.forward * Pace;
                Ankles(rig, true, Near, 1);
                low = Mathf.Min(low, rig.Lifted);
                high = Mathf.Max(high, rig.Lifted);
            }
            Assert.Less(high, -0.05f, "it stands on the slope");
            Assert.Less(high - low, 0.005f, "and does not bob from one ray to the next");
            Assert.Less(HumanoidRig.GroundRays - rays, 60, "of 120 there would be");
        }

        // As at a street door: on the NavMesh, on the real step a hand below it from one frame to the next, and back again.
        [Test]
        public void PutOnTheRealGroundAndBack_TheFeetStayWhereTheyAre()
        {
            HumanoidRig rig = Rig(_host.transform, false);
            Floor(-0.12f);
            Vector2 stood = Ankles(rig, true, Near);
            _host.transform.position = At + Vector3.down * 0.12f;
            Vector2 down = Ankles(rig, false, Near, 1);
            Assert.AreEqual(stood.x, down.x, 0.01f, "not in the ground");
            Assert.AreEqual(stood.x, Ankles(rig, false, Near).x, 0.01f);
            Assert.AreEqual(0f, rig.Lifted, 1e-3f, "there the feet are where the pose has them");
            _host.transform.position = At;
            Vector2 up = Ankles(rig, true, Near, 1);
            Assert.AreEqual(stood.x, up.x, 0.01f, "nor in the air");
            Assert.AreEqual(stood.x, Ankles(rig, true, Near).x, 0.01f);
            // Whoever is put down somewhere else altogether has stood nowhere before.
            _host.transform.position = At + new Vector3(1.5f, 0.12f, 0f);
            Assert.Greater(Ankles(rig, true, Near, 1).x, stood.x + 0.03f);
        }

        /// <summary>No ray meets the stones of a curb: the hands, heels and heads of the dead lie on them all the same, and the trunk where it lay.</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void WhoeverFallsAcrossACurb_HasTheHandsOnItsStones(bool onFace)
        {
            const float Stone = 0.098f;
            Floor(0f);
            _floors[0].layer = Layers.Terrain;
            System.Func<Vector3, float> before = HumanoidRig.Stones;
            try
            {
                var limbs = new float[2, 4];
                float[] lies = new float[2], heads = new float[2];
                for (int i = 0; i < 2; i++)
                {
                    float stone = i * Stone;
                    HumanoidRig.Stones = _ => stone;
                    HumanoidRig rig = Rig(_host.transform, true);
                    rig.Animate(0f, false, true, Step);
                    rig.LieAs(3, BodyFall.Toppled, onFace);
                    rig.SetDead(true);
                    for (int k = 0; k < 90; k++) rig.Animate(0f, false, true, Step);
                    Assert.IsTrue(rig.LiesStill);
                    for (int hand = 0; hand < 2; hand++)
                    {
                        limbs[i, hand] = rig.GripPoint(hand == 0).y;
                        limbs[i, 2 + hand] = rig.AnklePosition(hand == 0).y;
                    }
                    lies[i] = rig.LieHeight;
                    heads[i] = rig.HeadPosition.y;
                    Object.DestroyImmediate(rig.gameObject);
                }
                Assert.AreEqual(lies[0], lies[1], 1e-3f, "the trunk");
                Assert.AreEqual(Stone, heads[1] - heads[0], 0.03f, "the head");
                int on = 0;
                for (int limb = 0; limb < 4; limb++)
                    // A hand that lies on the body stays there.
                    if (limbs[0, limb] < At.y + 0.14f)
                    {
                        on++;
                        Assert.AreEqual(Stone, limbs[1, limb] - limbs[0, limb], 0.03f, $"limb {limb}");
                    }
                Assert.Greater(on, 2);
            }
            finally
            {
                HumanoidRig.Stones = before;
            }
        }

        [Test]
        public void WhoeverStands_DoesNotAskForTheGroundAgainInEveryFrame()
        {
            HumanoidRig rig = Rig(_host.transform, true);
            Floor(-0.1f);
            Ankles(rig, true, Near, 5);
            int rays = HumanoidRig.GroundRays;
            Ankles(rig, true, Near, 60);
            Assert.LessOrEqual(HumanoidRig.GroundRays - rays, 12, "of 120 there would be");
            rays = HumanoidRig.GroundRays;
            Ankles(rig, true, Far, 60);
            Assert.AreEqual(rays, HumanoidRig.GroundRays, "and none at all far away");
        }
    }
}
