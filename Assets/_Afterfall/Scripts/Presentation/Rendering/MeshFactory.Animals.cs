using UnityEngine;

namespace Afterfall.Presentation
{
    // Livestock: a sheep in parts (a fleece that grows and is shorn, the body under it, a head that grazes, four legs that
    // walk), coloured by vertex colours on shared white materials. Every part faces +Z with its pivot where it turns.
    public static partial class MeshFactory
    {
        /// <summary>The colours of one sheep: its fleece, its face and legs, and the skin a shorn sheep shows.</summary>
        public struct SheepLook
        {
            public Color Fleece, Face, Skin;
            public int Variant;
        }

        /// <summary>A sheep's look by its id: a cream, an oatmeal or a grey fleece, and a white or a black face.</summary>
        public static SheepLook SheepLookFor(long id)
        {
            int v = (int)((id * 2654435761L >> 8) & 0xff);
            Color[] fleeces = { new Color(0.86f, 0.82f, 0.72f), new Color(0.78f, 0.72f, 0.6f), new Color(0.66f, 0.64f, 0.6f) };
            bool dark = (v & 4) != 0;
            return new SheepLook
            {
                Fleece = fleeces[v % 3],
                Face = dark ? new Color(0.13f, 0.11f, 0.1f) : new Color(0.84f, 0.79f, 0.7f),
                Skin = new Color(0.82f, 0.7f, 0.62f),
                Variant = (v % 3) * 2 + (dark ? 1 : 0)
            };
        }

        /// <summary>The fleece: a lumpy shell round the body, full grown (the view scales it with the fleece).</summary>
        public static Mesh SheepFleece(SheepLook look) => Cached("sheep_fleece" + look.Variant, () =>
        {
            var b = new MeshBuilder();
            Color c = Sculpt.Lin(look.Fleece);
            b.Color = c;
            b.Sphere(new Vector3(0f, 0.62f, -0.02f), new Vector3(0.33f, 0.31f, 0.5f), 3, true, d =>
                1f + (Hash(7, d * 3f) - 0.5f) * 0.12f + (Hash(11, d * 7f) - 0.5f) * 0.06f);
            // A woolly topknot and a short tail of fleece.
            b.Color = Sculpt.Shade(c, 0.96f);
            b.Sphere(new Vector3(0f, 0.6f, -0.5f), new Vector3(0.08f, 0.09f, 0.07f), 1, true, d => 1f + (Hash(3, d * 5f) - 0.5f) * 0.2f);
            return b.Build("SheepFleece");
        });

        /// <summary>The body a shorn sheep shows: the skin with a stubble of wool, its neck.</summary>
        public static Mesh SheepBody(SheepLook look) => Cached("sheep_body" + look.Variant, () =>
        {
            var b = new MeshBuilder();
            Color skin = Sculpt.Lin(Color.Lerp(look.Skin, look.Fleece, 0.45f));
            b.Color = skin;
            b.Sphere(new Vector3(0f, 0.6f, -0.02f), new Vector3(0.22f, 0.21f, 0.41f), 2, true, d => 1f + (Hash(5, d * 4f) - 0.5f) * 0.04f);
            // Round off the moving legs at the hips, exposed after shearing.
            for (int side = -1; side <= 1; side += 2)
                foreach (float z in new[] { 0.27f, -0.3f })
                    b.Capsule(new Vector3(side * 0.11f, 0.56f, z), new Vector3(side * 0.13f, 0.46f, z), 0.052f, 8);
            // Neck up to the head's pivot.
            b.Capsule(new Vector3(0f, 0.62f, 0.3f), new Vector3(0f, 0.74f, 0.42f), 0.1f, 10);
            b.Color = Sculpt.Lin(look.Skin);
            b.Sphere(new Vector3(0f, 0.6f, -0.44f), new Vector3(0.04f, 0.05f, 0.05f), 1);
            return b.Build("SheepBody");
        });

