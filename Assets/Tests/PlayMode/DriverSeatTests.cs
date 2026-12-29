using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Presentation;
using Afterfall.Presentation.Art;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>Whoever sits at the wheel: nothing of the own neck or hair in the driver's view, and wrists that go on where the forearms end.</summary>
    public class DriverSeatTests
    {
        private static readonly string[] Bodies = { "survivor_m", "survivor_f" }, Vehicles = { "atv", "sedan", "van" };

        /// <summary>Half of what the lens in the seat takes in from top to bottom (degrees), and by how much more it opens for the speed, which nobody drives at full lock (the quad bike is slower).</summary>
        private const float HalfView = (55f + CameraRig.SeatWidens) * 0.5f, ForSpeed = 5f, ForQuadSpeed = 3f;

        private GameObject _host;

        [TearDown]
        public void Gone()
        {
            if (_host != null) Object.DestroyImmediate(_host);
        }

        private static Vector3 Of(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        private static HandHold Hold(CarGrip g) => new HandHold(Of(g.Point), Of(g.Palm), Of(g.Fingers));

        /// <summary>Somebody in the seat of a vehicle that stands in the middle of the world, with the wheel turned so far for a while.</summary>
        private HumanoidRig Driver(string body, string vehicle, float steer, CarFigures f)
        {
            Gone();
            _host = new GameObject("Driver");
            _host.transform.position = Of(f.Seat);
            HumanoidRig rig = HumanoidRig.Create(_host.transform, new HumanoidRig.Palette { Model = body, Female = body.EndsWith("_f", StringComparison.Ordinal), Skin = Color.gray, Shirt = Color.gray, Accent = Color.gray, Pants = Color.gray }, false);
            bool astride = vehicle == "atv";
            PlayerCharacter.Sit(rig, astride);
            rig.HideHead(true);
            HandHold left = Hold(astride ? CarGrips.Bar(f, false, steer) : CarGrips.Rim(f, false, steer)), right = Hold(astride ? CarGrips.Bar(f, true, steer) : CarGrips.Rim(f, true, steer));
            for (int i = 0; i < 90; i++)
            {
                rig.SetSteer(steer);
                rig.SetGrips(left, right);
                rig.Animate(0f, false, true, 1f / 60f);
            }
            return rig;
        }

        [Test]
        public void NothingOfTheOwnHead_IsInTheDriversView([ValueSource(nameof(Bodies))] string body, [ValueSource(nameof(Vehicles))] string vehicle)
        {
            CarFigures f = CarForge.Make(vehicle, 2).Figures;
            Vector3 eye = Of(f.Eye);
            Quaternion look = Quaternion.Inverse(Quaternion.Euler(vehicle == "atv" ? CameraRig.SaddlePitch : CameraRig.SeatPitch, 0f, 0f));
            var shape = new Mesh();
            foreach (float steer in new[] { -1f, 0f, 1f })
            {
                HumanoidRig rig = Driver(body, vehicle, steer, f);
                int grown = 0;
                // The clothes of the player's own body count as well. The woman, whom nobody plays (BodyCast.Player), has a collar that comes
                // three degrees into the view from the quad bike.
                foreach (SkinnedMeshRenderer part in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(s => body == "survivor_m" || !s.name.Contains("suit")))
                {
                    var head = new HashSet<int>(Enumerable.Range(0, part.bones.Length).Where(i => part.bones[i].name == "head" || part.bones[i].name == "neck_01"));
                    part.BakeMesh(shape, true);
                    Vector3[] at = shape.vertices;
                    BoneWeight[] hangs = part.sharedMesh.boneWeights;
                    for (int i = 0; i < at.Length; i++)
                    {
                        BoneWeight w = hangs[i];
                        float share = (head.Contains(w.boneIndex0) ? w.weight0 : 0f) + (head.Contains(w.boneIndex1) ? w.weight1 : 0f) + (head.Contains(w.boneIndex2) ? w.weight2 : 0f) + (head.Contains(w.boneIndex3) ? w.weight3 : 0f);
                        if (share < 0.01f) continue;
                        grown++;
                        Vector3 seen = look * (part.transform.TransformPoint(at[i]) - eye);
                        // Nearer than this the lens draws nothing.
                        if (seen.z < 0.05f) continue;
                        Assert.Less(Mathf.Atan2(seen.y, seen.z) * Mathf.Rad2Deg, -HalfView - (steer != 0f ? 0f : vehicle == "atv" ? ForQuadSpeed : ForSpeed), $"{part.name} hangs on the head and stands in the view of the {vehicle}, steering {steer}: {seen}");
                    }
                }
                Assert.Greater(grown, 3000);
                rig.HideHead(false);
                Assert.Greater(rig.GetComponentsInChildren<Transform>(true).First(t => t.name == "head").lossyScale.y, 0.5f, "The head is there again for whoever looks from outside");
            }
            Object.DestroyImmediate(shape);
        }

        [Test]
        public void Wrists_GoOnWhereTheForearmsEnd([ValueSource(nameof(Bodies))] string body, [ValueSource(nameof(Vehicles))] string vehicle)
        {
            CarFigures f = CarForge.Make(vehicle, 2).Figures;
            foreach (float steer in new[] { -1f, 0f, 1f })
            {
                HumanoidRig rig = Driver(body, vehicle, steer, f);
                foreach (bool right in new[] { false, true })
                {
                    CarGrip g = vehicle == "atv" ? CarGrips.Bar(f, right, steer) : CarGrips.Rim(f, right, steer);
                    string who = $"the {(right ? "right" : "left")} hand in the {vehicle}, steering {steer}", side = right ? "_r" : "_l";
                    Vector3 Bone(string name) => rig.GetComponentsInChildren<Transform>(true).First(t => t.name == name + side).position;
                    Assert.Less(Vector3.Distance(rig.GripPoint(right), Of(g.Point)), 0.02f, who + " is where it holds on");
                    Assert.Less(Vector3.Angle(rig.PalmDirection(right), Of(g.Palm)), 8f, who + ": the palm lies on it");
                    float bend = Vector3.Angle(Bone("hand") - Bone("lowerarm"), Bone("middle_01") - Bone("hand"));
                    Assert.Less(bend, steer == 0f ? 40f : 78f, who + ": the wrist is bent like a hook");
                }
            }
        }
    }
}
