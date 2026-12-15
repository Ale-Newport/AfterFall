using System;
using System.Diagnostics;
using Afterfall.Presentation;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;

namespace Afterfall.EditorTools
{
    public static class ReconstructionBenchmarks
    {
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Run in an isolated batch editor.");
            for (int repeat = 0; repeat < 3; repeat++) Pyramid();
            foreach (int actors in new[] { 1, 32, 128, 512 }) Crowd(actors);
        }

        // Matched to Jolt PerformanceTest/PyramidScene.h. Only simulation steps are timed.
        private static void Pyramid()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var previousMode = Physics.simulationMode;
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                var physics = scene.GetPhysicsScene();
                GameObject Box(Vector3 position, Vector3 dimensions)
                {
                    var body = new GameObject("Benchmark box");
                    SceneManager.MoveGameObjectToScene(body, scene);
                    body.transform.position = position;
                    body.AddComponent<BoxCollider>().size = dimensions;
                    return body;
                }
                Box(Vector3.down, new Vector3(100f, 2f, 100f));
                Rigidbody top = null;
                for (int level = 0; level < 15; level++)
                    for (int x = level / 2; x < 15 - (level + 1) / 2; x++)
                        for (int z = level / 2; z < 15 - (level + 1) / 2; z++)
                        {
                            int shift = level & 1;
                            var pos = new Vector3(-15 + x * 2 + shift, 1 + 2.5f * level, -15 + z * 2 + shift);
                            top = Box(pos, Vector3.one * 2f).AddComponent<Rigidbody>();
                            top.mass = 8000f;
                            top.sleepThreshold = 0f;
                        }
                Physics.SyncTransforms();
                var timer = Stopwatch.StartNew();
                for (int frame = 0; frame < 600; frame++) physics.Simulate(1f / 60f);
                timer.Stop();
                if (top == null || top.position.y >= 36f || top.position.y < 0f)
                    throw new InvalidOperationException("Pyramid failed to settle onto the floor.");
                Debug.Log($"[Benchmark] PhysX 1240 boxes, 600 steps, {600 / timer.Elapsed.TotalSeconds:F2} steps/s, final top y {top.position.y:F3}");
            }
            finally { Physics.simulationMode = previousMode; }
        }

        private static void Crowd(int actors)
        {
            var walk = GaitClips.Walk;
            var pose = new Matrix4x4[9];
            Matrix4x4 Local(Vector3 t, Vector3 r) => Matrix4x4.TRS(t, Quaternion.Euler(r), Vector3.one);
            var timer = Stopwatch.StartNew();
            for (int frame = 0; frame < 600; frame++)
                for (int actor = 0; actor < actors; actor++)
                {
                    var s = GaitClips.At(walk, frame / (60f * walk.duration) + actor * 0.037f);
                    pose[0] = Local(s.Pelvis, s.PelvisRot);
                    pose[1] = pose[0] * Local(Vector3.zero, s.ChestRot);
                    pose[2] = pose[1] * Local(Vector3.zero, s.HeadRot);
                    pose[3] = pose[1] * Local(Vector3.zero, s.ArmL);
                    pose[4] = pose[3] * Local(Vector3.zero, Vector3.right * s.ForeL);
                    pose[5] = pose[1] * Local(Vector3.zero, s.ArmR);
                    pose[6] = pose[5] * Local(Vector3.zero, Vector3.right * s.ForeR);
                    pose[7] = pose[0] * Local(s.FootL, Vector3.right * s.PitchL);
                    pose[8] = pose[0] * Local(s.FootR, Vector3.right * s.PitchR);
                }
            timer.Stop();
            Debug.Log($"[Benchmark] GaitClips {actors} actors, 9 controls, {timer.Elapsed.TotalMilliseconds / 600:F6} ms/frame, foot y {pose[8].m13:F4}");
        }
    }
}
