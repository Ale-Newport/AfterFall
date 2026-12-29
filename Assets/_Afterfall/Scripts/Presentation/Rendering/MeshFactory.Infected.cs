using System;
using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What the armoured infected still wear, and a soldier on duty: helmets, vests, a fire coat and its air bottle.</summary>
    public static partial class MeshFactory
    {
        private static readonly Dictionary<HumanoidRig.BodyKind, CharacterModel> KitCache = new Dictionary<HumanoidRig.BodyKind, CharacterModel>();

        /// <summary>
        /// The gear of a kind, per bone ("Head", "Chest", "Hips", "UpperArm", "Forearm"): each mesh about its bone, +Y up and +Z ahead, on
        /// the arms +Y towards the hand. Shared by every body of that kind.
        /// </summary>
        public static CharacterModel InfectedKit(HumanoidRig.BodyKind kind)
        {
            if (KitCache.TryGetValue(kind, out CharacterModel kit) && kit.Alive) return kit;
            kit = new KitMaker().Make(kind);
            KitCache[kind] = kit;
            return kit;
        }

        private sealed class KitMaker
        {
            private readonly Dictionary<string, Dictionary<CharacterSurface, MeshBuilder>> _parts = new Dictionary<string, Dictionary<CharacterSurface, MeshBuilder>>();

            private MeshBuilder On(string bone, CharacterSurface surface)
            {
                if (!_parts.TryGetValue(bone, out Dictionary<CharacterSurface, MeshBuilder> of)) _parts[bone] = of = new Dictionary<CharacterSurface, MeshBuilder>();
                if (!of.TryGetValue(surface, out MeshBuilder b)) of[surface] = b = new MeshBuilder();
                return b;
            }

            public CharacterModel Make(HumanoidRig.BodyKind kind)
            {
                switch (kind)
                {
                    case HumanoidRig.BodyKind.Police: Police(); break;
                    case HumanoidRig.BodyKind.Soldier: Soldier(true); break;
                    case HumanoidRig.BodyKind.Guard: Soldier(false); break;
                    case HumanoidRig.BodyKind.Fire: Firefighter(); break;
                }
                var model = new CharacterModel();
                foreach (KeyValuePair<string, Dictionary<CharacterSurface, MeshBuilder>> bone in _parts)
                {
                    var list = new List<KeyValuePair<CharacterSurface, Mesh>>();
                    foreach (KeyValuePair<CharacterSurface, MeshBuilder> p in bone.Value) list.Add(new KeyValuePair<CharacterSurface, Mesh>(p.Key, p.Value.Build($"{kind} {bone.Key} {p.Key}")));
                    model.Bones[bone.Key] = list;
                }
                return model;
            }

            // -------------------------------------------------------------- shapes

            /// <summary>A sheet through a grid of points, seen from both sides (<paramref name="lining"/> is the colour of the inside).</summary>
            private static void Sheet(MeshBuilder b, int rows, int cols, Func<float, float, Vector3> at, Vector3 centre, Color outside, Color lining, float thick)
            {
                for (int side = 0; side < 2; side++)
                {
                    int first = b.VertexCount;
                    var points = new Vector3[(rows + 1) * (cols + 1)];
                    var normals = new Vector3[points.Length];
                    for (int i = 0; i <= rows; i++)
                        for (int j = 0; j <= cols; j++)
                        {
                            float u = i / (float)rows, v = j / (float)cols;
                            Vector3 p = at(u, v), a = at(Mathf.Min(1f, u + 0.02f), v) - at(Mathf.Max(0f, u - 0.02f), v), c = at(u, v + 0.01f) - at(u, v - 0.01f);
                            Vector3 n = Sculpt.Norm(Vector3.Cross(a, c), p - centre);
                            if (Vector3.Dot(n, p - centre) < 0f) n = -n;
                            if (side == 1)
                            {
                                p -= n * thick;
                                n = -n;
                            }
                            points[i * (cols + 1) + j] = p;
                            normals[i * (cols + 1) + j] = n;
                            b.Vertex(p, n, side == 0 ? outside : lining);
                        }
                    for (int i = 0; i < rows; i++)
                        for (int j = 0; j < cols; j++)
                        {
                            int k = i * (cols + 1) + j;
                            Oriented(b, first, points, normals, k, k + 1, k + cols + 2);
                            Oriented(b, first, points, normals, k, k + cols + 2, k + cols + 1);
                        }
                }
            }

            private static void Oriented(MeshBuilder b, int first, Vector3[] p, Vector3[] n, int i, int j, int k)
            {
                bool flip = Vector3.Dot(Vector3.Cross(p[j] - p[i], p[k] - p[i]), n[i] + n[j] + n[k]) < 0f;
                b.Triangle(first + i, first + (flip ? k : j), first + (flip ? j : k));
            }

            /// <summary>The shell of a helmet, from its rim (a height by the angle from the front, in degrees) to the crown.</summary>
            private static void Dome(MeshBuilder b, Vector3 c, Vector3 r, Func<float, float> rim, Color outside, Color lining)
            {
                Sheet(b, 9, 32, (u, v) =>
                {
                    float around = v * Mathf.PI * 2f, deg = Mathf.Abs(Mathf.DeltaAngle(0f, v * 360f));
                    float low = Mathf.Asin(Mathf.Clamp((rim(deg) - c.y) / r.y, -0.95f, 0.95f)), up = Mathf.Lerp(low, Mathf.PI * 0.5f, u);
                    return c + new Vector3(Mathf.Cos(up) * Mathf.Sin(around) * r.x, Mathf.Sin(up) * r.y, Mathf.Cos(up) * Mathf.Cos(around) * r.z);
                }, c, outside, lining, 0.008f);
            }

            /// <summary>The height of a rim: over the brow, over the ears and at the nape, by the angle from the front.</summary>
            private static Func<float, float> Rim(float brow, float ears, float nape) =>
                deg => deg < 90f ? Mathf.Lerp(brow, ears, Mathf.SmoothStep(0f, 1f, (deg - 32f) / 40f)) : Mathf.Lerp(ears, nape, Mathf.SmoothStep(0f, 1f, (deg - 95f) / 50f));

            private static void Strap(MeshBuilder b, Color colour, float width, params Vector3[] path)
            {
                var wide = new float[path.Length];
                var thin = new float[path.Length];
                for (int i = 0; i < path.Length; i++)
                {
                    wide[i] = width;
                    thin[i] = 0.006f;
                }
                Sculpt.Tube(b, path, wide, thin, Vector3.forward, 8, _ => colour);
            }

            /// <summary>Worn unevenly: a colour that is a little darker here and there.</summary>
            private static Color Worn(Color c, Vector3 at, int seed) => Sculpt.Shade(c, 0.72f + 0.42f * Sculpt.Noise3(at * 17f, seed));

            private static Color Camouflage(Vector3 at)
            {
                float n = Sculpt.Noise3(at * 21f, 77);
                Color c = n < 0.38f ? Sculpt.Lin(0.24f, 0.25f, 0.15f) : n < 0.56f ? Sculpt.Lin(0.38f, 0.35f, 0.22f) : n < 0.7f ? Sculpt.Lin(0.3f, 0.23f, 0.15f) : Sculpt.Lin(0.5f, 0.46f, 0.33f);
                return Sculpt.Shade(c, 0.85f + 0.3f * Sculpt.Noise3(at * 60f, 78));
            }

            private static readonly Ring[] Vest =
            {
                new Ring(-0.13f, 0.164f, 0.174f, 0.084f, 2.7f, 0.8f), new Ring(-0.04f, 0.168f, 0.182f, 0.09f, 2.8f), new Ring(0.06f, 0.171f, 0.192f, 0.096f, 2.8f),
                new Ring(0.14f, 0.165f, 0.192f, 0.098f, 2.7f), new Ring(0.2f, 0.142f, 0.18f, 0.096f, 2.6f), new Ring(0.245f, 0.114f, 0.152f, 0.088f, 2.4f)
            };

            private void VestStraps(Color colour)
            {
                MeshBuilder b = On("Chest", CharacterSurface.Canvas);
                foreach (float s in new[] { -1f, 1f })
                    Strap(b, colour, 0.03f, new Vector3(0.086f * s, 0.2f, 0.165f), new Vector3(0.09f * s, 0.285f, 0.12f), new Vector3(0.095f * s, 0.325f, 0.035f),
                        new Vector3(0.09f * s, 0.29f, -0.055f), new Vector3(0.084f * s, 0.2f, -0.092f));
            }

            // -------------------------------------------------------------- the kits

            private void Police()
            {
                Color black = Sculpt.Lin(0.1f, 0.115f, 0.15f), cloth = Sculpt.Lin(0.13f, 0.14f, 0.18f), pale = Sculpt.Lin(0.72f, 0.74f, 0.74f);
                var c = new Vector3(0f, 0.05f, 0.006f);
                MeshBuilder shell = On("Head", CharacterSurface.Gloss);
                Dome(shell, c, new Vector3(0.12f, 0.14f, 0.146f), Rim(0.085f, -0.05f, -0.07f), black, Sculpt.Shade(black, 0.4f));
                // The visor is down: a dark curve from the brow to under the chin.
                Sheet(shell, 6, 18, (u, v) =>
                {
                    float a = Mathf.Lerp(-82f, 82f, v) * Mathf.Deg2Rad, y = Mathf.Lerp(-0.088f, 0.1f, u), bow = Mathf.Sqrt(Mathf.Max(0.1f, 1f - Mathf.Pow((y - 0.05f) / 0.24f, 2f)));
                    return new Vector3(Mathf.Sin(a) * 0.127f * bow, y, 0.006f + Mathf.Cos(a) * 0.158f * bow);
                }, new Vector3(0f, 0.02f, 0f), Sculpt.Lin(0.3f, 0.35f, 0.39f), Sculpt.Lin(0.12f, 0.14f, 0.16f), 0.004f);
                shell.Color = Sculpt.Shade(black, 0.7f);
                foreach (float s in new[] { -1f, 1f }) shell.Cylinder(new Vector3(0.118f * s, 0.06f, 0.012f), new Vector3(0.136f * s, 0.06f, 0.012f), 0.021f, 0.019f, 12);

                MeshBuilder vest = On("Chest", CharacterSurface.Canvas);
                Sculpt.Loft(vest, Vest, 28, q => q.y > 0.07f && q.y < 0.125f && Mathf.Abs(q.x) < 0.125f ? Worn(pale, q, 4) : Worn(cloth, q, 5), true, true);
                VestStraps(cloth);
                // A cap over either shoulder.
                MeshBuilder pads = On("UpperArm", CharacterSurface.Gloss);
                pads.Color = black;
                pads.Sphere(new Vector3(0f, 0.03f, 0f), new Vector3(0.071f, 0.088f, 0.075f), 3, true, d => d.y > 0.45f ? 0.86f : 1f);
                vest.Color = Sculpt.Shade(cloth, 0.7f);
                vest.Box(new Vector3(-0.09f, -0.08f, 0.187f), new Vector3(0.07f, 0.09f, 0.04f), Quaternion.Euler(0f, -14f, 0f), 0.008f);
                vest.Box(new Vector3(0.095f, -0.085f, 0.184f), new Vector3(0.055f, 0.08f, 0.036f), Quaternion.Euler(0f, 16f, 0f), 0.008f);
            }

            /// <param name="march">With everything on the back: on duty the pack is in the tent.</param>
            private void Soldier(bool march)
            {
                Color web = Sculpt.Lin(0.3f, 0.29f, 0.19f), dark = Sculpt.Lin(0.13f, 0.13f, 0.11f);
                var c = new Vector3(0f, 0.052f, 0.002f);
                MeshBuilder cover = On("Head", CharacterSurface.Canvas);
                int first = cover.VertexCount;
                Dome(cover, c, new Vector3(0.124f, 0.136f, 0.147f), Rim(0.082f, 0.004f, -0.03f), Color.white, dark);
                cover.Repaint(first, 10 * 33, Camouflage);
                // The band of a pair of goggles, and the chin strap.
                Sculpt.Loop(cover, new Vector3(0f, 0.1f, 0.002f), Vector3.right, Vector3.forward, 0.121f, 0.143f, 0.005f, 0.02f, 32, dark);
                Strap(cover, web, 0.01f, new Vector3(-0.113f, 0.02f, 0.012f), new Vector3(-0.09f, -0.055f, 0.04f), new Vector3(-0.045f, -0.094f, 0.085f), new Vector3(0f, -0.098f, 0.098f),
                    new Vector3(0.045f, -0.094f, 0.085f), new Vector3(0.09f, -0.055f, 0.04f), new Vector3(0.113f, 0.02f, 0.012f));

                MeshBuilder vest = On("Chest", CharacterSurface.Canvas);
                Sculpt.Loft(vest, Vest, 28, Camouflage, true, true);
                VestStraps(web);
                for (int i = -1; i <= 1; i++)
                {
                    vest.Color = web;
                    vest.Box(new Vector3(0.088f * i, -0.01f, 0.2f - 0.018f * Mathf.Abs(i)), new Vector3(0.074f, 0.13f, 0.046f), Quaternion.Euler(-3f, 15f * i, 0f), 0.009f);
                    vest.Color = Sculpt.Shade(web, 0.75f);
                    vest.Box(new Vector3(0.088f * i, 0.042f, 0.203f - 0.018f * Mathf.Abs(i)), new Vector3(0.078f, 0.04f, 0.052f), Quaternion.Euler(-3f, 15f * i, 0f), 0.009f);
                }
                // A pack with a rolled mat on top, and a radio with its aerial.
                if (march)
                {
                    vest.Color = Sculpt.Shade(web, 0.95f);
                    vest.Box(new Vector3(0f, 0.06f, -0.17f), new Vector3(0.27f, 0.33f, 0.15f), null, 0.035f);
                    vest.Color = Sculpt.Shade(web, 0.8f);
                    vest.Box(new Vector3(0f, 0f, -0.255f), new Vector3(0.19f, 0.16f, 0.05f), null, 0.015f);
                    vest.Color = Sculpt.Lin(0.22f, 0.25f, 0.2f);
                    vest.Cylinder(new Vector3(-0.17f, 0.265f, -0.165f), new Vector3(0.17f, 0.265f, -0.165f), 0.056f, 0.056f, 14);
                }
                MeshBuilder radio = On("Chest", CharacterSurface.Steel);
                radio.Color = dark;
                radio.Box(new Vector3(-0.118f, 0.19f, 0.15f), new Vector3(0.05f, 0.1f, 0.03f), Quaternion.Euler(-12f, -20f, 0f), 0.006f);
                radio.Cylinder(new Vector3(-0.125f, 0.23f, 0.145f), new Vector3(-0.15f, 0.5f, 0.1f), 0.004f, 0.002f, 6);
            }

            private void Firefighter()
            {
                Color coat = Sculpt.Lin(0.56f, 0.45f, 0.27f), lime = Sculpt.Lin(0.78f, 0.82f, 0.2f), silver = Sculpt.Lin(0.8f, 0.8f, 0.78f), dark = Sculpt.Lin(0.12f, 0.115f, 0.11f);
                Color yellow = Sculpt.Lin(0.86f, 0.63f, 0.09f), red = Sculpt.Lin(0.55f, 0.08f, 0.06f);
                var c = new Vector3(0f, 0.066f, 0f);
                MeshBuilder helmet = On("Head", CharacterSurface.Gloss);
                Dome(helmet, c, new Vector3(0.12f, 0.128f, 0.142f), Rim(0.075f, 0.05f, 0.045f), yellow, dark);
                // The brim: narrow ahead, long and low over the neck; and the comb from front to back.
                Sheet(helmet, 2, 36, (u, v) =>
                {
                    float a = v * Mathf.PI * 2f, back = Mathf.Clamp01(-Mathf.Cos(a)), wide = Mathf.Lerp(-0.004f, 0.045f + 0.075f * back * back, u);
                    return new Vector3(Mathf.Sin(a) * (0.118f + wide), 0.07f - 0.024f * back - u * (0.01f + 0.045f * back), Mathf.Cos(a) * (0.139f + wide));
                }, new Vector3(0f, -0.5f, 0f), yellow, dark, 0.006f);
                var comb = new List<Vector3>();
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.Lerp(24f, 160f, i / 10f) * Mathf.Deg2Rad;
                    comb.Add(c + new Vector3(0f, Mathf.Sin(a) * 0.137f, Mathf.Cos(a) * 0.15f));
                }
                Sculpt.Tube(helmet, comb, Same(comb.Count, 0.011f), Same(comb.Count, 0.016f), Vector3.up, 8, _ => Sculpt.Shade(yellow, 0.8f));
                helmet.Color = red;
                helmet.Box(new Vector3(0f, 0.137f, 0.136f), new Vector3(0.062f, 0.078f, 0.012f), Quaternion.Euler(-20f, 0f, 0f), 0.005f);
                helmet.Color = silver;
                helmet.Box(new Vector3(0f, 0.137f, 0.142f), new Vector3(0.026f, 0.036f, 0.01f), Quaternion.Euler(-20f, 0f, 0f), 0.003f);

                var body = new[]
                {
                    new Ring(-0.165f, 0.197f, 0.206f, 0.126f, 2.5f, 0.8f), new Ring(-0.1f, 0.186f, 0.198f, 0.113f, 2.6f), new Ring(0.04f, 0.183f, 0.2f, 0.11f, 2.6f),
                    new Ring(0.14f, 0.18f, 0.2f, 0.108f, 2.6f), new Ring(0.21f, 0.174f, 0.182f, 0.104f, 2.5f), new Ring(0.265f, 0.156f, 0.154f, 0.1f, 2.3f), new Ring(0.32f, 0.104f, 0.122f, 0.084f, 2.1f), new Ring(0.345f, 0.088f, 0.112f, 0.076f, 2.1f)
                };
                Color Stripe(float y, float low, float high, Color cloth) => y < low || y > high ? cloth : y > Mathf.Lerp(low, high, 0.3f) && y < Mathf.Lerp(low, high, 0.7f) ? silver : lime;
                MeshBuilder jacket = On("Chest", CharacterSurface.Canvas);
                Sculpt.Loft(jacket, Fine(body, 4), 30, q => Stripe(q.y, 0.03f, 0.1f, Worn(coat, q, 9)), true, false);
                // Its skirt goes with the hips, up inside the rest: whoever stoops would come through a stiff one with the thighs.
                var skirt = new[]
                {
                    new Ring(-0.064f, 0.214f, 0.216f, 0.156f, 2.5f, 0.8f).At(0f, 0.01f), new Ring(-0.02f, 0.209f, 0.209f, 0.148f, 2.5f).At(0f, 0.01f), new Ring(0.04f, 0.198f, 0.19f, 0.136f, 2.5f).At(0f, 0.01f),
                    new Ring(0.09f, 0.178f, 0.165f, 0.114f, 2.5f).At(0f, 0.01f), new Ring(0.165f, 0.15f, 0.125f, 0.09f, 2.4f).At(0f, 0.01f)
                };
                Sculpt.Loft(On("Hips", CharacterSurface.Canvas), Fine(skirt, 4), 30, q => Stripe(q.y, -0.035f, 0.035f, Worn(coat, q, 10)), true, false);

                Ring[] sleeve = Fine(new[] { new Ring(-0.103f, 0.008f, 0.008f, 0.008f), new Ring(-0.096f, 0.036f, 0.036f, 0.036f), new Ring(-0.074f, 0.068f, 0.069f, 0.068f), new Ring(-0.03f, 0.085f, 0.086f, 0.085f), new Ring(0.03f, 0.079f, 0.08f, 0.078f), new Ring(0.12f, 0.067f, 0.066f, 0.062f), new Ring(0.25f, 0.06f, 0.062f, 0.058f) }, 3);
                Sculpt.Loft(On("UpperArm", CharacterSurface.Canvas), sleeve, 18, q => Worn(coat, q, 11), true, true);
                Ring[] cuff = Fine(new[] { new Ring(-0.03f, 0.052f, 0.054f, 0.05f), new Ring(0.06f, 0.056f, 0.058f, 0.054f), new Ring(0.19f, 0.054f, 0.055f, 0.053f), new Ring(0.2f, 0.046f, 0.047f, 0.045f) }, 4);
                Sculpt.Loft(On("Forearm", CharacterSurface.Canvas), cuff, 18, q => Stripe(q.y, 0.1f, 0.16f, Worn(coat, q, 12)), true, true);

                // The air bottle on its frame, upside down as they are worn, and the harness that holds it.
                MeshBuilder bottle = On("Chest", CharacterSurface.Gloss);
                Sculpt.Loft(bottle, new[]
                {
                    new Ring(-0.22f, 0.024f, 0.024f, 0.024f).At(0f, -0.185f), new Ring(-0.2f, 0.028f, 0.028f, 0.028f).At(0f, -0.185f), new Ring(-0.175f, 0.058f, 0.058f, 0.058f).At(0f, -0.185f), new Ring(-0.14f, 0.07f, 0.07f, 0.07f).At(0f, -0.185f),
                    new Ring(0.2f, 0.07f, 0.07f, 0.07f).At(0f, -0.185f), new Ring(0.245f, 0.055f, 0.055f, 0.055f).At(0f, -0.185f), new Ring(0.265f, 0.02f, 0.02f, 0.02f).At(0f, -0.185f)
                }, 20, q => q.y > 0.05f && q.y < 0.09f ? dark : yellow, true, true);
                MeshBuilder frame = On("Chest", CharacterSurface.Steel);
                frame.Color = dark;
                frame.Box(new Vector3(0f, 0f, -0.122f), new Vector3(0.19f, 0.4f, 0.03f), null, 0.012f);
                frame.Cylinder(new Vector3(-0.045f, -0.225f, -0.185f), new Vector3(0.045f, -0.225f, -0.185f), 0.014f, 0.014f, 10);
                foreach (float s in new[] { -1f, 1f })
                    Strap(jacket, dark, 0.02f, new Vector3(0.075f * s, 0.2f, -0.115f), new Vector3(0.092f * s, 0.31f, -0.066f), new Vector3(0.1f * s, 0.337f, 0.035f), new Vector3(0.1f * s, 0.27f, 0.138f),
                        new Vector3(0.108f * s, 0.13f, 0.196f), new Vector3(0.13f * s, -0.02f, 0.184f), new Vector3(0.186f * s, -0.085f, 0.1f), new Vector3(0.196f * s, -0.1f, 0.01f), new Vector3(0.18f * s, -0.112f, -0.075f),
                        new Vector3(0.143f * s, -0.115f, -0.116f), new Vector3(0.085f * s, -0.115f, -0.124f));
            }

            private static float[] Same(int n, float v)
            {
                var a = new float[n];
                for (int i = 0; i < n; i++) a[i] = v;
                return a;
            }

            /// <summary>More cross-sections between the given ones, so that stripes painted by height have straight edges.</summary>
            private static Ring[] Fine(Ring[] rings, int steps)
            {
                var fine = new List<Ring> { rings[0] };
                for (int i = 1; i < rings.Length; i++)
                    for (int k = 1; k <= steps; k++) fine.Add(Ring.Lerp(rings[i - 1], rings[i], k / (float)steps));
                return fine.ToArray();
            }
        }
    }

    public sealed partial class MeshBuilder
    {
        /// <summary>Paints vertices that are there already, each by where it is.</summary>
        internal void Repaint(int first, int count, System.Func<Vector3, Color> paint)
        {
            for (int i = first; i < first + count && i < _corners; i++) _v[i].Colour = paint(_v[i].Position);
            _packed = -1;
        }
    }
}
