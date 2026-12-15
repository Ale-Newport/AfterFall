using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterfall.EditorTools
{
    public static class PhysicsSceneBenchmarks
    {
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("Requires a batch editor.");
            string directory = Environment.GetEnvironmentVariable("AFTERFALL_PHYSICS_SCENES");
            string[] paths = Directory.GetFiles(directory ?? "", "*.scene");
            Array.Sort(paths, StringComparer.Ordinal);
            if (paths.Length == 0) throw new InvalidOperationException("Generate the shared workloads first.");
            var previous = Physics.simulationMode;
            try
            {
                Physics.simulationMode = SimulationMode.Script;
                foreach (string path in paths)
                    for (int repeat = 0; repeat < 3; repeat++) Measure(path);
            }
            finally { Physics.simulationMode = previous; }
        }

        private static void Measure(string path)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var bodies = new List<Rigidbody>();
            var contact = new PhysicsMaterial("Benchmark contact") { staticFriction = 0.5f, dynamicFriction = 0.5f };
            try
            {
                foreach (string line in File.ReadLines(path))
                {
                    string[] fields = line.Split(' ');
                    float Value(int i) => float.Parse(fields[i], CultureInfo.InvariantCulture);
                    Vector3 Vector(int i) => new Vector3(Value(i), Value(i + 1), Value(i + 2));
                    if (fields[0] == "joint")
                    {
                        Rigidbody parent = bodies[(int)Value(1)], limb = bodies[(int)Value(2)];
                        var joint = limb.gameObject.AddComponent<ConfigurableJoint>();
                        joint.connectedBody = parent;
                        joint.autoConfigureConnectedAnchor = false;
                        Vector3 anchor = Vector(3);
                        joint.anchor = limb.transform.InverseTransformPoint(anchor);
                        joint.connectedAnchor = parent.transform.InverseTransformPoint(anchor);
                        joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
                        joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
                        joint.enableCollision = true;
                        continue;
                    }
                    var go = new GameObject("Benchmark body");
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.position = Vector(1);
                    Collider collider;
                    if (fields[0] == "sphere")
                    {
                        var sphere = go.AddComponent<SphereCollider>();
                        sphere.radius = Value(4) * 0.5f;
                        collider = sphere;
                    }
                    else if (fields[0] == "box")
                    {
                        var box = go.AddComponent<BoxCollider>();
                        box.size = Vector(4);
                        collider = box;
                    }
                    else throw new InvalidDataException(line);
                    collider.sharedMaterial = contact;
                    Rigidbody body = null;
                    if (Value(7) > 0f)
                    {
                        body = go.AddComponent<Rigidbody>();
                        body.mass = Value(7);
                        body.sleepThreshold = 0f;
                        body.linearDamping = 0f;
                        body.angularDamping = 0.05f;
                        body.linearVelocity = Vector(8);
                        if (Value(11) != 0) body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    }
                    bodies.Add(body);
                }
                Physics.SyncTransforms();
                var physics = scene.GetPhysicsScene();
                var timer = Stopwatch.StartNew();
                for (int step = 0; step < 240; step++) physics.Simulate(1f / 60f);
                timer.Stop();
                uint hash = 2166136261u;
                void Mix(float coordinate)
                {
                    if (float.IsNaN(coordinate) || float.IsInfinity(coordinate)) throw new InvalidDataException("Invalid physics endpoint");
                    hash = unchecked((hash ^ (uint)BitConverter.SingleToInt32Bits(coordinate)) * 16777619u);
                }
                float minY = float.MaxValue, maxZ = float.MinValue;
                int count = 0;
                foreach (var body in bodies)
                {
                    if (body == null) continue;
                    Vector3 pos = body.position;
                    minY = Mathf.Min(minY, pos.y);
                    maxZ = Mathf.Max(maxZ, pos.z);
                    Mix(pos.x);
                    Mix(pos.y);
                    Mix(pos.z);
                    count++;
                }
                string name = Path.GetFileNameWithoutExtension(path);
                UnityEngine.Debug.Log($"[Physics scene] {name} bodies={count} ms={timer.Elapsed.TotalMilliseconds / 240:F6} minY={minY:F4} maxZ={maxZ:F4} hash={hash}");
                bool barrier = name == "continuous_ball" || name == "chassis_barrier" || name == "thrown_props";
                if (count == 0 || minY < -0.15f || (barrier && maxZ > 0.15f)) throw new InvalidDataException("Body passed a floor or barrier");
            }
            finally { UnityEngine.Object.DestroyImmediate(contact); }
        }
    }
}
