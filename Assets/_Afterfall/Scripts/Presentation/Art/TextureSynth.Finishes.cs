using System;

namespace Afterfall.Presentation.Art
{
    // Wall finishes: wallpaper patterns and painted plaster (see FinishSurfaces).
    public static partial class TextureSynth
    {
        /// <summary>Wallpaper with small flowers in a half-drop repeat.</summary>
        public static SurfaceMaps WallpaperFloral(int n) => Wallpaper(n, 0);

        /// <summary>Wallpaper in broad stripes with pinstripes between them.</summary>
        public static SurfaceMaps WallpaperStripe(int n) => Wallpaper(n, 1);

        /// <summary>Wallpaper in horizontal zigzag bands.</summary>
        public static SurfaceMaps WallpaperChevron(int n) => Wallpaper(n, 2);

        /// <summary>Wallpaper with a lattice of diamonds and a dot at each crossing.</summary>
        public static SurfaceMaps WallpaperDiamond(int n) => Wallpaper(n, 3);

        /// <summary>
        /// A paper ground with an ink pattern (darker and a little cooler than the ground, so a tint colours both), the
        /// seam where two drops meet at the tile's edge, and faint fibres and foxing.
        /// </summary>
        private static SurfaceMaps Wallpaper(int n, int pattern)
        {
            var c = new Canvas(n);
            c.Each((i, u, v) =>
            {
                float ink = 0f, accent = 0f;
                switch (pattern)
                {
                    case 0:
                    {
                        // Four rows of four flowers, every other row dropped half a step.
                        const int cells = 4;
                        float fu = u * cells, fv = v * cells;
                        int row = (int)MathF.Floor(fv);
                        if ((row & 1) == 1) fu += 0.5f;
                        float lx = fu - MathF.Floor(fu) - 0.5f, ly = fv - row - 0.5f;
                        float r = MathF.Sqrt(lx * lx + ly * ly), a = MathF.Atan2(ly, lx);
                        float petal = 0.15f * (0.74f + 0.26f * MathF.Cos(a * 5f));
                        ink = 1f - SmoothStep(petal - 0.02f, petal + 0.01f, r);
                        accent = 1f - SmoothStep(0.035f, 0.05f, r);
                        // A leaf on a short stalk below each flower.
                        float leaf = MathF.Abs(lx - 0.12f) / 0.09f + MathF.Abs(ly + 0.26f) / 0.04f;
                        ink = MathF.Max(ink, 1f - SmoothStep(0.9f, 1.05f, leaf));
                        break;
                    }
                    case 1:
                    {
                        float fu = u * 4f, lx = fu - MathF.Floor(fu);
                        float band = SmoothStep(0.06f, 0.08f, lx) * (1f - SmoothStep(0.42f, 0.44f, lx));
                        float pin = 1f - SmoothStep(0.008f, 0.016f, MathF.Abs(lx - 0.72f));
                        ink = band * 0.75f;
                        accent = pin;
                        break;
                    }
                    case 2:
                    {
                        float fu = u * 5f, lx = fu - MathF.Floor(fu);
                        float zig = MathF.Abs(lx - 0.5f) * 0.5f;
                        float fv = v * 6f + zig * 2f, ly = fv - MathF.Floor(fv);
                        ink = SmoothStep(0.02f, 0.05f, ly) * (1f - SmoothStep(0.36f, 0.39f, ly)) * 0.8f;
                        accent = 1f - SmoothStep(0.01f, 0.03f, MathF.Abs(ly - 0.68f));
                        break;
                    }
                    default:
                    {
                        const int cells = 4;
                        float fu = u * cells, fv = v * cells * 1.5f;
                        float lx = fu - MathF.Floor(fu) - 0.5f, ly = fv - MathF.Floor(fv) - 0.5f;
                        float d = MathF.Abs(lx) + MathF.Abs(ly);
                        ink = (1f - SmoothStep(0.36f, 0.38f, d)) * 0.55f;
                        float line = 1f - SmoothStep(0.012f, 0.024f, MathF.Abs(d - 0.47f));
                        float dot = 1f - SmoothStep(0.035f, 0.05f, MathF.Sqrt(lx * lx + ly * ly));
                        accent = MathF.Max(line, dot);
                        break;
                    }
                }
                float fibre = Fbm(u, v, 40, 2, 611) * 0.5f + 0.5f;
                float fox = MathF.Max(0f, Fbm(u, v, 3, 3, 612)) * SmoothStep(0.1f, 0.5f, Fbm(u, v, 7, 2, 613));
                float seam = 1f - SmoothStep(0.002f, 0.006f, MathF.Min(u, 1f - u));
                float lum = 1f - ink * 0.38f - accent * 0.55f + fibre * 0.03f - fox * 0.1f - seam * 0.12f;
                c.Tint(i, lum * (1f + ink * 0.05f), lum, lum * (1f - fox * 0.06f + ink * 0.08f));
                c.H[i] = 0.5f + ink * 0.02f + accent * 0.01f + fibre * 0.03f - seam * 0.2f;
                c.Crevice[i] = 1f - seam * 0.25f;
                c.Smooth[i] = 0.55f + ink * 0.15f - fox * 0.2f;
            });
            return c.Finish(0.35f, 1.2f, 1);
        }

        /// <summary>Paint over plaster: the plaster's soft bumps under a satin coat, with roller stipple and a few drips.</summary>
        public static SurfaceMaps PaintedPlaster(int n)
        {
            var c = new Canvas(n);
            c.Each((i, u, v) =>
            {
                float bump = Fbm(u, v, 14, 3, 621);
                float stipple = Fbm(u, v, 48, 2, 622);
                float lap = Fbm(u, v, 6, 1, 3, 623);
                float drip = MathF.Max(0f, Fbm(u, v, 20, 1, 2, 624) - 0.35f) * SmoothStep(0.3f, 0.6f, Fbm(u, v, 2, 2, 625));
                float lum = 0.97f + bump * 0.02f + stipple * 0.02f + lap * 0.025f - drip * 0.08f;
                c.Shade(i, lum);
                c.H[i] = 0.55f + bump * 0.15f + stipple * 0.05f + drip * 0.2f;
                c.Smooth[i] = 0.9f + stipple * 0.1f;
            });
            return c.Finish(0.6f, 1.2f, 2);
        }
    }
}
