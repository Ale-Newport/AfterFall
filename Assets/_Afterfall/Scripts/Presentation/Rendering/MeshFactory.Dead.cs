using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Graves, ashes and the flames of a pyre.</summary>
    public static partial class MeshFactory
    {
        private static Mesh _graveMound, _graveMarker, _ashes;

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

        /// <summary>What a pyre leaves: a low heap of ash with charred pieces in it, deepest in the middle.</summary>
        public static Mesh Ashes()
        {
            if (_ashes != null) return _ashes;
            const int rings = 20, sides = 60;
            var b = new MeshBuilder { Color = Color.white };
            for (int i = 0; i <= rings * sides; i++)
            {
                float r01 = i == 0 ? 0f : ((i - 1) / sides + 1) / (float)rings, a = (i - 1) % sides * Mathf.PI * 2f / sides;
                float x = Mathf.Cos(a) * Art.AshHeap.HalfWidth * r01, z = Mathf.Sin(a) * r01, high = Art.AshHeap.Height(x, z);
                const float step = 0.015f;
                Vector3 n = new Vector3(Art.AshHeap.Height(x - step, z) - Art.AshHeap.Height(x + step, z), step * 2f, Art.AshHeap.Height(x, z - step) - Art.AshHeap.Height(x, z + step)).normalized;
                float shade = Art.AshHeap.Shade(high, x, z);
                b.Vertex(new Vector3(x, high, z), n, new Color(shade, shade * 0.97f, shade * 0.93f).linear);
                if (i == 0) continue;
                int next = i % sides == 0 ? i + 1 - sides : i + 1, inner = i - sides, innerNext = next - sides;
                if (i <= sides) b.Triangle(0, next, i);
                else
                {
                    b.Triangle(inner, next, i);
                    b.Triangle(inner, innerNext, next);
                }
            }
            for (int i = 0; i < 46; i++)
            {
                float a = Fixed(i, 11) * Mathf.PI * 2f, r01 = Mathf.Sqrt(Fixed(i, 12)), size = 0.008f + Fixed(i, 13) * Fixed(i, 15) * 0.03f;
                b.Color = (new Color(0.075f, 0.07f, 0.066f) * (0.7f + Fixed(i, 14))).linear;
                int salt = 360 + i;
                float x = Mathf.Cos(a) * 0.46f * r01, z = Mathf.Sin(a) * 0.9f * r01;
                b.Sphere(new Vector3(x, Mathf.Max(-Art.AshHeap.Lies, Art.AshHeap.Height(x, z)) + size * 0.3f, z), new Vector3(size * 1.4f, size * 0.8f, size), 1, false, d => 1f + (Hash(salt, d) - 0.5f) * 0.7f);
            }
            // Splinters of charred wood and bone.
            for (int i = 0; i < 14; i++)
            {
                float a = Fixed(i, 41) * Mathf.PI * 2f, r01 = Mathf.Sqrt(Fixed(i, 42)) * 0.85f;
                b.Color = (i % 5 == 0 ? new Color(0.4f, 0.38f, 0.34f) : new Color(0.06f, 0.055f, 0.05f)).linear;
                float x = Mathf.Cos(a) * 0.4f * r01, z = Mathf.Sin(a) * 0.8f * r01;
                b.Box(new Vector3(x, Mathf.Max(-Art.AshHeap.Lies, Art.AshHeap.Height(x, z)) + 0.004f, z), new Vector3(0.012f + Fixed(i, 43) * 0.01f, 0.01f, 0.07f + Fixed(i, 44) * 0.13f),
                    Quaternion.Euler((Fixed(i, 45) - 0.5f) * 14f, Fixed(i, 46) * 360f, 0f), 0.002f);
            }
            return _ashes = b.Build("Ashes");
        }

        private static float Fixed(int i, int salt) => Hash(salt * 7919 + i * 131 + 5, new Vector3(i * 0.173f, salt * 0.29f, 0.71f));
    }
}
