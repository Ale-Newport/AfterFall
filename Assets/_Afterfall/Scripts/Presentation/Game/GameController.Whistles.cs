using System.Collections;
using Afterfall.Core;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Whistles: the whistle raised to the lips; the blast happens at the contact moment.
    public sealed partial class GameController
    {
        private bool _whistlePending;

        /// <summary>
        /// Blows the whistle in <paramref name="slot"/>: the survivor raises it to the mouth (<see cref="BodyAction.Reach"/>)
        /// and <see cref="Services.GameSession.BlowWhistle"/> happens at the contact moment. A blast that cannot happen says
        /// why at once, without the motion.
        /// </summary>
        public OpResult BlowWhistle(int slot)
        {
            if (Busy() || _whistlePending) return OpResult.Fail("busy", "");
            string problem = Session.WhistleProblem(slot);
            if (problem.Length > 0) return OpResult.Fail("whistle", problem);
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            Transform t = Player.transform;
            float contact = Player.Vehicle == null ? Player.ActWith(itemId, BodyAction.Reach, t.position + t.forward * 0.18f + Vector3.up * 1.58f) : 0.4f;
            StartCoroutine(BlowAt(itemId, slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator BlowAt(string itemId, int slot, float delay)
        {
            _whistlePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _whistlePending = false;
            OpResult r = Session.Player.Inventory.GetSlot(slot).ItemId != itemId ? OpResult.Fail("moved", "It is no longer in that slot.") : Session.BlowWhistle(slot);
            // A blast is announced by the session; only a refusal is said here.
            if (!r.Ok) Warn(r);
            else Audio.Blown(itemId, Player.transform.position + Vector3.up * 1.6f);
        }
    }
}
