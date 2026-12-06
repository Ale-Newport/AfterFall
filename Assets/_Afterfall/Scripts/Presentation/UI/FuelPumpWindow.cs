using System.Collections.Generic;
using System.Text;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation.UI
{
    /// <summary>
    /// A gas station pump (E at the pump): how much is left in the station's tank, the vehicles whose
    /// filler the hose reaches and the jerrycans in the backpack, each with its level and a Fill button,
    /// and the transfer under way with its progress and a Stop button. Says why a fill cannot start.
    /// </summary>
    public sealed class FuelPumpWindow : WindowBase
    {
        private readonly EntityId _pump;
        private readonly Label _station, _status;
        private readonly Bar _progress;
        private readonly Button _stop;
        private readonly VisualElement _list;
        private string _shape = "";
        private readonly List<KeyValuePair<FuelEnd, Bar>> _rows = new List<KeyValuePair<FuelEnd, Bar>>();
        private readonly List<KeyValuePair<FuelEnd, Button>> _buttons = new List<KeyValuePair<FuelEnd, Button>>();

        public FuelPumpWindow(UiManager ui, GameController gc, EntityId pumpId) : base(ui, gc, "Fuel pump")
        {
            _pump = pumpId;
            _station = Root.Put(UiKit.Text("", "subtitle"));
            Root.Add(UiKit.Text($"A hand-cranked pump: {FuelService.PumpRate:0.0} L a second. Park with the vehicle's filler within {FuelService.HoseReach:0.#} m of the pump, or bring a jerrycan.", "muted"));
            _list = Root.Put(UiKit.Div("col"));
            _list.style.marginTop = 8;
            _list.style.width = 620;
            var bottom = Root.Put(UiKit.Div("row"));
            bottom.style.marginTop = 10;
            bottom.style.alignItems = Align.Center;
            _progress = bottom.Put(new Bar(new Color(0.85f, 0.6f, 0.15f)));
            _progress.style.width = 440;
            _stop = bottom.Put(UiKit.Btn("Stop", () => Gc.Session.Fuel.Stop("stopped."), "btn--small"));
            _stop.style.marginLeft = 10;
            _status = Root.Put(UiKit.Text("", "muted"));
        }

        public override void OnClose()
        {
            // Walking off with the nozzle is not possible: closing the pump stops the flow.
            FuelService fuel = Gc.Session.Fuel;
            if (fuel.Active && fuel.From.Point == FuelPoint.Pump && fuel.From.Id == _pump) fuel.Stop("stopped.");
        }

        public override void Refresh()
        {
            FuelService fuel = Gc.Session.Fuel;
            ResourceNodeState pump = fuel.Pump(_pump);
            if (pump == null || Vec3.DistanceXZ(Gc.Session.Player.Position, pump.Position) > FuelService.PumpReach + 1.5f)
            {
                Ui.CloseWindow();
                return;
            }
            string dry = FuelRules.PumpProblem(pump);
            _station.text = dry.Length > 0 ? dry : $"{pump.FuelLitres:0.0} L left in the station's tank.";

            // The rows: vehicles within the hose's reach, then the jerrycans in the backpack.
            var ends = new List<FuelEnd>();
            var sb = new StringBuilder();
            foreach (VehicleState v in fuel.VehiclesAtPump(_pump))
            {
                ends.Add(FuelEnd.Vehicle(v.Id));
                sb.Append('v').Append(v.Id.Value).Append(',');
            }
            Inventory bag = Gc.Session.Player.Inventory;
            for (int i = 0; i < bag.SlotCount; i++)
            {
                ItemStack s = bag.GetSlot(i);
                if (s.IsEmpty || !FuelRules.IsJerrycan(s.ItemId)) continue;
                ends.Add(FuelEnd.Can(i));
                sb.Append('c').Append(i).Append(',');
            }
            if (sb.ToString() != _shape) Rebuild(ends, sb.ToString());

            foreach (var row in _rows)
            {
                fuel.Level(row.Key, out float litres, out float cap);
                row.Value.Set(cap > 0f ? litres / cap : 0f, $"{fuel.Describe(row.Key)} · {litres:0.0} / {cap:0} L");
            }
            foreach (var b in _buttons)
            {
                bool running = fuel.Active && Same(fuel.To, b.Key);
                string why = fuel.Problem(FuelEnd.Pump(_pump), b.Key);
                b.Value.text = running ? "Filling…" : "Fill";
                b.Value.SetEnabled(!running && why.Length == 0);
                b.Value.tooltip = why;
            }

            if (fuel.Active && fuel.From.Point == FuelPoint.Pump && fuel.From.Id == _pump)
            {
                fuel.Level(fuel.To, out float now, out float cap);
                _progress.Set(cap > 0f ? now / cap : 0f, $"Pumping into {fuel.Describe(fuel.To)}: {fuel.Moved:0.0} L so far ({now:0.0} / {cap:0} L)");
                _stop.SetEnabled(true);
                _status.text = "";
            }
            else
            {
                _progress.Set(0f, "Not pumping");
                _stop.SetEnabled(false);
                _status.text = ends.Count == 0
                    ? "Nothing to fill: drive a vehicle up with its filler towards the pump, or carry a jerrycan."
                    : FirstProblem(ends);
            }
        }

        private string FirstProblem(List<FuelEnd> ends)
        {
            foreach (FuelEnd e in ends)
            {
                string why = Gc.Session.Fuel.Problem(FuelEnd.Pump(_pump), e);
                if (why.Length == 0) return "";
            }
            return Gc.Session.Fuel.Problem(FuelEnd.Pump(_pump), ends[0]);
        }

        private static bool Same(FuelEnd a, FuelEnd b) => a.Point == b.Point && a.Id == b.Id && a.Slot == b.Slot;

        private void Rebuild(List<FuelEnd> ends, string shape)
        {
            _shape = shape;
            _list.Clear();
            _rows.Clear();
            _buttons.Clear();
            foreach (FuelEnd e in ends)
            {
                FuelEnd end = e;
                var row = _list.Put(UiKit.Div("row"));
                row.style.alignItems = Align.Center;
                row.style.marginBottom = 4;
                Bar bar = row.Put(new Bar(e.Point == FuelPoint.Vehicle ? new Color(0.45f, 0.62f, 0.3f) : new Color(0.85f, 0.6f, 0.15f)));
                bar.style.width = 500;
                Button fill = row.Put(UiKit.Btn("Fill", () => Fill(end), "btn--small", "btn--primary"));
                fill.style.marginLeft = 10;
                _rows.Add(new KeyValuePair<FuelEnd, Bar>(e, bar));
                _buttons.Add(new KeyValuePair<FuelEnd, Button>(e, fill));
            }
        }

        private void Fill(FuelEnd to)
        {
            ResourceNodeState pump = Gc.Session.Fuel.Pump(_pump);
            if (pump == null) return;
            Vector3 nozzle = pump.Position.ToUnity() + Vector3.up * 0.9f;
            if (to.Point == FuelPoint.Vehicle)
            {
                VehicleState v = Gc.Session.Vehicles.Get(to.Id);
                VehicleDefinition def = Gc.Session.Vehicles.Def(v);
                if (v != null && def != null) nozzle = VehicleRules.FillerPosition(v, def).ToUnity();
            }
            Gc.StartFuelAt(FuelEnd.Pump(_pump), to, nozzle);
        }
    }
}
