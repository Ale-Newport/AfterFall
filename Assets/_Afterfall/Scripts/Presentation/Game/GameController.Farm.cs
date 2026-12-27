using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Farming from the inventory: the survivor crouches at the plot, and the seed, fertiliser or spray goes on at the contact moment.</summary>
    public sealed partial class GameController
    {
        private bool _farmPending;

        /// <summary>Plants the seed in <paramref name="slot"/>, or puts the fertiliser, mulch or spray there on the nearest plot it suits.</summary>
        public OpResult UseOnPlot(int slot)
        {
            if (_farmPending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            Inventory inv = Session.Player.Inventory;
            if (slot < 0 || slot >= inv.SlotCount || inv.GetSlot(slot).IsEmpty) return OpResult.Fail("empty", "Nothing selected.");
            string itemId = inv.GetSlot(slot).ItemId;
            Structure plot = Session.PlotFor(itemId, Session.Player.Position);
            if (plot == null) return Session.UseOnPlot(slot);
            float contact = Player.ActWith(itemId, BodyAction.Harvest, plot.Position.ToUnity());
            StartCoroutine(UseOnPlotAt(itemId, contact));
            return OpResult.Success("");
        }

        private IEnumerator UseOnPlotAt(string itemId, float delay)
        {
            _farmPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _farmPending = false;
            // The stack may have moved while the body bent down: use the item wherever it is now.
            Inventory inv = Session.Player.Inventory;
            int slot = -1;
            for (int i = 0; i < inv.SlotCount && slot < 0; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == itemId) slot = i;
            OpResult r = slot >= 0 ? Session.UseOnPlot(slot) : OpResult.Fail("missing", $"The {Session.Content.Items.NameOf(itemId)} is gone.");
            Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
        }
    }
}
