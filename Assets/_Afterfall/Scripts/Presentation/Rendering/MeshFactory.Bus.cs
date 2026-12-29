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
            for (int end = -1; end <= 1; end += 2)
            {
                System.Numerics.Vector2 at = end > 0 ? Art.BusSaloon.Indicator : Art.BusSaloon.IndicatorBehind;
                b.Box(new Vector3(side * at.X, at.Y, end * (BusEnd + .03f)), new Vector3(.12f, .11f, .05f), null, .01f);
            }
            return b.Build("bus blinkers");
        });

        /// <summary>
        /// Those who got on, as they are seen through the panes: head and shoulders at the windows. The first pane on the left is the
        /// driver's (<see cref="BusDriver()"/>), and on the right the door and the pane before it take the place of two.
        /// <paramref name="lit"/>: as the lamps of the saloon show them after dark (for CityLights.CarLamp).
        /// </summary>
        internal static Mesh BusPassengers(bool lit = false) => Cached("bus:people:" + lit, () =>
        {
            var b = new MeshBuilder();
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < (side > 0 ? 3 : BusPanes - 1); i++)
                {
                    int look = i * 2 + (side > 0 ? 1 : 0);
                    if (look % 5 == 3) continue; // an empty seat
                    float z = BusPaneAt(i) + (Art.TextureSynth.Hash01(look, 1, 7) - .5f) * .3f, size = .94f + .1f * Art.TextureSynth.Hash01(look, 2, 7);
                    Passenger(b, side, z, size, look, lit);
                }
            return b.Build("bus passengers");
        });

        /// <summary>Whoever drives it, by day: at the wheel on the left, through the pane beside it and through the windscreen.</summary>
        internal static Mesh BusDriver() => Cached("bus:driver", () =>
        {
            var b = new MeshBuilder();
            BusDriver(b, false);
            return b.Build("bus driver");
        });

        /// <summary>The same in a mesh of others. <paramref name="lit"/>: from the side in the light of the saloon, from before in the little of it that gets there.</summary>
        internal static void BusDriver(MeshBuilder b, bool lit)
        {
            const float size = .98f;
            const int look = 10;
            Passenger(b, -1, BusPaneAt(BusPanes - 1) + .1f, size, look, lit);
            var ahead = new Vector3(-Art.BusSaloon.Driver, BusSill + .02f, BusEnd + .022f);
            Vector3 At(float right, float up, float off) => ahead + new Vector3(right * size, up * size, off);
            Color Shade(Color c) => lit ? Under(c, Art.BusSaloon.OnDriver) : c;
            // The windscreen reaches lower than the panes.
            Shoulders(b, Vector3.forward, Shade(PassengerCoats[look % PassengerCoats.Length]), At, -.09f);
            // The collar, and hair around the face.
            Fan(b, Vector3.forward, Shade(Sculpt.Lin(.55f, .58f, .62f)), At(0f, .27f, .002f), new[] { At(-.055f, .3f, .002f), At(0f, .17f, .002f), At(.055f, .3f, .002f), At(0f, .32f, .002f) });
            Oval(b, Vector3.forward, Shade(PassengerHair), At(0f, .45f, .002f), .096f * size, .108f * size, 0f, 360f);
            Oval(b, Vector3.forward, Shade(PassengerSkin(look)), At(0f, .405f, .004f), .079f * size, .112f * size, 0f, 360f);
        }

        private static readonly Color[] PassengerCoats =
        {
            Sculpt.Lin(.16f, .19f, .25f), Sculpt.Lin(.25f, .2f, .15f), Sculpt.Lin(.2f, .24f, .18f), Sculpt.Lin(.3f, .16f, .14f), Sculpt.Lin(.22f, .22f, .23f)
        };

        private static readonly Color PassengerHair = Sculpt.Lin(.09f, .07f, .06f);

        private static Color PassengerSkin(int look) => look % 3 == 0 ? Sculpt.Lin(.26f, .17f, .12f) : Sculpt.Lin(.44f, .32f, .25f);

        // What the warm lamps in there show of a colour.
        private static Color Under(Color c, float light) => new Color(c.r * light, c.g * light * .92f, c.b * light * .8f, Art.BusSaloon.Code);

        private static void Passenger(MeshBuilder b, int side, float z, float size, int look, bool lit)
        {
            // Before the lit saloon with the backs of its seats (PropBuilder.BusLit).
            float x = side * (BusSide + .052f);
            var outward = new Vector3(side, 0f, 0f);
            Vector3 At(float along, float up, float off) => new Vector3(x + side * off, BusSill + .02f + up * size, z + along * size);
            Color Shade(Color c) => lit ? Under(c, Art.BusSaloon.OnPeople) : c;
            Shoulders(b, outward, Shade(PassengerCoats[look % PassengerCoats.Length]), At);
            Oval(b, outward, Shade(PassengerSkin(look)), At(0f, .42f, .002f), .088f * size, .125f * size, 0f, 360f);
            Oval(b, outward, Shade(PassengerHair), At(-.006f, .455f, .004f), .098f * size, .108f * size, -20f, 200f);
        }

        // From the sill, or from the foot of the glass, up to the neck.
        private static void Shoulders(MeshBuilder b, Vector3 outward, Color coat, System.Func<float, float, float, Vector3> at, float foot = 0f) => Fan(b, outward, coat, at(0f, .1f, 0f), new[]
        {
            at(-.25f, foot, 0f), at(.25f, foot, 0f), at(.24f, .16f, 0f), at(.17f, .25f, 0f), at(.06f, .3f, 0f), at(-.06f, .3f, 0f), at(-.17f, .25f, 0f), at(-.24f, .16f, 0f)
        });

        private static void Oval(MeshBuilder b, Vector3 outward, Color color, Vector3 middle, float along, float up, float from, float to)
        {
            const int steps = 14;
            var rim = new Vector3[steps];
            // Along the bus on its sides, across it at its front.
            Vector3 way = outward.x != 0f ? Vector3.forward : Vector3.right;
            for (int i = 0; i < steps; i++)
            {
                float a = Mathf.Deg2Rad * Mathf.Lerp(from, to, (float)i / (to - from >= 360f ? steps : steps - 1));
                rim[i] = middle + Vector3.up * (Mathf.Sin(a) * up) + way * (Mathf.Cos(a) * along);
            }
            Fan(b, outward, color, middle, rim);
        }

        private static void Fan(MeshBuilder b, Vector3 outward, Color color, Vector3 middle, Vector3[] rim)
        {
            int hub = b.Vertex(middle, outward, color), first = b.VertexCount;
            foreach (Vector3 p in rim) b.Vertex(p, outward, color);
            for (int i = 0; i < rim.Length; i++) Facing(b, hub, first + i, first + (i + 1) % rim.Length, Vector3.Dot(Vector3.Cross(rim[i] - middle, rim[(i + 1) % rim.Length] - middle), outward) > 0f);
        }

        private static void Facing(MeshBuilder b, int p, int q, int r, bool asGiven)
        {
            if (asGiven) b.Triangle(p, q, r);
            else b.Triangle(p, r, q);
        }
    }
}
