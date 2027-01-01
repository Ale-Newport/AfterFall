using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        // The profile travels up the outside and returns along the inside.
        // Share the edge positions at every turn, even for an inclined axis.
        private static void Band(MeshBuilder m, Vector3 a, Vector3 b, Vector3 radial, float r0, float r1,
            Color tint, int sides = 12, Vector3 oval = default)
        {
            Vector3 axis = radial.normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.x) < .9f ? Vector3.right : Vector3.forward).normalized;
            Vector3 v = Vector3.Cross(axis, u);
            float rise = Vector3.Dot(b - a, axis);
            for (int i = 0; i <= sides; i++)
            {
                float t = (i % sides) * (2f * Mathf.PI / sides);
                Vector3 ray = u * Mathf.Cos(t) + v * Mathf.Sin(t);
                Vector3 outward = ray;
                if (oval != Vector3.zero)
                {
                    // Stretch along the long axis and apply the inverse scale to normals.
                    Vector3 projected = oval * Vector3.Dot(ray, oval);
                    ray += projected * .25f;
                    outward -= projected * .2f;
                }
                Vector3 normal = (outward * rise + axis * (r0 - r1)).normalized;
                int at = m.Vertex(a + ray * r0, normal, tint);
                m.Vertex(b + ray * r1, normal, tint);
                if (i == 0) continue;
                if (r0 > 0) m.Triangle(at - 2, at, at + 1);
                if (r1 > 0) m.Triangle(at - 2, at + 1, at - 1);
            }
        }

        internal static void PantryJars(PlanKit kit, Vector3 o, Quaternion turn, int id)
        {
            MeshBuilder china = kit[Porcelain], wood = kit[Wood];
            Color dye = Enamels[id % Enamels.Length];
            wood.Color = Color.white;
            for (int i = -1; i <= 1; i++)
            {
                Vector3 foot = o + turn * new Vector3(-.43f + i * .177f, .915f, -.08f);
                Vector3 At(float y) => foot + Vector3.up * y;
                float h = .167f - i * .028f;
                Color glaze = i == 0 ? dye : Paper;
                Color band = i == 0 ? Paper : dye;
                Band(china, foot, At(.014f), Vector3.up, .051f, .068f, glaze);
                Band(china, At(.014f), At(.025f), Vector3.up, .068f, .068f, band);
                Band(china, At(.025f), At(h - .031f), Vector3.up, .068f, .068f, glaze);
                Band(china, At(h - .031f), At(h - .022f), Vector3.up, .068f, .068f, band);
                Band(china, At(h - .022f), At(h), Vector3.up, .068f, .052f, glaze);
                wood.Cylinder(At(h), At(h + .017f), .061f, .058f, 12);
                wood.Cylinder(At(h + .017f), At(h + .033f), .014f, .02f, 8);
            }
        }

        internal static void PlaceSetting(PlanKit kit, Vector3 o, Quaternion turn, int variant)
        {
            Vector3 Point(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            Color glaze = Enamels[variant % Enamels.Length];
            MeshBuilder china = kit[Porcelain];
            // Recessed plate with a fine contrasting line around the lip.
            Vector3 foot = Point(0, .764f, 0), step = foot + Vector3.up * .016f, lip = step + Vector3.up * .006f;
            Band(china, foot, lip, Vector3.up, .075f, .117f, Paper, 16);
            Band(china, lip, lip, Vector3.up, .117f, .109f, glaze, 16);
            Band(china, lip, step, Vector3.up, .109f, .085f, Color.white, 16);
            Band(china, step, step, Vector3.up, .085f, 0, Color.white, 16);

            EnamelCup(kit, Point(.174f, .764f, .057f), turn, variant);

            MeshBuilder napkin = kit[Linen];
            napkin.Color = Paper;
            napkin.Box(Point(-.174f, .768f, 0), new Vector3(.093f, .008f, .204f), turn);
            napkin.Color = glaze;
            napkin.Box(Point(-.174f, .773f, -.087f), new Vector3(.093f, .002f, .009f), turn);
            MeshBuilder steel = kit[Steel];
            steel.Color = Color.white;
            steel.Box(Point(-.17f, .777f, -.024f), new Vector3(.014f, .006f, .116f), turn);
            steel.Box(Point(-.17f, .778f, .038f), new Vector3(.032f, .007f, .021f), turn);
            for (int i = 0; i < 4; i++)
                steel.Box(Point(-.182f + i * .008f, .779f, .067f), new Vector3(.004f, .004f, .04f), turn);
        }

        private static void EnamelCup(PlanKit kit, Vector3 cup, Quaternion turn, int variant)
        {
            MeshBuilder china = kit[Porcelain];
            Color glaze = Enamels[variant % Enamels.Length];
            Vector3 edge = cup + Vector3.up * .099f;
            Band(china, cup, edge, Vector3.up, .033f, .04f, glaze);
            Band(china, edge, edge, Vector3.up, .04f, .035f, Paper);
            Vector3 inside = cup + Vector3.up * ((variant & 1) == 0 ? .009f : .042f);
            Band(china, edge, inside, Vector3.up, .035f, .029f, Paper);
            Band(china, inside, inside, Vector3.up, .029f, 0, (variant & 1) == 0 ? Sail : Ink);
            china.Color = glaze;
            Vector3 Loop(float y, float z) => cup + turn * new Vector3(0, y, z);
            MeshFactory.Tube(china, new[]
            {
                Loop(.079f, -.034f), Loop(.08f, -.054f), Loop(.07f, -.068f),
                Loop(.046f, -.067f), Loop(.023f, -.049f), Loop(.021f, -.029f)
            }, .006f, 6);
            china.Color = Color.white;
        }

        internal static void Chair(PlanKit kit, Vector3 o, Quaternion turn, bool padded = false)
        {
            Vector3 Point(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            MeshBuilder wood = kit[Wood];
            wood.Color = Color.white;
            wood.Box(Point(0, .45f, 0), new Vector3(.44f, .05f, .44f), turn, .017f);
            wood.Color = Paper;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int end = -1; end <= 1; end += 2)
                {
                    // A level glide meets the floor under the inclined leg.
                    Vector3 foot = Point(side * .194f, 0, end * .194f);
                    wood.Color = Ink;
                    wood.Cylinder(foot, foot + Vector3.up * .01f, .014f, .016f, 7);
                    wood.Color = Paper;
                    wood.Cylinder(foot + Vector3.up * .007f, Point(side * .169f, .434f, end * .169f),
                        .014f, .026f, 7, true, false, false);
                }
                wood.Cylinder(Point(side * .186f, .154f, -.184f), Point(side * .186f, .154f, .184f),
                    .012f, .012f, 6, true, false, false);
                wood.Box(Point(side * .193f, .701f, -.194f), new Vector3(.039f, .533f, .045f), turn, .005f);
            }
            wood.Box(Point(0, .154f, 0), new Vector3(.373f, .021f, .026f), turn);
            wood.Box(Point(0, .931f, -.194f), new Vector3(.426f, .076f, .047f), turn, .01f);
            wood.Box(Point(0, .562f, -.194f), new Vector3(.368f, .048f, .036f), turn);
            if (padded) return;
            for (int i = -2; i <= 2; i++)
                wood.Cylinder(Point(i * .05f, .58f, -.194f), Point(i * .064f, .9f, -.194f),
                    .011f, .015f, 7, true, false, false);
        }

        internal static void WorkLight(PlanKit kit, Vector3 o, Quaternion turn, Color dye)
        {
            Vector3 Point(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            MeshBuilder steel = kit[Steel], enamel = kit[Porcelain];
            Vector3 foot = Point(-.607f, .75f, -.274f), pivot = Point(-.607f, .811f, -.274f);
            Vector3 elbow = Point(-.643f, 1.139f, -.18f), hinge = Point(-.457f, 1.337f, -.116f);
            enamel.Color = dye;
            enamel.Cylinder(foot, foot + Vector3.up * .025f, .067f, .05f, 12);
            steel.Color = Ink;
            steel.Cylinder(foot + Vector3.up * .024f, pivot, .024f, .016f, 8);
            Vector3 offset = turn * Vector3.forward * .013f;
            for (int i = -1; i <= 1; i += 2)
            {
                steel.Cylinder(pivot + offset * i, elbow + offset * i, .007f, .007f, 6);
                steel.Cylinder(elbow + offset * i, hinge + offset * i, .007f, .007f, 6);
            }
            steel.Color = Sun;
            foreach (Vector3 joint in new[] { pivot, elbow, hinge })
                steel.Cylinder(joint - offset * 1.7f, joint + offset * 1.7f, .018f, .018f, 9);
            Vector3 axis = turn * new Vector3(.38f, -.85f, .36f).normalized;
            Vector3 neck = hinge + axis * .064f, rim = hinge + axis * .156f;
            enamel.Cylinder(hinge, neck, .028f, .032f, 12);
            Band(enamel, neck, rim, axis, .032f, .092f, dye);
            Band(enamel, rim, rim, axis, .092f, .085f, Sun);
            Band(enamel, rim, neck, axis, .085f, .027f, Paper);
            enamel.Color = Color.white;
            enamel.Sphere(neck + axis * .027f, Vector3.one * .029f, 1);
        }

        internal static void SanitaryWare(PlanKit kit, Vector3 o, Quaternion turn)
        {
            MeshBuilder china = kit[Porcelain], metal = kit[Steel];
            Vector3 longAxis = turn * Vector3.forward;
            Vector3 At(float y) => o + longAxis * .055f + Vector3.up * y;
            void Curve(float y, float y1, float r, float r1, Color tint) =>
                Band(china, At(y), At(y1), Vector3.up, r, r1, tint, 18, longAxis);
            Curve(.002f, .039f, .132f, .123f, Paper);
            Curve(.039f, .17f, .123f, .099f, Color.white);
            Curve(.17f, .223f, .099f, .14f, Color.white);
            Curve(.223f, .321f, .14f, .18f, Color.white);
            Curve(.321f, .4f, .18f, .186f, Color.white);
            Curve(.4f, .4f, .186f, .15f, Paper);
            Curve(.4f, .253f, .15f, .078f, Color.white);
            Curve(.253f, .253f, .078f, 0, new Color(.37f, .51f, .53f));
            Curve(.4f, .414f, .152f, .19f, Sail);
            Curve(.414f, .441f, .19f, .187f, Paper);
            Curve(.441f, .451f, .187f, .176f, Color.white);
            Curve(.451f, .451f, .176f, .139f, Color.white);
            Curve(.451f, .439f, .139f, .129f, Paper);
            Curve(.439f, .4f, .129f, .15f, Sail);
            china.Color = Color.white;
            china.Box(o + turn * new Vector3(0, .224f, -.16f), new Vector3(.173f, .411f, .209f), turn, .024f);
            china.Box(o + turn * new Vector3(0, .573f, -.215f), new Vector3(.392f, .295f, .164f), turn, .032f);
            china.Color = Paper;
            china.Box(o + turn * new Vector3(0, .722f, -.215f), new Vector3(.408f, .036f, .17f), turn, .013f);
            metal.Color = Color.white;
            metal.Box(o + turn * new Vector3(0, .433f, -.138f), new Vector3(.18f, .024f, .039f), turn, .006f);
            Vector3 button = o + turn * new Vector3(.093f, .738f, -.214f);
            metal.Cylinder(button, button + Vector3.up * .01f, .031f, .028f, 12);
        }

        private static void Bench(PlanKit kit, Vector3 o, Quaternion turn)
        {
            Vector3 Point(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            MeshBuilder wood = kit[Wood], frame = kit[Steel];
            for (int i = 0; i < 4; i++)
            {
                wood.Color = i == 1 || i == 3 ? Paper : Color.white;
                wood.Box(Point(0, .443f, (i - 1.5f) * .106f), new Vector3(1.6f, .054f, .101f), turn, .007f);
            }
            frame.Color = Ink;
            frame.Box(Point(0, .307f, 0), new Vector3(1.4f, .068f, .051f), turn);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .7f;
                frame.Box(Point(x, .401f, 0), new Vector3(.065f, .034f, .399f), turn);
                for (int foot = -1; foot <= 1; foot += 2)
                {
                    frame.Cylinder(Point(x, .017f, foot * .155f), Point(x, .389f, -foot * .031f), .023f, .033f, 7);
                    frame.Box(Point(x, .013f, foot * .155f), new Vector3(.095f, .026f, .081f), turn);
                }
            }
        }

        internal static void ShowerScreen(PlanKit kit, Vector3 o, Quaternion turn, int variant)
        {
            Vector3 Point(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            MeshBuilder steel = kit[Steel], cloth = kit[Linen];
            steel.Color = Color.white;
            for (int i = -1; i <= 1; i += 2)
            {
                steel.Cylinder(Point(i * .425f, .123f, .36f), Point(i * .425f, 2.084f, .36f), .012f, .012f, 8);
                steel.Cylinder(Point(i * .425f, 2.068f, -.402f), Point(i * .425f, 2.068f, .36f), .011f, .011f, 8);
            }
            steel.Cylinder(Point(-.441f, 2.068f, .36f), Point(.441f, 2.068f, .36f), .012f, .012f, 8);

            // The hem hangs more freely than the gathered top. The curtain
            // stays to one side of the opening, including its deepest folds.
            int side = (variant & 1) == 0 ? 1 : -1;
            const int folds = 6, steps = folds * 6;
            for (int i = 0; i <= folds; i++)
            {
                var loop = new Vector3[10];
                for (int j = 0; j < loop.Length; j++)
                {
                    float t = j * Mathf.PI * 2 / loop.Length;
                    loop[j] = Point(side * (.393f - .04f * i), 2.046f + .041f * Mathf.Cos(t), .36f + .024f * Mathf.Sin(t));
                }
                MeshFactory.Tube(steel, loop, .0045f, 5, true, false);
            }
            Color stripe = Enamels[variant % Enamels.Length];
            Color baseColor = Color.Lerp(Paper, stripe, .21f);
            float[] levels = { .184f, .211f, .244f, .26f, .375f, .392f, .417f, 1.21f, 1.948f, 2.02f };
            for (int i = 0; i <= steps; i++)
            {
                float f = i / (float)steps;
                float phase = f * folds * Mathf.PI * 2;
                Vector3 Fold(float y)
                {
                    float loose = (2.02f - y) / 1.836f;
                    float t = phase + loose * .49f;
                    return Point(side * (.393f - f * (.24f + loose * .129f)),
                        y + loose * .009f * Mathf.Cos(phase), .36f + (.018f + .025f * loose) * Mathf.Sin(t));
                }
                for (int row = 1; row < levels.Length; row++)
                {
                    Color dye = row == 2 || row == 4 || row == 6 || row == 9 ? stripe : baseColor;
                    Vector3 a = Fold(levels[row - 1]), b = Fold(levels[row]);
                    Vector3 Normal(float y)
                    {
                        float loose = (2.02f - y) / 1.836f;
                        float slope = (.018f + .025f * loose) * folds * Mathf.PI * 2 * Mathf.Cos(phase + loose * .49f);
                        return Vector3.Cross(b - a, turn * new Vector3(-side * (.24f + loose * .129f), 0, slope)).normalized;
                    }
                    Vector3 lower = Normal(levels[row - 1]), upper = Normal(levels[row]);
                    int at = cloth.Vertex(a, lower, dye);
                    cloth.Vertex(b, upper, dye);
                    cloth.Vertex(a, -lower, dye);
                    cloth.Vertex(b, -upper, dye);
                    if (i == 0) continue;
                    int previous = at - (levels.Length - 1) * 4;
                    cloth.Triangle(previous, previous + 1, at);
                    cloth.Triangle(at, previous + 1, at + 1);
                    cloth.Triangle(previous + 2, at + 2, previous + 3);
                    cloth.Triangle(at + 2, at + 3, previous + 3);
                }
            }
        }

        private static void SofaFrame(PlanKit kit, Vector3 o, Quaternion turn, M cloth)
        {
            Vector3 Point(float x, float y, float z) => o + turn * new Vector3(x, y, z);
            MeshBuilder fabric = kit[cloth], wood = kit[Wood];
            wood.Color = Paper;
            fabric.Color = Color.Lerp(Color.white, Sail, .45f);
            for (int i = -1; i <= 1; i += 2)
            {
                for (int j = -1; j <= 1; j += 2)
                    wood.Cylinder(Point(i * .891f, 0, j * .333f), Point(i * .869f, .087f, j * .32f), .037f, .049f, 8);
                MeshFactory.Tube(fabric, new[]
                {
                    Point(i * .311f, .369f, -.41f), Point(i * .311f, .412f, -.43f),
                    Point(i * .311f, .781f, -.43f), Point(i * .311f, .841f, -.379f),
                    Point(i * .311f, .841f, -.281f), Point(i * .311f, .781f, -.229f),
                    Point(i * .311f, .451f, -.229f)
                }, .007f, 5);
            }
            wood.Box(Point(0, .079f, .397f), new Vector3(1.86f, .046f, .02f), turn, .006f);
            wood.Box(Point(0, .334f, -.391f), new Vector3(1.89f, .082f, .059f), turn, .009f);
        }
    }
}
