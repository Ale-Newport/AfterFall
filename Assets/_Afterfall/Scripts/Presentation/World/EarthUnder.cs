using System;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// How a piece without a foundation stands on the ground (<see cref="GroundFit"/>), for the piece being aimed as for the finished
    /// one: lifted, sloping with the ground or plumb on a pad of earth.
    /// </summary>
    internal static class GroundPoses
    {
        /// <summary>The slope alone, in the world: what stands plumb is turned by it to how it lies.</summary>
        public static Quaternion Lean(this in GroundPose pose, float yaw) =>
            pose.IsPlumb ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up, Quaternion.Euler(0f, yaw, 0f) * new Vector3(-pose.RiseX, 1f, -pose.RiseZ).normalized);

        /// <summary>Puts a model where its piece stands: its position on the ground and the way it faces, lifted and sloping as the ground asks.</summary>
        public static void Stand(Transform model, Vector3 at, float yaw, in GroundPose pose) =>
            model.SetPositionAndRotation(at + Vector3.up * pose.Lift, pose.Lean(yaw) * Quaternion.Euler(0f, yaw, 0f));
    }

    /// <summary>The earth under a piece that stands plumb on a slope (<see cref="EarthPad"/>). It has no collider: the ground stays what it was.</summary>
    internal sealed class EarthUnder : MonoBehaviour
    {
        private static readonly EarthPad Shaped = new EarthPad();
        private static readonly Color Dry = new Color(0.4f, 0.32f, 0.23f), Dark = new Color(0.27f, 0.2f, 0.14f);

        private Mesh _mesh;
        private MeshFilter _filter;

        /// <summary>Real earth, or in the colour of a plan.</summary>
        private static Material Soil => MaterialLibrary.Surface(Surface.Soil, Color.white, null, null, true, 0.22f);

        /// <summary>The pad of a model, which moves with it; it shows nothing until <see cref="Shape"/>.</summary>
        public static EarthUnder Create(Transform model, Material plan, int layer)
        {
            var go = new GameObject("Earth") { layer = layer };
            go.transform.SetParent(model, false);
            var pad = go.AddComponent<EarthUnder>();
            pad._filter = go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>().sharedMaterial = plan != null ? plan : Soil;
            return pad;
        }

        /// <summary>Heaps up what a piece of a size needs that stands at <paramref name="at"/> with <paramref name="pose"/>; nothing where the ground is level enough.</summary>
        public void Shape(GroundStance stance, in GroundPose pose, float width, float depth, Vector3 at, float yaw, Func<float, float, float> height)
        {
            bool needed = EarthPad.Needed(stance, pose);
            gameObject.SetActive(needed);
            if (!needed) return;
            // The slope is in the shape: it is drawn along the axes of the piece as if that stood plumb.
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            transform.SetPositionAndRotation(at, turn);
            Vec3 world = at.ToSim();
            Shaped.Shape(pose, width, depth, unchecked((int)(world.X * 73f) * 7919 + (int)(world.Z * 73f)) & 0xFFFFF, (x, z) =>
            {
                Vector3 off = turn * new Vector3(x, 0f, z);
                return height(world.X + off.x, world.Z + off.z) - world.Y;
            });
            Mesh was = _mesh;
            _filter.sharedMesh = _mesh = Build();
            if (was != null) Destroy(was);
        }

        private static Vector3 At(int point) => new Vector3(Shaped.Points[point].X, Shaped.Points[point].Y, Shaped.Points[point].Z);

        private static Mesh Build()
        {
            var normals = new Vector3[Shaped.Points.Count];
            for (int i = 0; i < Shaped.Triangles.Count; i += 3)
            {
                int a = Shaped.Triangles[i], b = Shaped.Triangles[i + 1], c = Shaped.Triangles[i + 2];
                Vector3 n = Vector3.Cross(At(b) - At(a), At(c) - At(a));
                normals[a] += n;
                normals[b] += n;
                normals[c] += n;
            }
            var mesh = new MeshBuilder();
            for (int i = 0; i < normals.Length; i++) mesh.Vertex(At(i), normals[i], Color.Lerp(Dark, Dry, Mathf.InverseLerp(0.6f, 1f, Shaped.Shade[i])).linear);
            for (int i = 0; i < Shaped.Triangles.Count; i += 3) mesh.Triangle(Shaped.Triangles[i], Shaped.Triangles[i + 1], Shaped.Triangles[i + 2]);
            return mesh.Build("Leveled earth");
        }

        private void OnDestroy()
        {
            if (_mesh != null) Destroy(_mesh);
        }
    }
}
