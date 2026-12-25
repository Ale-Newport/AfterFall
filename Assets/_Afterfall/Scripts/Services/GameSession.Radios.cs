using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;

namespace Afterfall.Services
{
    // Radios: the emergency broadcast's forecast, calling out on a ham radio, walkie-talkie calls from the settlement.
    public sealed partial class GameSession
    {
        private readonly List<string> _radioNotes = new List<string>();
        private readonly Dictionary<EntityId, double> _walkieCalledAt = new Dictionary<EntityId, double>();
        private double _walkieClock;

        /// <summary>
        /// What the survivor can tell about the weather: the sky and the warnings given, and with a radio on that picks
        /// up the emergency broadcast (carried, or in the car they sit in), the next front, storm and cold snap a day ahead.
        /// </summary>
        public WeatherForecast Forecast() =>
            Weather.Forecast(Player != null && !Player.Vitals.IsDead && (RadioRules.Listening(Player.Inventory, Content.Items) || CarRadioPlays()));

        /// <summary>Switches a radio on or off.</summary>
        public OpResult ToggleRadio(int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            return RadioRules.Toggle(Player.Inventory, slot, Content.Items);
        }

        /// <summary>Calls out on the ham radio in <paramref name="slot"/>: survivors within its range who answer are marked on the map.</summary>
        public OpResult CallOnRadio(int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            OpResult r = RadioRules.CallOut(World, Player.Inventory, slot, Content.Items, Player.Position);
            if (!r.Ok) return r;
            Player.NextActionTime = Now + RadioRules.CallSeconds;
            Events.Publish(new Notification(r.Message, Severity.Success));
            return r;
        }

        /// <summary>Why the ham radio in <paramref name="slot"/> cannot call now ("" if it can).</summary>
        public string CallProblem(int slot)
        {
            ItemStack st = slot >= 0 && slot < Player.Inventory.SlotCount ? Player.Inventory.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !Content.Items.TryGet(st.ItemId, out ItemDefinition def) || def.Radio?.Kind != RadioRules.Ham) return "That is not a ham radio.";
            if (!RadioRules.IsOn(st)) return $"Switch the {Names.Common(def.Name)} on first.";
            return RadioRules.PowerProblem(Player.Inventory, st, def, Content.Items);
        }

        /// <summary>
        /// Runs the survivor's radios for <paramref name="dt"/> seconds (batteries run down), and once a second listens on the
        /// walkie-talkie: a colonist within its range with infected on them calls it in, while the settlement keeps a
        /// walkie-talkie in its storage.
        /// </summary>
        public void TickRadios(double dt)
        {
            _radioNotes.Clear();
            RadioRules.Tick(Player.Inventory, Content.Items, dt / World.Clock.SecondsPerGameHour, _radioNotes);
            foreach (string note in _radioNotes) Events.Publish(new Notification(note, Severity.Warning));
            _walkieClock += dt;
            if (_walkieClock < 1.0) return;
            _walkieClock = 0;
            int w = RadioRules.On(Player.Inventory, Content.Items, RadioRules.Walkie);
            if (w < 0 || Player.Vitals.IsDead) return;
            float range = Content.Items.Get(Player.Inventory.GetSlot(w).ItemId).Radio.Range;
            if (!RadioRules.SettlementHasWalkie(SettlementStores(), Content.Items)) return;
            double hour = World.Clock.SecondsPerGameHour;
            foreach (ColonistState c in World.Colonists.Values)
            {
                if (!c.Recruited || c.Leaving || c.Vitals.IsDead || c.Activity == ColonistActivity.Down) continue;
                if (Vec3.DistanceXZ(c.Position, Player.Position) > range) continue;
                if (_walkieCalledAt.TryGetValue(c.Id, out double at) && Now - at < RadioRules.WalkieAlarmHours * hour) continue;
                int infected = 0;
                foreach (Afterfall.Domain.AI.ZombieState z in World.Zombies.Values)
                    if (!z.IsDead && Vec3.DistanceXZ(z.Position, c.Position) <= RadioRules.WalkieAlarmRadius) infected++;
                if (infected == 0) continue;
                _walkieCalledAt[c.Id] = Now;
                Events.Publish(new Notification(RadioRules.WalkieCall(c, infected, Player.Position), Severity.Warning));
            }
        }

        /// <summary>The settlement's own stores (built by the survivor, complete, not camping gear).</summary>
        private IEnumerable<Structure> SettlementStores()
        {
            foreach (Structure s in World.Structures.Values)
                if (s.PlayerBuilt && s.IsComplete && s.Storage != null && !s.IsGear) yield return s;
        }
    }
}
