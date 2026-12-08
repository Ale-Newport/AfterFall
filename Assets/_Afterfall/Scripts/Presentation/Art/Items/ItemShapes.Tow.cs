using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Tow chains (<c>TowRules</c>): a heavy chain coiled on the ground, the same with a forged hook at its end, a large hook
    /// on its own, and the single link the chain between two hitched vehicles is drawn with. Real sizes in metres.
    /// </summary>
    public static partial class ItemShapes
    {
        /// <summary>A heavy link: its ring radius and wire gauge (m), and how far it is drawn out along its length.</summary>
        private const float TowLinkR = 0.014f, TowLinkGauge = 0.0045f, TowLinkStretch = 1.55f;

        /// <summary>Centre-to-centre spacing of heavy links in a chain (m).</summary>
        public static float TowLinkPitch => 2f * (TowLinkStretch * TowLinkR - TowLinkGauge);

        private static void RegisterTow()
        {
            Add("leftovers", "tow_chain", ItemPose.Flat, MatGrounded(TowChain));
            Add("leftovers", "tow_link", ItemPose.Flat, TowLink);
        }

        /// <summary>
        /// By <c>kind</c>: 0 a heavy chain coiled flat in a loose spiral, its links alternately lying and standing (colours 0
        /// and 1); 1 the same with a forged hook (colour 2) on its outer end; 2 a large forged hook on its own with an eye
        /// at its shank, lying flat.
        /// </summary>
        private static void TowChain(ItemMesh m, ShapeArgs a)
        {
            int kind = (int)a.P("kind", 0f);
            Rgba steel = a.C(0, "#6E747A"), alt = a.C(1, "#61676D"), forged = a.C(2, "#45494E");
            m.Surface = ItemSurface.Metal;
            if (kind == 2)
            {
                Hook(m, Xf.RotY(-30f), 1.4f, forged);
                return;
            }
            // A flat spiral from the inside out, a link every pitch along it.
            const float r0 = 0.05f, r1 = 0.16f, turns = 2.2f;
            float b = (r1 - r0) / (turns * 2f * MathF.PI), theta = 0f, r = r0;
            float pitch = TowLinkPitch;
            int i = 0;
            P3 last = P3.Zero;
            float lastYaw = 0f;
            while (theta < turns * 2f * MathF.PI && i < 80)
            {
                r = r0 + b * theta;
                var pos = new P3(r * MathF.Cos(theta), 0f, r * MathF.Sin(theta));
                // The tangent of the spiral, as a yaw about Y (the link's length is along X).
                float tx = -MathF.Sin(theta) * r + b * MathF.Cos(theta), tz = MathF.Cos(theta) * r + b * MathF.Sin(theta);
                float yaw = -MathF.Atan2(tz, tx) * 180f / MathF.PI;
                bool flat = i % 2 == 0;
                float y = flat ? TowLinkGauge + TowLinkGauge * 0.3f : TowLinkR + TowLinkGauge;
                Xf at = Xf.Move(pos.X, y, pos.Z) * Xf.RotY(yaw) * (flat ? Xf.Identity : Xf.RotX(90f)) * Xf.Scale(TowLinkStretch, 1f, 1f);
                Prim.Torus(m, at, TowLinkR, TowLinkGauge, 10, 5, flat ? steel : alt);
                last = pos;
                lastYaw = yaw;
                theta += pitch / Math.Max(r, 0.02f);
                i++;
            }
            if (kind == 1)
                Hook(m, Xf.Move(last.X, 0f, last.Z) * Xf.RotY(lastYaw + 90f) * Xf.Move(0f, 0f, -0.012f), 1f, forged);
        }

        /// <summary>
        /// A forged hook lying flat, built along -Z from its eye at the origin: a ring, a straight shank and a tapering bend
        /// whose point turns back up toward the shank. <paramref name="size"/> scales it.
        /// </summary>
        private static void Hook(ItemMesh m, Xf xf, float size, Rgba c)
        {
            float t = 0.008f * size, eye = 0.016f * size, shank = 0.07f * size, bend = 0.032f * size;
            Prim.Torus(m, xf * Xf.Move(0f, t, 0f), eye, t * 0.8f, 14, 6, c);
            // Shank from the eye down to the bend, then round the bend to the point.
            int n = 14;
            var path = new P3[n + 2];
            var radius = new float[n + 2];
            path[0] = new P3(0f, t, -eye);
            radius[0] = t;
            path[1] = new P3(0f, t, -eye - shank);
            radius[1] = t;
            for (int k = 0; k < n; k++)
            {
                float f = (k + 1f) / n, ang = MathF.PI * 1.15f * f;
                path[k + 2] = new P3(bend - bend * MathF.Cos(ang), t, -eye - shank - bend * MathF.Sin(ang));
                radius[k + 2] = t * (1f - 0.55f * f);
            }
            Prim.Tube(m, xf, path, radius, 10, c);
        }

        /// <summary>One heavy link centred on the origin, its length along Z: the chain between two hitched vehicles is drawn link by link.</summary>
        private static void TowLink(ItemMesh m, ShapeArgs a)
        {
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.RotY(90f) * Xf.Scale(TowLinkStretch, 1f, 1f) * Xf.RotX(90f), TowLinkR * 2.2f, TowLinkGauge * 2.2f, 12, 6, a.C(0, "#5E6368"));
        }
    }
}
