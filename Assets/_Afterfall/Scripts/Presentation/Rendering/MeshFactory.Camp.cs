using UnityEngine;
using S = Afterfall.Presentation.StructureSlot;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Camping gear and traps set up from the backpack: a sleeping bag laid out, a ridge tent, a hide tent on wooden
    /// poles, a tarp lean-to, a wire cage trap, a wire snare and a spring trap. The origin is on the ground at the centre; X is the length.
    /// They lie on the ground as it slopes (<c>GroundFit</c>); cloth and poles go on below it, for ground that is not quite even.
    /// </summary>
    internal static partial class StructureModels
    {
        /// <summary>A sleeping bag laid out flat: tapering to the foot (−X), the hood at +X turned back to show the lining.</summary>
        public static void SleepingBagLaid(StructureKit k, float sx, float sz, Color tone)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color shell = Rel(tone, StructurePalette.Fabric);
            Color lining = Rel(new Color(0.78f, 0.74f, 0.66f), StructurePalette.Fabric);
            Color seam = Scale(shell, 0.7f);
            // Groundsheet-flat body in three quilted sections, narrower towards the feet.
            k.Span(S.Fabric, new Vector3(-hx + 0.05f, 0f, -hz * 0.62f), new Vector3(-hx * 0.3f, 0.09f, hz * 0.62f), shell, 0.04f);
            k.Span(S.Fabric, new Vector3(-hx * 0.3f, 0f, -hz * 0.8f), new Vector3(hx * 0.35f, 0.11f, hz * 0.8f), shell, 0.045f);
            k.Span(S.Fabric, new Vector3(hx * 0.35f, 0f, -hz * 0.86f), new Vector3(hx - 0.3f, 0.1f, hz * 0.86f), shell, 0.045f);
            // The underside settles into every dip.
            k.Span(S.Fabric, new Vector3(-hx + 0.08f, -0.06f, -hz * 0.58f), new Vector3(-hx * 0.3f, 0.04f, hz * 0.58f), Scale(shell, 0.6f));
            k.Span(S.Fabric, new Vector3(-hx * 0.3f, -0.06f, -hz * 0.76f), new Vector3(hx - 0.33f, 0.04f, hz * 0.76f), Scale(shell, 0.6f));
            foreach (float x in new[] { -hx * 0.3f, hx * 0.35f })
                k.Span(S.Fabric, new Vector3(x - 0.012f, 0.002f, -hz * 0.78f), new Vector3(x + 0.012f, 0.115f, hz * 0.78f), seam, 0.006f);
            // The zip along one side.
            k.Span(S.Fabric, new Vector3(-hx + 0.1f, 0.02f, hz * 0.8f), new Vector3(hx - 0.35f, 0.06f, hz * 0.84f), Scale(seam, 0.6f), 0.004f);
            // The top turned back at the head, lining showing, and the hood.
            k.Span(S.Fabric, new Vector3(hx * 0.15f, 0.1f, -hz * 0.8f), new Vector3(hx - 0.32f, 0.125f, hz * 0.8f), lining, 0.01f);
            k.Cylinder(S.Fabric, new Vector3(hx * 0.15f, 0.12f, -hz * 0.82f), new Vector3(hx * 0.15f, 0.12f, hz * 0.82f), 0.035f, 0.035f, 10, shell);
            k.Sphere(S.Fabric, new Vector3(hx - 0.2f, 0.05f, 0f), new Vector3(0.2f, 0.07f, hz * 0.8f), shell, 2, true);
            k.Sphere(S.Fabric, new Vector3(hx - 0.24f, 0.12f, 0f), new Vector3(0.13f, 0.045f, hz * 0.5f), lining, 1, true);
        }

        /// <summary>
        /// A tent along X with its door at +X: "tent" a nylon ridge tent on metal poles with guy lines and pegs, "hide_tent"
        /// hides lashed over an A-frame of wooden poles, "lean_to" a tarp sloping from a ridge pole down to the ground.
        /// </summary>
        public static void Tent(StructureKit k, string kind, float sx, float sy, float sz, Color tone)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            bool hide = kind == "hide_tent", leanTo = kind == "lean_to";
            Color canvas = Rel(tone, StructurePalette.Fabric);
            Color under = Scale(canvas, 0.55f);
            Color pole = hide || leanTo ? Board(k, 3, WoodTone(new Color(0.5f, 0.4f, 0.3f))) : Rel(new Color(0.6f, 0.62f, 0.64f), StructurePalette.Metal);
            S poleSlot = hide || leanTo ? S.Bark : S.Metal;
            float pr = hide || leanTo ? 0.035f : 0.012f;

            if (leanTo)
            {
                // Two forked sticks hold a ridge pole; the tarp runs from it down to the ground at −Z, pegged.
                float ridgeZ = hz * 0.55f;
                foreach (float x in new[] { -hx, hx })
                {
                    k.Cylinder(poleSlot, new Vector3(x, -Below, ridgeZ), new Vector3(x, sy + 0.08f, ridgeZ), pr, pr * 0.8f, 7, pole);
                    k.Cylinder(poleSlot, new Vector3(x, sy - 0.05f, ridgeZ), new Vector3(x + Mathf.Sign(x) * 0.08f, sy + 0.12f, ridgeZ + 0.05f), pr * 0.6f, pr * 0.5f, 6, pole);
                }
                k.Cylinder(poleSlot, new Vector3(-hx - 0.12f, sy, ridgeZ), new Vector3(hx + 0.12f, sy, ridgeZ), pr * 0.9f, pr * 0.9f, 7, pole);
                Vector3 a = new Vector3(-hx - 0.05f, sy + 0.02f, ridgeZ), b = new Vector3(hx + 0.05f, sy + 0.02f, ridgeZ);
                // On past the pegs into the turf, in the plane of the tarp.
                float back = -hz - (ridgeZ + hz) * Below / sy;
                Vector3 c = new Vector3(hx + 0.05f, 0.02f - Below, back), d = new Vector3(-hx - 0.05f, 0.02f - Below, back);
                k.Face(S.Fabric, canvas, new Vector3(0f, 0f, ridgeZ), a, b, c, d);
                k.Face(S.Fabric, under, new Vector3(0f, sy * 2f, -hz * 2f), a, b, c, d);
                // A flap hanging over the back of the ridge, and the pegs.
                k.Face(S.Fabric, canvas, new Vector3(0f, 0f, -hz), a, b, new Vector3(hx + 0.05f, sy - 0.25f, ridgeZ + 0.12f), new Vector3(-hx - 0.05f, sy - 0.25f, ridgeZ + 0.12f));
                k.Face(S.Fabric, under, new Vector3(0f, sy * 2f, hz * 2f), a, b, new Vector3(hx + 0.05f, sy - 0.25f, ridgeZ + 0.12f), new Vector3(-hx - 0.05f, sy - 0.25f, ridgeZ + 0.12f));
                foreach (float x in new[] { -hx, 0f, hx })
                    k.Cylinder(S.Timber, new Vector3(x, -Below, -hz - 0.04f), new Vector3(x, 0.08f, -hz - 0.06f), 0.012f, 0.01f, 5, Board(k, 7, WoodTone(new Color(0.6f, 0.5f, 0.38f))));
                k.Span(S.Fabric, new Vector3(-hx + 0.1f, -0.04f, -hz + 0.25f), new Vector3(hx - 0.1f, 0.02f, ridgeZ - 0.05f), Scale(canvas, 0.8f), 0.01f);
                return;
            }

            // Ridge tent: two sloping sides, a closed back end and a front end with the door.
            Vector3 r0 = new Vector3(-hx, sy, 0f), r1 = new Vector3(hx, sy, 0f);
            // The walls reach the ground at the edge of the floor and go on into it, in their own plane.
            float low = 0.01f - Below, foot = hz * (sy - low) / (sy - 0.01f);
            Vector3 b0 = new Vector3(-hx, low, -foot), b1 = new Vector3(hx, low, -foot);
            Vector3 f0 = new Vector3(-hx, low, foot), f1 = new Vector3(hx, low, foot);
            Vector3 centre = new Vector3(0f, sy * 0.35f, 0f);
            Vector3 outside = new Vector3(0f, sy * 4f, 0f);
            DoubleFace(k, canvas, under, centre, r0, r1, b1, b0);
            DoubleFace(k, canvas, under, centre, r1, r0, f0, f1);
            DoubleFace(k, canvas, under, centre, r0, b0, f0);
            // The front: two door flaps tied back, leaving a dark triangle.
            Vector3 doorTop = r1 + new Vector3(0.002f, -0.04f, 0f);
            k.Face(S.Fabric, Scale(canvas, 0.25f), centre, doorTop, new Vector3(hx + 0.002f, low, foot * 0.45f), new Vector3(hx + 0.002f, low, -foot * 0.45f));
            DoubleFace(k, canvas, under, centre, r1, new Vector3(hx, low, -foot * 0.45f), b1);
            DoubleFace(k, canvas, under, centre, r1, f1, new Vector3(hx, low, foot * 0.45f));
            foreach (float z in new[] { -1f, 1f })
                k.Cylinder(S.Fabric, new Vector3(hx + 0.01f, 0.05f, z * hz * 0.5f), new Vector3(hx + 0.01f, sy * 0.55f, z * hz * 0.22f), 0.03f, 0.02f, 8, canvas);
            if (hide)
            {
                // Hides lashed in panels: seams across the slopes, and an A-frame of poles crossing above the ridge.
                for (int i = 1; i < 3; i++)
                {
                    float x = -hx + sx * i / 3f;
                    foreach (float z in new[] { -1f, 1f })
                        k.Tube(S.Fabric, new[] { new Vector3(x, sy + 0.01f, 0f), new Vector3(x, 0.02f, z * (hz + 0.01f)) }, 0.012f, 5, Scale(canvas, 0.6f));
                }
                foreach (float x in new[] { -hx, hx })
                    foreach (float z in new[] { -1f, 1f })
                        k.Cylinder(poleSlot, new Vector3(x, -Below, z * (hz - 0.05f + 0.04f)), new Vector3(x, sy + 0.25f, -z * 0.12f), pr, pr * 0.8f, 7, pole);
                k.Cylinder(poleSlot, new Vector3(-hx - 0.15f, sy + 0.02f, 0f), new Vector3(hx + 0.15f, sy + 0.02f, 0f), pr * 0.9f, pr * 0.9f, 7, pole);
                return;
            }
            // Metal end poles and a guy line from each to a peg: thick and dark enough not to break up into bright dots before the
            // tent from a few steps away.
            foreach (float x in new[] { -hx, hx })
            {
                float s = Mathf.Sign(x);
                k.Cylinder(poleSlot, new Vector3(x, -Below, 0f), new Vector3(x, sy + 0.06f, 0f), pr, pr, 6, pole);
                Vector3 peg = new Vector3(x + s * 0.7f, 0f, 0f);
                k.Tube(S.Fabric, new[] { new Vector3(x, sy + 0.04f, 0f), peg + Vector3.up * 0.05f }, 0.007f, 4, Rel(new Color(0.45f, 0.43f, 0.35f), StructurePalette.Fabric));
                k.Cylinder(S.Metal, peg + new Vector3(0f, -0.16f, 0f), peg + new Vector3(-s * 0.02f, 0.07f, 0f), 0.006f, 0.006f, 5, pole);
            }
            foreach (float x in new[] { -hx * 0.6f, hx * 0.6f })
                foreach (float z in new[] { -1f, 1f })
                    k.Cylinder(S.Metal, new Vector3(x, -Below, z * (hz + 0.05f)), new Vector3(x, 0.06f, z * (hz + 0.07f)), 0.005f, 0.005f, 5, pole);
        }

        /// <summary>How far cloth, poles and pegs go on below the ground.</summary>
        private const float Below = 0.12f;

        private static void DoubleFace(StructureKit k, Color outer, Color inner, Vector3 centre, params Vector3[] poly)
        {
            k.Face(S.Fabric, outer, centre, poly);
            // The same panel seen from inside: the "inside" point is pushed out past the panel.
            Vector3 mid = Vector3.zero;
            foreach (Vector3 p in poly) mid += p;
            mid /= poly.Length;
            k.Face(S.Fabric, inner, mid + (mid - centre) * 4f, poly);
        }

        /// <summary>A wire cage trap: a sheet-metal floor, a box of mesh, the trapdoor at +X and a carry handle on top.</summary>
        public static void CageTrap(StructureKit k, float sx, float sy, float sz)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color wire = Rel(new Color(0.55f, 0.57f, 0.58f), StructurePalette.Metal);
            Color dark = Scale(wire, 0.7f);
            const float w = 0.0045f;
            k.Span(S.Metal, new Vector3(-hx, 0f, -hz), new Vector3(hx, 0.012f, hz), dark, 0.002f);
            // Corner edges.
            foreach (float x in new[] { -hx, hx })
                foreach (float z in new[] { -hz, hz })
                    k.Tube(S.Metal, new[] { new Vector3(x, 0f, z), new Vector3(x, sy, z) }, w * 1.4f, 4, wire);
            foreach (float y in new[] { 0.012f, sy })
                foreach (float z in new[] { -hz, hz })
                    k.Tube(S.Metal, new[] { new Vector3(-hx, y, z), new Vector3(hx, y, z) }, w * 1.4f, 4, wire);
            foreach (float x in new[] { -hx, hx })
                k.Tube(S.Metal, new[] { new Vector3(x, sy, -hz), new Vector3(x, sy, hz) }, w * 1.4f, 4, wire);
            // The mesh: wires every 5 cm along the sides and the top.
            int nx = Mathf.Max(2, Mathf.RoundToInt(sx / 0.05f));
            for (int i = 1; i < nx; i++)
            {
                float x = -hx + sx * i / nx;
                k.Tube(S.Metal, new[] { new Vector3(x, 0.012f, -hz), new Vector3(x, sy, -hz), new Vector3(x, sy, hz), new Vector3(x, 0.012f, hz) }, w, 3, wire);
            }
            int ny = Mathf.Max(2, Mathf.RoundToInt(sy / 0.05f));
            for (int i = 1; i < ny; i++)
            {
                float y = sy * i / ny;
                foreach (float z in new[] { -hz, hz })
                    k.Tube(S.Metal, new[] { new Vector3(-hx, y, z), new Vector3(hx, y, z) }, w, 3, wire);
                k.Tube(S.Metal, new[] { new Vector3(-hx, y, -hz), new Vector3(-hx, y, hz) }, w, 3, wire);
            }
            // The trapdoor, propped open, and the handle.
            k.Face(S.Metal, dark, new Vector3(hx - 0.2f, sy * 0.5f, 0f), new Vector3(hx, sy, -hz + 0.01f), new Vector3(hx, sy, hz - 0.01f), new Vector3(hx + sy * 0.7f, sy * 0.75f, hz - 0.01f), new Vector3(hx + sy * 0.7f, sy * 0.75f, -hz + 0.01f));
            k.Tube(S.Metal, new[] { new Vector3(-0.08f, sy, 0f), new Vector3(-0.06f, sy + 0.06f, 0f), new Vector3(0.06f, sy + 0.06f, 0f), new Vector3(0.08f, sy, 0f) }, w * 1.6f, 5, wire);
        }

        /// <summary>A wire snare: a noose hung from a stick laid across two forked stakes, over a run in the grass.</summary>
        public static void Snare(StructureKit k, float sx, float sz)
        {
            float hx = sx * 0.5f;
            Color wood = Board(k, 5, WoodTone(new Color(0.52f, 0.42f, 0.3f)));
            Color wire = Rel(new Color(0.7f, 0.66f, 0.5f), StructurePalette.Metal);
            const float h = 0.24f;
            foreach (float x in new[] { -hx * 0.8f, hx * 0.8f })
            {
                k.Cylinder(S.Bark, new Vector3(x, -0.05f, 0f), new Vector3(x, h + 0.03f, 0f), 0.012f, 0.01f, 6, wood);
                k.Cylinder(S.Bark, new Vector3(x, h - 0.03f, 0f), new Vector3(x + 0.03f, h + 0.06f, 0.01f), 0.007f, 0.006f, 5, wood);
            }
            k.Cylinder(S.Bark, new Vector3(-hx, h + 0.01f, 0f), new Vector3(hx, h + 0.02f, 0f), 0.011f, 0.01f, 6, wood);
            // The noose hangs from the cross-stick, a hand's width off the ground.
            k.Tube(S.Metal, new[] { new Vector3(0f, h, 0f), new Vector3(0f, 0.17f, 0f) }, 0.0025f, 4, wire);
            k.Ring(S.Metal, new Vector3(0f, 0.11f, 0f), Vector3.right, 0.06f, 0.0025f, 16, 4, wire);
            // A trodden run under it.
            k.Span(S.Soil, new Vector3(-0.08f, -0.03f, -sz * 0.5f), new Vector3(0.08f, 0.008f, sz * 0.5f), Rel(new Color(0.36f, 0.3f, 0.22f), StructurePalette.Soil), 0.004f);
        }
        /// <summary>A spring trap for mice and rats: a pine board with a wire bow, its spring and the bait trigger.</summary>
        public static void SpringTrap(StructureKit k, float sx, float sz)
        {
            float hx = sx * 0.5f, hz = sz * 0.5f;
            Color pine = Board(k, 9, WoodTone(new Color(0.78f, 0.64f, 0.45f)));
            Color steel = Rel(new Color(0.62f, 0.63f, 0.64f), StructurePalette.Metal);
            k.Span(S.Timber, new Vector3(-hx, 0f, -hz), new Vector3(hx, 0.012f, hz), pine, 0.002f);
            // The bow lies set, swung back over the far end; the spring coils at the middle.
            k.Tube(S.Metal, new[] { new Vector3(0f, 0.014f, -hz * 0.8f), new Vector3(-hx * 0.85f, 0.014f, -hz * 0.8f), new Vector3(-hx * 0.85f, 0.014f, hz * 0.8f), new Vector3(0f, 0.014f, hz * 0.8f) }, 0.0016f, 4, steel);
            foreach (float z in new[] { -1f, 1f })
                k.Ring(S.Metal, new Vector3(0f, 0.018f, z * hz * 0.55f), Vector3.forward, 0.006f, 0.0015f, 10, 4, steel);
            k.Cylinder(S.Metal, new Vector3(0f, 0.018f, -hz * 0.8f), new Vector3(0f, 0.018f, hz * 0.8f), 0.0015f, 0.0015f, 4, steel);
            // The trigger plate and the arm that holds the bow back.
            k.Span(S.Metal, new Vector3(hx * 0.35f, 0.012f, -0.012f), new Vector3(hx * 0.6f, 0.016f, 0.012f), steel, 0.001f);
            k.Cylinder(S.Metal, new Vector3(-hx * 0.85f, 0.016f, 0f), new Vector3(hx * 0.45f, 0.017f, 0f), 0.0012f, 0.0012f, 4, steel);
        }
    }
}
