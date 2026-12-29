using System.Collections.Generic;
using Afterfall.Domain.Corpses;
using Afterfall.Persistence;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>Hands at the water, at a fire and on another body: at the contact they are where the effect comes from, and no wrist is bent as none can be.</summary>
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

        /// <summary>Places in trunks, load spaces and engine bays as somebody before their edge has them (height, and how far ahead): lower and farther off than the pose of a search reaches by itself.</summary>
        [TestCase(0.81f, 0.7f, BodyAction.Search)]
        [TestCase(0.75f, 0.71f, BodyAction.Search)]
        [TestCase(0.61f, 0.74f, BodyAction.Search)]
        [TestCase(1.03f, 0.76f, BodyAction.Search)]
        [TestCase(0.78f, 0.73f, BodyAction.Search)]
        [TestCase(0.78f, 0.73f, BodyAction.Repair)]
        public void WorkingOverAnEdge_BothHandsAreBeyondIt(float up, float ahead, BodyAction action) => With((rig, body) =>
        {
            Vector3 place = body.TransformPoint(new Vector3(0f, up, ahead));
            var hold = new HandHold(place, Vector3.down, body.TransformDirection(new Vector3(0f, -0.5f, 1f)).normalized);
            rig.PlayAction(action, place, () => hold);
            for (int i = 0; i < 60; i++) rig.Animate(0f, false, true, Dt);
            for (int i = 0; i < 80; i++)
            {
                rig.Animate(0f, false, true, Dt);
                Vector3 left = body.InverseTransformPoint(rig.GripPoint(false)), right = body.InverseTransformPoint(rig.GripPoint(true));
                foreach (Vector3 hand in new[] { left, right })
                {
                    Assert.Greater(hand.z, ahead - 0.14f, "in over the edge, which is 17 cm nearer");
                    Assert.That(hand.y, Is.InRange(up - 0.1f, up + 0.1f), "at that height, and not up at the lid");
                }
                Assert.That(right.x - left.x, Is.InRange(0.08f, 0.45f), "beside one another");
            }
        });

        [Test]
        public void ApproachingTheAmbulanceInOneFrame_StillSearchesUntilWalkingAway() => With((rig, body) =>
        {
            Vector3 place = body.TransformPoint(new Vector3(0f, 0.63f, 0.79f));
            var hold = new HandHold(place, Vector3.down, body.TransformDirection(new Vector3(0f, -0.5f, 1f)).normalized);
            rig.PlayAction(BodyAction.Search, place, () => hold);
            rig.Animate(1.8f, false, true, 0.3f);
            for (int i = 0; i < 72; i++) rig.Animate(0f, false, true, Dt);
            Assert.AreEqual(BodyAction.Search, rig.Action);
            foreach (bool right in new[] { false, true })
                Assert.Greater(body.InverseTransformPoint(rig.GripPoint(right)).z, 0.67f, "5 cm past the edge");
            for (int i = 0; i < 18; i++) rig.Animate(1.8f, false, true, Dt);
            Assert.AreEqual(BodyAction.None, rig.Action);
        });

        /// <summary>A wall right behind the car keeps them from its trunk: the arms are not drawn out after it.</summary>
        [Test]
        public void WorkOutOfReach_TheHandsStayBeforeTheBody([Values(1.4f, 2.2f)] float ahead) => With((rig, body) =>
        {
            Vector3 place = body.TransformPoint(new Vector3(0f, 0.8f, ahead));
            var hold = new HandHold(place, Vector3.down, body.TransformDirection(new Vector3(0f, -0.5f, 1f)).normalized);
            var free = new List<Vector3>();
            foreach (bool held in new[] { false, true })
            {
                rig.StopAction();
                for (int i = 0; i < 60; i++) rig.Animate(0f, false, true, Dt);
                if (held) rig.PlayAction(BodyAction.Search, place, () => hold);
                else rig.PlayAction(BodyAction.Search, place);
                for (int i = 0; i < 90; i++) rig.Animate(0f, false, true, Dt);
                foreach (bool right in new[] { false, true })
                {
                    Vector3 hand = body.InverseTransformPoint(rig.GripPoint(right));
                    if (held) Assert.Less(Vector3.Distance(hand, free[right ? 1 : 0]), 0.12f, "as in any search");
                    else free.Add(hand);
                }
            }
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

        /// <summary>A long gun or a shaft lies across in a shove: held as in the aim, both hands would be bent back square to the arms.</summary>
        [Test]
        public void ShovingWithALongThingAcross_TheWristsAreNearlyStraight([Values("shotgun", "hunting_rifle", "shovel", "sledgehammer")] string item) => With((rig, body) =>
        {
            Take(rig, item);
            Vector3 chest = body.TransformPoint(new Vector3(0f, 1.25f, 0.7f));
            rig.PlayAction(BodyAction.Shove, chest);
            Until(rig, BodyAction.Shove, BodyActions.Contact(BodyAction.Shove));
            foreach (bool right in new[] { false, true })
            {
                Assert.Less(rig.WristBend(right), 45f, right ? "right" : "left");
                Assert.Less(Vector3.Distance(rig.GripPoint(right), chest), 0.4f, (right ? "right" : "left") + " before the chest that is pushed");
            }
            NeverBentBack(rig, 60f);
        });

        /// <summary>What is short points back past the shoulder in the fist, which lies round it as the arm comes to it.</summary>
        [Test]
        public void ShovingWithSomethingInTheFist_TheWristIsNotBentBack([Values("pistol", "baseball_bat", "metal_axe")] string item) => With((rig, body) =>
        {
            Take(rig, item);
            Vector3 chest = body.TransformPoint(new Vector3(0f, 1.25f, 0.7f));
            rig.PlayAction(BodyAction.Shove, chest);
            Until(rig, BodyAction.Shove, 0.1f);
            NeverBentBack(rig, 60f);
        });

        private static void Take(HumanoidRig rig, string item)
        {
            rig.SetHeldItem(ContentJson.Load(ContentJson.FromLookup(name => Resources.Load<TextAsset>("Content/" + name)?.text)).Items.Get(item));
            for (int i = 0; i < 60; i++) rig.Animate(0f, false, true, Dt);
        }

        /// <summary>The right wrist from here to the end of the action.</summary>
        private static void NeverBentBack(HumanoidRig rig, float most)
        {
            BodyAction action = rig.Action;
            for (int i = 0; i < 240 && rig.Action == action; i++)
            {
                Assert.Less(rig.WristBend(true), most, $"{rig.ActionProgress:0.00} of the way through");
                rig.Animate(0f, false, true, Dt);
            }
            Assert.AreNotEqual(action, rig.Action, "it came to its end");
        }

        [Test]
        public void AFist_StrikesWithAStraightWrist_AndStopsAtTheFace([Values(false, true)] bool left) => With((rig, body) =>
        {
            var other = new GameObject("Struck");
            try
            {
                other.transform.SetPositionAndRotation(body.TransformPoint(new Vector3(0f, 0f, 0.95f)), body.rotation * Quaternion.Euler(0f, 180f, 0f));
                HumanoidRig foe = HumanoidRig.Create(other.transform, new HumanoidRig.Palette { Model = "infected_m1", Turned = true, Skin = Color.gray, Shirt = Color.gray, Accent = Color.gray, Pants = Color.gray }, true);
                for (int i = 0; i < 30; i++)
                {
                    rig.Animate(0f, false, true, Dt);
                    foe.Animate(0f, false, true, Dt);
                }
                rig.Backhand = left;
                rig.PlayAction(BodyAction.Punch, foe.StruckAt(BodyAction.Punch, body.position));
                Until(rig, BodyAction.Punch, BodyActions.Contact(BodyAction.Punch));
                Assert.Less(rig.WristBend(!left), 25f);
                Assert.That(Vector3.Distance(rig.GripPoint(!left), foe.HeadCentre), Is.InRange(0.092f, 0.13f), "nearer to the middle of the head the knuckles are in the face, farther off they do not touch it");
            }
            finally
            {
                Object.DestroyImmediate(other);
            }
        });

        /// <summary>
        /// The rule by which the place beside a body is chosen knows how the one who kneels there stands, whether they search it or lay
        /// wood round it, walked up to it or sneaked; when the pose changes, the rule has to.
        /// </summary>
        [Test]
        public void WhoeverKneelsAtABody_StandsAsTheRuleSays([Values(false, true)] bool works, [Values(false, true)] bool sneaks) => With((rig, body) =>
        {
            for (int i = 0; i < 30; i++) rig.Animate(0f, sneaks, true, Dt);
            rig.KneelsToWork = works;
            if (works) rig.PlayAction(BodyAction.Harvest, body.TransformPoint(new Vector3(0f, 0.15f, 0.56f)));
            for (int i = 0; i < 240 && !(works ? rig.ActionProgress >= 0.5f : i >= 60); i++)
            {
                if (!works) rig.Stoop();
                rig.Animate(0f, sneaks, true, Dt);
            }
            List<KneelRules.Limb> limbs = rig.LimbsIn(body);
            KneelRules.Limb leftShin = limbs[4], rightShin = limbs[9];
            void Lies(Afterfall.Core.Vec3 at, Afterfall.Core.Vec3 rule, string what) => Assert.Less(Afterfall.Core.Vec3.DistanceXZ(at, rule), 0.07f, $"{what} at {at.X:0.00}, {at.Z:0.00}");
            Lies(leftShin.To, KneelRules.Heel, "the left foot");
            Lies(rightShin.From, KneelRules.Knee, "the right knee");
            Lies(rightShin.To, KneelRules.Ankle, "the right ankle");
            Assert.That(rightShin.From.Y, Is.InRange(0.04f, 0.16f), "that knee is on the ground, and not in it");
            Assert.Greater(leftShin.From.Y, 0.3f, "and the other is not");
        });

        /// <summary>Whoever sneaks up to something low goes down to it from there, and no farther than somebody who walked.</summary>
        [Test]
        public void LowWork_KeepsTheKneesOutOfTheGround([Values(BodyAction.PickUp, BodyAction.Harvest, BodyAction.Search, BodyAction.Treat, BodyAction.Kindle, BodyAction.Dip)] BodyAction action, [Values(false, true)] bool sneaks) => With((rig, body) =>
        {
            for (int i = 0; i < 30; i++) rig.Animate(0f, sneaks, true, Dt);
            rig.PlayAction(action, body.TransformPoint(new Vector3(0f, action == BodyAction.Treat ? 0.5f : 0.15f, action == BodyAction.Treat ? 0.3f : 0.5f)));
            for (int i = 0; i < 240 && rig.Action == action; i++)
            {
                rig.Animate(0f, sneaks, true, Dt);
                List<KneelRules.Limb> limbs = rig.LimbsIn(body);
                foreach (int shin in new[] { 4, 9 }) Assert.Greater(limbs[shin].From.Y, 0.04f, $"a knee at {rig.ActionProgress:0.00} of the way through");
            }
        });
    }
}
