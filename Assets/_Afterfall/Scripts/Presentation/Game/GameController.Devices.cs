using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Devices: the radio trigger held out and pressed; the remote devices go off at the contact moment.
    public sealed partial class GameController
    {
        private bool _triggerPending;

        /// <summary>Sets off the remote devices in range with the radio trigger in <paramref name="slot"/>.</summary>
        public OpResult SetOffDevices(int slot)
        {
            if (Busy() || _triggerPending) return OpResult.Fail("busy", "");
            if (Session.Player.Inventory.GetSlot(slot).ItemId != DeviceRules.RadioTrigger) return Session.SetOffDevices(slot);
            Transform t = Player.transform;
            float contact = Player.ActWith(DeviceRules.RadioTrigger, BodyAction.Reach, t.position + t.forward * 0.45f + Vector3.up * 1.35f);
            StartCoroutine(TriggerAt(slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator TriggerAt(int slot, float delay)
        {
            _triggerPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _triggerPending = false;
            OpResult r = Session.SetOffDevices(slot);
            if (!string.IsNullOrEmpty(r.Message)) Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }
    }
}
