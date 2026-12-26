using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>Odd things put to their own use: a roll of film in its canister and a steel jerrycan. Real sizes in metres.</summary>
    public static partial class ItemShapes
    {
        private static void RegisterUtility()
        {
            const string g = "utility";
            Add(g, "film_roll", ItemPose.Upright, MatGrounded(FilmRoll));
            Add(g, "jerrycan", ItemPose.Upright, Jerrycan);
        }

        /// <summary>
        /// A roll of film in its canister, standing: the printed tin between its metal ends, the spool's knob on top, and the
        /// tongue of film out of the lip with its sprocket holes. Colours: label, film, metal.
        /// </summary>
        private static void FilmRoll(ItemMesh m, ShapeArgs a)
        {
            Rgba label = a.C(0, "#E2B93B"), film = a.C(1, "#3A2A1E"), metal = a.C(2, "#B8BCC2");
            const float R = 0.0125f, H = 0.045f;
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(0f, 0.002f, 0f), R, H - 0.004f, 24, label, label.Darker(0.1f));
            // A dark band printed round the tin.
            Prim.Cylinder(m, Xf.Move(0f, H * 0.36f, 0f), R + 0.0002f, H * 0.18f, 24, film.Darker(0.3f), film.Darker(0.3f));
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Identity, R + 0.0006f, 0.0022f, 24, metal, metal);
            Prim.Cylinder(m, Xf.Move(0f, H - 0.0022f, 0f), R + 0.0006f, 0.0022f, 24, metal, metal);
            m.Surface = ItemSurface.Plain;
            Prim.Cylinder(m, Xf.Move(0f, H, 0f), 0.0045f, 0.006f, 14, film.Darker(0.2f), film.Darker(0.2f));
            Prim.Cylinder(m, Xf.Move(0f, -0.003f, 0f), 0.003f, 0.003f, 10, film.Darker(0.2f), film.Darker(0.2f));
            // The felt-lined lip, and the film's tongue out of it, sprocket holes along both edges.
            Prim.Box(m, Xf.Move(R * 0.72f, H * 0.5f, R * 0.72f) * Xf.RotY(-45f), 0.005f, H - 0.006f, 0.007f, film.Darker(0.5f));
            Xf tongue = Xf.Move(R * 0.95f + 0.009f, H * 0.5f, R * 0.95f + 0.004f) * Xf.RotY(-25f);
            Prim.Box(m, tongue, 0.022f, H - 0.012f, 0.0007f, film);
            for (int i = 0; i < 4; i++)
                foreach (float y in new[] { -1f, 1f })
                    Prim.Box(m, tongue * Xf.Move(-0.008f + i * 0.0055f, y * (H * 0.5f - 0.009f), 0f), 0.0025f, 0.0022f, 0.0011f, film.Darker(0.7f));
        }

        /// <summary>
        /// A 20-litre steel jerrycan, standing: the flat can with its welded seam round the edge and an X pressed into each
        /// side, three handles in a row across the top and the spout with its cap at the corner. Colours: paint, fittings.
        /// </summary>
        private static void Jerrycan(ItemMesh m, ShapeArgs a)
        {
            Rgba paint = a.C(0, "#6E7B3A"), fit = a.C(1, "#3E4428");
            const float H = 0.44f, W = 0.345f, D = 0.165f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, H * 0.5f, 0f), W, H, D, 0.12f, paint, 16);
            // The seam where the two halves are welded, standing proud all round the edge.
            Prim.Box(m, Xf.Move(0f, H * 0.5f, 0f), W + 0.008f, H + 0.006f, 0.008f, paint.Darker(0.12f));
            // An X pressed into each face, to stiffen it.
            float diag = MathF.Sqrt(W * W + H * H) * 0.78f, ang = MathF.Atan2(H, W) * 180f / MathF.PI;
            foreach (float s in new[] { -1f, 1f })
                foreach (float t in new[] { -1f, 1f })
                    Prim.Box(m, Xf.Move(0f, H * 0.5f, s * (D * 0.5f + 0.001f)) * Xf.RotZ(t * ang), diag, 0.02f, 0.004f, paint.Darker(0.07f));
            // Three handles in a row along the top, each on two short posts.
            foreach (float x in new[] { -0.115f, -0.03f, 0.055f })
            {
                Prim.Rod(m, Xf.Identity, new P3(x - 0.035f, H + 0.04f, 0f), new P3(x + 0.035f, H + 0.04f, 0f), 0.009f, 10, paint);
                foreach (float e in new[] { -1f, 1f })
                    Prim.Box(m, Xf.Move(x + e * 0.035f, H + 0.018f, 0f), 0.01f, 0.044f, 0.022f, paint);
            }
            // The spout at the corner, leaning out, with its cap and locking lever.
            Xf spout = Xf.Move(0.125f, H - 0.012f, 0f) * Xf.RotZ(-28f);
            Prim.Cylinder(m, spout, 0.022f, 0.045f, 16, fit, fit);
            Prim.Cylinder(m, spout * Xf.Move(0f, 0.045f, 0f), 0.027f, 0.018f, 16, fit.Darker(0.1f), fit.Darker(0.1f));
            Prim.Box(m, spout * Xf.Move(-0.03f, 0.03f, 0f) * Xf.RotZ(20f), 0.012f, 0.06f, 0.014f, fit);
            m.Spout = spout.Point(new P3(0f, 0.063f, 0f));
        }
    }
}
