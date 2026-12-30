using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Content;
using Afterfall.Persistence;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>
    /// Bake the same skin that is drawn, then measure the nearest vertex of each distal phalanx against
    /// the authored contact section, in millimeters. The solver's targets are not used in the measurements.
    /// </summary>
    public class GraspTests
    {
        private ContentDatabase _content;
        private GameObject _body;
        private Mesh _skin;
        private const float Step = 1f / 60;

        [OneTimeSetUp]
        public void Load() => _content = ContentJson.Load(ContentJson.FromLookup(name => Resources.Load<TextAsset>("Content/" + name)?.text));

        [TearDown]
        public void Clean()
        {
            Object.DestroyImmediate(_skin);
            Object.DestroyImmediate(_body);
        }

        private HumanoidRig Survivor(bool woman)
        {
            _body = new GameObject("Survivor");
            _skin = new Mesh();
            var palette = PlayerCharacter.SurvivorPalette;
            palette.Female = woman;
            return HumanoidRig.Create(_body.transform, palette, false);
        }

        private void Measure(HumanoidRig rig, bool right, Func<Vector3, float> gap, string label, params string[] pads)
        {
            var skin = rig.GetComponentsInChildren<SkinnedMeshRenderer>().Single(r => r.name.EndsWith("_skin", StringComparison.Ordinal));
            Transform[] bones = skin.bones;
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            skin.BakeMesh(_skin, true);
            Vector3[] points = _skin.vertices;
            string suffix = right ? "_03_r" : "_03_l";
            var gaps = new Dictionary<string, float>();
            for (int i = 0; i < points.Length; i++)
            {
                string joint = bones[weights[i].boneIndex0].name;
                if (!joint.EndsWith(suffix, StringComparison.Ordinal)) continue;
                float distance = gap(skin.transform.TransformPoint(points[i]));
                if (!gaps.TryGetValue(joint, out float least) || distance < least) gaps[joint] = distance;
            }
            foreach (string pad in pads)
            {
                float distance = gaps[pad + suffix];
                string what = $"{rig.ModelName} {label} {pad}{suffix}";
                TestContext.WriteLine($"{what} {distance:F2} mm");
                Assert.That(distance, Is.InRange(-5f, 10f), what);
            }
        }

        private static float Box(Vector3 p, Vector3 center, Vector3 extent)
        {
            Vector3 q = p - center;
            q = new Vector3(Mathf.Abs(q.x), Mathf.Abs(q.y), Mathf.Abs(q.z)) - extent;
            return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(0f, Mathf.Max(q.x, Mathf.Max(q.y, q.z)));
        }

        private static float Surface(string id, Vector3 p)
        {
            switch (id)
            {
                case "water_bottle": return Mathf.Max(new Vector2(p.x, p.z).magnitude - 34.3f, Mathf.Abs(p.y - 68) - 68);
                case "canned_potato": return Mathf.Max(new Vector2(p.x, p.z).magnitude - 38.1f, Mathf.Abs(p.y - 55) - 55);
                case "metal_axe": return new Vector2(p.y, p.z).magnitude - 14.5f;
                case "jerrycan": return Mathf.Min(new Vector2(p.y - 480, p.z).magnitude - 10, p.y - 443);
                case "book_carpentry": return Box(p, new Vector3(-1.8f, 15, 0), new Vector3(81.8f, 15.6f, 117.5f));
                case "key":
                    float radius = new Vector2(p.x + 6.06f, p.z - 21.15f).magnitude;
                    return Mathf.Max(Mathf.Abs(p.y - 1.1f) - 1.1f, Mathf.Max(3.8f - radius, radius - 12.5f));
                case "pistol": return Box(p, new Vector3(-2 + .19f * p.y, 0, 0), new Vector3(20, 50, 14));
                default: return Box(p, new Vector3(.19f * (p.y + 79), -69, 0), new Vector3(19, 54, 15));
            }
        }

        [Test]
        public void PadsTouchTheCarriedObject([Values(false, true)] bool woman,
            [Values("water_bottle", "canned_potato", "metal_axe", "jerrycan", "book_carpentry", "key", "pistol", "shotgun", "assault_rifle")] string id)
        {
            HumanoidRig rig = Survivor(woman);
            var item = _content.Items.Get(id);
            rig.SetHeldItem(item);
            for (int i = 0; i < 30; i++)
            {
                if (item.Firearm != null) rig.AimGun(Vector3.forward);
                rig.Animate(0f, false, true, Step);
            }
            Transform model = rig.Hand.Find("Held_" + id).GetChild(0);
            Assert.That(model.lossyScale.x, Is.EqualTo(1f).Within(.0001f));
            Vector3 Local(Vector3 p) => model.InverseTransformPoint(p) * 1000;
            // Only thumb and forefinger pinch the key. The trigger finger indexes outside the guard until firing.
            string[] pads = id == "key" ? new[] { "thumb", "index" } :
                item.Firearm != null ? new[] { "thumb", "middle", "ring", "pinky" } : new[] { "thumb", "index", "middle", "ring", "pinky" };
            Measure(rig, true, p => Surface(id, Local(p)), id, pads);
            if (id != "shotgun" && id != "assault_rifle") return;
            float ForeEnd(Vector3 world)
            {
                Vector3 p = Local(world);
                float wood = Box(p, new Vector3(156, 17.5f, 0), new Vector3(212, 17.5f, 20));
                float slide = Box(p, new Vector3(220, 14, 0), new Vector3(77, 22, 23.5f));
                float barrel = new Vector2(p.y - 50, p.z).magnitude - 8;
                return Mathf.Min(barrel, id == "shotgun" ? Mathf.Min(wood, slide) : wood);
            }
            Measure(rig, false, ForeEnd, id, "thumb", "index", "middle", "ring", "pinky");
        }

        [Test]
        public void ChangingAnAimedWeaponDoesNotDropEitherWristInOneFrame([Values(false, true)] bool woman)
        {
            HumanoidRig rig = Survivor(woman);
            float peak = 0f;
            foreach (string id in new[] { "pistol", "shotgun", "canned_potato" })
            {
                Vector3 l = rig.GripPoint(false), r = rig.GripPoint(true);
                var item = _content.Items.Get(id);
                rig.SetHeldItem(item);
                for (int i = 0; i < 30; i++)
                {
                    if (item.Firearm != null) rig.AimGun(Vector3.forward);
                    rig.Animate(0f, false, true, Step);
                    peak = Mathf.Max(peak, Vector3.Distance(l, rig.GripPoint(false)));
                    peak = Mathf.Max(peak, Vector3.Distance(r, rig.GripPoint(true)));
                    l = rig.GripPoint(false);
                    r = rig.GripPoint(true);
                }
            }
            Assert.Less(peak, .32f, "wrist displacement per 60 Hz frame");
        }

        [Test]
        public void AReachWithAToolKeepsTheTool()
        {
            HumanoidRig rig = Survivor(false);
            rig.SetHeldItem(_content.Items.Get("extinguisher"), inUse: true);
            rig.PlayAction(BodyAction.Reach, new Vector3(.1f, 1.1f, .55f));
            for (int i = 0; i < 21; i++) rig.Animate(0, false, true, Step);
            Assert.IsTrue(rig.Hand.Find("Held_extinguisher").gameObject.activeInHierarchy);
        }

        [Test]
        public void AHandOnTheCounterIsOpenAndEmpty([Values(false, true)] bool woman)
        {
            HumanoidRig rig = Survivor(woman);
            rig.SetHeldItem(_content.Items.Get("canned_potato"));
            for (int i = 0; i < 30; i++) rig.Animate(0, false, true, Step);
            GameObject can = rig.Hand.Find("Held_canned_potato").gameObject;
            Vector3 surface = new Vector3(.1f, .95f, .44f);
            rig.PlayAction(BodyAction.Reach, surface, () => new HandHold(surface, Vector3.down, Vector3.forward));
            for (int i = 0; i < 21; i++) rig.Animate(0, false, true, Step);
            Assert.IsFalse(can.activeInHierarchy);
            Measure(rig, true, p => 1000 * (p.y - surface.y), "counter", "index", "middle", "ring", "pinky");
            for (int i = 0; i < 60; i++) rig.Animate(0, false, true, Step);
            Assert.IsTrue(can.activeInHierarchy);
        }
    }
}
