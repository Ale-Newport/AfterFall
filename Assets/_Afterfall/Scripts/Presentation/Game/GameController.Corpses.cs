using Afterfall.Core;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Events;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // What the survivor does with the dead: goes through their pockets.
    public sealed partial class GameController
    {
        internal static string BodyName(CorpseState c) => c.Name.Length > 0 ? c.Name + "'s body" : c.WasInfected ? "dead infected" : "dead body";

        internal string BodyPrompt(CorpseState c)
        {
            string who = Capital(BodyName(c));
            if (c.Burning) return $"{who} — burning";
            float done = Session.SearchedBody01(c.Id);
            if (done > 0f) return $"Searching {GameSession.CalledBody(c)}… {done * 100f:0}%";
            return who + (!c.Searched ? " · [Hold E] Search" : c.Contents != null && !c.Contents.IsEmpty ? " · [E] Look again" : " (searched)");
        }

        /// <summary>E at a body: held, it is searched, and what was found is shown; one searched before opens at once.</summary>
        internal void TouchBody(CorpseView view, float dt)
        {
            if (!Session.World.Corpses.TryGetValue(view.Id, out CorpseState c)) return;
            if (c.Searched)
            {
                // Only a new press: the one that searched it is still held.
                if (dt > 0f) return;
                if (c.Contents.IsEmpty) Toast("There is nothing left on " + GameSession.CalledBody(c) + ".", Severity.Info);
                else OpenPockets(view, c);
                return;
            }
            OpResult r = Session.SearchBody(view.Id, dt);
            if (!r.Ok)
            {
                ToastThrottled(r.Message, Severity.Warning);
                return;
            }
            if (!c.Searched)
            {
                if (!Player.Occupied) Player.WorkOver(BodyAction.Harvest, view.FocusPoint);
                return;
            }
            if (r.Message.Length > 0) Toast(r.Message, Severity.Info);
            else OpenPockets(view, c);
        }

        private void OpenPockets(CorpseView view, CorpseState c)
        {
            Ui.OpenContainer(c.Contents.Id, Capital(BodyName(c)), () =>
            {
                if (view != null) Player.WorkOver(BodyAction.Harvest, view.FocusPoint);
            });
        }
    }
}
