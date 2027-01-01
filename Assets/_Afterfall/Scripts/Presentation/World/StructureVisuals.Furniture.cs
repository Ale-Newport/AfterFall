using UnityEngine;
using S = Afterfall.Presentation.StructureSlot;

namespace Afterfall.Presentation
{
    /// <summary>Doors and the apartment furniture: drawers, desks, bookshelves, a shop counter, a sink, a stove and a double bed.</summary>
    internal static partial class StructureModels
    {
        /// <summary>Hinge offset from the opening's edge and leaf thickness, shared with <see cref="StructureView"/>'s door collider.</summary>
        public const float DoorHingeInset = 0.07f;

        /// <summary>How far under the top of its opening a leaf ends: just below the head, or the light of the other side shows over a shut door.</summary>
        public const float DoorHeadroom = 0.055f;
        public const float DoorLeafThickness = 0.045f;

        /// <summary>The paint of an entrance door (sRGB).</summary>
        internal static Color EntrancePaint(int variant) =>
            variant == 0 ? new Color(.36f, .51f, .49f) : variant == 1 ? new Color(.64f, .32f, .22f) : variant == 2 ? new Color(.30f, .43f, .58f) : new Color(.61f, .51f, .34f);

        /// <summary>
        /// A panelled door in a slim frame. The leaf is the "Leaf" part, pivoting on its hinge side
        /// (−X), which <see cref="StructureView"/> swings open and closed.
        /// </summary>
        public static void Door(StructureKit k, float sx, float sy, float sz, Color color, bool entrance)
        {
            float hx = sx * 0.5f;
            Color frame = entrance ? Paint(0.32f, 0.36f, 0.37f) : Paint(0.78f, 0.76f, 0.7f);
            // Jambs and head inside the opening.
            k.Span(entrance ? S.Paint : S.Paint, new Vector3(-hx, 0f, -sz * 0.5f), new Vector3(-hx + 0.05f, sy, sz * 0.5f), frame, 0.006f);
            k.Span(S.Paint, new Vector3(hx - 0.05f, 0f, -sz * 0.5f), new Vector3(hx, sy, sz * 0.5f), frame, 0.006f);
            k.Span(S.Paint, new Vector3(-hx, sy - 0.05f, -sz * 0.5f), new Vector3(hx, sy, sz * 0.5f), frame, 0.006f);

            float x0 = -hx + DoorHingeInset, x1 = hx - 0.055f, w = x1 - x0, h = sy - DoorHeadroom, t = DoorLeafThickness;
            k.Group("Leaf", new Vector3(x0, 0f, 0f));
            // The barrel of the hinge fills the gap that the leaf needs to turn beside the jamb, and turns with it.
            k.Span(entrance ? S.DoorPaint : S.TimberV, new Vector3(x0 - 0.018f, 0.02f, -0.008f), new Vector3(x0 + 0.01f, h, 0.008f), entrance ? Paint(EntrancePaint(k.Variant)) : Scale(WoodTone(color), 0.8f));
            if (entrance)
            {
                Color steel = Paint(EntrancePaint(k.Variant));
                // The leaf is open in its upper half for a pane of glass, held by beading and divided in six.
                float l0 = x0 + w * 0.2f, l1 = x1 - w * 0.2f, sill = 1.17f, head = h - 0.2f;
                k.Span(S.DoorPaint, new Vector3(x0, 0.02f, -t * 0.5f), new Vector3(x1, sill, t * 0.5f), steel, 0.008f);
                k.Span(S.DoorPaint, new Vector3(x0, sill, -t * 0.5f), new Vector3(l0, head, t * 0.5f), steel, 0.004f);
                k.Span(S.DoorPaint, new Vector3(l1, sill, -t * 0.5f), new Vector3(x1, head, t * 0.5f), steel, 0.004f);
                k.Span(S.DoorPaint, new Vector3(x0, head, -t * 0.5f), new Vector3(x1, h, t * 0.5f), steel, 0.004f);
                k.Span(S.Window, new Vector3(l0, sill, -0.003f), new Vector3(l1, head, 0.003f), T(1f));
                Color bead = steel * 1.12f;
                k.Span(S.DoorPaint, new Vector3(l0 - 0.03f, sill - 0.03f, -t * 0.5f - 0.009f), new Vector3(l1 + 0.03f, sill + 0.012f, t * 0.5f + 0.009f), bead, 0.004f);
                k.Span(S.DoorPaint, new Vector3(l0 - 0.03f, head - 0.012f, -t * 0.5f - 0.009f), new Vector3(l1 + 0.03f, head + 0.03f, t * 0.5f + 0.009f), bead, 0.004f);
                k.Span(S.DoorPaint, new Vector3(l0 - 0.03f, sill, -t * 0.5f - 0.009f), new Vector3(l0 + 0.012f, head, t * 0.5f + 0.009f), bead, 0.004f);
                k.Span(S.DoorPaint, new Vector3(l1 - 0.012f, sill, -t * 0.5f - 0.009f), new Vector3(l1 + 0.03f, head, t * 0.5f + 0.009f), bead, 0.004f);
                float mid = (l0 + l1) * 0.5f;
                k.Span(S.DoorPaint, new Vector3(mid - 0.013f, sill, -0.014f), new Vector3(mid + 0.013f, head, 0.014f), bead, 0.003f);
                for (int n = 1; n < 3; n++)
                {
                    float y = Mathf.Lerp(sill, head, n / 3f);
                    k.Span(S.DoorPaint, new Vector3(l0, y - 0.012f, -0.013f), new Vector3(l1, y + 0.012f, 0.013f), bead, 0.003f);
                }
                // The kick plate and the two lower panels turn with the door.
                for (int face = -1; face <= 1; face += 2)
                {
                    float z = face * (t * .5f + .006f);
                    k.Span(S.Metal, new Vector3(x0 + .05f, .04f, z - .005f), new Vector3(x1 - .05f, .19f, z + .005f), T(.72f));
                    for (int n = 0; n < 2; n++)
                    {
                        float l = x0 + .095f + n * w * .5f;
                        k.Span(S.DoorPaint, new Vector3(l, .29f, z - .011f), new Vector3(l + w * .5f - .19f, .85f, z + .011f), steel * 1.18f, .008f);
                    }
                }
                // A push bar on either side.
                k.Span(S.Metal, new Vector3(x0 + 0.12f, 0.98f, t * 0.5f), new Vector3(x1 - 0.1f, 1.04f, t * 0.5f + 0.06f), T(0.8f), 0.01f);
                k.Span(S.Metal, new Vector3(x0 + 0.12f, 0.98f, -t * 0.5f - 0.06f), new Vector3(x1 - 0.1f, 1.04f, -t * 0.5f), T(0.8f), 0.01f);
            }
            else
            {
                Color wood = WoodTone(color);
                k.Span(S.TimberV, new Vector3(x0, 0.02f, -t * 0.5f), new Vector3(x1, h, t * 0.5f), wood, 0.008f);
                // Four raised panels on each face.
                foreach (float face in new[] { -1f, 1f })
                {
                    float z = face * (t * 0.5f + 0.004f);
                    for (int i = 0; i < 2; i++)
                    {
                        for (int j = 0; j < 2; j++)
                        {
                            float px0 = x0 + 0.1f + i * (w - 0.2f) * 0.5f + (i == 1 ? 0.04f : 0f), px1 = px0 + (w - 0.24f) * 0.5f;
                            float py0 = j == 0 ? 0.18f : h * 0.5f + 0.08f, py1 = j == 0 ? h * 0.5f - 0.04f : h - 0.16f;
                            k.Span(S.TimberV, new Vector3(px0, py0, Mathf.Min(z, z - face * 0.006f)), new Vector3(px1, py1, Mathf.Max(z, z - face * 0.006f)), Scale(wood, 0.9f), 0.004f);
                        }
                    }
                }
                Color brass = Rel(new Color(0.75f, 0.6f, 0.3f), StructurePalette.Metal);
                foreach (float face in new[] { -1f, 1f })
                {
                    k.Sphere(S.Metal, new Vector3(x1 - 0.08f, 1.0f, face * (t * 0.5f + 0.035f)), Vector3.one * 0.03f, brass, 1);
                    if (!k.Detail) continue;
                    float z = face * (t * .5f + .004f);
                    k.Box(S.Metal, new Vector3(x1 - .08f, .963f, z), new Vector3(.064f, .195f, .009f), Scale(brass, .71f), .003f);
                    k.Cylinder(S.Metal, new Vector3(x1 - .08f, 1f, z), new Vector3(x1 - .08f, 1f, z + face * .024f),
                        .025f, .014f, 8, brass);
                    k.Box(S.Metal, new Vector3(x1 - .08f, .917f, z + face * .005f), new Vector3(.009f, .026f, .004f), T(.09f));
                    // Finish worn away under the latch, on the face that swings into the room.
                    if (face < 0 && k.Variant != 0)
                        for (int j = 0; j < 3; j++)
                            k.Box(S.TimberV, new Vector3(x1 - .035f - j * .011f, .8f + .04f * j, z), new Vector3(.003f, .052f, .004f),
                                Scale(wood, j == 1 ? .61f : 1.34f), 0, Quaternion.Euler(0, 0, 13f * j));
                }
                k.Span(S.Metal, new Vector3(x1 - 0.1f, 0.88f, -t * 0.5f - 0.002f), new Vector3(x1 - 0.06f, 0.94f, t * 0.5f + 0.002f), brass);
            }
            if (k.Detail)
                for (int i = 0; i < 3; i++)
                {
                    float y = .224f + i * (h - .448f) * .5f;
                    Vector3 pin = new Vector3(x0 - .007f, y, .018f);
                    k.Cylinder(S.Metal, pin - Vector3.up * .068f, pin + Vector3.up * .068f, .012f, .012f, 8, T(.49f));
                    k.Box(S.Metal, pin + new Vector3(.019f, 0, .006f), new Vector3(.042f, .09f, .004f), T(.64f));
                }
            k.EndGroup();

            // The stops the leaf shuts against, on the side it does not open to: nobody sees through along its edges.
            float stop = -t * 0.5f - 0.002f;
            k.Span(S.Paint, new Vector3(-hx + 0.045f, 0f, -sz * 0.5f), new Vector3(x0 + 0.016f, sy - 0.045f, stop), frame, 0.004f);
            k.Span(S.Paint, new Vector3(x1 - 0.016f, 0f, -sz * 0.5f), new Vector3(hx - 0.045f, sy - 0.045f, stop), frame, 0.004f);
            k.Span(S.Paint, new Vector3(x0 + 0.016f, h - 0.016f, -sz * 0.5f), new Vector3(x1 - 0.016f, sy - 0.045f, stop), frame, 0.004f);
        }

