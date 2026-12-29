namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// How far over the ground a stain still colors what is drawn there, in metres. A street lies a little above the ground that
    /// rays meet, with its paint and its litter on top, and earth is uneven. Whatever stands higher lies in the blood: it is not
    /// painted over (AfterfallBlood.shader).
    /// </summary>
    public static class StainReach
    {
        public const float Least = 0.035f;

        /// <summary>Ground that rises by more than this within a pool is a step, a curb or a doorsill, and the pool ends at it.</summary>
        public const float Step = 0.06f;

        /// <summary>The stones along a street, which rays do not meet: how high they stand and how far behind the edge of the road they are down at the paving (StreetMesher).</summary>
        public const float Kerb = 0.098f, KerbBack = 0.62f;

        /// <summary>
        /// The reach of a stain of this radius whose middle lies <paramref name="edge"/> metres behind the edge of a road. The stone
        /// rises from the paving without a step, so what is spilt there lies on it too; from the road its face is one.
        /// </summary>
        public static float Beside(float edge, float radius) => edge > 0f && edge < KerbBack + radius ? Kerb + Least : Least;

        /// <summary>The reach <paramref name="over"/> with a place of the pool that lies <paramref name="rise"/> higher than its middle.</summary>
        public static float With(float over, float rise) => rise > Step || rise + Least < over ? over : rise + Least;
    }
}
