using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// A vehicle up close. <see cref="Mode.Overview"/> (R at or inside a vehicle, or E on its body) shows its
    /// condition, how it starts, the key and the claim; the other modes are what an opened part reveals:
    /// the trunk, bed or rack beside the backpack, the glovebox beside the backpack, or the engine bay's
    /// repairs. Each compartment says why it cannot be reached (locked, closed, out of reach). <see cref="Mode.Parts"/>
    /// fits the vehicle parts in the backpack (each says why not), pumps the tyres, flashes a fitted light bar and clips a
    /// battery charger on or off.
    /// </summary>
    public sealed class VehicleWindow : WindowBase
    {
        public enum Mode { Overview, Cargo, Glovebox, Engine, Parts }

        private readonly EntityId _id;
        private readonly Mode _mode;
        private static readonly UnityEngine.Color Sound = new UnityEngine.Color(0.36f, 0.5f, 0.24f), Worn = new UnityEngine.Color(0.72f, 0.5f, 0.2f), Broken = new UnityEngine.Color(0.64f, 0.25f, 0.2f);

        private readonly Label _starts, _status;
        private readonly Bar[] _state = new Bar[5]; // the tank and the four parts that wear
        private readonly ItemSlot[] _box, _bag;
        private readonly SlotPane _inside;
        private readonly Button _lock, _claim, _doors, _glove, _pump, _bar, _charger, _tow, _pour, _all;
        private readonly VisualElement _parts;
        private readonly LootPane _hands;
        private string _partsKey = "";
        private readonly Dictionary<VehicleComponent, Button> _repair = new Dictionary<VehicleComponent, Button>();

        public VehicleWindow(UiManager ui, GameController gc, EntityId id) : this(ui, gc, id, Mode.Overview)
        {
        }

        public VehicleWindow(UiManager ui, GameController gc, EntityId id, Mode mode) : base(ui, gc, Title(gc, id, mode), Holds(mode) ? "window--two" : "window--wide")
        {
            _id = id;
            _mode = mode;
            VehicleState v = gc.Session.Vehicles.Get(id);
            VehicleDefinition def = gc.Session.Vehicles.Def(v);
            if (mode != Mode.Overview) HeadTool("Back", () => Switch(Mode.Overview));
            if (!Holds(mode))
            {
                var state = Root.Put(UiKit.Div("vehicle-state"));
                for (int i = 0; i < _state.Length; i++) _state[i] = state.Put(new Bar(Sound, 24f));
            }
            _starts = Root.Put(UiKit.Text("", "muted"));
            if (mode == Mode.Overview)
            {
                var groups = Root.Put(UiKit.Div("window-columns"));
                VisualElement open = Group(groups, "Look inside");
                if (def != null) open.Add(Choice("Look in the " + CargoWord(def), () => Switch(Mode.Cargo)));
                if (def != null && def.HasGlovebox) _glove = open.Put(Choice("Open the glovebox", OpenGlovebox));
                open.Add(Choice("Look in the engine bay", () => Switch(Mode.Engine)));
                open.Add(Choice("Parts and fittings", () => Switch(Mode.Parts)));
                VisualElement doors = Group(groups, "Doors and claim");
                _doors = doors.Put(Choice("", ToggleDoors));
                _lock = doors.Put(Choice("", ToggleLock));
                _claim = doors.Put(Choice("", () =>
                {
                    VehicleState cur = Gc.Session.Vehicles.Get(_id);
                    if (cur != null) Report(Gc.Session.Vehicles.Claim(_id, !cur.Claimed));
                }));
                VisualElement care = Group(groups, "Fuel and repairs");
                _pour = care.Put(Choice("", () => Report(Gc.Session.Vehicles.Refuel(_id))));
                foreach (VehicleComponent c in new[] { VehicleComponent.Body, VehicleComponent.Tyres }) AddRepair(care, c);
            }
            else if (mode == Mode.Engine)
            {
                var actions = Root.Put(UiKit.Div("row", "wrap-row"));
                // The body and the tyres are seen to from the overview.
                foreach (VehicleComponent c in new[] { VehicleComponent.Engine, VehicleComponent.Battery }) AddRepair(actions, c);
            }
            else if (mode == Mode.Parts)
            {
                var actions = Root.Put(UiKit.Div("row", "wrap-row"));
                _pump = actions.Put(UiKit.Btn("", () => Report(Gc.PumpVehicleTyres(_id)), "btn--small"));
                _bar = actions.Put(UiKit.Btn("", ToggleLightbar, "btn--small"));
                _charger = actions.Put(UiKit.Btn("", ToggleCharger, "btn--small"));
                _tow = actions.Put(UiKit.Btn("", ToggleTow, "btn--small"));
                Root.Add(UiKit.Text("In your backpack", "subtitle"));
                _parts = Root.Put(new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden });
            }
            else
            {
                Inventory box = Compartment(v);
                var body = Root.Put(UiKit.Div("window-body"));
                _inside = Pane(body, "Inside", box?.SlotCount ?? 0, 0, (s, e) =>
                {
                    Inventory b = Compartment(Gc.Session.Vehicles.Get(_id));
                    if (b != null) Move(b.Id, Gc.Session.Player.Inventory.Id, s.Index, e.shiftKey);
                });
                _all = _inside.Head.Put(UiKit.Btn("Take all", TakeAll, "btn--small", "btn--primary"));
                _box = _inside.Slots;
                SlotPane bag = Pane(body, "Your backpack", Afterfall.Domain.World.PlayerState.BackpackSlots, Afterfall.Domain.World.PlayerState.HotbarSize, (s, e) =>
                {
                    Inventory b = Compartment(Gc.Session.Vehicles.Get(_id));
                    if (b != null) Move(Gc.Session.Player.Inventory.Id, b.Id, s.Index, e.shiftKey);
                });
                _bag = bag.Slots;
                _hands = new LootPane(gc, HeadRoom, bag.Facts, null);
            }
            _status = Root.Put(UiKit.Text("", "warn", "window-line"));
            if (Holds(mode)) AddNote(LootPane.Hint);
        }

        /// <summary>Whether this side of the vehicle holds things: shown beside the backpack.</summary>
        private static bool Holds(Mode mode) => mode == Mode.Cargo || mode == Mode.Glovebox;

        private static VisualElement Group(VisualElement parent, string title)
        {
            var group = parent.Put(UiKit.Div("col", "window-column"));
            group.Add(UiKit.Text(title, "subtitle"));
            return group;
        }

        private static Button Choice(string text, System.Action onClick) => UiKit.Btn(text, onClick, "btn--small", "btn--list");

        private void AddRepair(VisualElement row, VehicleComponent c)
        {
            VehicleComponent comp = c;
            _repair[c] = row.Put(UiKit.Btn("", () =>
            {
                string with = Gc.Session.InHandToMend(comp);
                OpResult r = Gc.Session.Vehicles.Repair(_id, comp);
                Report(r);
                VehicleState v = Gc.Session.Vehicles.Get(_id);
                // Working on it: bent over the engine bay, or crouched at the wheels, while the window stays open.
                if (r.Ok && v != null && Gc.Player.Vehicle == null) Gc.MendVehicle(v, comp, with);
            }, "btn--small", "btn--list"));
        }

        private static string CargoWord(VehicleDefinition def) => VehicleWords.Cargo(def);

        private static string Title(GameController gc, EntityId id, Mode mode)
        {
            VehicleState v = gc.Session.Vehicles.Get(id);
            VehicleDefinition def = gc.Session.Vehicles.Def(v);
            if (def == null) return "Vehicle";
            // What is on its key names it already ("Police cruiser · LW-5804").
            string name = string.IsNullOrEmpty(v.LockId) ? def.Name : v.LockId.StartsWith(FleetRules.Word(def.Id), System.StringComparison.OrdinalIgnoreCase) ? AddressWords.Shown(v.LockId) : $"{def.Name} — {AddressWords.Shown(v.LockId)}";
            switch (mode)
            {
                case Mode.Cargo: return $"{name} · {CargoWord(def)}";
                case Mode.Glovebox: return $"{name} · glovebox";
                case Mode.Engine: return $"{name} · engine bay";
                case Mode.Parts: return $"{name} · parts";
                default: return name;
            }
        }

        private Inventory Compartment(VehicleState v)
        {
            if (v == null) return null;
            return _mode == Mode.Glovebox ? v.Glovebox : _mode == Mode.Cargo ? v.Storage : null;
        }

        private void Switch(Mode mode)
        {
            if (mode == Mode.Cargo || mode == Mode.Engine)
            {
                // Opening the trunk or the hood is done at the vehicle (the part's own prompt), not from a menu at the door.
                VehicleState v = Gc.Session.Vehicles.Get(_id);
                VehicleDefinition def = Gc.Session.Vehicles.Def(v);
                if (v == null || def == null) return;
                if (mode == Mode.Cargo)
                {
                    string why = VehicleRules.CargoProblem(v, def, Gc.Session.Player.VehicleId == _id);
                    if (why.Length > 0)
                    {
                        Report(OpResult.Fail("closed", why));
                        return;
                    }
                }
                else if (def.HasHood && !v.HoodOpen)
                {
                    Report(OpResult.Fail("closed", "Open the hood first: aim at the front of the vehicle and press E."));
                    return;
                }
            }
            Ui.OpenWindow(new VehicleWindow(Ui, Gc, _id, mode));
        }

        private void OpenGlovebox()
        {
            VehicleState v = Gc.Session.Vehicles.Get(_id);
            if (v == null) return;
            OpResult r = v.GloveboxOpen ? OpResult.Success() : Gc.Session.Vehicles.SetGlovebox(_id, true);
            if (!r.Ok)
            {
                Report(r);
                return;
            }
            // Beside an open door the hands go in as well; from elsewhere there is no way to it for them.
            VehicleView car = Gc.Sync.VehicleViewOf(_id);
            if (car != null && Gc.Player.Vehicle == null && car.ReachIn(Gc.Player.transform.position, out _, out _, out _, out _)) Gc.OpenVehicle(car, Mode.Glovebox);
            else Ui.OpenWindow(new VehicleWindow(Ui, Gc, _id, Mode.Glovebox));
        }

        public override void OnClose() => _hands?.Close();

        public override void Refresh()
        {
            VehicleState v = Gc.Session.Vehicles.Get(_id);
            VehicleDefinition def = Gc.Session.Vehicles.Def(v);
            if (v == null || def == null)
            {
                Ui.CloseWindow();
                return;
            }
            bool inside = Gc.Session.Player.VehicleId == _id;
            ItemCatalog items = Gc.Session.Content.Items;
            if (_state[0] != null)
            {
                float tank = VehicleFitRules.FuelCapacity(v, def, items);
                State(0, tank > 0f ? v.Fuel / tank : 0f, $"Fuel {v.Fuel:0} of {tank:0} L");
                State(1, v.Engine / 100f, $"Engine {v.Engine:0}%");
                State(2, v.Battery / 100f, $"Battery {v.Battery:0}%");
                State(3, v.Body / 100f, $"Body {v.Body:0}%");
                State(4, v.Tyres / 100f, $"Tires {v.Tyres:0}%");
            }
            foreach (var kv in _repair)
            {
                string part = VehicleWords.Part(kv.Key), title = char.ToUpperInvariant(part[0]) + part.Substring(1);
                bool worn = VehicleRules.Condition(v, kv.Key) < 99.5f;
                string why = VehicleRules.RepairProblem(v, kv.Key, def);
                kv.Value.SetEnabled(why.Length == 0);
                if (why.Length > 0)
                {
                    kv.Value.text = worn ? $"{title}, worn: open the hood to repair it" : $"{title}: no repair needed";
                    continue;
                }
                var cost = new List<string>();
                foreach (ItemAmount a in VehicleRules.RepairCost(kv.Key)) cost.Add(Names.Counted(a.Quantity, items.NameOf(a.ItemId)));
                kv.Value.text = $"Repair the {part} ({string.Join(", ", cost)}{(kv.Key == VehicleComponent.Battery ? "" : " + hammer")})";
            }
            string problem = "";
            switch (_mode)
            {
                case Mode.Overview:
                {
                    string startProblem = VehicleRules.StartProblem(v, def, Gc.Session.Player.Inventory);
                    bool hasKey = VehicleRules.HasKey(Gc.Session.Player.Inventory, v);
                    // Without any key that is the first thing wrong with it, and said there.
                    string how = v.KeyInIgnition ? "The key is in the ignition. " : v.Hotwired ? "Hotwired: it starts without a key. " : hasKey ? "You have its key. " : "";
                    string cargo = $"{CargoWord(def)} {def.StorageSlots} slots up to {def.StorageMaxWeight:0} kg" + (def.HasGlovebox ? $", glovebox {def.GloveboxSlots} small items" : "");
                    _starts.text = $"{how}{(startProblem.Length == 0 ? "It will start." : startProblem)} {(def.Doors == 0 ? "No doors." : v.Locked ? "Locked." : "Unlocked.")} Seats {def.Seats}; {cargo}. {v.OdometerMetres / 1000.0:0.0} km driven here{(v.WindowBroken ? "; a window is smashed" : "")}.";
                    _lock.text = VehicleWords.LockChoice(v, def, hasKey);
                    _lock.SetEnabled(def.Doors > 0 && hasKey);
                    string full = Gc.Session.Vehicles.RefuelProblem(v, def);
                    _pour.text = full.Length > 0 ? full : "Pour in a sealed fuel can";
                    _pour.SetEnabled(full.Length == 0);
                    _claim.text = v.Claimed ? "Release from the settlement" : "Claim for the settlement";
                    _doors.text = def.Doors == 0 ? "No doors" : v.DoorsOpen != 0 ? "Close the doors" : "Open the doors";
                    _doors.SetEnabled(def.Doors > 0 && !inside);
                    if (_glove != null) _glove.text = v.GloveboxOpen ? "Look in the glovebox" : "Open the glovebox";
                    problem = inside ? Gc.Input.Hint("Inside: the glovebox is within reach; get out [E] for the " + CargoWord(def) + (def.HasHood ? " and the hood." : ".")) : "";
                    break;
                }
                case Mode.Parts:
                {
                    string fitted = VehicleFitRules.FittedSummary(v, items);
                    string handling = VehicleFitRules.Handling(v, items);
                    _starts.text = (handling.Length > 0 ? handling + " · engine" : "Engine")
                                   + $" heard {VehicleFitRules.EngineNoise(v, def, items):0} m away · tank {VehicleFitRules.FuelCapacity(v, def, items):0} L"
                                   + $" · {VehicleFitRules.CargoWord(def)} {VehicleFitRules.CargoWeight(v, def, items):0} kg"
                                   + (fitted.Length > 0 ? $". Fitted: {fitted}." : ". Its own parts throughout.")
                                   + (string.IsNullOrEmpty(v.Charger) ? "" : v.ChargingFrom.IsValid ? " A charger is on the battery: charging." : " A charger is clipped on, not charging.");
                    bool hasBar = v.Fitted != null && v.Fitted.ContainsKey(VehicleFitRules.Lightbar);
                    _bar.text = !hasBar ? "No light bar fitted" : v.LightbarOn ? "Switch the light bar off" : "Flash the light bar (a lure)";
                    _bar.SetEnabled(hasBar);
                    string soft = Gc.Session.Vehicles.PumpProblem(v);
                    _pump.text = soft.Length > 0 ? soft : "Pump the tires";
                    _pump.SetEnabled(soft.Length == 0 && !inside);
                    string flat = string.IsNullOrEmpty(v.Charger) ? Gc.Session.Vehicles.ChargerProblem(v, def) : "";
                    _charger.text = !string.IsNullOrEmpty(v.Charger) ? "Unclip the charger" : flat.Length > 0 ? flat : "Clip on a battery charger";
                    _charger.SetEnabled(flat.Length == 0 && !inside);
                    bool towed = v.TowedBy.IsValid || v.Towing.IsValid;
                    string loose = towed ? "" : Gc.Session.Vehicles.HitchProblem(v, def);
                    _tow.text = towed ? "Unhitch the tow chain" : loose.Length > 0 ? loose : "Hitch behind the vehicle in front (tow chain)";
                    _tow.SetEnabled(loose.Length == 0);
                    _starts.text += TowLine(v);
                    Inventory bag = Gc.Session.Player.Inventory;
                    string key = $"{bag.Version}:{v.Tyres:0}:{v.Body:0}:{v.WindowBroken}:{v.EngineOn}:{v.Fuel:0}:{fitted}:{v.Storage?.TotalWeight:0}";
                    if (key != _partsKey)
                    {
                        _partsKey = key;
                        FillParts(v, def);
                    }
                    problem = inside ? "Get out to work on it." : "";
                    break;
                }
                case Mode.Engine:
                    _starts.text = def.HasHood
                        ? (v.HoodOpen ? "The hood is up: the engine and the battery can be worked on." : "The hood is shut: open it at the front to reach the engine and battery.")
                        : "The engine is open to the air: no hood to lift.";
                    break;
                default:
                {
                    Inventory box = Compartment(v);
                    _starts.text = _mode == Mode.Glovebox
                        ? $"Small things only (up to {def.GloveboxItemWeight:0.#} kg each, {def.GloveboxMaxWeight:0.#} kg in all)."
                        : $"Holds up to {def.StorageMaxWeight:0} kg.";
                    if (box != null && _box != null)
                    {
                        Fill(_box, box, items);
                        _inside.Facts.text = LootPane.Filled(box);
                        _all.SetEnabled(!box.IsEmpty);
                    }
                    if (_bag != null) Fill(_bag, Gc.Session.Player.Inventory, items);
                    if (box != null && _box != null) _hands.Mark(_box, box.Id);
                    if (_bag != null) _hands.Mark(_bag, Gc.Session.Player.Inventory.Id);
                    _hands?.Refresh();
                    problem = box != null && !Gc.Session.CanAccess(box.Id, out string reason) ? reason : "";
                    break;
                }
            }
            _status.text = problem;
            // The line would be a gap nearly always.
            UiKit.Show(_status, problem.Length > 0);
            // Walked away from the open compartment: the window goes with it.
            if ((_mode == Mode.Cargo || _mode == Mode.Glovebox) && problem.Length > 0 && !inside && FarFrom(v)) Ui.CloseWindow();
        }

        private void State(int bar, float share, string text)
        {
            _state[bar].SetColor(share < 0.2f ? Broken : share < 0.5f ? Worn : Sound);
            _state[bar].Set(share, text);
        }

        /// <summary>One row per vehicle part in the backpack and the worn bags: a button that fits it, or why it cannot go on.</summary>
        private void FillParts(VehicleState v, VehicleDefinition def)
        {
            _parts.Clear();
            Inventory bag = Gc.Session.Player.Inventory;
            ItemCatalog items = Gc.Session.Content.Items;
            int shown = 0;
            for (int i = 0; i < bag.SlotsAtHand; i++)
            {
                ItemStack st = bag.GetSlot(i);
                if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition part) || !VehicleFitRules.IsPart(part)) continue;
                int slot = i;
                string why = VehicleFitRules.Problem(v, def, part, items);
                var row = _parts.Put(UiKit.Div("list-item"));
                row.Add(UiKit.ItemIcon(part, "icon-36"));
                var words = row.Put(UiKit.Div("col", "list-words"));
                words.Add(UiKit.Text(part.Name));
                words.Add(UiKit.Text(why.Length > 0 ? why : ItemWords.About(part), why.Length > 0 ? "warn" : "muted", "list-about"));
                Button fit = row.Put(UiKit.Btn("Fit it", () => Report(Gc.FitVehiclePart(_id, slot)), "btn--small"));
                fit.SetEnabled(why.Length == 0);
                shown++;
            }
            if (shown == 0)
                _parts.Add(UiKit.Text("You carry no vehicle parts. Wheels, brakes, panels, glass and the like turn up in garages and workshops.", "muted"));
        }

        private void ToggleLightbar()
        {
            VehicleState v = Gc.Session.Vehicles.Get(_id);
            if (v != null) Report(Gc.Session.Vehicles.SetLightbar(_id, !v.LightbarOn));
        }

        private void ToggleTow()
        {
            VehicleState v = Gc.Session.Vehicles.Get(_id);
            if (v != null) Report(Gc.VehicleTow(_id, !v.TowedBy.IsValid && !v.Towing.IsValid));
        }

        /// <summary>" On a tow chain behind the pickup." / " Towing the sedan.", or "".</summary>
        private string TowLine(VehicleState v)
        {
            VehicleState other = Gc.Session.Vehicles.Get(v.TowedBy.IsValid ? v.TowedBy : v.Towing);
            VehicleDefinition def = Gc.Session.Vehicles.Def(v), behind = Gc.Session.Vehicles.Def(other);
            string name = behind != null ? VehicleWords.Noun(behind) : "vehicle";
            if (v.TowedBy.IsValid) return $" On a tow chain behind the {name}.";
            return behind != null ? $" Towing the {name} (top speed {Gc.Session.Vehicles.TopKmh(v):0} km/h, fuel ×{TowRules.FuelFactor(def, behind):0.0})." : $" It tows up to {def?.TowMass:0} kg.";
        }

        private void ToggleCharger()
        {
            VehicleState v = Gc.Session.Vehicles.Get(_id);
            if (v != null) Report(Gc.VehicleCharger(_id, string.IsNullOrEmpty(v.Charger)));
        }

        private bool FarFrom(VehicleState v)
        {
            Vec3 p = Gc.Session.Player.Position;
            float dx = p.X - v.Position.X, dz = p.Z - v.Position.Z;
            return dx * dx + dz * dz > 6f * 6f;
        }

        private void TakeAll()
        {
            Inventory box = Compartment(Gc.Session.Vehicles.Get(_id));
            if (box == null) return;
            Report(_hands.TakeAll(box.Id));
            Refresh();
        }

        private void ToggleLock()
        {
            VehicleState v = Gc.Session.Vehicles.Get(_id);
            if (v == null) return;
            Report(Gc.Session.Vehicles.SetLocked(_id, !v.Locked));
            // Locking shuts whatever stood open.
            if (v.Locked) Gc.ClearOfDoors(Gc.Sync.VehicleViewOf(_id));
        }

        private void ToggleDoors()
        {
            VehicleState v = Gc.Session.Vehicles.Get(_id);
            if (v == null) return;
            bool shut = v.DoorsOpen != 0;
            Report(Gc.Session.Vehicles.SetDoorsOpen(_id, !shut));
            if (shut) Gc.ClearOfDoors(Gc.Sync.VehicleViewOf(_id));
        }

        private void Move(EntityId from, EntityId to, int slot, bool half)
        {
            Report(_hands.Move(from, slot, to, half));
            Refresh();
        }
    }
}
