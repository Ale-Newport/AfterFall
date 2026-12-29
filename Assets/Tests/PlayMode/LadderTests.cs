using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>A climber's hands on a ladder: on the rungs all the way up, and round the uprights where they go on above the last one.</summary>
    public class LadderTests
    {
        [Test]
        public void OverTheLastRungs_TheHandsCloseRoundTheUprights_WithTheArmsNotFoldedUp()
        {
            var stands = new GameObject("Ladder");
            var climber = new GameObject("Climber");
            try
            {
                Ladder ladder = stands.AddComponent<Ladder>();
                ladder.TopY = 9f;
                ladder.StileTop = 10.1f;
                HumanoidRig rig = HumanoidRig.Create(climber.transform, PlayerCharacter.SurvivorPalette, false);
                const float dt = 1f / 60f;
                float from = ladder.TopY - 2f;
                for (float y = from; y <= ladder.TopY; y += PlayerCharacter.ClimbSpeed * dt)
                {
                    climber.transform.SetPositionAndRotation(ladder.Stance(y), ladder.Facing);
                    ladder.Limbs(y, 0f, out Vector3 ankleL, out Vector3 ankleR, out HandHold handL, out HandHold handR);
                    rig.SetClimb(ankleL, ankleR, handL, handR, ladder.AtStiles(y));
                    rig.Animate(0f, false, true, dt);
                    // The first half second it only takes hold.
                    if (y < from + 0.3f) continue;
                    foreach (bool right in new[] { false, true })
                    {
                        HandHold hold = right ? handR : handL;
                        string where = $"{(right ? "right" : "left")} hand, {ladder.TopY - y:0.00} m below the landing";
                        Assert.Less(Vector3.Distance(rig.GripPoint(right), hold.Point), 0.06f, where);
                        if (ladder.AtStiles(y) < 1f) continue;
                        Assert.Greater(Vector3.Distance(rig.ShoulderPosition(right), hold.Point), 0.3f, where + ": the shoulder is too near its hold");
                        // Round the upright from the side, and not before it.
                        Vector3 at = ladder.transform.InverseTransformPoint(rig.GripPoint(right));
                        if (ladder.transform.InverseTransformPoint(hold.Point).z < 0.05f) Assert.Less(at.z, 0.08f, where + ": before the upright");
                    }
                    Assert.Less(Vector3.Distance(rig.AnklePosition(false), ankleL), 0.05f, "left foot");
                    Assert.Less(Vector3.Distance(rig.AnklePosition(true), ankleR), 0.05f, "right foot");
                }
            }
            finally
            {
                Object.DestroyImmediate(climber);
                Object.DestroyImmediate(stands);
            }
        }

        [Test]
        public void AHandAsHighAsItGoes_StaysOnTheUpright()
        {
            var stands = new GameObject("Ladder");
            try
            {
                Ladder ladder = stands.AddComponent<Ladder>();
                ladder.TopY = 9f;
                ladder.StileTop = 10.1f;
                for (float y = ladder.TopY - 0.3f; y <= ladder.TopY; y += 0.01f)
                {
                    ladder.Limbs(y, 0f, out _, out _, out HandHold left, out HandHold right);
                    Assert.AreEqual(0.03f, left.Point.z, 0.002f);
                    Assert.AreEqual(0.03f, right.Point.z, 0.002f);
                }
            }
            finally
            {
                Object.DestroyImmediate(stands);
            }
        }
    }
}
