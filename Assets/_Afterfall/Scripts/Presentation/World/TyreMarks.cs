using System;
using Afterfall.Domain.Audio;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Rubber on asphalt and ruts in loose ground behind the car the survivor drives, and the dust and spray its tyres throw
    /// up. One mesh with a fixed number of pieces, the oldest used again; they darken what lies under them, so they need no
    /// light of their own, and the shader lets them fade.
    /// </summary>
    public sealed class TyreMarks : MonoBehaviour
    {
        /// <summary>Pieces kept, metres a piece is long, and seconds until one has gone.</summary>
        public const int Pieces = 640;

        private const float Step = 0.35f, Life = 90f, Above = 0.025f;

        private struct Corner
        {
            public Vector3 At;

            /// <summary>Side of the mark (-1..1), how dark, when it was made.</summary>
            public Vector3 Look;
        }

        private struct Wheel
        {
            public bool Down;
            public Vector3 At, Left, Right;
            public float Dark;

            /// <summary>When it throws up the next puff.</summary>
            public float Puff;
        }

        private static readonly int Now = Shader.PropertyToID("_Now");

        private readonly Corner[] _corners = new Corner[Pieces * 4];
        private readonly Wheel[] _wheels = new Wheel[4];
        private GameController _gc;
        private Mesh _mesh;
        private Material _material;
        private MeshRenderer _renderer;
        private int _next, _from = int.MaxValue, _to = -1;
        private float _last = -Life;
        private TyreDust _dust;

        /// <summary>Pieces laid since the game began, and puffs of dust (for the scripted tour).</summary>
        public int Laid { get; private set; }

        public int Puffs => _dust.Thrown;

        internal TyreDust Cloud => _dust;

        public static TyreMarks Create(GameController gc)
        {
            var go = new GameObject("Tyre marks");
            go.transform.SetParent(gc.WorldRoot, false);
            var t = go.AddComponent<TyreMarks>();
            t._gc = gc;
            t.Build();
            return t;
        }

        private void Build()
        {
            var indices = new ushort[Pieces * 6];
            for (int i = 0; i < Pieces; i++)
            {
                int v = i * 4, n = i * 6;
                indices[n] = (ushort)v;
                indices[n + 1] = (ushort)(v + 2);
                indices[n + 2] = (ushort)(v + 1);
                indices[n + 3] = (ushort)(v + 1);
                indices[n + 4] = (ushort)(v + 2);
                indices[n + 5] = (ushort)(v + 3);
            }
            for (int i = 0; i < _corners.Length; i++) _corners[i].Look.z = -2f * Life;
            _mesh = new Mesh { name = "Tyre marks" };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(_corners.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.TexCoord0));
            _mesh.SetVertexBufferData(_corners, 0, 0, _corners.Length);
            _mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            _mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            _mesh.subMeshCount = 1;
            _mesh.SetSubMesh(0, new SubMeshDescriptor(0, indices.Length), MeshUpdateFlags.DontRecalculateBounds);
            _material = new Material(Resources.Load<Shader>("TyreMarks")) { name = "Tyre marks" };
            _material.SetFloat("_Life", Life);
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = gameObject.AddComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _renderer.shadowCastingMode = ShadowCastingMode.Off;
            _renderer.receiveShadows = false;
            _renderer.lightProbeUsage = LightProbeUsage.Off;
            _renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            _renderer.enabled = false;
            _dust = TyreDust.Create(transform);
        }

        private void OnDestroy()
        {
            Destroy(_mesh);
            Destroy(_material);
        }

        /// <summary>A wheel has left the ground: its mark ends there.</summary>
        internal void Lift(int wheel) => _wheels[wheel].Down = false;

        /// <summary>A wheel on the ground this frame. Whether it leaves anything follows from the ground, the slip and the speed.</summary>
        internal void Roll(int wheel, Vector3 at, Vector3 up, Vector3 right, float slip, Vector3 velocity, Ground under, float wet, float width)
        {
            float speed = velocity.magnitude, dark = TyreRules.Mark(under, slip, speed, wet);
            ref Wheel w = ref _wheels[wheel];
            Dust(ref w, wheel, at, slip, velocity, speed, under, wet);
            if (dark <= 0.02f)
            {
                w.Down = false;
                return;
            }
            Vector3 here = transform.InverseTransformPoint(at + up * Above), side = Vector3.ProjectOnPlane(right, up).normalized * (width * 0.5f);
            if (!w.Down)
            {
                w = new Wheel { Down = true, At = here, Left = here - side, Right = here + side, Dark = 0f, Puff = w.Puff };
                return;
            }
            Vector3 way = here - w.At;
            float gone = way.magnitude;
            if (gone < Step) return;
            if (gone > Step * 8f)
            {
                // Put somewhere else, not driven there.
                w.Down = false;
                return;
            }
            // Broadside the tyre rubs with its length, not its width.
            Vector3 across = Vector3.Cross(up, way / gone) * Mathf.Lerp(width * 0.5f, width, Mathf.Abs(Vector3.Dot(way / gone, right)));
            Vector3 left = here - across, rightEnd = here + across;
            Piece(w.Left, w.Right, w.Dark, left, rightEnd, dark);
            w.At = here;
            w.Left = left;
            w.Right = rightEnd;
            w.Dark = dark;
        }

        private void Piece(Vector3 a, Vector3 b, float darkA, Vector3 c, Vector3 d, float darkB)
        {
            int v = _next * 4;
            float now = Time.time;
            _corners[v] = new Corner { At = a, Look = new Vector3(-1f, darkA, now) };
            _corners[v + 1] = new Corner { At = b, Look = new Vector3(1f, darkA, now) };
            _corners[v + 2] = new Corner { At = c, Look = new Vector3(-1f, darkB, now) };
            _corners[v + 3] = new Corner { At = d, Look = new Vector3(1f, darkB, now) };
            _from = Math.Min(_from, v);
            _to = Math.Max(_to, v + 3);
            _next = (_next + 1) % Pieces;
            _last = now;
            Laid++;
            // Wide enough for every piece that can still be seen: a car lays them one behind the other.
            _mesh.bounds = new Bounds(c, Vector3.one * (Pieces * Step * 2f));
        }

        private void Dust(ref Wheel w, int wheel, Vector3 at, float slip, Vector3 velocity, float speed, Ground under, float wet)
        {
            if (Time.time < w.Puff) return;
            float size = TyreRules.Dust(under, slip, speed, wet);
            // What the front wheels raise while they only roll stays under the car.
            if (size <= 0f || (wheel < 2 && EngineSoundRules.Skid(slip, speed) < 0.45f)) return;
            w.Puff = Time.time + Mathf.Clamp(TyreRules.DustEvery / speed, 0.05f, 0.2f) * UnityEngine.Random.Range(0.8f, 1.2f);
            (float r, float g, float b) = TyreRules.DustColour(under);
            Vector3 aside = new Vector3(UnityEngine.Random.Range(-0.6f, 0.6f), UnityEngine.Random.Range(0.3f, 0.9f), UnityEngine.Random.Range(-0.6f, 0.6f));
            // The car drags the air behind it along.
            _dust.Throw(at, velocity * 0.22f + aside, size * UnityEngine.Random.Range(0.85f, 1.25f), new Color(r, g, b, TyreRules.DustThickness(under)));
        }

        private void LateUpdate()
        {
            if (_to >= 0)
            {
                _mesh.SetVertexBufferData(_corners, _from, _from, _to - _from + 1, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
                _from = int.MaxValue;
                _to = -1;
            }
            bool any = Time.time - _last < Life;
            if (_renderer.enabled != any) _renderer.enabled = any;
            if (any) _material.SetFloat(Now, Time.time);
        }
    }
}
