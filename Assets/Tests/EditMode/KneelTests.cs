using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Corpses;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Whoever searches a body kneels beside it and on none of its arms and legs, however they lie.</summary>
    public class KneelTests
    {
        private static readonly Vec3 Chest = new Vec3(0f, 0.12f, 0f);

        private static Vec3 Way(float degrees) => new Vec3((float)Math.Sin(degrees * Math.PI / 180.0), 0f, (float)Math.Cos(degrees * Math.PI / 180.0));

        /// <summary>A body with its head along Z: each arm <paramref name="out0"/> degrees out from its side (180: over the head) and bent by so much at the elbow, the legs apart.</summary>
        private static List<KneelRules.Limb> Body(float head, float out0, float bent, float apart)
        {
            var limbs = new List<KneelRules.Limb>();
            foreach (float side in new[] { 1f, -1f })
            {
                Vec3 Turned(float degrees)
                {
                    Vec3 w = Way(degrees);
                    return new Vec3(w.X * side, 0f, -w.Z * head);
                }
                Vec3 shoulder = new Vec3(0.17f * side, 0f, 0.13f * head), elbow = shoulder + Turned(out0) * 0.28f, hand = elbow + Turned(out0 + bent) * 0.27f;
                limbs.Add(new KneelRules.Limb(shoulder, elbow, 0.055f));
                limbs.Add(new KneelRules.Limb(elbow, hand, 0.045f));
                limbs.Add(new KneelRules.Limb(hand, hand + Turned(out0 + bent) * 0.09f, 0.035f));
                Vec3 hip = new Vec3(0.09f * side, 0f, -0.42f * head), knee = hip + Turned(apart) * 0.42f;
                limbs.Add(new KneelRules.Limb(hip, knee, 0.08f));
                limbs.Add(new KneelRules.Limb(knee, knee + Turned(apart) * 0.42f, 0.06f));
            }
            return limbs;
        }

        [Test]
        public void WithNothingInTheWay_OneKneelsBesideTheChest([Values(1f, -1f)] float side)
        {
            KneelRules.Place at = KneelRules.Choose(Chest, new List<KneelRules.Limb>(), side, 1f);
            Assert.AreEqual(KneelRules.Beside * side, at.Spot.X, 1e-3f);
            Assert.AreEqual(0f, at.Spot.Z, 1e-3f);
            Assert.AreEqual(0f, Vec3.Distance(at.Hands, Chest), 1e-3f);
        }

        /// <summary>An arm stretched out to the side lies just where one would kneel.</summary>
        [Test]
        public void AnArmStretchedOut_IsNotKneltOn([Values(1f, -1f)] float side, [Values(1f, -1f)] float head)
        {
            List<KneelRules.Limb> limbs = Body(head, 80f, 0f, 8f);
            var chest = new KneelRules.Place { Spot = new Vec3(KneelRules.Beside * side, 0f, 0f), Hands = Chest };
            Assert.Less(KneelRules.RoomAt(chest, limbs), 0f, "beside the chest one is on it");
            KneelRules.Place at = KneelRules.Choose(Chest, limbs, side, head);
            Assert.GreaterOrEqual(at.Room, KneelRules.Enough);
            Assert.AreEqual(at.Room, KneelRules.RoomAt(at, limbs), 1e-5f, "the room it says it has");
        }

        [Test]
        public void HoweverTheArmsLie_NoLegOfTheOneWhoKneelsIsOnThem([Values(1f, -1f)] float side, [Values(1f, -1f)] float head)
        {
            for (float out0 = 0f; out0 <= 180f; out0 += 10f)
                for (float bent = -90f; bent <= 90f; bent += 30f)
                    for (float apart = 2f; apart <= 24f; apart += 11f)
                    {
                        KneelRules.Place at = KneelRules.Choose(Chest, Body(head, out0, bent, apart), side, head);
                        string how = $"arms {out0} degrees out and bent by {bent}, legs {apart} apart";
                        Assert.Greater(at.Room, 0f, how);
                        Assert.Greater(at.Spot.X * side, KneelRules.Beside - 1e-3f, how + ": on the side they came from");
                        Assert.LessOrEqual(at.Spot.X * side, KneelRules.Farthest + 1e-3f, how);
                        // The hands go for the chest or the pockets and not for the face, and they get there.
                        Assert.That(at.Hands.Z * head, Is.InRange(-KneelRules.HipsDown - 1e-3f, 1e-3f), how);
                        Assert.Less(Vec3.DistanceXZ(at.Hands, at.Spot), 0.88f, how);
                    }
        }
    }
}
