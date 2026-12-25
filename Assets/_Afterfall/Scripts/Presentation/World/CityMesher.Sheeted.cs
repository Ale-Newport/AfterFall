using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class CityMesher
    {
        /// <summary>What lies under the sheet, seen from above: middle, half width and half length, and how high it comes.</summary>
        private static readonly (float X, float Z, float Rx, float Rz, float Top)[] UnderSheet =
        {
            (0.015f, 0.8f, 0.095f, 0.135f, 0.235f), (0f, 0.6f, 0.13f, 0.12f, 0.17f), (0f, 0.4f, 0.255f, 0.22f, 0.235f), (0f, 0.06f, 0.215f, 0.3f, 0.215f)
        };

        /// <summary>Where the rows of the cloth run: closer together over the head, the shoulders and the feet.</summary>
        private static readonly float[] SheetRows =
        {
            -0.92f, -0.84f, -0.75f, -0.65f, -0.54f, -0.43f, -0.32f, -0.21f, -0.1f, 0.01f, 0.12f, 0.23f, 0.34f, 0.45f, 0.55f, 0.63f, 0.7f, 0.78f, 0.86f, 0.94f, 1.03f, 1.13f
        };

        private static readonly float[] SheetColumns = { -0.56f, -0.41f, -0.3f, -0.21f, -0.11f, 0f, 0.11f, 0.21f, 0.3f, 0.41f, 0.56f };

        /// <summary>Someone who fell in the street and was covered: a cloth over a person lying on their back, the shoes left out.</summary>
        private static void SheetedBody(MeshBuilder m, int seed)
        {
            // What ran out from under it, long dry.
            m.Color = new Color(0.03f, 0.0095f, 0.007f);
            float side = Hash(seed, 2) < 0.5f ? -1f : 1f;
            var pool = new Vector3(0.52f * side, 0.02f, 0.46f);
            const int points = 9;
            Vector3 Rim(int i)
            {
                float a = -i * 2f * Mathf.PI / points, r = 0.7f + 0.5f * Hash(seed, 10 + i % points);
                return pool + new Vector3(Mathf.Cos(a) * 0.3f * r, 0f, Mathf.Sin(a) * 0.36f * r);
            }
            for (int i = 0; i < points; i++) m.Tri(pool, Rim(i + 1), Rim(i));

            // The knees fall apart a little, one more than the other.
            float left = 0.1f + 0.05f * Hash(seed, 3), right = 0.1f + 0.05f * Hash(seed, 4), phase = Hash(seed, 5) * 6.28f;
            float Height(float x, float z)
            {
                float sum = 0f;
                void Over(float qx, float qz, float reach, float top)
                {
                    float q = Mathf.Sqrt(qx * qx + qz * qz);
                    // Round on top; past the edge the cloth hangs steeply to the ground.
                    float h = q < 1f ? top * Mathf.Sqrt(1f - 0.5f * q * q) : top * 0.707f * Mathf.Exp(-(q - 1f) * reach / 0.055f);
                    h *= h;
                    sum += h * h * h;
                }
                foreach (var b in UnderSheet) Over((x - b.X) / b.Rx, (z - b.Z) / b.Rz, Mathf.Min(b.Rx, b.Rz), b.Top);
                for (int leg = -1; leg <= 1; leg += 2)
                {
                    float along = Mathf.Clamp01((-0.08f - z) / 0.8f), knee = Mathf.Sin(along * Mathf.PI);
                    float at = leg * (0.09f + (leg < 0 ? left : right) * along * 0.55f + 0.02f * knee), past = Mathf.Max(0f, -0.88f - z) + Mathf.Max(0f, z + 0.08f);
                    Over((x - at) / (0.085f - 0.03f * along), past / 0.07f, 0.06f, 0.17f - 0.055f * along + (leg < 0 ? 0.035f * Hash(seed, 6) : 0.035f * Hash(seed, 7)) * knee);
                }
                float body = Mathf.Pow(sum, 1f / 6f);
                // Folds where it hangs and where it lies in ripples on the ground, and tight creases across the trunk.
                float hangs = Mathf.Clamp01((0.2f - body) / 0.12f), fold = Mathf.Sin(z * 25f + Mathf.Sin(x * 6f + phase) * 1.4f + phase) + 0.6f * Mathf.Sin(z * 11f - x * 14f + phase * 2f);
                float crease = Mathf.Sin((z + x * 0.7f * side) * 31f + phase * 3f) * Mathf.Clamp01(body * 5f);
                return 0.022f + body + 0.013f * (fold + 0.9f) * hangs + 0.0045f * crease;
            }

            float kind = Hash(seed, 0), shade = 0.85f + 0.3f * Hash(seed, 1);
            // Most often a bed sheet; now and then a blue-grey blanket or a brown one.
            Color cloth = (kind < 0.6f ? new Color(0.37f, 0.355f, 0.315f) : kind < 0.8f ? new Color(0.1f, 0.13f, 0.17f) : new Color(0.13f, 0.095f, 0.065f)) * shade;
            var blood = new Color(0.075f, 0.013f, 0.009f);
            float woundX = (Hash(seed, 8) - 0.5f) * 0.24f, woundZ = Hash(seed, 9) < 0.4f ? 0.8f : 0.2f + 0.25f * Hash(seed, 9);
            int columns = SheetColumns.Length, rows = SheetRows.Length, first = m.VertexCount;
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    float z = SheetRows[r], x = SheetColumns[c];
                    // The hem runs unevenly; over the shins it is drawn in towards the feet.
                    float edge = Mathf.Abs(x) / 0.56f, uneven = Mathf.Lerp(Hash(seed, 100 + r / 3 * 2 + (x < 0f ? 0 : 1)), Hash(seed, 102 + r / 3 * 2 + (x < 0f ? 0 : 1)), r % 3 / 3f)
                        + 0.35f * (Hash(seed, 150 + r * 2 + (x < 0f ? 0 : 1)) - 0.5f) - 0.5f;
                    if (c == 0 || c == columns - 1) x *= 1f + 0.26f * uneven;
                    x *= 1f - 0.16f * Mathf.Clamp01(-z - 0.3f) * edge;
                    // More of the cloth where it goes over the head.
                    x *= 1f - 0.4f * Mathf.Exp(-(z - 0.8f) * (z - 0.8f) / 0.024f) * (1f - edge);
                    if (r == 0) z += 0.07f * (Hash(seed, 60 + c) - 0.5f) + 0.05f * edge;
                    else if (r == rows - 1) z += 0.12f * (Hash(seed, 80 + c) - 0.5f) - 0.12f * edge;
                    bool hem = c == 0 || c == columns - 1 || r == rows - 1 || (r == 0 && edge > 0.5f);
                    float h = Height(x, z);
                    const float e = 0.025f;
                    var normal = new Vector3(Height(x - e, z) - Height(x + e, z), 2f * e, Height(x, z - e) - Height(x, z + e));
                    float d = Mathf.Sqrt((x - woundX) * (x - woundX) * 1.5f + (z - woundZ) * (z - woundZ)) + 0.07f * (Hash(seed, 200 + r * columns + c) - 0.5f);
                    float soaked = Mathf.Clamp01((0.24f - d) / 0.12f);
                    float dirt = hem ? 0.55f : 0.86f + 0.14f * Hash(seed, 500 + r * columns + c);
                    Color tone = Color.Lerp(cloth * dirt, blood, soaked * 0.92f);
                    tone.a = 1f;
                    m.Vertex(new Vector3(x, hem ? Mathf.Min(h, 0.024f + 0.02f * (uneven + 0.5f)) : h, z), normal, tone);
                }
            for (int r = 0; r + 1 < rows; r++)
                for (int c = 0; c + 1 < columns; c++)
                {
                    int a = first + r * columns + c, b = a + columns;
                    // The diagonals alternate, so no fold runs along all of them.
                    if (((r + c) & 1) == 0)
                    {
                        m.Triangle(a, b, b + 1);
                        m.Triangle(a, b + 1, a + 1);
                    }
                    else
                    {
                        m.Triangle(a, b, a + 1);
                        m.Triangle(a + 1, b, b + 1);
                    }
                }

            Color leather = Hash(seed, 12) < 0.5f ? new Color(0.022f, 0.02f, 0.02f) : new Color(0.075f, 0.04f, 0.022f);
            Color trousers = Hash(seed, 13) < 0.5f ? new Color(0.03f, 0.045f, 0.08f) : new Color(0.05f, 0.046f, 0.04f);
            for (int leg = -1; leg <= 1; leg += 2)
            {
                // On their heels, the toes fallen outward.
                float x = leg * (0.09f + (leg < 0 ? left : right) * 0.55f), roll = -leg * (16f + 34f * Hash(seed, leg < 0 ? 14 : 15));
                m.Color = trousers;
                m.Cylinder(new Vector3(x * 0.98f, 0.068f, -0.82f), new Vector3(x, 0.06f, -1f), 0.052f, 0.056f, 6, true, false, false);
                Quaternion foot = Quaternion.Euler(0f, 0f, roll) * Quaternion.Euler(-14f, 0f, 0f);
                var heel = new Vector3(x, 0.02f, -1.02f);
                Shoe(m, heel, foot, leather);
            }
        }

        /// <summary>A shoe from the heel to the tip: how far along, half its width, how high the upper and how deep the sole (metres).</summary>
        private static readonly (float Along, float Width, float Up, float Down)[] ShoeRings =
        {
            (0f, 0.029f, 0.046f, 0.038f), (0.018f, 0.037f, 0.064f, 0.042f), (0.1f, 0.036f, 0.05f, 0.036f), (0.18f, 0.048f, 0.016f, 0.042f), (0.238f, 0.042f, -0.002f, 0.039f), (0.266f, 0.022f, -0.014f, 0.033f)
        };

        /// <summary>The section of a shoe: the sole, the sides and the upper, as shares of its measures.</summary>
        private static readonly Vector2[] ShoeSection = { new Vector2(-0.86f, -1f), new Vector2(0.86f, -1f), new Vector2(1f, -0.3f), new Vector2(0.55f, 1f), new Vector2(-0.55f, 1f), new Vector2(-1f, -0.3f) };

        private static void Shoe(MeshBuilder m, Vector3 heel, Quaternion foot, Color leather)
        {
            Color sole = leather * 0.4f + new Color(0.02f, 0.018f, 0.015f, 1f);
            sole.a = 1f;
            int sides = ShoeSection.Length, first = m.VertexCount;
            foreach (var ring in ShoeRings)
                foreach (Vector2 at in ShoeSection)
                {
                    float up = at.y > 0f ? ring.Up : at.y * ring.Down;
                    m.Vertex(heel + foot * new Vector3(at.x * ring.Width, ring.Along, up), foot * new Vector3(at.x, 0f, at.y).normalized, at.y > -0.9f ? leather : sole);
                }
            for (int k = 0; k + 1 < ShoeRings.Length; k++)
                for (int i = 0; i < sides; i++)
                {
                    int a = first + k * sides + i, b = first + k * sides + (i + 1) % sides;
                    m.Triangle(a, b + sides, b);
                    m.Triangle(a, a + sides, b + sides);
                }
            int tip = first + (ShoeRings.Length - 1) * sides;
            for (int i = 1; i + 1 < sides; i++)
            {
                m.Triangle(first, first + i, first + i + 1);
                m.Triangle(tip, tip + i + 1, tip + i);
            }
        }
    }
}
