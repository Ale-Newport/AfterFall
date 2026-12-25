using Afterfall.Domain.Progress;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    // The journal's next step, one line above the vitals.
    public sealed partial class HudView
    {
        private Label _objective;
        private ObjectiveDefinition _objectiveShown;
        private int _objectiveProgress = -1;
        private float _objectiveAt;

        partial void BuildScavenging()
        {
            _objective = UiKit.Text("", "hud-objective");
            _objective.pickingMode = PickingMode.Ignore;
            _vitals.Insert(0, _objective);
            UiKit.Show(_objective, false);
        }

        partial void ReadoutScavenging()
        {
            // Once a second is as often as the journal looks.
            if (Time.unscaledTime < _objectiveAt) return;
            _objectiveAt = Time.unscaledTime + 1f;
            Journal journal = _gc.Session.Journal;
            bool wanted = _gc.Settings.ShowObjective && !_gc.CameraRig.TacticalActive && !_gc.Session.World.Settings.IsCreative();
            ObjectiveDefinition next = wanted ? journal.Next : null;
            int progress = next == null ? 0 : journal.Progress(next);
            if (next == _objectiveShown && progress == _objectiveProgress) return;
            _objectiveShown = next;
            _objectiveProgress = progress;
            UiKit.Show(_objective, next != null);
            if (next != null) _objective.text = $"Next: {next.Text}{(next.Count > 1 ? $" ({progress}/{next.Count})" : "")}";
        }
    }
}
