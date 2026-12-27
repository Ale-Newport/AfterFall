using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    /// <summary>How near a recipe is to being made, nearest first.</summary>
    public enum RecipeStanding
    {
        Ready,

        /// <summary>A machine only has to be loaded from the backpack.</summary>
        AtHand,

        /// <summary>All of it is there, but the machine cannot work: no fuel, no power, no room.</summary>
        Stopped,

        /// <summary>One ingredient or tool is missing.</summary>
        OneShort,
        Short,

        /// <summary>Its station is not here.</summary>
        NoStation,
        Locked
    }

    /// <summary>What crafting finds around the survivor: the stations and the places tools are looked for.</summary>
    public sealed class CraftContext
    {
        public readonly HashSet<string> Stations = new HashSet<string>(StringComparer.Ordinal);
        public readonly List<Inventory> Tools = new List<Inventory>();

        /// <summary>The names of the things that are those stations, each with the station it is: a "Gas Stove" cooks as a "campfire".</summary>
        public readonly Dictionary<string, string> Things = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>What would be a station but does not work now, and why: "Campfire: not burning", "Gas Stove: no power".</summary>
        public readonly SortedSet<string> Idle = new SortedSet<string>(StringComparer.Ordinal);
    }

    /// <summary>One recipe of the crafting list and how it stands.</summary>
    public sealed class RecipeEntry
    {
        public RecipeDefinition Recipe { get; internal set; }
        public string Group { get; internal set; }

        /// <summary>Its place in the list when nothing else decides.</summary>
        public int Order { get; internal set; }
        public RecipeStanding Standing { get; internal set; }

        /// <summary>
        /// What the only missing thing is called ("Rope ×2", "a saw"). For a machine also several of them, what stops it
        /// ("Needs fuel"), or "fuel" when only that has to be loaded. "" otherwise.
        /// </summary>
        public string Lacks { get; internal set; } = "";

        /// <summary>How many ingredients and tools are missing for a recipe made by the survivor.</summary>
        public int Short { get; internal set; }

        /// <summary>The ingredients a machine is still short of, and by how much.</summary>
        public List<ItemAmount> Missing { get; } = new List<ItemAmount>();

        /// <summary>Name, category, products and ingredients in lower case, for the search.</summary>
        internal string Words = "";

        /// <summary>Favourites first, then by standing (set when the list is put in order).</summary>
        internal int Rank;
    }

    /// <summary>
    /// The crafting list. How every recipe stands is worked out once and kept until something it depends on changes: what is
    /// carried, the stations and crates within reach, or a technology. Asking again costs a look round, not a thousand checks.
    /// </summary>
    public sealed class RecipeBook
    {
        /// <summary>Seconds between looks round while the survivor stands still.</summary>
        private const double LookEvery = 0.5;

        private readonly GameSession _s;
        private readonly List<RecipeEntry> _all = new List<RecipeEntry>();
        private readonly Dictionary<string, RecipeEntry> _byId = new Dictionary<string, RecipeEntry>(StringComparer.Ordinal);
        private CraftContext _here = new CraftContext(), _spare = new CraftContext();
        private readonly Dictionary<string, int> _carried = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly Dictionary<string, bool> _tools = new Dictionary<string, bool>(StringComparer.Ordinal);
        private int _bagVersion = -1, _techs = -1, _toolsVersion;
        private Vec3 _at;
        private double _lookAt = double.MinValue;

        public RecipeBook(GameSession session)
        {
            _s = session;
            ItemCatalog items = session.Content.Items;
            foreach (RecipeDefinition r in session.PlayerRecipes())
            {
                var e = new RecipeEntry { Recipe = r, Group = RecipeGroups.Of(r.Category), Order = _all.Count, Words = WordsOf(r, items) };
                _all.Add(e);
                _byId[r.Id] = e;
            }
        }

        public IReadOnlyList<RecipeEntry> All => _all;

        /// <summary>Goes up every time the recipes were checked again.</summary>
        public int Revision { get; private set; }

        /// <summary>The stations within reach that recipes are made at, by name ("Campfire, Workbench"); "" without any.</summary>
        public string StationsHere()
        {
            var names = new SortedSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> thing in _here.Things)
            {
                if (!_all.Exists(e => e.Recipe.Station == thing.Value)) continue;
                string station = CraftingRules.StationName(thing.Value);
                names.Add(thing.Key == station ? station : $"{thing.Key} (works as a {station.ToLowerInvariant()})");
            }
            return string.Join(", ", names);
        }

        /// <summary>
        /// What there is within reach to craft at, and what would be but does not work now: "At hand: Campfire. Cooker: no power."
        /// </summary>
        public string AroundHere()
        {
            string here = StationsHere();
            var said = new List<string>();
            if (here.Length > 0) said.Add($"At hand: {here}.");
            foreach (string idle in _here.Idle)
            {
                // One that burns is enough: the cold one beside it does not matter.
                string name = idle.Substring(0, idle.LastIndexOf(':'));
                if (Array.IndexOf(here.Split(new[] { ", " }, StringSplitOptions.None), name) < 0) said.Add(idle + ".");
            }
            return said.Count > 0 ? string.Join(" ", said) : "No station here. Many recipes need one.";
        }

        public RecipeEntry Find(string recipeId) => recipeId != null && _byId.TryGetValue(recipeId, out RecipeEntry e) ? e : null;

        /// <summary>The full answer for one recipe, with what is missing and why.</summary>
        public CraftCheck Check(string recipeId) => _s.CheckRecipe(recipeId, _here);

        /// <summary>Brings the list up to date; true when anything was checked again.</summary>
        public bool Refresh()
        {
            Inventory bag = _s.Player.Inventory;
            bool changed = bag.Version != _bagVersion || _s.World.Tech.Unlocked.Count != _techs;
            if (!changed && _s.Now < _lookAt && Vec3.Distance(_at, _s.Player.Position) <= 0.5f) return false;
            _lookAt = _s.Now + LookEvery;
            _at = _s.Player.Position;
            // Look round; when it is all as it was, nothing needs checking.
            _s.LookRound(_spare);
            int toolsVersion = 0;
            unchecked
            {
                for (int i = 1; i < _spare.Tools.Count; i++) toolsVersion = toolsVersion * 31 + (int)_spare.Tools[i].Id.Value * 17 + _spare.Tools[i].Version;
            }
            if (!changed && toolsVersion == _toolsVersion && _spare.Stations.SetEquals(_here.Stations) && _spare.Idle.SetEquals(_here.Idle) && SameThings()) return false;
            (_here, _spare) = (_spare, _here);
            _bagVersion = bag.Version;
            _techs = _s.World.Tech.Unlocked.Count;
            _toolsVersion = toolsVersion;
            _carried.Clear();
            _tools.Clear();
            foreach (RecipeEntry e in _all) Judge(e, bag);
            Revision++;
            return true;
        }

        /// <summary>Whether the stations now are the same things as before: a gas stove is the station a campfire is, by another name.</summary>
        private bool SameThings()
        {
            if (_spare.Things.Count != _here.Things.Count) return false;
            foreach (KeyValuePair<string, string> thing in _spare.Things)
                if (!_here.Things.TryGetValue(thing.Key, out string station) || station != thing.Value) return false;
            return true;
        }

        private void Judge(RecipeEntry e, Inventory bag)
        {
            RecipeDefinition r = e.Recipe;
            e.Lacks = "";
            if (!_s.World.Tech.IsUnlocked(r.RequiredTech))
            {
                e.Standing = RecipeStanding.Locked;
                return;
            }
            int missing = 0, lack = 0;
            string item = null, tool = null;
            for (int i = 0; i < r.Inputs.Count; i++)
            {
                string id = r.Inputs[i].ItemId;
                int need = r.Inputs[i].Quantity, have = Carried(bag, id);
                // An ingredient named twice counts once, for both amounts.
                bool counted = false;
                for (int k = 0; k < r.Inputs.Count; k++)
                {
                    if (k == i || r.Inputs[k].ItemId != id) continue;
                    if (k < i) counted = true;
                    need += r.Inputs[k].Quantity;
                }
                if (counted || have >= need) continue;
                missing++;
                item = id;
                lack = need - have;
            }
            if (r.NeedsTools)
                foreach (string need in r.Tools)
                {
                    if (HasTool(need)) continue;
                    missing++;
                    tool = need;
                }
            e.Short = missing;
            if (!r.IsHandRecipe && !_here.Stations.Contains(r.Station)) e.Standing = RecipeStanding.NoStation;
            else e.Standing = missing == 0 ? RecipeStanding.Ready : missing == 1 ? RecipeStanding.OneShort : RecipeStanding.Short;
            if (e.Standing == RecipeStanding.OneShort) e.Lacks = tool != null ? ToolActions.Describe(tool) : Names.Counted(lack, _s.Content.Items.NameOf(item));
        }

        private int Carried(Inventory bag, string item)
        {
            if (!_carried.TryGetValue(item, out int n)) _carried[item] = n = bag.Available(item);
            return n;
        }

        private bool HasTool(string requirement)
        {
            if (!_tools.TryGetValue(requirement, out bool found)) _tools[requirement] = found = ToolActions.Find(requirement, _here.Tools).Found;
            return found;
        }

        /// <summary>
        /// The recipes to show, favourites first, then what can be made now, then what lacks one thing, into <paramref name="into"/>.
        /// </summary>
        /// <param name="group">A heading of <see cref="RecipeGroups.All"/>, or "" for all.</param>
        /// <param name="words">Lower-case words that must all be found, or null.</param>
        /// <param name="uses">Only recipes that take this item as an ingredient or a tool, or "".</param>
        public void Select(string group, string[] words, string uses, bool readyOnly, bool favouritesOnly, List<RecipeEntry> into)
        {
            into.Clear();
            HashSet<string> pinned = _s.Player.FavouriteRecipes;
            ItemDefinition used = string.IsNullOrEmpty(uses) ? null : _s.Content.Items.Get(uses);
            foreach (RecipeEntry e in _all)
            {
                if (readyOnly && e.Standing != RecipeStanding.Ready) continue;
                if (favouritesOnly && !pinned.Contains(e.Recipe.Id)) continue;
                if (!string.IsNullOrEmpty(group) && e.Group != group) continue;
                if (used != null && !Uses(e.Recipe, used)) continue;
                if (words != null && !Matches(e, words)) continue;
                e.Rank = (pinned.Contains(e.Recipe.Id) ? 0 : 10) + (int)e.Standing;
                into.Add(e);
            }
            into.Sort((a, b) => a.Rank != b.Rank ? a.Rank.CompareTo(b.Rank) : a.Order.CompareTo(b.Order));
        }

        /// <summary>What a recipe can be found by: its name, category, products and ingredients.</summary>
        internal static string WordsOf(RecipeDefinition r, ItemCatalog items)
        {
            var words = new System.Text.StringBuilder(r.Name).Append(' ').Append(r.Category);
            foreach (ItemAmount a in r.Outputs) words.Append(' ').Append(items.NameOf(a.ItemId));
            foreach (ItemAmount a in r.Inputs) words.Append(' ').Append(items.NameOf(a.ItemId));
            return words.ToString().ToLowerInvariant();
        }

        internal static bool Matches(RecipeEntry e, string[] words)
        {
            foreach (string w in words)
                if (e.Words.IndexOf(w, StringComparison.Ordinal) < 0) return false;
            return true;
        }

        /// <summary>Whether a recipe takes an item as an ingredient, or as one of its tools.</summary>
        public static bool Uses(RecipeDefinition r, ItemDefinition item)
        {
            foreach (ItemAmount a in r.Inputs)
                if (a.ItemId == item.Id) return true;
            if (r.NeedsTools)
                foreach (string need in r.Tools)
                    if (ToolActions.Satisfies(item, need)) return true;
            return false;
        }
    }

    // Crafting by hand and at stations: what is around, and the recipes the survivor keeps at the top of the list.
    public sealed partial class GameSession
    {
        private RecipeBook _recipeBook;

        /// <summary>The crafting list, made when it is first opened.</summary>
        public RecipeBook RecipeBook => _recipeBook ?? (_recipeBook = new RecipeBook(this));

        /// <summary>Fills in the stations and tool stores within <see cref="StationRange"/> of the survivor.</summary>
        internal void LookRound(CraftContext into)
        {
            into.Stations.Clear();
            into.Things.Clear();
            into.Idle.Clear();
            into.Tools.Clear();
            into.Tools.Add(Player.Inventory);
            if (_bench is Vec3 bench && InFittingRange(bench) && !(_benchKey != null && World.RemovedFittings.Contains(_benchKey)))
            {
                into.Stations.Add("workbench");
                into.Things["Workbench"] = "workbench";
            }
            // Its own list: a caller may be going through World.StructuresNear itself.
            World.StructureGrid.Query(Player.Position, StationRange, _around);
            foreach (EntityId id in _around)
            {
                if (!World.Structures.TryGetValue(id, out Domain.Construction.Structure s) || !s.IsComplete || Vec3.Distance(s.Position, Player.Position) > StationRange) continue;
                if (s.Storage != null) into.Tools.Add(s.Storage);
                Domain.Construction.BuildingDefinition def = Content.Building(s.DefId);
                if (def == null || string.IsNullOrEmpty(def.CraftingStation)) continue;
                // A fire is a cooking station only while it burns, a cooker only while it has power (it draws it while the survivor stands at it).
                if ((s.Heater != null && !s.Heater.Lit) || (def.Cooker != null && (s.Power == null || !s.Power.Powered)))
                {
                    into.Idle.Add(def.Name + (s.Heater != null && !s.Heater.Lit ? ": not burning" : ": no power"));
                    continue;
                }
                into.Stations.Add(def.CraftingStation);
                into.Things[def.Name] = def.CraftingStation;
            }
            // The backpack first, then the crates in a fixed order, so the same tool wears whatever order they were met in.
            if (into.Tools.Count > 2) into.Tools.Sort(1, into.Tools.Count - 1, ById);
        }

        private readonly List<EntityId> _around = new List<EntityId>();
        private static readonly IComparer<Inventory> ById = Comparer<Inventory>.Create((a, b) => a.Id.Value.CompareTo(b.Id.Value));

        public CraftCheck CheckRecipe(string recipeId, CraftContext here)
        {
            RecipeDefinition r = Content.Recipe(recipeId);
            return r == null ? new CraftCheck { Reason = "Unknown recipe" } : CraftingRules.Check(r, Player.Inventory, World.Tech, here.Stations, Tech, here.Tools);
        }

        /// <summary>Keeps a recipe at the top of the crafting list, or lets it back into its place.</summary>
        public bool ToggleFavouriteRecipe(string recipeId)
        {
            if (Content.Recipe(recipeId) == null) return false;
            if (Player.FavouriteRecipes.Remove(recipeId)) return false;
            Player.FavouriteRecipes.Add(recipeId);
            return true;
        }
    }
}
