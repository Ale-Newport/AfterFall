using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Afterfall.Presentation
{
    public sealed partial class AutoTour
    {
        // A separate physics scene ensures that no live terrain, triggers or actors can
        // accidentally serve as a bridge. Query the same colliders used in the player.
        private IEnumerator CoastalRooms(GameController gc)
        {
            var layout = gc.Session.World.Layout;
            Scene test = SceneManager.CreateScene("Interior walk", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var probe = new RoomProbe(test.GetPhysicsScene());
            int count = 0, rooms = 0, reached = 0, doors = 0, missed = 0;
            try
            {
                using var log = new StreamWriter(Path.Combine(_dir, "routes.tsv"));
                log.WriteLine("plan\troom\tfloor\tname\tsteps\tx\tz");
                for (int z = 0; z < layout.ChunksAcross; z++)
                    for (int x = 0; x < layout.ChunksAcross; x++)
                    {
                        var owner = new ChunkContent(x, z);
                        layout.Chunks.Populate(layout, owner);
                        foreach (var block in owner.Blocks)
                        {
                            var plan = BuildingPlans.PlaceCityBlock(block).Plan;
                            var root = new GameObject("Plot");
                            SceneManager.MoveGameObjectToScene(root, test);
                            PlanBuilder.Colliders(root.transform, plan, -1);
                            RoomProbe.Furnish(root.transform, plan, gc.Session.Content);
                            Physics.SyncTransforms();
                            probe.Search(plan, .36f);
                            if (!probe.Complete) probe.Search(plan, .22f);
                            if (!probe.Complete) probe.Search(plan, .095f);
                            doors += probe.Doors;
                            missed += probe.MissingDoors;
                            for (int i = 0; i < plan.Rooms.Count; i++)
                            {
                                var r = plan.Rooms[i];
                                var at = probe.Reached[i];
                                rooms++;
                                if (at.steps > 0) reached++;
                                else if (rooms - reached <= 8) Line($"Unreachable {plan.Id} {i} {r.Name}");
                                log.WriteLine(FormattableString.Invariant($"{plan.Id}\t{i}\t{r.Floor}\t{r.Name}\t{at.steps}\t{at.x:F3}\t{at.z:F3}"));
                            }
                            root.SetActive(false);
                            Destroy(root);
                            if (++count % 100 == 0)
                            {
                                log.Flush();
                                Line($"Walked {count} plans, {reached}/{rooms} rooms, {missed} missed entrances");
                            }
                            if ((count & 3) == 0) yield return null;
                        }
                    }
                Check(count == 4632 && rooms == 91505 && reached == rooms && missed == 0 && doors == 7646,
                    $"Capsule routes from outside {reached}/{rooms}, {doors - missed}/{doors} entrances, {count} buildings");
            }
            finally { SceneManager.UnloadSceneAsync(test); }
        }

        private sealed class RoomProbe
        {
            private const float Radius = PlayerCharacter.BodyRadius;
            private readonly PhysicsScene _physics;
            private readonly Collider[] _overlap = new Collider[1];
            private readonly Queue<(int x, int z, Vector3 pos, int steps)> _queue = new Queue<(int, int, Vector3, int)>();
            private int[] _seen = Array.Empty<int>();
            private int _pass;
            public (int steps, float x, float z)[] Reached;
            public int Doors, MissingDoors;
            public bool Complete;
            public RoomProbe(PhysicsScene physics) { _physics = physics; }

            public static void Furnish(Transform root, BuildingPlan p, ContentDatabase content)
            {
                foreach (var f in p.Fixtures)
                {
                    var def = content.Building(f.DefId);
                    var t = new GameObject(f.DefId).transform;
                    t.SetParent(root, false);
                    t.localPosition = new Vector3(f.X, p.FloorY(f.Floor), f.Z);
                    t.localRotation = Quaternion.Euler(0, f.Yaw, 0);
                    StructureVisuals.Colliders(t, def);
                    if (!def.IsDoor) continue;
                    float inset = StructureModels.DoorHingeInset;
                    t.localPosition += t.localRotation * new Vector3(inset - def.SizeX / 2, 0, 0);
                    t.localRotation = Quaternion.Euler(0, f.Yaw - 95, 0);
                    var leaf = t.gameObject.AddComponent<BoxCollider>();
                    leaf.size = new Vector3(def.SizeX - inset - .055f, def.SizeY - .07f, StructureModels.DoorLeafThickness + .02f);
                    leaf.center = new Vector3(leaf.size.x / 2, leaf.size.y / 2, 0);
                }
            }

            // Leave room for the rounded foot of the capsule on a 34 degree ramp.
            // Ground must be found separately below every step and be walkable.
            private static Vector3 Bottom(Vector3 p) => p + Vector3.up * (Radius + .105f);
            private static Vector3 Top(Vector3 p) => p + Vector3.up * (PlayerCharacter.StandHeight - Radius + .105f);
            private bool Clear(Vector3 a, Vector3 b)
            {
                var v = b - a;
                return !_physics.CapsuleCast(Bottom(a), Top(a), Radius, v.normalized, out _, v.magnitude, ~0, QueryTriggerInteraction.Ignore);
            }

            public void Search(BuildingPlan plan, float step)
            {
                int nx = Mathf.CeilToInt(plan.Width / step) + 2, nz = Mathf.CeilToInt(plan.Depth / step) + 2;
                int area = nx * nz, capacity = area * plan.Floors * 2;
                if (_seen.Length < capacity) _seen = new int[capacity];
                _pass++;
                _queue.Clear();
                int remaining = plan.Rooms.Count;
                Reached = new (int, float, float)[remaining];
                float half = plan.Depth * .5f;
                Doors = MissingDoors = 0;
                foreach (var f in plan.Fixtures)
                {
                    if (f.DefId != "door_entrance") continue;
                    Doors++;
                    int x = Mathf.RoundToInt((f.X + plan.Width / 2) / step);
                    var start = new Vector3(x * step - plan.Width / 2, plan.GroundFloorY, half + .7f);
                    var end = new Vector3(start.x, start.y, half - .7f);
                    if (_physics.OverlapCapsule(Bottom(start), Top(start), Radius, _overlap, ~0, QueryTriggerInteraction.Ignore) > 0 ||
                        !Clear(start, end)) { MissingDoors++; continue; }
                    _queue.Enqueue((x, 0, end, 1));
                }
                while (_queue.Count != 0 && remaining != 0)
                {
                    var a = _queue.Dequeue();
                    int f = Mathf.RoundToInt((a.pos.y - plan.GroundFloorY) / plan.FloorHeight);
                    if (f < 0 || f >= plan.Floors) continue;
                    if (Mathf.Abs(a.pos.y - plan.FloorY(f)) < .02f)
                        for (int i = 0; i < Reached.Length; i++)
                        {
                            var r = plan.Rooms[i];
                            if (r.Floor != f || Reached[i].steps > 0 ||
                                a.pos.x < r.X0 + Radius || a.pos.x > r.X1 - Radius ||
                                a.pos.z < r.Z0 + Radius || a.pos.z > r.Z1 - Radius) continue;
                            Reached[i] = (a.steps, a.pos.x, a.pos.z);
                            remaining--;
                        }
                    Next(a.x, a.z + 1);
                    Next(a.x + 1, a.z);
                    Next(a.x - 1, a.z);
                    Next(a.x, a.z - 1);

                    void Next(int x, int z)
                    {
                        if ((uint)x >= nx || (uint)z >= nz) return;
                        int index = z * nx + x;
                        float Fy(float y) => (y - plan.GroundFloorY) * 2 / plan.FloorHeight;
                        int lane = Mathf.RoundToInt(Fy(a.pos.y));
                        if (_seen[index + lane * area] == _pass && Mathf.Abs(a.pos.y - plan.FloorY(f)) < .02f) return;
                        var b = new Vector3(x * step - plan.Width / 2, a.pos.y + .41f, half - .7f - z * step);
                        if (!_physics.Raycast(b, Vector3.down, out var hit, .82f, ~0, QueryTriggerInteraction.Ignore) ||
                            hit.normal.y < .65f) return;
                        b.y = hit.point.y;
                        if (Mathf.Abs(b.y - a.pos.y) > Mathf.Max(.12f, step * .85f)) return;
                        lane = Mathf.RoundToInt(Fy(b.y));
                        if ((uint)lane >= plan.Floors * 2) return;
                        index += lane * area;
                        if (_seen[index] == _pass || !Clear(a.pos, b)) return;
                        _seen[index] = _pass;
                        _queue.Enqueue((x, z, b, a.steps + 1));
                    }
                }
                Complete = remaining == 0 && MissingDoors == 0;
            }
        }
    }
}
