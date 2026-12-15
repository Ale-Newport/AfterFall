using System;
using System.Diagnostics;
using Afterfall.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Afterfall.EditorTools
{
    /// <summary>Plays the same nine gait controls used by the ozz benchmark through Unity Animator.</summary>
    public static class AnimatorCrowdBenchmark
    {
        private static readonly string[] Bones = { "pelvis", "chest", "head", "upper_arm_l", "forearm_l",
            "upper_arm_r", "forearm_r", "foot_target_l", "foot_target_r" };
        private static readonly int[] Parent = { -1, 0, 1, 1, 3, 1, 5, 0, 0 };

        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Requires an isolated batch editor.");
            var walk = GaitClips.Walk;
            AnimationClip clip = MakeClip(walk);
            try
            {
                foreach (int actors in new[] { 1, 32, 128, 512 }) Measure(clip, actors);
            }
            finally { UnityEngine.Object.DestroyImmediate(clip); }
        }

        private static AnimationClip MakeClip(GaitClips.Clip walk)
        {
            var clip = new AnimationClip { name = "Control walk", wrapMode = WrapMode.Loop, hideFlags = HideFlags.HideAndDontSave };
            var paths = new string[Bones.Length];
            for (int joint = 0; joint < Bones.Length; joint++)
            {
                paths[joint] = Parent[joint] < 0 ? Bones[joint] : paths[Parent[joint]] + "/" + Bones[joint];
                for (int axis = 0; axis < 7; axis++)
                {
                    // The pelvis and both foot targets translate. Every joint rotates.
                    if (axis < 3 && joint != 0 && joint < 7) continue;
                    var curve = new AnimationCurve();
                    for (int frame = 0; frame <= walk.frames.Length; frame++)
                    {
                        float phase = frame / (float)walk.frames.Length;
                        var pose = GaitClips.At(walk, phase);
                        Vector3 position = joint == 0 ? pose.Pelvis : joint == 7 ? pose.FootL : pose.FootR;
                        Vector3 angles = joint switch
                        {
                            0 => pose.PelvisRot, 1 => pose.ChestRot, 2 => pose.HeadRot,
                            3 => pose.ArmL, 4 => Vector3.right * pose.ForeL,
                            5 => pose.ArmR, 6 => Vector3.right * pose.ForeR,
                            7 => Vector3.right * pose.PitchL, _ => Vector3.right * pose.PitchR
                        };
                        float value = axis < 3 ? position[axis] : Quaternion.Euler(angles)[axis - 3];
                        int key = curve.AddKey(phase * walk.duration, value);
                        AnimationUtility.SetKeyLeftTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                        AnimationUtility.SetKeyRightTangentMode(curve, key, AnimationUtility.TangentMode.Linear);
                    }
                    string property = axis < 3 ? "m_LocalPosition." + "xyz"[axis] : "m_LocalRotation." + "xyzw"[axis - 3];
                    AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(paths[joint], typeof(Transform), property), curve);
                }
            }
            clip.EnsureQuaternionContinuity();
            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            return clip;
        }

        private static void Measure(AnimationClip clip, int actors)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var graph = PlayableGraph.Create("Gait control crowd");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            Transform foot = null;
            try
            {
                for (int actor = 0; actor < actors; actor++)
                {
                    var root = new GameObject("Walker");
                    var joints = new Transform[Bones.Length];
                    for (int j = 0; j < Bones.Length; j++)
                    {
                        joints[j] = new GameObject(Bones[j]).transform;
                        joints[j].SetParent(Parent[j] < 0 ? root.transform : joints[Parent[j]], false);
                    }
                    foot = joints[8];
                    var animator = root.AddComponent<Animator>();
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var player = AnimationClipPlayable.Create(graph, clip);
                    player.SetTime((actor * 0.037 % 1.0) * clip.length);
                    AnimationPlayableOutput.Create(graph, "Controls", animator).SetSourcePlayable(player);
                }
                graph.Play();
                graph.Evaluate(0f);
                Vector3 start = foot.position;
                graph.Evaluate(clip.length * 0.25f);
                if (Vector3.Distance(start, foot.position) < 0.01f) throw new InvalidOperationException("Animator did not move its foot target");
                var watch = Stopwatch.StartNew();
                for (int frame = 0; frame < 600; frame++) graph.Evaluate(1f / 60f);
                watch.Stop();
                UnityEngine.Debug.Log($"[Animator crowd] actors={actors} ms={watch.Elapsed.TotalMilliseconds / 600:F6} footY={foot.position.y:F4}");
            }
            finally { graph.Destroy(); }
        }
    }
}
