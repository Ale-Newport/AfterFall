using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;
using Afterfall.Services;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // How the survivor feels, in words, and what can be done about it on the spot: lie down here, go behind a bush.
    public sealed partial class InventoryWindow
    {
        private readonly Label[] _feelings = new Label[ConditionIcons.Count];
        private readonly int[] _feelingShown = new int[ConditionIcons.Count];
        private VisualElement _feelingRow;
        private Label _wellLabel;
        private Button _sleepHere, _relieve;

        private void BuildCondition(VisualElement column)
        {
            _feelingRow = column.Put(UiKit.Div("row", "wrap-row"));
            _wellLabel = _feelingRow.Put(UiKit.Text("Nothing troubles you.", "muted"));
            for (int i = 0; i < _feelings.Length; i++)
            {
                var icon = (ConditionIcon)i;
                Label label = _feelingRow.Put(UiKit.Text("", "feeling"));
                label.RegisterCallback<PointerEnterEvent>(e => Ui.ShowTooltip(ConditionIcons.Hint(icon, _feelingShown[(int)icon]), e.position));
                label.RegisterCallback<PointerLeaveEvent>(_ => Ui.HideTooltip());
                UiKit.Show(label, false);
                _feelings[i] = label;
            }
            var actions = _feelingRow.Put(UiKit.Div("row", "wrap-row"));
            _sleepHere = actions.Put(UiKit.Btn("", () => Gc.OpenSleep(Gc.Session.SpotHere()), "btn--small"));
            _relieve = actions.Put(UiKit.Btn("Relieve yourself", () => Report(Gc.Session.RelieveOutdoors()), "btn--small"));
        }

        private void RefreshCondition()
        {
            GameSession s = Gc.Session;
            PlayerState p = s.Player;
            float carried = s.CarriedWeight;
            bool any = false;
            for (int i = 0; i < _feelings.Length; i++)
            {
                var icon = (ConditionIcon)i;
                int level = ConditionIcons.Level(icon, p, s.World.Settings, carried, s.CarryComfort, s.CarryMax);
                any |= level > 0;
                if (level == _feelingShown[i]) continue;
                _feelingShown[i] = level;
                UiKit.Show(_feelings[i], level > 0);
                if (level == 0) continue;
                _feelings[i].text = ConditionIcons.Name(icon, level);
                _feelings[i].style.backgroundColor = HudView.SeverityColor(level);
            }
            UiKit.Show(_wellLabel, !any);
            _sleepHere.text = p.InVehicle ? "Sleep in the seat…" : p.Sheltered ? "Sleep on the floor…" : "Sleep on the ground…";
            UiKit.Show(_relieve, s.HasBodilyNeeds && p.Vitals.Bladder >= 40f);
        }

        /// <summary>What a remedy or a pastime does for the survivor, for the item's details; "" for everything else.</summary>
        private string RemedyLine(ItemDefinition d)
        {
            GameSettings settings = Gc.Session.World.Settings;
            if (d.FirstAid?.Act == WoundRules.Antibiotic && settings.Infection != InfectionMode.Off) return $"Holds the infection from a bite back for {InfectionRules.AntibioticHours:0} hours, once; it does not cure it";
            if (!settings.Nerves) return "";
            Remedy remedy = Remedies.Of(d.Id);
            if (remedy != null) return "Medicine: " + remedy.Does;
            if (!Gc.Session.IsPastime(d)) return "";
            return Remedies.IsSmoke(d.Id) ? "Smoking one eases stress; it needs a lighter or matches" : "Playing alone for a moment, now and then, eases boredom and stress";
        }
    }
}
