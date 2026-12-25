using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    // What the survivor keeps at hand in the crafting window.
    public sealed partial class PlayerState
    {
        /// <summary>Recipes pinned to the top of the crafting window, by id.</summary>
        public HashSet<string> FavouriteRecipes { get; } = new HashSet<string>(StringComparer.Ordinal);
    }
}
