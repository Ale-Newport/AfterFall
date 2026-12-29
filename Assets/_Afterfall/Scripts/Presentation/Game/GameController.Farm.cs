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
            float contact = WorkAtPlot(itemId, plot);
            StartCoroutine(UseOnPlotAt(itemId, contact));
            return OpResult.Success("");
        }

        /// <summary>How far from the place in the bed they sow the survivor crouches (m).</summary>
        private const float PlotStandOff = 0.5f;

        /// <summary>The survivor steps up to a bed, crouches at its edge and works in it, with <paramref name="itemId"/> in the hand. Returns the seconds until they do.</summary>
        internal float WorkAtPlot(string itemId, Structure plot) => Player.WorkOverWith(itemId, BodyAction.Harvest, EdgeOfPlot(plot), PlotStandOff);

        /// <summary>The place in a bed nearest to the survivor, a hand's breadth in from its edge; before their hands when they stand in it.</summary>
        private Vector3 EdgeOfPlot(Structure plot)
        {
            const float inside = 0.14f;
            BuildingDefinition def = Session.Content.Building(plot.DefId);
            Vector3 middle = plot.Position.ToUnity(), me = Player.transform.position;
            Quaternion turn = Quaternion.Euler(0f, plot.Yaw, 0f);
            Vector3 local = Quaternion.Inverse(turn) * (me - middle);
            float x = Mathf.Max(0f, def.SizeX * 0.5f - inside), z = Mathf.Max(0f, def.SizeZ * 0.5f - inside);
            x = Mathf.Clamp(local.x, -x, x);
            z = Mathf.Clamp(local.z, -z, z);
            // The bed slopes as its ground does.
            Vector3 at = middle + turn * new Vector3(x, GroundFit.Of(Session.World, Session.Content, plot).FootAt(x, z), z);
            Vector3 way = Flat(at - me);
            if (way.sqrMagnitude > 0.09f) return at;
            way = Flat(middle - me);
            return me + (way.sqrMagnitude > 0.04f ? way.normalized : Player.transform.forward) * PlotStandOff;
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