        /// <summary>A shop counter: a wooden cabinet with a laminate top and a till.</summary>
        public static void Counter(StructureKit k, float sx, float sy, float sz, Color color)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color wood = WoodTone(color);
            k.Span(S.TimberV, new Vector3(-hx + 0.02f, 0f, -hz + 0.02f), new Vector3(hx - 0.02f, sy - 0.05f, hz - 0.02f), wood, 0.01f);
            k.Span(S.Paint, new Vector3(-hx, sy - 0.05f, -hz), new Vector3(hx, sy, hz + 0.03f), Paint(0.74f, 0.72f, 0.66f), 0.01f);
            k.Span(S.Paint, new Vector3(0.2f, sy, -0.15f), new Vector3(0.6f, sy + 0.18f, 0.15f), Paint(0.2f, 0.2f, 0.22f), 0.02f);
            k.Span(S.Paint, new Vector3(0.25f, sy + 0.18f, -0.05f), new Vector3(0.55f, sy + 0.32f, 0.02f), Paint(0.25f, 0.27f, 0.3f), 0.01f);
            for (int i = 0; i < 3; i++)
                k.Span(S.TimberV, new Vector3(-hx + 0.1f + i * (sx - 0.2f) / 3f, 0.1f, -hz - 0.004f), new Vector3(-hx + 0.06f + (i + 1) * (sx - 0.2f) / 3f, sy - 0.15f, -hz + 0.02f), Board(k, 40 + i, Scale(wood, 0.9f)), 0.006f);
        }

