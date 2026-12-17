namespace Afterfall.Presentation.Art
{
    /// <summary>Surfaces of the city's buildings: facades whose window grid matches the real buildings (see TextureSynth.Facade), and interior floors.</summary>
    public static class CitySurfaces
    {
        public static readonly Surface ArcadeCeramic = new Surface("ArcadeCeramic", 3.2f, TextureSynth.FloorTiles, 0.36f, 0, 0.65f, 0);
        public static readonly Surface QuayBrick = new Surface("QuayBrick", 1.8f, TextureSynth.FloorTiles, 0.15f, 0, 0.8f, 0);

        public const float BayMeters = 3.6f;
        public static readonly Surface FacadeBrick = new Surface("city_facade_brick", BayMeters, TextureSynth.FacadeBrick, 0.2f, 0f, 0.8f, 0.6f, 512);
        public static readonly Surface FacadeRender = new Surface("city_facade_render", BayMeters, TextureSynth.FacadeRender, 0.2f, 0f, 0.6f, 0.5f, 512);
        public static readonly Surface FacadeConcrete = new Surface("city_facade_concrete", BayMeters, TextureSynth.FacadeConcrete, 0.25f, 0f, 0.6f, 0.6f, 512);
        public static readonly Surface FacadeStone = new Surface("city_facade_stone", BayMeters, TextureSynth.FacadeStone, 0.2f, 0f, 0.8f, 0.6f, 512);
        // Once the floor is built, only actual openings should show glass. A door or a
        // partition can suppress a window that the repeating facade grid would have painted.
        private static readonly Surface WallBrick = new Surface("city_wall_brick", BayMeters, n => TextureSynth.Facade(n, 0, false), 0.2f, 0f, 0.8f, 0.6f, 256);
        private static readonly Surface WallRender = new Surface("city_wall_render", BayMeters, n => TextureSynth.Facade(n, 1, false), 0.2f, 0f, 0.6f, 0.5f, 256);
        private static readonly Surface WallConcrete = new Surface("city_wall_concrete", BayMeters, n => TextureSynth.Facade(n, 2, false), 0.25f, 0f, 0.6f, 0.6f, 256);
        private static readonly Surface WallStone = new Surface("city_wall_stone", BayMeters, n => TextureSynth.Facade(n, 3, false), 0.2f, 0f, 0.8f, 0.6f, 256);
        public static readonly Surface Carpet = new Surface("city_carpet", 1.5f, TextureSynth.Carpet, 0.05f, 0f, 0.3f, 0.4f);
        public static readonly Surface Lino = new Surface("city_lino", 2f, TextureSynth.Lino, 0.5f, 0f, 0.2f, 0.3f);

        /// <summary>The facade surface of a building's finish ("brick", "render", "concrete", "stone"); null for corrugated sheds.</summary>
        public static Surface FacadeOf(string facade, bool openings = false)
        {
            switch (facade)
            {
                case "brick": return openings ? WallBrick : FacadeBrick;
                case "render": return openings ? WallRender : FacadeRender;
                case "concrete": return openings ? WallConcrete : FacadeConcrete;
                case "stone": return openings ? WallStone : FacadeStone;
                default: return null;
            }
        }
    }
}
