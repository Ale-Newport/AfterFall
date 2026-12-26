using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Bolts of lightning: a jagged channel out of the cloud with branches that thin out and end in the air. It flashes, goes
    /// dim, flashes again without its branches and fades. A few bolts, used in turn.
    /// </summary>
    internal sealed class Lightning
    {
        private const int Bolts = 3, Pieces = 512;

        // The lowest pieces of the channel, each of which is broken up once more, and those whoever stands beside it looks at.
        private const int Near = 16, Beside = 6;

        /// <summary>Seconds until nothing is left of one.</summary>
        internal const float Lasts = 0.75f;

        private struct Corner
        {
            public Vector3 At;
            public Vector4 Along, Look;
        }

        private struct Bolt
        {
            public Mesh Mesh;
            public MeshRenderer Renderer;
            public float Age;
        }

        private static readonly int BoltId = Shader.PropertyToID("_Bolt");

        private readonly Bolt[] _bolts = new Bolt[Bolts];
        private readonly Corner[] _corners = new Corner[Pieces * 4];
        private readonly Vector3[] _line = new Vector3[65];
        private readonly Vector3[] _main = new Vector3[65];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly Material _material;
        private int _next, _pieces;

        /// <summary>Pieces of the last bolt.</summary>
        internal int Drawn => _pieces;

        internal Lightning(Transform parent)
        {
            _material = FireMaterials.Load("Lightning");
            for (int i = 0; i < Bolts; i++)
            {
                var go = new GameObject("Lightning " + i);
                go.transform.SetParent(parent, false);
                _bolts[i].Mesh = Puffs.QuadMesh("Lightning", Pieces, _corners, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
                    new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
                _bolts[i].Renderer = Puffs.Draw(go, _bolts[i].Mesh, _material);
                _bolts[i].Age = Lasts;
            }
        }

        internal void Dispose()
        {
            foreach (Bolt b in _bolts) Object.Destroy(b.Mesh);
            Object.Destroy(_material);
        }

        /// <summary>How bright a stroke is after so many seconds: two strokes with a dim moment between them, then an afterglow.</summary>
        internal static float Pulse(float age) => age < 0.07f ? 1f : age < 0.12f ? 0.25f : age < 0.2f ? 0.85f : Mathf.Exp(-(age - 0.2f) * 9f) * 0.6f;

        internal void Strike(Vector3 cloud, Vector3 ground)
        {
            ref Bolt b = ref _bolts[_next];
            _next = (_next + 1) % Bolts;
            _pieces = 0;
            Transform at = b.Renderer.transform;
            at.position = ground;
            Vector3 top = cloud - ground;
            Channel(_main, 64, top, Vector3.zero, 0.2f);
            Add(_main, 64 - Near, 0.17f, 0.125f, 0f, 1f, 1f);
            Piece(top, Vector3.zero, 110f, 2f, 0.9f);
            // Whoever stands beside it sees its finer kinks.
            for (int i = 64 - Near; i < 64; i++)
            {
                int pieces = i < 64 - Beside ? 8 : 16;
                Channel(_line, pieces, _main[i], _main[i + 1], 0.6f);
                Add(_line, pieces, 0.125f, 0.12f, 0f, 1f, 1f);
            }
            int branches = Random.Range(6, 10);
            for (int i = 0; i < branches; i++)
            {
                // Most of them leave it high up, down and away from it.
                int from = (int)Mathf.Lerp(4f, 50f, Mathf.Pow(Random.value, 1.3f));
                float left = 1f - from / 64f, length = top.magnitude * left * Random.Range(0.25f, 0.6f);
                Vector2 aside = Random.insideUnitCircle.normalized * Random.Range(0.5f, 1.1f);
                Vector3 to = _main[from] + new Vector3(aside.x, -1f, aside.y).normalized * length;
                float bright = Random.Range(0.35f, 0.75f);
                Channel(_line, 16, _main[from], to, 0.26f);
                Add(_line, 16, 0.09f, 0.03f, 1f, bright, 0f);
                Vector3 fork = _line[Random.Range(4, 10)], end = fork + Quaternion.Euler(Random.Range(-35f, 35f), 0f, Random.Range(-35f, 35f)) * (to - fork) * Random.Range(0.4f, 0.8f);
                Channel(_line, 8, fork, end, 0.28f);
                Add(_line, 8, 0.05f, 0.02f, 1f, bright * 0.7f, 0f);
            }
            // Low down only short ones, or whoever stands near it would see a bare line: two of them leave the lowest pieces.
            for (int i = 0; i < 6; i++)
            {
                int from = i < 4 ? Random.Range(36, 59) : 64 - Beside + 1 + (i - 4) * 2;
                Vector2 aside = Random.insideUnitCircle.normalized * Random.Range(0.7f, 1.5f);
                Channel(_line, 8, _main[from], _main[from] + new Vector3(aside.x, -1f, aside.y).normalized * (_main[from].y * Random.Range(0.3f, 0.6f)), 0.3f);
                Add(_line, 8, 0.05f, 0.015f, 1f, Random.Range(0.3f, 0.6f), 0f);
            }
            for (int i = _pieces * 4; i < _corners.Length; i++) _corners[i] = default;
            b.Mesh.SetVertexBufferData(_corners, 0, 0, _corners.Length, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            b.Mesh.bounds = new Bounds(top * 0.5f, new Vector3(300f, top.y + 260f, 300f) + new Vector3(Mathf.Abs(top.x), 0f, Mathf.Abs(top.z)));
            b.Age = 0f;
            Show(ref b);
        }

        // Halving it again and again, each half thrown aside less than the whole was: jagged from afar and from close by.
        private static void Channel(Vector3[] line, int pieces, Vector3 from, Vector3 to, float jag)
        {
            line[0] = from;
            line[pieces] = to;
            float aside = Vector3.Distance(from, to) * jag * 0.5f;
            for (int step = pieces; step > 1; step /= 2)
            {
                for (int i = step / 2; i < pieces; i += step)
                {
                    Vector3 off = Random.insideUnitSphere * aside;
                    off.y *= 0.35f;
                    line[i] = (line[i - step / 2] + line[i + step / 2]) * 0.5f + off;
                }
                aside *= 0.6f;
            }
        }

        private void Add(Vector3[] line, int pieces, float wide, float thin, float kind, float bright, float last)
        {
            for (int i = 0; i < pieces; i++)
            {
                float t = (i + 0.5f) / pieces;
                Piece((line[i] + line[i + 1]) * 0.5f, (line[i + 1] - line[i]) * 0.5f, Mathf.Lerp(wide, thin, t), kind, bright * Mathf.Lerp(1f, Mathf.Max(last, 0.1f), t * t));
            }
        }

        private void Piece(Vector3 middle, Vector3 half, float width, float kind, float bright)
        {
            if (_pieces >= Pieces) return;
            int v = _pieces++ * 4;
            for (int i = 0; i < 4; i++) _corners[v + i] = new Corner { At = middle, Along = new Vector4(half.x, half.y, half.z, width), Look = new Vector4((i & 1) * 2f - 1f, (i >> 1) * 2f - 1f, kind, bright) };
        }

        internal void Update(float dt)
        {
            for (int i = 0; i < Bolts; i++)
            {
                ref Bolt b = ref _bolts[i];
                if (b.Age >= Lasts) continue;
                b.Age += dt;
                Show(ref b);
            }
        }

        private void Show(ref Bolt b)
        {
            bool on = b.Age < Lasts;
            if (b.Renderer.enabled != on) b.Renderer.enabled = on;
            if (!on) return;
            float now = Pulse(b.Age);
            // The second stroke comes down the channel alone.
            _block.SetVector(BoltId, new Vector4(now, now * (b.Age < 0.07f ? 1f : 0.25f * Mathf.Exp(-(b.Age - 0.07f) * 14f)), 0f, 0f));
            b.Renderer.SetPropertyBlock(_block);
        }
    }
}
