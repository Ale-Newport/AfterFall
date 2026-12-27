using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Fishing and gear set up from the backpack. A cast is thrown towards the water; the line waits there for a bite and
    /// what was caught (or not) comes in after <see cref="BiteWait"/>. A sleeping bag, a tent or a trap is aimed like a
    /// building and laid down by hand.
    /// </summary>
    public sealed partial class GameController
    {
        /// <summary>Seconds the line sits in the water after the cast lands, before it is drawn in.</summary>
        public const float BiteWait = 2.5f;

        private bool _fishPending;

        /// <summary>A cast is out and has not come in yet.</summary>
        public bool FishPending => _fishPending;

        /// <summary>What the last cast brought in (the tour reads it).</summary>
        public OpResult LastFish { get; private set; }

        /// <summary>Casts the rod or net in <paramref name="slot"/> towards the nearest open water.</summary>
        public OpResult Fish(int slot)
        {
            if (_fishPending || _sharpenPending || _strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            OpResult can = Session.CanFish(slot);
            if (!can.Ok) return can;
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            float contact = Player.ActWith(itemId, BodyAction.Throw, WaterPoint());
            // It stays in the hand while the line is out.
            Player.HoldInUse(itemId, contact + BiteWait);
            StartCoroutine(FishAt(slot, itemId, contact + BiteWait));
            return OpResult.Success($"Cast the {Names.Common(Session.Content.Items.NameOf(itemId))}…");
        }

        private IEnumerator FishAt(int slot, string itemId, float delay)
        {
            _fishPending = true;
            yield return new WaitForSeconds(delay);
            _fishPending = false;
            // The rod may have been moved in the backpack while the line was out.
            Inventory inv = Session.Player.Inventory;
            if (slot < 0 || slot >= inv.SlotCount || inv.GetSlot(slot).IsEmpty || inv.GetSlot(slot).ItemId != itemId)
            {
                slot = -1;
                for (int i = 0; i < inv.SlotCount && slot < 0; i++)
                    if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == itemId) slot = i;
            }
            OpResult r = slot >= 0 ? Session.Fish(slot) : OpResult.Fail("missing", $"The {Names.Common(Session.Content.Items.NameOf(itemId))} is gone.");
            LastFish = r;
            Toast(r.Message, r.Ok ? Severity.Success : Severity.Warning);
        }

        /// <summary>A point on the water a few metres from the survivor, in the direction of the nearest open water.</summary>
        private Vector3 WaterPoint()
        {
            Vector3 p = Player.transform.position;
            WorldLayout layout = Session.World.Layout;
            for (float reach = 2f; reach <= 6f && layout != null; reach += 2f)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    Vector3 q = p + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * reach;
                    if (layout.WaterAt(q.x + Conversions.Origin.x, q.z + Conversions.Origin.z, out float level))
                        return new Vector3(q.x, level - Conversions.Origin.y, q.z);
                }
            return p + Player.transform.forward * 3f;
        }

        /// <summary>Starts aiming the sleeping bag, tent or trap in <paramref name="slot"/> to lay it out, pitch it or set it.</summary>
        public OpResult SetUpItem(int slot)
        {
            Inventory inv = Session.Player.Inventory;
            if (slot < 0 || slot >= inv.SlotCount || inv.GetSlot(slot).IsEmpty) return OpResult.Fail("missing", "Nothing to set up.");
            ItemDefinition d = Session.Content.Items.Get(inv.GetSlot(slot).ItemId);
            BuildingDefinition def = Session.Content.Building(CampRules.BuildingFor(d));
            if (def == null) return OpResult.Fail("not_placeable", $"The {Names.Common(d.Name)} cannot be set up.");
            Ui.CloseWindow();
            Build.BeginFromItem(def, slot, d.Id, CampRules.Verb(d));
            return OpResult.Success("");
        }
    }
}
