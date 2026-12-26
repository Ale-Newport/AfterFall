using System.Collections.Generic;
using System.Text;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The recipes of a machine: a list that draws only the rows in sight, what can start now at the top, and the chosen one
    // over the slots it works in.
    public sealed partial class MachineWindow
    {
        private const float RecipeHeight = 52f;
        private const string Short = "<color=#F0AA50>", Rest = "</color>";

        /// <summary>From this many recipes on a machine has a field to look one up.</summary>
        private const int SearchFrom = 9;

        /// <summary>A row of the list, reused for whichever recipe scrolls into it.</summary>
        private sealed class Row
        {
            public Button Button;
            public VisualElement Icon;
            public Label Name, Tag, Needs;
            public RecipeEntry Entry;
            public ItemDefinition Waiting;

            /// <summary>What the second line was put together from.</summary>
            public string Told;
        }

        private readonly List<RecipeEntry> _shown = new List<RecipeEntry>();
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<ItemChip> _nowChips = new List<ItemChip>();
        private readonly Dictionary<string, string> _formulas = new Dictionary<string, string>();
        private MachineRecipes _recipes;
        private ListView _list;
        private Label _none, _nowName, _nowTime;
        private VisualElement _nowIcon, _nowNeeds;
        private string[] _words;
        private string _nowShown, _markedRecipe;
        private int _revision = -1;
        private bool _reselect = true, _overList, _busy;

        /// <summary>The recipes in the order they are listed (the scripted tour).</summary>
        internal IReadOnlyList<RecipeEntry> Listed => _shown;

        private Label BuildRecipes(VisualElement body)
        {
            _recipes = new MachineRecipes(Gc.Session, _id);
            var side = body.Put(UiKit.Div("col", "machine-recipes"));
            var head = side.Put(UiKit.Div("row", "pane-head"));
            head.Add(UiKit.Text("Recipes", "subtitle"));
            if (_recipes.All.Count >= SearchFrom)
            {
                head.Add(UiKit.Div("spacer"));
                head.Add(UiKit.Text("Search", "muted"));
                var search = head.Put(new TextField { value = "" });
                search.AddToClassList("machine-search");
                search.RegisterValueChangedCallback(e => Search(e.newValue));
            }
            _list = side.Put(new ListView(_shown, RecipeHeight, MakeRow, BindRow) { selectionType = SelectionType.Single, userData = "set this recipe" });
            _list.AddToClassList("recipe-list");
            _list.itemsChosen += _ =>
            {
                int at = _list.selectedIndex;
                if (at >= 0 && at < _shown.Count) Choose(_shown[at]);
            };
            // Rows do not change places under the pointer.
            _list.RegisterCallback<PointerEnterEvent>(_ => _overList = true);
            _list.RegisterCallback<PointerLeaveEvent>(_ => _overList = false);
            _none = side.Put(UiKit.Text("No recipe matches.", "muted"));
            UiKit.Show(_none, false);
            return side.Put(UiKit.Text("", "muted", "machine-facts"));
        }

        /// <summary>The recipe at work: what it makes, and of what it needs how much is in the machine.</summary>
        private void BuildNow(VisualElement work)
        {
            var now = work.Put(UiKit.Div("row", "machine-now", "pane-wide"));
            _nowIcon = now.Put(UiKit.ItemIcon(null, "icon-48"));
            var words = now.Put(UiKit.Div("col", "machine-now-words"));
            var head = words.Put(UiKit.Div("row"));
            _nowName = head.Put(UiKit.Text("", "machine-now-name"));
            _nowTime = head.Put(UiKit.Text("", "recipe-tag"));
            _nowNeeds = words.Put(UiKit.Div("formula"));
        }

        private void Search(string text)
        {
            string q = (text ?? "").Trim().ToLowerInvariant();
            _words = q.Length == 0 ? null : q.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            _reselect = true;
            Refresh();
        }

        private void Choose(RecipeEntry e)
        {
            Report(Gc.Session.SetMachineRecipe(_id, e.Recipe.Id));
            Refresh();
        }

        private VisualElement MakeRow()
        {
            var row = new Row();
            row.Button = UiKit.Btn("", () =>
            {
                if (row.Entry == null) return;
                Choose(row.Entry);
                _list.Focus();
            }, "btn--small", "recipe-row");
            // The list has the keys, not the row clicked last: rows are reused.
            row.Button.focusable = false;
            row.Icon = row.Button.Put(UiKit.ItemIcon(null, "icon-36"));
            var words = row.Button.Put(UiKit.Div("col", "machine-row-words"));
            words.pickingMode = PickingMode.Ignore;
            var head = words.Put(UiKit.Div("row"));
            head.pickingMode = PickingMode.Ignore;
            row.Name = head.Put(UiKit.Text("", "recipe-name"));
            row.Tag = head.Put(UiKit.Text("", "recipe-tag"));
            row.Needs = words.Put(UiKit.Text("", "recipe-needs"));
            row.Name.pickingMode = row.Tag.pickingMode = row.Needs.pickingMode = PickingMode.Ignore;
            _rows.Add(row);
            VisualElement holder = UiKit.Div("recipe-holder");
            holder.Add(row.Button);
            holder.userData = row;
            return holder;
        }

        private void BindRow(VisualElement element, int index)
        {
            if (!(element.userData is Row row) || index < 0 || index >= _shown.Count) return;
            RecipeEntry e = _shown[index];
            RecipeDefinition r = e.Recipe;
            if (row.Entry != e)
            {
                row.Entry = e;
                ItemDefinition output = OutputOf(r, Gc.Session.Content.Items);
                bool ready = ItemIcons.IsReady(output);
                row.Icon.style.backgroundImage = new StyleBackground(StyleKeyword.None);
                if (ready) UiKit.SetIcon(row.Icon, output);
                row.Waiting = ready ? null : output;
                if (row.Waiting != null) ItemIcons.Request(Gc.Session.Content.Items, output);
                int makes = r.Outputs.Count > 0 ? r.Outputs[0].Quantity : 1;
                row.Name.text = r.Name + (makes > 1 ? "  ×" + makes : "");
                row.Told = null;
            }
            bool set = r.Id == _markedRecipe;
            if (set && _busy) Tag(row, "At work", "good");
            else
                switch (e.Standing)
                {
                    // The next one waits until this cycle is through.
                    case RecipeStanding.Ready: Tag(row, _busy ? "Can start next" : "Can start", "good"); break;
                    case RecipeStanding.AtHand: Tag(row, e.Lacks.Length > 0 ? "Load " + e.Lacks : "Load from backpack", "good"); break;
                    case RecipeStanding.Stopped: Tag(row, e.Lacks, "warn"); break;
                    case RecipeStanding.OneShort: Tag(row, "Lacks " + e.Lacks, "warn"); break;
                    case RecipeStanding.Locked: Tag(row, "Locked", "bad"); break;
                    default: Tag(row, $"Lacks {e.Missing.Count} things", "warn"); break;
                }
            string told = e.Standing == RecipeStanding.Locked ? Gc.Session.Tech.WhatUnlocks(r.RequiredTech) : e.Lacks;
            if (row.Told != told)
            {
                row.Told = told;
                row.Needs.text = e.Standing == RecipeStanding.Locked && told.Length > 0 ? char.ToUpperInvariant(told[0]) + told.Substring(1) : e.Missing.Count > 0 ? NeedsOf(r, e.Missing) : NeedsOf(r);
            }
            UiKit.SetClass(row.Button, "btn--selected", set);
            UiKit.SetClass(row.Button, "recipe-row--far", e.Standing > RecipeStanding.AtHand && !set);
        }

        private static void Tag(Row row, string text, string tone)
        {
            row.Tag.text = text;
            UiKit.SetTone(row.Tag, tone);
        }

        /// <summary>"2 Iron Ore, 1 Charcoal in 20 s"; put together once for each recipe.</summary>
        private string NeedsOf(RecipeDefinition r) => _formulas.TryGetValue(r.Id, out string text) ? text : _formulas[r.Id] = NeedsOf(r, null);

        /// <summary>The same with what is missing in the colour of a warning.</summary>
        private string NeedsOf(RecipeDefinition r, List<ItemAmount> missing)
        {
            var s = new StringBuilder();
            foreach (ItemAmount a in r.Inputs)
            {
                if (s.Length > 0) s.Append(", ");
                bool lacks = missing != null && missing.Exists(m => m.ItemId == a.ItemId);
                if (lacks) s.Append(Short);
                s.Append(a.Quantity).Append(' ').Append(Name(a.ItemId));
                if (lacks) s.Append(Rest);
            }
            return s.Append(s.Length > 0 ? " in " : "In ").Append(r.Duration.ToString("0.#")).Append(" s").ToString();
        }

        private void RefreshRecipes(MachineState m)
        {
            _recipes.Refresh();
            bool moved = _markedRecipe != m.RecipeId || _busy != m.CycleActive;
            _markedRecipe = m.RecipeId;
            _busy = m.CycleActive;
            if (_reselect || (_recipes.Revision != _revision && !_overList))
            {
                _reselect = false;
                _revision = _recipes.Revision;
                _recipes.Select(_words, _shown);
                // The keys carry on from the recipe that is set, wherever it is listed now.
                int at = _shown.FindIndex(e => e.Recipe.Id == m.RecipeId);
                _list.SetSelectionWithoutNotify(at < 0 ? System.Array.Empty<int>() : new[] { at });
                _list.RefreshItems();
                UiKit.Show(_none, _shown.Count == 0);
            }
            else if (moved || _recipes.Revision != _revision)
            {
                if (_recipes.Revision != _revision) _reselect = !_overList; // in order again once the pointer has left
                _list.RefreshItems();
            }
            foreach (Row row in _rows)
            {
                if (row.Waiting == null || !ItemIcons.IsReady(row.Waiting)) continue;
                UiKit.SetIcon(row.Icon, row.Waiting);
                row.Waiting = null;
            }
        }

        private void RefreshNow(MachineState m, RecipeDefinition r, ItemCatalog items)
        {
            string id = r?.Id ?? "";
            if (_nowShown != id)
            {
                _nowShown = id;
                UiKit.SetIcon(_nowIcon, r == null ? null : OutputOf(r, items));
                int makes = r != null && r.Outputs.Count > 0 ? r.Outputs[0].Quantity : 1;
                _nowName.text = r == null ? "No recipe chosen" : r.Name + (makes > 1 ? "  ×" + makes : "");
                _nowTime.text = r == null ? "" : $"{60.0 / r.Duration:0.#} a minute";
                _nowNeeds.Clear();
                _nowChips.Clear();
                if (r == null) _nowNeeds.Add(UiKit.Text("Choose what this machine makes from the list.", "muted"));
                else foreach (ItemAmount _ in r.Inputs) _nowChips.Add(_nowNeeds.Put(new ItemChip("icon-24")));
            }
            for (int i = 0; i < _nowChips.Count; i++)
            {
                ItemAmount a = r.Inputs[i];
                int have = m.Input.Count(a.ItemId);
                _nowChips[i].Set(Def(a.ItemId), $"{Name(a.ItemId)} {have}/{a.Quantity}", have >= a.Quantity || m.CycleActive ? "good" : "warn");
            }
        }
    }
}
