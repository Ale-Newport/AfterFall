using System;

namespace Afterfall.Presentation.Art.Items
{
    /// <summary>
    /// Washroom and laundry fittings set down or hung at a settlement (<c>FurnitureRules.Washroom</c>, <c>Latrine</c>,
    /// <c>Laundry</c>): sink units, utility sinks, wall basins, toilets, a chemical toilet, a urinal, a shower set,
    /// dishwashers and a washer-dryer, with a water cooler and two dispensers. Real sizes in metres (P w, d, h), standing
    /// on y = 0, centred, the front towards +Z; a piece that hangs has its back flat at z = −d/2.
    /// </summary>
    public static partial class ItemShapes
    {
        private static void RegisterWashrooms()
        {
            const string g = "furniture";
            Add(g, "sink_unit", ItemPose.Upright, SinkUnit);
            Add(g, "utility_sink", ItemPose.Upright, UtilitySink);
            Add(g, "wall_basin", ItemPose.Upright, WallBasin);
            Add(g, "toilet", ItemPose.Upright, Toilet);
            Add(g, "chemical_toilet", ItemPose.Upright, ChemicalToilet);
            Add(g, "urinal", ItemPose.Upright, Urinal);
            Add(g, "shower_set", ItemPose.Upright, ShowerSet);
            Add(g, "dishwasher", ItemPose.Upright, Dishwasher);
            Add(g, "washing_machine", ItemPose.Upright, WashingMachine);
            Add(g, "water_cooler", ItemPose.Upright, WaterCooler);
            Add(g, "towel_dispenser", ItemPose.Upright, TowelDispenser);
            Add(g, "napkin_dispenser", ItemPose.Upright, NapkinDispenser);
        }

        /// <summary>A swan-neck tap rising from (x, y, z) and turning forward over a basin.</summary>
        private static void SwanTap(ItemMesh m, float x, float y, float z, float rise, float reach, Rgba c)
        {
            m.Surface = ItemSurface.Metal;
            Prim.Cylinder(m, Xf.Move(x, y, z), 0.022f, 0.03f, 12, c);
            var path = new[]
            {
                new P3(x, y, z), new P3(x, y + rise * 0.8f, z), new P3(x, y + rise, z + reach * 0.3f), new P3(x, y + rise * 0.9f, z + reach * 0.8f),
                new P3(x, y + rise * 0.7f, z + reach)
            };
            Prim.Tube(m, Xf.Identity, path, new[] { 0.012f, 0.012f, 0.011f, 0.01f, 0.01f }, 10, c);
        }

