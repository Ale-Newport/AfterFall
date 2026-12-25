using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Vehicles;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The horn at the wheel.
    public sealed partial class GameController
    {
        private VehicleView _horned;
        private float _nextHorn;

        /// <summary>The scripted tour holds the horn.</summary>
        public bool ScriptedHorn { get; set; }

        partial void UpdateDriving()
        {
            VehicleView car = Player != null ? Player.Vehicle : null;
            bool held = car != null && (ScriptedHorn || (GameplayInputActive && Input.Horn.IsPressed()));
            if (_horned != null && (!held || _horned != car))
            {
                _horned.HoldHorn(false);
                _horned = null;
            }
            if (!held) return;
            if (Time.time >= _nextHorn)
            {
                _nextHorn = Time.time + CarAlarmRules.HornEvery;
                OpResult r = Session.Vehicles.SoundHorn();
                if (!r.Ok)
                {
                    if (Input.Horn.WasPressedThisFrame()) Toast(r.Message, Severity.Warning);
                    if (_horned != null) _horned.HoldHorn(false);
                    _horned = null;
                    _nextHorn = 0f;
                    return;
                }
                _horned = car;
            }
            if (_horned != null) _horned.HoldHorn(true);
        }
    }
}
