using UnityEngine;

namespace Afterfall.Presentation
{
    public static partial class MeshFactory
    {
        // The body of the bus as PropBuilder.Bus builds it: half its width and length, and its row of side windows.
        private const float BusSide = 1.13f, BusEnd = 3.65f, BusPane = 1.16f, BusSill = 1.6f;
        private const int BusPanes = 6;

        private static float BusPaneAt(int pane) => -BusEnd + .17f + BusPane * (pane + .5f);

        /// <summary>The lit lenses of its headlamps by day.</summary>
        internal static Mesh BusLenses() => Cached("bus:lens", () =>
        {
            var b = new MeshBuilder();
            for (int side = -1; side <= 1; side += 2) b.Box(new Vector3(side * .75f, .96f, BusEnd + .045f), new Vector3(.31f, .13f, .02f), null, .008f);
            return b.Build("bus lenses");
        });

        /// <summary>The indicators of one side, front and back.</summary>
        internal static Mesh BusBlinkers(int side) => Cached("bus:blink:" + side, () =>
        {
            var b = new MeshBuilder();
            for (int end = -1; end <= 1; end += 2) b.Box(new Vector3(side * 1f, .96f, end * (BusEnd + .03f)), new Vector3(.12f, .11f, .05f), null, .01f);
            return b.Build("bus blinkers");
        });

        /// <summary>
        /// Those who got on, as they are seen through the panes: head and shoulders at the windows, and the driver at the wheel on the
        /// left. On the right the door and the pane before it take the place of two. <paramref name="lit"/>: as the lamps of the saloon
        /// show them after dark (for CityLights.CarLamp).
        /// </summary>
        internal static Mesh BusPassengers(bool lit = false) => Cached("bus:people:" + lit, () =>
        {
            var b = new MeshBuilder();
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < BusPanes; i++)
                {
                    bool wheel = i == BusPanes - 1;
                    if (side > 0 && i > 2) continue;
                    int look = i * 2 + (side > 0 ? 1 : 0);
                    if (look % 5 == 3) continue; // an empty seat
                    float z = BusPaneAt(i) + (wheel ? .1f : (Art.TextureSynth.Hash01(look, 1, 7) - .5f) * .3f), size = .94f + .1f * Art.TextureSynth.Hash01(look, 2, 7);
                    Passenger(b, side, z, size, look, lit);
                }
            return b.Build("bus passengers");
        });

        private static readonly Color[] PassengerCoats =
        {
            Sculpt.Lin(.16f, .19f, .25f), Sculpt.Lin(.25f, .2f, .15f), Sculpt.Lin(.2f, .24f, .18f), Sculpt.Lin(.3f, .16f, .14f), Sculpt.Lin(.22f, .22f, .23f)
        };

        private static void Passenger(MeshBuilder b, int side, float z, float size, int look, bool lit)
        {
            Color coat = PassengerCoats[look % PassengerCoats.Length], skin = look % 3 == 0 ? Sculpt.Lin(.26f, .17f, .12f) : Sculpt.Lin(.44f, .32f, .25f), hair = Sculpt.Lin(.09f, .07f, .06f);
            if (lit)
            {
                Color Under(Color c) => new Color(c.r * Art.BusSaloon.OnPeople, c.g * Art.BusSaloon.OnPeople * .92f, c.b * Art.BusSaloon.OnPeople * .8f, Art.BusSaloon.Code);
                coat = Under(coat);
                skin = Under(skin);
                hair = Under(hair);
            }
            // Before the lit saloon with the backs of its seats (PropBuilder.BusLit).
            float x = side * (BusSide + .052f);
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
