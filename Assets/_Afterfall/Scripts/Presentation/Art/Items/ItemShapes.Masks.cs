using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Filters for smoke masks (<c>MaskRules</c>): a gas mask's screw-in canister, a crafted tin packed with charcoal and
    /// rag, a rag pad round a charcoal layer, and a builders respirator's pair of cartridges. Real sizes in metres, lying on
    /// y = 0, centred.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterMasks()
        {
            Add("leftovers", "mask_filter", ItemPose.Flat, MatGrounded(MaskFilter));
        }

        /// <summary>
        /// A mask filter by <c>kind</c>: 0 a ribbed steel canister (colour 0) with a threaded brass neck (colour 2) and a grey
        /// perforated face (colour 1); 1 a tin can (colour 0) stuffed with rag (colour 2) over black charcoal (colour 1), a
        /// wire twisted round it; 2 a flat pad of rag (colour 0) bound with string (colour 2), black charcoal showing at its
        /// edge (colour 1); 3 two pink round cartridges (colour 0) on dark bayonet mounts (colour 1), side by side.
        /// </summary>
        private static void MaskFilter(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)a.P("kind", 0f);
            Rgba c0 = a.C(0, "#3A3E42"), c1 = a.C(1, "#8A8F96"), c2 = a.C(2, "#C9A227");
            switch (kind)
            {
                case 1:
                {
                    // A tin on its side would roll: it stands, open end up, the rag bulging out of it.
                    const float r = 0.038f, h = 0.075f;
                    m.Surface = ItemSurface.Metal;
                    Prim.Lathe(m, Xf.Identity, new[] { r, r, r * 1.03f, r * 1.03f, r }, new[] { 0f, 0.004f, 0.006f, h - 0.006f, h }, 18, c0, null, true, false);
                    foreach (float y in new[] { h * 0.3f, h * 0.55f })
                        Prim.Torus(m, Xf.Move(0f, y, 0f), r * 1.04f, 0.0015f, 18, 4, c0.Darker(0.12f));
                    m.Surface = ItemSurface.Matte;
                    Prim.Disc(m, Xf.Identity, r * 0.96f, h - 0.012f, 18, new P3(0f, 1f, 0f), c1);
                    m.Surface = ItemSurface.Fabric;
                    Prim.Ellipsoid(m, Xf.Move(0f, h - 0.004f, 0f), r * 0.9f, 0.016f, r * 0.85f, c2, 12);
                    Prim.Ellipsoid(m, Xf.Move(r * 0.3f, h + 0.008f, -r * 0.2f), r * 0.45f, 0.012f, r * 0.4f, c2.Darker(0.08f), 10);
                    m.Surface = ItemSurface.Metal;
                    Prim.Torus(m, Xf.Move(0f, h * 0.8f, 0f), r * 1.05f, 0.0012f, 18, 4, new Rgba(0.55f, 0.56f, 0.58f, 1f));
                    break;
                }
                case 2:
                {
                    const float w = 0.1f, d = 0.07f, t = 0.018f;
                    m.Surface = ItemSurface.Matte;
                    Prim.RoundBox(m, Xf.Move(0f, t * 0.5f, 0f), w * 0.94f, t * 0.55f, d * 0.94f, 0.004f, c1);
                    m.Surface = ItemSurface.Fabric;
                    Prim.RoundBox(m, Xf.Move(0f, t * 0.28f, 0f), w, t * 0.5f, d, 0.006f, c0.Darker(0.05f));
                    Prim.RoundBox(m, Xf.Move(0f, t * 0.78f, 0f), w, t * 0.5f, d, 0.006f, c0);
                    // A loose corner of rag folded back, and two turns of string.
                    Prim.Box(m, Xf.Move(w * 0.38f, t * 1.06f, d * 0.32f) * Xf.RotY(35f) * Xf.RotZ(-8f), w * 0.3f, 0.002f, d * 0.28f, c0.Lighter(0.06f));
                    foreach (float x in new[] { -w * 0.22f, w * 0.18f })
                        Prim.Box(m, Xf.Move(x, t * 0.55f, 0f), 0.003f, t * 1.15f, d * 1.02f, c2);
                    break;
                }
                case 3:
                {
                    const float r = 0.034f, h = 0.022f;
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Xf at = Xf.Move(s * (r + 0.004f), 0f, 0f);
                        m.Surface = ItemSurface.Plain;
                        Prim.Cylinder(m, at, r * 0.72f, 0.006f, 16, c1);
                        Prim.Lathe(m, at * Xf.Move(0f, 0.006f, 0f), new[] { r, r, r * 0.92f }, new[] { 0f, h - 0.004f, h }, 20, c0, null, true, true);
                        // The intake face: a ring of slots round a raised centre.
                        for (int i = 0; i < 8; i++)
                        {
                            float ang = i * 45f;
                            Prim.Box(m, at * Xf.Move(0f, 0.006f + h + 0.0005f, 0f) * Xf.RotY(ang) * Xf.Move(r * 0.58f, 0f, 0f), r * 0.32f, 0.001f, 0.003f,
                                c0.Darker(0.25f));
                        }
                        Prim.Cylinder(m, at * Xf.Move(0f, 0.006f + h, 0f), r * 0.22f, 0.003f, 12, c2);
                    }
                    break;
                }
                default:
                {
                    // Lying on its side: the canister's axis along X, the threaded neck to -X.
                    const float r = 0.045f, len = 0.085f;
                    Xf axis = Xf.Move(0f, r, 0f) * Xf.RotZ(90f);
                    m.Surface = ItemSurface.Painted;
                    Prim.Lathe(m, axis * Xf.Move(0f, -len * 0.5f, 0f), new[] { r * 0.96f, r, r, r * 0.96f }, new[] { 0f, 0.004f, len - 0.004f, len }, 22, c0, null,
                        false, false);
                    for (int i = 1; i < 5; i++)
                        Prim.Torus(m, axis * Xf.Move(0f, -len * 0.5f + len * i / 5f, 0f), r * 1.005f, 0.0016f, 22, 4, c0.Darker(0.15f));
                    // The perforated intake face at +X, and the brass neck at -X.
                    m.Surface = ItemSurface.Metal;
                    Prim.Disc(m, axis * Xf.Move(0f, len * 0.5f, 0f), r * 0.96f, 0f, 22, new P3(0f, 1f, 0f), c1);
                    for (int ring = 1; ring <= 2; ring++)
                        for (int i = 0; i < 6 * ring; i++)
                        {
                            float ang = i * 360f / (6 * ring), rr = r * 0.3f * ring;
                            Prim.Cylinder(m, axis * Xf.Move(0f, len * 0.5f - 0.0005f, 0f) * Xf.RotY(ang) * Xf.Move(rr, 0f, 0f), 0.0035f, 0.001f, 6,
                                c1.Darker(0.45f));
                        }
                    Prim.Disc(m, axis * Xf.Move(0f, -len * 0.5f, 0f), r * 0.96f, 0f, 22, new P3(0f, -1f, 0f), c0.Darker(0.1f));
                    Prim.Cylinder(m, axis * Xf.Move(0f, -len * 0.5f - 0.016f, 0f), r * 0.5f, 0.016f, 18, c2);
                    for (int i = 0; i < 3; i++)
                        Prim.Torus(m, axis * Xf.Move(0f, -len * 0.5f - 0.004f - i * 0.005f, 0f), r * 0.5f, 0.0012f, 18, 4, c2.Darker(0.15f));
                    break;
                }
            }
        }
    }
}
