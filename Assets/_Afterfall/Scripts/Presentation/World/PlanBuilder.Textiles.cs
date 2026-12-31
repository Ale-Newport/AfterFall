using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        private static M Linen => Mat(Surface.Fabric, Color.white);

        // A shared weave for both the fitted runners and the small movable living-room rugs.
        // Each ring is cut from its neighbor. Only the embroidered details sit above the field.
        internal static void Weave(MeshBuilder m, Vector3 at, Quaternion turn, float x, float z, int seed, bool contract, bool hotel = false)
        {
            Color indigo = new Color(.145f, .241f, .315f);
            Color madder = new Color(.54f, .205f, .13f);
            Color straw = new Color(.85f, .631f, .342f);
            Color ground = Color.Lerp(Enamels[seed % Enamels.Length], (seed & 2) == 0 ? indigo : madder, .62f);
            Color edge = Color.Lerp(ground, indigo, .65f) * .67f;
            Color wool = Color.Lerp(Paper, ground, contract ? .64f : .21f);
            Color motif = (seed & 2) != 0 ? indigo : madder;
            float unit = Mathf.Min(x, z);
            Vector3 right = turn * Vector3.right, forward = turn * Vector3.forward;
            Vector3 Point(float u, float v, float h = 0) => at + right * u + forward * v + Vector3.up * h;

            void Band(float a, float b, Color c)
            {
                a *= unit;
                b *= unit;
                m.Color = c;
                for (int s = -1; s <= 1; s += 2)
                {
                    m.Quad(Point(s * (a - x), s * (a - z)), Point(s * (a - x), s * (z - a)),
                        Point(s * (b - x), s * (z - b)), Point(s * (b - x), s * (b - z)));
                    m.Quad(Point(s * (a - x), s * (z - a)), Point(s * (x - a), s * (z - a)),
                        Point(s * (x - b), s * (z - b)), Point(s * (b - x), s * (z - b)));
                }
            }

            void Lozenge(float u, float v, float w, float d, Color c, float up = .001f)
            {
                Vector3 p = Point(u, v, up);
                Vector3 dx = right * w, dz = forward * d;
                m.Color = c;
                m.Quad(p - dx, p + dz, p + dx, p - dz);
            }

            Band(0, .036f, edge);
            Band(.036f, .054f, wool);
            Band(.054f, .166f, contract ? ground : motif);
            Band(.166f, .184f, contract ? edge : straw);
            Band(.184f, .22f, edge);
            float a = x - unit * .22f, b = z - unit * .22f;
            m.Color = ground;
            m.Quad(Point(-a, -b), Point(-a, b), Point(a, b), Point(a, -b));

            for (int axis = 0; axis < 2; axis++)
            {
                float half = (axis == 0 ? x : z) - unit * .11f;
                float side = (axis == 0 ? z : x) - unit * .11f;
                int n = Mathf.Clamp(Mathf.RoundToInt(half / (unit * .115f)), 5, 23);
                for (int j = -n; j < n; j++)
                {
                    float t = j * half / n, shortArm = unit * .043f, longArm = half / n * .47f;
                    Color c = j % 2 == 0 || contract ? wool : straw;
                    for (int s = -1; s <= 1; s += 2)
                        if (axis == 0) Lozenge(t * s, side * s, longArm, shortArm, c);
                        else Lozenge(side * s, -t * s, shortArm, longArm, c);
                }
            }
            if (hotel)
            {
                // In the hotels a stepped fan replaces the domestic medallions.
                for (int s = -1; s <= 1; s += 2)
                    for (int j = -5; j <= 5; j++)
                    {
                        float u = a * .159f * j, h = b * (.72f - Mathf.Abs(j) * .101f);
                        Color c = (j & 1) == 0 ? edge : motif;
                        Lozenge(u, s * b * .532f, a * .077f, h * .54f, c);
                        Lozenge(u, s * b * .532f, a * .043f, h * .375f, straw, .002f);
                    }
                Lozenge(0, 0, a * .69f, b * .32f, wool, .003f);
                Lozenge(0, 0, a * .58f, b * .27f, edge, .004f);
                Lozenge(0, 0, a * .33f, b * .13f, straw, .005f);
            }
            else if (!contract)
            {
                // Three nested stars, with a different shuttle color in the central one.
                for (int j = -1; j <= 1; j++)
                {
                    float u = a * .675f * j, w = a * (j == 0 ? .465f : .272f), d = b * (j == 0 ? .87f : .53f);
                    Lozenge(u, 0, w, d, wool);
                    Lozenge(u, 0, w * .91f, d * .91f, edge, .002f);
                    Lozenge(u, 0, w * .76f, d * .76f, j == 0 ? motif : ground, .003f);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Lozenge(u + s * w * .455f, 0, w * .23f, d * .14f, straw, .004f);
                        Lozenge(u, s * d * .455f, w * .14f, d * .23f, wool, .004f);
                    }
                    Lozenge(u, 0, w * .28f, d * .28f, wool, .004f);
                    Lozenge(u, 0, w * .17f, d * .17f, edge, .005f);
                }
                for (int s = -1; s <= 1; s += 2)
                    for (int j = -2; j <= 2; j += 2)
                        Lozenge(a * (j * .33f + s * .215f), b * s * .755f, a * .078f, b * .126f, straw);
            }
            m.Color = Color.white;
        }

        // Follow the back and the steep drop down the far side of the sofa. The last
        // folds hang above the floor, clear of the seat and the two armrests.
        private static void Throw(PlanKit kit, Vector3 at, Quaternion turn, int seed)
        {
            MeshBuilder m = kit[Linen];
            Color dye = Enamels[seed % Enamels.Length];
            float offset = (seed & 1) == 0 ? .39f : -.39f;
            Vector3 P(int i, int j)
            {
                float u = i * .048f - .288f;
                float fold = ((i * 3 + seed % 7) % 7) * .004f;
                float y = j == 0 ? .58f : j == 1 ? .81f : j <= 3 ? .858f + fold : j == 4 ? .8f :
                    .26f + u * .14f + (7 - j) * .043f + fold;
                float z = j <= 1 ? -.22f + fold : j == 2 ? -.28f : j == 3 ? -.38f : -.44f - fold;
                return at + turn * new Vector3(offset + u, y, z);
            }
            for (int i = 0; i < 12; i++)
            for (int j = 0; j < 7; j++)
            {
                m.Color = j == 5 || i == 1 || i == 10 ? Paper : dye * (i % 3 == 0 ? .81f : 1f);
                m.Quad(P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1));
            }
            m.Color = Color.white;
        }
    }
}
