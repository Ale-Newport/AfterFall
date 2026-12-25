using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// City facades: one tile is one bay of a city building, 3.6 m wide and one 3.6 m floor high, its
    /// joints and floor band on the real building's lines. The windows are not in the texture: the shader
    /// draws them (AfterfallFacade.hlsl), so they weigh nothing in the wall's average value and no two need
    /// be alike. The wall is pale and neutral: the building's colour comes from its tint.
    /// </summary>
    public static partial class TextureSynth
    {
        private const float Slab = 0.15f / 3.6f;

        public static SurfaceMaps FacadeBrick(int n) => Facade(n, 0);
        public static SurfaceMaps FacadeRender(int n) => Facade(n, 1);
        public static SurfaceMaps FacadeConcrete(int n) => Facade(n, 2);
        public static SurfaceMaps FacadeStone(int n) => Facade(n, 3);

        private static SurfaceMaps Facade(int n, int style)
        {
            var c = new Canvas(n);
            c.Each((i, u, v) =>
            {
                // The wall.
                float wall, h = 0.6f, crev = 1f, warm = 1f;
                float grime = Fbm(u, v, 4, 3, 300 + style) * 0.08f + (1f - v) * 0.03f;
                switch (style)
                {
                    case 0: // brick: 48 courses and 16 bricks a course per bay
                    {
                        float fv = v * 48f;
                        int row = (int)MathF.Floor(fv);
                        float ly = fv - row;
                        float fu = u * 16f + (row % 2 == 0 ? 0f : 0.5f);
                        int col = (int)MathF.Floor(fu);
                        float lx = fu - col;
                        float edge = MathF.Min(MathF.Min(ly, 1f - ly), MathF.Min(lx, 1f - lx) * 0.33f);
                        // Pale flush joints a centimetre wide. The bricks differ in how hard they were burnt,
                        // which the eye reads as brickwork long after the joints have blurred together.
                        float brick = SmoothStep(0.05f, 0.1f, edge);
                        float burnt = Hash01(row * 31 + Wrap(col, 16), 301), tone = 0.8f + 0.3f * burnt;
                        if (burnt < 0.12f) tone = 0.62f;
                        wall = Lerp(0.9f, 0.76f * tone + Fbm(u, v, 48, 2, 308) * 0.05f, brick);
                        warm = Lerp(1.06f, 0.94f + 0.06f * Hash01(row * 13 + Wrap(col, 16), 309), brick);
                        h = 0.45f + brick * 0.16f;
                        crev = Lerp(0.82f, 1f, brick);
                        break;
                    }
                    case 1: // render
                        wall = 0.86f + Fbm(u, v, 8, 4, 302) * 0.06f;
                        h = 0.5f + Fbm(u, v, 16, 3, 303) * 0.1f;
                        break;
                    case 2: // concrete panels: joints at the bay's middle and at each floor
                    {
                        float joint = MathF.Min(MathF.Abs(u - 0.5f), MathF.Min(u, 1f - u));
                        float panel = SmoothStep(0.004f, 0.01f, joint) * SmoothStep(0.004f, 0.01f, MathF.Min(MathF.Abs(v - Slab), MathF.Abs(v - 0.88f)));
                        wall = (0.78f + Fbm(u, v, 6, 4, 304) * 0.07f) * Lerp(0.7f, 1f, panel);
                        h = 0.4f + panel * 0.2f;
                        crev = Lerp(0.6f, 1f, panel);
                        break;
                    }
                    default: // ashlar stone: blocks 0.6 × 0.4 m
                    {
                        float fv = v * 9f;
                        int row = (int)MathF.Floor(fv);
                        float ly = fv - row;
                        float fu = u * 6f + (row % 2 == 0 ? 0f : 0.5f);
                        int col = (int)MathF.Floor(fu);
                        float lx = fu - col;
                        float edge = MathF.Min(MathF.Min(ly, 1f - ly), MathF.Min(lx, 1f - lx) * 0.66f);
                        // Butted joints a few millimetres wide; the blocks differ more than the joints show.
                        float block = SmoothStep(0.006f, 0.018f, edge);
                        wall = Lerp(0.8f, 0.8f + Hash01(row * 17 + Wrap(col, 6), 305) * 0.14f, block);
                        wall *= 1f + Fbm(u, v, 3, 3, 307) * 0.06f;
                        h = block * 0.6f + 0.2f;
                        crev = Lerp(0.6f, 1f, block);
                        break;
                    }
                }
                wall -= grime;
                float r = wall, g = wall * 0.98f * warm, b = wall * 0.95f * warm;
                float smooth = 0.3f;

                // A floor band at the slab (not on brick, which runs on).
                if (style != 0 && MathF.Abs(v - Slab) < 0.012f)
                {
                    r = g = b = wall * 0.88f;
                    h = 0.75f;
                }

                c.R[i] = r;
                c.G[i] = g;
                c.B[i] = b;
                c.H[i] = h;
                c.Crevice[i] = crev;
                c.Smooth[i] = smooth;
            });
            return c.Finish(0.9f, 1.5f, 2);
        }

        /// <summary>Short-pile carpet: a soft weave with a faint pattern.</summary>
        public static SurfaceMaps Carpet(int n)
        {
            var c = new Canvas(n);
            c.Each((i, u, v) =>
            {
                float pile = Fbm(u, v, 64, 2, 310) * 0.12f + Fbm(u, v, 8, 3, 311) * 0.06f;
                float pattern = (MathF.Sin(u * MathF.PI * 16f) * MathF.Sin(v * MathF.PI * 16f)) * 0.03f;
                c.Shade(i, 0.82f + pile + pattern);
                c.H[i] = 0.5f + pile;
                c.Smooth[i] = 0.05f;
            });
            return c.Finish(0.3f, 1f, 1);
        }

        /// <summary>Sheet vinyl: smooth with faint speckles.</summary>
        public static SurfaceMaps Lino(int n)
        {
            var c = new Canvas(n);
            c.Each((i, u, v) =>
            {
                float speck = Hash01((int)(u * n), (int)(v * n), 312) < 0.04f ? -0.08f : 0f;
                c.Shade(i, 0.88f + Fbm(u, v, 4, 3, 313) * 0.04f + speck);
                c.H[i] = 0.5f;
                c.Smooth[i] = 0.6f;
            });
            return c.Finish(0.2f, 1f, 1);
        }
    }
}
