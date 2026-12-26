using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What tyres throw up: dust from loose ground, pale smoke from a skid. One mesh with a fixed number of puffs, the oldest
    /// used again. A puff is written once; how it drifts, grows and thins out is the shader's work, so it costs nothing after.
    /// </summary>
    internal sealed class TyreDust : MonoBehaviour
    {
        // Two wheels at 100 km/h for as long as a puff lives, and some more for a skid with all four.
        private const int Puffs = 448;
        private const float Life = 2.8f;

        /// <summary>Pixels of the billows, and how many of them, coarse and fine, there are across.</summary>
        private const int Grain = 128, Coarse = 8, Fine = 20;

        private struct Corner
        {
            public Vector3 At;
            public Vector4 Colour;

            /// <summary>Which corner (xy), when it was thrown up, its radius.</summary>
            public Vector4 Look;

            public Vector3 Drift;
        }

        private static readonly int Now = Shader.PropertyToID("_Now");

        private readonly Corner[] _corners = new Corner[Puffs * 4];
        private Mesh _mesh;
        private Material _material;
        private Texture2D _billows;
        private MeshRenderer _renderer;
        private int _next;
        private float _last = -Life;
        private int _from = int.MaxValue, _to = -1;

        /// <summary>Puffs thrown up since the game began.</summary>
        internal int Thrown { get; private set; }

        /// <summary>Keeps them from being drawn, for the scripted tour, which measures what they cost.</summary>
        internal bool Hidden { get; set; }

        internal static TyreDust Create(Transform parent)
        {
            var go = new GameObject("Tyre dust");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TyreDust>();
            t.Build();
            return t;
        }

        private void Build()
        {
            var indices = new ushort[Puffs * 6];
            for (int i = 0; i < Puffs; i++)
            {
                int v = i * 4, n = i * 6;
                indices[n] = (ushort)v;
                indices[n + 1] = (ushort)(v + 2);
                indices[n + 2] = (ushort)(v + 1);
                indices[n + 3] = (ushort)(v + 1);
                indices[n + 4] = (ushort)(v + 2);
                indices[n + 5] = (ushort)(v + 3);
            }
            for (int i = 0; i < _corners.Length; i++) _corners[i].Look = new Vector4(0f, 0f, -2f * Life, 0f);
            _mesh = new Mesh { name = "Tyre dust" };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(_corners.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1));
            _mesh.SetVertexBufferData(_corners, 0, 0, _corners.Length);
            _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            _mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            _mesh.subMeshCount = 1;
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length), MeshUpdateFlags.DontRecalculateBounds);
            _material = new Material(Resources.Load<Shader>("TyreDust")) { name = "Tyre dust" };
            _material.SetFloat("_Life", Life);
            _material.SetFloat("_Born", Afterfall.Domain.Audio.TyreRules.DustBorn);
            _billows = Billows();
            _material.SetTexture("_Billows", _billows);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.enabled = false;
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
            Destroy(_billows);
        }

        /// <summary>Soft noise in two sizes that repeats: made once, so that a pixel of a puff costs one look into it.</summary>
        internal static Texture2D Billows()
        {
            var pixels = new byte[Grain * Grain];
            for (int y = 0; y < Grain; y++)
                for (int x = 0; x < Grain; x++)
                    pixels[y * Grain + x] = (byte)(255f * (0.65f * Noise(x, y, Coarse) + 0.35f * Noise(x, y, Fine)));
            var t = new Texture2D(Grain, Grain, TextureFormat.R8, false, true) { name = "Billows", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            t.SetPixelData(pixels, 0);
            t.Apply(false, true);
            return t;
        }

        private static float Noise(int x, int y, int cells)
        {
            float u = x * cells / (float)Grain, v = y * cells / (float)Grain;
            int i = (int)u, j = (int)v;
            float s = Mathf.SmoothStep(0f, 1f, u - i), t = Mathf.SmoothStep(0f, 1f, v - j);
            return Mathf.Lerp(Mathf.Lerp(At(i, j, cells), At(i + 1, j, cells), s), Mathf.Lerp(At(i, j + 1, cells), At(i + 1, j + 1, cells), s), t);
        }

        private static float At(int i, int j, int cells)
        {
            uint h = (uint)(i % cells) * 374761393u + (uint)(j % cells) * 668265263u + (uint)cells * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffffu) / 65535f;
        }

        /// <summary>
        /// One puff from a point on the ground (in the frame of the marks), in an sRGB colour; <paramref name="drift"/> is its
        /// speed at first (m/s), <paramref name="when"/> the moment it was thrown up.
        /// </summary>
        internal void Throw(Vector3 here, Vector3 drift, float radius, Color colour, float when)
        {
            Color lit = colour.linear;
            int v = _next * 4;
            for (int i = 0; i < 4; i++)
                _corners[v + i] = new Corner { At = here, Colour = new Vector4(lit.r, lit.g, lit.b, colour.a), Look = new Vector4((i & 1) * 2f - 1f, (i >> 1) * 2f - 1f, when, radius), Drift = drift };
            _from = Mathf.Min(_from, v);
            _to = Mathf.Max(_to, v + 3);
            // Wide enough for all that a fast car leaves behind while the first of them is still in the air.
            _mesh.bounds = new Bounds(here, Vector3.one * 200f);
            _next = (_next + 1) % Puffs;
            _last = Time.time;
            Thrown++;
        }

        private void LateUpdate()
        {
            if (_to >= 0)
            {
                _mesh.SetVertexBufferData(_corners, _from, _from, _to - _from + 1, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                _from = int.MaxValue;
                _to = -1;
            }
            bool any = Time.time - _last < Life && !Hidden;
            if (_renderer.enabled != any) _renderer.enabled = any;
            if (any) _material.SetFloat(Now, Time.time);
        }
    }
}
