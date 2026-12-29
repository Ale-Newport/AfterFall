using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The survivor got out: the end of a run that is not a death.
    public sealed partial class GameController
    {
        internal EvacuationViews Evacuation { get; private set; }

        private void InitializeEvacuation()
        {
            // Also without an outbreak: one may be started in the middle of a game.
            Evacuation = gameObject.AddComponent<EvacuationViews>();
            Evacuation.Initialize(this);
        }

        private void OnEvacuated(SurvivorEvacuated e)
        {
            WorldState w = Session.World;
            Ui.CloseWindow();
            var end = new Death { Cause = "Left by bus from " + e.From.Name, Day = w.Clock.Day, TimeOfDay = w.Clock.FormatTime(), EndsRun = w.Settings.Permadeath, EvacuatedFrom = e.From.Name };
            LastDeath = end;
            if (end.EndsRun) WriteDown(end);
            // Last: whatever goes wrong in a picture, the run is over and written down by then.
            BeginDeparture(e.From);
        }

        private void WriteDown(Death end)
        {
            try
            {
                end.Epitaph = App.Saves.EndRun(Session, end.Cause, Playtime);
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is System.UnauthorizedAccessException)
            {
                Debug.LogException(ex);
                Ui.Toast("The end of this run could not be written down: " + ex.Message, Severity.Danger, outlasts: true);
            }
        }
    }
}
