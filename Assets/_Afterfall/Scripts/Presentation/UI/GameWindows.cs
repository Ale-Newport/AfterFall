using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Events;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.Power;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>Shared window chrome and a backpack grid with selection/move/split/use semantics.</summary>
    public abstract class WindowBase : IWindow
    {
        protected readonly UiManager Ui;
        protected readonly GameController Gc;

        protected WindowBase(UiManager ui, GameController gc, string title)
        {
            Ui = ui;
            Gc = gc;
            Root = UiKit.Div("window", "window-center");
            var header = Root.Put(UiKit.Div("row"));
            header.Add(UiKit.Text(title, "title"));
            header.Add(UiKit.Div("spacer"));
            header.Add(UiKit.Btn(ui.App.Input.Hint("Close (Esc)"), () => Ui.CloseWindow(), "btn--small", "window-close"));
        }

        public VisualElement Root { get; }
        public abstract void Refresh();
        public virtual void OnClose() { }

        protected void Report(OpResult r)
        {
            if (!string.IsNullOrEmpty(r.Message)) Gc.Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }

        protected static ItemSlot[] Grid(VisualElement parent, int count, int hotbar, System.Action<ItemSlot, PointerDownEvent> onClick)
        {
            var grid = parent.Put(UiKit.Div("grid"));
            var slots = new ItemSlot[count];
            for (int i = 0; i < count; i++)
            {
                var s = new ItemSlot(i, i < hotbar ? (i + 1).ToString() : null);
                if (i < hotbar) s.AddToClassList("slot--hotbar");
                s.Clicked = onClick;
                slots[i] = grid.Put(s);
            }
            return slots;
        }

        protected static void Fill(ItemSlot[] slots, Inventory inv, ItemCatalog items)
        {
            for (int i = 0; i < slots.Length; i++) slots[i].Set(i < inv.SlotCount ? inv.GetSlot(i) : ItemStack.Empty, items);
        }

        protected string Name(string itemId) => Gc.Session.Content.Items.NameOf(itemId);

        protected ItemDefinition Def(string itemId) => Gc.Session.Content.Items.TryGet(itemId, out ItemDefinition d) ? d : null;

        /// <summary>
        /// A recipe as icon chips: inputs joined by "+", an arrow, then outputs, each chip showing its quantity.
        /// </summary>
        protected static VisualElement Formula(RecipeDefinition r, ItemCatalog items)
        {
            var row = UiKit.Div("formula");
            row.pickingMode = PickingMode.Ignore;
            for (int i = 0; i < r.Inputs.Count; i++)
            {
                if (i > 0) row.Add(UiKit.Text("+", "formula-op"));
                row.Put(new ItemChip("icon-28")).Set(items.TryGet(r.Inputs[i].ItemId, out ItemDefinition d) ? d : null, "×" + r.Inputs[i].Quantity);
            }
            row.Add(UiKit.GlyphIcon("arrow", "icon-20"));
            foreach (ItemAmount o in r.Outputs)
                row.Put(new ItemChip("icon-28")).Set(items.TryGet(o.ItemId, out ItemDefinition d) ? d : null, "×" + o.Quantity);
            foreach (VisualElement e in row.Children()) e.pickingMode = PickingMode.Ignore;
            return row;
        }

        /// <summary>The output item of a recipe (its first output), for the recipe's icon.</summary>
        internal static ItemDefinition OutputOf(RecipeDefinition r, ItemCatalog items) =>
            r.Outputs.Count > 0 && items.TryGet(r.Outputs[0].ItemId, out ItemDefinition d) ? d : null;
    }

    /// <summary>A recipe in a list: output icon, name and a short status tag; the whole row is a button.</summary>
    internal sealed class RecipeRow
    {
        public readonly Button Button;
        private readonly Label _tag;
        private readonly VisualElement _icon;
        private readonly ItemDefinition _output;
        private bool _iconSet;

        public RecipeRow(RecipeDefinition r, ItemCatalog items, System.Action onClick)
        {
            Button = UiKit.Btn("", onClick, "btn--small", "recipe-row");
            // Hundreds of recipes: the icon is shown once it is warmed up (EnsureIcon), not drawn here for each row.
            _output = WindowBase.OutputOf(r, items);
            _icon = Button.Put(UiKit.ItemIcon(null, "icon-36"));
            EnsureIcon(items, default);
            int qty = r.Outputs.Count > 0 ? r.Outputs[0].Quantity : 1;
            Label name = Button.Put(UiKit.Text(qty > 1 ? $"{r.Name}  ×{qty}" : r.Name, "recipe-name"));
            name.pickingMode = PickingMode.Ignore;
            _tag = Button.Put(UiKit.Text("", "recipe-tag"));
            _tag.pickingMode = PickingMode.Ignore;
        }

        public void EnsureIcon(ItemCatalog items, Rect viewport)
        {
            if (_iconSet || _output == null) return;
            if (ItemIcons.IsReady(_output))
            {
                UiKit.SetIcon(_icon, _output);
                _iconSet = true;
            }
            else if (viewport.height > 0 && viewport.Overlaps(Button.worldBound))
                ItemIcons.Request(items, _output);
        }

        public void Set(string tag, string tone, bool selected, bool available)
        {
            _tag.text = tag;
            UiKit.SetTone(_tag, tone);
            UiKit.SetClass(Button, "btn--selected", selected);
            UiKit.SetClass(Button, "btn--disabled", !available);
        }
    }

    /// <summary>Backpack, item details and crafting.</summary>
    public sealed partial class InventoryWindow : WindowBase
    {
        private readonly ItemSlot[] _slots;
        private readonly Label _weight, _detailTitle, _detailText;
        private readonly VisualElement _detailIcon, _detailActions, _recipeList, _queue;
        private readonly VisualElement _recipeIcon, _ingredients;
        private readonly Label _recipeName, _recipeMeta, _recipeStatus, _recipeTools;
        private readonly SortedSet<string> _craftActions = new SortedSet<string>(System.StringComparer.Ordinal);
        private readonly List<ItemChip> _ingredientChips = new List<ItemChip>();
        private readonly Button _craftButton;
        private int _selected = -1;
        private string _recipe, _recipeShown, _detailShown;
        private readonly Dictionary<string, RecipeRow> _recipeRows = new Dictionary<string, RecipeRow>();
        private readonly TextField _recipeSearch;
        private readonly Toggle _onlyCraftable;
        private HashSet<string> _recipeMatch;
        private int _queueCount = -1;
        private readonly Label _wornInfo;
        private readonly VisualElement _wornList;
        private string _wornShown;
        private readonly Label _woundsInfo;
        private readonly Label _lockInfo;
        private readonly VisualElement _lockRow;
        private string _lockShown;

        public InventoryWindow(UiManager ui, GameController gc, bool craftingFocus) : base(ui, gc, "Backpack & Crafting")
        {
            ItemCatalog items = gc.Session.Content.Items;
            var body = Root.Put(UiKit.Div("row", "grow"));
            body.style.alignItems = Align.FlexStart;

            var left = body.Put(UiKit.Div("col"));
            left.style.width = 600;
            left.Add(UiKit.Text("Click to select · click another slot to move · right-click to use/equip · shift-click to split · first row = hotbar", "muted"));
            _slots = Grid(left, PlayerState.BackpackSlots, PlayerState.HotbarSize, OnSlot);
            var load = left.Put(UiKit.Div("row"));
            _weight = load.Put(UiKit.Text("", "muted", "grow"));
            load.Add(UiKit.Btn($"Character ({GameInput.Display(gc.Input.Character, 0)})", () => Ui.ToggleCharacter(), "btn--small"));
            // What is worn: click one to take it off (right-click clothing in the backpack to put it on).
            _wornInfo = left.Put(UiKit.Text("", "muted"));
            _wornList = left.Put(UiKit.Div("row", "wrap-row"));
            BuildCondition(left);
            _woundsInfo = left.Put(UiKit.Text("", "wrap"));
            _lockInfo = left.Put(UiKit.Text("", "wrap"));
            _lockRow = left.Put(UiKit.Div("row", "wrap-row"));
            var detail = left.Put(UiKit.Div("row", "item-detail"));
            detail.style.alignItems = Align.FlexStart;
            _detailIcon = detail.Put(UiKit.ItemIcon(null, "icon-64"));
            var detailText = detail.Put(UiKit.Div("col", "grow"));
            _detailTitle = detailText.Put(UiKit.Text("", "subtitle"));
            _detailText = detailText.Put(UiKit.Text("", "wrap"));
            _detailActions = detailText.Put(UiKit.Div("row"));

            var right = body.Put(UiKit.Div("col", "grow"));
            right.style.marginLeft = 16;
            right.Add(UiKit.Text("Crafting", "subtitle"));
            right.Add(UiKit.Text(craftingFocus ? "You are at a crafting station: its recipes are available here." : "Hand recipes work anywhere; station recipes need the station nearby.", "muted"));
            // Search by recipe, product, ingredient or category, and optionally show only what can be made now.
            var filterRow = right.Put(UiKit.Div("row"));
            filterRow.Add(UiKit.Text("Search", "muted"));
            _recipeSearch = filterRow.Put(new TextField { value = "" });
            _recipeSearch.style.flexGrow = 1;
            _recipeSearch.RegisterValueChangedCallback(_ => FilterRecipes());
            _onlyCraftable = filterRow.Put(new Toggle("Can make now") { value = false });
            _onlyCraftable.RegisterValueChangedCallback(_ => Refresh());
            var scroll = right.Put(new ScrollView());
            scroll.style.height = 260;
            _recipeList = scroll;
            foreach (RecipeDefinition r in gc.Session.Content.Recipes.Values)
                if (r.NeedsTools)
                    foreach (string req in r.Tools) _craftActions.UnionWith(ToolActions.Alternatives(req));
            foreach (RecipeDefinition r in gc.Session.PlayerRecipes())
            {
                RecipeDefinition rr = r;
                var row = new RecipeRow(rr, items, () => { _recipe = rr.Id; Refresh(); });
                _recipeRows[r.Id] = row;
                _recipeList.Add(row.Button);
                // Open on something useful: the first recipe that can be crafted right now, else the first one.
                if (_recipe == null || (!gc.Session.CheckRecipe(_recipe).CanCraft && gc.Session.CheckRecipe(r.Id).CanCraft)) _recipe = r.Id;
            }

            var panel = right.Put(UiKit.Div("recipe-panel"));
            var head = panel.Put(UiKit.Div("row"));
            _recipeIcon = head.Put(UiKit.ItemIcon(null, "icon-64"));
            var headText = head.Put(UiKit.Div("col", "grow"));
            headText.style.marginLeft = 8;
            _recipeName = headText.Put(UiKit.Text("Select a recipe.", "subtitle"));
            _recipeMeta = headText.Put(UiKit.Text("", "muted"));
            _ingredients = panel.Put(UiKit.Div("formula"));
            _recipeTools = panel.Put(UiKit.Text("", "wrap"));
            _recipeStatus = panel.Put(UiKit.Text("", "wrap"));
            _craftButton = right.Put(UiKit.Btn("Craft", () =>
            {
                if (_recipe != null) Report(Gc.Session.Craft(_recipe));
            }, "btn--primary", "btn--disabled"));
            right.Add(UiKit.Text("Queue", "subtitle"));
            _queue = right.Put(UiKit.Div("col"));
        }

        /// <summary>Searches the recipe list for <paramref name="search"/> and selects <paramref name="recipeId"/> (the scripted tour).</summary>
        internal void ShowRecipe(string recipeId, string search)
        {
            _recipeSearch.value = search ?? "";
            _recipe = recipeId;
            Refresh();
        }

        /// <summary>Selects backpack slot <paramref name="slot"/> so its details show (the scripted tour).</summary>
        internal void SelectSlot(int slot)
        {
            _selected = slot;
            Refresh();
        }

        private void OnSlot(ItemSlot slot, PointerDownEvent e)
        {
            Inventory inv = Gc.Session.Player.Inventory;
            if (e.button == 1)
            {
                Report(Gc.UseItem(slot.Index));
                return;
            }
            if (e.shiftKey)
            {
                ItemStack st = inv.GetSlot(slot.Index);
                if (st.Quantity > 1 && !inv.SplitSlot(slot.Index, st.Quantity / 2)) Gc.Toast("No free slot to split into.", Severity.Warning);
                return;
            }
            if (_selected >= 0 && _selected != slot.Index && !inv.GetSlot(_selected).IsEmpty)
            {
                inv.MoveSlot(_selected, slot.Index);
                _selected = -1;
            }
            else _selected = _selected == slot.Index ? -1 : slot.Index;
            Refresh();
        }

        public override void Refresh()
        {
            Inventory inv = Gc.Session.Player.Inventory;
            ItemCatalog items = Gc.Session.Content.Items;
            Fill(_slots, inv, items);
            for (int i = 0; i < _slots.Length; i++)
            {
                _slots[i].SetSelected(i == _selected);
                _slots[i].SetActive(i == Gc.Session.Player.SelectedHotbar);
            }
            _weight.text = $"Weight {inv.TotalWeight:0.0} / {Gc.Session.CarryMax:0} kg (comfortable up to {Gc.Session.CarryComfort:0} kg)";
            RefreshWorn(items);
            RefreshDetail(inv, items);
            RefreshRecipes(inv);
        }

        private void RefreshWorn(ItemCatalog items)
        {
            Inventory worn = Gc.Session.Player.Worn;
            var ids = new List<string>();
            if (worn != null)
                for (int i = 0; i < worn.SlotCount; i++)
                    ids.Add(worn.GetSlot(i).ItemId ?? "");
            string sig = string.Join("|", ids);
            if (sig != _wornShown)
            {
                _wornShown = sig;
                _wornList.Clear();
                for (int i = 0; i < ids.Count; i++)
                {
                    if (string.IsNullOrEmpty(ids[i])) continue;
                    int slot = i;
                    _wornList.Add(UiKit.Btn(items.NameOf(ids[i]) + " ✕", () => Report(Gc.Session.TakeOff(slot)), "btn--small"));
                }
            }
            bool any = _wornList.childCount > 0;
            _wornInfo.text = any
                ? $"Worn: warmth +{WearRules.Insulation(worn, items):0.#} °C · protection {WearRules.Protection(worn, items) * 100f:0} % (click to take off)"
                : "Wearing nothing extra. Right-click clothing to put it on.";
            SurvivalState vitals = Gc.Session.Player.Vitals;
            var wounds = new List<string>();
            foreach (Wound w in vitals.Wounds) wounds.Add("• " + WoundRules.Describe(w));
            _woundsInfo.text = wounds.Count == 0 ? "" : "Wounds (select a dressing, a remedy or an instrument to treat one):\n" + string.Join("\n", wounds);
            bool needs = Gc.Session.World.Settings.HasDistrictLinks();
            if (needs) _woundsInfo.text += (wounds.Count > 0 ? "\n" : "") + $"Hygiene {vitals.Hygiene:0}% · Bladder {vitals.Bladder:0}%";
            UiKit.Show(_woundsInfo, wounds.Count > 0 || needs);
            RefreshCondition();
            RefreshLock(items);
        }

        /// <summary>The padlock on a door or store in reach: its state, and unlock, lock and take-off buttons for whoever can open it.</summary>
        private void RefreshLock(ItemCatalog items)
        {
            Structure t = Gc.LockTarget((s, def) => LockRules.Padlocked(s));
            BuildingDefinition def = t != null ? Gc.Session.Content.Building(t.DefId) : null;
            bool open = t != null && LockRules.CanOpen(t, Gc.Session.Player.Inventory, items);
            string key = t == null ? "" : $"{t.Id}|{t.Padlock}|{LockRules.IsLocked(t, def)}|{open}";
            UiKit.Show(_lockInfo, t != null);
            UiKit.Show(_lockRow, t != null);
            if (key == _lockShown) return;
            _lockShown = key;
            _lockRow.Clear();
            if (t == null) return;
            string what = def.Name.ToLowerInvariant();
            _lockInfo.text = $"On the {what}: {LockRules.Describe(t, def, items)}" + (open ? "" : ". You have no key to it: bolt cutters or a crowbar would take it off.");
            if (!open) return;
            EntityId id = t.Id;
            bool locked = LockRules.IsLocked(t, def);
            _lockRow.Add(UiKit.Btn(locked ? "Unlock" : "Lock", () => Report(Gc.SetPadlock(id, !locked)), "btn--small"));
            _lockRow.Add(UiKit.Btn("Take the padlock off", () => Report(Gc.TakeOffPadlock(id)), "btn--small"));
        }

        /// <summary>A lock item's buttons depend on the door or store in reach and, for a key, on a blank and a file at hand.</summary>
        private string LockKey(ItemDefinition d, int slot)
        {
            if (!LockRules.IsPadlock(d) && !LockRules.IsLatchSlip(d) && !LockRules.IsKey(d) && !BreaksLocks(d)) return "";
            return "|l" + (LockActionTarget(d)?.Id.ToString() ?? "-") + (LockRules.IsKey(d) ? Gc.Session.CopyKeyProblem(slot) : "");
        }

        private static bool BreaksLocks(ItemDefinition d) => d.Tool != null && (d.Tool.Can(LockRules.CutAction) || d.Tool.Can(LockRules.PryAction));

        /// <summary>The door or store in reach the selected item would work on: padlock it, cut or prise its padlock, slip its latch.</summary>
        private Structure LockActionTarget(ItemDefinition d)
        {
            if (LockRules.IsPadlock(d)) return Gc.LockTarget((s, def) => LockRules.FitProblem(s, def).Length == 0);
            if (BreaksLocks(d)) return Gc.LockTarget((s, def) => LockRules.Padlocked(s));
            if (LockRules.IsLatchSlip(d)) return Gc.LockTarget((s, def) => def.IsDoor && s.DoorLocked && !LockRules.Padlocked(s));
            return null;
        }

        /// <summary>Padlock a door or store in reach, cut or prise a padlock off, slip a latch, copy a key.</summary>
        private void LockActions(ItemDefinition d, int slot)
        {
            Structure t = LockActionTarget(d);
            if (t != null)
            {
                EntityId id = t.Id;
                string what = DoorRules.IsDoor(t, Gc.Session.Content.Building(t.DefId)) && !string.IsNullOrEmpty(t.LockId) && !LockRules.Padlocked(t)
                    ? DoorRules.LockName(t) : "the " + (Gc.Session.Content.Building(t.DefId)?.Name ?? "store").ToLowerInvariant();
                if (LockRules.IsPadlock(d)) _detailActions.Add(UiKit.Btn($"Padlock {what}", () => Report(Gc.FitPadlock(id, slot)), "btn--small"));
                else if (BreaksLocks(d))
                    _detailActions.Add(UiKit.Btn($"{(d.Tool.Can(LockRules.CutAction) ? "Cut" : "Prise")} the padlock off {what}", () => Report(Gc.BreakPadlock(id, slot)), "btn--small"));
                else _detailActions.Add(UiKit.Btn($"Slip the latch of {what}", () => Report(Gc.SlipLatch(id, slot)), "btn--small"));
            }
            if (LockRules.IsKey(d) && !string.IsNullOrEmpty(Gc.Session.Player.Inventory.GetSlot(slot).Tag))
            {
                string problem = Gc.Session.CopyKeyProblem(slot);
                Button copy = UiKit.Btn("Copy the key", () => Report(Gc.Session.CopyKey(slot)), "btn--small");
                copy.SetEnabled(problem.Length == 0);
                copy.tooltip = problem;
                _detailActions.Add(copy);
            }
        }

        /// <summary>"Dress the cut on your left forearm": what the item would do to the wound.</summary>
        private string TreatLabel(ItemDefinition d, Wound w)
        {
            foreach (string a in WoundRules.ActsOf(d))
                if (WoundRules.Problem(Gc.Session.Player.Vitals, w, a, d.FirstAid).Length == 0) return WoundRules.Verb(a) + " " + WoundRules.Name(w);
            return "Treat " + WoundRules.Name(w);
        }

        /// <summary>A first-aid item's buttons depend on which wounds it can treat now.</summary>
        private string WoundKey(ItemDefinition d)
        {
            if (!WoundRules.IsFirstAid(d)) return "";
            var sb = new System.Text.StringBuilder("|w");
            for (int i = 0; i < Gc.Session.Wounds.Count; i++) sb.Append(Gc.Session.TreatProblem(i, _selected).Length == 0 ? '1' : '0');
            return sb.ToString();
        }

        /// <summary>Changes when the bag buttons must be rebuilt: what a selected bag holds, or which bags are carried.</summary>
        private static string BagKey(Inventory inv, ItemStack st, ItemCatalog items)
        {
            if (st.IsEmpty) return "";
            if (BagRules.IsBag(items, st))
                return "|" + string.Join(",", BagRules.Contents(st).Select(c => c.ItemId + "x" + c.Quantity));
            var sb = new System.Text.StringBuilder("|");
            for (int i = 0; i < inv.SlotCount; i++) if (BagRules.IsBag(items, inv.GetSlot(i))) sb.Append(i).Append(',');
            return sb.ToString();
        }

        /// <summary>Seeds, fertiliser and sprays offer their button only at a plot they suit: the key changes when one comes in reach.</summary>
        private string FarmKey(ItemDefinition d)
        {
            if (!IsFarmItem(d)) return "";
            Structure plot = Gc.Session.PlotFor(d.Id, Gc.Session.Player.Position);
            return "|f" + (plot != null ? plot.Id.Value.ToString() : "-");
        }

        private static bool IsFarmItem(ItemDefinition d) => d.Seed != null || d.Garden != null || d.HasTag("seed");

        /// <summary>What fishing tackle, a trap or camping gear does, in a line of the item's details.</summary>
        private static string OutdoorsLine(ItemDefinition d, ItemCatalog items)
        {
            if (d.Animal != null) return AnimalLine(d);
            if (d.Tool != null && d.Tool.Can(LivestockRules.ShearAction))
                return "Shears: walk up to a sheep with its fleece grown and press R to shear it; the wool goes in the backpack" +
                       (d.Tool.Charges > 0 ? $". Electric: one more wool a sheep, {d.Tool.Charges} sheep on a set of batteries" : "");
            if (d.Tackle != null)
            {
                switch (d.Tackle.Role)
                {
                    case "rod": return "Fishing rod: cast it from the water's edge with a hook or a lure carried; bait and a float help";
                    case "net": return "Fishing net: cast it from the water's edge; it takes small fish and needs no hook";
                    case "hook": return $"Hook for a fishing rod's line; lost now and then with a fish ({d.Tackle.LossChance * 100f:0} %)";
                    case "lure": return $"Lure for a fishing rod's line: more bites (+{d.Tackle.Bonus * 100f:0} %); lost now and then ({d.Tackle.LossChance * 100f:0} %)";
                    case "float": return $"Float for a fishing line: a bite is seen sooner (+{d.Tackle.Bonus * 100f:0} %)";
                    default: return $"Bait: one is used per cast and draws more bites (+{d.Tackle.Bonus * 100f:0} %)";
                }
            }
            if (d.Trap != null)
            {
                var names = new List<string>();
                foreach (string c in d.Trap.Catches) names.Add(Names.Common(items.NameOf(c)).Replace("dead ", ""));
                return $"Trap: set it on the ground and bait it with food; it catches a {string.Join(" or a ", names)} about once every {d.Trap.Hours:0} game hours baited, three times slower unbaited";
            }
            if (!string.IsNullOrEmpty(d.Deploys))
                return "Barricade: set it up from the backpack across a gap or a doorway; it holds the infected back until they break it, and Hold X folds it up again";
            if (WallFinishRules.IsFinish(d))
            {
                WallFinishStats f = d.WallFinish;
                string needs = string.IsNullOrEmpty(f.Tool) ? "" : $" with {ToolActions.Describe(f.Tool)}";
                if (!string.IsNullOrEmpty(f.With)) needs += $" and {items.NameOf(ToolActions.Alternatives(f.With)[0]).ToLowerInvariant()}";
                return $"{WallFinishRules.Verb(f)}: stand inside a room by a wall and use it{needs}; the wall is {WallFinishRules.Describe(f.Finish)}" +
                       (f.Mends ? " and its cracks are filled" : "") + ". Colonists sleeping among finished walls feel at home";
            }
            if (d.Camp != null)
                return (CampRules.IsTent(d) ? "Pitch it: a shelter from the weather and a bed" : "Lay it out: a bed") +
                       " (sleep there to wake up there; a colonist can claim it)" + (d.Camp.Comfort > 0f ? $"; a colonist sleeps better in it (+{d.Camp.Comfort:0} morale)" : "");
            return "";
        }

        /// <summary>What an animal supply does for the settlement's livestock (<see cref="LivestockRules"/>).</summary>
        private static string AnimalLine(ItemDefinition d)
        {
            switch (d.Animal.Use)
            {
                case AnimalSupplyStats.Feed:
                    return $"Animal feed: set it down where the settlement's animals are kept; a kept sheep within {LivestockRules.SupplyReach:0} m eats from it " +
                           $"when hungry, {d.Animal.Servings} feeds a bag, and Hold X packs up what is left";
                case AnimalSupplyStats.Water:
                    return $"Water dish: set it down where the settlement's animals are kept and pour water into it; a kept sheep within {LivestockRules.SupplyReach:0} m " +
                           "drinks from it when thirsty";
                case AnimalSupplyStats.Leash:
                    return "Leash: walk up to a sheep and press E to clip it on and lead it; walk it home to the settlement and let it go by the storage to keep it";
                default:
                    ComfortKind prize = ComfortStats.KindOf("prize_animal");
                    return $"Bow tie: tie it on a sheep kept at the settlement; colonists are proud of a prize animal (morale +{prize?.Points ?? 1f:0})";
            }
        }

        /// <summary>An edged item offers Sharpen while it is dull and a whetstone or file is carried, or a bench grinder runs at hand.</summary>
        private string SharpenKey(Inventory inv, int slot, ItemDefinition d) =>
            SharpenRules.IsEdged(d) ? "|s" + (Gc.Session.CanSharpen(slot).Ok ? "1" : "0") : "";

        /// <summary>What the gear buttons depend on: rounds, magazine, jam and accessories; a light on or spent; a fire to light.</summary>
        private string GearKey(Inventory inv, ItemStack st, ItemDefinition d, ItemCatalog items)
        {
            if (d.Firearm == null && d.Magazine == null && d.Light == null && d.FireStarter == null && (d.Tool == null || d.Tool.Charges == 0)) return "";
            var sb = new System.Text.StringBuilder("|g");
            if (d.Firearm != null || d.Magazine != null) sb.Append(ItemState.StackKey(st.State));
            if (d.Light != null) sb.Append(LightRules.IsOn(st) ? "on" : "off");
            if (LightRules.Spent(st) > 0f) sb.Append("spent");
            if (d.FireStarter != null && Gc.Session.UnlitFireNear(Gc.Session.Player.Position) != null) sb.Append("fire");
            if (d.Firearm != null)
                for (int i = 0; i < inv.SlotCount; i++)
                {
                    ItemStack p = inv.GetSlot(i);
                    if (!p.IsEmpty && items.TryGet(p.ItemId, out ItemDefinition pd) && pd.Attachment != null && FirearmRules.Fits(d, pd, out _)) sb.Append(',').Append(i);
                }
            return sb.ToString();
        }

        /// <summary>
        /// A vessel: fill it at the water, boil it at a fire, empty it or pour it into another; raw food: cook it at a fire;
        /// purification tablets: treat the water carried. The controller says why when the water or fire is not near.
        /// </summary>
        private void VesselActions(Inventory inv, ItemStack st, ItemDefinition d, ItemCatalog items, int slot)
        {
            if (d.Purifier != null)
                _detailActions.Add(UiKit.Btn("Treat water", () => Report(Gc.Session.ItemUse.Purify(slot)), "btn--small"));
            if (d.Food != null && d.Food.Cookable && FoodRules.CanCook(d, st.State))
                _detailActions.Add(UiKit.Btn("Cook at the fire", () => Report(Gc.AtFire(slot, true)), "btn--small"));
            if (d.Fluid == null) return;
            string fluid = FluidRules.FluidOf(st);
            int ml = FluidRules.Contents(st);
            if (ml < d.Fluid.CapacityMl && d.Fluid.AcceptsGroup("water"))
                _detailActions.Add(UiKit.Btn("Fill at the water", () => Report(Gc.FillAtWater(slot)), "btn--small"));
            if (ml <= 0 || fluid == null) return;
            if (d.Fluid.Heatproof && Gc.Session.Content.Fluids.TryGetValue(fluid, out FluidDefinition fd) && !string.IsNullOrEmpty(fd.BoilsTo))
                _detailActions.Add(UiKit.Btn("Boil at the fire", () => Report(Gc.AtFire(slot, false)), "btn--small"));
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack o = inv.GetSlot(i);
                if (i == slot || o.IsEmpty || !items.TryGet(o.ItemId, out ItemDefinition od) || od.Fluid == null || FluidRules.Contents(o) >= od.Fluid.CapacityMl) continue;
                if ((FluidRules.FluidOf(o) ?? fluid) != fluid || !Gc.Session.Content.Fluids.TryGetValue(fluid, out FluidDefinition pf) || !FluidRules.CanHold(od, pf)) continue;
                int into = i;
                _detailActions.Add(UiKit.Btn($"Pour into the {Names.Common(od.Name)}", () => Report(Gc.PourOut(slot, into)), "btn--small"));
                break;
            }
            _detailActions.Add(UiKit.Btn("Empty it", () => Report(Gc.PourOut(slot)), "btn--small"));
        }

        /// <summary>Reload, unload, fit and remove accessories; switch a light; refill; light a fire nearby.</summary>
        private void GearActions(Inventory inv, ItemStack st, ItemDefinition d, ItemCatalog items, int slot)
        {
            if (d.Firearm != null || d.Magazine != null)
            {
                string load = d.Magazine != null ? "Load" : FirearmRules.IsJammed(st) ? "Clear jam" : "Reload";
                _detailActions.Add(UiKit.Btn(load, () => Report(Gc.Reload(slot)), "btn--small"));
                if (FirearmRules.Rounds(st) > 0 || FirearmRules.InsertedMagazine(st) != null)
                    _detailActions.Add(UiKit.Btn("Unload", () => Report(Gc.Session.Unload(slot)), "btn--small"));
            }
            if (d.Firearm != null)
            {
                IReadOnlyList<string> parts = FirearmRules.Parts(st);
                for (int p = 0; p < parts.Count; p++)
                {
                    int index = p;
                    _detailActions.Add(UiKit.Btn($"Remove {items.NameOf(parts[p])}", () => Report(Gc.Session.Detach(slot, index)), "btn--small"));
                }
                var offered = new HashSet<string>();
                for (int b = 0; b < inv.SlotCount && offered.Count < 3; b++)
                {
                    ItemStack pb = inv.GetSlot(b);
                    if (pb.IsEmpty || offered.Contains(pb.ItemId) || !items.TryGet(pb.ItemId, out ItemDefinition pd) || pd.Attachment == null || !FirearmRules.Fits(d, pd, out _)) continue;
                    offered.Add(pb.ItemId);
                    int partSlot = b;
                    _detailActions.Add(UiKit.Btn($"Fit {pd.Name}", () => Report(Gc.Session.Attach(slot, partSlot)), "btn--small"));
                }
            }
            if (d.Light != null)
            {
                bool on = LightRules.IsOn(st);
                string label = d.Light.NeedsFlame ? (on ? "Put out" : "Light") : on ? "Switch off" : "Switch on";
                _detailActions.Add(UiKit.Btn(label, () => Report(Gc.Session.ToggleLight(slot)), "btn--small"));
            }
            if (!string.IsNullOrEmpty(d.Light?.Refill ?? d.FireStarter?.Refill) && LightRules.Spent(st) > 0f)
                _detailActions.Add(UiKit.Btn("Refill", () => Report(Gc.Session.Refill(slot)), "btn--small"));
            if (d.Tool != null && d.Tool.Charges > 0 && LightRules.Spent(st) > 0f)
                _detailActions.Add(UiKit.Btn("Fresh batteries", () => Report(Gc.Session.Refill(slot)), "btn--small"));
            if (d.Animal?.Use == AnimalSupplyStats.Dress)
                _detailActions.Add(UiKit.Btn("Tie it on", () => Report(Gc.TieBowTie(slot)), "btn--small"));
            if (MaskRules.IsMask(d) && LightRules.Spent(st) > 0f)
                _detailActions.Add(UiKit.Btn("Fit a filter", () => Report(Gc.Session.FitFilter(slot)), "btn--small"));
            if (d.Whistle != null)
                _detailActions.Add(UiKit.Btn(d.Whistle.Voice ? "Shout through it" : "Blow it", () => Report(Gc.BlowWhistle(slot)), "btn--small"));
            if (d.Id == DeviceRules.RadioTrigger)
                _detailActions.Add(UiKit.Btn("Set it off", () => Report(Gc.SetOffDevices(slot)), "btn--small"));
            if (d.Extinguisher != null)
                _detailActions.Add(UiKit.Btn("Spray it", () => Report(Gc.Extinguish(slot)), "btn--small"));
            if (d.Camera != null)
            {
                _detailActions.Add(UiKit.Btn("Take a photo", () => Report(Gc.TakePhoto(slot)), "btn--small"));
                if (!string.IsNullOrEmpty(d.Camera.Film) && LightRules.Spent(st) > 0f)
                    _detailActions.Add(UiKit.Btn("Load film", () => Report(Gc.Session.Refill(slot)), "btn--small"));
            }
            VesselActions(inv, st, d, items, slot);
            if (d.Radio != null)
            {
                _detailActions.Add(UiKit.Btn(RadioRules.IsOn(st) ? "Switch off" : "Switch on", () => Report(Gc.Session.ToggleRadio(slot)), "btn--small"));
                if (!string.IsNullOrEmpty(d.Radio.Refill) && LightRules.Spent(st) > 0f)
                    _detailActions.Add(UiKit.Btn("Fresh batteries", () => Report(Gc.Session.Refill(slot)), "btn--small"));
                if (d.Radio.Kind == RadioRules.Ham)
                    _detailActions.Add(UiKit.Btn("Call out", () => Report(Gc.CallOnRadio(slot)), "btn--small"));
            }
            if (d.FireStarter != null && Gc.Session.UnlitFireNear(Gc.Session.Player.Position) is Structure fire)
            {
                EntityId fireId = fire.Id;
                _detailActions.Add(UiKit.Btn("Light the fire", () => Report(Gc.LightFire(fireId, slot)), "btn--small"));
            }
            if (WallFinishRules.IsFinish(d) && Gc.Session.WallToFinishNear(Gc.Session.Player.Position) is Structure wall)
            {
                EntityId wallId = wall.Id;
                string wallName = (Gc.Session.Content.Building(wall.DefId)?.Name ?? "wall").ToLowerInvariant();
                _detailActions.Add(UiKit.Btn($"{WallFinishRules.Verb(d.WallFinish)} the {wallName}", () => Report(Gc.FinishWall(wallId, slot)), "btn--small"));
            }
            LockActions(d, slot);
            if (WoundRules.IsFirstAid(d))
                for (int w = 0, shown = 0; w < Gc.Session.Wounds.Count && shown < 4; w++)
                {
                    if (Gc.Session.TreatProblem(w, slot).Length > 0) continue;
                    int wound = w;
                    shown++;
                    _detailActions.Add(UiKit.Btn(TreatLabel(d, Gc.Session.Wounds[w]), () => Report(Gc.TreatWound(wound, slot)), "btn--small"));
                }
        }

        private void RefreshDetail(Inventory inv, ItemCatalog items)
        {
            ItemStack st = _selected >= 0 ? inv.GetSlot(_selected) : ItemStack.Empty;
            if (st.IsEmpty)
            {
                _detailTitle.text = "";
                _detailText.text = "Select an item to see details.";
                _detailActions.Clear();
                if (_detailShown != null)
                {
                    _detailShown = null;
                    UiKit.SetIcon(_detailIcon, null);
                }
                UiKit.Show(_detailIcon, false);
                return;
            }
            ItemDefinition d = items.Get(st.ItemId);
            if (_detailShown != d.Id)
            {
                _detailShown = d.Id;
                UiKit.SetIcon(_detailIcon, d);
            }
            UiKit.Show(_detailIcon, true);
            _detailTitle.text = $"{d.Name} ×{st.Quantity}";
            var lines = new List<string> { d.Description, $"Category: {d.Category} · {d.Weight:0.##} kg each" };
            if (Afterfall.Domain.Vehicles.FuelRules.IsJerrycan(d.Id)) lines.Add("Fuel " + Afterfall.Domain.Vehicles.FuelRules.CanLabel(st, Gc.Session.Content.Items));
            else if (d.HasDurability) lines.Add($"Durability {st.Durability}/{d.MaxDurability}");
            if (d.Consumable != null)
            {
                var fx = new List<string>();
                if (d.Consumable.Hunger != 0) fx.Add($"food {d.Consumable.Hunger:+0;-0}");
                if (d.Consumable.Thirst != 0) fx.Add($"water {d.Consumable.Thirst:+0;-0}");
                if (d.Consumable.Health != 0) fx.Add($"health {d.Consumable.Health:+0;-0}");
                lines.Add("Effects: " + string.Join(", ", fx));
            }
            if (d.Tool != null) lines.Add($"Tool: {d.Tool.Type} · damage {d.Tool.Damage:0} · gather ×{d.Tool.GatherPower:0.#}");
            if (d.Tool != null && d.Tool.Charges > 0)
                lines.Add($"Batteries: {Mathf.RoundToInt((1f - LightRules.Spent(st)) * d.Tool.Charges)}/{d.Tool.Charges} shearings left");
            if (d.Animal?.Use == AnimalSupplyStats.Feed && d.Animal.Servings > 1)
                lines.Add($"Feed: {Mathf.Max(1, Mathf.RoundToInt((1f - LightRules.Spent(st)) * d.Animal.Servings))}/{d.Animal.Servings} feeds left");
            if (d.BurnSeconds > 0) lines.Add($"Burns for {d.BurnSeconds:0}s in a furnace");
            if (d.EnergyKJ > 0) lines.Add($"Generator fuel: {d.EnergyKJ:0} kJ");
            if (d.Wear != null)
                lines.Add($"Worn: {d.Wear.Slot} · warmth +{d.Wear.Insulation:0.#} °C · scratch {d.Wear.Scratch:0} % · bite {d.Wear.Bite:0} %" + (d.Wear.Covers != null && d.Wear.Covers.Length > 0 ? " · covers " + string.Join(", ", d.Wear.Covers) : ""));
            if (d.Readable != null)
            {
                string teaches = string.IsNullOrEmpty(d.Readable.Teaches) ? "" : " · teaches " + (Gc.Session.Content.Techs.TryGetValue(d.Readable.Teaches, out var t) ? t.Name : d.Readable.Teaches);
                bool read = Gc.Session.World.Tech.GetProgress(Afterfall.Domain.Technology.UnlockTrigger.ReadItem, d.Id) > 0;
                lines.Add($"Reading: {ReadingRules.FormatMinutes(d.Readable.Minutes)}{teaches}{(d.Readable.Relax > 0 ? " · relaxing" : "")}{(read ? " · read before" : "")}");
                string manual = Manuals.Describe(d);
                if (manual.Length > 0) lines.Add(manual);
                float begun = ReadingRules.HalfRead(Gc.Session.Player, d.Id);
                if (begun >= 1f) lines.Add($"You put it down with {ReadingRules.FormatMinutes(d.Readable.Minutes - begun)} left; reading goes on from there.");
            }
            if (d.Container != null)
            {
                IReadOnlyList<ItemStack> inside = BagRules.Contents(st);
                float relief = d.Container.WeightReduction > 0f ? d.Container.WeightReduction * 100f : 0f;
                lines.Add($"Holds {inside.Count}/{d.Container.Slots} stacks · {BagRules.ContentsWeight(items, st):0.#}/{d.Container.MaxWeight:0.#} kg" + (relief > 0f ? $" · contents feel {relief:0} % lighter" : ""));
                if (inside.Count > 0) lines.Add("Inside: " + string.Join(", ", inside.Select(c => $"{c.Quantity} {items.NameOf(c.ItemId)}")));
            }
            if (d.IsSalvageable) lines.Add("Breaks down into: " + string.Join(", ", d.Salvage.Select(x => $"{x.Quantity} {Gc.Session.Content.Items.NameOf(x.ItemId)}")));
            if (d.Firearm != null)
            {
                ShotStats shot = FirearmRules.Stats(d, st, items);
                lines.Add($"Firearm: {FirearmRules.Describe(d, st, items)}");
                lines.Add($"Damage {shot.Damage:0}{(shot.Pellets > 1 ? $" ×{shot.Pellets} pellets" : "")} · range {shot.Range:0} m · accuracy {shot.Accuracy * 100f:0} % · heard {shot.Noise:0} m away · jams {FirearmRules.JamChance(d, st) * 100f:0.#} %");
            }
            if (d.Magazine != null) lines.Add($"Magazine: {FirearmRules.Describe(d, st, items)}");
            if (d.Attachment != null)
                lines.Add($"Firearm accessory ({d.Attachment.Slot})" + (d.Attachment.Fits != null && d.Attachment.Fits.Length > 0 ? " for " + string.Join(", ", d.Attachment.Fits) : ""));
            if (d.Light != null) lines.Add("Light: " + LightRules.Describe(d, st, items));
            if (d.Radio != null) lines.Add("Radio: " + RadioRules.Describe(st, d));
            if (d.Whistle != null) lines.Add((d.Whistle.Voice ? "Bullhorn: " : "Whistle: ") + WhistleRules.Describe(d.Whistle));
            if (d.Device != null) lines.Add("Device: " + DeviceRules.Describe(d.Device) + (DeviceRules.IsThrown(d.Device) ? " Hold it and attack to throw." : ""));
            if (d.Extinguisher != null)
                lines.Add($"Fire extinguisher: {ExtinguisherRules.Describe(d.Extinguisher)}; {ExtinguisherRules.BurstsLeft(st, d)} left. Hold it and attack to spray.");
            if (d.Furniture != null) lines.Add($"Furniture ({d.Furniture.Kind}): {FurnitureRules.Describe(d.Furniture)}");
            if (d.Camera != null)
                lines.Add($"Camera: {CameraRules.Describe(d.Camera)}; {CameraRules.ShotsLeft(d, st)} left. Hold it and attack to take a photo.");
            if (MaskRules.IsMask(d)) lines.Add(MaskRules.Describe(d, st, items));
            if (UmbrellaRules.IsUmbrella(d)) lines.Add("Umbrella: held in the hand, it keeps the rain's chill off like a waterproof coat; a storm's wind turns it.");
            if (d.Id == DeviceRules.RadioTrigger) lines.Add($"Radio trigger: sets off the remote devices you have set down within {DeviceRules.RemoteRange:0} m.");
            if (d.Purifier != null)
                lines.Add($"Water purification: {PurifyRules.UsesLeft(st, d)}/{d.Purifier.Uses} tablets, one treats {d.Purifier.Ml} ml of untreated water without a fire");
            if (st.ItemId == RadioRules.CarBatteryItem) lines.Add($"Charge: {RadioRules.Charge(st):0} %");
            if (d.FireStarter != null) lines.Add(FireStartRules.Describe(d, st, items));
            if (d.Seed != null)
                lines.Add($"Seed: grows {items.NameOf(d.Seed.Crop)} in {d.Seed.GrowSeconds / 60f:0} min of watered growth ({d.Seed.YieldMin}–{d.Seed.YieldMax} a harvest)"
                    + (d.Seed.Reap ? "; reap it with a scythe" : ""));
            if (d.Garden != null)
                lines.Add((d.Garden.Effect == GardenStats.Protect ? "Crop spray: one more crop at harvest"
                        : d.Garden.Effect == GardenStats.Mulch ? "Mulch: the soil holds its water twice as long" : "Fertiliser: the crop grows half again as fast")
                    + (d.Garden.Uses > 1 ? $" · {Mathf.Max(1, Mathf.RoundToInt(d.Garden.Uses * (1f - LightRules.Spent(st))))}/{d.Garden.Uses} plots left" : ""));
            ComfortKind comfort = d.Comfort != null ? ComfortStats.KindOf(d.Comfort.Kind) : null;
            if (comfort != null)
            {
                // Powered comforts and ones that need another (films a screen) say so, or a dark screen looks like a bug.
                string needs = comfort.Needs.Length > 0 ? $" with {ComfortStats.KindOf(comfort.Needs)?.Reason ?? comfort.Needs}" : "";
                string power = comfort.Powered ? (Gc.Session.SettlementPowered() ? ", and while the settlement has power" : "; it needs power: a generator with fuel, or charged batteries") : "";
                lines.Add($"Comfort: {comfort.Reason} (colonists' morale +{comfort.Points:0} while one is in the settlement's storage{needs}{power})");
            }
            if (d.Food != null && d.Food.Sealed) lines.Add("Sealed tin: open it with a tin opener or a knife");
            if (d.Food != null && !string.IsNullOrEmpty(d.Food.Returns)) lines.Add($"Leaves {items.NameOf(d.Food.Returns)} when eaten");
            if (SharpenRules.IsEdged(d)) lines.Add("Edged: a whetstone or a file brings the edge back");
            if (d.Tool != null)
            {
                // What it stands in for in recipes that name a tool.
                var roles = new List<string>();
                foreach (string a in _craftActions)
                    if (d.Tool.Can(a)) roles.Add(ToolActions.Noun(a));
                if (roles.Count > 0) lines.Add("Works as " + string.Join(", ", roles) + " in crafting");
            }
            string outdoors = Gc.Input.Hint(OutdoorsLine(d, items));
            if (outdoors.Length > 0) lines.Add(outdoors);
            string firstAid = WoundRules.Explain(d);
            if (firstAid.Length > 0) lines.Add(firstAid);
            string remedy = RemedyLine(d);
            if (remedy.Length > 0) lines.Add(remedy);
            _detailText.text = string.Join("\n", lines);
            string bagKey = BagKey(inv, st, items) + GearKey(inv, st, d, items) + FarmKey(d) + SharpenKey(inv, _selected, d) + WoundKey(d) + LockKey(d, _selected);
            if (_detailActions.childCount == 0 || (string)_detailActions.userData != st.ItemId + _selected + bagKey)
            {
                _detailActions.Clear();
                _detailActions.userData = st.ItemId + _selected + bagKey;
                int slot = _selected;
                if ((d.Consumable != null || d.Tool != null) && d.Wear == null) _detailActions.Add(UiKit.Btn(d.Consumable != null ? "Use" : "Equip", () => Report(Gc.UseItem(slot)), "btn--small"));
                if (d.Consumable == null && Gc.Session.IsPastime(d)) _detailActions.Add(UiKit.Btn(Remedies.IsSmoke(d.Id) ? "Smoke" : "Play", () => Report(Gc.UseItem(slot)), "btn--small"));
                if (d.Food != null) _detailActions.Add(UiKit.Btn("Eat", () => Report(Gc.UseItem(slot)), "btn--small"));
                if (d.Fluid != null && d.Food == null) _detailActions.Add(UiKit.Btn("Drink", () => Report(Gc.UseItem(slot)), "btn--small"));
                if (d.Readable != null) _detailActions.Add(UiKit.Btn("Read", () => Report(Gc.Session.Read(slot)), "btn--small"));
                if (d.Wear != null) _detailActions.Add(UiKit.Btn("Wear", () => Report(Gc.Session.Wear(slot)), "btn--small"));
                if (d.IsSalvageable) _detailActions.Add(UiKit.Btn("Break down", () => Report(Gc.Session.BreakDown(slot)), "btn--small"));
                if (SharpenRules.IsEdged(d) && Gc.Session.CanSharpen(slot).Ok) _detailActions.Add(UiKit.Btn("Sharpen", () => Report(Gc.Sharpen(slot)), "btn--small"));
                if (FishingRules.IsRodOrNet(d)) _detailActions.Add(UiKit.Btn("Fish", () => Report(Gc.Fish(slot)), "btn--small"));
                if (CampRules.BuildingFor(d).Length > 0) _detailActions.Add(UiKit.Btn(CampRules.Verb(d), () => Report(Gc.SetUpItem(slot)), "btn--small"));
                if (IsFarmItem(d) && Gc.Session.PlotFor(d.Id, Gc.Session.Player.Position) != null)
                {
                    string verb = d.Garden == null ? "Plant" : d.Garden.Effect == GardenStats.Protect ? "Spray the crop"
                        : d.Garden.Effect == GardenStats.Mulch ? "Mulch the plot" : "Fertilise the plot";
                    _detailActions.Add(UiKit.Btn(verb, () => Report(Gc.UseOnPlot(slot)), "btn--small"));
                }
                if (d.Container != null)
                {
                    IReadOnlyList<ItemStack> inside = BagRules.Contents(st);
                    for (int i = 0; i < inside.Count; i++)
                    {
                        int index = i;
                        _detailActions.Add(UiKit.Btn($"Take out {items.NameOf(inside[i].ItemId)}", () => Report(Gc.Session.TakeOutOfBag(slot, index)), "btn--small"));
                    }
                    if (inside.Count > 1) _detailActions.Add(UiKit.Btn("Empty", () => Report(Gc.Session.EmptyBag(slot)), "btn--small"));
                }
                else
                {
                    // One button per bag in the backpack (the first three), to put this stack in it.
                    int shown = 0;
                    for (int b = 0; b < inv.SlotCount && shown < 3; b++)
                    {
                        if (b == slot || !BagRules.IsBag(items, inv.GetSlot(b))) continue;
                        int bagSlot = b;
                        _detailActions.Add(UiKit.Btn($"Put in {items.NameOf(inv.GetSlot(b).ItemId)}", () => Report(Gc.Session.PutInBag(bagSlot, slot)), "btn--small"));
                        shown++;
                    }
                }
                GearActions(inv, st, d, items, slot);
                _detailActions.Add(UiKit.Btn("Drop 1", () => Report(Gc.Session.DropFromSlot(slot, 1)), "btn--small"));
                _detailActions.Add(UiKit.Btn("Drop stack", () => { Report(Gc.Session.DropFromSlot(slot, 9999)); _selected = -1; }, "btn--small"));
            }
        }

        /// <summary>Recipes whose name, category, product or ingredients contain every word of the search (null: all).</summary>
        private void FilterRecipes()
        {
            string q = (_recipeSearch.value ?? "").Trim().ToLowerInvariant();
            if (q.Length == 0)
            {
                _recipeMatch = null;
                Refresh();
                return;
            }
            string[] words = q.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            ItemCatalog items = Gc.Session.Content.Items;
            _recipeMatch = new HashSet<string>();
            foreach (string id in _recipeRows.Keys)
            {
                RecipeDefinition r = Gc.Session.Content.Recipe(id);
                string text = (r.Name + " " + r.Category + " " + string.Join(" ", r.Outputs.Select(a => items.NameOf(a.ItemId))) + " "
                    + string.Join(" ", r.Inputs.Select(a => items.NameOf(a.ItemId)))).ToLowerInvariant();
                if (words.All(w => text.Contains(w))) _recipeMatch.Add(id);
            }
            Refresh();
        }

        private void RefreshRecipes(Inventory inv)
        {
            ItemCatalog items = Gc.Session.Content.Items;
            // Prefetch a row above and below the visible recipes. Before first layout
            // the next UI refresh will pick up the actual scroll bounds.
            Rect viewport = _recipeList.worldBound;
            if (viewport.height > 0)
            {
                viewport.yMin -= 48;
                viewport.yMax += 48;
            }
            foreach (KeyValuePair<string, RecipeRow> kv in _recipeRows)
            {
                if (_recipeMatch != null && !_recipeMatch.Contains(kv.Key))
                {
                    UiKit.Show(kv.Value.Button, false);
                    continue;
                }
                RecipeDefinition r = Gc.Session.Content.Recipe(kv.Key);
                CraftCheck c = Gc.Session.CheckRecipe(kv.Key);
                bool show = !_onlyCraftable.value || c.CanCraft || kv.Key == _recipe;
                UiKit.Show(kv.Value.Button, show);
                if (!show) continue;
                kv.Value.EnsureIcon(items, viewport);
                string where = r.IsHandRecipe ? "By hand" : CraftingRules.StationName(r.Station);
                bool selected = kv.Key == _recipe;
                if (c.Locked) kv.Value.Set("Locked", "bad", selected, false);
                else if (c.CanCraft) kv.Value.Set(where, "good", selected, true);
                else if (c.StationMissing) kv.Value.Set("Needs " + where, "warn", selected, false);
                else kv.Value.Set(where, null, selected, false);
            }
            if (_recipe != null)
            {
                RecipeDefinition r = Gc.Session.Content.Recipe(_recipe);
                CraftCheck c = Gc.Session.CheckRecipe(_recipe);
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
            List<CraftJob> jobs = Gc.Session.Player.Crafting.Jobs;
            if (jobs.Count != _queueCount)
            {
                _queueCount = jobs.Count;
                _queue.Clear();
                for (int i = 0; i < jobs.Count; i++)
                {
                    int idx = i;
                    RecipeDefinition r = Gc.Session.Content.Recipe(jobs[i].RecipeId);
                    var row = _queue.Put(UiKit.Div("row", "queue-row"));
                    if (r != null) row.Add(UiKit.ItemIcon(OutputOf(r, items), "icon-28"));
                    row.Add(UiKit.Text(r?.Name ?? jobs[i].RecipeId, "grow", "queue-name"));
                    row.Add(UiKit.Btn("Cancel", () => { Report(Gc.Session.CancelCraft(idx)); _queueCount = -1; }, "btn--small"));
                }
                if (jobs.Count == 0) _queue.Add(UiKit.Text("Nothing queued.", "muted"));
            }
        }
    }

    /// <summary>Two-pane transfer between a container (storage, loot, drop) and the backpack.</summary>
    public sealed class ContainerWindow : WindowBase
    {
        private readonly EntityId _inventoryId;
        private readonly ItemSlot[] _containerSlots, _bagSlots;
        private readonly Label _status;
        private readonly System.Action _onTake;

        public ContainerWindow(UiManager ui, GameController gc, EntityId inventoryId, string title, System.Action onTake = null) : base(ui, gc, title)
        {
            _inventoryId = inventoryId;
            _onTake = onTake;
            Inventory inv = gc.Session.World.FindInventory(inventoryId);
            Root.Add(UiKit.Text("Click a stack to move it to the other side (shift-click moves half).", "muted"));
            var body = Root.Put(UiKit.Div("row"));
            body.style.alignItems = Align.FlexStart;
            var left = body.Put(UiKit.Div("col"));
            left.style.width = 600;
            var head = left.Put(UiKit.Div("row"));
            head.Add(UiKit.Text(title, "subtitle"));
            head.Add(UiKit.Btn("Take all", TakeAll, "btn--small", "btn--primary"));
            if (gc.Session.World.Structures.TryGetValue(gc.Session.World.OwnerOf(inventoryId), out Structure piece)
                && Afterfall.Services.GameSession.CanSlide(piece))
            {
                var row = left.Put(UiKit.Div("row"));
                row.Add(UiKit.Text("Empty to move", "muted"));
                row.Add(UiKit.Btn("Slide left", () => Report(Slide(Gc, _inventoryId, 1)), "btn--small"));
                row.Add(UiKit.Btn("Slide right", () => Report(Slide(Gc, _inventoryId, -1)), "btn--small"));
            }
            _containerSlots = Grid(left, inv?.SlotCount ?? 0, 0, (s, e) => Move(_inventoryId, Gc.Session.Player.Inventory.Id, s.Index, e.shiftKey));
            var right = body.Put(UiKit.Div("col"));
            right.style.marginLeft = 24;
            right.style.width = 600;
            right.Add(UiKit.Text("Backpack", "subtitle"));
            _bagSlots = Grid(right, PlayerState.BackpackSlots, PlayerState.HotbarSize, (s, e) => Move(Gc.Session.Player.Inventory.Id, _inventoryId, s.Index, e.shiftKey));
            _status = Root.Put(UiKit.Text("", "muted"));
        }

        internal static OpResult Slide(GameController gc, EntityId inventory, int direction)
        {
            var world = gc.Session.World;
            var owner = world.OwnerOf(inventory);
            var view = gc.Sync.StructureViewOf(owner);
            if (view == null || !world.Structures.TryGetValue(owner, out var fixture))
                return OpResult.Fail("missing", "That furniture is no longer nearby.");
            bool Clear(Vec3 from, Vec3 to)
            {
                var def = view.Def;
                var middle = Vec3.Lerp(from, to, .5f).ToUnity() + Vector3.up * (def.SizeY * .5f);
                var half = new Vector3((def.SizeX + Afterfall.Services.GameSession.SlideMetres) * .5f,
                    def.SizeY * .5f - .06f, def.SizeZ * .5f);
                foreach (var hit in Physics.OverlapBox(middle, half, view.transform.rotation, ~0, QueryTriggerInteraction.Ignore))
                    if (!hit.transform.IsChildOf(view.transform)) return false;
                return true;
            }
            var result = gc.Session.SlideStorage(inventory, direction, Clear);
            if (result.Ok)
            {
                view.transform.position = fixture.Position.ToUnity();
                Physics.SyncTransforms();
                gc.MarkNavDirty(new Rect(fixture.Position.X - 2, fixture.Position.Z - 2, 4, 4));
            }
            return result;
        }

        private void Move(EntityId from, EntityId to, int slot, bool half)
        {
            Inventory src = Gc.Session.World.FindInventory(from);
            if (src == null) return;
            ItemStack st = src.GetSlot(slot);
            if (st.IsEmpty) return;
            OpResult r = Gc.Session.Transfer(from, slot, to, half ? Mathf.Max(1, st.Quantity / 2) : st.Quantity);
            if (!r.Ok || !string.IsNullOrEmpty(r.Message)) Report(r);
            if (r.Ok && from == _inventoryId) _onTake?.Invoke();
            Refresh();
        }

        /// <summary>Takes everything that fits into the backpack (the "Take all" button).</summary>
        public void TakeAll()
        {
            OpResult r = Gc.Session.TakeAll(_inventoryId);
            Report(r);
            if (r.Ok) _onTake?.Invoke();
        }

        public override void Refresh()
        {
            Inventory inv = Gc.Session.World.FindInventory(_inventoryId);
            if (inv == null || !Gc.Session.CanAccess(_inventoryId, out _))
            {
                Ui.CloseWindow();
                return;
            }
            Fill(_containerSlots, inv, Gc.Session.Content.Items);
            Fill(_bagSlots, Gc.Session.Player.Inventory, Gc.Session.Content.Items);
            _status.text = $"Backpack {Gc.Session.CarriedWeight:0.0}/{Gc.Session.CarryMax:0} kg";
        }
    }

    /// <summary>Machine, generator and battery control panel.</summary>
    public sealed class MachineWindow : WindowBase
    {
        private readonly EntityId _id;
        private readonly Label _status, _detail, _power, _stats;
        private readonly Bar _progress;
        private readonly ItemSlot[] _input, _fuel, _output, _bag;
        private readonly VisualElement _recipes;
        private string _recipeShown;
        private readonly Button _toggle;

        public MachineWindow(UiManager ui, GameController gc, EntityId structureId) : base(ui, gc, Title(gc, structureId))
        {
            _id = structureId;
            gc.Session.World.Structures.TryGetValue(structureId, out Structure s);
            BuildingDefinition def = gc.Session.Content.Building(s.DefId);
            Root.Add(UiKit.Text(def.Description, "muted"));
            var statusRow = Root.Put(UiKit.Div("row"));
            _status = statusRow.Put(UiKit.Text("", "subtitle"));
            statusRow.Add(UiKit.Div("spacer"));
            _toggle = statusRow.Put(UiKit.Btn("Switch off", () =>
            {
                // A fire is lit by hand at the fire (the survivor crouches and strikes a match); the rest switch.
                bool light = Gc.Session.World.Structures.TryGetValue(_id, out Structure fs) && fs.Heater != null && !fs.Enabled;
                Report(light ? Gc.LightFire(_id) : Gc.Session.ToggleEnabled(_id));
            }, "btn--small"));
            statusRow.Add(UiKit.Btn("Repair", () => Report(Gc.Session.Repair(_id)), "btn--small"));
            _detail = Root.Put(UiKit.Text("", "wrap"));
            _progress = Root.Put(new Bar(new Color(0.8f, 0.6f, 0.25f)));
            _power = Root.Put(UiKit.Text("", "muted"));
            _stats = Root.Put(UiKit.Text("", "muted"));

            var body = Root.Put(UiKit.Div("row"));
            body.style.alignItems = Align.FlexStart;
            var left = body.Put(UiKit.Div("col"));
            left.style.width = 520;
            if (s.Machine != null)
            {
                left.Add(UiKit.Text("Recipe", "subtitle"));
                _recipes = left.Put(UiKit.Div("col"));
                left.Add(UiKit.Text("Input", "subtitle"));
                _input = Grid(left, s.Machine.Input.SlotCount, 0, (sl, e) => Take(s.Machine.Input, sl.Index));
                if (s.Machine.Fuel != null)
                {
                    ItemCatalog items = gc.Session.Content.Items;
                    left.Add(FuelHeader(items.All.Where(i => i.BurnSeconds > 0).OrderByDescending(i => i.BurnSeconds).Take(3), i => $"{i.BurnSeconds:0} s"));
                    _fuel = Grid(left, s.Machine.Fuel.SlotCount, 0, (sl, e) => Take(s.Machine.Fuel, sl.Index));
                }
                var outHead = left.Put(UiKit.Div("row"));
                outHead.Add(UiKit.Text("Output", "subtitle"));
                outHead.Add(UiKit.Btn("Collect all", () => Report(Gc.Session.TakeAll(s.Machine.Output.Id)), "btn--small", "btn--primary"));
                _output = Grid(left, s.Machine.Output.SlotCount, 0, (sl, e) => Take(s.Machine.Output, sl.Index));
            }
            else if (s.Generator != null)
            {
                ItemCatalog items = gc.Session.Content.Items;
                left.Add(FuelHeader(items.All.Where(i => i.EnergyKJ > 0).OrderByDescending(i => i.EnergyKJ).Take(3), i => $"{i.EnergyKJ:0} kJ"));
                _fuel = Grid(left, s.Generator.Fuel.SlotCount, 0, (sl, e) => Take(s.Generator.Fuel, sl.Index));
            }
            else if (s.Heater != null)
            {
                ItemCatalog items = gc.Session.Content.Items;
                float mult = def.Heater.BurnTimeMultiplier;
                double hour = gc.Session.World.Clock.SecondsPerGameHour;
                left.Add(FuelHeader(items.All.Where(i => i.BurnSeconds > 0 && i.HasTag("fuel")).OrderByDescending(i => i.BurnSeconds).Take(3), i => $"{i.BurnSeconds * mult / hour:0.#} h"));
                _fuel = Grid(left, s.Heater.Fuel.SlotCount, 0, (sl, e) => Take(s.Heater.Fuel, sl.Index));
                if (!string.IsNullOrEmpty(def.CraftingStation))
                    left.Add(UiKit.Btn("Cook over the fire…", () => Gc.Ui.OpenInventory(true), "btn--primary"));
            }
            var right = body.Put(UiKit.Div("col"));
            right.style.marginLeft = 20;
            right.style.width = 600;
            right.Add(UiKit.Text("Backpack — click to load into the machine", "subtitle"));
            _bag = Grid(right, PlayerState.BackpackSlots, PlayerState.HotbarSize, (sl, e) => Load(sl.Index, e.shiftKey));
        }

        private static string Title(GameController gc, EntityId id)
        {
            if (!gc.Session.World.Structures.TryGetValue(id, out Structure s)) return "Machine";
            // A brazier or a stove set down from the backpack is named for itself.
            return string.IsNullOrEmpty(s.SourceItem) ? gc.Session.Content.Building(s.DefId).Name : gc.Session.Content.Items.NameOf(s.SourceItem);
        }

        /// <summary>"Fuel" with the accepted fuels as icon chips and how long or how much each one gives.</summary>
        private static VisualElement FuelHeader(IEnumerable<ItemDefinition> fuels, System.Func<ItemDefinition, string> value)
        {
            var row = UiKit.Div("row", "fuel-head");
            row.Add(UiKit.Text("Fuel", "subtitle"));
            foreach (ItemDefinition f in fuels) row.Put(new ItemChip("icon-28")).Set(f, $"{f.Name} {value(f)}");
            return row;
        }

        private void Take(Inventory from, int slot)
        {
            ItemStack st = from.GetSlot(slot);
            if (st.IsEmpty) return;
            Report(Gc.Session.Transfer(from.Id, slot, Gc.Session.Player.Inventory.Id, st.Quantity));
            Refresh();
        }

        private void Load(int slot, bool half)
        {
            if (!Gc.Session.World.Structures.TryGetValue(_id, out Structure s)) return;
            Inventory bag = Gc.Session.Player.Inventory;
            ItemStack st = bag.GetSlot(slot);
            if (st.IsEmpty) return;
            int qty = half ? Mathf.Max(1, st.Quantity / 2) : st.Quantity;
            Inventory target = null;
            if (s.Machine != null)
            {
                RecipeDefinition r = Gc.Session.Content.Recipe(s.Machine.RecipeId);
                bool isInput = s.Machine.Input.Accepts(st.ItemId) && (r == null || r.Inputs.Any(a => a.ItemId == st.ItemId));
                if (isInput) target = s.Machine.Input;
                else if (s.Machine.Fuel != null && s.Machine.Fuel.Accepts(st.ItemId)) target = s.Machine.Fuel;
                else if (s.Machine.Input.Accepts(st.ItemId)) target = s.Machine.Input;
            }
            else if (s.Generator != null) target = s.Generator.Fuel;
            else if (s.Heater != null) target = s.Heater.Fuel;
            if (target == null)
            {
                Gc.Toast($"{Name(st.ItemId)} is not used by this machine.", Severity.Warning);
                return;
            }
            Report(Gc.Session.Transfer(bag.Id, slot, target.Id, qty));
            Refresh();
        }

        public override void Refresh()
        {
            if (!Gc.Session.World.Structures.TryGetValue(_id, out Structure s))
            {
                Ui.CloseWindow();
                return;
            }
            float dist = Vector3.Distance(Gc.Player.transform.position, s.Position.ToUnity());
            if (dist > GameSessionRange(s))
            {
                Ui.CloseWindow();
                return;
            }
            BuildingDefinition def = Gc.Session.Content.Building(s.DefId);
            ItemCatalog items = Gc.Session.Content.Items;
            _toggle.text = s.Heater != null ? (s.Enabled ? "Put out" : "Light") : s.Enabled ? "Switch off" : "Switch on";
            if (s.Machine != null)
            {
                MachineState m = s.Machine;
                _status.text = $"Status: {UiKit.Describe(m.Status)}";
                _detail.text = m.StatusDetail;
                UiKit.SetClass(_detail, "bad", m.Status != MachineStatus.Working && m.Status != MachineStatus.Idle);
                RecipeDefinition r = Gc.Session.Content.Recipe(m.RecipeId);
                _progress.Set(r == null ? 0f : m.Progress / r.Duration, r == null ? "No recipe" : $"{r.Name} — {m.Progress:0.0}/{r.Duration:0.#}s");
                string fuel = m.Fuel != null ? $" · fire burns {m.FuelBurnRemaining:0}s more" : "";
                _power.text = def.Machine.PowerWatts > 0 ? $"Needs {UiKit.Watts(def.Machine.PowerWatts)} while working · {(s.Power == null ? "not connected" : s.Power.Powered ? "powered" : s.Power.Reason)}{fuel}" : $"Burns fuel while working{fuel}";
                double perMin = r != null ? 60.0 / r.Duration : 0;
                _stats.text = $"Cycles completed: {m.CompletedCycles}" + (r != null ? $" · max rate {perMin:0.#} cycles/min" : "") + (def.Machine.AutoTransferRange > 0 ? $" · pulls inputs from / pushes outputs to storage crates within {def.Machine.AutoTransferRange:0.#} m" : "");
                Fill(_input, m.Input, items);
                if (_fuel != null) Fill(_fuel, m.Fuel, items);
                Fill(_output, m.Output, items);
                if (_recipeShown != m.RecipeId + Gc.Session.World.Tech.Unlocked.Count)
                {
                    _recipeShown = m.RecipeId + Gc.Session.World.Tech.Unlocked.Count;
                    _recipes.Clear();
                    foreach (RecipeDefinition rr in Gc.Session.Content.RecipesForStation(def.Machine.Station))
                    {
                        RecipeDefinition rec = rr;
                        bool unlocked = Gc.Session.World.Tech.IsUnlocked(rr.RequiredTech);
                        Button b = UiKit.Btn("", () => { Report(Gc.Session.SetMachineRecipe(_id, rec.Id)); _recipeShown = null; }, "btn--small", "btn--list", "recipe-row");
                        b.Add(UiKit.ItemIcon(OutputOf(rr, items), "icon-32"));
                        var col = b.Put(UiKit.Div("col", "grow"));
                        col.pickingMode = PickingMode.Ignore;
                        col.style.marginLeft = 6;
                        col.Add(UiKit.Text(rr.Name, "recipe-title"));
                        if (unlocked) col.Add(Formula(rr, items));
                        else col.Add(UiKit.Text("Locked — " + Gc.Session.Tech.DescribeRequirements(rr.RequiredTech), "recipe-tag", "bad"));
                        b.Add(UiKit.Text($"{rr.Duration:0.#} s", "recipe-tag"));
                        foreach (VisualElement e in col.Children()) e.pickingMode = PickingMode.Ignore;
                        if (m.RecipeId == rr.Id) b.AddToClassList("btn--selected");
                        if (!unlocked) b.AddToClassList("btn--disabled");
                        _recipes.Add(b);
                    }
                }
            }
            else if (s.Generator != null)
            {
                GeneratorState g = s.Generator;
                _status.text = g.Running ? "Status: Running" : "Status: Stopped";
                _detail.text = g.Status;
                UiKit.SetClass(_detail, "bad", !g.Running);
                double unit = 0;
                for (int i = 0; i < g.Fuel.SlotCount; i++)
                {
                    ItemStack st = g.Fuel.GetSlot(i);
                    if (!st.IsEmpty) unit += items.Get(st.ItemId).EnergyKJ * st.Quantity;
                }
                _progress.Set(Mathf.Clamp01((float)(g.BufferJoules / 600000.0)), $"Burner {g.BufferJoules / 1000:0} kJ · stock {unit:0} kJ");
                PowerNetworkInfo net = Gc.Session.Power.NetworkOf(s.Id);
                _power.text = net == null ? "Not connected." : $"Grid {net.Id}: output {UiKit.Watts(g.OutputWatts)} of {UiKit.Watts(def.Generator.CapacityWatts)} · demand {UiKit.Watts(net.DemandWatts)} · {net.Status}";
                double seconds = g.OutputWatts > 1f ? (g.BufferJoules + unit * 1000) / g.OutputWatts : 0;
                _stats.text = g.OutputWatts > 1f ? $"Fuel lasts about {seconds / 60:0.#} min at the current load. Generators are loud — the infected hear them." : "Idle generators burn no fuel.";
                Fill(_fuel, g.Fuel, items);
            }
            else if (s.Heater != null)
            {
                HeaterState h = s.Heater;
                _status.text = h.Lit ? "Status: Burning" : s.Enabled ? "Status: Out of fuel" : "Status: Put out";
                _detail.text = h.Status;
                UiKit.SetClass(_detail, "bad", !h.Lit);
                float left = Gc.Session.Heaters.FuelSecondsLeft(h, def.Heater);
                double hour = Gc.Session.World.Clock.SecondsPerGameHour;
                _progress.Set(Mathf.Clamp01(left / (float)(hour * 4)), $"About {left / hour:0.#} game hours of fire left");
                ClimateReading here = Gc.Session.ClimateAt(Gc.Session.Player.Position);
                WeatherReadout weather = Gc.Session.WeatherNow;
                _power.text = $"Warms everyone within {def.Heater.Radius:0} m by up to {def.Heater.WarmthC:0} °C · lights the night{(string.IsNullOrEmpty(def.CraftingStation) ? "" : " · cooks food while it burns")}";
                _stats.text = $"You feel {here.TemperatureC:0} °C here (outdoors {weather.OutdoorC:0} °C){(here.Sheltered ? " · sheltered" : "")}. Colonists keep a lit fire fed from storage.";
                Fill(_fuel, h.Fuel, items);
            }
            else if (s.Battery != null)
            {
                _status.text = "Battery bank";
                double cap = def.Battery.CapacityKJ * 1000.0;
                _progress.Set((float)(s.Battery.StoredJoules / cap), $"{s.Battery.StoredJoules / 1000:0}/{def.Battery.CapacityKJ:0} kJ");
                _detail.text = s.Battery.FlowWatts > 1 ? $"Charging at {UiKit.Watts(s.Battery.FlowWatts)}" : s.Battery.FlowWatts < -1 ? $"Discharging at {UiKit.Watts(-s.Battery.FlowWatts)}" : "Idle";
                _power.text = $"Grid {s.Power?.NetworkId}";
                _stats.text = "";
            }
            Fill(_bag, Gc.Session.Player.Inventory, items);
        }

        private float GameSessionRange(Structure s) => Afterfall.Services.GameSession.ContainerAccessRange + Gc.Session.FootprintRadius(s) + 0.5f;
    }

    /// <summary>Construction menu: categories, costs, technology locks.</summary>
    public sealed class BuildMenuWindow : WindowBase
    {
        private readonly VisualElement _list;
        private BuildingCategory? _filter;
        private readonly Label _info;

        public BuildMenuWindow(UiManager ui, GameController gc) : base(ui, gc, "Construction")
        {
            Root.Add(UiKit.Text(gc.Input.Hint("Pick a blueprint. Blueprints can be placed without materials; deliver materials and hold E to build. Unlock more by discovering knowledge and building infrastructure."), "muted"));
            var tabs = Root.Put(UiKit.Div("row"));
            tabs.Add(UiKit.Btn("All", () => { _filter = null; Rebuild(); }, "btn--small"));
            foreach (BuildingCategory c in new[] { BuildingCategory.Structure, BuildingCategory.Storage, BuildingCategory.Crafting, BuildingCategory.Industry, BuildingCategory.Power, BuildingCategory.Lighting, BuildingCategory.Defense, BuildingCategory.Furniture, BuildingCategory.Farming })
            {
                BuildingCategory cc = c;
                tabs.Add(UiKit.Btn(c.ToString(), () => { _filter = cc; Rebuild(); }, "btn--small"));
            }
            var scroll = Root.Put(new ScrollView());
            scroll.style.flexGrow = 1;
            _list = scroll;
            _info = Root.Put(UiKit.Text("", "muted"));
            Rebuild();
        }

        private void Rebuild()
        {
            _list.Clear();
            Inventory bag = Gc.Session.Player.Inventory;
            foreach (BuildingDefinition d in Gc.Session.Content.Buildings.Values.Where(b => b.Buildable).OrderBy(b => b.Category).ThenBy(b => b.Name))
            {
                if (_filter.HasValue && d.Category != _filter.Value) continue;
                BuildingDefinition def = d;
                bool unlocked = Gc.Session.World.Tech.IsUnlocked(d.RequiredTech);
                var row = _list.Put(UiKit.Div("list-item"));
                var col = row.Put(UiKit.Div("col", "grow"));
                col.Add(UiKit.Text($"{d.Name}  [{d.Category}]", "subtitle"));
                col.Add(UiKit.Text(d.Description, "muted"));
                if (unlocked)
                {
                    // Cost as icon chips; each one green when the backpack already holds enough.
                    var cost = col.Put(UiKit.Div("formula", "cost-row"));
                    cost.Add(UiKit.Text(d.Cost.Count > 0 ? "Cost" : "Free", "muted", "cost-label"));
                    foreach (ItemAmount a in d.Cost)
                    {
                        int have = bag.Count(a.ItemId);
                        cost.Put(new ItemChip("icon-28")).Set(Def(a.ItemId), $"{Name(a.ItemId)} {Mathf.Min(have, a.Quantity)}/{a.Quantity}", have >= a.Quantity ? "good" : "warn");
                    }
                }
                else
                {
                    var locked = col.Put(UiKit.Div("row"));
                    locked.Add(UiKit.GlyphIcon("lock", "icon-20"));
                    locked.Add(UiKit.Text(Gc.Session.Tech.DescribeRequirements(d.RequiredTech), "bad", "grow"));
                }
                Button b = row.Put(UiKit.Btn(unlocked ? "Place" : "Locked", () =>
                {
                    if (!Gc.Session.World.Tech.IsUnlocked(def.RequiredTech))
                    {
                        Gc.Toast(Gc.Session.Tech.DescribeRequirements(def.RequiredTech), Severity.Warning);
                        return;
                    }
                    Ui.CloseWindow();
                    Gc.Build.Begin(def);
                }, unlocked ? "btn--primary" : "btn--disabled"));
                b.style.width = 110;
            }
        }

        public override void Refresh()
        {
            _info.text = Gc.Input.Hint("Tip: in the strategic view (Tab) you can plan blueprints anywhere you have explored.");
        }
    }
}
