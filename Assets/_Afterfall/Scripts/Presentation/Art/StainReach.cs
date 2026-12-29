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

        /// <summary>The reach <paramref name="over"/> with a place of the pool that lies <paramref name="rise"/> higher than its middle.</summary>
        public static float With(float over, float rise) => rise > Step || rise + Least < over ? over : rise + Least;
    }
}
