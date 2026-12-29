using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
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
    /// <summary>
    /// A machine, a fire, a generator or a battery. A machine shows its recipes on the left (<see cref="BuildRecipes"/>) and beside
    /// them, on one grid of slots, what it is doing: what goes in, what comes out, the fuel and the backpack it is loaded from.
    /// </summary>
    public sealed partial class MachineWindow : WindowBase
    {
        private readonly EntityId _id;
        private readonly Label _status, _facts, _carried;
        private readonly Bar _progress;
        private readonly ItemSlot[] _input, _fuel, _output, _bag, _onBack;
        private readonly Label _onBackHead;
        private int _onBackShown = -1;
        private readonly Button _toggle, _repair, _cook, _collect;
        private Label _burns;

        public MachineWindow(UiManager ui, GameController gc, EntityId structureId) : base(ui, gc, Title(gc, structureId), WidthOf(gc, structureId))
        {
            _id = structureId;
            gc.Session.World.Structures.TryGetValue(structureId, out Structure s);
            BuildingDefinition def = gc.Session.Content.Building(s.DefId);
            ItemCatalog items = gc.Session.Content.Items;
            if (s.Battery == null)
                _toggle = HeadTool("Switch off", () =>
                {
                    // A fire is lit by hand at the fire (the survivor crouches and strikes a match); the rest switch.
                    bool light = Gc.Session.World.Structures.TryGetValue(_id, out Structure fs) && fs.Heater != null && !fs.Enabled;
                    Report(light ? Gc.LightFire(_id) : Gc.Session.ToggleEnabled(_id));
                });
            _repair = HeadTool("Repair", () => Report(Gc.Session.Repair(_id)));

            VisualElement body = Root.Put(UiKit.Div("window-body"));
            if (s.Machine != null) _facts = BuildRecipes(body);
            var work = body.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            work.AddToClassList("pane");
            if (s.Machine != null) BuildNow(work);
            _status = work.Put(UiKit.Text("", "machine-status"));
            _progress = work.Put(new Bar(new Color(0.8f, 0.6f, 0.25f)));
            _progress.AddToClassList("pane-wide");
            if (s.Machine == null) _facts = work.Put(UiKit.Text("", "muted", "machine-facts"));

            if (s.Machine != null)
            {
                var flow = work.Put(UiKit.Div("machine-flow", "pane-wide"));
                var goesIn = flow.Put(UiKit.Div("col", "machine-half"));
                goesIn.Put(UiKit.Div("row", "pane-head")).Add(UiKit.Text("Goes in", "subtitle"));
                _input = Grid(goesIn, s.Machine.Input.SlotCount, 0, (sl, e) => Take(s.Machine.Input, sl.Index));
                var comesOut = flow.Put(UiKit.Div("col", "machine-half"));
                var outHead = comesOut.Put(UiKit.Div("row", "pane-head"));
                outHead.Add(UiKit.Text("Comes out", "subtitle"));
                outHead.Add(UiKit.Div("spacer"));
                _collect = outHead.Put(UiKit.Btn("Collect all", () => Report(Gc.Session.TakeAll(s.Machine.Output.Id)), "btn--small", "btn--primary"));
                _output = Grid(comesOut, s.Machine.Output.SlotCount, 0, (sl, e) => Take(s.Machine.Output, sl.Index));
                if (s.Machine.Fuel != null)
                    _fuel = Fuels(work, s.Machine.Fuel, items.All.Where(i => i.BurnSeconds > 0).OrderByDescending(i => i.BurnSeconds).Take(3), i => $"{i.BurnSeconds:0} s");
            }
            else if (s.Generator != null)
                _fuel = Fuels(work, s.Generator.Fuel, items.All.Where(i => i.EnergyKJ > 0).OrderByDescending(i => i.EnergyKJ).Take(3), i => $"{i.EnergyKJ:0} kJ");
            else if (s.Heater != null)
            {
                float mult = def.Heater.BurnTimeMultiplier;
                double hour = gc.Session.World.Clock.SecondsPerGameHour;
                _fuel = Fuels(work, s.Heater.Fuel, items.All.Where(i => i.BurnSeconds > 0 && i.HasTag("fuel")).OrderByDescending(i => i.BurnSeconds).Take(3), i => FuelWords.GameHours(i.BurnSeconds * mult / hour));
                if (!string.IsNullOrEmpty(def.CraftingStation))
                    _cook = work.Put(UiKit.Btn("", () => Gc.Ui.OpenInventory(), "btn--primary"));
            }
            if (s.Battery != null) return;
            var bagHead = work.Put(UiKit.Div("row", "pane-head"));
            bagHead.Add(UiKit.Text("Your backpack", "subtitle"));
            _carried = bagHead.Put(UiKit.Text("", "muted", "pane-facts"));
            _bag = Grid(work, PlayerState.BackpackSlots, PlayerState.HotbarSize, (sl, e) => Load(sl.Index, e.shiftKey));
            _onBackHead = work.Put(UiKit.Text("", "subtitle"));
            _onBack = Grid(work, PlayerState.HotbarSize * 4, 0, (sl, e) => Load(Gc.Session.Player.Inventory.SlotCount + sl.Index, e.shiftKey));
            AddNote(s.Machine != null ? "Click a stack you carry to load it, or one in the machine to take it out; shift-click loads half of it."
                : "Click a stack you carry to put it in, or the fuel to take it out; shift-click puts in half of it.");
        }

        private static string Title(GameController gc, EntityId id)
        {
            if (!gc.Session.World.Structures.TryGetValue(id, out Structure s)) return "Machine";
            // A brazier or a stove set down from the backpack is named for itself.
            return string.IsNullOrEmpty(s.SourceItem) ? gc.Session.Content.Building(s.DefId).Name : gc.Session.Content.Items.NameOf(s.SourceItem);
        }

        private static string WidthOf(GameController gc, EntityId id) =>
            gc.Session.World.Structures.TryGetValue(id, out Structure s) && s.Machine != null ? "window--machine" : "window--one";

        /// <summary>The fuel slots, and beside them how long it lasts and what burns how long.</summary>
        private ItemSlot[] Fuels(VisualElement parent, Inventory fuel, IEnumerable<ItemDefinition> best, System.Func<ItemDefinition, string> value)
        {
            parent.Put(UiKit.Div("row", "pane-head")).Add(UiKit.Text("Fuel", "subtitle"));
            var row = parent.Put(UiKit.Div("row", "machine-fuels"));
            ItemSlot[] slots = Grid(row, fuel.SlotCount, 0, (sl, e) => Take(fuel, sl.Index));
            var beside = row.Put(UiKit.Div("col", "machine-fuel"));
            _burns = beside.Put(UiKit.Text(""));
            var chips = beside.Put(UiKit.Div("row", "wrap-row"));
            foreach (ItemDefinition f in best) chips.Put(new ItemChip("icon-24")).Set(f, $"{f.Name} {value(f)}");
            return slots;
        }

        internal override SlotAction SlotDoes(ItemSlot slot) =>
            _bag != null && (System.Array.IndexOf(_bag, slot) >= 0 || System.Array.IndexOf(_onBack, slot) >= 0) ? SlotAction.PutIn : SlotAction.TakeOut;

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
            bool worn = s.Health < def.MaxHealth;
            _repair.text = worn ? "Repair" : "No repair needed";
            _repair.SetEnabled(worn);
            if (_toggle != null) _toggle.text = s.Heater != null ? (s.Enabled ? "Put out" : "Light") : s.Enabled ? "Switch off" : "Switch on";
            if (s.Machine != null) RefreshMachine(s, def, items);
            else if (s.Generator != null) RefreshGenerator(s, def, items);
            else if (s.Heater != null) RefreshFire(s, def, items);
            else if (s.Battery != null) RefreshBattery(s, def);
            if (_bag == null) return;
            Fill(_bag, Gc.Session.Player.Inventory, items);
            RefreshOnBack(Gc.Session.Player.Inventory, items);
            LootPane.Weigh(Gc, _carried);
        }

        /// <summary>What the worn bag holds goes in from there: it is at hand like the backpack.</summary>
        private void RefreshOnBack(Inventory bag, ItemCatalog items)
        {
            int inside = bag.SlotsAtHand - bag.SlotCount;
            if (inside != _onBackShown)
            {
                _onBackShown = inside;
                UiKit.Show(_onBackHead, inside > 0);
                UiKit.Show(_onBack[0].parent, inside > 0);
                for (int i = 0; i < _onBack.Length; i++) UiKit.Show(_onBack[i], i < inside);
            }
            if (inside == 0) return;
            _onBackHead.text = $"In the {Name(Gc.Session.WornBag.ItemId)} on your back";
            for (int i = 0; i < _onBack.Length && i < inside; i++) _onBack[i].Set(bag.GetSlot(bag.SlotCount + i), items);
        }

        private void Say(string status, string tone)
        {
            _status.text = status;
            UiKit.SetTone(_status, tone);
        }

        private void RefreshMachine(Structure s, BuildingDefinition def, ItemCatalog items)
        {
            MachineState m = s.Machine;
            RecipeDefinition r = Gc.Session.Content.Recipe(m.RecipeId);
            bool working = m.Status == MachineStatus.Working;
            // At work the bar says how far it is, and without a recipe the line above has said so.
            Say(m.Status == MachineStatus.RecipeNotConfigured ? "" : working ? "Working" : string.IsNullOrEmpty(m.StatusDetail) ? UiKit.Describe(m.Status) : m.StatusDetail,
                working ? "good" : m.Status == MachineStatus.Idle ? null : m.Status == MachineStatus.Damaged || m.Status == MachineStatus.MissingPower ? "bad" : "warn");
            _progress.Set(r == null ? 0f : m.Progress / r.Duration, r == null ? "" : $"{m.Progress:0.0} of {r.Duration:0.#} s");
            // The description of most machines says how much power they take, and the line of state when it is not there.
            string watts = UiKit.Watts(def.Machine.PowerWatts);
            string power = def.Machine.PowerWatts <= 0f ? ""
                : (def.Description.Contains(watts.Replace('\u00A0', ' ')) ? "" : $"Needs {watts} while it works. ") + (s.Power != null && s.Power.Powered ? "It has power. " : "");
            string crates = def.Machine.AutoTransferRange > 0 ? $"Takes what it needs from storage crates within {def.Machine.AutoTransferRange:0.#} m and puts its products there." : "";
            _facts.text = $"{Gc.Input.Hint(def.Description)}\n{power}{crates}";
            if (_burns != null) _burns.text = FuelWords.Furnace(m.FuelBurnRemaining, Loaded(m.Fuel, items));
            Fill(_input, m.Input, items);
            if (_fuel != null) Fill(_fuel, m.Fuel, items);
            Fill(_output, m.Output, items);
            _collect.SetEnabled(!m.Output.IsEmpty);
            RefreshNow(m, r, items);
            RefreshRecipes(m);
        }

        /// <summary>Seconds that what lies in the fuel slots burns.</summary>
        private static float Loaded(Inventory fuel, ItemCatalog items)
        {
            float seconds = 0f;
            for (int i = 0; i < fuel.SlotCount; i++)
            {
                ItemStack st = fuel.GetSlot(i);
                if (!st.IsEmpty) seconds += items.Get(st.ItemId).BurnSeconds * st.Quantity;
            }
            return seconds;
        }

        private void RefreshGenerator(Structure s, BuildingDefinition def, ItemCatalog items)
        {
            GeneratorState g = s.Generator;
            Say(string.IsNullOrEmpty(g.Status) ? g.Running ? "Running" : "Stopped" : g.Status, g.Running ? "good" : "warn");
            double unit = 0;
            for (int i = 0; i < g.Fuel.SlotCount; i++)
            {
                ItemStack st = g.Fuel.GetSlot(i);
                if (!st.IsEmpty) unit += items.Get(st.ItemId).EnergyKJ * st.Quantity;
            }
            _progress.Set(Mathf.Clamp01((float)(g.BufferJoules / 600000.0)), $"In the burner {g.BufferJoules / 1000:0} kJ");
            PowerNetworkInfo net = Gc.Session.Power.NetworkOf(s.Id);
            string grid = net == null ? "Not connected to anything." : $"Grid {net.Id} needs {UiKit.Watts(net.DemandWatts)}{(net.RunningGenerators == 1 && g.OutputWatts > net.DemandWatts + 1f ? "; the rest charges its batteries" : "")}. {net.Status}.";
            double seconds = g.OutputWatts > 1f ? (g.BufferJoules + unit * 1000) / g.OutputWatts : 0;
            _facts.text = grid + "\nThe infected hear a generator. " + (g.OutputWatts > 1f ? "" : "It burns nothing while nobody needs its power.");
            _burns.text = g.OutputWatts > 1f ? $"Lasts about {seconds / 60:0.#} min at this load" : unit > 0 ? $"{unit:0} kJ ready to burn" : "Nothing to burn";
            Fill(_fuel, g.Fuel, items);
        }

        private void RefreshFire(Structure s, BuildingDefinition def, ItemCatalog items)
        {
            HeaterState h = s.Heater;
            Say(h.Lit ? "Burning" : string.IsNullOrEmpty(h.Status) ? s.Enabled ? "Out of fuel" : "Put out" : h.Status, h.Lit ? "good" : "warn");
            float left = Gc.Session.Heaters.FuelSecondsLeft(h, def.Heater);
            double hour = Gc.Session.World.Clock.SecondsPerGameHour;
            _progress.Set(Mathf.Clamp01(left / (float)(hour * 4)), h.Lit ? $"About {FuelWords.GameHours(left / hour)} of fire left" : left > 0f ? $"Fuel for about {FuelWords.GameHours(left / hour)}" : "");
            ClimateReading here = Gc.Session.ClimateAt(Gc.Session.Player.Position);
            WeatherReadout weather = Gc.Session.WeatherNow;
            _facts.text = $"Warms everyone within {def.Heater.Radius:0} m by up to {def.Heater.WarmthC:0} °C and lights the night{(string.IsNullOrEmpty(def.CraftingStation) ? "" : "; food cooks on it while it burns")}. "
                + $"It is {here.TemperatureC:0} °C where you stand, {weather.OutdoorC:0} °C outdoors{(here.Sheltered ? "; you are sheltered" : "")}. Colonists keep a lit fire fed from storage.";
            _burns.text = h.Fuel.IsEmpty ? "Nothing to burn" : h.Lit ? "Burns by itself" : "Ready to light";
            if (_cook != null)
            {
                _cook.text = h.Lit ? "Cook over the fire…" : "Light the fire to cook";
                _cook.SetEnabled(h.Lit);
            }
            Fill(_fuel, h.Fuel, items);
        }

        private void RefreshBattery(Structure s, BuildingDefinition def)
        {
            double cap = def.Battery.CapacityKJ * 1000.0;
            float flow = (float)s.Battery.FlowWatts;
            Say(flow > 1f ? $"Charging at {UiKit.Watts(flow)}" : flow < -1f ? $"Discharging at {UiKit.Watts(-flow)}" : "Idle", flow > 1f ? "good" : null);
            _progress.Set((float)(s.Battery.StoredJoules / cap), $"{s.Battery.StoredJoules / 1000:0} of {def.Battery.CapacityKJ:0} kJ");
            _facts.text = Gc.Input.Hint(def.Description) + (s.Power != null ? $"\nGrid {s.Power.NetworkId}" : "");
        }

        private float GameSessionRange(Structure s) => GameSession.ContainerAccessRange + Gc.Session.FootprintRadius(s) + 0.5f;
    }
}
