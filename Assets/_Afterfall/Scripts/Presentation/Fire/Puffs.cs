using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Small smoke, dust and powder: chimneys, exhausts and broken engines, dying fires, an extinguisher's jet, the ring of dust of a blast. One mesh with a
    /// fixed number of puffs, the oldest used again. A puff is written once; how it drifts, grows and thins out is the work of
    /// Puffs.shader, so it costs nothing after.
    /// </summary>
    internal sealed class Puffs : MonoBehaviour
    {
        private const int Most = 512;

        /// <summary>A puff as it is let go, in Unity metres; colours are sRGB.</summary>
        internal struct Puff
        {
            public Vector3 At;

            /// <summary>Metres a second at first, and how soon that is spent (1 / seconds).</summary>
            public Vector3 Push;

            public float Drag;

            /// <summary>Metres a second it goes on rising (or, below nought, sinking).</summary>
            public float Rise;

            /// <summary>How much of the wind it takes with it: none in a room, all of it over a roof.</summary>
            public float Wind;

            public float Radius, Grown, Seconds;

            /// <summary>Its alpha is how much it hides at most.</summary>
            public Color Colour;

            /// <summary>The light of the fire under it (linear), and for how many seconds it stays in that light.</summary>
            public Color Glow;

            public float GlowSeconds;

            /// <summary>Seconds since it ought to have been let go: those of a jet leave one after the other within a frame too. Below nought it is still to come.</summary>
            public float Late;
        }

        private struct Corner
        {
            public Vector3 At;
            public Vector4 Colour, Look, Push, Size, Glow;
        }

        private static readonly int NowId = Shader.PropertyToID("_Now");

        private readonly Corner[] _corners = new Corner[Most * 4];
        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private int _next;
        private float _last = -1000f;

        /// <summary>Puffs let go since the game began.</summary>
        internal int Released { get; private set; }

        /// <summary>Whether any of them can still be seen.</summary>
        internal bool Visible => _renderer.enabled;

        internal static Puffs Create(Transform parent)
        {
            var go = new GameObject("Puffs");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Puffs>();
            p.Build();
            return p;
        }

        private void Build()
        {
            for (int i = 0; i < _corners.Length; i++) _corners[i].Look = new Vector4(0f, 0f, -1000f, 1f);
            _mesh = QuadMesh("Puffs", Most, _corners, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float32, 4));
            _material = FireMaterials.Load("Puffs");
            _renderer = Draw(gameObject, _mesh, _material);
        }

        /// <summary>A mesh of <paramref name="quads"/> loose quads whose corners are rewritten a few at a time.</summary>
        internal static Mesh QuadMesh<T>(string name, int quads, T[] corners, params VertexAttributeDescriptor[] layout) where T : struct
        {
            var indices = new ushort[quads * 6];
            for (int i = 0; i < quads; i++)
            {
                int v = i * 4, n = i * 6;
                indices[n] = (ushort)v;
                indices[n + 1] = (ushort)(v + 2);
                indices[n + 2] = (ushort)(v + 1);
                indices[n + 3] = (ushort)(v + 1);
                indices[n + 4] = (ushort)(v + 2);
                indices[n + 5] = (ushort)(v + 3);
            }
            var mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            mesh.SetVertexBufferParams(corners.Length, layout);
            mesh.SetVertexBufferData(corners, 0, 0, corners.Length);
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length), MeshUpdateFlags.DontRecalculateBounds);
            return mesh;
        }

        /// <summary>A renderer that throws no shadow and takes nothing from probes, switched off until there is something to show.</summary>
        internal static MeshRenderer Draw(GameObject go, Mesh mesh, Material material)
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            return r;
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }

        internal void Release(in Puff p)
        {
            Vector3 here = transform.InverseTransformPoint(p.At);
            Color lit = p.Colour.linear;
            int v = _next * 4;
            for (int i = 0; i < 4; i++)
                _corners[v + i] = new Corner
                {
                    At = here, Colour = new Vector4(lit.r, lit.g, lit.b, p.Colour.a), Look = new Vector4((i & 1) * 2f - 1f, (i >> 1) * 2f - 1f, Time.time - p.Late, p.Seconds),
                    Push = new Vector4(p.Push.x, p.Push.y, p.Push.z, Mathf.Max(0.05f, p.Drag)), Size = new Vector4(p.Radius, p.Grown, p.Rise, p.Wind), Glow = new Vector4(p.Glow.r, p.Glow.g, p.Glow.b, p.GlowSeconds)
                };
            _mesh.SetVertexBufferData(_corners, v, v, 4, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            // Fires burn in several places at once, all of them near enough to be seen.
            _mesh.bounds = new Bounds(here, Vector3.one * 400f);
            _next = (_next + 1) % Most;
            _last = Mathf.Max(_last, Time.time - p.Late + p.Seconds);
            Released++;
        }

        private void LateUpdate()
        {
            bool any = Time.time < _last;
            if (_renderer.enabled != any) _renderer.enabled = any;
            if (any) _material.SetFloat(NowId, Time.time);
        }
    }
}
