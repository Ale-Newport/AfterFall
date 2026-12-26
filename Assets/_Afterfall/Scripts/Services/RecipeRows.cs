using System;
using System.Collections.Generic;

namespace Afterfall.Services
{
    /// <summary>What has to be drawn again in a list of recipes.</summary>
    public enum RowChange
    {
        None,

        /// <summary>The marks of the rows; every row is where it was.</summary>
        Marks,

        /// <summary>The rows are in another order, or others are listed.</summary>
        Order
    }

    /// <summary>
    /// The rows of a recipe list that is kept in order of what can be made. While the player goes through them they keep their
    /// places and only their marks change; they are put in order again when the player is done. The place the player stands on
    /// belongs to a recipe, not to a number, so it goes where the recipe goes.
    /// </summary>
    public sealed class RecipeRows
    {
        private readonly Action<List<RecipeEntry>> _select;
        private int _revision = -1;
        private bool _stale = true, _asked, _follow;

        /// <param name="select">Fills in the recipes to list, in their order.</param>
        public RecipeRows(Action<List<RecipeEntry>> select) => _select = select;

        /// <summary>The recipes as they are listed.</summary>
        public List<RecipeEntry> Shown { get; } = new List<RecipeEntry>();

        /// <summary>The recipe the player stands on; null until one was gone to.</summary>
        public string Standing { get; set; }

        /// <summary>The next update lists the recipes anew, whoever is going through them: another search or heading.</summary>
        /// <param name="follow">When the listing leaves out the recipe the player stands on, the player stands on its first one.</param>
        public void Ask(bool follow = false)
        {
            _asked = true;
            _follow |= follow;
        }

        /// <summary>
        /// Takes in that the recipes were checked again. <paramref name="held"/>: the player is going through the rows. Every
        /// revision is told once.
        /// </summary>
        public RowChange Update(int revision, bool held)
        {
            bool news = revision != _revision;
            _revision = revision;
            _stale |= news;
            if (_asked || (_stale && !held))
            {
                _asked = _stale = false;
                _select(Shown);
                if (_follow && Shown.Count > 0 && At(null) < 0) Standing = Shown[0].Recipe.Id;
                _follow = false;
                return RowChange.Order;
            }
            return news ? RowChange.Marks : RowChange.None;
        }

        /// <summary>The row of the recipe the player stands on, or of <paramref name="otherwise"/> when none was gone to; -1 when it is not listed.</summary>
        public int At(string otherwise)
        {
            string id = Standing ?? otherwise;
            for (int i = 0; i < Shown.Count; i++)
                if (Shown[i].Recipe.Id == id) return i;
            return -1;
        }
    }
}
