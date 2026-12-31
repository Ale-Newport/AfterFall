using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Cut and sewn surfaces in furniture-local meters. The seams are part of
    /// the cloth mesh so the fabric cannot separate from the owner on a refit.</summary>
    internal static class Upholstery
    {
        // A short row of stitches joins two consecutive sections. The cross product
        // of the second direction with the first faces the outside of the fabric.
        internal static void Join(MeshBuilder m, int start, int count, bool flip = false)
        {
            for (int i = start; i < start + count - 1; i++)
            {
                int a = flip ? i + count : i, b = flip ? i : i + count;
                m.Triangle(a, b, a + 1);
                m.Triangle(a + 1, b, b + 1);
            }
        }

        // Two faces drawn taut from a pinched seam, a softer depression in the
        // middle and small creases where the corners meet. Local +Z faces out.
        internal static void Cushion(MeshBuilder m, Vector3 center, Quaternion turn, Vector3 size, Color cloth, int seed)
        {
            const int nx = 8, ny = 6;
            Vector3 half = size * .5f;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int j = 0; j <= ny; j++)
                {
                    int row = m.VertexCount;
                    float v = j * (2f / ny) - 1;
                    for (int i = 0; i <= nx; i++)
                    {
                        float u = i * (2f / nx) - 1;
                        float q = (1 - u * u) * (1 - v * v);
                        float tuck = Mathf.Pow(q, 9);
                        float crease = Mathf.Sin(12 * u + 3 * v + seed % 13) * .084f * Mathf.Abs(v);
                        float loft = Mathf.Sqrt(q) * (1.14f - .42f * tuck + crease);
                        var p = new Vector3(u * half.x * (.95f + .05f * v * v),
                            v * half.y * (.94f + .06f * u * u), side * half.z * loft);
                        var n = new Vector3(u * (1 - v * v) * half.z / half.x, v * (1 - u * u) * half.z / half.y,
                            side * Mathf.Max(.12f, loft));
                        Color c = cloth * (q == 0 ? .57f : 1f + crease - .41f * tuck);
                        c.a = cloth.a * (.8f + .2f * loft);
                        m.Vertex(center + turn * p, turn * n, c);
                    }
                    if (j > 0) Join(m, row - nx - 1, nx + 1, side > 0);
                }
            }
        }

        // The cover turns down over both sides of the mattress. Extra sections
        // at the head form the turned sheet and at the foot a woven hotel runner.
        private static readonly float[] Rows =
        {
            0, .027f, .103f, .128f, .153f, .216f, .31f, .4f, .49f, .567f, .61f,
            .633f, .656f, .713f, .78f, .803f, .826f, .9f, .974f, 1
        };

        internal static void Cover(MeshBuilder m, float hx, float hz, Color wool, Color sheet, int variant)
        {
            const int nx = 18;
            Color runner = StructurePalette.Rel((variant & 1) == 0 ? new Color(.53f, .25f, .155f) :
                new Color(.22f, .39f, .39f), StructurePalette.Fabric);
            for (int j = 0; j < Rows.Length; j++)
            {
                float t = Rows[j];
                int row = m.VertexCount;
                for (int i = 0; i <= nx; i++)
                {
                    float u = i * (2f / nx) - 1, side = Mathf.Sign(u);
                    int edge = Mathf.Min(i, nx - i);
                    float x = edge == 0 ? hx - .008f : edge == 1 ? hx - .019f : u * (hx - .066f) * side * nx / (nx - 4);
                    float ripple = Mathf.Sin(16 * u + 7 * t + variant) + .6f * Mathf.Sin(29 * u - 5 * t);
                    float rise = j == 0 || j == Rows.Length - 1 ? -.059f : j == 1 || j == 2 ? .028f : j == 3 ? .012f : 0;
                    float height = .562f + .014f * ripple + rise + (j >= 10 && j <= 16 ? .025f : 0);
                    if (edge < 2)
                    {
                        height -= edge == 0 ? .19f + .026f * Mathf.Sin(8 * t + variant) : .049f;
                        x += .006f * Mathf.Sin(23 * t + variant);
                    }
                    float z = Mathf.Lerp(.55f - hz, hz - .085f, t) + .049f * Mathf.Sin(6 * u + variant) * (1 - t);
                    var n = new Vector3(edge < 2 ? side : -.16f * Mathf.Cos(16 * u + 7 * t + variant),
                        edge == 0 ? .03f : edge == 1 ? .57f : 1f, j == 0 ? -1f : j == Rows.Length - 1 ? 1f : 0f);
                    Color dye = j < 4 ? sheet : j < 10 || j > 16 ? wool :
                        j == 11 || j == 15 ? Color.Lerp(sheet, runner, .25f) : runner;
                    Color c = dye * ((edge == 0 || j == 4 ? .71f : 1f) + .068f * ripple);
                    c.a = edge == 0 || j == 4 ? .77f : .98f;
                    m.Vertex(new Vector3(side * x, height, z), n, c);
                }
                if (j > 0) Join(m, row - nx - 1, nx + 1);
            }
        }
    }
}
