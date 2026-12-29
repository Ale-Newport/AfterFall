using System;
using System.Collections.Generic;
using Afterfall.Domain.Corpses;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>
    /// What is drawn of a body stays in the boxes it is culled by, in every pose that leaves the box of someone standing: else
    /// hair, hands or the shadow vanish while the rest is in the picture.
    /// </summary>
    public class BodyBoxTests
    {
        private const float Step = 1f / 30f;

        private GameObject _host;

        [TearDown]
        public void Gone()
        {
            if (_host != null) Object.DestroyImmediate(_host);
        }

        private HumanoidRig Body(string model, bool infected, HumanoidRig.BodyKind kind = default)
        {
            Gone();
            _host = new GameObject("Body");
            HumanoidRig rig = HumanoidRig.Create(_host.transform, new HumanoidRig.Palette
            {
                Model = model, Kind = kind, Female = model.Contains("_f"), Skin = Color.gray, Shirt = Color.gray, Accent = Color.gray, Pants = Color.gray
            }, infected);
            Assert.IsNotEmpty(rig.GetComponentsInChildren<SkinnedMeshRenderer>(true), model + " has a skinned body");
            return rig;
        }

        private static void Go(HumanoidRig rig, float seconds, string pose, float speed = 0f, bool crouching = false, Action each = null)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                each?.Invoke();
                rig.Animate(speed, crouching, true, Step);
                Assert.IsTrue(rig.Boxed(), $"{pose}, {t:0.00} s on");
            }
            Whole(rig, pose);
        }

        /// <summary>Not the joints alone: every hair, fingertip and shoe is in the box it is culled by.</summary>
        private static void Whole(HumanoidRig rig, string pose)
        {
            var shape = new Mesh();
            var points = new List<Vector3>();
            try
            {
                foreach (SkinnedMeshRenderer part in rig.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!part.enabled || part.sharedMesh == null) continue;
                    part.BakeMesh(shape, true);
                    shape.GetVertices(points);
                    Matrix4x4 into = (part.rootBone != null ? part.rootBone : part.transform).worldToLocalMatrix * part.transform.localToWorldMatrix;
                    Bounds box = part.localBounds;
                    int outside = 0;
                    foreach (Vector3 p in points)
                        if (!box.Contains(into.MultiplyPoint3x4(p))) outside++;
                    Assert.AreEqual(0, outside, $"{pose}: {part.name}, points outside its box of {points.Count}");
                }
            }
            finally
            {
                Object.DestroyImmediate(shape);
            }
        }

        [TestCase("infected_m1")]
        [TestCase("infected_f1")]
        public void AnInfected_ThatShamblesCrawlsClawsAndFalls_IsDrawnWhole(string model)
        {
            HumanoidRig rig = Body(model, true);
            Go(rig, 1f, "shambling", 0.8f);
            rig.PlaySwing();
            Go(rig, 1f, "clawing");
            rig.LieAs(3, BodyFall.Toppled, false);
            rig.SetDown(true, 1f);
            Go(rig, 2f, "down");
            rig.SetDown(false, 1f);
            Go(rig, 2f, "getting up");

            rig = Body(model, true, HumanoidRig.BodyKind.Crawler);
            Go(rig, 2f, "crawling", 0.4f);
            rig.PlaySwing();
            Go(rig, 1f, "clawing from the ground");

            foreach (BodyFall fall in new[] { BodyFall.Toppled, BodyFall.Dropped, BodyFall.Thrown })
                foreach (bool onFace in new[] { false, true })
                {
                    rig = Body(model, true);
                    Go(rig, 0.2f, "standing");
                    rig.LieAs(3, fall, onFace);
                    rig.SetDead(true);
                    Go(rig, 2f, $"dead, {fall}, on the face: {onFace}");
                }
        }

        [TestCase("survivor_m")]
        [TestCase("survivor_f")]
        public void SomeoneWhoSitsCrouchesOrBendsDown_IsDrawnWhole(string model)
        {
            HumanoidRig rig = Body(model, false);
            Go(rig, 1f, "running", 6f);
            Go(rig, 1f, "crouching", 1f, true);
            Go(rig, 1f, "kneeling at a body", each: rig.Stoop);
            Go(rig, 1f, "dragging a body", each: rig.Haul);
            rig = Body(model, false);
            rig.SetSeated(true);
            Go(rig, 1f, "sitting in a car");
            rig = Body(model, false);
            foreach (BodyAction action in new[] { BodyAction.Harvest, BodyAction.Mine, BodyAction.Stomp, BodyAction.Shove })
            {
                rig.PlayAction(action, new Vector3(0.2f, 0.2f, 0.7f));
                Go(rig, 1.2f, action.ToString());
            }
        }
    }
}
