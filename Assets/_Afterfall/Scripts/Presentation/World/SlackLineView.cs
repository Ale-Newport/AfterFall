using System.Runtime.InteropServices;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>A hose or a line drawn between two ends that move (<see cref="SlackLine"/>).</summary>
    public sealed class SlackLineView : MonoBehaviour
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Corner
        {
            public Vector3 Position, Normal;
            public Color Colour;
            public Vector2 Uv;
        }

        private SlackLine _line;
        private Corner[] _corners;
        private Mesh _mesh;
        private MeshRenderer _renderer;

        /// <param name="shade">Darkens the surface (a linear value).</param>
        /// <param name="thread">Finer than a pixel from a few steps off, and drawn a pixel wide then (<see cref="MaterialLibrary.WithThreads"/>).</param>
        public static SlackLineView Create(Transform parent, string name, Material material, SlackLine line, float shade, bool thread)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var view = go.AddComponent<SlackLineView>();
            view._line = line;
            view._corners = new Corner[line.Corners.Length];
            for (int i = 0; i < view._corners.Length; i++)
            {
                view._corners[i].Colour = new Color(shade, shade, shade, 1f);
                view._corners[i].Uv = new Vector2(thread ? line.Radius : 0f, 0f);
            }
            view._mesh = new Mesh { name = name };
            view._mesh.MarkDynamic();
            view._mesh.SetVertexBufferParams(view._corners.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
                new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            view._mesh.SetIndexBufferParams(line.Triangles.Length, IndexFormat.UInt16);
            view._mesh.SetIndexBufferData(line.Triangles, 0, 0, line.Triangles.Length);
            view._mesh.subMeshCount = 1;
            view._mesh.SetSubMesh(0, new SubMeshDescriptor(0, line.Triangles.Length), MeshUpdateFlags.DontRecalculateBounds);
            go.AddComponent<MeshFilter>().sharedMesh = view._mesh;
            view._renderer = go.AddComponent<MeshRenderer>();
            view._renderer.sharedMaterial = thread ? MaterialLibrary.WithThreads(material) : material;
            view._renderer.shadowCastingMode = thread ? ShadowCastingMode.Off : ShadowCastingMode.On;
            return view;
        }

        /// <summary>Draws it as it was laid, from <paramref name="end"/> on.</summary>
        public void Show(Vector3 end)
        {
            transform.SetPositionAndRotation(end, Quaternion.identity);
            for (int i = 0; i < _corners.Length; i++)
            {
                _corners[i].Position = _line.Corners[i].Local();
                _corners[i].Normal = _line.Outwards[i].Local();
            }
            _mesh.SetVertexBufferData(_corners, 0, 0, _corners.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            Vector3 low = _line.Low.Local(), high = _line.High.Local();
            _mesh.bounds = new Bounds((low + high) * 0.5f, high - low);
        }

        private void OnDestroy() => Destroy(_mesh);
    }
}
