namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// The surfaces of wall finishes (<c>WallFinishRules.Finishes</c>): plaster, paint over plaster and four wallpapers,
    /// with the colour each is tinted. A wallpaper repeat is one drop wide (53 cm), so its seams fall where real ones do.
    /// </summary>
    public static class FinishSurfaces
    {
        public static readonly Surface Painted = new Surface("finish_paint", 2f, TextureSynth.PaintedPlaster, 0.32f, 0f, 0.45f, 0.4f);
        public static readonly Surface WallpaperFloral = new Surface("finish_wallpaper_floral", 0.53f, TextureSynth.WallpaperFloral, 0.18f, 0f, 0.35f, 0.4f);
        public static readonly Surface WallpaperStripe = new Surface("finish_wallpaper_stripe", 0.53f, TextureSynth.WallpaperStripe, 0.18f, 0f, 0.35f, 0.4f);
        public static readonly Surface WallpaperChevron = new Surface("finish_wallpaper_chevron", 0.53f, TextureSynth.WallpaperChevron, 0.18f, 0f, 0.35f, 0.4f);
        public static readonly Surface WallpaperDiamond = new Surface("finish_wallpaper_diamond", 0.53f, TextureSynth.WallpaperDiamond, 0.18f, 0f, 0.35f, 0.4f);

        /// <summary>The surface a finish is drawn with (plain plaster for plaster and anything unknown).</summary>
        public static Surface For(string finish)
        {
            switch (finish)
            {
                case "paint":
                case "paint_light":
                case "spray_paint": return Painted;
                case "wallpaper": return WallpaperFloral;
                case "wallpaper_stripe": return WallpaperStripe;
                case "wallpaper_chevron": return WallpaperChevron;
                case "wallpaper_diamond": return WallpaperDiamond;
                default: return Surface.Plaster;
            }
        }

        /// <summary>The finish's colour, as an sRGB hex string (a material tint).</summary>
        public static string Colour(string finish)
        {
            switch (finish)
            {
                case "paint": return "#8FA287";
                case "paint_light": return "#E8DFC8";
                case "spray_paint": return "#6F7C88";
                case "wallpaper": return "#D9C7A8";
                case "wallpaper_stripe": return "#B9C9B0";
                case "wallpaper_chevron": return "#C9B39A";
                case "wallpaper_diamond": return "#A9B8C8";
                default: return "#E6E0D4";
            }
        }
    }
}
