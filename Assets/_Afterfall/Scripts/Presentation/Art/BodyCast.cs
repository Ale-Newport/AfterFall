namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Which of the character models (Resources/Characters) a person gets. The survivor's body is the player's alone: whoever
    /// else has their face and their overalls would be their double.
    /// </summary>
    public static class BodyCast
    {
        /// <summary>The player's own body.</summary>
        public const string Player = "survivor_m";

        public static readonly string[] Men = { "colonist_m", "colonist_m2", "colonist_m3" };
        public static readonly string[] Women = { "survivor_f", "colonist_f", "colonist_f2", "colonist_f3" };
        public static readonly string[] InfectedMen = { "infected_m1", "infected_m2", "infected_m3", "infected_m4" };
        public static readonly string[] InfectedWomen = { "infected_f1", "infected_f2" };

        /// <summary>The bodies of <see cref="Afterfall.Domain.AI.PersonLook"/>, women and men by turns.</summary>
        public static readonly string[] Looks = { "survivor_f", "colonist_m", "colonist_f2", "colonist_m2", "colonist_f", "colonist_m3", "colonist_f3" };

        /// <summary>The soldier at an evacuation post: overalls make the best uniform. And the volunteer beside them, in clothes of her own.</summary>
        public const string Soldier = "infected_m3", Volunteer = "colonist_f2";

        /// <summary>The body of one of the living, by their number.</summary>
        public static string Living(bool female, int variant)
        {
            if (female) return Women[Turn(variant, Women.Length)];
            // One in four was the player's once: those are shared out among the others, whose numbers keep their bodies.
            int four = Turn(variant, Men.Length + 1);
            return Men[four > 0 ? four - 1 : Turn(variant / (Men.Length + 1), Men.Length)];
        }

        /// <summary>The body of an infected who has none of their own, by their number.</summary>
        public static string Infected(bool female, int variant)
        {
            string[] set = female ? InfectedWomen : InfectedMen;
            return set[Turn(variant, set.Length)];
        }

        private static int Turn(int number, int count) => ((number % count) + count) % count;
    }
}
