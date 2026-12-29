using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The service bus: its body, and in meshes of their own what is only there after dark or while it runs (BusLights).
    public static partial class PropBuilder
    {
        /// <summary>Half the width and length of the bus, the height of its headlights, and its wheels.</summary>
        private const float BusSide = 1.13f, BusEnd = 3.65f, BusLamps = .96f, BusAxle = 2.37f;
        internal const float BusWheel = .41f;

        /// <summary>The height of its third brake lamp, on the flat panel below the rear window.</summary>
        private const float BusThird = 1.235f;

        /// <summary>The door is on the right, where the kerb is: its middle and half its width along the bus.</summary>
        internal const float BusDoor = 1.25f, BusDoorHalf = .56f;

        /// <summary>Windows of the left side and of the right: from where to where along the bus.</summary>
        private static readonly Vector2[] BusLeft =
        {
            new Vector2(-3.43f, -2.37f), new Vector2(-2.27f, -1.21f), new Vector2(-1.11f, -.05f), new Vector2(.05f, 1.11f), new Vector2(1.21f, 2.27f), new Vector2(2.37f, 3.43f)
        };
        private static readonly Vector2[] BusRight =
        {
            new Vector2(-3.43f, -2.37f), new Vector2(-2.27f, -1.21f), new Vector2(-1.11f, -.05f), new Vector2(.03f, .61f), new Vector2(1.9f, 3.43f)
        };

        /// <summary>
        /// The glass of the services. Over a smoothness of .85 the wet look searches the picture for reflections, and on panes this
        /// flat and this large the edge of what it finds shows as patches.
        /// </summary>
        private static Material ServiceGlass => Mat(Surface.Glass, new Color(.17f, .21f, .23f), .8f);

        private static void Bus(PropKit kit)
        {
            const float w = 2 * BusSide, l = 2 * BusEnd;
            MeshBuilder paint = kit[YellowPaint], trim = kit[WhitePaint], black = kit[DarkMetal], window = kit[ServiceGlass];
            paint.Box(new Vector3(0, .92f, 0), new Vector3(w, 1, l), null, .12f);
            trim.Box(new Vector3(0, 2.08f, 0), new Vector3(w - .03f, 1.45f, l - .08f), null, .14f);
            paint.Box(new Vector3(0, 2.77f, 0), new Vector3(w, .29f, l), null, .1f);
            black.Box(new Vector3(0, .48f, 0), new Vector3(w - .17f, .33f, l - .2f), null, .08f);
            trim.Box(new Vector3(0, 2.98f, -.5f), new Vector3(w * .72f, .22f, l * .47f), null, .075f);
            for (int i = -2; i <= 2; i++)
                black.Box(new Vector3(0, 3.1f, -.5f + i * .22f), new Vector3(1, .025f, .1f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = BusSide * side, end = BusEnd * side;
                black.Box(new Vector3(x, 1.15f, 0), new Vector3(.035f, .08f, l - .25f));
                foreach (Vector2 pane in side < 0 ? BusLeft : BusRight)
                    window.Box(new Vector3(x, 2.07f, (pane.x + pane.y) * .5f), new Vector3(.055f, .95f, pane.y - pane.x), null, .025f);
                // Front and back.
                window.Box(new Vector3(0, 2.04f, end - .036f * side), new Vector3(w - .22f, 1.05f, .08f), null, .04f);
                black.Box(new Vector3(0, 2.7f, end), new Vector3(w - .52f, .28f, .05f));
                black.Box(new Vector3(0, .52f, end), new Vector3(w - .1f, .26f, .12f), null, .04f);
                for (int s = -1; s <= 1; s += 2)
                    kit[side > 0 ? WhitePaint : RedPaint].Box(new Vector3(.75f * s, BusLamps, end), new Vector3(.37f, .18f, .08f), null, .03f);
                // A mirror on each side of the windscreen, on two arms from the body, and the wheel arches.
                black.Box(new Vector3(x * 1.13f, 2.15f, BusEnd - .18f), new Vector3(.15f, .42f, .18f), null, .06f);
                for (int s = -1; s <= 1; s += 2)
                    black.Box(new Vector3(x * 1.06f, 2.15f + .14f * s, BusEnd - .2f), new Vector3(.2f, .035f, .035f));
                for (int axle = -1; axle <= 1; axle += 2)
                    black.Cylinder(new Vector3(x - .3f * side, BusWheel, BusAxle * axle), new Vector3(x + .012f * side, BusWheel, BusAxle * axle), .5f, .5f, 18);
            }
            // Two leaves with a frame, down to the step.
            black.Box(new Vector3(BusSide, 1.55f, BusDoor), new Vector3(.08f, 2.12f, BusDoorHalf * 2 + .08f));
            for (int s = -1; s <= 1; s += 2)
            {
                window.Box(new Vector3(BusSide, 1.62f, BusDoor + s * BusDoorHalf * .5f), new Vector3(.105f, 1.7f, BusDoorHalf - .07f), null, .025f);
                trim.Box(new Vector3(BusSide + .06f, 1.5f, BusDoor + s * .07f), new Vector3(.03f, .5f, .025f));
            }
            trim.Box(new Vector3(BusSide - .02f, .47f, BusDoor), new Vector3(.1f, .05f, BusDoorHalf * 2));
            // The board over the door says where it goes, too, as large as those at the ends.
            black.Box(new Vector3(BusSide, 2.7f, BusDoor), new Vector3(.05f, .28f, BusSaloon.DoorSign + .1f));
            // The third brake lamp, dark until it burns (BusBrakes).
            kit[RedPaint].Box(new Vector3(0, BusThird, -BusEnd), new Vector3(.42f, .07f, .02f));
        }

        /// <summary>Both wheels of one axle, around the middle of the axle: they turn as it rolls.</summary>
        private static void BusWheels(PropKit kit)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float outer = (BusSide + .04f) * side;
                kit[Rubber].Cylinder(new Vector3(outer - side * .3f, 0, 0), new Vector3(outer, 0, 0), BusWheel, BusWheel, 18);
                kit[Steel].Cylinder(new Vector3(outer, 0, 0), new Vector3(outer + side * .02f, 0, 0), .23f, .21f, 12);
                for (int i = 0; i < 5; i++)
                {
                    Quaternion turn = Quaternion.Euler(i * 72f, 0, 0);
                    kit[DarkMetal].Box(new Vector3(outer + side * .025f, 0, 0) + turn * Vector3.up * .13f, new Vector3(.02f, .045f, .045f), turn);
                }
            }
        }

        // ------------------------------------------------------------------ after dark

        // Strengths: over .65 a lamp's code is how strongly it burns (AfterfallLampLight).
        private static Color Shine(float r, float g, float b) => new Color(r, g, b, BusSaloon.Code);

        private static Color Shine(System.Numerics.Vector3 light) => Shine(light.X, light.Y, light.Z);

        private static Color Glare(System.Numerics.Vector4 light) => new Color(light.X, light.Y, light.Z, light.W);

        /// <summary>A flat sheet of light whose colour runs from its lower edge to its upper one. The corners go round it from below.</summary>
        private static void Sheet(MeshBuilder m, Vector3 outward, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color low, Color high)
        {
            int i = m.Vertex(a, outward, low);
            m.Vertex(b, outward, low);
            m.Vertex(c, outward, high);
            m.Vertex(d, outward, high);
            bool outside = Vector3.Dot(Vector3.Cross(b - a, c - a), outward) > 0f;
            m.Triangle(i, outside ? i + 1 : i + 2, outside ? i + 2 : i + 1);
            m.Triangle(i, outside ? i + 2 : i + 3, outside ? i + 3 : i + 2);
        }

        /// <summary>A sheet across the front or the back of the bus, <paramref name="proud"/> metres before the glass.</summary>
        private static void EndSheet(MeshBuilder m, int end, float x0, float x1, float y0, float y1, float proud, Color low, Color high)
        {
            float z = (BusEnd + .014f + proud) * end;
            Sheet(m, Vector3.forward * end, new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z), low, high);
        }

        /// <summary>The lenses that burn after dark and the saloon with its lamps on, seen through the windows (CityLights.CarLamp).</summary>
        internal static Mesh BusLit() => MeshFactory.Cached("bus lit", () =>
        {
            var m = new MeshBuilder();
            Color wall = Shine(BusSaloon.Wall), ceiling = Shine(BusSaloon.Ceiling), seat = Shine(BusSaloon.SeatLow), head = Shine(BusSaloon.SeatHigh), edge = Shine(BusSaloon.SeatEdge);
            Color tail = Shine(BusSaloon.Tail), marker = Shine(BusSaloon.Marker);
            for (int side = -1; side <= 1; side += 2)
                foreach (Vector2 pane in side < 0 ? BusLeft : BusRight)
                    foreach (BusSaloon.Sheet s in BusSaloon.Window(pane.x + .035f, pane.y - .035f))
                    {
                        float x = (BusSide + .038f + .004f * s.Layer) * side;
                        Sheet(m, Vector3.right * side, new Vector3(x, s.Foot, s.A), new Vector3(x, s.Foot, s.B), new Vector3(x, s.Top, s.D), new Vector3(x, s.Top, s.C), Shine(s.Low), Shine(s.High));
                    }
            for (int s = -1; s <= 1; s += 2)
            {
                float z = BusDoor + s * BusDoorHalf * .5f, half = BusDoorHalf * .5f - .06f;
                Color step = Shine(BusSaloon.Step);
                float x = BusSide + .06f;
                Sheet(m, Vector3.right, new Vector3(x, .86f, z - half), new Vector3(x, .86f, z + half), new Vector3(x, 2.4f, z + half), new Vector3(x, 2.4f, z - half), step, ceiling);
            }
            // The driver keeps it darker behind the windscreen, and is seen through it before the back of the seat.
            EndSheet(m, 1, -.98f, .98f, 1.56f, 2.5f, 0f, Shine(BusSaloon.FrontLow), Shine(BusSaloon.FrontHigh));
            EndSheet(m, 1, -BusSaloon.Driver - .23f, -BusSaloon.Driver + .23f, 1.56f, 1.9f, .004f, seat, seat);
            MeshFactory.BusDriver(m, true);
            EndSheet(m, -1, -.98f, .98f, 1.56f, 2.5f, 0f, wall, ceiling);
            for (int i = 0; i < 4; i++)
            {
                EndSheet(m, -1, -.86f + i * .46f, -.52f + i * .46f, 1.56f, 1.9f, .004f, seat, head);
                EndSheet(m, -1, -.86f + i * .46f, -.52f + i * .46f, 1.9f, 1.915f, .004f, edge, edge);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Color lens = Shine(1f, .92f, .78f);
                EndSheet(m, 1, .75f * s - .16f, .75f * s + .16f, BusLamps - .07f, BusLamps + .07f, .04f, lens, lens);
                EndSheet(m, -1, .75f * s - .16f, .75f * s + .16f, BusLamps - .07f, BusLamps + .07f, .04f, tail, tail);
                // Marker lamps at the corners of the roof.
                EndSheet(m, 1, .98f * s - .05f, .98f * s + .05f, 2.8f, 2.84f, .004f, marker, marker);
                EndSheet(m, -1, .98f * s - .05f, .98f * s + .05f, 2.8f, 2.84f, .004f, tail, tail);
            }
            return m.Build("bus lit");
        });

        /// <summary>The light of its headlights on the road ahead, which gives way to a real one near the camera (CityLights.CarGlow).</summary>
        internal static Mesh BusBeam() => MeshFactory.Cached("bus beam", () =>
        {
            var m = new MeshBuilder { Color = new Color(1f, .92f, .78f, .9f) };
            m.LightPool(new Vector3(0f, .06f, BusEnd + 8f), Vector3.forward * 8.5f, Vector3.right * 3.3f);
            return m.Build("bus beam");
        });

        /// <summary>The glare of its lamps, and what the saloon throws on the road and on the kerb at the door.</summary>
        internal static Mesh BusGlow() => MeshFactory.Cached("bus glow", () =>
        {
            var m = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
            {
                m.Color = Glare(BusSaloon.HeadGlare);
                m.Halo(new Vector3(.75f * s, BusLamps, BusEnd + .1f), Vector3.forward, BusSaloon.HeadGlareSize);
                m.Color = Glare(BusSaloon.TailGlare);
                m.Halo(new Vector3(.75f * s, BusLamps, -BusEnd - .1f), Vector3.back, BusSaloon.TailGlareSize);
                m.Color = new Color(.3f, .23f, .14f, .8f);
                m.LightBand(new Vector3(BusSaloon.SpillAside * s, .06f, 0f), Vector3.forward * BusSaloon.SpillHalf, Vector3.right * BusSaloon.SpillWide);
            }
            return m.Build("bus glow");
        });

        /// <summary>The brake lamps: a lens that burns by day as well, and its glare after dark.</summary>
        internal static Mesh BusBrakes() => MeshFactory.Cached("bus brakes", () =>
        {
            var m = new MeshBuilder();
            for (int s = -1; s <= 1; s += 2)
                EndSheet(m, -1, .75f * s - .17f, .75f * s + .17f, BusLamps - .08f, BusLamps + .08f, .044f, Color.white, Color.white);
            EndSheet(m, -1, -.2f, .2f, BusThird - .025f, BusThird + .025f, .004f, Color.white, Color.white);
            return m.Build("bus brakes");
        });

        internal static Mesh BusBrakeGlow() => MeshFactory.Cached("bus brake glow", () =>
        {
            var m = new MeshBuilder { Color = Glare(BusSaloon.BrakeGlare) };
            for (int s = -1; s <= 1; s += 2) m.Halo(new Vector3(.75f * s, BusLamps, -BusEnd - .12f), Vector3.back, BusSaloon.BrakeGlareSize);
            m.Color = new Color(1f, .07f, .03f, .95f);
            m.LightPool(new Vector3(0f, .06f, -BusEnd - 1.6f), Vector3.back * 2.2f, Vector3.right * 1.6f);
            return m.Build("bus brake glow");
        });

        /// <summary>Where it goes, on the boards at the front, at the back and beside the door.</summary>
        internal static Mesh BusSign(string to) => MeshFactory.Cached("bus sign:" + to, () =>
        {
            var m = new MeshBuilder { Color = new Color(1f, .62f, .12f, .9f) };
            string name = to.ToUpperInvariant();
            Lettering(m, name, new Vector3(0, 2.7f, BusEnd + .03f), Vector3.forward, BusSaloon.SignCap, 1.6f);
            Lettering(m, name, new Vector3(0, 2.7f, -BusEnd - .03f), Vector3.back, BusSaloon.SignCap, 1.6f);
            Lettering(m, name, new Vector3(BusSide + .03f, 2.7f, BusDoor), Vector3.right, BusSaloon.SignCap, BusSaloon.DoorSign);
            return m.Build("bus sign");
        });

        /// <summary>Where the headlights shine from, in the frame of the bus.</summary>
        internal static readonly Vector3 BusHeadlight = new Vector3(0, BusLamps, BusEnd + .1f);
    }

    /// <summary>What a service bus shows while it runs: its lamps, the lit saloon, the brake lamps, where it goes, and wheels that turn.</summary>
    internal sealed class BusLights : IHeadlamps
    {
        private static Material _spill;

        /// <summary>Glare and light on the road that no real lamp takes over near the camera, unlike a headlight's.</summary>
        private static Material Spill
        {
            get
            {
                if (_spill != null) return _spill;
                _spill = new Material(CityLights.CarGlow) { name = "bus glow" };
                _spill.SetVector("_Near", new Vector4(.01f, .02f, 1f, 0f));
                // Only street lamps are drawn on the sea.
                _spill.SetShaderPassEnabled("UniversalForward", false);
                return _spill;
            }
        }

        private readonly Transform _root;
        private readonly Transform[] _axles = new Transform[2];
        private readonly GameObject _lit, _beam, _glow, _brakes, _brakeGlow, _sign, _driver;
        private readonly MeshFilter _name;
        private string _to;
        private float _turned;

        internal BusLights(Transform root)
        {
            _root = root;
            GameObject Part(string name, Mesh mesh, Material material)
            {
                GameObject part = Shapes.Mesh(root, name, mesh, material, Vector3.zero, null, false);
                part.layer = root.gameObject.layer;
                part.SetActive(false);
                return part;
            }
            _lit = Part("Lit", PropBuilder.BusLit(), CityLights.CarLamp);
            _beam = Part("Beam", PropBuilder.BusBeam(), CityLights.CarGlow);
            _glow = Part("Glow", PropBuilder.BusGlow(), Spill);
            _brakes = Part("Brakes", PropBuilder.BusBrakes(), SignalLenses.Of(SignalColours.Brake));
            _brakeGlow = Part("Brake glow", PropBuilder.BusBrakeGlow(), Spill);
            _sign = Part("Sign", null, CityLights.CarLamp);
            _name = _sign.GetComponent<MeshFilter>();
            // After dark they are drawn with the saloon.
            _driver = Part("Driver", MeshFactory.BusDriver(), MaterialLibrary.Surface(Surface.Fabric, Color.white));
            for (int i = 0; i < 2; i++) _axles[i] = root.Find(i == 0 ? "Front axle" : "Back axle");
        }

        public Transform Root => _root;

        public Vector3 Headlight => PropBuilder.BusHeadlight;

        public float Glare { get; set; } = 1f;

        /// <summary>Whether its headlights burn.</summary>
        internal bool Lit { get; private set; }

        /// <summary>Whether its brake lamps burn (the tour).</summary>
        internal bool Braking => _brakes.activeSelf;

        /// <summary>Whether somebody is seen at its wheel (the tour).</summary>
        internal bool Manned => _lit.activeSelf || _driver.activeSelf;

        /// <param name="runs">False once its line has ended: everything is off, and nobody sits in it.</param>
        /// <param name="to">The stop it goes to.</param>
        /// <param name="metres">How far it has rolled since the last frame, backwards below 0.</param>
        internal void Show(bool runs, bool braking, string to, float metres)
        {
            Lit = runs && CityLights.Night > .02f;
            Set(_lit, Lit);
            Set(_beam, Lit);
            Set(_glow, Lit);
            Set(_brakes, runs && braking);
            Set(_brakeGlow, Lit && braking);
            Set(_sign, runs);
            Set(_driver, runs && !Lit);
            if (runs && _to != to)
            {
                _to = to;
                _name.sharedMesh = PropBuilder.BusSign(to);
            }
            if (Mathf.Abs(metres) < .0001f || Mathf.Abs(metres) > 5f) return;
            _turned = (_turned + metres / PropBuilder.BusWheel * Mathf.Rad2Deg) % 360f;
            foreach (Transform axle in _axles)
                if (axle != null) axle.localRotation = Quaternion.Euler(_turned, 0f, 0f);
        }

        private static void Set(GameObject part, bool on)
        {
            if (part.activeSelf != on) part.SetActive(on);
        }
    }
}
