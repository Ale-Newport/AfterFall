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
            // Gray where it lies deep; towards the ragged edge the soot on the ground around it shows through more and more (GraveView).
            for (int i = 0; i <= rings * sides; i++)
            {
                float r01 = i == 0 ? 0f : ((i - 1) / sides + 1) / (float)rings, a = (i - 1) % sides * Mathf.PI * 2f / sides;
                float x = Mathf.Cos(a) * 0.5f * r01, z = Mathf.Sin(a) * r01, high = AshHeight(x, z);
                const float step = 0.015f;
                Vector3 n = new Vector3(AshHeight(x - step, z) - AshHeight(x + step, z), step * 2f, AshHeight(x, z - step) - AshHeight(x, z + step)).normalized;
                float mottled = Sculpt.Noise3(new Vector3(x * 13f, 0f, z * 13f), 353), fine = Sculpt.Noise3(new Vector3(x * 37f, 0f, z * 37f), 354);
                float shade = Mathf.Lerp(0.05f, 0.4f, Mathf.Clamp01(high / 0.085f + (mottled - 0.5f) * 0.8f + (fine - 0.5f) * 0.45f - 0.04f));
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
                b.Sphere(new Vector3(x, Mathf.Max(0f, AshHeight(x, z)) + size * 0.3f, z), new Vector3(size * 1.4f, size * 0.8f, size), 1, false, d => 1f + (Hash(salt, d) - 0.5f) * 0.7f);
            }
            // Splinters of charred wood and bone.
            for (int i = 0; i < 14; i++)
            {
                float a = Fixed(i, 41) * Mathf.PI * 2f, r01 = Mathf.Sqrt(Fixed(i, 42)) * 0.85f;
                b.Color = (i % 5 == 0 ? new Color(0.4f, 0.38f, 0.34f) : new Color(0.06f, 0.055f, 0.05f)).linear;
                float x = Mathf.Cos(a) * 0.4f * r01, z = Mathf.Sin(a) * 0.8f * r01;
                b.Box(new Vector3(x, Mathf.Max(0f, AshHeight(x, z)) + 0.004f, z), new Vector3(0.012f + Fixed(i, 43) * 0.01f, 0.01f, 0.07f + Fixed(i, 44) * 0.13f),
                    Quaternion.Euler((Fixed(i, 45) - 0.5f) * 14f, Fixed(i, 46) * 360f, 0f), 0.002f);
            }
            return _ashes = b.Build("Ashes");
        }

        /// <summary>How high the ash of a pyre lies at a place (m): some 7 cm in the middle, under the ground beyond its edge.</summary>
        private static float AshHeight(float x, float z)
        {
            float away = new Vector2(x / 0.5f, z).magnitude, side = away > 1e-4f ? 1f / away : 0f;
            float edge = 0.62f + 0.42f * Sculpt.Noise3(new Vector3(x * 2f * side * 2.3f, 0f, z * side * 4.1f), 351) + 0.16f * (Sculpt.Noise3(new Vector3(x * 9f, 0f, z * 9f), 352) - 0.5f), r = away / edge;
            float heap = r < 1f ? (1f - r * r) * (1f - r * r) : 0f;
            float lumps = Sculpt.Noise3(new Vector3(x * 7f, 0f, z * 7f), 355), grain = Sculpt.Noise3(new Vector3(x * 21f, 0f, z * 21f), 356);
            return heap * (0.052f + 0.045f * lumps) + (grain - 0.5f) * 0.012f * Mathf.Clamp01((1.1f - r) * 4f) - 0.02f * Mathf.Clamp01((r - 0.85f) * 3f);
        }

        private static float Fixed(int i, int salt) => Hash(salt * 7919 + i * 131 + 5, new Vector3(i * 0.173f, salt * 0.29f, 0.71f));
    }
}
