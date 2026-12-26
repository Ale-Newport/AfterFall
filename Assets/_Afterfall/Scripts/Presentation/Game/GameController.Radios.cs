using System.Collections;
using Afterfall.Core;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Radios: the handset raised to the mouth for a call; the call goes out at the contact moment.
    public sealed partial class GameController
    {
        private bool _callPending;

        /// <summary>
        /// Calls out on the ham radio in <paramref name="slot"/>: the survivor raises the handset (<see cref="BodyAction.Reach"/>
        /// to the mouth) and <see cref="Services.GameSession.CallOnRadio"/> happens at the contact moment. A call that cannot be
        /// made says why at once, without the motion.
        /// </summary>
        public OpResult CallOnRadio(int slot)
        {
            if (Busy() || _callPending) return OpResult.Fail("busy", "");
            string problem = Session.CallProblem(slot);
            if (problem.Length > 0) return OpResult.Fail("radio", problem);
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            Transform t = Player.transform;
            float contact = Player.Vehicle == null ? Player.ActWith(itemId, BodyAction.Reach, t.position + t.forward * 0.22f + Vector3.up * 1.55f) : 0.5f;
            StartCoroutine(CallAt(itemId, slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator CallAt(string itemId, int slot, float delay)
        {
            _callPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _callPending = false;
            OpResult r = Session.Player.Inventory.GetSlot(slot).ItemId != itemId ? OpResult.Fail("moved", "It is no longer in that slot.") : Session.CallOnRadio(slot);
            // A call that went out is announced by the session; only a refusal is said here.
            if (!r.Ok) Warn(r);
        }
    }
}
