using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using UnityEngine;

namespace Afterfall.Presentation
{
    // First aid: head bowed over the wound, both hands at work on it; the treatment happens at the contact moment.
    public sealed partial class GameController
    {
        private bool _treatPending;

        /// <summary>
        /// Treats wound <paramref name="wound"/> with the backpack item in <paramref name="slot"/>: the survivor works at the
        /// wound (<see cref="BodyAction.Treat"/>) and <see cref="Services.GameSession.TreatWound"/> happens at the contact
        /// moment. A treatment that cannot be done says why at once, without the motion.
        /// </summary>
        public OpResult TreatWound(int wound, int slot)
        {
            if (Busy()) return OpResult.Fail("busy", "");
            string problem = Session.TreatProblem(wound, slot);
            if (problem.Length > 0) return OpResult.Fail("first_aid", problem);
            Wound w = Session.Wounds[wound];
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            // At the wheel the hands still work, without the body motion.
            float contact = Player.Vehicle == null ? Player.ActWith("", BodyAction.Treat, WoundPoint(w)) : 0.6f;
            StartCoroutine(TreatAt(w, itemId, slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator TreatAt(Wound w, string itemId, int slot, float delay)
        {
            _treatPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _treatPending = false;
            // The list may have changed while the hands moved (another wound healed): the wound is found again.
            int index = -1;
            for (int i = 0; i < Session.Wounds.Count; i++)
                if (ReferenceEquals(Session.Wounds[i], w)) index = i;
            OpResult r = index < 0 ? OpResult.Fail("gone", "That wound has healed.")
                : Session.Player.Inventory.GetSlot(slot).ItemId != itemId ? OpResult.Fail("moved", "It is no longer in that slot.")
                : Session.TreatWound(index, slot);
            if (r.Ok) Toast(r.Message);
            else Warn(r);
        }

        /// <summary>Where the hands go: a forearm or hand held up before the chest, a shoulder or the neck higher, a leg low (crouched).</summary>
        private Vector3 WoundPoint(Wound w)
        {
            Transform t = Player.transform;
            float h = WoundRules.IsLeg(w) ? 0.45f : w.Place.Contains("neck") || w.Place.Contains("shoulder") ? 1.4f : 1.15f;
            float side = w.Place.StartsWith("left") ? -0.1f : w.Place.StartsWith("right") ? 0.1f : 0f;
            return t.position + t.forward * (WoundRules.IsLeg(w) ? 0.45f : 0.32f) + t.right * side + Vector3.up * h;
        }
    }
}
