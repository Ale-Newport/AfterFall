using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Graves, ashes and the flames of a pyre.</summary>
    public static partial class MeshFactory
    {
        private static Mesh _graveMound, _graveMarker, _ashes, _flames;

        /// <summary>Earth heaped over a body, the head towards +Z.</summary>
        public static Mesh GraveMound()
        {
            if (_graveMound != null) return _graveMound;
            var b = new MeshBuilder { Color = new Color(0.39f, 0.31f, 0.23f).linear };
            // Its rim goes well into the ground, which is nowhere quite level.
            b.Sphere(new Vector3(0f, -0.11f, 0f), new Vector3(0.56f, 0.41f, 1.1f), 4, true, d => 1f + (Hash(301, d) - 0.5f) * 0.09f);
            // Clods and stones that rolled off it.
            for (int i = 0; i < 26; i++)
            {
                float a = Fixed(i, 1) * Mathf.PI * 2f, out01 = 0.86f + Fixed(i, 2) * 0.32f, r = 0.02f + Fixed(i, 3) * 0.045f;
                bool stone = Fixed(i, 4) > 0.75f;
                b.Color = (stone ? new Color(0.42f, 0.4f, 0.37f) : new Color(0.25f, 0.19f, 0.13f) * (0.8f + Fixed(i, 5) * 0.4f)).linear;
                int salt = 310 + i;
                b.Sphere(new Vector3(Mathf.Cos(a) * 0.54f * out01, r * 0.4f, Mathf.Sin(a) * 1.08f * out01), new Vector3(r, r * 0.7f, r * 0.9f), 1, false, d => 1f + (Hash(salt, d) - 0.5f) * 0.6f);
            }
            return _graveMound = b.Build("Grave mound");
        }

        /// <summary>Two boards nailed crosswise, driven in at the head of a grave.</summary>
        public static Mesh GraveMarker()
        {
            if (_graveMarker != null) return _graveMarker;
            var b = new MeshBuilder { Color = new Color(0.62f, 0.52f, 0.4f).linear };
            b.Box(new Vector3(0f, 0.36f, 1.12f), new Vector3(0.1f, 1f, 0.026f), Quaternion.Euler(3f, 0f, 1.5f), 0.004f);
            b.Color = new Color(0.56f, 0.46f, 0.35f).linear;
            b.Box(new Vector3(-0.012f, 0.6f, 1.143f), new Vector3(0.54f, 0.095f, 0.024f), Quaternion.Euler(3f, 0f, -4f), 0.004f);
            b.Color = new Color(0.2f, 0.19f, 0.18f).linear;
            b.Box(new Vector3(0.018f, 0.612f, 1.16f), Vector3.one * 0.012f);
            b.Box(new Vector3(-0.03f, 0.586f, 1.16f), Vector3.one * 0.012f);
            return _graveMarker = b.Build("Grave marker");
        }

        /// <summary>What a pyre leaves: a thin bed of ash with charred pieces in it.</summary>
        public static Mesh Ashes()
        {
            if (_ashes != null) return _ashes;
            var b = new MeshBuilder { Color = Color.white };
            // A low bed with a ragged edge, grey where it lies thick; the ground around it is black with soot (GraveView).
            b.Sphere(new Vector3(0f, -0.01f, 0f), new Vector3(0.42f, 0.04f, 0.84f), 5, true, d =>
                0.72f + 0.62f * Sculpt.Noise3(new Vector3(d.x * 2.3f, 0f, d.z * 4.1f), 351) - 0.3f * Sculpt.Noise3(new Vector3(d.x * 9f, 0f, d.z * 17f), 352));
            b.Repaint(0, b.VertexCount, p =>
            {
                float thick = Mathf.Clamp01(1f - new Vector2(p.x / 0.42f, p.z / 0.84f).magnitude), n = Sculpt.Noise3(new Vector3(p.x * 13f, 0f, p.z * 13f), 353);
                float shade = Mathf.Lerp(0.05f, 0.34f, Mathf.Clamp01(thick * 1.5f + (n - 0.5f) * 0.9f));
                return new Color(shade, shade * 0.97f, shade * 0.93f).linear;
            });
            for (int i = 0; i < 46; i++)
            {
                float a = Fixed(i, 11) * Mathf.PI * 2f, r01 = Mathf.Sqrt(Fixed(i, 12)), size = 0.008f + Fixed(i, 13) * Fixed(i, 15) * 0.03f;
                b.Color = (new Color(0.075f, 0.07f, 0.066f) * (0.7f + Fixed(i, 14))).linear;
                int salt = 360 + i;
                b.Sphere(new Vector3(Mathf.Cos(a) * 0.46f * r01, 0.012f + 0.014f * (1f - r01), Mathf.Sin(a) * 0.9f * r01), new Vector3(size * 1.4f, size * 0.8f, size), 1, false, d => 1f + (Hash(salt, d) - 0.5f) * 0.7f);
            }
            // Splinters of charred wood and bone.
            for (int i = 0; i < 14; i++)
            {
                float a = Fixed(i, 41) * Mathf.PI * 2f, r01 = Mathf.Sqrt(Fixed(i, 42)) * 0.85f;
                b.Color = (i % 5 == 0 ? new Color(0.4f, 0.38f, 0.34f) : new Color(0.06f, 0.055f, 0.05f)).linear;
                b.Box(new Vector3(Mathf.Cos(a) * 0.4f * r01, 0.026f, Mathf.Sin(a) * 0.8f * r01), new Vector3(0.012f + Fixed(i, 43) * 0.01f, 0.01f, 0.07f + Fixed(i, 44) * 0.13f),
                    Quaternion.Euler((Fixed(i, 45) - 0.5f) * 14f, Fixed(i, 46) * 360f, 0f), 0.002f);
            }
            return _ashes = b.Build("Ashes");
        }

        /// <summary>
        /// The cards the flames of a burning body are drawn on (PyreFlames.shader), from its heels at the origin to its head at +Z.
        /// All corners of a card lie at its foot; the shader spreads them, so the bounds are given here.
        /// </summary>
        public static Mesh PyreFlames()
        {
            if (_flames != null) return _flames;
            const int cards = 15;
            var at = new Vector3[cards * 4];
            var shape = new Vector3[cards * 4];
            var uv = new Vector2[cards * 4];
            var tris = new int[cards * 6];
            for (int i = 0; i < cards; i++)
            {
                float along = (i + 0.5f) / cards, middle = 1f - Mathf.Abs(along - 0.55f) * 1.5f;
                var foot = new Vector3((Fixed(i, 21) - 0.5f) * 0.5f, 0.03f + Fixed(i, 22) * 0.08f, along * 1.7f + (Fixed(i, 23) - 0.5f) * 0.16f);
                var size = new Vector3(0.26f + Fixed(i, 24) * 0.2f, 0.36f + middle * 0.5f + Fixed(i, 25) * 0.5f, Fixed(i, 26));
                for (int k = 0; k < 4; k++)
                {
                    at[i * 4 + k] = foot;
                    shape[i * 4 + k] = size;
                    uv[i * 4 + k] = new Vector2(k == 1 || k == 2 ? 1f : -1f, k >= 2 ? 1f : 0f);
                }
                int v = i * 4, t = i * 6;
                tris[t] = v;
                tris[t + 1] = v + 2;
                tris[t + 2] = v + 1;
                tris[t + 3] = v;
                tris[t + 4] = v + 3;
                tris[t + 5] = v + 2;
            }
            _flames = new Mesh { name = "Pyre flames", vertices = at, normals = shape, uv = uv, triangles = tris };
            _flames.bounds = new Bounds(new Vector3(0f, 0.8f, 0.85f), new Vector3(1.6f, 1.9f, 2.6f));
            _flames.UploadMeshData(true);
            return _flames;
        }

        private static float Fixed(int i, int salt) => Hash(salt * 7919 + i * 131 + 5, new Vector3(i * 0.173f, salt * 0.29f, 0.71f));
    }
}
