using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Drops bursting on the ground, roofs and cars around the camera: a fixed pool of small upright quads in one
    /// mesh, each living a quarter of a second where a ray from the sky meets the first surface.
    /// </summary>
    internal sealed class RainSplashes : IDisposable
    {
        private const int Pool = 150, Vertices = Pool * 4;
        private const float Reach = 13f, Life = 0.26f, Sky = 40f;

        private struct Vertex
        {
            public Vector3 Position;
            public Vector2 Uv;
        }

        private struct Splash
        {
            public Vector3 World; // world metres: the floating origin may move under it
            public float Age, Size;
        }

        private readonly Splash[] _splashes = new Splash[Pool];
        private readonly Mesh _mesh;
        private readonly Texture2D _texture;
        private readonly Material _material;
        private readonly int _mask;
        private NativeArray<Vertex> _vertices;
        private int _next, _alive;
        private float _due;
        private uint _state = 0x9e3779b9;

        public RainSplashes()
        {
            _mask = Layers.SolidMask | Layers.Mask(Layers.Vehicle);
            _texture = Burst();
            _material = MaterialLibrary.UnlitTransparentTextured(_texture);
            _vertices = new NativeArray<Vertex>(Vertices, Allocator.Persistent);
            _mesh = new Mesh { name = "Rain splashes" };
            _mesh.MarkDynamic();
            _mesh.SetVertexBufferParams(Vertices,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            var triangles = new ushort[Pool * 6];
            for (int i = 0; i < Pool; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = triangles[t + 3] = (ushort)v;
                triangles[t + 1] = (ushort)(v + 1);
                triangles[t + 2] = triangles[t + 4] = (ushort)(v + 2);
                triangles[t + 5] = (ushort)(v + 3);
            }
            _mesh.SetTriangles(triangles, 0, false);
            for (int i = 0; i < Pool; i++) _splashes[i].Age = Life;
        }

        private float Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0xffffff) * (1f / 16777216f);
        }

        /// <summary>Ages the splashes, adds new ones and draws them facing the camera. Nothing falls while <paramref name="falling"/> is false.</summary>
        public void Update(Vector3 eye, float rain, float daylight, bool falling, float dt, int layer)
        {
            if (rain > 0.05f && falling)
            {
                _due = Mathf.Min(_due + dt * rain * Pool / Life * 0.9f, 24f);
                for (; _due >= 1f; _due -= 1f) Fall(eye);
            }
            else if (_alive == 0) return;

            _alive = 0;
            Vector3 origin = Conversions.Origin, low = eye, high = eye;
            // Drops catch the sky's light, so at night they are only just there.
            float light = Mathf.Lerp(0.05f, 0.62f, daylight * daylight);
            MaterialLibrary.SetColor(_material, new Color(light, light, light * 1.07f, 0.65f));
            for (int i = 0; i < Pool; i++)
            {
                ref Splash s = ref _splashes[i];
                int v = i * 4;
                s.Age += dt;
                if (s.Age >= Life)
                {
                    var gone = new Vertex { Position = eye };
                    for (int k = 0; k < 4; k++) _vertices[v + k] = gone;
                    continue;
                }
                _alive++;
                float t = s.Age / Life, width = s.Size * (0.55f + t * 0.75f), height = s.Size * Mathf.Sin(Mathf.Min(1f, t * 1.25f) * Mathf.PI) * 0.6f + 0.004f;
                Vector3 p = s.World - origin, side = new Vector3(p.z - eye.z, 0f, eye.x - p.x);
                side *= width * 0.5f / Mathf.Max(0.01f, Mathf.Sqrt(side.x * side.x + side.z * side.z));
                Vector3 up = Vector3.up * height;
                // The four frames of a burst lie side by side, and every other drop bursts the other way round.
                float u0 = Mathf.Min(3f, Mathf.Floor(t * 4f)) * 0.25f, u1 = u0 + 0.25f;
                if ((i & 1) == 0) (u0, u1) = (u1, u0);
                _vertices[v] = new Vertex { Position = p - side, Uv = new Vector2(u0, 0f) };
                _vertices[v + 1] = new Vertex { Position = p - side + up, Uv = new Vector2(u0, 1f) };
                _vertices[v + 2] = new Vertex { Position = p + side + up, Uv = new Vector2(u1, 1f) };
                _vertices[v + 3] = new Vertex { Position = p + side, Uv = new Vector2(u1, 0f) };
                low = Vector3.Min(low, p);
                high = Vector3.Max(high, p);
            }
            if (_alive == 0) return;
            _mesh.SetVertexBufferData(_vertices, 0, 0, Vertices, 0, MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            _mesh.bounds = new Bounds((low + high) * 0.5f, high - low + Vector3.one * 0.3f);
            Graphics.RenderMesh(new RenderParams(_material) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, layer = layer }, _mesh, 0, Matrix4x4.identity);
        }

        // More of them near the eye than far away; none where a roof or a car stops the drop out of sight.
        private void Fall(Vector3 eye)
        {
            float far = 0.8f + Next() * Next() * Reach, turn = Next() * Mathf.PI * 2f, size = 0.035f + Next() * 0.045f;
            var from = new Vector3(eye.x + Mathf.Cos(turn) * far, eye.y + Sky, eye.z + Mathf.Sin(turn) * far);
            if (!Physics.Raycast(from, Vector3.down, out RaycastHit hit, Sky + 12f, _mask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.5f) return;
            _splashes[_next] = new Splash { World = hit.point.ToWorld() + Vector3.up * 0.004f, Size = size };
            _next = (_next + 1) % Pool;
        }

        /// <summary>Four frames of a burst of water: a low broken spray that spreads and thins, with a few beads thrown clear.</summary>
        private static Texture2D Burst()
        {
            const int cell = 32;
            var pixels = new Color32[cell * 4 * cell];
            float[] leans = { -1f, -0.66f, -0.3f, 0.12f, 0.45f, 0.74f, 0.97f }, reaches = { 0.3f, 0.62f, 0.44f, 0.8f, 0.52f, 0.7f, 0.26f };
            for (int frame = 0; frame < 4; frame++)
            {
                float open = 0.34f + frame * 0.17f, fade = 1f - frame * 0.24f;
                for (int y = 0; y < cell; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        float u = (x + 0.5f) / cell * 2f - 1f, v = (y + 0.5f) / cell;
                        float torn = Mathf.PerlinNoise(x * 0.31f + frame * 7.3f, y * 0.37f + 3.1f);
                        float a = Mathf.Exp(-(u * u / (open * open) * 1.5f + v * v * 11f)) * Mathf.Clamp01(torn * 2.4f - 0.45f) * 0.85f;
                        for (int j = 0; j < leans.Length; j++)
                        {
                            float du = u - leans[j] * (0.12f + open), dv = v - reaches[j] * (0.55f + frame * 0.2f);
                            a = Mathf.Max(a, (1f - Mathf.Sqrt(du * du * 0.6f + dv * dv * 1.8f) / 0.1f) * 0.9f);
                        }
                        a = Mathf.Clamp01(a) * fade;
                        if (x == 0 || x == cell - 1 || y == cell - 1) a = 0f;
                        pixels[y * cell * 4 + frame * cell + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
            }
            var t = new Texture2D(cell * 4, cell, TextureFormat.RGBA32, true) { name = "Rain splash", wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        public void Dispose()
        {
            _vertices.Dispose();
            UnityEngine.Object.Destroy(_mesh);
            UnityEngine.Object.Destroy(_material);
            UnityEngine.Object.Destroy(_texture);
        }
    }
}