        /// <summary>The head, its pivot at the top of the neck: the face, ears, eyes and a wool cap.</summary>
        public static Mesh SheepHead(SheepLook look) => Cached("sheep_head" + look.Variant, () =>
        {
            var b = new MeshBuilder();
            Color face = Sculpt.Lin(look.Face);
            b.Color = face;
            // Long face sloping down to the muzzle.
            b.Capsule(new Vector3(0f, 0.04f, 0.04f), new Vector3(0f, -0.04f, 0.2f), 0.075f, 12);
            b.Sphere(new Vector3(0f, -0.05f, 0.22f), new Vector3(0.06f, 0.055f, 0.06f), 1);
            // Ears held out sideways.
            b.Color = Sculpt.Shade(face, 0.92f);
            b.Sphere(new Vector3(0.1f, 0.05f, 0.02f), new Vector3(0.07f, 0.02f, 0.035f), 1);
            b.Sphere(new Vector3(-0.1f, 0.05f, 0.02f), new Vector3(0.07f, 0.02f, 0.035f), 1);
            // Eyes and nostrils.
            b.Color = Sculpt.Lin(new Color(0.05f, 0.04f, 0.035f), 0.8f);
            b.Sphere(new Vector3(0.06f, 0.05f, 0.1f), new Vector3(0.015f, 0.015f, 0.015f), 1);
            b.Sphere(new Vector3(-0.06f, 0.05f, 0.1f), new Vector3(0.015f, 0.015f, 0.015f), 1);
            b.Sphere(new Vector3(0.022f, -0.04f, 0.275f), new Vector3(0.009f, 0.006f, 0.006f), 1);
            b.Sphere(new Vector3(-0.022f, -0.04f, 0.275f), new Vector3(0.009f, 0.006f, 0.006f), 1);
            return b.Build("SheepHead");
        });

        /// <summary>The wool cap on the head (shorn with the fleece).</summary>
        public static Mesh SheepTopknot(SheepLook look) => Cached("sheep_topknot" + look.Variant, () =>
        {
            var b = new MeshBuilder { Color = Sculpt.Lin(look.Fleece) };
            b.Sphere(new Vector3(0f, 0.09f, 0f), new Vector3(0.08f, 0.055f, 0.08f), 2, true, d => 1f + (Hash(13, d * 6f) - 0.5f) * 0.18f);
            return b.Build("SheepTopknot");
        });

        /// <summary>One leg, its pivot at the hip, reaching down to the ground 0.46 m below.</summary>
        public static Mesh SheepLeg(SheepLook look) => Cached("sheep_leg" + look.Variant, () =>
        {
            var b = new MeshBuilder { Color = Sculpt.Lin(look.Face) };
            b.Cylinder(new Vector3(0f, -0.44f, 0f), new Vector3(0f, 0f, 0f), 0.028f, 0.042f, 8);
            b.Color = Sculpt.Lin(new Color(0.1f, 0.09f, 0.08f));
            b.Cylinder(new Vector3(0f, -0.46f, 0.005f), new Vector3(0f, -0.43f, 0.005f), 0.032f, 0.03f, 8);
            return b.Build("SheepLeg");
        });

        /// <summary>A collar round the neck, for the leash to clip to.</summary>
        public static Mesh SheepCollar() => Cached("sheep_collar", () =>
        {
            var b = new MeshBuilder { Color = Sculpt.Lin(new Color(0.69f, 0.23f, 0.18f)) };
            b.Cylinder(new Vector3(0f, -0.02f, 0f), new Vector3(0f, 0.02f, 0f), 0.115f, 0.115f, 14);
            b.Color = Sculpt.Lin(new Color(0.72f, 0.74f, 0.76f));
            b.Sphere(new Vector3(0f, -0.02f, 0.12f), new Vector3(0.015f, 0.02f, 0.012f), 1);
            return b.Build("SheepCollar");
        });

        /// <summary>A bow tie under the chin: two wings and a knot, in <paramref name="color"/>.</summary>
        public static Mesh AnimalBowTie(Color color) => Cached("animal_bowtie" + ColorUtility.ToHtmlStringRGB(color), () =>
        {
            var b = new MeshBuilder { Color = Sculpt.Lin(color) };
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 knot = new Vector3(side * 0.012f, 0f, 0f), tip = new Vector3(side * 0.085f, 0f, 0f);
                Vector3 up = new Vector3(0f, 0.045f, 0f), front = new Vector3(0f, 0f, 0.012f);
                b.Face(new Vector3(side * 0.04f, 0f, 0f), knot + up * 0.35f + front, tip + up + front, tip - up + front, knot - up * 0.35f + front);
                b.Face(new Vector3(side * 0.04f, 0f, 0f), knot + up * 0.35f - front, tip + up - front, tip - up - front, knot - up * 0.35f - front);
                b.Face(new Vector3(side * 0.04f, 0f, 0f), tip + up + front, tip + up - front, tip - up - front, tip - up + front);
                b.Face(new Vector3(side * 0.04f, 0f, 0f), knot + up * 0.35f + front, knot + up * 0.35f - front, tip + up - front, tip + up + front);
                b.Face(new Vector3(side * 0.04f, 0f, 0f), knot - up * 0.35f + front, knot - up * 0.35f - front, tip - up - front, tip - up + front);
            }
            b.Color = Sculpt.Shade(Sculpt.Lin(color), 0.78f);
            b.Box(Vector3.zero, new Vector3(0.026f, 0.034f, 0.03f));
            return b.Build("AnimalBowTie");
        });
    }
}
