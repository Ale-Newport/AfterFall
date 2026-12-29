using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class PropBuilder
    {
        internal static Transform ServiceVehicle(Transform root, string mode)
        {
            root.gameObject.layer = Layers.Vehicle;
            var body = root.gameObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var box = root.gameObject.AddComponent<BoxCollider>();
            bool train = mode == "Rail", ferry = mode == "Ferry", air = mode == "Air", bus = !train && !ferry && !air;
            box.size = train ? new Vector3(2.75f, 3.2f, 13) : ferry ? new Vector3(5, 3.1f, 13) :
                air ? new Vector3(2.1f, 2.5f, 5) : new Vector3(2.25f, 2.85f, 7.3f);
            box.center = Vector3.up * (box.size.y * .5f + (ferry ? -.65f : .1f));
            if (bus || train) TallVehicles.Add(root, box.size.x * .5f, box.size.z * .5f, box.size.z * -.5f, 3.1f);
            PropKit.Spawn(root, PropKit.Cached("transit:" + mode, kit =>
            {
                if (ferry) Ferry(kit);
                else if (air) Helicopter(kit);
                else if (bus) Bus(kit);
                else Railcar(kit);
            }));
            for (int axle = 1; bus && axle >= -1; axle -= 2)
            {
                Transform wheels = new GameObject(axle > 0 ? "Front axle" : "Back axle").transform;
                wheels.SetParent(root, false);
                wheels.localPosition = new Vector3(0, BusWheel, BusAxle * axle);
                PropKit.Spawn(wheels, PropKit.Cached("transit:axle", BusWheels));
            }
            if (!air) return null;
            Transform rotor = new GameObject("Rotor").transform;
            rotor.SetParent(root, false);
            rotor.localPosition = new Vector3(0, 3.27f, -.3f);
            PropKit.Spawn(rotor, PropKit.Cached("transit:rotor", kit =>
            {
                for (int i = 0; i < 3; i++)
                {
                    Quaternion q = Quaternion.Euler(0, i * 120, 0);
                    kit[DarkMetal].Box(q * Vector3.forward * 2.4f, new Vector3(.24f, .045f, 4.8f), q);
                    kit[YellowPaint].Box(q * Vector3.forward * 4.75f, new Vector3(.25f, .05f, .22f), q);
                }
            }));
            return rotor;
        }

        private static void Railcar(PropKit kit)
        {
            var paint = kit[RedPaint];
            var trim = kit[WhitePaint];
            var black = kit[DarkMetal];
            var window = kit[ServiceGlass];
            const float w = 2.75f, l = 13, end = l / 2;
            paint.Box(new Vector3(0, .92f, 0), new Vector3(w, 1, l), null, .12f);
            trim.Box(new Vector3(0, 2.08f, 0), new Vector3(w - .03f, 1.45f, l - .08f), null, .14f);
            paint.Box(new Vector3(0, 2.77f, 0), new Vector3(w, .29f, l), null, .1f);
            black.Box(new Vector3(0, .48f, 0), new Vector3(w - .17f, .33f, l - .2f), null, .08f);
            trim.Box(new Vector3(0, 2.98f, -.5f), new Vector3(w * .72f, .22f, l * .47f), null, .075f);
            for (int i = -2; i <= 2; i++)
                black.Box(new Vector3(0, 3.1f, -.5f + i * .22f), new Vector3(1, .025f, .1f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = w * .5f * side;
                black.Box(new Vector3(x, 1.15f, 0), new Vector3(.035f, .08f, l - .25f));
                window.Box(new Vector3(0, 2.04f, side * (end - .036f)), new Vector3(w - .22f, 1.05f, .08f), null, .04f);
                black.Box(new Vector3(0, 2.7f, side * end), new Vector3(w - .52f, .28f, .05f));
                trim.Box(new Vector3(0, 2.7f, side * (end + .03f)), new Vector3(.86f, .08f, .02f));
                const int count = 10;
                const float spacing = (l - .34f) / count;
                for (int i = 0; i < count; i++)
                {
                    float z = -end + .17f + spacing * (i + .5f);
                    bool door = i == 1 || i == count - 2;
                    if (door) black.Box(new Vector3(x, 1.52f, z), new Vector3(.08f, 2.15f, spacing));
                    window.Box(new Vector3(x, door ? 1.64f : 2.07f, z), new Vector3(door ? .105f : .055f, door ? 1.52f : .95f, spacing - .1f), null, .025f);
                    if (door) trim.Box(new Vector3(x, 1.54f, z), new Vector3(.12f, 2.12f, .04f));
                }
                for (int axle = -1; axle <= 1; axle += 2)
                {
                    float z = axle * end * .65f, outer = side * .81f;
                    black.Cylinder(new Vector3(outer - side * .32f, .4f, z), new Vector3(outer, .4f, z), .41f, .41f, 16);
                    kit[Steel].Cylinder(new Vector3(outer, .4f, z), new Vector3(outer + side * .02f, .4f, z), .21f, .21f, 12);
                    trim.Box(new Vector3(.75f * side, .96f, axle * end), new Vector3(.37f, .18f, .08f), null, .03f);
                }
            }
        }

        private static void Ferry(PropKit kit)
        {
            var paint = kit[Mat(Surface.PaintedMetal, new Color(.075f, .31f, .54f))];
            var trim = kit[WhitePaint];
            var steel = kit[Steel];
            paint.Box(new Vector3(0, .25f, 0), new Vector3(5.2f, 1.9f, 13.1f), null, .62f);
            trim.Box(new Vector3(0, 1.18f, 0), new Vector3(5.2f, .24f, 13), null, .1f);
            trim.Box(new Vector3(0, 2.14f, .25f), new Vector3(4, 1.85f, 8.3f), null, .22f);
            paint.Box(new Vector3(0, 3.11f, .25f), new Vector3(4.5f, .25f, 8.6f), null, .12f);
            kit[ServiceGlass].Box(new Vector3(0, 3.79f, 2), new Vector3(3.8f, 1.18f, 3.4f), null, .28f);
            trim.Box(new Vector3(0, 4.45f, 2), new Vector3(4.1f, .17f, 3.7f), null, .08f);
            steel.Cylinder(Vector3.up * 3, Vector3.up * 6.2f, .12f, .07f, 10);
            trim.Box(Vector3.up * 5.9f, new Vector3(1.75f, .12f, .23f));
            for (int i = -1; i <= 1; i += 2)
            {
                kit[RedPaint].Cylinder(new Vector3(i, 3, -2), new Vector3(i, 4.6f, -2.5f), .42f, .35f, 10);
                steel.Box(new Vector3(2.45f * i, 2.12f, 0), new Vector3(.06f, .06f, 12.5f));
                for (int j = -5; j <= 5; j++)
                {
                    steel.Box(new Vector3(2.45f * i, 1.68f, j * 1.22f), new Vector3(.05f, .88f, .05f));
                    if (Mathf.Abs(j) < 4) kit[ServiceGlass].Box(new Vector3(i * 2, 2.28f, j * 1.08f + .25f), new Vector3(.07f, .8f, .87f), null, .03f);
                    if (j % 2 == 0) kit[Rubber].Cylinder(new Vector3(i * 2.55f, .81f, j), new Vector3(i * 2.72f, .81f, j), .3f, .3f, 12);
                }
            }
        }

        private static void Helicopter(PropKit kit)
        {
            var paint = kit[Mat(Surface.PaintedMetal, new Color(.06f, .41f, .29f))];
            var trim = kit[WhitePaint];
            var frame = kit[DarkMetal];
            // They cut through each other at a flat angle: with larger faces the edge of the bubble wanders to and fro.
            paint.Sphere(HullAt, Hull, 3);
            kit[ServiceGlass].Sphere(new Vector3(0, 1.79f, 1.2f), new Vector3(1.06f, .96f, 1.54f), 3);
            trim.Box(new Vector3(0, 2.6f, -.4f), new Vector3(1.38f, .58f, 2.45f), null, .27f);
            frame.Cylinder(new Vector3(0, 2.75f, -.3f), new Vector3(0, 3.3f, -.3f), .11f, .11f, 12);
            paint.Cylinder(new Vector3(0, 1.53f, -1.1f), new Vector3(0, 2.02f, -6), .68f, .14f, 12);
            trim.Box(new Vector3(0, 2.23f, -5.7f), new Vector3(.16f, 2.1f, .58f), Quaternion.Euler(-24, 0, 0), .07f);
            paint.Box(new Vector3(0, 2.06f, -5), new Vector3(2.4f, .1f, .47f));
            for (int i = -1; i <= 1; i += 2)
            {
                frame.Capsule(new Vector3(i, .09f, -1.8f), new Vector3(i, .09f, 1.6f), .08f);
                for (int j = -1; j <= 1; j += 2)
                    frame.Capsule(new Vector3(i, .09f, j), new Vector3(i * .66f, .95f, j), .052f);
                HullPanel(trim, i, .98f, 2.12f, -.95f, .5f, .02f);
                HullPanel(kit[ServiceGlass], i, 1.62f, 2.03f, -.85f, .4f, .03f);
            }
        }

        private static readonly Vector3 HullAt = new Vector3(0, 1.5f, 0), Hull = new Vector3(1.13f, 1.17f, 2.65f);

        /// <summary>A door or its pane on one side of the hull: it follows the curve, <paramref name="proud"/> metres before it, with slanted edges.</summary>
        private static void HullPanel(MeshBuilder b, int side, float y0, float y1, float z0, float z1, float proud)
        {
            const int rows = 5, columns = 6;
            Vector3 On(float row, float column, float off)
            {
                float y = (Mathf.LerpUnclamped(y0, y1, row / rows) - HullAt.y) / Hull.y, z = Mathf.LerpUnclamped(z0, z1, column / columns) / Hull.z;
                var d = new Vector3(side * Mathf.Sqrt(Mathf.Max(0f, 1f - y * y - z * z)), y, z);
                return HullAt + Vector3.Scale(d, Hull) + new Vector3(d.x / Hull.x, d.y / Hull.y, d.z / Hull.z).normalized * off;
            }
            int first = b.VertexCount;
            for (int r = 0; r <= rows; r++)
                for (int c = 0; c <= columns; c++)
                    b.Vertex(On(r, c, proud), (On(r, c, 1f) - On(r, c, 0f)).normalized);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                {
                    int v = first + r * (columns + 1) + c, up = v + columns + 1;
                    if (side > 0)
                    {
                        b.Triangle(v, up, up + 1);
                        b.Triangle(v, up + 1, v + 1);
                    }
                    else
                    {
                        b.Triangle(v, up + 1, up);
                        b.Triangle(v, v + 1, up + 1);
                    }
                }
            // The edges run down into the hull.
            float high = .04f / (y1 - y0) * rows, wide = .04f / (z1 - z0) * columns;
            Vector3 Edge(int r, int c) => On(r == 0 ? -high : r == rows ? rows + high : r, c == 0 ? -wide : c == columns ? columns + wide : c, -.05f);
            for (int r = 0; r < rows; r++)
                for (int c = 0; c <= columns; c += columns)
                    b.Face(HullAt, On(r, c, proud), On(r + 1, c, proud), Edge(r + 1, c), Edge(r, c));
            for (int c = 0; c < columns; c++)
                for (int r = 0; r <= rows; r += rows)
                    b.Face(HullAt, On(r, c, proud), On(r, c + 1, proud), Edge(r, c + 1), Edge(r, c));
        }
    }
}
