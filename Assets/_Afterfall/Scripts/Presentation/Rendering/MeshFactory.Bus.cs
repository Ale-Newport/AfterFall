using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class MeshFactory
    {
        // The body of the bus as PropBuilder.Coach builds it: half its width and length, and its row of side windows.
        private const float BusSide = 1.13f, BusEnd = 3.65f, BusPane = 1.16f, BusSill = 1.6f, BusHead = 2.54f;
        private const int BusPanes = 6, BusDoor = 4;

        private static float BusPaneAt(int pane) => -BusEnd + .17f + BusPane * (pane + .5f);

        /// <summary>The plates over both windscreens that say where it goes.</summary>
        internal static Mesh BusSign() => Cached("bus:sign", () =>
        {
            var b = new MeshBuilder { Color = Sculpt.Lin(.05f, .05f, .05f) };
            for (int end = -1; end <= 1; end += 2) b.Box(new Vector3(0f, 2.7f, end * (BusEnd + .035f)), new Vector3(1.78f, .27f, .05f), null, .01f);
            return b.Build("bus sign");
        });

        internal static Mesh BusSignLetters() => Cached("bus:letters", () =>
        {
            var b = new MeshBuilder();
            const string word = "EVACUATION";
            for (int end = -1; end <= 1; end += 2)
                PlanBuilder.Lettering(b, word, new Vector3(0f, 2.7f, end * (BusEnd + .064f)), Vector3.forward * end, Art.SignLetters.Fit(word, 1.6f, .17f), Color.white);
            return b.Build("bus letters");
        });

        /// <summary>The lit lenses of its lamps: the two at the front or the two at the back.</summary>
        internal static Mesh BusLenses(bool front) => Cached("bus:lens:" + front, () =>
        {
            var b = new MeshBuilder();
            float z = front ? BusEnd + .045f : -BusEnd - .045f;
            for (int side = -1; side <= 1; side += 2) b.Box(new Vector3(side * .75f, .96f, z), new Vector3(.31f, .13f, .02f), null, .008f);
            return b.Build("bus lenses");
        });

        /// <summary>The indicators of one side, front and back.</summary>
        internal static Mesh BusBlinkers(int side) => Cached("bus:blink:" + side, () =>
        {
            var b = new MeshBuilder();
            for (int end = -1; end <= 1; end += 2) b.Box(new Vector3(side * 1f, .96f, end * (BusEnd + .03f)), new Vector3(.12f, .11f, .05f), null, .01f);
            return b.Build("bus blinkers");
        });

        /// <summary>The glare of its lamps and their light on the street, as for the cars of the traffic.</summary>
        internal static Mesh BusGlow() => Cached("bus:glow", () =>
        {
            var b = new MeshBuilder();
            for (int side = -1; side <= 1; side += 2)
            {
                b.Color = new Color(1f, .92f, .78f, .9f);
                b.Halo(new Vector3(side * .75f, .96f, BusEnd + .1f), Vector3.forward, .55f);
                b.Color = new Color(1f, .06f, .03f, .42f);
                b.Halo(new Vector3(side * .75f, .96f, -BusEnd - .1f), Vector3.back, .32f);
            }
            b.Color = new Color(1f, .92f, .78f, .9f);
            b.LightPool(new Vector3(0f, .06f, BusEnd + 8f), Vector3.forward * 8.5f, Vector3.right * 3.1f);
            return b.Build("bus glow");
        });

        /// <summary>The side windows with the lamps on inside, laid over the dark panes.</summary>
        internal static Mesh BusCabin(int door) => Cached("bus:cabin:" + door, () =>
        {
            var b = new MeshBuilder();
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < BusPanes; i++)
                {
                    bool leaf = side == door && i == BusDoor;
                    float low = leaf ? .92f : BusSill, x = side * (leaf ? 1.186f : BusSide + .03f), half = BusPane * .5f - (leaf ? .09f : .08f), z = BusPaneAt(i);
                    var normal = new Vector3(side, 0f, 0f);
                    int first = b.VertexCount;
                    // Brighter under the lamps along the ceiling.
                    var dim = new Color(.11f, .1f, .07f);
                    var lit = new Color(.27f, .24f, .18f);
                    b.Vertex(new Vector3(x, low, z - half), normal, dim);
                    b.Vertex(new Vector3(x, low, z + half), normal, dim);
                    b.Vertex(new Vector3(x, BusHead, z + half), normal, lit);
                    b.Vertex(new Vector3(x, BusHead, z - half), normal, lit);
                    Facing(b, first, first + 1, first + 2, side < 0);
                    Facing(b, first, first + 2, first + 3, side < 0);
                }
            return b.Build("bus cabin");
        });

        /// <summary>
        /// Those who got on, as they are seen through the panes: head and shoulders at the windows, four on either side, and the
        /// driver at the wheel on the left.
        /// </summary>
        internal static Mesh BusPassengers(int door) => Cached("bus:people:" + door, () =>
        {
            var b = new MeshBuilder();
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < BusPanes; i++)
                {
                    if (i == BusDoor && side == door) continue;
                    bool wheel = i == BusPanes - 1;
                    if (wheel && side > 0) continue;
                    int look = i * 2 + (side > 0 ? 1 : 0);
                    if (look % 5 == 3) continue; // an empty seat
                    float z = BusPaneAt(i) + (wheel ? .1f : (Art.TextureSynth.Hash01(look, 1, 7) - .5f) * .3f), size = .94f + .1f * Art.TextureSynth.Hash01(look, 2, 7);
                    Passenger(b, side, z, size, look);
                }
            return b.Build("bus passengers");
        });

        private static readonly Color[] PassengerCoats =
        {
            Sculpt.Lin(.16f, .19f, .25f), Sculpt.Lin(.25f, .2f, .15f), Sculpt.Lin(.2f, .24f, .18f), Sculpt.Lin(.3f, .16f, .14f), Sculpt.Lin(.22f, .22f, .23f)
        };

        private static void Passenger(MeshBuilder b, int side, float z, float size, int look)
        {
            Color coat = PassengerCoats[look % PassengerCoats.Length], skin = look % 3 == 0 ? Sculpt.Lin(.26f, .17f, .12f) : Sculpt.Lin(.44f, .32f, .25f), hair = Sculpt.Lin(.09f, .07f, .06f);
            float x = side * (BusSide + .034f);
            Vector3 At(float along, float up, float off) => new Vector3(x + side * off, BusSill + .02f + up * size, z + along * size);
            // The shoulders: from the sill up to the neck.
            Fan(b, side, coat, At(0f, .1f, 0f), new[]
            {
                At(-.25f, 0f, 0f), At(.25f, 0f, 0f), At(.24f, .16f, 0f), At(.17f, .25f, 0f), At(.06f, .3f, 0f), At(-.06f, .3f, 0f), At(-.17f, .25f, 0f), At(-.24f, .16f, 0f)
            });
            Oval(b, side, skin, At(0f, .42f, .002f), .088f * size, .125f * size, 0f, 360f);
            Oval(b, side, hair, At(-.006f, .455f, .004f), .098f * size, .108f * size, -20f, 200f);
        }

        private static void Oval(MeshBuilder b, int side, Color color, Vector3 middle, float along, float up, float from, float to)
        {
            const int steps = 14;
            var rim = new Vector3[steps];
            for (int i = 0; i < steps; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(from, to, (float)i / (to - from >= 360f ? steps : steps - 1));
                rim[i] = middle + new Vector3(0f, Mathf.Sin(a) * up, Mathf.Cos(a) * along);
            }
            Fan(b, side, color, middle, rim);
        }

        private static void Fan(MeshBuilder b, int side, Color color, Vector3 middle, Vector3[] rim)
        {
            var normal = new Vector3(side, 0f, 0f);
            int hub = b.Vertex(middle, normal, color), first = b.VertexCount;
            foreach (Vector3 p in rim) b.Vertex(p, normal, color);
            for (int i = 0; i < rim.Length; i++) Facing(b, hub, first + i, first + (i + 1) % rim.Length, Turns(middle, rim[i], rim[(i + 1) % rim.Length]) > 0f == side > 0);
        }

        private static float Turns(Vector3 a, Vector3 b, Vector3 c) => Vector3.Cross(b - a, c - a).x;

        private static void Facing(MeshBuilder b, int p, int q, int r, bool asGiven)
        {
            if (asGiven) b.Triangle(p, q, r);
            else b.Triangle(p, r, q);
        }
    }
}
