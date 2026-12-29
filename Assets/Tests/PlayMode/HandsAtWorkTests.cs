using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>Hands at the water and at a fire: at the contact they are where the effect comes from, whichever way the ground lies.</summary>
    public class HandsAtWorkTests
    {
        private const float Dt = 1f / 60f;

        private static void Until(HumanoidRig rig, BodyAction action, float progress)
        {
            for (int i = 0; i < 240 && !(rig.Action == action && rig.ActionProgress >= progress); i++) rig.Animate(0f, false, true, Dt);
            Assert.AreEqual(action, rig.Action);
        }

        private static void With(System.Action<HumanoidRig, Transform> look)
        {
            var body = new GameObject("Survivor");
            try
            {
                body.transform.SetPositionAndRotation(new Vector3(3f, 1f, -2f), Quaternion.Euler(0f, 40f, 0f));
                look(HumanoidRig.Create(body.transform, PlayerCharacter.SurvivorPalette, false), body.transform);
            }
            finally
            {
                Object.DestroyImmediate(body);
            }
        }

        [Test]
        public void FillingABottle_TheHandIsInTheWater([Values(0.05f, 0f, -0.08f)] float level) => With((rig, body) =>
        {
            Vector3 water = body.TransformPoint(new Vector3(0.12f, level, 0.47f));
            rig.PlayAction(BodyAction.Dip, water);
            Until(rig, BodyAction.Dip, BodyActions.Contact(BodyAction.Dip));
            Assert.Less(Vector3.Distance(rig.GripPoint(true), water), 0.12f, "the hand at the water");
            Assert.Less(rig.GripPoint(true).y, water.y + 0.02f, "under the surface, or the mouth of the bottle would be over it");
            Assert.Greater(body.InverseTransformPoint(rig.GripPoint(true)).z, 0.35f, "before the knees and not between them");
        });

        [Test]
        public void Drinking_BothHandsGoIntoTheWater_AndThenToTheMouth() => With((rig, body) =>
        {
            Vector3 water = body.TransformPoint(new Vector3(0.05f, 0f, 0.47f));
            rig.PlayAction(BodyAction.Scoop, water);
            Until(rig, BodyAction.Scoop, 0.4f);
            foreach (bool right in new[] { false, true }) Assert.Less(Vector3.Distance(rig.GripPoint(right), water), 0.16f, right ? "right" : "left");
            Assert.Less(Vector3.Distance(rig.GripPoint(true), rig.GripPoint(false)), 0.16f, "cupped together");
            Until(rig, BodyAction.Scoop, BodyActions.Contact(BodyAction.Scoop));
            foreach (bool right in new[] { false, true })
            {
                Assert.Less(Vector3.Distance(rig.GripPoint(right), rig.HeadCentre), 0.32f, (right ? "right" : "left") + " at the mouth");
                Assert.Greater(rig.GripPoint(right).y, water.y + 0.35f);
            }
        });

        [Test]
        public void LightingAFire_BothHandsAreAtTheKindling([Values(0.13f, 0.75f)] float high) => With((rig, body) =>
        {
            // In the ring of a campfire, and in a brazier at the height of the hips.
            Vector3 kindling = body.TransformPoint(new Vector3(0f, high, 0.5f));
            rig.PlayAction(BodyAction.Kindle, kindling);
            Until(rig, BodyAction.Kindle, BodyActions.Contact(BodyAction.Kindle));
            foreach (bool right in new[] { false, true }) Assert.Less(Vector3.Distance(rig.GripPoint(right), kindling), 0.17f, right ? "right" : "left");
        });
    }
}
