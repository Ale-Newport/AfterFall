using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The crafting half of the backpack window: headings, search and favourites over a list that draws only the rows in view.
    public sealed partial class InventoryWindow
    {
        private const float RowHeight = 44f;
        private const string AllGroups = "", Favourites = "★";

        /// <summary>A row of the list, reused for whichever recipe scrolls into it.</summary>
        private sealed class Row
        {
            public Button Button;
            public VisualElement Icon;
            public Label Name, Tag;
            public RecipeEntry Entry;
            public ItemDefinition Waiting;
        }

        private RecipeBook _book;
        private ListView _recipeList;
        private TextField _recipeSearch;
        private Toggle _onlyCraftable;
        private VisualElement _usesRow;
        private Label _usesLabel, _emptyLabel, _stationsHere;
        private Button _favourite;
        private RecipeRows _order;
        private readonly List<Row> _rows = new List<Row>();
        private readonly Dictionary<string, Button> _groupButtons = new Dictionary<string, Button>();
        private string _group = AllGroups, _uses = "", _recipeShown;
        private string[] _words;
        private bool _overList;

        /// <summary>Opened from a station, which may be out or without power.</summary>
        private readonly bool _atStation;
        private float _panelAt;

        /// <summary>The recipe shown under the list: the one the player stands on in it.</summary>
        private string _recipe => _order.Standing;

        private void BuildRecipeList(VisualElement right)
        {
            _book = Gc.Session.RecipeBook;
            _order = new RecipeRows(into => _book.Select(_group == Favourites ? AllGroups : _group, _words, _uses, _onlyCraftable.value, _group == Favourites, into));
            // Search by recipe, product, ingredient or category, and optionally show only what can be made now.
            var filterRow = right.Put(UiKit.Div("row"));
            filterRow.Add(UiKit.Text("Search", "muted"));
            _recipeSearch = filterRow.Put(new TextField { value = "" });
            _recipeSearch.style.flexGrow = 1;
            _recipeSearch.RegisterValueChangedCallback(e =>
            {
                Search(e.newValue);
                Reselect();
            });
            _onlyCraftable = filterRow.Put(new Toggle("Can make now") { value = false });
            _onlyCraftable.AddToClassList("toggle--beside");
            _onlyCraftable.RegisterValueChangedCallback(_ => Reselect());

            var tabs = right.Put(UiKit.Div("row", "wrap-row"));
            AddGroup(tabs, "All", AllGroups);
            AddGroup(tabs, "★ Favourites", Favourites);
            foreach (string g in RecipeGroups.All) AddGroup(tabs, g, g);

            _usesRow = right.Put(UiKit.Div("row"));
            _usesLabel = _usesRow.Put(UiKit.Text("", "warn"));
            _usesRow.Add(UiKit.Btn("Show every recipe", () => ShowUses(""), "btn--small"));
            UiKit.Show(_usesRow, false);

            _recipeList = right.Put(new ListView(_order.Shown, RowHeight, MakeRow, BindRow) { selectionType = SelectionType.Single, userData = "go to Craft" });
            // The gamepad and the arrow keys move the selection; choosing it goes on to the button that makes it.
            _recipeList.selectionChanged += _ =>
            {
                int at = _recipeList.selectedIndex;
                if (at >= 0 && at < _order.Shown.Count) Pick(_order.Shown[at].Recipe.Id);
            };
            _recipeList.itemsChosen += _ => _craftButton.Focus();
            _recipeList.AddToClassList("recipe-list");
            // Rows do not change places under the pointer.
            _recipeList.RegisterCallback<PointerEnterEvent>(_ => _overList = true);
            _recipeList.RegisterCallback<PointerLeaveEvent>(_ => _overList = false);
            _emptyLabel = right.Put(UiKit.Text("", "muted"));
            UiKit.Show(_emptyLabel, false);
        }

        private void AddGroup(VisualElement tabs, string label, string group) => _groupButtons[group] = tabs.Put(UiKit.Btn(label, () =>
        {
            _group = group;
            Reselect();
        }, "btn--small", "recipe-tab"));

        private void Search(string text)
        {
            string q = (text ?? "").Trim().ToLowerInvariant();
            _words = q.Length == 0 ? null : q.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        }

        /// <summary>Shows only the recipes that take an item ("" for all of them).</summary>
        internal void ShowUses(string itemId)
        {
            _uses = itemId ?? "";
            UiKit.Show(_usesRow, _uses.Length > 0);
            if (_uses.Length > 0)
            {
                _usesLabel.text = $"Recipes that take {Name(_uses)}";
                _group = AllGroups;
                _recipeSearch.SetValueWithoutNotify("");
                Search("");
            }
            Reselect();
        }

        /// <summary>Opens a heading of the list (the scripted tour).</summary>
        internal void ShowGroup(string group)
        {
            _group = group;
            Reselect();
        }

        private void Reselect()
        {
            _order.Ask(true);
            Refresh();
        }

        /// <summary>Shows a recipe under the list.</summary>
        private void Pick(string recipe)
        {
            _order.Standing = recipe;
            _panelAt = 0f;
            SelectPicked();
            _recipeList.RefreshItems();
            Refresh();
        }

        /// <summary>The selection stays with the picked recipe wherever the list puts it; nothing is selected while it is not listed.</summary>
        private void SelectPicked()
        {
            int at = _order.At(null);
            _recipeList.SetSelectionWithoutNotify(at < 0 ? new int[0] : new[] { at });
        }

        private VisualElement MakeRow()
        {
            var row = new Row();
            row.Button = UiKit.Btn("", () =>
            {
                if (row.Entry == null) return;
                Pick(row.Entry.Recipe.Id);
                _recipeList.Focus();
            }, "btn--small", "recipe-row");
            // The list has the keys, not the row clicked last: rows are reused, and Enter there would pick the old one again.
            row.Button.focusable = false;
            row.Icon = row.Button.Put(UiKit.ItemIcon(null, "icon-36"));
            row.Name = row.Button.Put(UiKit.Text("", "recipe-name"));
            row.Name.pickingMode = PickingMode.Ignore;
            row.Tag = row.Button.Put(UiKit.Text("", "recipe-tag"));
            row.Tag.pickingMode = PickingMode.Ignore;
            row.Button.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 1 || row.Entry == null) return;
                // The list would select whatever slides under the pointer when the favourite moves up.
                e.StopPropagation();
                Favour(row.Entry.Recipe.Id);
            });
            _rows.Add(row);
            // The list sets the height of what it is given; the button keeps its own margins inside.
            VisualElement holder = UiKit.Div("recipe-holder");
            holder.Add(row.Button);
            holder.userData = row;
            return holder;
        }

        private void BindRow(VisualElement element, int index)
        {
            if (!(element.userData is Row row) || index < 0 || index >= _order.Shown.Count) return;
            RecipeEntry e = _order.Shown[index];
            RecipeDefinition r = e.Recipe;
            if (row.Entry != e)
            {
                row.Entry = e;
                ItemDefinition output = OutputOf(r, Gc.Session.Content.Items);
                bool ready = output != null && ItemIcons.IsReady(output);
                row.Icon.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                if (ready) UiKit.SetIcon(row.Icon, output);
                row.Waiting = ready ? null : output;
                if (row.Waiting != null) ItemIcons.Request(Gc.Session.Content.Items, output);
            }
            int makes = r.Outputs.Count > 0 ? r.Outputs[0].Quantity : 1;
            row.Name.text = (Gc.Session.Player.FavouriteRecipes.Contains(r.Id) ? "★ " : "") + r.Name + (makes > 1 ? "  ×" + makes : "");
            string where = r.IsHandRecipe ? "By hand" : CraftingRules.StationName(r.Station);
            switch (e.Standing)
            {
                case RecipeStanding.Ready: Tag(row, where, "good"); break;
                case RecipeStanding.OneShort: Tag(row, "Lacks " + e.Lacks, "warn"); break;
                case RecipeStanding.Short: Tag(row, $"Lacks {e.Short} things", null); break;
                case RecipeStanding.NoStation: Tag(row, "Needs " + where, "warn"); break;
                case RecipeStanding.Locked: Tag(row, "Locked", "bad"); break;
                default: Tag(row, where, null); break;
            }
            UiKit.SetClass(row.Button, "btn--selected", r.Id == _recipe);
            UiKit.SetClass(row.Button, "btn--disabled", e.Standing != RecipeStanding.Ready);
        }

        private static void Tag(Row row, string text, string tone)
        {
            row.Tag.text = text;
            UiKit.SetTone(row.Tag, tone);
        }

        private void Favour(string recipe)
        {
            Gc.Session.ToggleFavouriteRecipe(recipe);
            _panelAt = 0f;
            Reselect();
        }

        private void RefreshRecipes(Inventory inv)
        {
            if (_book.Refresh() || _stationsHere.text.Length == 0)
            {
                string here = _book.StationsHere();
                _stationsHere.text = here.Length > 0 ? "At hand: " + here + "."
                    : _atStation ? "It does not work now: a fire has to burn, a cooker needs power." : "No station here. Many recipes need one.";
            }
            RowChange change = _order.Update(_book.Revision, Ui.Browses(_recipeList, _overList));
            if (change == RowChange.Order)
            {
                foreach (KeyValuePair<string, Button> kv in _groupButtons) UiKit.SetClass(kv.Value, "btn--selected", kv.Key == _group);
                // Open on something useful: what can be made now, or nearly.
                if (_recipe == null && _order.Shown.Count > 0) _order.Standing = _order.Shown[0].Recipe.Id;
                SelectPicked();
                UiKit.Show(_emptyLabel, _order.Shown.Count == 0);
                _emptyLabel.text = _group == Favourites && _words == null ? "No favourites yet. The button below keeps a recipe at the top."
                    : _onlyCraftable.value ? "Nothing here can be made with what you carry." : "No recipe matches.";
            }
            if (change != RowChange.None) _recipeList.RefreshItems();
            foreach (Row row in _rows)
            {
                if (row.Waiting == null || !ItemIcons.IsReady(row.Waiting)) continue;
                UiKit.SetIcon(row.Icon, row.Waiting);
                row.Waiting = null;
            }
            RefreshRecipePanel(inv);
            RefreshQueue();
        }

        private int _panelRevision = -1;

        private void RefreshRecipePanel(Inventory inv)
        {
            if (_recipe == null || (_recipeShown == _recipe && _panelRevision == _book.Revision && Time.unscaledTime < _panelAt)) return;
            _panelAt = Time.unscaledTime + 1f;
            _panelRevision = _book.Revision;
            ItemCatalog items = Gc.Session.Content.Items;
            RecipeDefinition r = Gc.Session.Content.Recipe(_recipe);
            CraftCheck c = _book.Check(_recipe);
            if (_recipeShown != _recipe)
            {
                // Rebuild the ingredient chips only when another recipe is picked; counts update below.
                _recipeShown = _recipe;
                UiKit.SetIcon(_recipeIcon, OutputOf(r, items));
                _recipeName.text = r.Name;
                string outs = string.Join(", ", r.Outputs.Select(a => $"{a.Quantity} × {Name(a.ItemId)}"));
                _recipeMeta.text = $"Makes {outs} · {r.Duration:0.#} s · {(r.IsHandRecipe ? "by hand" : "at a " + CraftingRules.StationName(r.Station))}";
                _ingredients.Clear();
                _ingredientChips.Clear();
                for (int k = 0; k < r.Inputs.Count; k++) _ingredientChips.Add(_ingredients.Put(new ItemChip("icon-32")));
            }
            _favourite.text = Gc.Session.Player.FavouriteRecipes.Contains(_recipe) ? "★ Favourite" : "☆ Favourite";
            for (int i = 0; i < r.Inputs.Count && i < _ingredientChips.Count; i++)
            {
                ItemAmount a = r.Inputs[i];
                int have = inv.Available(a.ItemId);
                _ingredientChips[i].Set(Def(a.ItemId), $"{Name(a.ItemId)} {Mathf.Min(have, a.Quantity)}/{a.Quantity}", have >= a.Quantity ? "good" : "bad");
            }
            // The tools it needs, found (in the backpack or a crate within reach) or missing.
            if (r.NeedsTools)
            {
                var parts = new List<string>();
                foreach (string req in r.Tools) parts.Add(ToolActions.Describe(req) + (c.MissingTools.Contains(req) ? " (missing)" : ""));
                _recipeTools.text = "Tools: " + string.Join(" · ", parts);
                UiKit.SetTone(_recipeTools, c.MissingTools.Count > 0 ? "bad" : "good");
            }
            else _recipeTools.text = "";
            _recipeStatus.text = c.CanCraft ? "Ready to craft." : c.Reason;
            UiKit.SetTone(_recipeStatus, c.CanCraft ? "good" : "bad");
            UiKit.SetClass(_craftButton, "btn--disabled", !c.CanCraft);
        }

        private void RefreshQueue()
        {
            List<CraftJob> jobs = Gc.Session.Player.Crafting.Jobs;
            if (jobs.Count == _queueCount) return;
            _queueCount = jobs.Count;
            _queue.Clear();
            for (int i = 0; i < jobs.Count; i++)
            {
                int idx = i;
                RecipeDefinition r = Gc.Session.Content.Recipe(jobs[i].RecipeId);
                var row = _queue.Put(UiKit.Div("row", "queue-row"));
                if (r != null) row.Add(UiKit.ItemIcon(OutputOf(r, Gc.Session.Content.Items), "icon-28"));
                row.Add(UiKit.Text(r?.Name ?? jobs[i].RecipeId, "grow", "queue-name"));
                row.Add(UiKit.Btn("Cancel", () => { Report(Gc.Session.CancelCraft(idx)); _queueCount = -1; }, "btn--small"));
            }
            if (jobs.Count == 0) _queue.Add(UiKit.Text("Nothing queued.", "muted"));
        }
    }
}
