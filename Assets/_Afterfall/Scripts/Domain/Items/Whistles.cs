namespace Afterfall.Domain.Items
{
    /// <summary>A whistle (<see cref="ItemDefinition.Whistle"/>): how far away the infected hear a blast on it.</summary>
    public sealed class WhistleStats
    {
        /// <summary>Metres within which the infected hear a blast (less in rain and storms).</summary>
        public float Radius { get; set; } = 40f;
    }

    /// <summary>
    /// Whistles: a blast is a noise at the survivor that the infected within its radius come to look at, to draw them off a
    /// door, a colonist or a field, or onto a defended line, before getting away. A metal whistle carries further than one
    /// carved from bone.
    /// </summary>
    public static class WhistleRules
    {
        public const float MinRadius = 10f;
        public const float MaxRadius = 80f;
        public const double BlowSeconds = 1.5;
        public const float BlowStamina = 2f;
        public const string NoiseSource = "whistle";

        public static string Describe(WhistleStats w) =>
            $"a blast the infected hear from about {w.Radius:0} m away: blow it to draw them off, then get away";
    }
}
