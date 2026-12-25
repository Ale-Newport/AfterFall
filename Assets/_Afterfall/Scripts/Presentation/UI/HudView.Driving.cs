using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation.UI
{
    // At the wheel: the instruments beside the minimap, and one line about the vehicle's condition above the hotbar.
    public sealed partial class HudView
    {
        private DriveDial _dial;

        /// <summary>Whether the instruments are shown (the scripted tour).</summary>
        public bool InstrumentsShown => _dial != null && _dial.resolvedStyle.display != UnityEngine.UIElements.DisplayStyle.None;

        partial void BuildDriving() => _dial = Root.Put(new DriveDial());

        partial void RefreshDriving(bool visible)
        {
            VehicleState v = _gc.Session.Vehicles.Current;
            VehicleView car = _gc.Player.Vehicle;
            bool shown = visible && v != null && car != null;
            UiKit.Show(_dial, shown);
            if (shown) _dial.Set(car, v, VehicleFitRules.FuelCapacity(v, car.Def, _gc.Session.Content.Items));
        }

        partial void ReadoutDriving()
        {
            VehicleState v = _gc.Session.Vehicles.Current;
            UiKit.Show(_vehicle, v != null);
            if (v == null) return;
            VehicleDefinition def = _gc.Session.Content.Vehicle(v.DefId);
            string how = v.KeyInIgnition ? "key in the ignition" : v.Hotwired ? "hotwired" : VehicleRules.HasKey(_gc.Session.Player.Inventory, v) ? "your key" : "no key";
            string text = $"{def?.Name} · {how} · fuel {v.Fuel:0.0} L · engine {v.Engine:0}% · body {v.Body:0}% · tyres {v.Tyres:0}%";
            if (_vehicle.text != text) _vehicle.text = text;
            UiKit.SetClass(_vehicle, "warn", v.Fuel < 2f || v.Body < 25f || v.Engine < 25f);
        }
    }
}
