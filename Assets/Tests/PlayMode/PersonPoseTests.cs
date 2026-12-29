using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Content;
using Afterfall.Domain.Corpses;
using Afterfall.Persistence;
using Afterfall.Presentation;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>How the living hold themselves and what they wear: standing, running for their life, getting up in a skirt, bitten, and with a pack on.</summary>
    public class PersonPoseTests
    {
        private const float Step = 1f / 60f;

        private GameObject _host;

        [TearDown]
        public void Gone()
        {
            if (_host != null) Object.DestroyImmediate(_host);
            CharacterModels.ShowsBites = true;
        }

        private HumanoidRig Body(string model, int variant = 0, bool turned = false, bool bitten = false, bool byVariant = false, bool pack = false)
        {
            if (_host != null) Object.DestroyImmediate(_host);
            _host = new GameObject("Person");
            return HumanoidRig.Create(_host.transform, new HumanoidRig.Palette
            {
                Model = byVariant ? null : model, Variant = variant, Female = model.Contains("_f"), Turned = turned, Bitten = bitten, Backpack = pack,
                Skin = Color.gray, Shirt = Color.gray, Accent = Color.gray, Pants = Color.gray
            }, turned);
        }

        private static void Go(HumanoidRig rig, float seconds, float speed = 0f, Action each = null)
        {
            for (float t = 0f; t < seconds; t += Step)
            {
                rig.Animate(speed, false, true, Step);
                each?.Invoke();
            }
        }

        private static Transform Bone(HumanoidRig rig, string name) => rig.GetComponentsInChildren<Transform>(true).First(t => t.name == name);

        /// <summary>Degrees a line from one bone to another stands off the vertical.</summary>
        private static float OffPlumb(HumanoidRig rig, string from, string to) => Vector3.Angle(Bone(rig, to).position - Bone(rig, from).position, Vector3.down);

        [Test]
        public void WhoeverSitsDownOnABed_KeepsTheFeetWhereTheyStood()
        {
            foreach (float side in new[] { -1f, 1f })
            {
                HumanoidRig rig = Body("colonist_m");
                var bed = new Bedding { Height = 0.5f, Tilt = Quaternion.identity, Stand = new Vector3(side * 0.75f, 0f, -0.3f), Facing = side * 90f, Back = 0.42f };
                Vector3 stand = _host.transform.TransformPoint(bed.Stand);
                for (float along = HumanoidRig.BedStanding; along <= HumanoidRig.BedSitting; along += 0.05f)
                {
                    rig.AnimateBed(bed, along, Step);
                    foreach (string foot in new[] { "foot_l", "foot_r" })
                    {
                        Vector3 at = Bone(rig, foot).position - stand;
                        Assert.Less(new Vector2(at.x, at.z).magnitude, 0.3f, $"side {side}, {along:0.00} of the way down: {foot} at {at}");
                        Assert.Less(Mathf.Abs(at.y - CharacterLayout.AnkleY), 0.1f, $"side {side}, {along:0.00} of the way down: {foot} at {at}");
                    }
                }
            }
        }

        [Test]
        public void WhoeverStands_LetsTheArmsHang_EachInTheirOwnWay()
        {
            var seen = new List<float>();
            for (int who = 0; who < 7; who++)
            {
                HumanoidRig rig = Body(who % 2 == 0 ? "colonist_m" : "colonist_f2", who);
                Go(rig, 1f);
                foreach (string side in new[] { "_l", "_r" })
                {
                    float worst = 0f, sum = 0f;
                    int n = 0;
                    Go(rig, 3f, 0f, () =>
                    {
                        float off = OffPlumb(rig, "lowerarm" + side, "hand" + side);
                        worst = Mathf.Max(worst, off);
                        sum += off;
                        n++;
                    });
                    Assert.Less(worst, 42f, $"person {who}{side}: the forearm is held out");
                    seen.Add(sum / n);
                }
            }
            Assert.Greater(seen.Max() - seen.Min(), 4f, "They do not all stand alike");
        }

        [Test]
        public void WhoeverFlees_RunsBentForward_AndLooksBackAtThem([Values(-1f, 1f)] float side)
        {
            HumanoidRig rig = Body("colonist_m2");
            Go(rig, 1.5f, 5f);
            float jog = 0f, flight = 0f;
            Go(rig, 1f, 5f, () => jog += OffUpright(rig));

            rig.Fleeing = rig.Frightened = true;
            rig.FleesFrom = _host.transform.position + new Vector3(side * 6f, 0f, -6f);
            Go(rig, 0.6f, 5f);
            float most = 0f;
            int looks = 0, frames = 0;
            bool was = false;
            Go(rig, 9f, 5f, () =>
            {
                if (rig.LooksBack && !was) looks++;
                was = rig.LooksBack;
                // The face, against the way they run: the eyes are before the head's bone.
                Vector3 face = Vector3.ProjectOnPlane(Eyes(rig) - Bone(rig, "head").position, Vector3.up);
                float turned = Vector3.SignedAngle(rig.transform.forward, face, Vector3.up) * side;
                if (rig.LooksBack) most = Mathf.Max(most, turned);
                else if (frames < 60)
                {
                    flight += OffUpright(rig);
                    frames++;
                }
            });
            Assert.That(looks, Is.InRange(2, 6), "They look round now and then");
            Assert.Greater(most, 60f, "over the shoulder on the side the danger is on");
            Assert.Greater(flight / frames, jog / 60f + 6f, "bent further forward than somebody out for a run");

            rig.Fleeing = rig.Frightened = false;
            Go(rig, 1f, 5f);
            Go(rig, 6f, 5f, () => Assert.IsFalse(rig.LooksBack));

            // Caught in the middle of a look back: whoever lies there looks at nobody.
            rig.Fleeing = true;
            for (int i = 0; i < 1200 && !rig.LooksBack; i++) Go(rig, Step, 5f);
            Assert.IsTrue(rig.LooksBack);
            rig.LieAs(5, BodyFall.Toppled, false);
            rig.SetDead(true);
            Assert.IsFalse(rig.LooksBack);
        }

        private static float OffUpright(HumanoidRig rig) => Vector3.SignedAngle(Vector3.up, Bone(rig, "neck_01").position - Bone(rig, "pelvis").position, rig.transform.right);

        private static Vector3 Eyes(HumanoidRig rig)
        {
            SkinnedMeshRenderer eyes = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name.EndsWith("_eyes", StringComparison.Ordinal));
            int head = Array.FindIndex(eyes.bones, b => b.name == "head");
            Vector3[] at = eyes.sharedMesh.vertices;
            Vector3 middle = Vector3.zero;
            foreach (Vector3 p in at) middle += p / at.Length;
            return eyes.bones[head].TransformPoint(eyes.sharedMesh.bindposes[head].MultiplyPoint3x4(middle));
        }

        [TestCase("colonist_f")]
        [TestCase("colonist_f2")]
        public void GettingUpInASkirt_TheKneesStayTogether(string model)
        {
            foreach (uint seed in new uint[] { 3, 8, 21 })
            {
                HumanoidRig rig = Body(model);
                Go(rig, 0.2f);
                rig.LieAs(seed, BodyFall.Toppled, false);
                rig.SetDead(true);
                Go(rig, 2.5f);
                rig.GetUp(1.3f);
                float apart = 0f;
                // When they have sat up; then one foot goes under the body.
                Go(rig, 1.3f * 0.36f);
                Go(rig, 1.3f * 0.06f, 0f, () => apart = Mathf.Max(apart, (Bone(rig, "calf_l").position - Bone(rig, "calf_r").position).magnitude));
                Assert.Less(apart, 0.26f, $"{model}, {seed}");
            }
        }

        private static List<string> Cloth(HumanoidRig rig) => rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.name.Contains("suit"))
            .Select(s => s.sharedMaterial.GetTexture("_BaseMap")).Select(t => t != null ? t.name : "").ToList();

        [TestCase("survivor_f")]
        [TestCase("colonist_m")]
        [TestCase("colonist_f")]
        [TestCase("colonist_m2")]
        [TestCase("colonist_f3")]
        public void ABite_IsSeenOnTheClothes_AndOnWhoRisesInThem(string model)
        {
            int who = CharacterModels.VariantOf(model, model.Contains("_f"), 1);
            HumanoidRig rig = Body(model, who, byVariant: true);
            Assert.AreEqual(model, rig.ModelName);
            Assert.IsFalse(rig.Bitten);
            Assert.IsNotEmpty(Cloth(rig));
            Assert.IsFalse(Cloth(rig).Any(t => t.EndsWith("_bitten", StringComparison.Ordinal)));
            rig.Bite();
            Assert.IsTrue(rig.Bitten);
            Assert.IsTrue(Cloth(rig).All(t => t.EndsWith("_bitten", StringComparison.Ordinal)), string.Join(", ", Cloth(rig)));

            rig = Body(model, who, true, true, true);
            Assert.AreEqual(model, rig.ModelName, "The same person");
            Assert.IsTrue(rig.Bitten);
            Assert.IsTrue(Cloth(rig).All(t => t.EndsWith("_bitten", StringComparison.Ordinal)), string.Join(", ", Cloth(rig)));

            // Without blood nobody shows one, whoever was dressed before the setting changed no more than whoever comes after it.
            CharacterModels.ShowsBites = false;
            Assert.IsFalse(Cloth(rig).Any(t => t.EndsWith("_bitten", StringComparison.Ordinal)), string.Join(", ", Cloth(rig)));
            rig = Body(model, who, byVariant: true);
            rig.Bite();
            Assert.IsNotEmpty(Cloth(rig));
            Assert.IsFalse(Cloth(rig).Any(t => t.EndsWith("_bitten", StringComparison.Ordinal)), string.Join(", ", Cloth(rig)));
            CharacterModels.ShowsBites = true;
            Assert.IsTrue(Cloth(rig).All(t => t.EndsWith("_bitten", StringComparison.Ordinal)), string.Join(", ", Cloth(rig)));
        }

        /// <summary>The other shirt of a body stays the same one when somebody in it is bitten, and when they rise in it.</summary>
        [TestCase("colonist_f", "_blue")]
        [TestCase("colonist_f2", "_blue")]
        [TestCase("colonist_m", "_cream")]
        [TestCase("colonist_m3", "_cream")]
        public void TheOtherShirt_KeepsItsColorThroughABite(string model, string dye)
        {
            HumanoidRig Dressed(bool other, bool turned)
            {
                if (_host != null) Object.DestroyImmediate(_host);
                _host = new GameObject("Person");
                return HumanoidRig.Create(_host.transform, new HumanoidRig.Palette
                {
                    Variant = CharacterModels.VariantOf(model, model.Contains("_f"), 1), Female = model.Contains("_f"), OtherShirt = other, Turned = turned, Bitten = turned,
                    Skin = Color.gray, Shirt = Color.gray, Accent = Color.gray, Pants = Color.gray
                }, turned);
            }

            Assert.IsTrue(Cloth(Dressed(false, false)).All(t => t.EndsWith("_diffuse", StringComparison.Ordinal)), "Whoever had the red one keeps it");
            HumanoidRig rig = Dressed(true, false);
            Assert.AreEqual(model, rig.ModelName);
            Assert.IsNotEmpty(Cloth(rig));
            Assert.IsTrue(Cloth(rig).All(t => t.EndsWith(dye, StringComparison.Ordinal)), string.Join(", ", Cloth(rig)));
            rig.Bite();
            Assert.IsTrue(Cloth(rig).All(t => t.EndsWith(dye + "_bitten", StringComparison.Ordinal)), string.Join(", ", Cloth(rig)));
            CharacterModels.ShowsBites = false;
            Assert.IsTrue(Cloth(rig).All(t => t.EndsWith(dye, StringComparison.Ordinal)), string.Join(", ", Cloth(rig)));
            CharacterModels.ShowsBites = true;
            Assert.IsTrue(Cloth(Dressed(true, true)).All(t => t.EndsWith(dye + "_bitten", StringComparison.Ordinal)), "Risen in it");
        }

        /// <summary>By night the eyes of the infected are seen from afar; by day they have an iris and a pupil.</summary>
        [Test]
        public void TheInfectedsEyes_GlowAtNight_AndHaveAPupil()
        {
            HumanoidRig rig = Body("colonist_m", turned: true);
            Material eyes = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).First(r => r.name.EndsWith("_eyes", StringComparison.Ordinal)).sharedMaterial;
            Assert.IsNotNull(eyes.GetTexture("_BaseMap"));
            Assert.IsNotNull(eyes.GetTexture("_EmissionMap"));
            CharacterModels.SetEyeLight(1f);
            float day = eyes.GetColor("_EmissionColor").maxColorComponent;
            CharacterModels.SetEyeLight(0.6f);
            float dusk = eyes.GetColor("_EmissionColor").maxColorComponent;
            CharacterModels.SetEyeLight(0.15f);
            float night = eyes.GetColor("_EmissionColor").maxColorComponent;
            Assert.Greater(night, 3f, "Nobody sees them from afar otherwise");
            Assert.Less(day, 0.1f, "By day it would burn iris and pupil out");
            Assert.That(dusk, Is.InRange(day * 2f, night * 0.5f));
        }

        /// <summary>A strand of a bob hung behind the lips and was seen when the mouth opened.</summary>
        [TestCase("colonist_f")]
        [TestCase("colonist_f2")]
        [TestCase("survivor_f")]
        public void NoHairIsSeen_ThroughAnOpenMouth(string model)
        {
            HumanoidRig rig = Body(model);
            SkinnedMeshRenderer[] parts = rig.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            SkinnedMeshRenderer eyes = parts.First(s => s.name.EndsWith("_eyes", StringComparison.Ordinal));
            Transform head = eyes.bones[eyes.sharedMesh.boneWeights[0].boneIndex0];
            Matrix4x4 eyeAt = eyes.sharedMesh.bindposes[Array.IndexOf(eyes.bones, head)];
            Vector3 between = Vector3.zero, up = head.InverseTransformDirection(rig.transform.up), ahead = head.InverseTransformDirection(rig.transform.forward), right = Vector3.Cross(up, ahead);
            foreach (Vector3 p in eyes.sharedMesh.vertices) between += eyeAt.MultiplyPoint3x4(p) / eyes.sharedMesh.vertexCount;
            int hairs = 0;
            foreach (SkinnedMeshRenderer hair in parts.Where(s => s.name.Contains("_hair")))
            {
                Matrix4x4 at = hair.sharedMesh.bindposes[Array.IndexOf(hair.bones, head)];
                Vector3[] points = hair.sharedMesh.vertices;
                int[] corners = hair.sharedMesh.triangles;
                for (int i = 0; i < corners.Length; i += 3)
                {
                    Vector3 off = at.MultiplyPoint3x4((points[corners[i]] + points[corners[i + 1]] + points[corners[i + 2]]) / 3f) - between;
                    float below = -Vector3.Dot(off, up), forward = Vector3.Dot(off, ahead);
                    hairs++;
                    Assert.IsFalse(Mathf.Abs(Vector3.Dot(off, right)) < 0.025f && below > 0.05f && below < 0.095f && forward > -0.035f && forward < 0.01f, $"{hair.name}: a strand in the mouth, {below:0.000} m under the eyes");
                }
            }
            Assert.Greater(hairs, 1000);
        }

        /// <summary>The strap of the overalls, which stands off the shoulder, stays under the one of the pack.</summary>
        [TestCase("survivor_m")]
        [TestCase("colonist_f3")]
        [TestCase("colonist_m2")]
        public void ThePacksStraps_LieOverWhateverIsWorn(string model)
        {
            ContentDatabase content = ContentJson.Load(ContentJson.FromLookup(name => Resources.Load<TextAsset>("Content/" + name)?.text));
            HumanoidRig rig = Body(model, pack: true);
            rig.WearPack(content.Items.All.First(i => i.Art?.Shape == "backpack" && i.Wear != null && i.Wear.Carry >= 4f));
            Go(rig, 0.5f);
            var cloth = new List<Vector3>();
            var shape = new Mesh();
            foreach (SkinnedMeshRenderer part in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => s.name.Contains("suit") && !s.name.EndsWith("_lod1", StringComparison.Ordinal)))
            {
                part.BakeMesh(shape, true);
                Vector3[] at = shape.vertices;
                foreach (int i in part.sharedMesh.triangles) cloth.Add(part.transform.TransformPoint(at[i]));
            }
            Object.DestroyImmediate(shape);
            int over = 0, under = 0;
            float shoulder = Bone(rig, "upperarm_l").position.y;
            foreach (MeshFilter strap in rig.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.sharedMesh.name.Contains("straps")))
            {
                Vector3[] at = strap.sharedMesh.vertices;
                int[] corners = strap.sharedMesh.triangles;
                for (int i = 0; i + 2 < corners.Length; i += 3)
                {
                    Vector3 a = strap.transform.TransformPoint(at[corners[i]]), b = strap.transform.TransformPoint(at[corners[i + 1]]), c = strap.transform.TransformPoint(at[corners[i + 2]]);
                    // What faces up on top of the shoulders.
                    if (Vector3.Cross(b - a, c - a).normalized.y < 0.7f || a.y < shoulder) continue;
                    // Out to its edges: that is where cloth comes through first.
                    foreach (Vector3 corner in new[] { a, b, c })
                    {
                        Vector3 top = Vector3.Lerp((a + b + c) / 3f, corner, 0.85f);
                        float? on = Above(cloth, top.x, top.z);
                        if (on == null || on > top.y + 0.05f) continue;
                        if (on > top.y + 0.001f) over++;
                        else under++;
                    }
                }
            }
            Assert.Greater(under, 36, "There are straps over the shoulders");
            Assert.LessOrEqual(over, under / 20, $"{over} pieces of the straps are under the clothes, {under} over them");
        }

        /// <summary>The highest of the triangles over a place.</summary>
        private static float? Above(List<Vector3> corners, float x, float z)
        {
            float? high = null;
            for (int i = 0; i < corners.Count; i += 3)
            {
                Vector3 a = corners[i], b = corners[i + 1], c = corners[i + 2];
                float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                if (Mathf.Abs(d) < 1e-10f) continue;
                float u = ((b.z - c.z) * (x - c.x) + (c.x - b.x) * (z - c.z)) / d, v = ((c.z - a.z) * (x - c.x) + (a.x - c.x) * (z - c.z)) / d;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                float y = a.y * u + b.y * v + c.y * (1f - u - v);
                if (high == null || y > high) high = y;
            }
            return high;
        }
    }
}