        /// <summary>A chest of drawers with four drawers and knobs.</summary>
        public static void Drawers(StructureKit k, float sx, float sy, float sz, Color color)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color wood = WoodTone(color);
            k.Span(S.TimberV, new Vector3(-hx, 0.06f, -hz), new Vector3(hx, sy, hz), wood, 0.012f);
            k.Span(S.TimberV, new Vector3(-hx + 0.03f, 0f, -hz + 0.03f), new Vector3(hx - 0.03f, 0.06f, hz - 0.03f), Scale(wood, 0.6f));
            for (int i = 0; i < 4; i++)
            {
                float y0 = 0.1f + i * (sy - 0.14f) / 4f, y1 = y0 + (sy - 0.14f) / 4f - 0.025f;
                k.Span(S.TimberV, new Vector3(-hx + 0.03f, y0, hz - 0.004f), new Vector3(hx - 0.03f, y1, hz + 0.012f), Board(k, 60 + i, wood), 0.006f);
                foreach (float x in new[] { -hx * 0.5f, hx * 0.5f })
                    k.Sphere(S.Metal, new Vector3(x, (y0 + y1) * 0.5f, hz + 0.025f), Vector3.one * 0.018f, Rel(new Color(0.7f, 0.56f, 0.3f), StructurePalette.Metal), 1);
            }
        }

        /// <summary>A desk with a drawer pedestal, a lamp and a stack of papers.</summary>
        public static void Desk(StructureKit k, float sx, float sy, float sz, Color color)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color wood = WoodTone(color);
            k.Span(S.TimberV, new Vector3(-hx, sy - 0.04f, -hz), new Vector3(hx, sy, hz), wood, 0.008f);
            k.Span(S.TimberV, new Vector3(hx - 0.45f, 0f, -hz + 0.03f), new Vector3(hx - 0.03f, sy - 0.04f, hz - 0.03f), Scale(wood, 0.9f), 0.006f);
            for (int i = 0; i < 3; i++)
                k.Span(S.TimberV, new Vector3(hx - 0.43f, 0.06f + i * 0.22f, hz - 0.03f), new Vector3(hx - 0.05f, 0.25f + i * 0.22f, hz - 0.015f), Board(k, 70 + i, wood), 0.004f);
            k.Span(S.TimberV, new Vector3(-hx + 0.03f, 0f, -hz + 0.03f), new Vector3(-hx + 0.07f, sy - 0.04f, hz - 0.03f), Scale(wood, 0.8f));
            k.Span(S.Plain, new Vector3(-0.3f, sy, -0.1f), new Vector3(0.0f, sy + 0.05f, 0.12f), Rel(new Color(0.92f, 0.9f, 0.84f), StructurePalette.Plain));
            if (!k.Detail) return;
            k.Cylinder(S.Metal, new Vector3(-hx + 0.25f, sy, -0.2f), new Vector3(-hx + 0.25f, sy + 0.35f, -0.2f), 0.012f, 0.012f, 8, T(0.4f));
            k.Cylinder(S.Paint, new Vector3(-hx + 0.25f, sy + 0.32f, -0.2f), new Vector3(-hx + 0.25f, sy + 0.42f, -0.12f), 0.06f, 0.03f, 10, Paint(0.2f, 0.4f, 0.3f));
        }

        /// <summary>A tall bookshelf with rows of book spines.</summary>
        public static void Bookshelf(StructureKit k, float sx, float sy, float sz, Color color)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color wood = WoodTone(color);
            k.Span(S.TimberV, new Vector3(-hx, 0f, -hz), new Vector3(-hx + 0.03f, sy, hz), wood);
            k.Span(S.TimberV, new Vector3(hx - 0.03f, 0f, -hz), new Vector3(hx, sy, hz), wood);
            k.Span(S.TimberV, new Vector3(-hx, 0f, -hz), new Vector3(hx, sy, -hz + 0.02f), Scale(wood, 0.7f));
            for (int s = 0; s < 5; s++)
            {
                float y = s * (sy - 0.03f) / 4f;
                k.Span(S.TimberV, new Vector3(-hx + 0.03f, y, -hz + 0.02f), new Vector3(hx - 0.03f, y + 0.03f, hz), Scale(wood, 0.95f));
                if (s == 4 || !k.Detail) continue;
                float x = -hx + 0.05f;
                int b = 0;
                while (x < hx - 0.08f)
                {
                    float bw = 0.025f + k.Rand(200 + s * 40 + b) * 0.035f, bh = 0.24f + k.Rand(300 + s * 40 + b) * 0.14f;
                    Color spine = Paint(Color.HSVToRGB(k.Rand(400 + s * 40 + b), 0.35f + k.Rand(500 + b) * 0.3f, 0.3f + k.Rand(600 + b) * 0.35f));
                    if (k.Rand(700 + s * 40 + b) > 0.12f) k.Span(S.Paint, new Vector3(x, y + 0.03f, -hz + 0.05f), new Vector3(x + bw, y + 0.03f + bh, hz - 0.03f), spine, 0.003f);
                    x += bw + 0.004f;
                    b++;
                }
            }
        }

        /// <summary>Cupboard basin with a mixer tap. The plan mounts the mirror on a clear bathroom wall.</summary>
        public static void Sink(StructureKit k, float sx, float sy, float sz, Color color)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color white = Paint(new Color(0.88f, 0.87f, 0.83f));
            k.Span(S.Paint, new Vector3(-hx, 0f, -hz), new Vector3(hx, sy - 0.12f, hz - 0.04f), Paint(0.75f, 0.72f, 0.66f), 0.01f);
            // The basin has a recess and a drain below the lip.
            k.Span(S.Paint, new Vector3(-hx - .02f, sy - .12f, -hz), new Vector3(hx + .02f, sy - .083f, hz), white, .012f);
            k.Span(S.Paint, new Vector3(-hx - .02f, sy - .09f, -hz), new Vector3(hx + .02f, sy, -hz + .105f), white, .011f);
            k.Span(S.Paint, new Vector3(-hx - .02f, sy - .09f, hz - .091f), new Vector3(hx + .02f, sy, hz), white, .011f);
            foreach (int side in new[] { -1, 1 })
                k.Box(S.Paint, new Vector3(side * (hx - .042f), sy - .0415f, .007f),
                    new Vector3(.124f, .083f, sz - .184f), white, .009f);
            k.Cylinder(S.Metal, new Vector3(0, sy - .084f, .01f), new Vector3(0, sy - .078f, .01f), .036f, .036f, 10, T(.39f));
            k.Box(S.Paint, new Vector3(0, (sy - .13f) * .5f, hz - .039f), new Vector3(.008f, sy - .14f, .007f), Paint(.24f, .22f, .19f));
            k.Cylinder(S.Metal, new Vector3(0f, sy, -hz + 0.06f), new Vector3(0f, sy + 0.2f, -hz + 0.06f), 0.015f, 0.015f, 8, T(0.8f));
            k.Cylinder(S.Metal, new Vector3(0, sy + .19f, -hz + .06f), new Vector3(0, sy + .19f, .022f), .016f, .016f, 8, T(.8f));
            k.Cylinder(S.Metal, new Vector3(0, sy + .2f, .022f), new Vector3(0, sy + .14f, .022f), .017f, .017f, 8, T(.8f));
            for (int i = -1; i <= 1; i += 2)
            {
                k.Box(S.Metal, new Vector3(i * .094f, sy + .024f, -hz + .052f), new Vector3(.059f, .048f, .049f), T(.78f));
                k.Box(S.Metal, new Vector3(i * .056f, sy - .26f, hz - .027f), new Vector3(.021f, .118f, .031f), T(.57f));
            }
            k.Box(S.Paint, new Vector3(hx - .065f, sy + .083f, -.12f), new Vector3(.079f, .166f, .075f), Paint(.1f, .37f, .29f), .015f);
            k.Box(S.Metal, new Vector3(hx - .08f, sy + .177f, -.12f), new Vector3(.059f, .022f, .019f), T(.8f));
        }

        /// <summary>A freestanding gas stove: four burners, an oven door and knobs.</summary>
        public static void Stove(StructureKit k, float sx, float sy, float sz, Color color)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color enamel = Paint(color);
            k.Span(S.Paint, new Vector3(-hx, 0.04f, -hz), new Vector3(hx, sy, hz), enamel, 0.02f);
            k.Span(S.Paint, new Vector3(-hx + 0.04f, 0.1f, hz - 0.004f), new Vector3(hx - 0.04f, sy - 0.18f, hz + 0.01f), Scale(enamel, 0.92f), 0.01f);
            k.Span(S.Glass, new Vector3(-hx + 0.12f, 0.3f, hz + 0.008f), new Vector3(hx - 0.12f, sy - 0.32f, hz + 0.014f), Rel(new Color(0.045f, 0.045f, 0.05f), StructurePalette.Glass));
            k.Span(S.Metal, new Vector3(-hx + 0.1f, sy - 0.24f, hz + 0.01f), new Vector3(hx - 0.1f, sy - 0.21f, hz + 0.05f), T(0.8f), 0.008f);
            for (int i = 0; i < 4; i++)
            {
                float x = (i % 2 == 0 ? -1f : 1f) * hx * 0.45f, z = (i < 2 ? -1f : 1f) * hz * 0.45f;
                k.Cylinder(S.Metal, new Vector3(x, sy, z), new Vector3(x, sy + 0.02f, z), 0.09f, 0.08f, 12, T(0.25f));
                if (k.Detail)
                {
                    k.Cylinder(S.Metal, new Vector3(x, sy + .02f, z), new Vector3(x, sy + .025f, z), .062f, .059f, 10, T(.10f));
                    foreach (float s in new[] { -1f, 1f })
                    {
                        k.Box(S.Metal, new Vector3(x + s * .092f, sy + .02f, z), new Vector3(.069f, .038f, .013f), T(.15f));
                        k.Box(S.Metal, new Vector3(x, sy + .02f, z + s * .092f), new Vector3(.013f, .038f, .069f), T(.15f));
                    }
                }
                k.Cylinder(S.Metal, new Vector3(-hx + 0.1f + i * (sx - 0.2f) / 3f, sy - 0.1f, hz), new Vector3(-hx + 0.1f + i * (sx - 0.2f) / 3f, sy - 0.1f, hz + 0.03f), 0.022f, 0.02f, 8, T(0.3f));
            }
        }

        /// <summary>A double bed: wooden frame and headboard, a mattress, pillows and a rumpled blanket.</summary>
        public static void DoubleBed(StructureKit k, float sx, float sy, float sz, Color color)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color wood = WoodTone(new Color(0.45f, 0.33f, 0.22f));
            k.Span(S.TimberV, new Vector3(-hx, 0.1f, -hz), new Vector3(hx, 0.32f, hz), wood, 0.01f);
            k.Span(S.TimberV, new Vector3(-hx, 0f, -hz), new Vector3(hx, 1.0f, -hz + 0.07f), Scale(wood, 0.9f), 0.015f);
            k.Span(S.TimberV, new Vector3(-hx, 0f, hz - 0.06f), new Vector3(hx, 0.5f, k.Detail ? hz - .02f : hz), Scale(wood, 0.9f), 0.015f);
            foreach (float x in new[] { -hx + 0.03f, hx - 0.03f })
                foreach (float z in new[] { -hz + 0.05f, hz - 0.05f })
                    k.Span(S.TimberV, new Vector3(x - 0.03f, 0f, z - 0.03f), new Vector3(x + 0.03f, 0.12f, z + 0.03f), Scale(wood, 0.7f));
            if (k.Detail)
            {
                // Oak surrounds the upholstered channels. Keep the top rail
                // clear of the pillows and the turned edge of the blanket.
                Color pad = Rel(Color.Lerp(color, new Color(.73f, .58f, .41f), .45f), StructurePalette.Fabric);
                k.Box(S.TimberV, new Vector3(0, .978f, -hz + .045f), new Vector3(sx, .044f, .09f), wood, .012f);
                for (int i = -2; i <= 2; i++)
                {
                    k.Box(S.TimberV, new Vector3(i * sx * .192f, .799f, -hz + .074f),
                        new Vector3(sx * .17f, .268f, .015f), Scale(wood, .68f), .006f);
                    k.Box(S.Fabric, new Vector3(i * sx * .192f, .81f, -hz + .096f),
                        new Vector3(sx * .159f, .219f, .048f), pad, .022f);
                    k.Cylinder(S.Metal, new Vector3(i * sx * .192f, .81f, -hz + .117f),
                        new Vector3(i * sx * .192f, .81f, -hz + .127f), .016f, .012f, 9, T(.76f));
                }
                k.Box(S.Metal, new Vector3(0, .942f, -hz + .077f), new Vector3(sx * .938f, .012f, .011f), T(.81f));
                k.Box(S.TimberV, new Vector3(0, .494f, hz - .036f), new Vector3(sx, .042f, .072f), wood, .01f);
                for (int i = -1; i <= 1; i++)
                {
                    k.Box(S.TimberV, new Vector3(i * sx * .309f, .26f, hz - .024f),
                        new Vector3(sx * .288f, .316f, .025f), Scale(wood, .61f), .008f);
                    k.Box(S.TimberV, new Vector3(i * sx * .309f, .26f, hz - .014f),
                        new Vector3(sx * .256f, .264f, .021f), wood, .009f);
                }
            }
            Color sheet = Rel(new Color(0.82f, 0.8f, 0.74f), StructurePalette.Fabric);
            k.Span(S.Fabric, new Vector3(-hx + 0.05f, 0.32f, -hz + 0.08f), new Vector3(hx - 0.05f, 0.5f, hz - 0.08f), sheet, 0.05f);
            Color wool = Rel(color, StructurePalette.Fabric);
            if (!k.Detail)
            {
                k.Span(S.Fabric, new Vector3(-hx + .02f, .5f, -hz + .55f), new Vector3(hx - .02f, .56f, hz - .1f), wool);
                return;
            }
            MeshBuilder linen = k.Layer(S.Fabric, sheet);
            for (int side = -1; side <= 1; side += 2)
            {
                Quaternion tilt = Quaternion.Euler(-74, side * (k.Variant + 2), 0);
                Upholstery.Cushion(linen, new Vector3(side * hx * .466f, .593f, .31f - hz), tilt,
                    new Vector3(sx * .44f, .397f, .214f), sheet, k.Variant + side);
            }
            Upholstery.Cover(linen, hx, hz, wool, sheet, k.Variant);
        }
    }
}
