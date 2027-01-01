using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        // The text and the bookmark follow the same folded sheet as the paper.
        // Each ink stroke is a single face, even when the book is seen close up.
        internal static void OpenBook(PlanKit kit, Vector3 o, Quaternion turn, int id)
        {
            Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            MeshBuilder m = kit[Linen];
            Color binding = (id & 1) == 0 ? Rust : Ink;
            m.Color = binding;
            m.Box(P(0, .003f, 0), new Vector3(.394f, .006f, .288f), turn);
            Color ink = Color.Lerp(Ink, Rust, (id % 4) * .17f);
            for (int s = -1; s <= 1; s += 2)
            {
                // Three planar sections rise from the gutter then fall to the fore-edge.
                float ridge = .038f + s * (id % 3 - 1) * .006f;
                Vector3 Sheet(float u, float z, float lift = 0)
                {
                    float y = u < .022f ? Mathf.Lerp(.021f, ridge - .003f, u / .022f) :
                        u < .056f ? Mathf.Lerp(ridge - .003f, ridge, (u - .022f) / .034f) :
                        Mathf.Lerp(ridge, ridge - .012f, (u - .056f) / .132f);
                    return P(s * u, y + lift, s * z);
                }
                void Page(float a, float b)
                {
                    Vector3 lo = Sheet(a, -.136f), hi = Sheet(a, .136f);
                    Vector3 end = Sheet(b, -.136f), far = Sheet(b, .136f);
                    m.Color = a == 0f ? Sail : Paper;
                    m.Quad(lo, hi, far, end);
                    m.Color = Sail;
                    m.Quad(P(s * a, .006f, s * .136f), P(s * b, .006f, s * .136f), far, hi);
                    m.Quad(P(s * b, .006f, -s * .136f), P(s * a, .006f, -s * .136f), lo, end);
                }
                Page(0, .022f);
                Page(.022f, .056f);
                Page(.056f, .188f);
                m.Quad(P(s * .188f, .006f, s * .136f), P(s * .188f, .006f, -s * .136f),
                    Sheet(.188f, -.136f), Sheet(.188f, .136f));
                void Mark(float u, float w, float z, float h, Color tint)
                {
                    if (s < 0) z = -z - h;
                    m.Color = tint;
                    m.Quad(Sheet(u, z, .0009f), Sheet(u, z + h, .0009f),
                        Sheet(u + w, z + h, .0009f), Sheet(u + w, z, .0009f));
                }
                bool plate = s == ((id & 2) == 0 ? -1 : 1);
                if (plate)
                {
                    Mark(.06f, .108f, -.002f, .098f, Enamels[id % Enamels.Length]);
                    Mark(.078f, .078f, -.017f, .006f, binding);
                }
                else Mark(.065f, .08f, .083f, .012f, binding);
                for (int k = plate ? 8 : 0; k < 13; k++)
                {
                    if (k == 6) continue;
                    float w = k == 5 || k == 12 ? .06f : .103f + ((id + k * 5) & 3) * .003f;
                    Mark(.057f, w, .054f - .013f * k, .004f, ink);
                }
            }
            m.Color = (id & 1) == 0 ? Ink : Rust;
            float left = .022f + (.014f - (id % 3 - 1) * .006f) * (.012f / .022f);
            m.Quad(P(-.012f, left, -.075f), P(-.012f, left, .139f), P(0, .022f, .139f), P(0, .022f, -.075f));
            m.Quad(P(-.012f, left, .139f), P(-.012f, .002f, .159f), P(0, .002f, .159f), P(0, .022f, .139f));
            m.Color = Color.white;
        }

        // Cloth boards over a recessed page block. The spine faces the chair.
        private static void Hardback(MeshBuilder m, Vector3 at, Quaternion turn, int id)
        {
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            Color cover = Enamels[id % Enamels.Length] * .53f;
            m.Color = Sail;
            m.Box(P(0, .023f, 0), new Vector3(.259f, .038f, .187f), turn);
            m.Color = cover;
            for (int i = 0; i < 2; i++)
                m.Box(P(0, .002f + i * .042f, 0), new Vector3(.27f, .004f, .2f), turn);
            m.Box(P(0, .023f, .096f), new Vector3(.27f, .038f, .008f), turn);
            m.Color = Sun;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * .11f;
                m.Quad(P(x - .003f, .005f, .101f), P(x + .003f, .005f, .101f),
                    P(x + .003f, .041f, .101f), P(x - .003f, .041f, .101f));
            }
            m.Quad(P(-.063f, .047f, -.035f), P(-.063f, .047f, .008f), P(.063f, .047f, .008f), P(.063f, .047f, -.035f));
            m.Color = Color.white;
        }

        internal static void CoffeeBreak(PlanKit kit, Vector3 o, Quaternion turn, int id)
        {
            Vector3 At(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            MeshBuilder m = kit[Linen];
            m.Color = Rust;
            Vector3 coaster = At(.292f, .445f, .051f);
            m.Cylinder(coaster, coaster + Vector3.up * .004f, .072f, .072f, 16);
            EnamelCup(kit, coaster + Vector3.up * .004f, turn * Quaternion.Euler(0, -76f, 0), id);
            OpenBook(kit, At(-.146f, .445f, -.021f), turn * Quaternion.Euler(0, (id & 1) == 0 ? 9f : -11f, 0), id);
            Hardback(m, At(.13f, .135f, .064f), turn, id);
            Hardback(m, At(.147f, .181f, .052f), turn * Quaternion.Euler(0, -10, 0), id ^ 3);
        }

        internal static void ReadingDesk(PlanKit kit, Vector3 o, Quaternion turn, int id, bool library)
        {
            Vector3 P(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            MeshBuilder wood = kit[Wood], cloth = kit[Linen], trim = kit[Trim];
            wood.Color = Color.white;
            wood.Box(P(0, .74f, -.28f), new Vector3(1.5f, .06f, .79f), turn, .009f);
            wood.Box(P(0, .662f, -.28f), new Vector3(1.351f, .096f, .65f), turn);
            trim.Color = Sun;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = .638f * s;
                for (int k = -1; k <= 1; k += 2)
                {
                    float z = -.28f + k * .281f;
                    trim.Cylinder(P(x, 0, z), P(x, .05f, z), .034f, .036f, 8);
                    wood.Cylinder(P(x, .05f, z), P(x, .614f, z), .032f, .058f, 8, false, false, false);
                }
                x = .36f * s;
                cloth.Color = library ? new Color(.043f, .143f, .105f) : Ink;
                cloth.Box(P(x, .772f, -.248f), new Vector3(.55f, .004f, .468f), turn);
                // Gold tooling runs along the near and far edge of the blotter.
                for (int k = -1; k <= 1; k += 2)
                {
                    float z = -.248f + k * .21f;
                    trim.Quad(P(x - .25f, .775f, z), P(x - .25f, .775f, z + .004f),
                        P(x + .25f, .775f, z + .004f), P(x + .25f, .775f, z));
                }
                if (s == ((id & 1) == 0 ? -1 : 1))
                    OpenBook(kit, P(x, .774f, -.221f), turn * Quaternion.Euler(0, s * 4f, 0), id);
                else
                {
                    Hardback(cloth, P(x, .774f, -.266f), turn, id);
                    Hardback(cloth, P(x + .019f, .82f, -.257f), turn * Quaternion.Euler(0, s * 12f, 0), id ^ 5);
                }
                Chair(kit, P(x, 0, .43f), turn * Quaternion.Euler(0, 180f, 0));
            }
            trim.Color = Color.white;
            if (library) BankLamp(kit, P(0, .77f, -.555f), turn);
            else
            {
                MeshBuilder steel = kit[Steel];
                steel.Color = Color.white;
                steel.Box(P(0, .85f, -.51f), new Vector3(.12f, .16f, .12f), turn);
            }
        }

        // A rolled glass reflector in a brass cradle. The interior diffuser
        // belongs to the same powered batch as the ceiling fixtures.
        private static void BankLamp(PlanKit kit, Vector3 foot, Quaternion turn)
        {
            Vector3 P(float x, float y, float z) => foot + turn * new Vector3(x, y, z);
            MeshBuilder brass = kit[Brass], glass = kit[Porcelain], bulb = kit[LampGlass];
            brass.Color = Color.white;
            brass.Cylinder(foot, P(0, .022f, 0), .106f, .1f, 16);
            brass.Cylinder(P(0, .022f, 0), P(0, .065f, 0), .089f, .025f, 16, true, false, false);
            brass.Cylinder(P(0, .065f, 0), P(0, .307f, 0), .018f, .012f, 10);
            brass.Cylinder(P(-.2f, .306f, 0), P(.2f, .306f, 0), .009f, .009f, 8);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * .196f;
                brass.Cylinder(P(x, .306f, 0), P(x, .369f, .145f), .008f, .008f, 8);
                brass.Cylinder(P(s * .16f, .369f, .145f), P(s * .212f, .369f, .145f), .019f, .019f, 10);
            }
            var jade = new Color(.042f, .34f, .18f);
            Vector3 Section(float x, int i)
            {
                float a = Mathf.PI * i / 10f;
                return P(x, .339f + .105f * Mathf.Sin(a), .145f + .099f * Mathf.Cos(a));
            }
            glass.Color = jade;
            for (int i = 0; i < 10; i++)
            {
                Vector3 a = Section(-.178f, i), b = Section(.178f, i);
                Vector3 c = Section(.178f, i + 1), d = Section(-.178f, i + 1);
                glass.Quad(a, b, c, d);
                glass.Tri(P(-.178f, .339f, .145f), a, d);
                glass.Tri(P(.178f, .339f, .145f), c, b);
            }
            glass.Box(P(0, .323f, .145f), new Vector3(.356f, .032f, .198f), turn);
            glass.Color = Color.white;
            bulb.Color = new Color(1f, .88f, .63f);
            bulb.Box(P(0, .305f, .145f), new Vector3(.335f, .005f, .177f), turn);
            bulb.Color = Color.white;
            brass.Cylinder(P(.15f, .171f, .187f), P(.15f, .307f, .187f), .0025f, .0025f, 6);
            brass.Cylinder(P(.15f, .154f, .187f), P(.15f, .179f, .187f), .011f, .006f, 8);
        }
    }
}
