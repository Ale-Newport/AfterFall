using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Outbreak;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // The city's power and water as the player meets them: the lights going out, and what a tap still gives.
    public sealed partial class GameController
    {
        partial void InitializeMains()
        {
            _subscriptions.Add(Session.Events.Subscribe<MainsChanged>(OnMains));
        }

        private void OnMains(MainsChanged e)
        {
            if (Audio == null || Session.Player.Vitals.IsDead) return;
            if (e.Water) return;
            Audio.Play2D(e.On ? "mains_on" : "mains_off", .55f);
            Audio.SetCaption(e.On ? "[The power comes back]" : "[The power goes out]");
        }

        /// <summary>What the tap of a sink does now, as its prompt says it.</summary>
        internal string TapText(Vector3 at)
        {
            Vec3 p = at.ToSim();
            switch (Session.UseOfTap(p))
            {
                case TapUse.Drink: return "Drink from the tap";
                case TapUse.Fill: return "Fill bottles at the tap";
                case TapUse.Wash: return "Wash hands";
                default: return Session.TapsDry(p) ? "Wash hands (the tap is dry)" : "Wash hands";
            }
        }

        /// <summary>Reaches for a running tap; what it gives comes when the hand is there.</summary>
        internal void UseTap(Vector3 at)
        {
            if (Busy()) return;
            float contact = Player.ActWith(Session.InHandAtTap(at.ToSim()), BodyAction.Reach, at);
            StartCoroutine(TapAt(at, contact));
        }

        private IEnumerator TapAt(Vector3 at, float delay)
        {
            _vesselPending = true;
            Vec3 spot = at.ToSim();
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _vesselPending = false;
            OpResult r = Session.UseTap(spot);
            if (r.Ok) Audio.PlayAt("tap", spot.ToUnity(), .7f, .04f);
            if (r.Message.Length > 0) Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
        }

        /// <summary>Whether a fridge in one of the city's kitchens is still running, after its prompt; "" where that is not a question.</summary>
        internal string FridgeText(Domain.Construction.Structure s)
        {
            bool? runs = Session.FridgeRuns(s);
            return runs == null ? "" : runs.Value ? " · cold" : " · warm: the power is off";
        }
    }
}
