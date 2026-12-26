using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Sparks of blasts, crackers, struck metal and lightning: one mesh with a fixed number of them, the oldest used again. They
    /// are thrown once; Sparks.shader lets them fly, bounce and go out.
    /// </summary>
    internal sealed class Sparks : MonoBehaviour
    {
        private const int Most = 320;

        private struct Corner
        {
            public Vector3 At;
            public Vector4 Look, Way, More;
        }

        private static readonly int NowId = Shader.PropertyToID("_Now");

        private readonly Corner[] _corners = new Corner[Most * 4];
        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private int _next;
        private float _last = -1000f;

        /// <summary>Sparks thrown since the game began.</summary>
        internal int Thrown { get; private set; }

        /// <summary>Whether any of them can still be seen.</summary>
        internal bool Visible => _renderer.enabled;

        internal static Sparks Create(Transform parent)
        {
            var go = new GameObject("Sparks");
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<Sparks>();
            for (int i = 0; i < s._corners.Length; i++) s._corners[i].Look = new Vector4(0f, 0f, -1000f, 1f);
            s._mesh = Puffs.QuadMesh("Sparks", Most, s._corners, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4));
            s._material = FireMaterials.Load("Sparks");
            s._renderer = Puffs.Draw(go, s._mesh, s._material);
            return s;
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }

        /// <summary>
        /// <paramref name="count"/> sparks from a point, thrown every way but down at up to <paramref name="speed"/> metres a second
        /// and most of them along <paramref name="way"/>. <paramref name="arc"/>: blue-white, from a current, instead of glowing iron.
        /// </summary>
        internal void Throw(Vector3 at, Vector3 way, int count, float speed, float seconds, float width, bool arc = false)
        {
            if (count > Most / 2) count = Most / 2;
            float floor = Physics.Raycast(at + Vector3.up * 0.1f, Vector3.down, out RaycastHit under, 12f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, at.y - under.point.y - 0.02f) : 12f;
            Vector3 here = transform.InverseTransformPoint(at);
            for (int n = 0; n < count; n++)
            {
                Vector3 to = Random.onUnitSphere * 0.75f + way;
                if (to.y < 0f) to.y *= -0.4f;
                float fast = speed * Mathf.Lerp(0.3f, 1f, Random.value * Random.value);
                to = to.normalized * fast;
                var flat = new Vector3(to.x, 0f, to.z);
                float along = flat.magnitude, wall = 1000f;
                if (along * seconds > 0.4f && Physics.Raycast(at, flat / along, out RaycastHit stop, along * seconds, Layers.SolidMask, QueryTriggerInteraction.Ignore)) wall = Mathf.Max(0f, stop.distance - 0.03f);
                float lasts = seconds * Random.Range(0.45f, 1f), hot = Random.Range(0.6f, 1.1f);
                int v = _next * 4;
                for (int i = 0; i < 4; i++)
                    _corners[v + i] = new Corner
                    {
                        At = here, Look = new Vector4((i & 1) * 2f - 1f, (i >> 1) * 2f - 1f, Time.time, lasts), Way = new Vector4(to.x, to.y, to.z, floor), More = new Vector4(width * Random.Range(0.6f, 1.1f), hot, wall, arc ? 1f : 0f)
                    };
                _mesh.SetVertexBufferData(_corners, v, v, 4, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                _next = (_next + 1) % Most;
                Thrown++;
            }
            _mesh.bounds = new Bounds(here, Vector3.one * 200f);
            _last = Mathf.Max(_last, Time.time + seconds);
        }

        private void LateUpdate()
        {
            bool any = Time.time < _last;
            if (_renderer.enabled != any) _renderer.enabled = any;
            if (any) _material.SetFloat(NowId, Time.time);
        }
    }
}
