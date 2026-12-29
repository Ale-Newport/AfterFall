using System.Collections;
using Afterfall.Core;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Fire extinguishers: the nozzle pointed and squeezed; the fires go out at the contact moment, in a cloud of powder.
    public sealed partial class GameController
    {
        private const float SpraySeconds = 0.85f;

        private bool _sprayPending;

        /// <summary>
        /// Sprays the extinguisher in <paramref name="slot"/> ahead: the survivor points it (<see cref="BodyAction.Reach"/>)
        /// and <see cref="Services.GameSession.Extinguish"/> happens at the contact moment. A burst that cannot happen says
        /// why at once, without the motion.
        /// </summary>
        public OpResult Extinguish(int slot)
        {
            if (Busy() || _sprayPending) return OpResult.Fail("busy", "");
            string problem = Session.ExtinguisherProblem(slot);
            if (problem.Length > 0) return OpResult.Fail("extinguish", problem);
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            Transform t = Player.transform;
            float contact = Player.ActWith(itemId, BodyAction.Reach, t.position + t.forward * 0.6f + Vector3.up * 1.1f);
            StartCoroutine(SprayAt(itemId, slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator SprayAt(string itemId, int slot, float delay)
        {
            _sprayPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _sprayPending = false;
            OpResult r = Session.Player.Inventory.GetSlot(slot).ItemId != itemId ? OpResult.Fail("moved", "It is no longer in that slot.") : Session.Extinguish(slot);
            if (!r.Ok)
            {
                Warn(r);
                yield break;
            }
            Audio.PlayAt("extinguisher", Player.transform.position + Player.transform.forward * 0.6f + Vector3.up, 1f);
            // The arm stays out for that long, and the extinguisher in the hand until the arm is back.
            Player.HoldInUse(itemId, SpraySeconds + BodyActions.Duration(BodyAction.Reach) * 0.33f);
            // The powder shoots out for most of a second, slows, billows and settles over what burnt.
            float start = Time.time, next = 0f;
            for (float t = 0f; t < SpraySeconds; t = Time.time - start)
            {
                Transform body = Player.transform;
                Vector3 way = (body.forward - Vector3.up * 0.3f).normalized;
                if (Player.Rig != null) Player.Rig.HoldReach();
                Vector3 nozzle = Player.Rig != null ? Player.Rig.Spout : body.position + body.forward * 0.4f + Vector3.up * 1.05f;
                for (; next <= t; next += FireEffects.PowderEvery) Fires.Powder(nozzle, way, next / SpraySeconds, t - next);
                yield return null;
            }
        }
    }
}
