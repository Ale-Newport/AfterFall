using System;
using System.Collections.Generic;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Everything else people keep: toys and games, toiletries, smoking things, keys and locks, small instruments,
    /// ornaments, camping and fishing gear, traps. Colour 0 is the main material, 1 the secondary, 2 a detail.
    /// Sizes (P l, w, h, r) are in metres and default to the real object's.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterMisc()
        {
            const string g = "misc";
            Add(g, "ball", ItemPose.Upright, MatGrounded(MiscBall));
            Add(g, "teddy", ItemPose.Upright, MatGrounded(MiscTeddy));
            Add(g, "doll", ItemPose.Upright, MatGrounded(MiscDoll));
            Add(g, "dice", ItemPose.Upright, MatGrounded(MiscDice));
            Add(g, "chess_piece", ItemPose.Upright, MatGrounded(MiscChessPiece));
            Add(g, "rubber_duck", ItemPose.Upright, MatGrounded(MiscRubberDuck));
            Add(g, "toy_car", ItemPose.Upright, MatGrounded(MiscToyCar));
            Add(g, "toy_block", ItemPose.Upright, MatGrounded(MiscToyBlock));
            Add(g, "yarn", ItemPose.Upright, MatGrounded(MiscYarn));
            Add(g, "figurine", ItemPose.Upright, MatGrounded(MiscFigurine));
            Add(g, "candle", ItemPose.Upright, MatGrounded(MiscCandle));
            Add(g, "lighter", ItemPose.Upright, MatGrounded(MiscLighter));
            Add(g, "umbrella", ItemPose.Handled, MiscUmbrella);
            Add(g, "umbrella_open", ItemPose.Handled, (m, a) => MiscUmbrella(m, a, true));
            Add(g, "comb", ItemPose.Flat, MatGrounded(MiscComb));
            Add(g, "toothbrush", ItemPose.Flat, MatGrounded(MiscToothbrush));
            Add(g, "soap", ItemPose.Flat, MatGrounded(MiscSoap));
            Add(g, "sponge", ItemPose.Upright, MatGrounded(MiscSponge));
            Add(g, "towel", ItemPose.Flat, MatGrounded(MiscTowel));
            Add(g, "razor", ItemPose.Flat, MatGrounded(MiscRazor));
            Add(g, "lipstick", ItemPose.Upright, MatGrounded(MiscLipstick));
            Add(g, "hairbrush", ItemPose.Flat, MatGrounded(MiscHairbrush));
            Add(g, "mirror", ItemPose.Flat, MatGrounded(MiscMirror));
            Add(g, "cigar", ItemPose.Flat, MatGrounded(MiscCigar));
            Add(g, "smoking_pipe", ItemPose.Upright, MatGrounded(MiscSmokingPipe));
            Add(g, "cigarette_pack", ItemPose.Upright, MatGrounded(MiscCigarettePack));
            Add(g, "matches", ItemPose.Upright, MatGrounded(MiscMatches));
            Add(g, "key", ItemPose.Flat, MatGrounded(MiscKey));
            Add(g, "key_ring", ItemPose.Flat, MatGrounded(MiscKeyRing));
            Add(g, "coin", ItemPose.Flat, MatGrounded(MiscCoin));
            Add(g, "keychain", ItemPose.Flat, MatGrounded(MiscKeychain));
            Add(g, "whistle", ItemPose.Upright, MatGrounded(MiscWhistle));
            Add(g, "compass", ItemPose.Flat, MatGrounded(MiscCompass));
            Add(g, "binoculars", ItemPose.Upright, MatGrounded(MiscBinoculars));
            Add(g, "guitar", ItemPose.Flat, MatGrounded(MiscGuitar));
            Add(g, "harmonica", ItemPose.Upright, MatGrounded(MiscHarmonica));
            Add(g, "recorder", ItemPose.Flat, MatGrounded(MiscRecorder));
            Add(g, "pen", ItemPose.Flat, MatGrounded(MiscPen));
            Add(g, "pencil", ItemPose.Flat, MatGrounded(MiscPencil));
            Add(g, "marker", ItemPose.Flat, MatGrounded(MiscMarker));
            Add(g, "trophy", ItemPose.Upright, MatGrounded(MiscTrophy));
            Add(g, "vase", ItemPose.Upright, MatGrounded(MiscVase));
            Add(g, "picture_frame", ItemPose.Upright, MatGrounded(MiscPictureFrame));
            Add(g, "clock", ItemPose.Upright, MatGrounded(MiscClock));
            Add(g, "plant_pot", ItemPose.Upright, MatGrounded(MiscPlantPot));
            Add(g, "bell", ItemPose.Upright, MatGrounded(MiscBell));
            Add(g, "padlock", ItemPose.Upright, MatGrounded(MiscPadlock));
            Add(g, "handcuffs", ItemPose.Flat, MatGrounded(MiscHandcuffs));
            Add(g, "hanger", ItemPose.Flat, MatGrounded(MiscHanger));
            Add(g, "jewelry_box", ItemPose.Upright, MatGrounded(MiscJewelryBox));
            Add(g, "mousetrap", ItemPose.Flat, MatGrounded(MiscMousetrap));
            Add(g, "fishing_lure", ItemPose.Flat, MatGrounded(MiscFishingLure));
            Add(g, "hook", ItemPose.Flat, MatGrounded(MiscHook));
            Add(g, "net", ItemPose.Flat, MatGrounded(MiscNet));
            Add(g, "trap", ItemPose.Flat, MatGrounded(MiscTrap));
            Add(g, "sleeping_bag", ItemPose.Upright, MatGrounded(MiscSleepingBag));
            Add(g, "tent_bag", ItemPose.Upright, MatGrounded(MiscTentBag));
            Add(g, "flare", ItemPose.Handled, MiscFlare);
        }

        // ---------------------------------------------------------------- helpers

        /// <summary>A sphere coloured quad by quad (crisp gores, bands, caps): u runs around 0..1, v from the bottom 0..1.</summary>
        private static void MiscSphere(ItemMesh m, Xf xf, float r, int nu, int nv, Func<float, float, Rgba> colorAt)
        {
            P3 At(int i, int j)
            {
                float u = 2f * MathF.PI * i / nu, v = -MathF.PI / 2f + MathF.PI * j / nv;
                return new P3(MathF.Cos(v) * MathF.Cos(u), MathF.Sin(v), MathF.Cos(v) * MathF.Sin(u));
            }
            for (int j = 0; j < nv; j++)
                for (int i = 0; i < nu; i++)
                {
                    Rgba c = colorAt((i + 0.5f) / nu, (j + 0.5f) / nv);
                    P3 p0 = At(i, j), p1 = At(i + 1, j), p2 = At(i + 1, j + 1), p3 = At(i, j + 1);
                    int a = m.Vertex(xf.Point(p0 * r), xf.Normal(p0), c), b = m.Vertex(xf.Point(p1 * r), xf.Normal(p1), c);
                    int cc = m.Vertex(xf.Point(p2 * r), xf.Normal(p2), c), d = m.Vertex(xf.Point(p3 * r), xf.Normal(p3), c);
                    if (j == 0) m.Tri(a, cc, d);
                    else if (j == nv - 1) m.Tri(a, b, cc);
                    else m.Quad(a, b, cc, d);
                }
        }

        /// <summary>A polygon patch lying on a sphere of radius r around direction d (football panels).</summary>
        private static void MiscSpherePatch(ItemMesh m, Xf xf, float r, P3 d, float ang, int sides, float spin, Rgba c)
        {
            d = d.Normalized(P3.Up);
            Xf f = MatFrame(P3.Zero, d);
            P3 t = f.Dir(P3.Right), b = f.Dir(P3.Forward);
            int k = sides * 2;
            P3 Dir(float phi, float alpha) => d * MathF.Cos(alpha) + (t * MathF.Cos(phi) + b * MathF.Sin(phi)) * MathF.Sin(alpha);
            float rr = r * 1.004f;
            int centre = m.Vertex(xf.Point(d * rr), xf.Normal(d), c);
            int first = m.VertexCount;
            for (int ring = 1; ring <= 2; ring++)
                for (int i = 0; i < k; i++)
                {
                    float phi = spin + MathF.PI * i / sides, alpha = ang * (i % 2 == 0 ? 1f : MathF.Cos(MathF.PI / sides)) * ring * 0.5f;
                    P3 dd = Dir(phi, alpha);
                    m.Vertex(xf.Point(dd * rr), xf.Normal(dd), c);
                }
            for (int i = 0; i < k; i++)
            {
                int i1 = (i + 1) % k;
                m.Tri(centre, first + i, first + i1);
                m.Quad(first + i, first + k + i, first + k + i1, first + i1);
            }
        }

        /// <summary>A small disc on a surface at <paramref name="at"/> facing <paramref name="n"/> (pips, eyes, holes, studs).</summary>
        private static void MiscDot(ItemMesh m, Xf xf, P3 at, P3 n, float r, Rgba c, int segs = 8) =>
            Prim.Disc(m, xf * MatFrame(at, n), r, 0f, segs, P3.Up, c);

        // ---------------------------------------------------------------- toys and games

        /// <summary>
        /// A ball: P r (0.11 m), pattern (2: 0 plain, 1 seams like a tennis or baseball, 2 panels like a football, 3 striped gores
        /// like a beach ball). Colours: main, secondary (seams, panels, stripes), detail (third stripe colour).
        /// </summary>
        private static void MiscBall(ItemMesh m, ShapeArgs a)
        {
            float r = MatSize(a, "r", 0.11f, 0.01f, 0.6f);
            int pattern = (int)MatClamp(MathF.Round(a.P("pattern", 2f)), 0f, 3f);
            Rgba main = a.C(0, pattern == 1 ? "#D5DE48" : pattern == 2 ? "#F2F1EC" : pattern == 3 ? "#E0453A" : "#D8473B");
            Rgba second = a.C(1, pattern == 2 ? "#1E1E20" : "#F4F3EE"), detail = a.C(2, pattern == 3 ? "#2E6DB4" : "#C0392B");
            Xf at = Xf.Move(0f, r, 0f) * Xf.RotY(20f) * Xf.RotX(-15f);
            switch (pattern)
            {
                case 1:
                {
                    m.Surface = ItemSurface.Fabric;
                    Prim.Sphere(m, at, r, main, 22);
                    const float sa = 0.62f, sb = 0.38f;
                    const int N = 72;
                    var path = new P3[N + 1];
                    for (int i = 0; i <= N; i++)
                    {
                        float th = 2f * MathF.PI * i / N;
                        var p = new P3(sa * MathF.Cos(th) + sb * MathF.Cos(3f * th), sa * MathF.Sin(th) - sb * MathF.Sin(3f * th), 2f * MathF.Sqrt(sa * sb) * MathF.Sin(2f * th));
                        path[i] = p.Normalized(P3.Up) * (r * 1.003f);
                    }
                    m.Surface = ItemSurface.Plain;
                    Prim.Tube(m, at, path, new[] { r * 0.035f }, 5, second, false);
                    break;
                }
                case 2:
                {
                    m.Surface = ItemSurface.Plain;
                    Prim.Sphere(m, at, r, main, 24);
                    float phi = (1f + MathF.Sqrt(5f)) * 0.5f;
                    var ico = new List<P3>();
                    foreach (float s1 in new[] { -1f, 1f })
                        foreach (float s2 in new[] { -1f, 1f })
                        {
                            ico.Add(new P3(0f, s1, s2 * phi));
                            ico.Add(new P3(s1, s2 * phi, 0f));
                            ico.Add(new P3(s2 * phi, 0f, s1));
                        }
                    for (int i = 0; i < ico.Count; i++) MiscSpherePatch(m, at, r, ico[i], 0.35f, 5, i * 0.7f, second);
                    break;
                }
                case 3:
                    m.Surface = ItemSurface.Plain;
                    MiscSphere(m, at, r, 24, 12, (u, v) => v < 0.1f || v > 0.9f ? second : (int)(u * 6f) % 3 == 0 ? main : (int)(u * 6f) % 3 == 1 ? second : detail);
                    break;
                default:
                    m.Surface = ItemSurface.Rubber;
                    MiscSphere(m, at, r, 24, 12, (u, v) => Math.Abs(v - 0.5f) < 0.03f ? main.Darker(0.25f) : main);
                    break;
            }
        }

        /// <summary>A sitting teddy bear: P h (0.25 m). Colours: fur, muzzle and paw pads, nose and eyes.</summary>
        private static void MiscTeddy(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.25f, 0.03f, 1.5f) / 0.25f;
            Rgba fur = a.C(0, "#A5713F"), pad = a.C(1, "#DDBA8E"), nose = a.C(2, "#2A1C14");
            Xf at = Xf.RotY(24f) * Xf.Scale(s);
            m.Surface = ItemSurface.Knit;
            Prim.Ellipsoid(m, at * Xf.Move(0f, 0.075f, 0f), 0.06f, 0.07f, 0.052f, fur, 16);
            Prim.Ellipsoid(m, at * Xf.Move(0f, 0.072f, 0.032f), 0.038f, 0.045f, 0.024f, pad, 12);
            Prim.Sphere(m, at * Xf.Move(0f, 0.17f, 0.006f), 0.052f, fur, 16);
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim.Sphere(m, at * Xf.Move(sx * 0.04f, 0.213f, -0.002f), 0.019f, fur, 10);
                Prim.Ellipsoid(m, at * Xf.Move(sx * 0.04f, 0.213f, 0.009f), 0.012f, 0.012f, 0.008f, pad, 8);
                Prim.Ellipsoid(m, at * Xf.Move(sx * 0.064f, 0.092f, 0.018f) * Xf.RotZ(sx * 28f) * Xf.RotX(-35f), 0.019f, 0.042f, 0.02f, fur, 10);
                Prim.Ellipsoid(m, at * Xf.Move(sx * 0.036f, 0.026f, 0.048f), 0.024f, 0.023f, 0.043f, fur, 10);
                Prim.Ellipsoid(m, at * Xf.Move(sx * 0.036f, 0.028f, 0.089f), 0.017f, 0.018f, 0.005f, pad, 10);
            }
            Prim.Ellipsoid(m, at * Xf.Move(0f, 0.156f, 0.046f), 0.025f, 0.019f, 0.018f, pad, 10);
            m.Surface = ItemSurface.Plain;
            Prim.Ellipsoid(m, at * Xf.Move(0f, 0.164f, 0.063f), 0.01f, 0.007f, 0.006f, nose, 8);
            foreach (float sx in new[] { -1f, 1f }) Prim.Sphere(m, at * Xf.Move(sx * 0.021f, 0.184f, 0.045f), 0.0058f, nose, 8);
        }

        /// <summary>A standing doll in a dress: P h (0.3 m). Colours: dress, skin, hair.</summary>
        private static void MiscDoll(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.3f, 0.04f, 1.5f) / 0.3f;
            Rgba dress = a.C(0, "#C3466C"), skin = a.C(1, "#F0C8A4"), hair = a.C(2, "#6B3F22");
            Xf at = Xf.RotY(22f) * Xf.Scale(s);
            m.Surface = ItemSurface.Plain;
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim.Cylinder(m, at * Xf.Move(sx * 0.017f, 0.012f, 0f), 0.0105f, 0.1f, 10, skin);
                Prim.Ellipsoid(m, at * Xf.Move(sx * 0.017f, 0.01f, 0.006f), 0.012f, 0.009f, 0.019f, dress.Darker(0.55f), 10);
                Prim.Tube(m, at, new[] { new P3(sx * 0.034f, 0.215f, 0f), new P3(sx * 0.05f, 0.175f, 0.008f), new P3(sx * 0.055f, 0.135f, 0.016f) },
                    new[] { 0.0085f, 0.008f, 0.0075f }, 8, skin);
                Prim.Sphere(m, at * Xf.Move(sx * 0.055f, 0.13f, 0.017f), 0.0095f, skin, 8);
                Prim.Sphere(m, at * Xf.Move(sx * 0.034f, 0.214f, 0f), 0.0135f, dress, 10);
            }
            m.Surface = ItemSurface.Fabric;
            new Profile().At(0.0001f, 0.09f, dress).At(0.062f, 0.09f, dress).Crease(dress).At(0.058f, 0.105f, dress).At(0.036f, 0.16f, dress)
                .At(0.027f, 0.175f, dress).At(0.032f, 0.205f, dress).At(0.026f, 0.225f, dress).At(0.0001f, 0.228f, dress).Lathe(m, at, 18, false, false);
            Prim.Torus(m, at * Xf.Move(0f, 0.092f, 0f), 0.06f, 0.004f, 20, 4, Mix(dress, White, 0.7f));
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, at * Xf.Move(0f, 0.222f, 0f), 0.009f, 0.02f, 8, skin);
            Prim.Sphere(m, at * Xf.Move(0f, 0.27f, 0f), 0.038f, skin, 16);
            Prim.Ellipsoid(m, at * Xf.Move(0f, 0.279f, -0.007f), 0.041f, 0.04f, 0.04f, hair, 14);
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim.Sphere(m, at * Xf.Move(sx * 0.042f, 0.262f, -0.012f), 0.014f, hair, 8);
                Prim.Sphere(m, at * Xf.Move(sx * 0.014f, 0.272f, 0.035f), 0.0045f, Black, 6);
            }
            MiscDot(m, at, new P3(0f, 0.256f, 0.0372f), new P3(0f, -0.1f, 1f), 0.005f, new Rgba(0.82f, 0.36f, 0.38f), 8);
        }

        /// <summary>Pip offsets of a die face (in units of the pip spacing).</summary>
        private static (float u, float v)[] MiscPips(int face)
        {
            switch (face)
            {
                case 1: return new[] { (0f, 0f) };
                case 2: return new[] { (-1f, -1f), (1f, 1f) };
                case 3: return new[] { (-1f, -1f), (0f, 0f), (1f, 1f) };
                case 4: return new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) };
                case 5: return new[] { (-1f, -1f), (1f, -1f), (0f, 0f), (-1f, 1f), (1f, 1f) };
                default: return new[] { (-1f, -1f), (-1f, 0f), (-1f, 1f), (1f, -1f), (1f, 0f), (1f, 1f) };
            }
        }

        /// <summary>Dice with rounded edges and pips: P count (2, 1..8), w (0.016 m edge). Colours: body, pips, the single pip.</summary>
        private static void MiscDice(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 2);
            float s = MatSize(a, "w", 0.016f, 0.004f, 0.2f);
            Rgba body = a.C(0, "#F3F0E8"), pip = a.C(1, "#1C1C1E"), one = a.C(2, "#C0392B");
            var faces = new[] { (new P3(1, 0, 0), 3), (new P3(-1, 0, 0), 4), (new P3(0, 1, 0), 5), (new P3(0, -1, 0), 2), (new P3(0, 0, 1), 1), (new P3(0, 0, -1), 6) };
            for (int i = 0; i < n; i++)
            {
                float ang = i * 2.4f, d = i == 0 ? 0f : s * (1.1f + 0.25f * (i / 3));
                Xf at = Xf.Move(d * MathF.Cos(ang) + (n > 1 ? -s * 0.5f : 0f), 0f, d * MathF.Sin(ang)) * Xf.RotY(a.Rand(10 + i) * 50f - 10f + i * 25f)
                    * Xf.Move(0f, s * 0.5f, 0f) * (i % 2 == 1 ? Xf.RotX(90f) : i % 3 == 2 ? Xf.RotZ(90f) : Xf.Identity);
                m.Surface = ItemSurface.Plain;
                Prim.RoundBox(m, at, s, s, s, 0.35f, body, n <= 5 ? 14 : 12);
                foreach ((P3 n, int count) f in faces)
                {
                    Xf fr = at * MatFrame(f.n * (s * 0.5f + 0.0002f), f.n);
                    foreach ((float u, float v) p in MiscPips(f.count))
                        Prim.Disc(m, fr * Xf.Move(p.u * s * 0.26f, 0f, p.v * s * 0.26f), s * (f.count == 1 ? 0.15f : 0.085f), 0f, n <= 5 ? 8 : 6, P3.Up, f.count == 1 ? one : pip);
                }
            }
        }

        /// <summary>
        /// A chess piece: P piece (2: 0 pawn, 1 rook, 2 knight, 3 bishop, 4 queen, 5 king), r (0.018 m base radius).
        /// Colours: piece, felt pad, detail (cross, mitre cut, eye).
        /// </summary>
        private static void MiscChessPiece(ItemMesh m, ShapeArgs a)
        {
            int piece = (int)MatClamp(MathF.Round(a.P("piece", 2f)), 0f, 5f);
            float u = MatSize(a, "r", 0.018f, 0.004f, 0.2f);
            Rgba body = a.C(0, "#EDE5D2"), felt = a.C(1, "#2F6B3A"), detail = a.C(2, a.Art.Color(0, "#EDE5D2"));
            Rgba mark = detail.Darker(0.45f);
            m.Surface = ItemSurface.Fabric;
            Prim.Cylinder(m, Xf.Identity, u * 0.95f, u * 0.08f, 20, felt);
            m.Surface = ItemSurface.Plain;
            Xf at = Xf.Move(0f, u * 0.08f, 0f) * Xf.Scale(u);
            var p = new Profile().At(1f, 0f, body).At(1f, 0.18f, body).At(0.88f, 0.3f, body).At(0.62f, 0.42f, body);
            switch (piece)
            {
                case 0:
                    p.At(0.4f, 0.9f, body).At(0.62f, 1.02f, body).At(0.6f, 1.1f, body).At(0.3f, 1.2f, body).At(0.0001f, 1.3f, body).Lathe(m, at, 20, true, false);
                    Prim.Sphere(m, at * Xf.Move(0f, 1.62f, 0f), 0.46f, body, 16);
                    break;
                case 1:
                    p.At(0.55f, 0.6f, body).At(0.5f, 1.8f, body).At(0.7f, 1.98f, body).At(0.72f, 2.35f, body).At(0.0001f, 2.35f, body).Lathe(m, at, 20, true, false);
                    for (int k = 0; k < 4; k++)
                        Prim.Box(m, at * Xf.RotY(45f + 90f * k) * Xf.Move(0.56f, 2.47f, 0f), 0.3f, 0.26f, 0.42f, body);
                    break;
                case 2:
                {
                    p.At(0.7f, 0.55f, body).At(0.72f, 0.62f, body).At(0.0001f, 0.62f, body).Lathe(m, at, 20, true, false);
                    float[] head =
                    {
                        -0.6f, 0.55f, 0.62f, 0.55f, 0.55f, 0.95f, 0.38f, 1.22f, 0.78f, 1.5f, 1.08f, 1.62f, 1.12f, 1.86f, 0.88f, 2.02f,
                        0.58f, 2.16f, 0.42f, 2.46f, 0.2f, 2.66f, 0.06f, 2.38f, -0.22f, 2.42f, -0.52f, 2.12f, -0.68f, 1.62f, -0.66f, 1.0f
                    };
                    Prim.Extrude(m, at * Xf.RotY(-12f), head, 0.66f, body, body.Darker(0.06f));
                    Prim.Extrude(m, at * Xf.RotY(-12f) * Xf.Move(-0.05f, 0f, 0f), new[] { -0.6f, 1.0f, -0.42f, 2.2f, -0.2f, 2.38f, -0.5f, 1.0f }, 0.3f, body.Darker(0.08f), body.Darker(0.1f));
                    foreach (float sz in new[] { -1f, 1f }) MiscDot(m, at * Xf.RotY(-12f), new P3(0.55f, 1.92f, sz * 0.335f), new P3(0f, 0f, sz), 0.09f, mark, 8);
                    break;
                }
                case 3:
                    p.At(0.38f, 1.5f, body).At(0.62f, 1.62f, body).At(0.6f, 1.72f, body).At(0.34f, 1.8f, body).At(0.46f, 2.1f, body).At(0.42f, 2.42f, body)
                        .At(0.22f, 2.68f, body).At(0.0001f, 2.78f, body).Lathe(m, at, 20, true, false);
                    Prim.Sphere(m, at * Xf.Move(0f, 2.86f, 0f), 0.13f, body, 10);
                    Prim.Box(m, at * Xf.Move(0.02f, 2.35f, 0f) * Xf.RotZ(-40f), 0.08f, 0.5f, 0.95f, mark);
                    break;
                default:
                {
                    bool king = piece == 5;
                    p.At(0.36f, 1.9f, body).At(0.62f, 2.04f, body).At(0.6f, 2.12f, body).At(0.36f, 2.2f, body).At(0.56f, 2.7f, body).At(0.52f, 2.78f, body)
                        .At(0.28f, 2.86f, body).At(0.0001f, 2.92f, body).Lathe(m, at, 20, true, false);
                    if (king)
                    {
                        Prim.Box(m, at * Xf.Move(0f, 3.18f, 0f), 0.14f, 0.5f, 0.14f, detail);
                        Prim.Box(m, at * Xf.Move(0f, 3.22f, 0f), 0.4f, 0.13f, 0.14f, detail);
                    }
                    else
                    {
                        for (int k = 0; k < 8; k++)
                            Prim.Sphere(m, at * Xf.RotY(45f * k) * Xf.Move(0.5f, 2.8f, 0f), 0.1f, detail, 8);
                        Prim.Sphere(m, at * Xf.Move(0f, 3.02f, 0f), 0.15f, detail, 10);
                    }
                    break;
                }
            }
        }

        /// <summary>A bath duck: P h (0.09 m). Colours: body, beak, eyes.</summary>
        private static void MiscRubberDuck(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.09f, 0.02f, 1f) / 0.09f;
            Rgba body = a.C(0, "#F6CA2A"), beak = a.C(1, "#F08A24"), eye = a.C(2, "#1A1A1A");
            Xf at = Xf.RotY(12f) * Xf.Scale(s);
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, at * Xf.Move(0f, 0.031f, 0f), 0.047f, 0.031f, 0.036f, 0.8f, 0.95f, 18, body);
            Prim.Ellipsoid(m, at * Xf.Move(-0.038f, 0.046f, 0f) * Xf.RotZ(-35f), 0.022f, 0.014f, 0.022f, body, 12);
            Prim.Sphere(m, at * Xf.Move(0.022f, 0.073f, 0f), 0.025f, body, 16);
            Prim.Ellipsoid(m, at * Xf.Move(0.047f, 0.067f, 0f) * Xf.RotZ(-8f), 0.016f, 0.0055f, 0.012f, beak, 12);
            foreach (float sz in new[] { -1f, 1f })
            {
                Prim.Sphere(m, at * Xf.Move(0.036f, 0.081f, sz * 0.016f), 0.0042f, eye, 8);
                Prim.Ellipsoid(m, at * Xf.Move(-0.004f, 0.038f, sz * 0.031f) * Xf.RotZ(-12f), 0.023f, 0.012f, 0.008f, body.Darker(0.08f), 10);
            }
        }

        /// <summary>A small toy car: P l (0.09 m). Colours: body, windows, wheels.</summary>
        private static void MiscToyCar(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.09f, 0.02f, 1f) / 0.09f;
            Rgba body = a.C(0, "#D63A2F"), glass = a.C(1, "#A6CBE2"), wheel = a.C(2, "#1E1E20");
            Xf at = Xf.RotY(-8f) * Xf.Scale(s);
            m.Surface = ItemSurface.Painted;
            Prim.RoundBox(m, at * Xf.Move(0f, 0.019f, 0f), 0.09f, 0.019f, 0.042f, 0.35f, body, 16);
            Prim.RoundBox(m, at * Xf.Move(-0.006f, 0.034f, 0f), 0.05f, 0.022f, 0.038f, 0.45f, body, 16);
            m.Surface = ItemSurface.Glass;
            foreach (float sz in new[] { -1f, 1f })
            {
                Prim.Box(m, at * Xf.Move(-0.016f, 0.037f, sz * 0.0185f), 0.017f, 0.011f, 0.0012f, glass);
                Prim.Box(m, at * Xf.Move(0.006f, 0.037f, sz * 0.0185f), 0.017f, 0.011f, 0.0012f, glass);
            }
            Prim.Box(m, at * Xf.Move(0.0185f, 0.036f, 0f) * Xf.RotZ(-25f), 0.0012f, 0.013f, 0.031f, glass);
            Prim.Box(m, at * Xf.Move(-0.0305f, 0.036f, 0f) * Xf.RotZ(25f), 0.0012f, 0.012f, 0.03f, glass);
            m.Surface = ItemSurface.Plain;
            foreach (float sz in new[] { -1f, 1f })
            {
                MiscDot(m, at, new P3(0.0451f, 0.022f, sz * 0.014f), P3.Right, 0.0035f, new Rgba(0.96f, 0.92f, 0.66f), 8);
                MiscDot(m, at, new P3(-0.0451f, 0.022f, sz * 0.014f), new P3(-1f, 0f, 0f), 0.0032f, new Rgba(0.75f, 0.12f, 0.1f), 8);
            }
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Xf w = at * Xf.Move(sx * 0.027f, 0.011f, sz * 0.0215f) * Xf.RotX(90f) * Xf.Move(0f, -0.004f, 0f);
                    m.Surface = ItemSurface.Rubber;
                    Prim.Cylinder(m, w, 0.011f, 0.008f, 14, wheel);
                    m.Surface = ItemSurface.Metal;
                    Prim.Disc(m, w, 0.0055f, sz > 0f ? 0.0081f : -0.0001f, 10, sz > 0f ? P3.Up : new P3(0f, -1f, 0f), Steel);
                }
        }

        /// <summary>
        /// Wooden toy blocks with coloured panels and simple shapes (no letters): P count (3, 1..8), w (0.04 m edge).
        /// Colours: wood, panel A, panel B.
        /// </summary>
        private static void MiscToyBlock(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float s = MatSize(a, "w", 0.04f, 0.01f, 0.3f);
            Rgba wood = a.C(0, "#E3C48F"), ca = a.C(1, "#C8392F"), cb = a.C(2, "#2E6DB4");
            var spots = new[] { (-0.56f, 0f, 0f), (0.56f, 0f, 0.12f), (0f, 1f, 0.06f), (-0.1f, 0f, -1.15f), (1.1f, 0f, -0.9f), (-1.3f, 0f, 1.0f), (0.4f, 1f, -1.0f), (1.3f, 0f, 1.2f) };
            var normals = new[] { new P3(1, 0, 0), new P3(-1, 0, 0), new P3(0, 1, 0), new P3(0, -1, 0), new P3(0, 0, 1), new P3(0, 0, -1) };
            for (int i = 0; i < n; i++)
            {
                var sp = n == 1 ? (0f, 0f, 0f) : spots[i];
                Xf at = Xf.Move(sp.Item1 * s * 1.02f, sp.Item2 * s, sp.Item3 * s) * Xf.RotY(i * 31f + a.Rand(10 + i) * 20f - 10f) * Xf.Move(0f, s * 0.5f, 0f);
                m.Surface = ItemSurface.Wood;
                Prim.RoundBox(m, at, s, s, s, 0.15f, wood, 12);
                for (int f = 0; f < 6; f++)
                {
                    Xf fr = at * MatFrame(normals[f] * (s * 0.5f + 0.0003f), normals[f]);
                    Rgba panel = (f + i) % 2 == 0 ? ca : cb, shape = wood.Lighter(0.3f);
                    float p = s * 0.36f;
                    m.Surface = ItemSurface.Painted;
                    Prim.Quad(m, fr, new P3(-p, 0f, -p), new P3(p, 0f, -p), new P3(p, 0f, p), new P3(-p, 0f, p), P3.Up, panel);
                    switch ((f + i) % 3)
                    {
                        case 0: Prim.Disc(m, fr, s * 0.2f, 0.0003f, 14, P3.Up, shape); break;
                        case 1: MatTri(m, fr, new P3(-s * 0.22f, 0.0003f, s * 0.17f), new P3(s * 0.22f, 0.0003f, s * 0.17f), new P3(0f, 0.0003f, -s * 0.22f), P3.Up, shape); break;
                        default:
                            float q = s * 0.17f;
                            Prim.Quad(m, fr, new P3(-q, 0.0003f, 0f), new P3(0f, 0.0003f, -q), new P3(q, 0.0003f, 0f), new P3(0f, 0.0003f, q), P3.Up, shape);
                            break;
                    }
                }
            }
        }

        /// <summary>A ball of yarn with wraps, a loose end and knitting needles (needles = 0 for none): P r (0.045 m). Colours: yarn, wrap shade, needles.</summary>
        private static void MiscYarn(ItemMesh m, ShapeArgs a)
        {
            float r = MatSize(a, "r", 0.045f, 0.01f, 0.4f);
            Rgba yarn = a.C(0, "#C8455A"), shade = a.C(1, "#9E2F44"), needle = a.C(2, "#CBB68A");
            Xf at = Xf.Move(0f, r * 0.96f, 0f);
            m.Surface = ItemSurface.Knit;
            Prim.Ellipsoid(m, at, r, r * 0.96f, r, yarn, 16);
            var tilts = new[] { (0f, 0f), (60f, 20f), (-55f, 35f), (90f, 75f), (25f, -60f), (-80f, -20f) };
            for (int k = 0; k < tilts.Length; k++)
                Prim.Torus(m, at * Xf.RotZ(tilts[k].Item2) * Xf.RotX(tilts[k].Item1), r * 0.985f, r * 0.055f, 26, 4, k % 2 == 0 ? shade : yarn.Lighter(0.08f));
            var tail = new P3[8];
            for (int i = 0; i < 8; i++)
            {
                float t = i / 7f;
                tail[i] = new P3(r * (0.35f + 1.3f * t), r * 0.07f + (1f - t) * (1f - t) * r * 0.25f, r * (0.85f + 0.5f * MathF.Sin(t * 3f)));
            }
            Prim.Tube(m, Xf.Identity, tail, new[] { r * 0.05f }, 5, yarn);
            if (a.P("needles", 1f) <= 0f) return;
            m.Surface = ItemSurface.Wood;
            foreach (float s in new[] { -1f, 1f })
            {
                Xf nd = at * Xf.RotY(s * 25f + 10f) * Xf.RotZ(s * 12f - 55f);
                Prim.Rod(m, nd, new P3(0f, -r * 1.2f, 0f), new P3(0f, r * 1.9f, 0f), r * 0.06f, 8, needle);
                Prim.Cone(m, nd * Xf.Move(0f, -r * 1.2f, 0f) * Xf.RotX(180f), r * 0.06f, 0.0001f, r * 0.2f, 8, needle);
                Prim.Sphere(m, nd * Xf.Move(0f, r * 1.95f, 0f), r * 0.12f, needle.Darker(0.25f), 8);
            }
        }

        /// <summary>A small porcelain figurine of a robed woman on a round plinth: P h (0.16 m). Colours: porcelain, robe, gilded trim and hair.</summary>
        private static void MiscFigurine(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.16f, 0.03f, 1f) / 0.16f;
            Rgba porc = a.C(0, "#F1F0EC"), robe = a.C(1, "#8FB2D6"), trim = a.C(2, "#C9A64A");
            Xf at = Xf.RotY(28f) * Xf.Scale(s);
            m.Surface = ItemSurface.Plain;
            new Profile().At(0.034f, 0f, porc).At(0.036f, 0.004f, trim).Crease(porc).At(0.036f, 0.01f, porc).At(0.032f, 0.012f, porc).At(0.0001f, 0.012f, porc).Lathe(m, at, 22, true, false);
            new Profile().At(0.03f, 0.012f, robe).At(0.026f, 0.04f, robe).At(0.016f, 0.085f, robe).At(0.013f, 0.1f, robe).At(0.016f, 0.112f, porc).At(0.0001f, 0.118f, porc)
                .Lathe(m, at, 18, false, false);
            Prim.Torus(m, at * Xf.Move(0f, 0.014f, 0f), 0.029f, 0.002f, 22, 4, trim);
            foreach (float sx in new[] { -1f, 1f })
                Prim.Tube(m, at, new[] { new P3(sx * 0.014f, 0.108f, 0f), new P3(sx * 0.02f, 0.09f, 0.006f), new P3(sx * 0.008f, 0.078f, 0.016f) }, new[] { 0.0045f, 0.004f, 0.0035f }, 7, robe);
            Prim.Sphere(m, at * Xf.Move(0f, 0.078f, 0.018f), 0.006f, porc, 8);
            Prim.Cylinder(m, at * Xf.Move(0f, 0.113f, 0f), 0.005f, 0.012f, 8, porc);
            Prim.Sphere(m, at * Xf.Move(0f, 0.134f, 0f), 0.014f, porc, 14);
            Prim.Ellipsoid(m, at * Xf.Move(0f, 0.139f, -0.004f), 0.0148f, 0.0135f, 0.0142f, trim, 12);
            Prim.Sphere(m, at * Xf.Move(0f, 0.148f, -0.012f), 0.0075f, trim, 8);
        }

        // ---------------------------------------------------------------- toiletries and personal things

        /// <summary>
        /// A grid surface: rings along a length, points around each ring (wrapping), normals from the neighbours.
        /// Folded canopies, stuffed rolls and other shapes no lathe makes.
        /// </summary>
        private static void MiscLoft(ItemMesh m, Xf xf, int rings, int around, Func<int, int, P3> pos, Func<int, int, Rgba> col)
        {
            var p = new P3[rings, around];
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < around; j++) p[i, j] = pos(i, j);
            int first = m.VertexCount;
            for (int i = 0; i < rings; i++)
            {
                P3 centre = P3.Zero;
                for (int j = 0; j < around; j++) centre = centre + p[i, j];
                centre = centre * (1f / around);
                for (int j = 0; j <= around; j++)
                {
                    int jj = j % around;
                    P3 along = p[Math.Min(rings - 1, i + 1), jj] - p[Math.Max(0, i - 1), jj];
                    P3 side = p[i, (jj + 1) % around] - p[i, (jj + around - 1) % around];
                    P3 n = P3.Cross(side, along).Normalized(P3.Up);
                    if (P3.Dot(n, p[i, jj] - centre) < 0f) n = -n;
                    m.Vertex(xf.Point(p[i, jj]), xf.Normal(n), col(i, jj));
                }
            }
            int row = around + 1;
            for (int i = 0; i < rings - 1; i++)
                for (int j = 0; j < around; j++)
                {
                    int a = first + i * row + j;
                    m.Quad(a, a + 1, a + row + 1, a + row);
                }
        }

        /// <summary>A cylinder on y = 0 cut by a slanted top, <paramref name="h0"/> high at −X and <paramref name="h1"/> at +X (lipstick, cut ends).</summary>
        private static void MiscSlantCylinder(ItemMesh m, Xf xf, float r, float h0, float h1, int segs, Rgba side, Rgba top)
        {
            int first = m.VertexCount;
            float mid = (h0 + h1) * 0.5f, half = (h0 - h1) * 0.5f;
            for (int j = 0; j <= segs; j++)
            {
                float ang = 2f * MathF.PI * j / segs, c = MathF.Cos(ang), s = MathF.Sin(ang);
                var n = new P3(c, 0f, s);
                m.Vertex(xf.Point(new P3(r * c, 0f, r * s)), xf.Normal(n), side);
                m.Vertex(xf.Point(new P3(r * c, mid - half * c, r * s)), xf.Normal(n), side);
            }
            for (int j = 0; j < segs; j++) m.Quad(first + 2 * j, first + 2 * j + 2, first + 2 * j + 3, first + 2 * j + 1);
            P3 tn = xf.Normal(new P3(half / r, 1f, 0f).Normalized(P3.Up));
            int centre = m.Vertex(xf.Point(new P3(0f, mid, 0f)), tn, top);
            int ring = m.VertexCount;
            for (int j = 0; j <= segs; j++)
            {
                float ang = 2f * MathF.PI * j / segs, c = MathF.Cos(ang);
                m.Vertex(xf.Point(new P3(r * c, mid - half * c, r * MathF.Sin(ang))), tn, top);
            }
            for (int j = 0; j < segs; j++) m.Tri(centre, ring + j, ring + j + 1);
        }

        /// <summary>A pillar candle with a melted top and drips, lit = 1 adds a flame: P r (0.03 m), h (0.1). Colours: wax, wick, flame.</summary>
        private static void MiscCandle(ItemMesh m, ShapeArgs a)
        {
            float r = MatSize(a, "r", 0.03f, 0.004f, 0.2f), h = MatSize(a, "h", 0.1f, 0.01f, 0.5f);
            Rgba wax = a.C(0, "#F1E8D2"), wick = a.C(1, "#2A2420"), flame = a.C(2, "#FFB43A");
            m.Surface = ItemSurface.Plain;
            new Profile().At(r * 0.97f, 0f, wax).At(r, h * 0.03f, wax).At(r, h * 0.9f, wax).At(r * 1.01f, h * 0.97f, wax).At(r * 0.88f, h, wax).At(r * 0.6f, h * 0.96f, wax)
                .At(0.0001f, h * 0.94f, wax).Lathe(m, Xf.Identity, 22, true, false);
            for (int k = 0; k < 3; k++)
            {
                float ang = (0.3f + k * 0.9f + a.Rand(10 + k) * 0.4f), len = h * (0.15f + 0.2f * a.Rand(20 + k));
                Prim.Ellipsoid(m, Xf.Move(r * 0.99f * MathF.Cos(ang), h * 0.97f - len * 0.5f, r * 0.99f * MathF.Sin(ang)), r * 0.12f, len * 0.5f, r * 0.12f, wax.Lighter(0.15f), 8);
            }
            m.Surface = ItemSurface.Matte;
            Prim.Tube(m, Xf.Identity, new[] { new P3(0f, h * 0.93f, 0f), new P3(0f, h * 1.03f, 0f), new P3(r * 0.08f, h * 1.08f, 0f) }, new[] { r * 0.05f }, 6, wick);
            m.Flame = (new P3(r * 0.08f, h * 1.04f, 0f), P3.Zero, 0.035f);
            if (!a.Flag("lit")) return;
            m.Surface = ItemSurface.Plain;
            Prim.Ellipsoid(m, Xf.Move(0f, h * 1.15f, 0f), r * 0.2f, h * 0.1f, r * 0.2f, flame, 10);
            Prim.Cone(m, Xf.Move(0f, h * 1.2f, 0f), r * 0.14f, 0.0001f, h * 0.12f, 8, flame.Lighter(0.4f));
        }

        /// <summary>A disposable gas lighter: P h (0.08 m). Colours: plastic body, metal hood, button.</summary>
        private static void MiscLighter(ItemMesh m, ShapeArgs a)
        {
            float h = MatSize(a, "h", 0.08f, 0.02f, 0.3f), w = h * 0.31f, d = h * 0.15f;
            Rgba body = a.C(0, "#D63A2F"), metal = a.C(1, "#C9CDD2"), button = a.C(2, "#2B2B2B");
            Xf at = Xf.RotY(-20f);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, at * Xf.Move(0f, h * 0.38f, 0f), w, h * 0.76f, d, 0.7f, body, 16);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(w * 0.12f, h * 0.86f, 0f), w * 0.76f, h * 0.2f, d * 0.98f, metal);
            foreach (float sz in new[] { -1f, 1f })
                for (int k = 0; k < 3; k++) MiscDot(m, at, new P3(w * (0.28f + 0.1f * (k - 1)), h * 0.88f, sz * (d * 0.49f + 0.0002f)), new P3(0f, 0f, sz), w * 0.04f, metal.Darker(0.6f), 6);
            Prim.Cylinder(m, at * Xf.Move(-w * 0.14f, h * 0.89f, -d * 0.35f) * Xf.RotX(90f), h * 0.055f, d * 0.7f, 12, metal.Darker(0.35f));
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, at * Xf.Move(-w * 0.3f, h * 0.81f, 0f), w * 0.38f, h * 0.09f, d * 0.75f, 0.4f, button, 10);
            m.Flame = (at.Point(new P3(w * 0.12f, h * 0.95f, 0f)), P3.Zero, 0.032f);
        }

        /// <summary>
        /// An umbrella held by its crook: P l (0.85 m), open (0 furled, 1 open: the canopy spread on its ribs, as held in the
        /// rain; the shape "umbrella_open" is the same umbrella opened). Colours: canopy, handle, tip and shaft metal.
        /// </summary>
        private static void MiscUmbrella(ItemMesh m, ShapeArgs a) => MiscUmbrella(m, a, a.P("open", 0f) > 0.5f);

        private static void MiscUmbrella(ItemMesh m, ShapeArgs a, bool open)
        {
            float l = MatSize(a, "l", 0.85f, 0.2f, 2f);
            Rgba canopy = a.C(0, "#3C5C9C"), handle = a.C(1, "#5A3520"), tip = a.C(2, "#C9CDD2");
            float hr = l * 0.013f, R = l * 0.042f;
            Handle(m, -0.01f, l * 0.12f, hr, handle, ItemSurface.Wood);
            var hook = new P3[13];
            for (int i = 0; i < 13; i++)
            {
                float t = MathF.PI * i / 12f;
                hook[i] = new P3(-0.01f - R * MathF.Sin(t), -R + R * MathF.Cos(t), 0f);
            }
            Prim.Tube(m, Xf.Identity, hook, new[] { hr }, 10, handle);
            if (open)
            {
                UmbrellaOpen(m, l, canopy, tip);
                return;
            }
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(l * 0.12f, 0f, 0f), new P3(l * 0.25f, 0f, 0f), l * 0.006f, 8, tip);
            Prim.Cylinder(m, Xf.Move(l * 0.23f, 0f, 0f) * Xf.RotZ(-90f), l * 0.011f, l * 0.03f, 10, tip);
            m.Surface = ItemSurface.Fabric;
            float x0 = l * 0.26f, x1 = l * 0.92f, rmax = l * 0.052f;
            MiscLoft(m, Xf.Identity, 12, 32, (i, j) =>
            {
                float t = i / 11f, x = x0 + (x1 - x0) * t;
                float prof = t < 0.45f ? 0.25f + 0.75f * MathF.Sin(t / 0.45f * MathF.PI * 0.5f) : 1f - 0.86f * ((t - 0.45f) / 0.55f) * ((t - 0.45f) / 0.55f);
                float ang = 2f * MathF.PI * j / 32f, pleat = 0.72f + 0.28f * MathF.Abs(MathF.Cos(ang * 4f));
                float rr = rmax * prof * pleat;
                return new P3(x, rr * MathF.Cos(ang), rr * MathF.Sin(ang) * 0.9f);
            }, (i, j) => canopy);
            Prim.Disc(m, Xf.Move(x0, 0f, 0f) * Xf.RotZ(90f), rmax * 0.25f, 0f, 10, P3.Up, canopy.Darker(0.2f));
            Prim.Torus(m, Xf.Move(x0 + (x1 - x0) * 0.5f, 0f, 0f) * Xf.RotZ(90f), rmax * 0.78f, l * 0.004f, 18, 4, canopy.Darker(0.25f));
            m.Surface = ItemSurface.Metal;
            Prim.Cone(m, Xf.Move(x1 - 0.005f, 0f, 0f) * Xf.RotZ(-90f), l * 0.006f, l * 0.002f, l * 0.08f + 0.005f, 8, tip);
        }

        /// <summary>
        /// The open umbrella above its handle: a shaft along +X, a canopy of eight panels spread as a shallow dome on its ribs
        /// (wider than the umbrella is long), the stretchers down to the runner, a ferrule on top. The canopy has an
        /// underside of its own, as it is mostly seen from below.
        /// </summary>
        private static void UmbrellaOpen(ItemMesh m, float l, Rgba canopy, Rgba tip)
        {
            float rOpen = l * 0.58f, cap = l * 0.2f, top = l * 0.95f, runner = l * 0.62f;
            float rs = (rOpen * rOpen + cap * cap) / (2f * cap), phiMax = MathF.Asin(rOpen / rs);
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(l * 0.12f, 0f, 0f), new P3(top, 0f, 0f), l * 0.0065f, 8, tip);
            Prim.Cylinder(m, Xf.Move(runner, 0f, 0f) * Xf.RotZ(-90f), l * 0.012f, l * 0.035f, 10, tip);
            Prim.Cone(m, Xf.Move(top, 0f, 0f) * Xf.RotZ(-90f), l * 0.008f, l * 0.003f, l * 0.06f, 8, tip);
            // The point on the dome at polar angle phi (from the top) and azimuth ang, the panels sagging between the ribs.
            Func<float, float, float, P3> dome = (phi, ang, drop) =>
            {
                float sag = 1f - 0.07f * (1f - MathF.Abs(MathF.Cos(ang * 4f))) * (phi / phiMax);
                float r = rs * MathF.Sin(phi) * sag;
                return new P3(top - rs * (1f - MathF.Cos(phi)) - drop, r * MathF.Cos(ang), r * MathF.Sin(ang));
            };
            const int rings = 10, around = 48;
            m.Surface = ItemSurface.Fabric;
            for (int side = 0; side < 2; side++)
            {
                // The top faces up and out; the underside, a hair below it, faces down and in.
                float drop = side == 0 ? 0f : l * 0.004f, sign = side == 0 ? 1f : -1f;
                Rgba c = side == 0 ? canopy : canopy.Darker(0.18f);
                int first = m.VertexCount;
                for (int i = 0; i < rings; i++)
                {
                    float phi = phiMax * (0.04f + 0.96f * i / (rings - 1f));
                    for (int j = 0; j <= around; j++)
                    {
                        float ang = 2f * MathF.PI * j / around;
                        P3 p = dome(phi, ang, drop);
                        P3 n = new P3(MathF.Cos(phi), MathF.Sin(phi) * MathF.Cos(ang), MathF.Sin(phi) * MathF.Sin(ang)) * sign;
                        m.Vertex(p, n, c);
                    }
                }
                for (int i = 0; i < rings - 1; i++)
                    for (int j = 0; j < around; j++)
                    {
                        int q = first + i * (around + 1) + j;
                        m.Quad(q, q + 1, q + around + 2, q + around + 1);
                    }
                // The crown, closing the dome round the top of the shaft.
                int centre = m.Vertex(new P3(top - drop, 0f, 0f), new P3(sign, 0f, 0f), c);
                for (int j = 0; j < around; j++) m.Tri(centre, first + j, first + j + 1);
            }
            m.Surface = ItemSurface.Metal;
            for (int k = 0; k < 8; k++)
            {
                float ang = k * MathF.PI / 4f;
                // A rib under the canopy from the crown to the rim, its tip capped; a stretcher from the runner to mid-rib.
                P3 prev = dome(0f, ang, l * 0.008f);
                for (int i = 1; i <= 6; i++)
                {
                    P3 next = dome(phiMax * i / 6f, ang, l * 0.008f);
                    Prim.Rod(m, Xf.Identity, prev, next, l * 0.0028f, 5, tip, false);
                    prev = next;
                }
                Prim.Sphere(m, Xf.Move(prev.X, prev.Y, prev.Z), l * 0.006f, tip, 6);
                Prim.Rod(m, Xf.Identity, new P3(runner, 0f, 0f), dome(phiMax * 0.55f, ang, l * 0.01f), l * 0.0024f, 5, tip, false);
            }
        }

        /// <summary>A comb with coarse and fine teeth: P l (0.18 m), w (0.035), teeth (20, 8..60). Colours: plastic (tortoiseshell brown), unused, unused.</summary>
        private static void MiscComb(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.18f, 0.03f, 0.5f), w = MatSize(a, "w", 0.035f, 0.008f, 0.2f), t = Math.Max(0.002f, l * 0.016f);
            int teeth = (int)MatClamp(MathF.Round(a.P("teeth", 20f)), 8f, 60f);
            Rgba comb = a.C(0, "#8A5A3A");
            float L = l * 0.5f, end = l * 0.03f, root = w * 0.58f;
            var xy = new List<float> { -L, w, L, w, L, 0f, L - end, 0f, L - end, root };
            float span = (l - 2f * end) * 0.97f, x = L - end;
            int coarse = teeth / 2;
            for (int k = 0; k < teeth; k++)
            {
                // a gap along the spine, then a tooth hanging down from it
                float pitch = k < coarse ? span * 0.55f / coarse : span * 0.45f / (teeth - coarse);
                float tw = pitch * (k < coarse ? 0.5f : 0.42f), right = x - (pitch - tw);
                xy.Add(right); xy.Add(root);
                xy.Add(right); xy.Add(0f);
                xy.Add(right - tw); xy.Add(0f);
                xy.Add(right - tw); xy.Add(root);
                x = right - tw;
            }
            xy.Add(-L + end); xy.Add(root);
            xy.Add(-L + end); xy.Add(0f);
            xy.Add(-L); xy.Add(0f);
            Plate(m, xy.ToArray(), t, comb, comb.Darker(0.15f), ItemSurface.Plain, MatDiag * Xf.Move(0f, t * 0.5f, w * 0.5f) * Xf.RotX(-90f));
        }

        /// <summary>A toothbrush lying on its back: P l (0.19 m). Colours: handle, bristles, accent tufts and grip.</summary>
        private static void MiscToothbrush(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.19f, 0.05f, 0.5f) / 0.19f;
            Rgba handle = a.C(0, "#3A8FD6"), bristle = a.C(1, "#F4F4F0"), accent = a.C(2, "#3FC0C8");
            Xf at = MatDiag * Xf.Scale(s);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, at * Xf.Move(-0.035f, 0.006f, 0f), 0.125f, 0.011f, 0.015f, 0.9f, handle, 18);
            Prim.Tube(m, at, new[] { new P3(0.02f, 0.006f, 0f), new P3(0.045f, 0.0055f, 0f), new P3(0.06f, 0.005f, 0f) }, new[] { 0.0045f, 0.0036f, 0.004f }, 8, handle);
            Prim.RoundBox(m, at * Xf.Move(0.074f, 0.0045f, 0f), 0.03f, 0.007f, 0.0125f, 0.8f, handle, 14);
            Prim.RoundBox(m, at * Xf.Move(-0.05f, 0.0105f, 0f), 0.045f, 0.004f, 0.011f, 0.9f, accent, 12);
            for (int i = 0; i < 7; i++)
                for (int j = -1; j <= 1; j++)
                {
                    Rgba c = i == 0 || i == 6 || (j == 0 && i % 2 == 1) ? accent : bristle;
                    Prim.Cylinder(m, at * Xf.Move(0.062f + i * 0.004f, 0.007f, j * 0.0037f), 0.0016f, 0.011f, 6, c);
                }
        }

        /// <summary>A bar of soap with an embossed oval and a few bubbles: P l (0.09 m), w (0.058), h (0.028). Colours: soap, emboss, bubbles.</summary>
        private static void MiscSoap(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.09f, 0.02f, 0.4f), w = MatSize(a, "w", 0.058f, 0.01f, 0.3f), h = MatSize(a, "h", 0.028f, 0.005f, 0.2f);
            Rgba soap = a.C(0, "#F2C3CE"), emboss = a.C(1, "#F9DDE4"), bubble = a.C(2, "#FFFFFF");
            Xf at = Xf.RotY(-18f);
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, at * Xf.Move(0f, h * 0.5f, 0f), l * 0.5f, h * 0.5f, w * 0.5f, 0.38f, 0.55f, 22, soap);
            Prim.Disc(m, at * Xf.Scale(1.5f, 1f, 1f), w * 0.26f, h + 0.0006f, 20, P3.Up, emboss);
            Prim.Disc(m, at * Xf.Scale(1.5f, 1f, 1f), w * 0.2f, h + 0.0009f, 20, P3.Up, soap.Lighter(0.1f));
            m.Surface = ItemSurface.Glass;
            for (int k = 0; k < 4; k++)
                Prim.Sphere(m, at * Xf.Move(l * (0.32f + 0.08f * a.Rand(10 + k)), h * 0.9f + 0.002f * k, w * (0.15f + 0.1f * k - 0.2f)), w * (0.05f + 0.04f * a.Rand(20 + k)), bubble, 10);
        }

        /// <summary>A kitchen sponge with a scouring layer: P l (0.11 m), w (0.07), h (0.04). Colours: sponge, scourer, pores.</summary>
        private static void MiscSponge(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.11f, 0.02f, 0.4f), w = MatSize(a, "w", 0.07f, 0.01f, 0.3f), h = MatSize(a, "h", 0.04f, 0.005f, 0.2f);
            Rgba sponge = a.C(0, "#F2D04A"), scour = a.C(1, "#3E8A4A"), pore = a.C(2, "#C79F25");
            Xf at = Xf.RotY(-14f);
            float hs = h * 0.72f, hc = h * 0.26f;
            m.Surface = ItemSurface.Matte;
            Prim.RoundBox(m, at * Xf.Move(0f, hs * 0.5f, 0f), l, hs, w, 0.25f, sponge, 14);
            m.Surface = ItemSurface.Fabric;
            Prim.RoundBox(m, at * Xf.Move(0f, hs + hc * 0.45f, 0f), l * 0.985f, hc, w * 0.985f, 0.2f, scour, 14);
            m.Surface = ItemSurface.Matte;
            for (int k = 0; k < 26; k++)
            {
                bool front = k < 15;
                float u = a.Rand(100 + k) - 0.5f, v = 0.15f + 0.7f * a.Rand(140 + k), pr = h * (0.03f + 0.04f * a.Rand(180 + k));
                if (front) MiscDot(m, at, new P3(u * l * 0.9f, v * hs, w * 0.5f + 0.0004f), P3.Forward, pr, pore, 6);
                else MiscDot(m, at, new P3(l * 0.5f + 0.0004f, v * hs, u * w * 0.85f), P3.Right, pr, pore, 6);
            }
        }

        /// <summary>A folded towel with woven bands: P l (0.32 m), w (0.2), layers (3, 1..6). Colours: terry, bands, edge shade.</summary>
        private static void MiscTowel(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.32f, 0.05f, 1.5f), w = MatSize(a, "w", 0.2f, 0.05f, 1f);
            int layers = (int)MatClamp(MathF.Round(a.P("layers", 3f)), 1f, 6f);
            Rgba towel = a.C(0, "#4E8FC2"), band = a.C(1, "#F2F2EE"), shade = a.C(2, a.Art.Color(0, "#4E8FC2"));
            float t = Math.Min(l, w) * 0.11f;
            Xf at = Xf.RotY(-16f);
            m.Surface = ItemSurface.Knit;
            for (int i = 0; i < layers; i++)
            {
                float k = 1f - 0.02f * i;
                Prim.Blob(m, at * Xf.Move((i % 2) * l * 0.015f, t * (i + 0.5f) * 0.92f, 0f), l * 0.5f * k, t * 0.55f, w * 0.5f * k, 0.75f, 0.22f, 20,
                    i % 2 == 0 ? towel : Mix(towel, shade.Darker(0.15f), 0.5f));
            }
            float y = t * layers * 0.92f + 0.0008f, hw = w * 0.5f * (1f - 0.02f * (layers - 1)) * 0.82f;
            foreach (float x in new[] { -l * 0.3f, -l * 0.22f })
                Prim.Quad(m, at, new P3(x, y, -hw), new P3(x + l * 0.035f, y, -hw), new P3(x + l * 0.035f, y, hw), new P3(x, y, hw), P3.Up, band);
        }

        /// <summary>A double-edge safety razor lying down: P l (0.1 m). Colours: metal, blade, knurled grip bands.</summary>
        private static void MiscRazor(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.1f, 0.03f, 0.4f) / 0.1f;
            Rgba metal = a.C(0, "#B9BEC4"), blade = a.C(1, "#E8ECEF"), grip = a.C(2, "#7C838A");
            Xf at = MatDiag * Xf.Scale(s) * Xf.Move(-0.02f, 0.0055f, 0f);
            Xf ax = at * Xf.Move(-0.05f, 0f, 0f) * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Metal;
            var p = new Profile().At(0.0001f, 0f, metal).At(0.0052f, 0f, metal).Crease(metal).At(0.0055f, 0.004f, metal);
            for (int k = 0; k < 8; k++) p.Crease(k % 2 == 0 ? grip : metal).At(0.0055f, 0.006f + k * 0.0065f, k % 2 == 0 ? grip : metal);
            p.Crease(metal).At(0.0055f, 0.064f, metal).At(0.004f, 0.07f, metal).At(0.0035f, 0.082f, metal).At(0.0001f, 0.083f, metal);
            p.Lathe(m, ax, 14, false, false);
            Xf head = at * Xf.Move(0.04f, 0.002f, 0f);
            Prim.Box(m, head * Xf.Move(0f, -0.002f, 0f), 0.014f, 0.003f, 0.042f, metal);
            Prim.Box(m, head * Xf.Move(0f, 0.0003f, 0f), 0.022f, 0.0007f, 0.044f, blade);
            Prim.Blob(m, head * Xf.Move(0f, 0.0018f, 0f), 0.009f, 0.0032f, 0.0215f, 0.5f, 0.3f, 14, metal);
        }

        /// <summary>A lipstick with its cap beside it: P h (0.075 m). Colours: lipstick, case, inner sleeve.</summary>
        private static void MiscLipstick(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.075f, 0.02f, 0.3f) / 0.075f;
            Rgba stick = a.C(0, "#B8233A"), case_ = a.C(1, "#C9A64A"), sleeve = a.C(2, "#2B2B2D");
            float r = 0.0105f;
            Xf at = Xf.RotY(-45f) * Xf.Scale(s);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, at, r, 0.038f, 18, case_);
            Prim.Torus(m, at * Xf.Move(0f, 0.012f, 0f), r, 0.0008f, 18, 4, case_.Darker(0.2f));
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, at * Xf.Move(0f, 0.038f, 0f), r * 0.84f, 0.012f, 18, sleeve);
            MiscSlantCylinder(m, at * Xf.Move(0f, 0.05f, 0f), r * 0.68f, 0.026f, 0.014f, 16, stick, stick.Lighter(0.12f));
            m.Surface = ItemSurface.Metal;
            Xf cap = Xf.RotY(-45f) * Xf.Scale(s) * Xf.Move(0f, 0f, r * 2.9f);
            Prim.Lathe(m, cap, new[] { r * 1.04f, r * 1.04f, r * 0.9f, r * 0.9f }, new[] { 0f, 0.034f, 0.034f, 0.004f }, 18, case_);
        }

        /// <summary>A paddle hairbrush lying bristles up: P l (0.24 m). Colours: body, cushion, pin tips.</summary>
        private static void MiscHairbrush(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.24f, 0.05f, 0.6f) / 0.24f;
            Rgba body = a.C(0, "#3B2A24"), cushion = a.C(1, "#1E1E20"), tip = a.C(2, "#EDE6D2");
            Xf at = MatDiag * Xf.Scale(s);
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, at * Xf.Move(0.05f, 0.007f, 0f), 0.058f, 0.007f, 0.04f, 0.4f, 1f, 18, body);
            Prim.RoundBox(m, at * Xf.Move(-0.055f, 0.007f, 0f), 0.13f, 0.012f, 0.024f, 0.8f, body, 16);
            m.Surface = ItemSurface.Rubber;
            Prim.Ellipsoid(m, at * Xf.Move(0.05f, 0.013f, 0f), 0.05f, 0.004f, 0.033f, cushion, 14);
            m.Surface = ItemSurface.Plain;
            for (int i = -3; i <= 3; i++)
                for (int j = -3; j <= 2; j++)
                {
                    float x = i * 0.0125f, z = j * 0.0105f + (i % 2 == 0 ? 0f : 0.0052f);
                    if ((x * x) / (0.045f * 0.045f) + (z * z) / (0.029f * 0.029f) > 1f) continue;
                    Prim.Rod(m, at, new P3(0.05f + x, 0.015f, z), new P3(0.05f + x, 0.028f, z), 0.0008f, 4, cushion.Lighter(0.2f), false);
                    Prim.Sphere(m, at * Xf.Move(0.05f + x, 0.0285f, z), 0.0018f, tip, 6);
                }
        }

        /// <summary>A round hand mirror lying face up: P r (0.065 m glass). Colours: frame and handle, glass, reflections.</summary>
        private static void MiscMirror(ItemMesh m, ShapeArgs a)
        {
            float r = MatSize(a, "r", 0.065f, 0.01f, 0.4f);
            Rgba frame = a.C(0, "#C9A64A"), glass = a.C(1, "#CFE0EA"), shine = a.C(2, "#FFFFFF");
            Xf at = MatDiag * Xf.Move(r * 0.9f, 0f, 0f);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, at, r * 1.1f, r * 0.1f, 28, frame);
            MatRing(m, at * Xf.Move(0f, r * 0.1f, 0f), r * 0.98f, r * 1.1f, r * 0.08f, 28, frame, frame.Darker(0.25f));
            Prim.Disc(m, at, r, r * 0.12f, 28, P3.Up, glass);
            Prim.Tube(m, at, new[] { new P3(-r * 1.05f, r * 0.09f, 0f), new P3(-r * 1.6f, r * 0.09f, 0f), new P3(-r * 2.4f, r * 0.08f, 0f), new P3(-r * 2.7f, r * 0.08f, 0f) },
                new[] { r * 0.14f, r * 0.11f, r * 0.12f, r * 0.13f }, 10, frame);
            m.Surface = ItemSurface.Glass;
            float y = r * 0.125f;
            foreach (float o in new[] { -0.45f, 0.05f })
            {
                float bw = o < 0f ? 0.2f : 0.1f;
                Prim.Quad(m, at, new P3(r * (o - 0.3f), y, r * 0.55f), new P3(r * (o - 0.3f + bw), y, r * 0.55f), new P3(r * (o + 0.3f + bw), y, -r * 0.55f),
                    new P3(r * (o + 0.3f), y, -r * 0.55f), P3.Up, shine);
            }
        }

        // ---------------------------------------------------------------- smoking

        /// <summary>A cigar with a band, lit = 1 for ash and ember: P l (0.14 m), r (0.009). Colours: wrapper leaf, band, cut foot.</summary>
        private static void MiscCigar(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.14f, 0.03f, 0.4f), r = MatSize(a, "r", 0.009f, 0.002f, 0.04f);
            Rgba leaf = a.C(0, "#6E4529"), band = a.C(1, "#B8282E"), foot = a.C(2, "#3E2A1A");
            bool lit = a.Flag("lit");
            Xf ax = MatDiag * Xf.Move(-l * 0.5f, r, 0f) * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Matte;
            var p = new Profile().At(0.0001f, 0f, lit ? new Rgba(0.55f, 0.55f, 0.53f) : foot).At(r * 0.95f, 0f, lit ? new Rgba(0.55f, 0.55f, 0.53f) : foot)
                .Crease(lit ? new Rgba(0.62f, 0.61f, 0.58f) : leaf);
            if (lit) p.At(r * 0.95f, l * 0.06f, new Rgba(0.62f, 0.61f, 0.58f)).Crease(new Rgba(1f, 0.45f, 0.12f)).At(r, l * 0.075f, new Rgba(1f, 0.45f, 0.12f)).Crease(leaf);
            for (int k = 1; k <= 6; k++) p.At(r, l * 0.85f * k / 6f, MatTone(leaf, (k % 2) * 0.4f - 0.2f, 0.12f));
            p.At(r * 0.9f, l * 0.96f, leaf).At(r * 0.55f, l * 0.995f, leaf).At(0.0001f, l, leaf);
            p.Lathe(m, ax, 14, false, false);
            m.Surface = ItemSurface.Painted;
            new Profile().At(r * 1.04f, l * 0.72f, Brass).Crease(band).At(r * 1.04f, l * 0.735f, band).At(r * 1.04f, l * 0.785f, band).Crease(Brass).At(r * 1.04f, l * 0.8f, Brass)
                .Lathe(m, ax, 14, false, false);
        }

        /// <summary>A briar tobacco pipe: P l (0.14 m). Colours: briar, stem, band.</summary>
        private static void MiscSmokingPipe(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.14f, 0.04f, 0.5f) / 0.14f;
            Rgba wood = a.C(0, "#6E3F22"), stem = a.C(1, "#1C1C1E"), band = a.C(2, "#C9CDD2");
            Rgba inside = new Rgba(0.16f, 0.1f, 0.07f);
            Xf at = Xf.RotY(8f) * Xf.Scale(s) * Xf.Move(-0.03f, 0f, 0f);
            m.Surface = ItemSurface.Wood;
            new Profile().At(0.0001f, 0f, wood).At(0.009f, 0.003f, wood).At(0.0135f, 0.013f, wood).At(0.0145f, 0.035f, wood).At(0.0135f, 0.045f, wood)
                .Crease(inside).At(0.0098f, 0.045f, inside).At(0.0092f, 0.012f, inside).At(0.0001f, 0.01f, inside).Lathe(m, at, 20, false, false);
            Prim.Tube(m, at, new[] { new P3(0.008f, 0.012f, 0f), new P3(0.025f, 0.014f, 0f), new P3(0.04f, 0.016f, 0f) }, new[] { 0.0072f, 0.0062f, 0.0058f }, 12, wood);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, at * Xf.Move(0.04f, 0.016f, 0f) * Xf.RotZ(-90f), 0.006f, 0.004f, 12, band);
            m.Surface = ItemSurface.Plain;
            Prim.Tube(m, at, new[] { new P3(0.044f, 0.016f, 0f), new P3(0.07f, 0.02f, 0f), new P3(0.095f, 0.028f, 0f), new P3(0.11f, 0.034f, 0f) },
                new[] { 0.0052f, 0.0045f, 0.004f, 0.0036f }, 10, stem);
            Prim.Ellipsoid(m, at * Xf.Move(0.112f, 0.035f, 0f) * Xf.RotZ(20f), 0.006f, 0.0028f, 0.0058f, stem, 10);
        }

        /// <summary>A flip-top cigarette pack, lid open, filters showing (no print): P h (0.088 m). Colours: pack, lid and panel, filters.</summary>
        private static void MiscCigarettePack(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.088f, 0.03f, 0.3f) / 0.088f;
            Rgba pack = a.C(0, "#F2F0EA"), lid = a.C(1, "#B8282E"), filter = a.C(2, "#D9A35A");
            float w = 0.056f, h = 0.088f, d = 0.022f, hb = h * 0.76f;
            Xf at = Xf.RotY(-24f) * Xf.Scale(s);
            m.Surface = ItemSurface.Matte;
            Prim.Box6(m, at * Xf.Move(0f, hb * 0.5f, 0f), w, hb, d, pack, pack, pack, pack, pack, pack);
            Prim.Box(m, at * Xf.Move(0f, hb * 0.86f, d * 0.5f + 0.0004f), w, hb * 0.28f, 0.0008f, lid);
            Prim.Box(m, at * Xf.Move(0f, hb * 0.42f, d * 0.5f + 0.0004f), w * 0.5f, hb * 0.2f, 0.0008f, lid);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(0f, hb + h * 0.03f, d * 0.12f), w * 0.94f, h * 0.06f, d * 0.7f, new Rgba(0.8f, 0.82f, 0.84f));
            m.Surface = ItemSurface.Matte;
            for (int k = 0; k < 7; k++)
            {
                float x = (k - 3f) * w * 0.135f, z = (k % 2 == 0 ? -0.2f : 0.15f) * d;
                Prim.Cylinder(m, at * Xf.Move(x, hb, z), 0.0039f, h * 0.1f + (k % 3) * 0.002f, 10, filter);
            }
            // the lid, hinged at the back top edge and thrown open
            Xf hinge = at * Xf.Move(0f, hb, -d * 0.5f) * Xf.RotX(-115f);
            float hl = h - hb;
            Prim.Box6(m, hinge * Xf.Move(0f, hl * 0.5f, d * 0.5f), w, hl, d, lid, lid, lid, lid, lid, lid);
        }

        /// <summary>A matchbox with its tray pulled out and a loose match: P l (0.053 m). Colours: sleeve, striker sides, match heads.</summary>
        private static void MiscMatches(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.053f, 0.02f, 0.3f) / 0.053f;
            Rgba sleeve = a.C(0, "#2F5E9E"), striker = a.C(1, "#5A3A2A"), head = a.C(2, "#C0392B");
            float l = 0.053f, w = 0.036f, h = 0.016f, t = 0.0008f;
            Rgba tray = new Rgba(0.85f, 0.77f, 0.6f), stick = new Rgba(0.9f, 0.8f, 0.6f);
            Xf at = Xf.RotY(-22f) * Xf.Scale(s);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, at * Xf.Move(-l * 0.15f, h - t * 0.5f, 0f), l, t, w, sleeve);
            Prim.Box(m, at * Xf.Move(-l * 0.15f, t * 0.5f, 0f), l, t, w, sleeve);
            foreach (float sz in new[] { -1f, 1f })
                Prim.Box6(m, at * Xf.Move(-l * 0.15f, h * 0.5f, sz * (w * 0.5f - t * 0.5f)), l, h, t, sleeve, sleeve, sleeve, sleeve, sz > 0 ? striker : sleeve, sz < 0 ? striker : sleeve);
            Xf tr = at * Xf.Move(l * 0.3f, 0f, 0f);
            float tl = l * 0.96f, tw = w * 0.92f, th = h * 0.82f;
            Prim.Box(m, tr * Xf.Move(0f, t * 1.5f, 0f), tl, t, tw, tray);
            Prim.Box(m, tr * Xf.Move(tl * 0.5f, th * 0.5f + t, 0f), t, th, tw, tray);
            foreach (float sz in new[] { -1f, 1f }) Prim.Box(m, tr * Xf.Move(0f, th * 0.5f + t, sz * tw * 0.5f), tl, th, t, tray);
            m.Surface = ItemSurface.Wood;
            for (int k = 0; k < 8; k++)
            {
                float z = (k % 4 - 1.5f) * tw * 0.22f, y = t * 2f + 0.0012f + (k / 4) * 0.0022f, x0 = -tl * 0.5f + 0.002f + (k % 2) * 0.002f;
                Prim.Rod(m, tr, new P3(x0, y, z), new P3(x0 + l * 0.85f, y, z), 0.0011f, 5, stick);
                Prim.Ellipsoid(m, tr * Xf.Move(x0 + l * 0.85f, y, z), 0.0024f, 0.0018f, 0.0018f, head, 8);
            }
            Xf loose = at * Xf.Move(l * 0.1f, 0.0011f, w * 0.85f) * Xf.RotY(-30f);
            Prim.Rod(m, loose, new P3(-l * 0.42f, 0f, 0f), new P3(l * 0.42f, 0f, 0f), 0.0011f, 5, stick);
            Prim.Ellipsoid(m, loose * Xf.Move(l * 0.42f, 0.0004f, 0f), 0.0024f, 0.0018f, 0.0018f, head, 8);
            m.Flame = (loose.Point(new P3(l * 0.42f, 0f, 0f)), P3.Zero, 0.03f);
        }

        // ---------------------------------------------------------------- keys, coins, instruments, writing

        /// <summary>A flat house key along +X from its bow (centred near x = −0.012 · s): blade teeth on the +Z side.</summary>
        private static void MiscKeyShape(ItemMesh m, Xf xf, float s, Rgba metal, Rgba bow, Rgba groove)
        {
            float t = 0.0022f * s;
            m.Surface = ItemSurface.Metal;
            MatRing(m, xf * Xf.Move(-0.012f * s, 0f, 0f), 0.0038f * s, 0.0125f * s, t, 20, bow, bow.Darker(0.3f));
            float[] blade =
            {
                -0.002f, -0.0062f, 0.006f, -0.0062f, 0.006f, -0.0045f, 0.04f, -0.0045f, 0.045f, -0.001f, 0.045f, 0.0015f, 0.042f, 0.0045f,
                0.038f, 0.0045f, 0.035f, 0.0022f, 0.032f, 0.0045f, 0.028f, 0.0045f, 0.025f, 0.0018f, 0.022f, 0.0045f, 0.018f, 0.0045f,
                0.015f, 0.0026f, 0.012f, 0.0045f, 0.006f, 0.0045f, 0.006f, 0.0062f, -0.002f, 0.0062f
            };
            for (int i = 0; i < blade.Length; i++) blade[i] *= s;
            Prim.Extrude(m, xf * Xf.Move(0f, t * 0.5f, 0f) * Xf.RotX(90f), blade, t, metal, metal.Darker(0.18f));
            Prim.Quad(m, xf, new P3(0.008f * s, t + 0.0002f, -0.0006f * s), new P3(0.04f * s, t + 0.0002f, -0.0006f * s), new P3(0.04f * s, t + 0.0002f, 0.0004f * s),
                new P3(0.008f * s, t + 0.0002f, 0.0004f * s), P3.Up, groove);
        }

        /// <summary>A house key lying flat: P l (0.058 m). Colours: metal (brass), bow, groove.</summary>
        private static void MiscKey(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.058f, 0.02f, 0.3f) / 0.058f;
            Rgba metal = a.C(0, "#C9A64A"), bow = a.C(1, a.Art.Color(0, "#C9A64A")), groove = a.C(2, "#7A6328");
            MiscKeyShape(m, MatDiag * Xf.Move(-0.01f * s, 0f, 0f), s, metal, bow, groove);
        }

        /// <summary>A split ring lying flat with three keys fanned out on it and a fob: P l (0.09 m, the bunch). Colours: fob, its cord, steel.</summary>
        private static void MiscKeyRing(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.09f, 0.05f, 0.3f) / 0.09f, ring = 0.017f * s;
            Rgba fob = a.C(0, "#B03A2E"), cord = a.C(1, "#2B2B2B"), steel = a.C(2, "#B8BCC2"), brass = Rgba.Hex("#C9A64A");
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.Move(0f, 0.004f * s, 0f), ring, 0.0014f * s, 30, 6, steel);
            Prim.Torus(m, Xf.Move(0f, 0.0062f * s, 0f), ring, 0.0014f * s, 30, 6, steel.Darker(0.15f));
            // Each key hangs from the ring by the hole in its bow, and lies on the one before it.
            Rgba[] metals = { steel, brass, steel.Darker(0.18f) };
            for (int i = 0; i < 3; i++)
                MiscKeyShape(m, Xf.RotY(-18f - i * 40f) * Xf.Move(ring + 0.012f * s, i * 0.0023f * s, 0f), s, metals[i], metals[i], metals[i].Darker(0.4f));
            Xf hang = Xf.RotY(-205f);
            m.Surface = ItemSurface.Rubber;
            Prim.Rod(m, hang, new P3(ring - 0.003f * s, 0.005f * s, 0f), new P3(ring + 0.012f * s, 0.004f * s, 0f), 0.0016f * s, 6, cord);
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, hang * Xf.Move(ring + 0.027f * s, 0.0045f * s, 0f), 0.017f * s, 0.0045f * s, 0.0125f * s, 0.6f, 1f, 18, fob);
        }

        /// <summary>Coins, a short stack and some loose: P count (3, 1..8), r (0.012 m), h (0.002). Colours: metal, rim and relief, centre relief.</summary>
        private static void MiscCoin(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float r = MatSize(a, "r", 0.012f, 0.004f, 0.06f), t = MatSize(a, "h", 0.002f, 0.0005f, 0.01f);
            Rgba metal = a.C(0, "#C9A64A"), rim = a.C(1, a.Art.Color(0, "#C9A64A")), relief = a.C(2, a.Art.Color(0, "#C9A64A"));
            Rgba rimC = rim.Lighter(0.15f), field = metal.Darker(0.06f), reliefC = relief.Lighter(0.2f);
            m.Surface = ItemSurface.Metal;
            int stack = n == 1 ? 1 : (n + 1) / 2, segs = n <= 3 ? 26 : n <= 5 ? 20 : 16;
            for (int i = 0; i < n; i++)
            {
                Xf at = i < stack
                    ? Xf.Move((a.Rand(10 + i) - 0.5f) * r * 0.15f, i * t, (a.Rand(20 + i) - 0.5f) * r * 0.15f)
                    : Xf.Move(MathF.Cos(i * 2.1f) * r * 2.15f, 0f, MathF.Sin(i * 2.1f) * r * 2.15f);
                at = at * Xf.RotY(a.Rand(30 + i) * 360f);
                Prim.Lathe(m, at, new[] { r, r }, new[] { 0f, t }, segs, metal.Darker(0.1f), null, false, false);
                Prim.Disc(m, at, r, 0f, segs, new P3(0f, -1f, 0f), field);
                // Faces inside the stack are hidden by the coin above.
                if (i < stack - 1) continue;
                MatBands(m, at, t, true, new[] { r, r * 0.88f, r * 0.82f, r * 0.42f, r * 0.34f, 0f }, new[] { rimC, field, rimC, field, reliefC }, segs);
                Prim.Ellipsoid(m, at * Xf.Move(0f, t, 0f), r * 0.26f, t * 0.35f, r * 0.26f, reliefC, 10);
            }
        }

        /// <summary>A split key ring with two keys and a fob: P l (0.058 m key length). Colours: keys, fob, ring.</summary>
        private static void MiscKeychain(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.058f, 0.02f, 0.3f) / 0.058f;
            Rgba metal = a.C(0, "#C9CDD2"), fob = a.C(1, "#C0392B"), ring = a.C(2, "#AEB4BA");
            float R = 0.014f * s;
            Xf root = Xf.RotY(-20f);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, root * Xf.Move(0f, 0.0015f * s, 0f), R, 0.0013f * s, 24, 5, ring);
            Prim.Torus(m, root * Xf.Move(0f, 0.0036f * s, 0f), R, 0.0013f * s, 24, 5, ring);
            MiscKeyShape(m, root * Xf.RotY(-30f) * Xf.Move(R + 0.011f * s, 0f, 0f), s, metal, metal, metal.Darker(0.4f));
            MiscKeyShape(m, root * Xf.RotY(45f) * Xf.Move(R + 0.011f * s, 0.0025f * s, 0f), s * 0.85f, Brass, Brass, Brass.Darker(0.4f));
            m.Surface = ItemSurface.Leather;
            Xf tag = root * Xf.RotY(160f) * Xf.Move(R + 0.026f * s, 0f, 0f);
            Prim.RoundBox(m, tag * Xf.Move(0f, 0.002f * s, 0f), 0.042f * s, 0.004f * s, 0.022f * s, 0.6f, fob, 14);
            m.Surface = ItemSurface.Metal;
            MatRing(m, tag * Xf.Move(-0.015f * s, 0.0035f * s, 0f), 0.0025f * s, 0.0045f * s, 0.001f * s, 12, ring, ring.Darker(0.4f));
        }

        /// <summary>A sports whistle on a cord loop: P l (0.05 m). Colours: body, ring, lanyard.</summary>
        private static void MiscWhistle(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.05f, 0.015f, 0.3f) / 0.05f;
            Rgba body = a.C(0, "#C8CDD2"), ring = a.C(1, "#AEB4BA"), cord = a.C(2, "#2E6DB4");
            Xf at = Xf.RotY(-28f) * Xf.Scale(s);
            float r = 0.011f, len = 0.015f;
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, at * Xf.Move(0f, r, -len * 0.5f) * Xf.RotX(90f), r, len, 20, body);
            Prim.Box(m, at * Xf.Move(0.018f, r * 2f - 0.0042f, 0f), 0.03f, 0.0084f, len, body);
            Prim.Box(m, at * Xf.Move(0.033f, r * 2f - 0.0042f, 0f), 0.002f, 0.0064f, len * 0.75f, body.Darker(0.5f));
            Prim.Quad(m, at, new P3(0.002f, r * 2f + 0.0002f, -len * 0.35f), new P3(0.009f, r * 2f + 0.0002f, -len * 0.35f), new P3(0.009f, r * 2f + 0.0002f, len * 0.35f),
                new P3(0.002f, r * 2f + 0.0002f, len * 0.35f), P3.Up, body.Darker(0.6f));
            Prim.Torus(m, at * Xf.Move(-r - 0.004f, r * 1.3f, 0f) * Xf.RotZ(90f), 0.005f, 0.0012f, 14, 5, ring);
            m.Surface = ItemSurface.Fabric;
            var loop = new P3[12];
            for (int i = 0; i < 12; i++)
            {
                float t = i / 11f, ang = t * MathF.PI * 1.7f + 0.2f;
                loop[i] = new P3(-r - 0.008f - 0.03f * MathF.Sin(ang * 0.5f), 0.0015f, 0.022f * MathF.Sin(ang) - 0.004f * t);
            }
            loop[0] = new P3(-r - 0.008f, r * 1.3f - 0.004f, 0f);
            Prim.Tube(m, at, loop, new[] { 0.0016f }, 5, cord);
        }

        /// <summary>A pocket compass lying open, dial up: P r (0.025 m). Colours: case, dial, needle.</summary>
        private static void MiscCompass(ItemMesh m, ShapeArgs a)
        {
            float r = MatSize(a, "r", 0.025f, 0.008f, 0.2f), h = r * 0.48f;
            Rgba case_ = a.C(0, "#4B5A3E"), dial = a.C(1, "#F4F1E6"), needle = a.C(2, "#C0392B");
            Rgba ink = new Rgba(0.15f, 0.15f, 0.16f);
            Xf at = Xf.RotY(-15f);
            m.Surface = ItemSurface.Painted;
            new Profile().At(0.0001f, 0f, case_).At(r * 0.94f, 0f, case_).At(r, h * 0.15f, case_).At(r, h * 0.82f, case_).At(r * 0.95f, h, case_)
                .Crease(case_.Darker(0.25f)).At(r * 0.86f, h, case_.Darker(0.25f)).At(r * 0.86f, h * 0.7f, case_.Darker(0.25f)).Lathe(m, at, 28, false, false);
            m.Surface = ItemSurface.Matte;
            Prim.Disc(m, at, r * 0.86f, h * 0.7f, 28, P3.Up, dial);
            for (int k = 0; k < 16; k++)
            {
                float len = k % 4 == 0 ? r * 0.16f : r * 0.08f, bw = k % 4 == 0 ? r * 0.035f : r * 0.02f;
                Xf tk = at * Xf.RotY(22.5f * k) * Xf.Move(r * 0.78f - len * 0.5f, h * 0.7f + 0.0002f, 0f);
                Prim.Quad(m, tk, new P3(-len / 2, 0f, -bw), new P3(len / 2, 0f, -bw), new P3(len / 2, 0f, bw), new P3(-len / 2, 0f, bw), P3.Up, k == 0 ? needle : ink);
            }
            Xf nd = at * Xf.Move(0f, h * 0.7f + 0.0008f, 0f) * Xf.RotY(28f);
            float nl = r * 0.62f, nw = r * 0.1f;
            m.Surface = ItemSurface.Painted;
            MatTri(m, nd, new P3(nl, 0f, 0f), new P3(0f, 0f, -nw), new P3(0f, 0f, nw), P3.Up, needle);
            MatTri(m, nd, new P3(-nl, 0f, 0f), new P3(0f, 0f, -nw), new P3(0f, 0f, nw), P3.Up, new Rgba(0.85f, 0.86f, 0.88f));
            Prim.Cylinder(m, nd, r * 0.06f, 0.0008f, 8, Brass);
            m.Surface = ItemSurface.Glass;
            Prim.Disc(m, at, r * 0.87f, h * 0.96f, 28, P3.Up, new Rgba(0.85f, 0.92f, 0.95f));
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, at * Xf.Move(-r - r * 0.18f, h * 0.5f, 0f) * Xf.RotX(90f), r * 0.2f, r * 0.05f, 14, 5, Steel);
        }

        /// <summary>A pair of roof-prism binoculars: P l (0.13 m). Colours: rubber body, metal trim, lens tint.</summary>
        private static void MiscBinoculars(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.13f, 0.04f, 0.5f) / 0.13f;
            Rgba body = a.C(0, "#2C2E30"), trim = a.C(1, "#7A8087"), lens = a.C(2, "#5D86B4");
            Xf at = Xf.RotY(14f) * Xf.Scale(s);
            float br = 0.02f;
            foreach (float sx in new[] { -1f, 1f })
            {
                Xf ax = at * Xf.Move(sx * 0.031f, br, -0.065f) * Xf.RotX(90f);
                m.Surface = ItemSurface.Rubber;
                new Profile().At(0.0001f, 0f, body).At(0.0135f, 0f, body).At(0.0135f, 0.022f, body).Crease(trim).At(0.0135f, 0.026f, trim).At(0.018f, 0.03f, trim)
                    .Crease(body).At(br, 0.034f, body).At(br, 0.112f, body).At(br * 1.06f, 0.118f, body).Crease(trim).At(br * 1.06f, 0.128f, trim).At(br * 0.92f, 0.13f, trim)
                    .At(br * 0.82f, 0.124f, trim).Lathe(m, ax, 22, false, false);
                m.Surface = ItemSurface.Glass;
                Prim.Disc(m, ax, br * 0.82f, 0.123f, 20, P3.Up, lens);
                m.Surface = ItemSurface.Plain;
                Prim.Disc(m, ax, br * 0.8f, 0.121f, 20, P3.Up, lens.Darker(0.55f));
                Prim.Disc(m, ax, br * 0.22f, 0.1235f, 10, P3.Up, White);
            }
            m.Surface = ItemSurface.Rubber;
            Prim.Box(m, at * Xf.Move(0f, br * 1.2f, -0.005f), 0.042f, 0.014f, 0.07f, body);
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, at * Xf.Move(0f, br * 1.2f, -0.06f) * Xf.RotX(90f), 0.007f, 0.11f, 12, trim.Darker(0.2f));
            Prim.Cylinder(m, at * Xf.Move(-0.009f, br * 1.95f, -0.035f) * Xf.RotZ(-90f), 0.008f, 0.018f, 14, trim);
        }

        /// <summary>An acoustic guitar lying on its back: P l (1.0 m). Colours: top wood, neck and fretboard, sound hole and bridge.</summary>
        private static void MiscGuitar(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 1f, 0.3f, 1.6f);
            Rgba top = a.C(0, "#D69A55"), neck = a.C(1, "#5A3520"), dark = a.C(2, "#1E1A18");
            Xf at = MatDiag * Xf.Scale(s) * Xf.Move(-0.08f, 0f, 0f);
            float c1 = -0.3f, r1 = 0.19f, c2 = -0.03f, r2 = 0.145f, th = 0.1f;
            const int N = 30;
            var up = new List<float>();
            var down = new List<float>();
            float x0 = c1 - r1, x1 = c2 + r2;
            for (int i = 0; i <= N; i++)
            {
                float x = x0 + (x1 - x0) * i / N;
                float h1 = r1 * r1 - (x - c1) * (x - c1), h2 = r2 * r2 - (x - c2) * (x - c2);
                float hw = MathF.Sqrt(Math.Max(0f, Math.Max(h1, h2)));
                float waist = 1f - 0.12f * MathF.Exp(-(x + 0.15f) * (x + 0.15f) / 0.004f);
                hw = Math.Max(i == 0 || i == N ? 0f : 0.01f, hw * waist);
                up.Add(x); up.Add(hw);
                down.Insert(0, -hw);
                down.Insert(0, x);
            }
            var outline = new List<float>();
            outline.AddRange(up);
            for (int i = 2; i < down.Count - 2; i += 2)
            {
                outline.Add(down[i]);
                outline.Add(down[i + 1]);
            }
            m.Surface = ItemSurface.Wood;
            Prim.Extrude(m, at * Xf.Move(0f, th * 0.5f, 0f) * Xf.RotX(90f), outline.ToArray(), th, top, top.Darker(0.3f));
            MatBands(m, at * Xf.Move(c2 + 0.005f, th + 0.0005f, 0f), 0f, true, new[] { 0.06f, 0.052f, 0.046f, 0f }, new[] { neck, top.Lighter(0.2f), dark }, 28);
            Prim.Box(m, at * Xf.Move(c1 + 0.02f, th + 0.004f, 0f), 0.03f, 0.008f, 0.16f, dark);
            Prim.Box(m, at * Xf.Move(c1 + 0.024f, th + 0.009f, 0f), 0.004f, 0.003f, 0.08f, White);
            Prim.Box(m, at * Xf.Move(0.33f, th + 0.008f, 0f), 0.5f, 0.016f, 0.052f, neck);
            Prim.Box(m, at * Xf.Move(0.33f, th + 0.0165f, 0f), 0.5f, 0.002f, 0.05f, neck.Darker(0.3f));
            for (int k = 0; k < 14; k++)
            {
                float fx = 0.58f - 0.48f * (1f - MathF.Pow(0.944f, k * 1.3f)) / (1f - MathF.Pow(0.944f, 18f));
                Prim.Box(m, at * Xf.Move(fx, th + 0.018f, 0f), 0.0015f, 0.0012f, 0.05f, Steel);
            }
            Prim.Box(m, at * Xf.Move(0.66f, th + 0.004f, 0f) * Xf.RotZ(-8f), 0.17f, 0.016f, 0.08f, neck);
            m.Surface = ItemSurface.Metal;
            for (int k = 0; k < 3; k++)
                foreach (float sz in new[] { -1f, 1f })
                    Prim.Cylinder(m, at * Xf.Move(0.61f + k * 0.045f, th - 0.004f, sz * 0.04f) * Xf.RotX(sz * -90f), 0.006f, 0.02f, 8, Steel);
            for (int k = 0; k < 6; k++)
            {
                float z = (k - 2.5f) * 0.0085f;
                Prim.Rod(m, at, new P3(c1 + 0.024f, th + 0.011f, z * 1.3f), new P3(0.58f, th + 0.019f, z), 0.0008f, 3, Steel, false);
            }
        }

        /// <summary>A harmonica: P l (0.1 m). Colours: chrome covers, comb, holes.</summary>
        private static void MiscHarmonica(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.1f, 0.03f, 0.4f), h = l * 0.26f, d = l * 0.26f;
            Rgba cover = a.C(0, "#C9CDD2"), comb = a.C(1, "#3A3A3E"), hole = a.C(2, "#141414");
            Xf at = Xf.RotY(-16f);
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, at * Xf.Move(0f, h * 0.5f, 0f), l * 0.97f, h * 0.36f, d * 0.94f, comb);
            m.Surface = ItemSurface.Metal;
            foreach (float y in new[] { h * 0.17f, h * 0.83f })
                Prim.Blob(m, at * Xf.Move(0f, y, -d * 0.03f), l * 0.5f, h * 0.17f, d * 0.5f, 0.35f, 0.18f, 16, cover);
            for (int k = 0; k < 10; k++)
            {
                float x = (k - 4.5f) * l * 0.088f, hs = l * 0.025f;
                Prim.Quad(m, at, new P3(x - hs, h * 0.5f - hs * 0.8f, d * 0.47f + 0.0003f), new P3(x + hs, h * 0.5f - hs * 0.8f, d * 0.47f + 0.0003f),
                    new P3(x + hs, h * 0.5f + hs * 0.8f, d * 0.47f + 0.0003f), new P3(x - hs, h * 0.5f + hs * 0.8f, d * 0.47f + 0.0003f), P3.Forward, hole);
            }
            foreach (float sx in new[] { -1f, 1f })
                Prim.Disc(m, at * Xf.Move(sx * l * 0.44f, h + 0.0002f, 0f), l * 0.018f, 0f, 8, P3.Up, cover.Darker(0.3f));
        }

        /// <summary>A recorder (school flute) lying down: P l (0.32 m). Colours: body, joint rings, finger holes.</summary>
        private static void MiscRecorder(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.32f, 0.1f, 0.8f), r = l * 0.04f;
            Rgba body = a.C(0, "#EDE2C8"), joint = a.C(1, "#8A5A3A"), hole = a.C(2, "#2A2420");
            Xf at = MatDiag * Xf.Move(-l * 0.5f, r * 1.05f, 0f);
            Xf ax = at * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Plain;
            new Profile().At(0.0001f, 0f, body).At(r * 1.1f, 0f, body).At(r * 1.2f, l * 0.03f, body).At(r * 0.88f, l * 0.1f, body).Crease(joint).At(r * 1.02f, l * 0.12f, joint)
                .At(r * 1.02f, l * 0.15f, joint).Crease(body).At(r * 0.86f, l * 0.16f, body).At(r * 0.92f, l * 0.6f, body).Crease(joint).At(r * 1.08f, l * 0.61f, joint)
                .At(r * 1.08f, l * 0.66f, joint).Crease(body).At(r * 1.05f, l * 0.67f, body).At(r * 1.08f, l * 0.9f, body).At(r * 0.9f, l * 0.97f, body).At(r * 0.6f, l, body)
                .At(0.0001f, l, body).Lathe(m, ax, 16, false, false);
            for (int k = 0; k < 7; k++)
            {
                float x = l * (0.2f + k * 0.055f) + (k >= 3 ? l * 0.035f : 0f);
                MiscDot(m, at, new P3(x, r * 0.93f, 0f), P3.Up, r * (k == 6 ? 0.22f : 0.3f), hole, 8);
            }
            Prim.Quad(m, at, new P3(l * 0.78f, r * 1.07f, -r * 0.3f), new P3(l * 0.81f, r * 1.07f, -r * 0.3f), new P3(l * 0.81f, r * 1.07f, r * 0.3f),
                new P3(l * 0.78f, r * 1.07f, r * 0.3f), P3.Up, hole);
        }

        /// <summary>A ballpoint pen, its cap posted on the end: P l (0.145 m). Colours: barrel, cap and clip, tip metal.</summary>
        private static void MiscPen(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.145f, 0.05f, 0.4f), r = l * 0.031f;
            Rgba barrel = a.C(0, "#F2F2EE"), cap = a.C(1, "#2E5EAA"), tip = a.C(2, "#C9CDD2");
            Xf at = MatDiag * Xf.Move(-l * 0.5f, r * 1.12f, 0f);
            Xf ax = at * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Metal;
            new Profile().At(0.0001f, 0f, tip).At(r * 0.25f, l * 0.01f, tip).At(r * 0.55f, l * 0.06f, tip).At(r * 0.6f, l * 0.08f, tip).Lathe(m, ax, 12, false, false);
            m.Surface = ItemSurface.Plain;
            new Profile().At(r * 0.6f, l * 0.08f, cap).At(r * 0.95f, l * 0.1f, cap).At(r, l * 0.2f, cap).Crease(barrel).At(r, l * 0.22f, barrel).At(r, l * 0.72f, barrel)
                .Lathe(m, ax, 14, false, false);
            new Profile().At(r * 1.12f, l * 0.66f, cap).At(r * 1.12f, l * 0.97f, cap).At(r * 0.8f, l, cap).At(0.0001f, l, cap).Lathe(m, ax, 14, true, false);
            Prim.Box(m, at * Xf.Move(l * 0.86f, r * 1.25f, 0f), l * 0.2f, r * 0.25f, r * 0.55f, cap.Darker(0.1f));
            Prim.Sphere(m, at * Xf.Move(l * 0.76f, r * 1.25f, 0f), r * 0.28f, cap.Darker(0.1f), 8);
        }

        /// <summary>A hexagonal pencil, sharpened, with ferrule and eraser: P l (0.18 m). Colours: paint, bare wood, graphite.</summary>
        private static void MiscPencil(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.18f, 0.03f, 0.4f), af = 0.0075f, R = af / MathF.Sqrt(3f);
            Rgba paint = a.C(0, "#F2C12E"), wood = a.C(1, "#E2C08A"), lead = a.C(2, "#3A3A3E");
            float cone = Math.Min(l * 0.12f, 0.02f), ferr = 0.012f, eras = 0.008f, body = l - cone - ferr - eras;
            Xf at = MatDiag * Xf.Move(-l * 0.5f, af * 0.5f, 0f);
            m.Surface = ItemSurface.Painted;
            MatHex(m, at * Xf.Move(eras + ferr, 0f, 0f) * Xf.RotZ(-90f), af, body, 0f, paint, paint);
            m.Surface = ItemSurface.Wood;
            new Profile().At(R * 0.98f, 0f, wood).At(R * 0.3f, cone * 0.75f, wood).Crease(lead).At(R * 0.3f, cone * 0.75f, lead).At(0.0001f, cone, lead)
                .Lathe(m, at * Xf.Move(l - cone, 0f, 0f) * Xf.RotZ(-90f), 12, false, false);
            m.Surface = ItemSurface.Metal;
            var p = new Profile();
            for (int k = 0; k <= 4; k++) p.At(R * (k % 2 == 0 ? 1.02f : 1.06f), ferr * k / 4f, Steel);
            p.Lathe(m, at * Xf.Move(eras, 0f, 0f) * Xf.RotZ(-90f), 12, false, false);
            m.Surface = ItemSurface.Rubber;
            new Profile().At(R * 0.98f, 0f, new Rgba(0.91f, 0.6f, 0.66f)).At(R * 0.98f, eras * 0.8f, new Rgba(0.91f, 0.6f, 0.66f)).At(R * 0.7f, eras, new Rgba(0.91f, 0.6f, 0.66f))
                .At(0.0001f, eras, new Rgba(0.91f, 0.6f, 0.66f)).Lathe(m, at * Xf.Move(eras, 0f, 0f) * Xf.RotZ(90f), 12, false, false);
        }

        /// <summary>A felt-tip marker, capped: P l (0.135 m). Colours: barrel, cap (and ink band), label panel.</summary>
        private static void MiscMarker(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.135f, 0.04f, 0.4f), r = l * 0.056f;
            Rgba barrel = a.C(0, "#F2F2EE"), cap = a.C(1, "#C0392B"), label = a.C(2, "#D9DCDF");
            Xf at = MatDiag * Xf.Move(-l * 0.5f, r * 1.1f, 0f);
            Xf ax = at * Xf.RotZ(-90f);
            m.Surface = ItemSurface.Plain;
            new Profile().At(0.0001f, 0f, cap).At(r * 0.85f, 0f, cap).At(r, l * 0.02f, cap).Crease(barrel).At(r, l * 0.03f, barrel).At(r, l * 0.66f, barrel)
                .Lathe(m, ax, 16, false, false);
            Prim.Lathe(m, ax, new[] { r * 1.004f, r * 1.004f }, new[] { l * 0.3f, l * 0.36f }, 16, cap, null, false, false);
            Prim.Lathe(m, ax, new[] { r * 1.003f, r * 1.003f }, new[] { l * 0.38f, l * 0.6f }, 16, label, null, false, false);
            new Profile().At(r * 1.1f, l * 0.62f, cap).At(r * 1.1f, l * 0.94f, cap).At(r * 0.85f, l, cap).At(0.0001f, l, cap).Lathe(m, ax, 16, true, false);
            Prim.Box(m, at * Xf.Move(l * 0.82f, r * 1.22f, 0f), l * 0.22f, r * 0.3f, r * 0.6f, cap.Darker(0.1f));
        }

        // ---------------------------------------------------------------- ornaments and household things

        /// <summary>A cup trophy on a stepped base with a blank plaque: P h (0.25 m). Colours: gilt metal, base, plaque.</summary>
        private static void MiscTrophy(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.25f, 0.05f, 1f) / 0.25f;
            Rgba gold = a.C(0, "#D4AF37"), base_ = a.C(1, "#3A2A22"), plaque = a.C(2, "#C9CDD2");
            Xf at = Xf.RotY(20f) * Xf.Scale(s);
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, at * Xf.Move(0f, 0.0175f, 0f), 0.085f, 0.035f, 0.085f, base_);
            Prim.Box(m, at * Xf.Move(0f, 0.045f, 0f), 0.066f, 0.02f, 0.066f, base_.Lighter(0.08f));
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(0f, 0.0175f, 0.0428f), 0.05f, 0.018f, 0.001f, plaque);
            new Profile().At(0.02f, 0.055f, gold).At(0.016f, 0.06f, gold).At(0.007f, 0.07f, gold).At(0.006f, 0.098f, gold).At(0.012f, 0.104f, gold).At(0.006f, 0.112f, gold)
                .At(0.01f, 0.122f, gold).At(0.03f, 0.14f, gold).At(0.046f, 0.175f, gold).At(0.056f, 0.215f, gold).At(0.058f, 0.222f, gold)
                .Crease(gold.Darker(0.25f)).At(0.053f, 0.222f, gold.Darker(0.25f)).At(0.042f, 0.175f, gold.Darker(0.3f)).At(0.0001f, 0.13f, gold.Darker(0.35f))
                .Lathe(m, at, 24, true, false);
            Prim.Torus(m, at * Xf.Move(0.052f, 0.172f, 0f) * Xf.RotZ(90f) * Xf.RotX(90f), 0.026f, 0.0042f, 14, 6, gold, 180f);
            Prim.Torus(m, at * Xf.Move(-0.052f, 0.172f, 0f) * Xf.RotZ(-90f) * Xf.RotX(90f), 0.026f, 0.0042f, 14, 6, gold, 180f);
        }

        /// <summary>A glazed vase with a band: P h (0.24 m), r (0.07). Colours: glaze, band, inside.</summary>
        private static void MiscVase(ItemMesh m, ShapeArgs a)
        {
            float h = MatSize(a, "h", 0.24f, 0.03f, 1.2f), r = MatSize(a, "r", 0.07f, 0.01f, 0.5f);
            Rgba glaze = a.C(0, "#3E6FA8"), band = a.C(1, "#E9D9B0"), inside = a.C(2, "#22324A");
            m.Surface = ItemSurface.Plain;
            new Profile().At(0.0001f, 0f, glaze).At(r * 0.45f, 0f, glaze).At(r * 0.5f, h * 0.03f, glaze).At(r * 0.85f, h * 0.25f, glaze).At(r * 0.98f, h * 0.4f, glaze)
                .Crease(band).At(r * 0.98f, h * 0.4f, band).At(r, h * 0.47f, band).At(r * 0.98f, h * 0.53f, band).Crease(glaze).At(r * 0.98f, h * 0.53f, glaze)
                .At(r * 0.88f, h * 0.64f, glaze).At(r * 0.45f, h * 0.8f, glaze).At(r * 0.37f, h * 0.88f, glaze).At(r * 0.48f, h * 0.97f, glaze).At(r * 0.52f, h, glaze)
                .Crease(inside).At(r * 0.46f, h, inside).At(r * 0.33f, h * 0.86f, inside).At(0.0001f, h * 0.8f, inside)
                .Lathe(m, Xf.Identity, 24, false, false);
        }

        /// <summary>A standing photo frame holding a simple landscape (no text): P h (0.2 m), w (0.15). Colours: frame, sky, hills.</summary>
        private static void MiscPictureFrame(ItemMesh m, ShapeArgs a)
        {
            float h = MatSize(a, "h", 0.2f, 0.03f, 1.2f), w = MatSize(a, "w", 0.15f, 0.03f, 1.2f), d = Math.Min(w, h) * 0.1f, b = Math.Min(w, h) * 0.12f;
            Rgba frame = a.C(0, "#6E4A2E"), sky = a.C(1, "#8DBBDC"), hills = a.C(2, "#5E8C4A");
            // Leaning back 10° on the back edge of its bottom.
            Xf world = Xf.RotY(24f), lean = Xf.Move(0f, 0f, d) * Xf.RotX(-10f) * Xf.Move(0f, 0f, d * 0.5f), at = world * lean;
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, at * Xf.Move(0f, b * 0.5f, 0f), w, b, d, frame);
            Prim.Box(m, at * Xf.Move(0f, h - b * 0.5f, 0f), w, b, d, frame);
            Prim.Box(m, at * Xf.Move(-w * 0.5f + b * 0.5f, h * 0.5f, 0f), b, h - 2f * b, d, frame);
            Prim.Box(m, at * Xf.Move(w * 0.5f - b * 0.5f, h * 0.5f, 0f), b, h - 2f * b, d, frame);
            Prim.Box(m, at * Xf.Move(0f, h * 0.5f, -d * 0.35f), w - b, h - b, d * 0.2f, frame.Darker(0.3f));
            P3 top = lean.Point(new P3(0f, h * 0.55f, -d * 0.45f)), foot = new P3(0f, d * 0.1f, top.Z - h * 0.32f);
            Prim.Box(m, world * MatFrame((top + foot) * 0.5f, top - foot), w * 0.2f, (top - foot).Length, d * 0.2f, frame.Darker(0.3f));
            m.Surface = ItemSurface.Matte;
            float iw = w * 0.5f - b, ih0 = b, ih1 = h - b, z = d * 0.05f;
            Prim.Quad(m, at, new P3(-iw, ih0, z), new P3(iw, ih0, z), new P3(iw, ih1, z), new P3(-iw, ih1, z), P3.Forward, White);
            float mw = iw * 0.82f, m0 = ih0 + (ih1 - ih0) * 0.09f, m1 = ih1 - (ih1 - ih0) * 0.09f;
            Prim.Quad(m, at, new P3(-mw, m0, z + 0.0004f), new P3(mw, m0, z + 0.0004f), new P3(mw, m1, z + 0.0004f), new P3(-mw, m1, z + 0.0004f), P3.Forward, sky);
            var hill = new List<float> { -mw, m0, mw, m0 };
            for (int k = 0; k <= 10; k++)
            {
                float t = 1f - k / 10f, x = -mw + 2f * mw * t;
                hill.Add(x);
                hill.Add(m0 + (m1 - m0) * (0.3f + 0.14f * MathF.Sin(t * 5.5f + 0.6f)));
            }
            Prim.Extrude(m, at * Xf.Move(0f, 0f, z + 0.0008f), hill.ToArray(), 0.0004f, hills, hills);
            Prim.Disc(m, at * Xf.Move(mw * 0.45f, m0 + (m1 - m0) * 0.75f, z + 0.001f) * Xf.RotX(90f), mw * 0.16f, 0f, 14, P3.Up, new Rgba(0.98f, 0.9f, 0.55f));
        }

        /// <summary>A twin-bell alarm clock: P r (0.05 m face radius). Colours: body, face, hands.</summary>
        private static void MiscClock(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "r", 0.05f, 0.01f, 0.4f) / 0.05f;
            Rgba body = a.C(0, "#C0392B"), face = a.C(1, "#F6F3EA"), hands = a.C(2, "#1E1E1E");
            float R = 0.05f, depth = 0.034f, cy = R + 0.012f;
            Xf at = Xf.RotY(22f) * Xf.Scale(s);
            Xf front = at * Xf.Move(0f, cy, -depth * 0.5f) * Xf.RotX(90f);
            m.Surface = ItemSurface.Painted;
            new Profile().At(0.0001f, 0f, body).At(R * 0.95f, 0f, body).At(R, depth * 0.12f, body).At(R, depth * 0.88f, body).At(R * 0.97f, depth, body)
                .Crease(Steel).At(R * 0.97f, depth, Steel).At(R * 0.9f, depth * 1.06f, Steel).At(R * 0.86f, depth * 1.02f, Steel).Lathe(m, front, 30, false, false);
            m.Surface = ItemSurface.Matte;
            Prim.Disc(m, front, R * 0.86f, depth * 1.02f, 30, P3.Up, face);
            for (int k = 0; k < 12; k++)
            {
                float len = k % 3 == 0 ? R * 0.14f : R * 0.08f, bw = k % 3 == 0 ? R * 0.03f : R * 0.018f;
                Xf tk = front * Xf.RotY(30f * k) * Xf.Move(R * 0.72f, depth * 1.02f + 0.0003f, 0f);
                Prim.Quad(m, tk, new P3(-len / 2, 0f, -bw), new P3(len / 2, 0f, -bw), new P3(len / 2, 0f, bw), new P3(-len / 2, 0f, bw), P3.Up, hands);
            }
            m.Surface = ItemSurface.Painted;
            foreach ((float ang, float len, float bw) hand in new[] { (60f, R * 0.45f, R * 0.045f), (-50f, R * 0.68f, R * 0.03f) })
            {
                Xf hx = front * Xf.Move(0f, depth * 1.02f + 0.0008f, 0f) * Xf.RotY(hand.ang - 90f);
                Prim.Quad(m, hx, new P3(-R * 0.08f, 0f, -hand.bw), new P3(hand.len, 0f, -hand.bw * 0.4f), new P3(hand.len, 0f, hand.bw * 0.4f), new P3(-R * 0.08f, 0f, hand.bw), P3.Up, hands);
            }
            Prim.Cylinder(m, front * Xf.Move(0f, depth * 1.02f, 0f), R * 0.06f, 0.002f, 10, hands);
            m.Surface = ItemSurface.Metal;
            foreach (float sx in new[] { -1f, 1f })
            {
                Xf bell = at * Xf.Move(sx * R * 0.62f, cy + R * 0.78f, 0f) * Xf.RotZ(-sx * 32f);
                Prim.Lathe(m, bell, new[] { R * 0.42f, R * 0.42f, R * 0.36f, R * 0.2f, 0.0001f }, new[] { 0f, R * 0.06f, R * 0.22f, R * 0.33f, R * 0.36f }, 18, Steel, null, true, false);
                Prim.Rod(m, at, new P3(sx * R * 0.2f, cy + R * 0.92f, 0f), new P3(sx * R * 0.55f, cy + R * 0.75f, 0f), R * 0.035f, 6, Steel);
                Prim.Rod(m, at, new P3(sx * R * 0.5f, 0f, 0f), new P3(sx * R * 0.62f, cy - R * 0.75f, 0f), R * 0.05f, 6, Steel);
            }
            Prim.Rod(m, at, new P3(0f, cy + R * 0.95f, 0f), new P3(0f, cy + R * 1.2f, 0f), R * 0.03f, 6, Steel);
            Prim.Sphere(m, at * Xf.Move(0f, cy + R * 1.22f, 0f), R * 0.07f, Steel, 8);
        }

        /// <summary>A terracotta pot with soil and a leafy plant (plant = 0 for an empty pot): P r (0.06 m), h (0.1). Colours: pot, soil, leaves.</summary>
        private static void MiscPlantPot(ItemMesh m, ShapeArgs a)
        {
            float r = MatSize(a, "r", 0.06f, 0.01f, 0.5f), h = MatSize(a, "h", 0.1f, 0.01f, 0.8f);
            Rgba pot = a.C(0, "#B5603C"), soil = a.C(1, "#4A3424"), leaf = a.C(2, "#4F8A3A");
            bool plant = a.P("plant", 1f) > 0f;
            m.Surface = ItemSurface.Matte;
            new Profile().At(0.0001f, 0f, pot).At(r * 0.72f, 0f, pot).At(r * 0.88f, h * 0.78f, pot).Crease(pot.Lighter(0.06f)).At(r, h * 0.8f, pot.Lighter(0.06f)).At(r, h, pot.Lighter(0.06f))
                .Crease(pot.Darker(0.25f)).At(r * 0.9f, h, pot.Darker(0.25f)).At(r * 0.86f, h * 0.88f, pot.Darker(0.3f)).Lathe(m, Xf.Identity, 24, false, false);
            Prim.Disc(m, Xf.Identity, r * 0.87f, h * 0.88f, 22, P3.Up, plant ? soil : pot.Darker(0.4f));
            if (!plant) return;
            m.Surface = ItemSurface.Plain;
            for (int k = 0; k < 9; k++)
            {
                float az = k * 137.5f + a.Rand(10 + k) * 20f, tilt = k < 3 ? 12f + 10f * k : 35f + 25f * a.Rand(20 + k), len = h * (0.55f + 0.35f * a.Rand(30 + k)) * (k < 3 ? 1.15f : 1f);
                Xf lf = Xf.Move(0f, h * 0.88f, 0f) * Xf.RotY(az) * Xf.RotZ(-tilt) * Xf.Move(0f, len * 0.5f, 0f);
                Prim.Ellipsoid(m, lf, len * 0.17f, len * 0.5f, len * 0.05f, MatTone(leaf, a.Rand(40 + k) - 0.5f, 0.2f), 10);
            }
        }

        /// <summary>A brass handbell with a wooden handle: P h (0.135 m). Colours: brass, handle, clapper.</summary>
        private static void MiscBell(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.135f, 0.03f, 0.6f) / 0.135f;
            Rgba brass = a.C(0, "#C9A24A"), wood = a.C(1, "#6E4A2E"), clapper = a.C(2, "#8A7A4A");
            Xf at = Xf.Scale(s);
            m.Surface = ItemSurface.Metal;
            Prim.Lathe(m, at, new[] { 0.045f, 0.046f, 0.04f, 0.032f, 0.028f, 0.024f, 0.012f, 0.0001f }, new[] { 0f, 0.004f, 0.015f, 0.035f, 0.055f, 0.065f, 0.072f, 0.073f }, 26, brass, null, false, false);
            Prim.Lathe(m, at, new[] { 0.0001f, 0.02f, 0.026f, 0.034f, 0.041f }, new[] { 0.063f, 0.056f, 0.04f, 0.018f, 0f }, 26, brass.Darker(0.35f), null, false, false);
            Prim.Lathe(m, at, new[] { 0.041f, 0.045f }, new[] { 0f, 0f }, 26, brass.Darker(0.1f), null, false, false);
            Prim.Rod(m, at, new P3(0f, 0.06f, 0f), new P3(0f, 0.02f, 0f), 0.002f, 6, clapper);
            Prim.Sphere(m, at * Xf.Move(0f, 0.017f, 0f), 0.007f, clapper, 10);
            m.Surface = ItemSurface.Wood;
            new Profile().At(0.009f, 0.072f, wood).At(0.007f, 0.08f, wood).At(0.0065f, 0.09f, wood).At(0.0095f, 0.105f, wood).At(0.011f, 0.122f, wood).At(0.008f, 0.132f, wood)
                .At(0.0001f, 0.135f, wood).Lathe(m, at, 16, true, false);
        }

        /// <summary>A padlock with a keyhole: P h (0.07 m incl. shackle). Colours: body (brass), shackle, keyhole.</summary>
        private static void MiscPadlock(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "h", 0.07f, 0.02f, 0.4f) / 0.07f;
            Rgba body = a.C(0, "#C9A24A"), shackle = a.C(1, "#C9CDD2"), hole = a.C(2, "#2A2420");
            Xf at = Xf.RotY(18f) * Xf.Scale(s);
            float w = 0.05f, bh = 0.042f, d = 0.022f, R = 0.0155f, sr = 0.0036f;
            m.Surface = ItemSurface.Metal;
            Prim.RoundBox(m, at * Xf.Move(0f, bh * 0.5f, 0f), w, bh, d, 0.35f, body, 16);
            Prim.Torus(m, at * Xf.Move(0f, bh + 0.008f, 0f) * Xf.RotX(-90f), R, sr, 16, 7, shackle, 180f);
            foreach (float sx in new[] { -1f, 1f }) Prim.Rod(m, at, new P3(sx * R, bh - 0.004f, 0f), new P3(sx * R, bh + 0.008f, 0f), sr, 8, shackle, false);
            m.Surface = ItemSurface.Plain;
            MiscDot(m, at, new P3(0f, bh * 0.52f, d * 0.5f + 0.0004f), P3.Forward, 0.0042f, hole, 12);
            Prim.Quad(m, at, new P3(-0.0018f, bh * 0.52f, d * 0.5f + 0.0004f), new P3(0.0018f, bh * 0.52f, d * 0.5f + 0.0004f), new P3(0.0026f, bh * 0.3f, d * 0.5f + 0.0004f),
                new P3(-0.0026f, bh * 0.3f, d * 0.5f + 0.0004f), P3.Forward, hole);
            Prim.Torus(m, at * Xf.Move(0f, bh * 0.45f, d * 0.5f) * Xf.RotX(90f), 0.0085f, 0.0009f, 18, 4, body.Lighter(0.25f));
        }

        /// <summary>A pair of handcuffs lying flat: P r (0.032 m cuff radius). Colours: steel, chain, keyholes.</summary>
        private static void MiscHandcuffs(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "r", 0.032f, 0.01f, 0.2f) / 0.032f;
            Rgba steel = a.C(0, "#B2B8BE"), link = a.C(1, "#9AA1A8"), hole = a.C(2, "#2A2A2C");
            Xf at = MatDiag * Xf.Scale(s);
            m.Surface = ItemSurface.Metal;
            float R = 0.032f, off = 0.058f;
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim.Torus(m, at * Xf.Move(sx * off, 0.007f, 0f) * Xf.Scale(1f, 1.7f, 1f), R, 0.004f, 30, 6, steel);
                Xf box = at * Xf.Move(sx * (off - R - 0.004f), 0.008f, 0f);
                Prim.RoundBox(m, box, 0.022f, 0.016f, 0.018f, 0.3f, steel.Darker(0.08f), 12);
                MiscDot(m, box, new P3(0f, 0.0082f, 0.002f), P3.Up, 0.0022f, hole, 8);
                Prim.Cylinder(m, at * Xf.Move(sx * 0.018f, 0.002f, 0f), 0.003f, 0.012f, 8, link);
            }
            for (int k = 0; k < 2; k++)
                Prim.Torus(m, at * Xf.Move(-0.006f + k * 0.012f, 0.012f, 0f) * (k == 0 ? Xf.RotX(90f) : Xf.Identity) * Xf.Scale(1.5f, 1f, 1f), 0.0045f, 0.0014f, 12, 5, link);
        }

        /// <summary>A clothes hanger lying flat, wire by default (wood = 1 for a wooden one): P w (0.42 m). Colours: wire or hook, wood, unused.</summary>
        private static void MiscHanger(ItemMesh m, ShapeArgs a)
        {
            float w = MatSize(a, "w", 0.42f, 0.1f, 1f), s = w / 0.42f;
            Rgba wire = a.C(0, "#B9BEC4"), wood = a.C(1, "#A86F3C");
            bool wooden = a.Flag("wood");
            float r = (wooden ? 0.0022f : 0.0026f) * s;
            Xf at = Xf.RotY(-6f) * Xf.Move(0f, r, 0.06f * s) * Xf.Scale(s);
            P3 F(float x, float y) => new P3(x, 0f, -y);
            m.Surface = ItemSurface.Metal;
            var hook = new List<P3>();
            const float hc = 0.165f, hr = 0.022f;
            for (int i = 0; i <= 12; i++)
            {
                float th = (200f - 290f * i / 12f) * MathF.PI / 180f;
                hook.Add(F(hr * MathF.Cos(th), hc + hr * MathF.Sin(th)));
            }
            hook.Add(F(0f, 0.125f));
            if (!wooden)
            {
                hook.Add(F(0f, 0.115f));
                hook.Add(F(-0.08f, 0.075f));
                hook.Add(F(-0.2f, 0.012f));
                hook.Add(F(-0.208f, 0.002f));
                hook.Add(F(-0.2f, 0f));
                hook.Add(F(0.2f, 0f));
                hook.Add(F(0.208f, 0.002f));
                hook.Add(F(0.2f, 0.012f));
                hook.Add(F(0.08f, 0.075f));
                hook.Add(F(0.004f, 0.113f));
                Prim.Tube(m, at, hook.ToArray(), new[] { 0.0026f }, 6, wire);
                return;
            }
            hook.Add(F(0f, 0.095f));
            Prim.Tube(m, at, hook.ToArray(), new[] { 0.002f }, 6, wire);
            m.Surface = ItemSurface.Wood;
            var bar = new P3[11];
            for (int i = 0; i <= 10; i++)
            {
                float t = i / 10f * 2f - 1f;
                bar[i] = F(t * 0.21f, 0.09f - 0.07f * t * t);
            }
            Prim.Tube(m, at * Xf.Move(0f, 0.006f, 0f), bar, new[] { 0.008f, 0.0095f, 0.011f, 0.012f, 0.012f, 0.012f, 0.012f, 0.012f, 0.011f, 0.0095f, 0.008f }, 8, wood);
            Prim.Rod(m, at * Xf.Move(0f, 0.003f, 0f), F(-0.19f, 0.03f), F(0.19f, 0.03f), 0.003f, 6, wood);
        }

        /// <summary>A jewellery box, lid open on a velvet tray with a ring: P w (0.14 m). Colours: box, velvet lining, gilt trim and ring.</summary>
        private static void MiscJewelryBox(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "w", 0.14f, 0.04f, 0.6f) / 0.14f;
            Rgba box = a.C(0, "#6E2F3A"), velvet = a.C(1, "#9E1F2E"), gilt = a.C(2, "#D4AF37");
            float w = 0.14f, d = 0.09f, h = 0.055f, t = 0.006f, lh = 0.022f;
            Xf at = Xf.RotY(16f) * Xf.Scale(s);
            m.Surface = ItemSurface.Leather;
            Prim.Box(m, at * Xf.Move(0f, t * 0.5f + 0.004f, 0f), w, t, d, box);
            Prim.Box6(m, at * Xf.Move(0f, h * 0.5f + 0.002f, d * 0.5f - t * 0.5f), w, h - 0.004f, t, box, box, box, box, box, velvet);
            Prim.Box6(m, at * Xf.Move(0f, h * 0.5f + 0.002f, -d * 0.5f + t * 0.5f), w, h - 0.004f, t, box, box, box, box, velvet, box);
            Prim.Box6(m, at * Xf.Move(-w * 0.5f + t * 0.5f, h * 0.5f + 0.002f, 0f), t, h - 0.004f, d - 2f * t, velvet, box, box, box, box, box);
            Prim.Box6(m, at * Xf.Move(w * 0.5f - t * 0.5f, h * 0.5f + 0.002f, 0f), t, h - 0.004f, d - 2f * t, box, velvet, box, box, box, box);
            m.Surface = ItemSurface.Fabric;
            foreach (float sz in new[] { -1f, 1f })
                Prim.Blob(m, at * Xf.Move(0f, h * 0.62f, sz * (d - 2f * t) * 0.25f), (w - 2f * t) * 0.49f, h * 0.12f, (d - 2f * t) * 0.24f, 0.6f, 0.15f, 14, velvet);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, at * Xf.Move(-w * 0.12f, h * 0.76f, 0f) * Xf.RotX(90f) * Xf.RotY(15f), 0.011f, 0.0022f, 18, 5, gilt);
            Prim.Sphere(m, at * Xf.Move(-w * 0.12f, h * 0.76f + 0.014f, 0f), 0.0045f, new Rgba(0.75f, 0.9f, 1f), 10);
            Prim.Box(m, at * Xf.Move(0f, h - 0.004f, d * 0.5f + 0.0012f), 0.016f, 0.012f, 0.0025f, gilt);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Prim.Sphere(m, at * Xf.Move(sx * w * 0.42f, 0.004f, sz * d * 0.4f), 0.005f, gilt, 8);
            Xf lid = at * Xf.Move(0f, h - 0.002f, -d * 0.5f) * Xf.RotX(-108f);
            m.Surface = ItemSurface.Leather;
            Prim.Box6(m, lid * Xf.Move(0f, lh * 0.5f, d * 0.5f), w, lh, d, box, box, box, velvet, box, box);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, lid * Xf.Move(0f, lh * 0.5f, d + 0.0012f), w * 0.9f, 0.003f, 0.0012f, gilt);
        }

        // ---------------------------------------------------------------- fishing, trapping and camping

        /// <summary>A snap mousetrap, set, with cheese on the pedal: P l (0.1 m). Colours: wood, wire, bait.</summary>
        private static void MiscMousetrap(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.1f, 0.04f, 0.4f) / 0.1f;
            Rgba wood = a.C(0, "#D2A86A"), wire = a.C(1, "#B9BEC4"), bait = a.C(2, "#F2C94C");
            const float L = 0.1f, W = 0.048f, T = 0.009f;
            Xf at = Xf.RotY(-16f) * Xf.Scale(s);
            m.Surface = ItemSurface.Wood;
            Prim.Box(m, at * Xf.Move(0f, T * 0.5f, 0f), L, T, W, wood);
            for (int k = 0; k < 4; k++)
            {
                float z = -W * 0.36f + k * W * 0.23f + (a.Rand(70 + k) - 0.5f) * W * 0.08f, hw = W * 0.012f;
                Prim.Quad(m, at, new P3(-L * 0.49f, T + 0.0002f, z - hw), new P3(L * 0.49f, T + 0.0002f, z - hw * 0.5f),
                    new P3(L * 0.49f, T + 0.0002f, z + hw * 0.5f), new P3(-L * 0.49f, T + 0.0002f, z + hw), P3.Up, wood.Darker(0.14f));
            }
            m.Surface = ItemSurface.Metal;
            foreach (float sz in new[] { -1f, 1f })
            {
                for (int k = 0; k < 4; k++)
                    Prim.Torus(m, at * Xf.Move(-0.004f, T + 0.0047f, sz * (W * 0.12f + k * 0.0024f)) * Xf.RotX(90f), 0.0038f, 0.001f, 10, 4, wire);
                Prim.Rod(m, at, new P3(-0.002f, T + 0.001f, sz * W * 0.2f), new P3(0.012f, T + 0.0008f, sz * W * 0.3f), 0.0009f, 5, wire);
            }
            var hammer = new[]
            {
                new P3(-0.004f, T + 0.0085f, -W * 0.2f), new P3(-0.012f, T + 0.0035f, -W * 0.4f), new P3(-L * 0.44f, T + 0.0013f, -W * 0.4f),
                new P3(-L * 0.44f, T + 0.0013f, W * 0.4f), new P3(-0.012f, T + 0.0035f, W * 0.4f), new P3(-0.004f, T + 0.0085f, W * 0.2f)
            };
            Prim.Tube(m, at, hammer, new[] { 0.0012f }, 6, wire);
            Prim.Rod(m, at, new P3(-L * 0.46f, T + 0.0024f, 0f), new P3(L * 0.14f, T + 0.0032f, 0f), 0.0009f, 5, wire);
            Prim.Box(m, at * Xf.Move(-L * 0.47f, T + 0.0012f, 0f), 0.003f, 0.0024f, 0.007f, wire.Darker(0.1f));
            Prim.Box(m, at * Xf.Move(L * 0.24f, T + 0.0028f, 0f), 0.024f, 0.0014f, 0.021f, Brass);
            Prim.Box(m, at * Xf.Move(L * 0.13f, T + 0.0028f, 0f), 0.004f, 0.004f, 0.006f, Brass.Darker(0.15f));
            m.Surface = ItemSurface.Matte;
            Xf cheese = at * Xf.Move(L * 0.245f, T + 0.0035f, 0f) * Xf.RotY(28f);
            Prim.Extrude(m, cheese * Xf.Move(-0.008f, 0f, 0f), new[] { 0f, 0f, 0.016f, 0f, 0f, 0.011f }, 0.013f, bait, bait.Darker(0.08f));
            MiscDot(m, cheese, new P3(-0.004f, 0.004f, 0.0066f), P3.Forward, 0.0016f, bait.Darker(0.3f), 8);
            MiscDot(m, cheese, new P3(-0.0005f, 0.0015f, 0.0066f), P3.Forward, 0.0011f, bait.Darker(0.3f), 8);
        }

        /// <summary>A treble hook hanging along −Y from its eye at the origin; <paramref name="s"/> is the shank length.</summary>
        private static void MiscTreble(ItemMesh m, Xf xf, float s, Rgba c)
        {
            float wr = s * 0.045f, br = s * 0.3f;
            Prim.Torus(m, xf * Xf.Move(0f, br * 0.4f, 0f) * Xf.RotX(90f), br * 0.4f, wr, 10, 4, c);
            Prim.Rod(m, xf, P3.Zero, new P3(0f, -s, 0f), wr, 5, c);
            for (int k = 0; k < 3; k++)
            {
                Xf hk = xf * Xf.RotY(120f * k + 30f);
                var path = new P3[8];
                var rad = new float[8];
                for (int i = 0; i < 6; i++)
                {
                    float th = MathF.PI * (1f + i / 5f);
                    path[i] = new P3(br * 0.5f + br * 0.5f * MathF.Cos(th), -s + br * 0.5f * MathF.Sin(th), 0f);
                    rad[i] = wr;
                }
                path[6] = new P3(br, -s + br * 0.45f, 0f);
                rad[6] = wr * 0.85f;
                path[7] = new P3(br * 0.9f, -s + br * 0.68f, 0f);
                rad[7] = wr * 0.2f;
                Prim.Tube(m, hk, path, rad, 5, c);
                Prim.Tube(m, hk, new[] { new P3(br * 0.97f, -s + br * 0.5f, 0f), new P3(br * 0.8f, -s + br * 0.3f, 0f) }, new[] { wr * 0.8f, wr * 0.15f }, 4, c);
            }
        }

        /// <summary>A crankbait lure on its side with a clear diving lip and two treble hooks: P l (0.07 m body). Colours: back, belly, eyes.</summary>
        private static void MiscFishingLure(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "l", 0.07f, 0.02f, 0.3f) / 0.07f;
            Rgba back = a.C(0, "#2E7D4F"), belly = a.C(1, "#F2E27A"), eye = a.C(2, "#E8A020");
            const float L = 0.07f, H = 0.026f, T = 0.017f;
            // On its side, rolled a little onto its belly: back towards −Z, belly towards +Z, nose towards +X.
            Xf at = Xf.RotY(-14f) * Xf.Scale(s) * Xf.RotX(32f);
            m.Surface = ItemSurface.Plain;
            Prim.Blob(m, at, L * 0.5f, T * 0.5f, H * 0.5f, 0.95f, 0.9f, 22, back, u =>
            {
                Rgba c = Mix(back, belly, MatClamp((u.Z + 0.3f) / 0.6f, 0f, 1f));
                bool bar = u.Z < 0.25f && u.X < 0.55f && u.X > -0.75f && MathF.Sin(u.X * 15f) > 0.55f;
                return bar ? c.Darker(0.35f) : c;
            });
            foreach (float sy in new[] { -1f, 1f })
            {
                float ys = T * 0.5f * MathF.Sqrt(1f - 0.36f - 0.06f);
                Prim.Sphere(m, at * Xf.Move(L * 0.3f, sy * (ys - 0.0012f), -H * 0.12f), 0.0034f, eye, 10);
                Prim.Sphere(m, at * Xf.Move(L * 0.31f, sy * (ys + 0.0007f), -H * 0.12f), 0.0017f, Black, 8);
            }
            m.Surface = ItemSurface.Glass;
            Prim.Blob(m, at * Xf.Move(L * 0.5f, 0f, H * 0.2f) * Xf.RotY(-40f) * Xf.Move(0.011f, 0f, 0f), 0.013f, 0.0085f, 0.0009f, 0.6f, 0.3f, 12,
                new Rgba(0.86f, 0.92f, 0.95f));
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, at * Xf.Move(L * 0.47f, 0f, H * 0.06f) * Xf.RotX(90f), 0.0022f, 0.0006f, 10, 4, Steel);
            float zb = H * 0.5f * MathF.Sqrt(1f - 0.24f * 0.24f * 4f);
            MiscTreble(m, at * MatFrame(new P3(L * 0.12f, 0f, zb), new P3(0.75f, 0f, -0.66f)), 0.017f, Steel);
            MiscTreble(m, at * Xf.Move(-L * 0.5f, 0f, 0f) * Xf.RotZ(-90f) * Xf.RotY(60f), 0.017f, Steel);
        }

        /// <summary>Eyed, barbed fishing hooks scattered flat: P count (1..8, default 3), l (0.03 m). Colours: metal.</summary>
        private static void MiscHook(ItemMesh m, ShapeArgs a)
        {
            int n = MatCount(a, 3);
            float L = MatSize(a, "l", 0.03f, 0.008f, 0.15f), wr = L * 0.03f, rho = L * 0.2f;
            Rgba metal = a.C(0, "#8E9298");
            m.Surface = ItemSurface.Metal;
            P3 F(float u, float v) => new P3(u, 0f, -v);
            List<P3> spots = MatScatter(n, L * 0.5f, a, 50);
            for (int i = 0; i < n; i++)
            {
                Xf at = Xf.Move(spots[i].X, wr, spots[i].Z) * Xf.RotY(a.Rand(60 + i) * 360f + 20f) * Xf.Move(-L * 0.35f, 0f, -rho);
                var path = new List<P3> { F(0f, 0f) };
                var rad = new List<float> { wr };
                for (int k = 0; k <= 8; k++)
                {
                    float th = (-90f + 180f * k / 8f) * MathF.PI / 180f;
                    path.Add(F(L * 0.7f + rho * MathF.Cos(th), rho + rho * MathF.Sin(th)));
                    rad.Add(wr);
                }
                path.Add(F(L * 0.58f, 2f * rho * 0.99f));
                rad.Add(wr * 0.85f);
                path.Add(F(L * 0.48f, 2f * rho * 0.95f));
                rad.Add(wr * 0.15f);
                Prim.Tube(m, at, path.ToArray(), rad.ToArray(), 6, metal);
                Prim.Tube(m, at, new[] { F(L * 0.53f, 2f * rho * 0.97f), F(L * 0.58f, 2f * rho * 0.76f) }, new[] { wr * 0.8f, wr * 0.15f }, 4, metal);
                Prim.Torus(m, at * Xf.Move(-L * 0.07f + wr * 0.5f, 0f, 0f), L * 0.07f, wr, 12, 5, metal);
            }
        }

        /// <summary>A landing net lying flat: hoop, netting and handle: P r (0.2 m hoop radius), l (0.6 m handle). Colours: frame, netting, grip.</summary>
        private static void MiscNet(ItemMesh m, ShapeArgs a)
        {
            float R = MatSize(a, "r", 0.2f, 0.05f, 0.6f), hl = MatSize(a, "l", 0.6f, 0.1f, 2f), fr = R * 0.035f, hr = MatClamp(R * 0.06f, 0.006f, 0.02f);
            Rgba frame = a.C(0, "#8A9096"), net = a.C(1, "#7C8A5A"), grip = a.C(2, "#202022");
            Xf at = MatDiag * Xf.Move(hl * 0.5f, 0f, 0f);
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, at * Xf.Move(0f, fr, 0f), R, fr, 36, 6, frame);
            Prim.Rod(m, at, new P3(-R * 0.97f, hr, 0f), new P3(-R - hl, hr, 0f), hr, 10, frame);
            Prim.Rod(m, at, new P3(-R * 0.86f, fr, 0f), new P3(-R * 1.08f, hr, 0f), hr * 1.15f, 8, frame.Darker(0.15f));
            m.Surface = ItemSurface.Rubber;
            Prim.Rod(m, at, new P3(-R - hl * 0.62f, hr, 0f), new P3(-R - hl, hr, 0f), hr * 1.25f, 10, grip);
            // The netting: a shallow mound inside the hoop, its lattice coloured into a fine grid turned 45°.
            m.Surface = ItemSurface.Fabric;
            const int G = 16;
            float step = 2f * R / G, dome = R * 0.22f, c45 = MathF.Sqrt(0.5f), rim = R * 0.97f;
            var idx = new int[G + 1, G + 1];
            var outside = new bool[G + 1, G + 1];
            for (int i = 0; i <= G; i++)
                for (int j = 0; j <= G; j++)
                {
                    float u = -R + step * i, v = -R + step * j, x = (u - v) * c45, z = (u + v) * c45, d = MathF.Sqrt(x * x + z * z);
                    if (d > rim)
                    {
                        x *= rim / d;
                        z *= rim / d;
                        d = rim;
                        outside[i, j] = true;
                    }
                    float y = fr * 0.8f + dome * (1f - d * d / (R * R));
                    P3 nrm = new P3(2f * dome * x / (R * R), 1f, 2f * dome * z / (R * R)).Normalized(P3.Up);
                    bool line = i % 2 == 0 || j % 2 == 0;
                    idx[i, j] = m.Vertex(at.Point(new P3(x, y, z)), at.Normal(nrm), line ? net : net.Darker(0.62f));
                }
            for (int i = 0; i < G; i++)
                for (int j = 0; j < G; j++)
                {
                    if (outside[i, j] && outside[i + 1, j] && outside[i, j + 1] && outside[i + 1, j + 1]) continue;
                    m.Quad(idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1]);
                }
        }

        /// <summary>A steel jaw trap, set open, with springs and a short chain: P w (0.15 m jaw spread). Colours: jaws and frame, springs and chain, pan.</summary>
        private static void MiscTrap(ItemMesh m, ShapeArgs a)
        {
            float s = MatSize(a, "w", 0.15f, 0.05f, 0.6f) / 0.15f;
            Rgba steel = a.C(0, "#5C5F62"), spring = a.C(1, "#86817A"), pan = a.C(2, "#8A6A44");
            const float R = 0.075f, ls = 0.1f;
            Xf at = Xf.RotY(-22f) * Xf.Scale(s) * Xf.Move(-0.02f, 0f, 0f);
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, at * Xf.Move(0f, 0.003f, 0f), 2f * R + 0.02f, 0.006f, 0.014f, steel.Darker(0.15f));
            Prim.Cylinder(m, at * Xf.Move(0f, 0.006f, 0f), R * 0.42f, 0.003f, 20, pan);
            Prim.Box(m, at * Xf.Move(0f, 0.0095f, -R * 0.62f), 0.006f, 0.002f, R * 0.42f, steel);
            for (int j = 0; j < 2; j++)
            {
                Xf jaw = at * Xf.RotY(180f * j) * Xf.Move(0f, 0.007f, 0f);
                Prim.Torus(m, jaw * Xf.Scale(1f, 0.8f, 1f), R, 0.006f, 18, 5, steel, 180f);
                // A sawtooth along the inner edge, lying flat with the open jaw.
                for (int k = 0; k < 10; k++)
                {
                    float t0 = MathF.PI * k / 10f, t1 = MathF.PI * (k + 1) / 10f, tm = (t0 + t1) * 0.5f, ri = R - 0.004f, rt = R - 0.018f;
                    var tooth = new[] { ri * MathF.Cos(t0), -ri * MathF.Sin(t0), ri * MathF.Cos(t1), -ri * MathF.Sin(t1), rt * MathF.Cos(tm), -rt * MathF.Sin(tm) };
                    Prim.Extrude(m, jaw * Xf.RotX(-90f), tooth, 0.004f, steel.Lighter(0.12f), steel);
                }
            }
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim.Box(m, at * Xf.Move(sx * R, 0.008f, 0f), 0.01f, 0.012f, 0.016f, steel);
                Prim.Box(m, at * Xf.Move(sx * (R + ls * 0.5f), 0.0025f, 0f), ls, 0.003f, 0.016f, spring);
                float dy = 0.0105f, len = MathF.Sqrt(ls * ls + dy * dy), ang = MathF.Atan2(dy, ls) * 180f / MathF.PI;
                Prim.Box(m, at * Xf.Move(sx * (R + ls * 0.5f), 0.0107f, 0f) * Xf.RotZ(-sx * ang), len, 0.003f, 0.016f, spring);
                Prim.Box(m, at * Xf.Move(sx * (R + ls), 0.0045f, 0f), 0.006f, 0.007f, 0.016f, spring.Darker(0.1f));
                Prim.Torus(m, at * Xf.Move(sx * R * 1.03f, 0.011f, 0f) * Xf.Scale(1f, 1f, 1.5f) * Xf.RotZ(90f), 0.0085f, 0.0022f, 12, 4, spring);
            }
            for (int k = 0; k < 6; k++)
            {
                float beta = 14f * k, br = beta * MathF.PI / 180f, d = 0.014f * k;
                bool edge = k % 2 == 1;
                Xf link = at * Xf.Move(R + ls + 0.012f + d * MathF.Cos(br * 0.5f), edge ? 0.0098f : 0.0018f, d * MathF.Sin(br * 0.5f))
                    * Xf.RotY(-beta * 0.5f) * (edge ? Xf.RotX(90f) : Xf.Identity) * Xf.Scale(1.6f, 1f, 1f);
                Prim.Torus(m, link, 0.0062f, 0.0017f, 10, 4, spring);
            }
            Prim.Torus(m, at * Xf.Move(R + ls + 0.012f + 0.084f * MathF.Cos(35f * MathF.PI / 180f) + 0.012f, 0.0024f, 0.084f * MathF.Sin(35f * MathF.PI / 180f) + 0.006f),
                0.016f, 0.0024f, 18, 5, spring);
        }

        /// <summary>A sleeping bag rolled on its side with two straps: P l (0.42 m), r (0.13). Colours: shell, straps, lining.</summary>
        private static void MiscSleepingBag(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.42f, 0.1f, 1.2f), r = MatSize(a, "r", 0.13f, 0.04f, 0.4f);
            Rgba shell = a.C(0, "#2F6E9E"), strap = a.C(1, "#1E1E20"), lining = a.C(2, "#C9B48A");
            Xf at = Xf.RotY(-10f) * Xf.Move(0f, r * 0.95f, 0f) * Xf.Scale(1f, 0.95f, 1f) * Xf.RotZ(-90f);
            float[] straps = { -l * 0.27f, l * 0.27f };
            const int N = 24;
            var rr = new float[N + 1];
            var yy = new float[N + 1];
            var cc = new Rgba[N + 1];
            for (int i = 0; i <= N; i++)
            {
                float t = i / (float)N, y = -l * 0.5f + l * t, f = 0.975f + 0.025f * MathF.Cos(t * MathF.PI * 2f * 5f);
                foreach (float ys in straps) f -= 0.05f * MathF.Exp(-(y - ys) * (y - ys) / (0.0006f + l * l * 0.002f));
                if (i == 0 || i == N) f *= 0.9f;
                else if (i == 1 || i == N - 1) f *= 0.975f;
                rr[i] = r * f;
                yy[i] = y;
                cc[i] = f < 0.955f && i > 0 && i < N ? shell.Darker(0.12f) : shell;
            }
            m.Surface = ItemSurface.Fabric;
            Prim.Lathe(m, at, rr, yy, 22, shell, cc, false, false);
            MatBands(m, at, l * 0.5f, true, new[] { r * 0.9f, r * 0.74f, r * 0.7f, r * 0.5f, r * 0.46f, r * 0.27f, r * 0.23f, 0.0001f },
                new[] { shell.Darker(0.08f), lining, shell.Darker(0.25f), lining.Darker(0.08f), shell.Darker(0.3f), lining.Darker(0.15f), shell.Darker(0.35f) }, 22);
            Prim.Disc(m, at, r * 0.9f, -l * 0.5f, 22, new P3(0f, -1f, 0f), shell.Darker(0.1f));
            var ridge = new P3[9];
            float ra = 1.9f, ca = MathF.Cos(ra), sa = MathF.Sin(ra);
            for (int i = 0; i < 9; i++)
            {
                float y = -l * 0.48f + l * 0.96f * i / 8f, t = (y + l * 0.5f) / l, rad = r * (0.985f + 0.02f * MathF.Cos(t * MathF.PI * 10f));
                ridge[i] = new P3(rad * ca, y, rad * sa);
            }
            Prim.Tube(m, at, ridge, new[] { r * 0.03f }, 5, shell.Darker(0.18f));
            foreach (float ys in straps)
            {
                float rs = r * 0.99f, sw = MatClamp(l * 0.06f, 0.012f, 0.04f);
                Prim.Lathe(m, at, new[] { rs * 0.97f, rs, rs, rs * 0.97f }, new[] { ys - sw * 0.5f, ys - sw * 0.5f, ys + sw * 0.5f, ys + sw * 0.5f }, 22, strap, null, false, false);
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, at * MatFrame(new P3(-rs * 0.5f, ys, rs * 0.866f), new P3(-0.5f, 0f, 0.866f)), sw * 1.3f, 0.006f, sw * 1.5f, strap.Lighter(0.18f));
                m.Surface = ItemSurface.Fabric;
            }
        }

        /// <summary>A tent in its stuff sack: drawstring end with a cord lock, two compression straps and a carry handle: P l (0.5 m), r (0.085). Colours: sack, straps and cord, end trim.</summary>
        private static void MiscTentBag(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.5f, 0.15f, 1.2f), r = MatSize(a, "r", 0.085f, 0.03f, 0.3f);
            Rgba sack = a.C(0, "#5E7A3A"), strap = a.C(1, "#1E1E20"), trim = a.C(2, "#3A3A3C");
            Xf at = Xf.RotY(-12f) * Xf.Move(0f, r * 0.92f, 0f) * Xf.Scale(1f, 0.92f, 1f);
            float ph = a.Rand(80) * 6.28f, e = r * 0.45f, neck = r * 0.9f;
            var xs = new List<float>();
            var rs = new List<float>();
            var ws = new List<float>();
            foreach (float phi in new[] { 0.02f, 0.5f, 1.0f, 1.57f })
            {
                xs.Add(-l * 0.5f + e * (1f - MathF.Cos(phi)));
                rs.Add(r * MathF.Sin(phi) + 0.0005f);
                ws.Add(0f);
            }
            for (int i = 1; i <= 10; i++)
            {
                float x = -l * 0.5f + e + (l - e - neck) * i / 10f, f = 1f;
                foreach (float xs0 in new[] { -l * 0.2f, l * 0.2f }) f -= 0.05f * MathF.Exp(-(x - xs0) * (x - xs0) / (r * r * 0.08f));
                xs.Add(x);
                rs.Add(r * f);
                ws.Add(1f);
            }
            float x1 = l * 0.5f - neck;
            xs.Add(x1 + neck * 0.4f); rs.Add(r * 0.8f); ws.Add(3f);
            xs.Add(x1 + neck * 0.75f); rs.Add(r * 0.5f); ws.Add(5f);
            xs.Add(x1 + neck); rs.Add(r * 0.3f); ws.Add(6f);
            xs.Add(x1 + neck + r * 0.12f); rs.Add(r * 0.42f); ws.Add(8f);
            xs.Add(x1 + neck + r * 0.22f); rs.Add(r * 0.46f); ws.Add(9f);
            xs.Add(x1 + neck + r * 0.09f); rs.Add(r * 0.34f); ws.Add(9f);
            int rings = xs.Count;
            const int around = 24;
            m.Surface = ItemSurface.Fabric;
            MiscLoft(m, at, rings, around, (i, j) =>
            {
                float th = 2f * MathF.PI * j / around, x = xs[i];
                float wob = ws[i] <= 1f
                    ? ws[i] * (0.03f * MathF.Sin(3f * th + 5f * x / l + ph) + 0.02f * MathF.Sin(2f * th - 9f * x / l))
                    : 0.025f * ws[i] * MathF.Sin(7f * th + ph);
                float rad = rs[i] * (1f + wob);
                return new P3(x, rad * MathF.Cos(th), rad * MathF.Sin(th));
            }, (i, j) =>
            {
                if (i < 4) return trim;
                float th = 2f * MathF.PI * j / around;
                return ws[i] > 1f ? (MathF.Sin(7f * th + ph) < 0f ? sack.Darker(0.22f) : sack) : sack;
            });
            Prim.Disc(m, at * Xf.Move(x1 + neck + r * 0.08f, 0f, 0f) * Xf.RotZ(-90f), r * 0.38f, 0f, 16, P3.Up, sack.Darker(0.6f));
            Prim.Lathe(m, at * Xf.RotZ(-90f), new[] { r * 1.0f, r * 1.02f, r * 1.02f, r * 1.0f }, new[] { -l * 0.5f + e, -l * 0.5f + e, -l * 0.5f + e + r * 0.25f, -l * 0.5f + e + r * 0.25f },
                24, trim, null, false, false);
            foreach (float xs0 in new[] { -l * 0.2f, l * 0.2f })
            {
                float sw = MatClamp(l * 0.05f, 0.012f, 0.035f), rr = r * 0.985f;
                Prim.Lathe(m, at * Xf.RotZ(-90f), new[] { rr * 0.97f, rr, rr, rr * 0.97f }, new[] { xs0 - sw * 0.5f, xs0 - sw * 0.5f, xs0 + sw * 0.5f, xs0 + sw * 0.5f },
                    24, strap, null, false, false);
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, at * MatFrame(new P3(xs0, rr * 0.5f, rr * 0.866f), new P3(0f, 0.5f, 0.866f)), sw * 1.5f, 0.006f, sw * 1.3f, strap.Lighter(0.18f));
                m.Surface = ItemSurface.Fabric;
            }
            Prim.Tube(m, at, new[] { new P3(-l * 0.13f, r * 0.97f, 0f), new P3(-l * 0.1f, r * 1.3f, 0f), new P3(l * 0.1f, r * 1.3f, 0f), new P3(l * 0.13f, r * 0.97f, 0f) },
                new[] { 0.006f }, 6, strap);
            Rgba cord = strap.Lighter(0.25f);
            float xe = x1 + neck;
            Prim.Tube(m, at, new[] { new P3(xe, r * 0.25f, 0f), new P3(xe + r * 0.25f, r * 0.05f, r * 0.2f), new P3(xe + r * 0.45f, -r * 0.4f, r * 0.3f),
                new P3(xe + r * 0.35f, -r * 0.75f, r * 0.15f), new P3(xe + r * 0.1f, -r * 0.5f, r * 0.05f), new P3(xe, r * 0.05f, -r * 0.1f) }, new[] { 0.0022f }, 5, cord);
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, at * Xf.Move(xe + r * 0.3f, -r * 0.05f, r * 0.22f), 0.012f, 0.02f, 0.012f, 0.6f, strap.Lighter(0.1f), 10);
        }

        /// <summary>A road flare with its striker cap on, or burning (lit = 1): P l (0.3 m), r (0.014). Colours: tube, cap, band.</summary>
        private static void MiscFlare(ItemMesh m, ShapeArgs a)
        {
            float l = MatSize(a, "l", 0.3f, 0.08f, 0.6f), r = MatSize(a, "r", 0.014f, 0.006f, 0.04f);
            Rgba tube = a.C(0, "#C62828"), cap = a.C(1, "#2A2A2C"), band = a.C(2, "#F2F0E6");
            bool lit = a.Flag("lit");
            // Held near the base; the burning end points along +X.
            Xf ax = Xf.Move(-l * 0.22f, 0f, 0f) * Xf.RotZ(-90f);
            float end = lit ? l * 0.86f : l * 0.9f;
            m.Surface = ItemSurface.Matte;
            Prim.Cylinder(m, ax, r, end, 18, tube, tube.Darker(0.2f));
            Prim.Lathe(m, ax, new[] { r * 1.01f, r * 1.01f }, new[] { l * 0.52f, l * 0.68f }, 18, band, null, false, false);
            Prim.Lathe(m, ax, new[] { r * 1.01f, r * 1.01f }, new[] { l * 0.71f, l * 0.73f }, 18, band, null, false, false);
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, ax, new[] { r * 1.08f, r * 1.08f, r * 0.7f, 0.0001f }, new[] { -0.008f, 0.006f, -0.008f, -0.008f }, 18, cap, null, false, false);
            if (!lit)
            {
                Prim.Lathe(m, ax, new[] { r * 1.14f, r * 1.14f, r * 1.2f, r * 1.2f, r * 1.1f, 0.0001f }, new[] { l * 0.84f, l * 0.97f, l * 0.975f, l * 0.995f, l, l },
                    18, cap, null, true, false);
                Prim.Torus(m, ax * Xf.Move(0f, l * 0.86f, 0f), r * 1.14f, r * 0.06f, 18, 4, cap.Lighter(0.15f));
                return;
            }
            Prim.Lathe(m, ax, new[] { r, r * 0.92f, r * 0.6f, 0.0001f }, new[] { end, end + r * 0.2f, end + r * 0.42f, end + r * 0.5f }, 18, new Rgba(1f, 0.82f, 0.72f), null, false, false);
            Xf flame = ax * Xf.Move(0f, end + r * 0.3f, 0f) * Xf.RotZ(50f) * Xf.Scale(1.35f);
            // A teardrop flame, white-hot at the base and red at the tip, with a few sparks.
            m.Surface = ItemSurface.Plain;
            Prim.Lathe(m, flame, new[] { r * 0.9f, r * 1.5f, r * 1.65f, r * 1.35f, r * 0.85f, r * 0.35f, 0.0001f },
                new[] { 0f, r * 1.0f, r * 1.9f, r * 3.1f, r * 4.4f, r * 5.6f, r * 6.4f }, 16, new Rgba(1f, 0.6f, 0.2f),
                new[] { new Rgba(1f, 0.97f, 0.82f), new Rgba(1f, 0.88f, 0.5f), new Rgba(1f, 0.7f, 0.25f), new Rgba(1f, 0.52f, 0.14f),
                    new Rgba(0.96f, 0.38f, 0.1f), new Rgba(0.9f, 0.26f, 0.08f), new Rgba(0.85f, 0.2f, 0.07f) }, false, false);
            for (int k = 0; k < 7; k++)
            {
                float ang = k * 2.4f + a.Rand(90 + k), h = r * (2f + 5f * a.Rand(100 + k)), d = r * (1.9f + 1.4f * a.Rand(110 + k));
                Prim.Sphere(m, flame * Xf.Move(d * MathF.Cos(ang), h, d * MathF.Sin(ang)), r * 0.13f, new Rgba(1f, 0.85f, 0.45f), 6);
            }
        }
    }
}
