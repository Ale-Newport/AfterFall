using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    /// <summary>
    /// The recipes of one machine and how each stands: with what is in the machine and in the backpack beside it, could it start?
    /// Checked again only when one of the two, or what is known, has changed.
    /// </summary>
    public sealed class MachineRecipes
    {
        private readonly GameSession _s;
        private readonly EntityId _machine;
        private readonly List<RecipeEntry> _all = new List<RecipeEntry>();
        private int _bag = -1, _input = -1, _techs = -1;

        public MachineRecipes(GameSession session, EntityId machine)
        {
            _s = session;
            _machine = machine;
            if (!session.World.Structures.TryGetValue(machine, out Structure s)) return;
            BuildingDefinition def = session.Content.Building(s.DefId);
            if (def?.Machine == null) return;
            foreach (RecipeDefinition r in session.Content.RecipesForStation(def.Machine.Station))
                _all.Add(new RecipeEntry { Recipe = r, Group = r.Category, Order = _all.Count, Words = RecipeBook.WordsOf(r, session.Content.Items) });
        }

        public IReadOnlyList<RecipeEntry> All => _all;

        /// <summary>Goes up every time the recipes were checked again.</summary>
        public int Revision { get; private set; }

        /// <summary>Brings the list up to date; true when anything was checked again.</summary>
        public bool Refresh()
        {
            Inventory bag = _s.Player.Inventory;
            if (!_s.World.Structures.TryGetValue(_machine, out Structure s) || s.Machine == null) return false;
            Inventory input = s.Machine.Input;
            int techs = _s.World.Tech.Unlocked.Count;
            if (bag.Version == _bag && input.Version == _input && techs == _techs) return false;
            _bag = bag.Version;
            _input = input.Version;
            _techs = techs;
            foreach (RecipeEntry e in _all) Judge(e, bag, input);
            Revision++;
            return true;
        }

        private void Judge(RecipeEntry e, Inventory bag, Inventory input)
        {
            e.Lacks = "";
            if (!_s.World.Tech.IsUnlocked(e.Recipe.RequiredTech))
            {
                e.Standing = RecipeStanding.Locked;
                return;
            }
            int missing = 0;
            foreach (ItemAmount a in e.Recipe.Inputs)
            {
                int lack = a.Quantity - bag.Available(a.ItemId) - input.Available(a.ItemId);
                if (lack <= 0) continue;
                missing++;
                e.Lacks = lack + " " + _s.Content.Items.NameOf(a.ItemId);
            }
            e.Standing = missing == 0 ? RecipeStanding.Ready : missing == 1 ? RecipeStanding.OneShort : RecipeStanding.Short;
            if (missing != 1) e.Lacks = "";
        }

        /// <summary>The recipes that have all of <paramref name="words"/> (lower case, or null): what can start now first, what is not known yet last.</summary>
        public void Select(string[] words, List<RecipeEntry> into)
        {
            into.Clear();
            foreach (RecipeEntry e in _all)
            {
                if (words != null && !RecipeBook.Matches(e, words)) continue;
                e.Rank = (int)e.Standing;
                into.Add(e);
            }
            into.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Order.CompareTo(b.Order));
        }
    }
}
