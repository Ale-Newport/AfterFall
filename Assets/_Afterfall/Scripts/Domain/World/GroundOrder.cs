namespace Afterfall.Domain.World
{
    /// <summary>What a tile of the ground is wanted for, from the least to the most pressing.</summary>
    public enum GroundNeed
    {
        /// <summary>It will come into sight.</summary>
        Ahead,

        /// <summary>A vehicle is on its way there.</summary>
        OnTheWay,

        /// <summary>A loading page or a black picture waits for it: the start of a game, a journey, waking up somewhere else.</summary>
        Arrival,

        /// <summary>The survivor stands on it, or right before it.</summary>
        Underfoot
    }

    /// <summary>What to do with a tile now.</summary>
    public enum GroundTurn
    {
        /// <summary>Not yet: ask for the chunks around it, and again a little later.</summary>
        Wait,

        /// <summary>Everything that reaches it is known.</summary>
        Paint,

        /// <summary>Its own chunk is known, but not all around it: what a neighbour sends into it will be missing until it is painted again.</summary>
        Early
    }

    /// <summary>
    /// When a tile of the ground is painted. A tile is as large as a chunk, and the streets, houses and trees of its neighbours reach
    /// into it: a street on the border often belongs to the chunk beyond. So a tile waits until all its neighbours are generated, but
    /// never so long that somebody stands before a hole. Whatever is painted early is painted again when the rest is known.
    /// </summary>
    public static class GroundOrder
    {
        /// <summary>From here on a tile counts as underfoot (m to its edge).</summary>
        public const float Close = 40f;

        /// <summary>How long a tile with its own chunk waits for the ones around it (s).</summary>
        public static float Patience(GroundNeed need)
        {
            switch (need)
            {
                case GroundNeed.Underfoot: return 0f;
                case GroundNeed.OnTheWay: return 3f;
                case GroundNeed.Arrival: return 8f;
                default: return 20f;
            }
        }

        /// <param name="waited">For how long the tile has been asked for (s).</param>
        public static GroundTurn For(WorldLayout layout, int x, int z, GroundNeed need, float waited)
        {
            if (!layout.IsChunked || layout.IsSurrounded(x, z)) return GroundTurn.Paint;
            return layout.HasChunk(x, z) && waited >= Patience(need) ? GroundTurn.Early : GroundTurn.Wait;
        }

        /// <summary>Whether a tile that was painted early can be painted again, now that nothing is missing any more.</summary>
        public static bool Again(WorldLayout layout, int x, int z) => layout.IsSurrounded(x, z);
    }
}
