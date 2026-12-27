using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation.UI
{
    public static partial class MenuScreens
    {
        /// <summary>The end of a run that is not a death: the survivor is on the bus.</summary>
        private static void GotOut(UiManager ui, GameController.Death end, VisualElement root, Label heading, Label cause, Label info)
        {
            root.style.backgroundColor = new Color(.03f, .05f, .07f, .9f);
            heading.text = "YOU GOT OUT";
            heading.style.color = new Color(.86f, .9f, .93f);
            cause.text = $"{SimulationClock.Stamp(end.Day, end.TimeOfDay)}. On the bus out of {end.EvacuatedFrom}.";
            WorldState w = ui.Game.Session.World;
            int people = 0;
            foreach (var c in w.Colonists.Values)
                if (c.Recruited) people++;
            string behind = people == 0 ? "" : people == 1 ? " One person who trusted you stays behind." : $" {people} people who trusted you stay behind.";
            string saves = end.EndsRun
                ? "This run is over." + (end.Epitaph == null ? "" : " Its saves are gone; it is remembered under Load Game, Past runs.")
                : "This run is over. Its saves are still there: load one to stay after all.";
            info.text = "Behind you the city goes dark, street by street. Nobody on the bus says a word." + behind + "\n\n" +
                Joined(Count(w.Metrics.ZombiesKilled, "infected killed", "infected killed"), Count(w.Metrics.StructuresBuilt, "structure built", "structures built"),
                    Playtime(ui.Game.Playtime) + " played") + "\n\n" + saves;
        }
    }
}
