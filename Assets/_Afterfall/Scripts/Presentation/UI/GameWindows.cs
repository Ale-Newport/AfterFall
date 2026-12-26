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
using Afterfall.Services;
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

        /// <param name="fit">
        /// The class with the width of a window that is as large as what it shows ("window--two" and the like, Afterfall.uss); null
        /// for one that fills the middle of the screen.
        /// </param>
        protected WindowBase(UiManager ui, GameController gc, string title, string fit = null)
        {
            Ui = ui;
            Gc = gc;
            Root = fit == null ? UiKit.Div("window", "window-center") : UiKit.Div("window", "window--fit", fit);
            _head = Root.Put(UiKit.Div("row", "window-head"));
            _head.Add(UiKit.Text(title, "title"));
            HeadRoom = _head.Put(UiKit.Div("spacer", "window-head-room"));
            _head.Add(UiKit.Btn(ui.App.Input.Hint("Close (Esc)"), () => Ui.CloseWindow(), "btn--small", "window-close"));
        }

        private readonly VisualElement _head;

        public VisualElement Root { get; }

        /// <summary>Between the title and the buttons, for what comes and goes: it takes no room from the rest.</summary>
        protected VisualElement HeadRoom { get; }

        /// <summary>Where this window describes the item under the pointer; null when that is written beside the pointer.</summary>
        internal ItemNote Note { get; private set; }

        /// <summary>A button beside the one that closes the window, for what concerns the whole of the thing it shows.</summary>
        protected Button HeadTool(string text, System.Action onClick)
        {
            Button b = UiKit.Btn(text, onClick, "btn--small", "window-tool");
            _head.Insert(_head.childCount - 1, b);
            return b;
        }

        /// <summary>The note at the foot; <paramref name="hint"/> is what it says while no item is looked at.</summary>
        protected void AddNote(string hint, VisualElement under = null) => (under ?? Root).Add(Note = new ItemNote(Gc.Input.Hint(hint)));

        /// <summary>Slots under a heading, eight to a row, with room for a word and buttons beside the heading.</summary>
        protected sealed class SlotPane
        {
            public VisualElement Root, Head;
            public Label Facts;
            public ItemSlot[] Slots;
        }

        protected static SlotPane Pane(VisualElement parent, string title, int slots, int hotbar, System.Action<ItemSlot, PointerDownEvent> onClick)
        {
            var pane = new SlotPane { Root = parent.Put(UiKit.Div("col", "pane")) };
            pane.Head = pane.Root.Put(UiKit.Div("row", "pane-head"));
            pane.Head.Add(UiKit.Text(title, "subtitle"));
            pane.Facts = pane.Head.Put(UiKit.Text("", "muted", "pane-facts"));
            var list = pane.Root.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            pane.Slots = Grid(list, slots, hotbar, onClick);
            return pane;
        }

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

        /// <summary>The output item of a recipe (its first output), for the recipe's icon.</summary>
        internal static ItemDefinition OutputOf(RecipeDefinition r, ItemCatalog items) =>
            r.Outputs.Count > 0 && items.TryGet(r.Outputs[0].ItemId, out ItemDefinition d) ? d : null;
    }

    /// <summary>Backpack, item details and crafting.</summary>
    public sealed partial class InventoryWindow : WindowBase
    {
        private readonly ItemSlot[] _slots;
        private readonly Label _weight, _detailTitle, _detailText;
        private readonly VisualElement _detailIcon, _detailActions, _queue;
        private readonly VisualElement _recipeIcon, _ingredients;
        private readonly Label _recipeName, _recipeMeta, _recipeStatus, _recipeTools;
        private readonly HashSet<string> _recipesTake = new HashSet<string>();
        private readonly SortedSet<string> _craftActions = new SortedSet<string>(System.StringComparer.Ordinal);
        private readonly List<ItemChip> _ingredientChips = new List<ItemChip>();
        private readonly Button _craftButton;
        private int _selected = -1;
        private string _detailShown;
        private int _queueCount = -1;
        private readonly Label _wornInfo;
        private readonly VisualElement _wornList;
        private string _wornShown;
        private readonly Label _woundsInfo;
        private readonly Label _lockInfo;
        private readonly VisualElement _lockRow;
        private string _lockShown;

        public InventoryWindow(UiManager ui, GameController gc, bool craftingFocus) : base(ui, gc, "Inventory & Crafting")
        {
            ItemCatalog items = gc.Session.Content.Items;
            var body = Root.Put(UiKit.Div("window-body", "grow"));
            VisualElement left = body.Put(UiKit.Div("col", "inventory-side"));
            HeadTool($"Character ({gc.Input.Name(gc.Input.Character)})", () => Ui.ToggleCharacter());
            var bagHead = left.Put(UiKit.Div("row", "pane-head"));
            bagHead.Add(UiKit.Text("Your backpack", "subtitle"));
            _weight = bagHead.Put(UiKit.Text("", "muted", "pane-facts"));
            _slots = Grid(left, PlayerState.BackpackSlots, PlayerState.HotbarSize, OnSlot);
            AddNote("Click to select · click another slot to move · right-click to use/equip · shift-click to split · first row = hotbar", left);
            // What is worn: click one to take it off (right-click clothing in the backpack to put it on).
            // The rest scrolls: a full bag, many wounds and a long description together are taller than the window.
            left = left.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            left.AddToClassList("inventory-rest");
            _wornInfo = left.Put(UiKit.Text("", "muted"));
            _wornList = left.Put(UiKit.Div("row", "wrap-row"));
            BuildBag(left);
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

            var right = body.Put(UiKit.Div("col", "grow", "crafting"));
            var craftHead = right.Put(UiKit.Div("row", "pane-head"));
            craftHead.Add(UiKit.Text("Crafting", "subtitle"));
            craftHead.Add(UiKit.Text(craftingFocus ? "You are at a crafting station: its recipes are available here." : "Some recipes need their station nearby.", "muted", "pane-facts"));
            BuildRecipeList(right);
            foreach (RecipeDefinition r in gc.Session.Content.Recipes.Values)
                if (r.NeedsTools)
                    foreach (string req in r.Tools) _craftActions.UnionWith(ToolActions.Alternatives(req));
            foreach (RecipeEntry e in _book.All)
                foreach (ItemAmount a in e.Recipe.Inputs) _recipesTake.Add(a.ItemId);

            // Where the interface scale leaves little room the list and the recipe share it, and each scrolls.
            var chosen = right.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            chosen.AddToClassList("recipe-chosen");
            var panel = chosen.Put(UiKit.Div("recipe-panel"));
            var head = panel.Put(UiKit.Div("row"));
            _recipeIcon = head.Put(UiKit.ItemIcon(null, "icon-64"));
            var headText = head.Put(UiKit.Div("col", "grow"));
            headText.style.marginLeft = 8;
            _recipeName = headText.Put(UiKit.Text("Select a recipe.", "subtitle"));
            _recipeMeta = headText.Put(UiKit.Text("", "muted"));
            _favourite = head.Put(UiKit.Btn("☆ Favourite", () =>
            {
                if (_recipe != null) Favour(_recipe);
            }, "btn--small"));
            _ingredients = panel.Put(UiKit.Div("formula"));
            _recipeTools = panel.Put(UiKit.Text("", "wrap"));
            _recipeStatus = panel.Put(UiKit.Text("", "wrap"));
            _craftButton = right.Put(UiKit.Btn("Craft", () =>
            {
                if (_recipe != null) Report(Gc.Session.Craft(_recipe));
            }, "btn--primary", "btn--disabled"));
            chosen.Add(UiKit.Text("Queue", "subtitle"));
            _queue = chosen.Put(UiKit.Div("col"));
        }

        /// <summary>Searches the recipe list for <paramref name="search"/> and selects <paramref name="recipeId"/> (the scripted tour).</summary>
        internal void ShowRecipe(string recipeId, string search)
        {
            _recipeSearch.SetValueWithoutNotify(search ?? "");
            Search(search);
            _recipe = recipeId;
            Reselect();
            int at = _shownRecipes.FindIndex(e => e.Recipe.Id == recipeId);
            if (at >= 0) _recipeList.ScrollToItem(at);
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
            LootPane.Weigh(Gc, _weight);
            RefreshWorn(items);
            RefreshBag(items);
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
                if (RadioRules.IsOn(st)) _detailActions.Add(UiKit.Btn("Next station", () => Report(Gc.TuneCarriedRadio()), "btn--small"));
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
            var lines = new List<string> { Gc.Input.Hint(d.Description), $"Category: {d.Category} · {d.Weight:0.##} kg each" };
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
            if (d.Wear != null && d.Wear.Carry > 0f) lines.Add($"Worn on the back: carry {d.Wear.Carry:0.#} kg more" + (d.Wear.Mobility < 1f ? $" · {(1f - d.Wear.Mobility) * 100f:0} % slower" : ""));
            else if (d.Wear != null)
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
            string bagKey = BagKey(inv, st, items) + Gc.Session.WornBag.ItemId + GearKey(inv, st, d, items) + FarmKey(d) + SharpenKey(inv, _selected, d) + WoundKey(d) + LockKey(d, _selected);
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
                    if (!Gc.Session.WornBag.IsEmpty)
                        _detailActions.Add(UiKit.Btn($"Put in {items.NameOf(Gc.Session.WornBag.ItemId)} on your back", () => Report(Gc.Session.PutInWornBag(slot)), "btn--small"));
                }
                GearActions(inv, st, d, items, slot);
                string used = st.ItemId;
                if (_recipesTake.Contains(used) || (d.Tool != null && _craftActions.Any(d.Tool.Can))) _detailActions.Add(UiKit.Btn("Recipes with this", () => ShowUses(used), "btn--small"));
                _detailActions.Add(UiKit.Btn("Drop 1", () => Report(Gc.Session.DropFromSlot(slot, 1)), "btn--small"));
                _detailActions.Add(UiKit.Btn("Drop stack", () => { Report(Gc.Session.DropFromSlot(slot, 9999)); _selected = -1; }, "btn--small"));
            }
        }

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
            var tabs = Root.Put(UiKit.Div("row", "wrap-row"));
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
                col.Add(UiKit.Text(Gc.Input.Hint(d.Description), "muted"));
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