        /// <summary>
        /// A sink unit: a cupboard with two doors under a worktop with a basin set in it. P kind: 0 a white cupboard with a
        /// steel basin and a ribbed drainer beside it; 1 a stainless unit with two basins and a mixer tap between them.
        /// </summary>
        private static void SinkUnit(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.8f), d = a.P("d", 0.6f), h = a.P("h", 0.9f);
            int kind = (int)a.P("kind", 0f);
            Rgba body = a.C(0, "#E8E4DA"), steel = a.C(1, "#C8CCD0");
            float face = d * 0.5f, plinth = 0.08f, top = 0.04f;
            m.Surface = kind == 0 ? ItemSurface.Painted : ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, plinth * 0.5f, -0.04f), w - 0.04f, plinth, d - 0.08f, Hx("#3A3A3C"));
            Prim.Box(m, Xf.Move(0f, plinth + (h - top - plinth) * 0.5f, 0f), w, h - top - plinth, d, body.Darker(0.05f));
            foreach (float s in Sides)
            {
                // Two doors, each with a small knob near the middle.
                Prim.Box(m, Xf.Move(s * w * 0.25f, plinth + (h - top - plinth) * 0.5f, face + 0.009f), w * 0.5f - 0.012f, h - top - plinth - 0.02f, 0.018f, body);
                Prim.Cylinder(m, Xf.Move(s * 0.04f, h - top - 0.1f, face + 0.018f) * Xf.RotX(90f), 0.012f, 0.02f, 10, steel.Darker(0.2f));
            }
            // The worktop with the basin, drainer and tap.
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, h - top * 0.5f, 0f), w + 0.02f, top, d + 0.02f, kind == 0 ? Hx("#8A7A66") : steel);
            Rgba well = steel.Darker(0.35f);
            if (kind == 0)
            {
                Prim.Box(m, Xf.Move(-w * 0.2f, h + 0.002f, 0.02f), w * 0.5f, 0.004f, d * 0.7f, steel);
                Prim.Box(m, Xf.Move(-w * 0.2f, h + 0.005f, 0.03f), w * 0.4f, 0.003f, d * 0.52f, well);
                Prim.Box(m, Xf.Move(w * 0.26f, h + 0.002f, 0.02f), w * 0.4f, 0.004f, d * 0.7f, steel);
                for (int i = 0; i < 7; i++)
                    Prim.Box(m, Xf.Move(w * 0.26f, h + 0.005f, -d * 0.25f + i * d * 0.08f), w * 0.34f, 0.003f, 0.008f, steel.Darker(0.15f));
                SwanTap(m, -w * 0.2f, h, -face + 0.07f, 0.26f, 0.18f, steel.Lighter(0.2f));
            }
            else
            {
                foreach (float s in Sides) Prim.Box(m, Xf.Move(s * w * 0.22f, h + 0.003f, 0.03f), w * 0.36f, 0.003f, d * 0.55f, well);
                SwanTap(m, 0f, h, -face + 0.07f, 0.24f, 0.2f, steel.Lighter(0.25f));
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A sink on legs. P kind: 0 a deep dark utility basin on four steel legs with a tall tap; 1 a long stainless double
        /// sink with a splashback and an undershelf.
        /// </summary>
        private static void UtilitySink(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.55f), h = a.P("h", 0.9f);
            int kind = (int)a.P("kind", 0f);
            Rgba tub = a.C(0, "#3A3E42"), steel = a.C(1, "#B8BCC0");
            float rim = kind == 1 ? h - 0.12f : h - 0.02f, depth = 0.26f, wall = 0.025f;
            m.Surface = ItemSurface.Metal;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.04f), 0f, sz * (d * 0.5f - 0.04f)), 0.018f, rim - depth + 0.01f, 10, steel.Darker(0.15f));
            if (kind == 1) Prim.Box(m, Xf.Move(0f, 0.2f, 0f), w - 0.06f, 0.02f, d - 0.06f, steel);
            // A hollow basin: its floor and four walls.
            m.Surface = kind == 0 ? ItemSurface.Plain : ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, rim - depth + wall * 0.5f, 0f), w, wall, d, tub.Darker(0.1f));
            foreach (float s in Sides)
            {
                Prim.Box(m, Xf.Move(s * (w * 0.5f - wall * 0.5f), rim - depth * 0.5f, 0f), wall, depth, d, tub);
                Prim.Box(m, Xf.Move(0f, rim - depth * 0.5f, s * (d * 0.5f - wall * 0.5f)), w, depth, wall, tub);
            }
            if (kind == 1)
            {
                Prim.Box(m, Xf.Move(0f, rim - depth * 0.5f, 0f), wall, depth, d, tub);
                Prim.Box(m, Xf.Move(0f, (rim + h) * 0.5f, -d * 0.5f + 0.01f), w, h - rim, 0.02f, tub.Lighter(0.05f));
                foreach (float s in Sides) SwanTap(m, s * w * 0.25f, rim, -d * 0.5f + 0.06f, 0.22f, 0.16f, steel.Lighter(0.25f));
            }
            else SwanTap(m, 0f, rim, -d * 0.5f + 0.05f, 0.25f, 0.2f, steel.Lighter(0.2f));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A basin hung on the wall, its back flat on it. P kind: 0 a small plain basin with one chrome tap; 1 a porcelain basin
        /// with a rolled front edge, two brass cross-head taps and a brass trap down to the wall.
        /// </summary>
        private static void WallBasin(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.45f), d = a.P("d", 0.25f), h = a.P("h", 0.3f);
            int kind = (int)a.P("kind", 0f);
            Rgba china = a.C(0, "#F2F0EA"), metal = a.C(1, "#C8CCD0");
            float back = -d * 0.5f, bowl = h * 0.45f, top = h - 0.02f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, top - bowl * 0.5f, 0f), w, bowl, d, kind == 1 ? 0.05f : 0.03f, china);
            Prim.Box(m, Xf.Move(0f, top + 0.001f, 0.02f), w * 0.72f, 0.004f, d * 0.6f, china.Darker(0.12f));
            if (kind == 1) Prim.Torus(m, Xf.Move(0f, top - 0.01f, d * 0.5f - 0.015f) * Xf.RotZ(90f) * Xf.Scale(1f, w * 0.5f / 0.02f, 1f), 0.02f, 0.012f, 6, 6, china.Lighter(0.1f), 180f);
            // The waste and trap down to the wall.
            m.Surface = ItemSurface.Metal;
            var trap = new[] { new P3(0f, top - bowl, 0.01f), new P3(0f, h * 0.15f, 0.01f), new P3(0f, h * 0.05f, back + 0.04f), new P3(0f, h * 0.05f, back) };
            Prim.Tube(m, Xf.Identity, trap, new[] { 0.016f, 0.016f, 0.016f, 0.016f }, 10, kind == 1 ? metal : Hx("#E8E8E4"));
            if (kind == 1)
            {
                foreach (float s in Sides)
                {
                    float x = s * w * 0.3f;
                    Prim.Cylinder(m, Xf.Move(x, top, back + 0.04f), 0.014f, 0.06f, 10, metal);
                    Prim.Rod(m, Xf.Identity, new P3(x, top + 0.05f, back + 0.04f), new P3(x, top + 0.04f, back + 0.1f), 0.008f, 8, metal);
                    Prim.Box(m, Xf.Move(x, top + 0.075f, back + 0.04f), 0.05f, 0.01f, 0.01f, metal);
                    Prim.Box(m, Xf.Move(x, top + 0.075f, back + 0.04f), 0.01f, 0.01f, 0.05f, metal);
                }
            }
            else SwanTap(m, 0f, top, back + 0.04f, 0.08f, 0.08f, metal.Lighter(0.2f));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A toilet: a pedestal and bowl with a seat and a raised lid. P kind: 0 close-coupled, the cistern sitting on the back
        /// of the pan with a flush lever on its front; 1 low-level, a slim cistern above on a short flush pipe, its lever at the side.
        /// </summary>
        private static void Toilet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.4f), d = a.P("d", 0.7f), h = a.P("h", 0.8f);
            int kind = (int)a.P("kind", 0f);
            Rgba china = a.C(0, "#F4F2EC"), metal = a.C(1, "#C8CCD0");
            float back = -d * 0.5f, seat = 0.42f, bz = d * 0.12f;
            m.Surface = ItemSurface.Plain;
            // The pedestal narrowing up from its foot, and the bowl on it.
            Prim.Lathe(m, Xf.Move(0f, 0f, bz - 0.04f) * Xf.Scale(1f, 1f, 1.3f), new[] { 0.13f, 0.1f, 0.09f, 0.11f }, new[] { 0f, 0.05f, 0.25f, 0.32f }, 18, china);
            Prim.Ellipsoid(m, Xf.Move(0f, seat - 0.08f, bz), w * 0.48f, 0.1f, d * 0.36f, china, 18);
            Prim.Box(m, Xf.Move(0f, seat - 0.12f, back + 0.15f), w * 0.6f, 0.24f, 0.2f, china.Darker(0.03f));
            // The seat: an oval ring; the lid up against the cistern.
            Prim.Torus(m, Xf.Move(0f, seat, bz) * Xf.Scale(1f, 0.5f, 1.35f), w * 0.34f, 0.03f, 24, 6, china.Lighter(0.05f));
            Prim.Box(m, Xf.Move(0f, seat + 0.002f, bz + 0.005f), w * 0.5f, 0.004f, d * 0.4f, Hx("#B8C8D0"));
            float cistern0 = kind == 0 ? seat : h - 0.3f;
            Prim.Box(m, Xf.Move(0f, seat + 0.2f, back + 0.17f) * Xf.RotX(-12f), w * 0.78f, 0.38f, 0.025f, china.Lighter(0.04f));
            // The cistern and its flush.
            Prim.RoundBox(m, Xf.Move(0f, (cistern0 + h) * 0.5f, back + 0.09f), w * (kind == 0 ? 0.95f : 0.85f), h - cistern0, kind == 0 ? 0.18f : 0.13f, 0.02f, china);
            m.Surface = ItemSurface.Metal;
            if (kind == 0) Prim.Cylinder(m, Xf.Move(w * 0.3f, h - 0.06f, back + 0.18f) * Xf.RotX(90f), 0.016f, 0.012f, 12, metal);
            else
            {
                Prim.Rod(m, Xf.Identity, new P3(0f, seat - 0.02f, back + 0.15f), new P3(0f, cistern0, back + 0.09f), 0.02f, 10, metal);
                Prim.Rod(m, Xf.Identity, new P3(-w * 0.42f, h - 0.06f, back + 0.09f), new P3(-w * 0.55f, h - 0.07f, back + 0.12f), 0.007f, 8, metal);
            }
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>A camper's chemical toilet: a waste tank, a seat unit clipped on it with its lid down, a flush pump and a carry handle.</summary>
        private static void ChemicalToilet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.4f), d = a.P("d", 0.45f), h = a.P("h", 0.42f);
            Rgba body = a.C(0, "#E8E4D8"), accent = a.C(1, "#3A6A9A");
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.25f, 0f), w, h * 0.5f, d, 0.03f, body.Darker(0.12f));
            Prim.Box(m, Xf.Move(0f, h * 0.5f, 0f), w + 0.01f, 0.02f, d + 0.01f, accent);
            Prim.RoundBox(m, Xf.Move(0f, h * 0.74f, 0f), w, h * 0.46f, d, 0.04f, body);
            Prim.Torus(m, Xf.Move(0f, h, 0.02f) * Xf.Scale(1f, 0.4f, 1.2f), w * 0.3f, 0.025f, 20, 5, body.Lighter(0.06f));
            Prim.RoundBox(m, Xf.Move(0f, h + 0.02f, 0.01f), w * 0.84f, 0.025f, d * 0.82f, 0.3f, body.Lighter(0.04f));
            Prim.Box(m, Xf.Move(0f, h + 0.01f, -d * 0.5f + 0.05f), w * 0.5f, 0.03f, 0.03f, accent);
            // The bellows pump on the top's right corner and the handle on the tank.
            Prim.Cylinder(m, Xf.Move(w * 0.38f, h - 0.01f, -d * 0.3f), 0.03f, 0.05f, 12, accent);
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.2f, h * 0.4f, d * 0.5f + 0.005f), new P3(w * 0.2f, h * 0.4f, d * 0.5f + 0.005f), 0.01f, 8, accent.Darker(0.2f));
        }

        /// <summary>A urinal hung on the wall: a deep white bowl, its hollow front darker, a chrome flush pipe and valve above it.</summary>
        private static void Urinal(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.36f), d = a.P("d", 0.25f), h = a.P("h", 0.6f);
            Rgba china = a.C(0, "#F2F2EE"), metal = a.C(1, "#C8CCD0");
            float bowl = h * 0.72f, back = -d * 0.5f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, bowl * 0.5f, 0f), w, bowl, d, 0.05f, china);
            Prim.Box(m, Xf.Move(0f, bowl * 0.5f + 0.02f, d * 0.5f + 0.001f), w * 0.7f, bowl * 0.72f, 0.004f, china.Darker(0.1f));
            m.Surface = ItemSurface.Metal;
            Prim.Rod(m, Xf.Identity, new P3(0f, bowl - 0.02f, back + 0.06f), new P3(0f, h - 0.04f, back + 0.06f), 0.012f, 10, metal);
            Prim.Cylinder(m, Xf.Move(0f, h - 0.06f, back + 0.02f) * Xf.RotX(90f), 0.03f, 0.07f, 12, metal);
            Prim.Rod(m, Xf.Identity, new P3(0.02f, h - 0.03f, back + 0.08f), new P3(0.07f, h - 0.0f, back + 0.1f), 0.006f, 8, metal.Lighter(0.2f));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A shower set screwed to the wall: a mixer valve at the foot, a chrome riser rail with brackets, a hand shower
        /// clipped high on the rail and its hose looping down to the valve.
        /// </summary>
        private static void ShowerSet(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.3f), d = a.P("d", 0.2f), h = a.P("h", 1.2f);
            Rgba chrome = a.C(0, "#C8CCD0"), white = a.C(1, "#E8E8E4");
            float back = -d * 0.5f, z = back + 0.05f;
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, 0.06f, back + 0.03f), w * 0.8f, 0.1f, 0.06f, chrome);
            foreach (float s in Sides)
                Prim.Cylinder(m, Xf.Move(s * w * 0.28f, 0.06f, back + 0.06f) * Xf.RotX(90f), 0.022f, 0.03f, 12, white);
            Prim.Rod(m, Xf.Identity, new P3(0f, 0.25f, z), new P3(0f, h - 0.05f, z), 0.012f, 10, chrome);
            foreach (float y in new[] { 0.25f, h - 0.05f })
                Prim.Rod(m, Xf.Identity, new P3(0f, y, back), new P3(0f, y, z), 0.014f, 8, chrome.Darker(0.1f));
            // The hand shower in its clip: a handle and a round head tipped forward.
            Prim.Box(m, Xf.Move(0f, h - 0.2f, z + 0.025f), 0.04f, 0.04f, 0.03f, chrome.Darker(0.1f));
            Prim.Rod(m, Xf.Identity, new P3(0f, h - 0.3f, z + 0.05f), new P3(0f, h - 0.12f, z + 0.07f), 0.014f, 10, white);
            Prim.Cylinder(m, Xf.Move(0f, h - 0.11f, z + 0.07f) * Xf.RotX(60f), 0.05f, 0.025f, 18, chrome);
            m.Surface = ItemSurface.Rubber;
            var hose = new[] { new P3(0f, 0.06f, back + 0.06f), new P3(w * 0.3f, 0.12f, z + 0.08f), new P3(w * 0.4f, 0.5f, z + 0.1f), new P3(w * 0.1f, h - 0.45f, z + 0.07f), new P3(0f, h - 0.3f, z + 0.05f) };
            Prim.Tube(m, Xf.Identity, hose, new[] { 0.008f, 0.008f, 0.008f, 0.008f, 0.008f }, 8, chrome.Darker(0.2f));
            m.Surface = ItemSurface.Plain;
        }

        /// <summary>
        /// A dishwasher. P kind: 0 a kitchen one: a box on a plinth, a drop-down door with a recessed handle and a control
        /// strip along its top; 1 a catering pass-through: a tub on four legs under a tall hood that lifts on a front bar, a
        /// motor box on top.
        /// </summary>
        private static void Dishwasher(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.6f), h = a.P("h", 0.85f);
            int kind = (int)a.P("kind", 0f);
            Rgba body = a.C(0, "#E8E6E0"), dark = a.C(1, "#2A2A2C");
            float face = d * 0.5f;
            m.Surface = ItemSurface.Metal;
            if (kind == 0)
            {
                Prim.Box(m, Xf.Move(0f, 0.05f, -0.04f), w - 0.04f, 0.1f, d - 0.08f, dark.Lighter(0.1f));
                Prim.Box(m, Xf.Move(0f, 0.1f + (h - 0.1f) * 0.5f, 0f), w, h - 0.1f, d, body.Darker(0.05f));
                Prim.Box(m, Xf.Move(0f, 0.1f + (h - 0.2f) * 0.5f, face + 0.01f), w - 0.01f, h - 0.2f, 0.02f, body);
                m.Surface = ItemSurface.Plain;
                Prim.Box(m, Xf.Move(0f, h - 0.05f, face + 0.005f), w - 0.01f, 0.09f, 0.012f, dark);
                Prim.Box(m, Xf.Move(0f, h - 0.13f, face + 0.021f), w * 0.4f, 0.025f, 0.008f, body.Darker(0.25f));
                for (int i = 0; i < 4; i++) Prim.Box(m, Xf.Move(-w * 0.3f + i * 0.04f, h - 0.05f, face + 0.012f), 0.025f, 0.015f, 0.004f, Hx("#8A8E92"));
                Prim.Box(m, Xf.Move(w * 0.3f, h - 0.05f, face + 0.012f), 0.06f, 0.02f, 0.003f, Hx("#3A8A4A"));
                return;
            }
            float tub = h * 0.6f;
            foreach (float sx in Sides)
                foreach (float sz in Sides)
                    Prim.Cylinder(m, Xf.Move(sx * (w * 0.5f - 0.04f), 0f, sz * (face - 0.04f)), 0.02f, tub - 0.15f, 10, body.Darker(0.15f));
            Prim.Box(m, Xf.Move(0f, tub - 0.075f, 0f), w, 0.15f, d, body.Darker(0.05f));
            Prim.Box(m, Xf.Move(0f, 0.15f, 0f), w - 0.06f, 0.02f, d - 0.06f, body);
            // The hood, lowered, with its lifting bar and the motor and controls on top.
            Prim.Box(m, Xf.Move(0f, tub + (h - 0.1f - tub) * 0.5f, 0f), w - 0.02f, h - 0.1f - tub, d - 0.02f, body);
            Prim.Rod(m, Xf.Identity, new P3(-w * 0.4f, tub + 0.12f, face + 0.03f), new P3(w * 0.4f, tub + 0.12f, face + 0.03f), 0.012f, 10, body.Lighter(0.2f));
            foreach (float s in Sides) Prim.Rod(m, Xf.Identity, new P3(s * w * 0.4f, tub + 0.12f, face - 0.01f), new P3(s * w * 0.4f, tub + 0.12f, face + 0.03f), 0.008f, 8, body);
            Prim.Box(m, Xf.Move(0f, h - 0.05f, -face * 0.2f), w * 0.6f, 0.1f, d * 0.6f, body.Darker(0.1f));
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(w * 0.25f, h - 0.05f, face * 0.1f + 0.001f), 0.12f, 0.06f, 0.004f, dark);
        }

        /// <summary>A front-loading washer-dryer: a white box with a soap drawer, a dial and buttons across its top, and a round glass door.</summary>
        private static void WashingMachine(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.6f), d = a.P("d", 0.6f), h = a.P("h", 0.85f);
            Rgba body = a.C(0, "#E8E8E4"), glass = a.C(1, "#3A6A9A");
            float face = d * 0.5f, door = h * 0.42f;
            m.Surface = ItemSurface.Painted;
            Prim.Box(m, Xf.Move(0f, h * 0.5f, 0f), w, h, d, body);
            Prim.Box(m, Xf.Move(0f, 0.03f, face + 0.002f), w - 0.02f, 0.06f, 0.006f, body.Darker(0.08f));
            // The panel: soap drawer, dial and buttons.
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(0f, h - 0.06f, face + 0.002f), w - 0.02f, 0.1f, 0.006f, body.Darker(0.04f));
            Prim.Box(m, Xf.Move(-w * 0.32f, h - 0.06f, face + 0.008f), w * 0.26f, 0.07f, 0.012f, body.Lighter(0.05f));
            Prim.Cylinder(m, Xf.Move(w * 0.05f, h - 0.06f, face + 0.002f) * Xf.RotX(90f), 0.035f, 0.025f, 18, Hx("#C8CCD0"));
            for (int i = 0; i < 3; i++) Prim.Box(m, Xf.Move(w * 0.24f + i * 0.04f, h - 0.06f, face + 0.007f), 0.025f, 0.015f, 0.008f, Hx("#8A8E92"));
            // The door: a chrome ring round smoked glass, its hinge on the left.
            m.Surface = ItemSurface.Metal;
            Prim.Torus(m, Xf.Move(0f, door, face + 0.02f) * Xf.RotX(90f), w * 0.3f, 0.025f, 32, 8, Hx("#C8CCD0"));
            m.Surface = ItemSurface.Glass;
            Prim.Cylinder(m, Xf.Move(0f, door, face) * Xf.RotX(90f), w * 0.28f, 0.03f, 28, glass.Darker(0.3f));
            m.Surface = ItemSurface.Plain;
            Prim.Box(m, Xf.Move(-w * 0.33f, door, face + 0.015f), 0.04f, 0.1f, 0.02f, body.Darker(0.15f));
        }

        /// <summary>A water cooler: a cabinet with a hot and a cold tap over a drip tray, a blue bottle standing upside down on it.</summary>
        private static void WaterCooler(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.32f), d = a.P("d", 0.32f), h = a.P("h", 1.1f);
            Rgba body = a.C(0, "#E8E8E4"), water = a.C(1, "#7AB8E0");
            float cab = h * 0.66f, face = d * 0.5f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, cab * 0.5f, 0f), w, cab, d, 0.02f, body);
            Prim.Box(m, Xf.Move(0f, cab * 0.62f, face + 0.002f), w * 0.7f, cab * 0.2f, 0.01f, body.Darker(0.12f));
            Prim.Box(m, Xf.Move(0f, cab * 0.5f, face + 0.03f), w * 0.6f, 0.012f, 0.06f, Hx("#5A5E62"));
            Prim.Box(m, Xf.Move(-w * 0.18f, cab * 0.68f, face + 0.012f), 0.03f, 0.04f, 0.02f, Hx("#C83A2A"));
            Prim.Box(m, Xf.Move(w * 0.18f, cab * 0.68f, face + 0.012f), 0.03f, 0.04f, 0.02f, Hx("#3A6AC8"));
            // The bottle upside down in its collar.
            Prim.Cylinder(m, Xf.Move(0f, cab, 0f), 0.06f, 0.03f, 16, body.Darker(0.05f));
            m.Surface = ItemSurface.Glass;
            float b = h - cab - 0.02f;
            Prim.Lathe(m, Xf.Move(0f, cab + 0.02f, 0f), new[] { 0.025f, 0.03f, 0.13f, 0.135f, 0.13f, 0.12f }, new[] { 0f, b * 0.12f, b * 0.3f, b * 0.6f, b * 0.95f, b }, 22, water);
        }

        /// <summary>A paper towel dispenser hung on the wall: a white box with a lock and a sight window, a towel hanging from its slot.</summary>
        private static void TowelDispenser(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.3f), d = a.P("d", 0.12f), h = a.P("h", 0.35f);
            Rgba body = a.C(0, "#E8E8E4"), grey = a.C(1, "#8A9098");
            float face = d * 0.5f;
            m.Surface = ItemSurface.Plain;
            Prim.RoundBox(m, Xf.Move(0f, h * 0.55f, 0f), w, h * 0.9f, d, 0.02f, body);
            Prim.Box(m, Xf.Move(0f, h * 0.6f, face + 0.001f), w * 0.5f, 0.05f, 0.004f, Hx("#A8B8C0"));
            Prim.Cylinder(m, Xf.Move(0f, h * 0.88f, face) * Xf.RotX(90f), 0.012f, 0.006f, 10, grey);
            Prim.Box(m, Xf.Move(0f, h * 0.12f, face - 0.02f), w * 0.8f, 0.012f, 0.03f, grey);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(0f, h * 0.06f, face - 0.025f) * Xf.RotX(8f), w * 0.6f, h * 0.12f, 0.004f, Hx("#F4F2EC"));
        }

        /// <summary>A diner's napkin dispenser: a chrome cradle with end plates and a stack of white napkins showing at both faces.</summary>
        private static void NapkinDispenser(ItemMesh m, ShapeArgs a)
        {
            float w = a.P("w", 0.15f), d = a.P("d", 0.12f), h = a.P("h", 0.16f);
            Rgba chrome = a.C(0, "#C8CCD0"), napkin = a.C(1, "#F4F2EC");
            m.Surface = ItemSurface.Metal;
            Prim.Box(m, Xf.Move(0f, 0.006f, 0f), w, 0.012f, d, chrome);
            foreach (float s in Sides) Prim.Box(m, Xf.Move(s * (w * 0.5f - 0.004f), h * 0.5f, 0f), 0.008f, h, d * 0.9f, chrome.Lighter(0.1f));
            Prim.Box(m, Xf.Move(0f, h - 0.005f, 0f), w, 0.01f, 0.02f, chrome);
            m.Surface = ItemSurface.Matte;
            Prim.Box(m, Xf.Move(0f, 0.012f + (h - 0.03f) * 0.5f, 0f), w - 0.02f, h - 0.03f, d * 0.7f, napkin);
        }
    }
}
