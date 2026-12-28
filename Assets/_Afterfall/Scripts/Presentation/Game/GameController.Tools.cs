using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Sharpening by hand: the blade is drawn along the whetstone or file, or held to a bench grinder's wheel, and the edge
    /// comes back at the stroke's contact.
    /// </summary>
    public sealed partial class GameController
    {
        private bool _sharpenPending;

        /// <summary>
        /// A stroke that lasts until it is stopped is still wanted: the blade on the stone, the vessel over the dish, or what is
        /// sawn or prised off a wreck and the moment until the next can begin.
        /// </summary>
        internal bool StrokeUnderWay => _sharpenPending || _shearPending || _strikePending || Session.Now < Session.Player.NextActionTime;

        /// <summary>
        /// Sharpens the edged item in <paramref name="slot"/> on a bench grinder with power at hand, or with a whetstone or file
        /// carried in the backpack.
        /// </summary>
        public OpResult Sharpen(int slot)
        {
            if (_sharpenPending || _strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            OpResult can = Session.CanSharpen(slot);
            if (!can.Ok) return can;
            Inventory inv = Session.Player.Inventory;
            string itemId = inv.GetSlot(slot).ItemId;
            float contact = Player.ActWith(itemId, BodyAction.Saw, Player.transform.position + Vector3.up * 1.0f + Player.transform.forward * 0.45f);
            StartCoroutine(SharpenAt(slot, itemId, contact));
            return OpResult.Success("");
        }

        private IEnumerator SharpenAt(int slot, string itemId, float delay)
        {
            _sharpenPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _sharpenPending = false;
            // The blade may have been moved while the hands worked: sharpen it wherever it is now.
            Inventory inv = Session.Player.Inventory;
            if (slot < 0 || slot >= inv.SlotCount || inv.GetSlot(slot).IsEmpty || inv.GetSlot(slot).ItemId != itemId)
            {
                slot = -1;
                for (int i = 0; i < inv.SlotCount && slot < 0; i++)
                    if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == itemId && Session.CanSharpen(i).Ok) slot = i;
            }
            OpResult r = slot >= 0 ? Session.Sharpen(slot) : OpResult.Fail("missing", $"The {Session.Content.Items.NameOf(itemId)} is gone.");
            if (r.Ok) Audio.PlayAt("swing_blade", Player.transform.position + Vector3.up * 1.0f, 0.35f);
            Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
        }
    }
}
