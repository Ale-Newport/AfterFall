using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        private const int Motifs = 5;

        private static readonly Color Ink = new Color(.09f, .16f, .18f), Sun = new Color(.92f, .67f, .32f), Sail = new Color(.8f, .78f, .61f), Rust = new Color(.52f, .16f, .09f);

        /// <summary>What a framed print shows, flat shapes in front of its ground: the coast, flowers, discs, a lighthouse or a street.</summary>
        private static void Print(MeshBuilder m, int motif, bool mirrored, System.Func<float, float, float, Vector3> at)
        {
            // In metres from the middle of the picture, 0.388 wide and 0.536 high; layer by layer towards the room.
            void Bar(Color c, float a0, float b0, float a1, float b1, float v)
            {
                m.Color = c;
                m.Quad(at(a0, b0, v), at(a1, b0, v), at(a1, b1, v), at(a0, b1, v));
            }
            void Peak(Color c, float a0, float a1, float b, float a, float top, float v)
            {
                m.Color = c;
                m.Tri(at(a0, b, v), at(a1, b, v), at(a, top, v));
            }
            void Disc(Color c, float a, float b, float radius, float v)
            {
                m.Color = c;
                m.Cylinder(at(a, b, v - .003f), at(a, b, v), radius, radius, 14);
            }
            float way = mirrored ? -1f : 1f;
            switch (motif)
            {
                case 0:
                    Disc(Sun, way * -.076f, .144f, .052f, .078f);
                    Peak(Ink, -.19f, .19f, -.062f, way * .095f, .096f, .084f);
                    Peak(Sail, -.051f, .006f, -.184f, .006f, -.096f, .088f);
                    break;
                case 1:
                    Bar(Ink, -.194f, -.268f, .194f, -.17f, .082f);
                    for (int i = -1; i <= 1; i++)
                    {
                        float a = i * .078f, top = .1f + (i == 0 ? .075f : i * way * .025f);
                        m.Color = new Color(.12f, .22f, .1f);
                        m.Quad(at(-.005f, -.06f, .082f), at(.005f, -.06f, .082f), at(a + .005f, top, .082f), at(a - .005f, top, .082f));
                        Disc(i == 0 ? Sun : Rust, a, top, .05f, .086f);
                        Disc(Sail, a, top, .018f, .089f);
                    }
                    Bar(Sail, -.045f, -.205f, .045f, -.05f, .087f);
                    break;
                case 2:
                    Disc(Rust, way * -.055f, .09f, .105f, .08f);
                    Disc(Sun, way * .06f, -.02f, .085f, .084f);
                    Disc(Ink, way * -.03f, -.135f, .06f, .088f);
                    Bar(Sail, -.15f, -.232f, .15f, -.222f, .082f);
                    break;
                case 3:
                    Bar(Ink, -.194f, -.268f, .194f, -.13f, .08f);
                    m.Color = Sun;
                    m.Tri(way > 0f ? at(-.028f, .127f, .078f) : at(.194f, .06f, .078f), way > 0f ? at(-.194f, .19f, .078f) : at(.194f, .19f, .078f), way > 0f ? at(-.194f, .06f, .078f) : at(.028f, .127f, .078f));
                    Peak(Rust, -.13f, .13f, -.16f, way * .02f, -.09f, .083f);
                    m.Color = Sail;
                    m.Quad(at(-.042f, -.13f, .086f), at(.042f, -.13f, .086f), at(.026f, .1f, .086f), at(-.026f, .1f, .086f));
                    for (int i = 0; i < 2; i++) Bar(Rust, -.036f + i * .005f, -.07f + i * .09f, .036f - i * .005f, -.03f + i * .09f, .089f);
                    Bar(Ink, -.022f, .1f, .022f, .152f, .086f);
                    Peak(Rust, -.034f, .034f, .152f, 0f, .19f, .086f);
                    break;
                default:
                    Bar(Ink, -.194f, -.268f, .194f, -.19f, .08f);
                    for (int i = -1; i <= 1; i++)
                    {
                        float a = i * .118f, eaves = .02f + .045f * ((i + 1) * 2 % 3) * way * .5f;
                        Color wall = i == 0 ? Sail : i == (mirrored ? 1 : -1) ? Rust : Sun;
                        Bar(wall, a - .054f, -.19f, a + .054f, eaves, .083f);
                        Peak(Ink, a - .06f, a + .06f, eaves, a, eaves + .085f, .083f);
                        for (int n = 0; n < 4; n++) Bar(Ink, a - .036f + n % 2 * .044f, -.055f - n / 2 * .075f, a - .008f + n % 2 * .044f, -.015f - n / 2 * .075f, .087f);
                    }
                    break;
            }
        }
    }
}
