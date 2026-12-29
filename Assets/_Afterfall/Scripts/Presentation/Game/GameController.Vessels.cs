using System;
using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Vessels and raw food from the backpack: filled at the water's edge, boiled or cooked at a lit fire, emptied and
    // poured. The survivor crouches to the water, reaches to the fire or holds the vessel out, and the change happens at the
    // contact moment.
    public sealed partial class GameController
    {
        private bool _vesselPending;

        /// <summary>Fills the vessel in <paramref name="slot"/> at open water (untreated until boiled or treated).</summary>
        public OpResult FillAtWater(int slot)
        {
            if (Busy() || _vesselPending) return OpResult.Fail("busy", "");
            if (!Session.WaterInReach(Session.Player.Position, out _, out bool sea) || sea) return Session.ItemUse.Fill(slot);
            float contact = Player.ActWith(ItemIn(slot), BodyAction.Dip, WaterBefore());
            StartCoroutine(VesselAt(slot, contact, () => Session.ItemUse.Fill(slot), BodyAction.Dip));
            return OpResult.Success("");
        }

        /// <summary>Drinks from open water out of both hands: at the edge, and when the water is at the mouth.</summary>
        public OpResult DrinkAtWater()
        {
            if (Busy() || _vesselPending) return OpResult.Fail("busy", "");
            OpResult can = Session.CanDrinkFromWater();
            if (!can.Ok) return can;
            StartCoroutine(DrinkAt(Player.ActWith("", BodyAction.Scoop, WaterBefore())));
            return OpResult.Success("");
        }

        private IEnumerator DrinkAt(float delay)
        {
            _vesselPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _vesselPending = false;
            // Whoever walked off before that drank nothing.
            if (Player.Rig.Action != BodyAction.Scoop) yield break;
            OpResult r = Session.DrinkFromWater();
            if (!string.IsNullOrEmpty(r.Message)) Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }

        /// <summary>The water nearest to the survivor that a hand can be put into, rather before them than behind.</summary>
        private Vector3 WaterBefore()
        {
            Transform t = Player.transform;
            return Afterfall.Domain.World.WaterEdge.Nearest(Session.World.Layout, t.position.ToSim(), t.eulerAngles.y, out Vec3 water) ? water.ToUnity() : WaterPoint();
        }

        /// <summary>Boils what the vessel in <paramref name="slot"/> holds, or cooks the raw food there, at a lit fire nearby.</summary>
        public OpResult AtFire(int slot, bool cook)
        {
            if (Busy() || _vesselPending) return OpResult.Fail("busy", "");
            Structure fire = Session.ItemUse.LitFireNear(Session.Player.Position);
            if (fire == null) return OpResult.Fail("no_fire", "You need a lit campfire, a stove or a microwave with power close by.");
            StructureView view = Sync.StructureViewOf(fire.Id);
            float contact = view != null && view.OverFire(Player.transform.position, out Vector3 over, out Vector3 stand)
                ? Player.ActFromWith(ItemIn(slot), BodyAction.Reach, over, stand)
                : Player.ActWith(ItemIn(slot), BodyAction.Reach, fire.Position.ToUnity() + Vector3.up * 0.5f);
            StartCoroutine(VesselAt(slot, contact, () => cook ? Session.ItemUse.Cook(slot) : Session.ItemUse.Boil(slot)));
            return OpResult.Success("");
        }

        /// <summary>Empties the vessel in <paramref name="slot"/> onto the ground, or pours it into the one in <paramref name="into"/>.</summary>
        public OpResult PourOut(int slot, int into = -1)
        {
            if (Busy() || _vesselPending) return OpResult.Fail("busy", "");
            Transform t = Player.transform;
            float contact = Player.ActWith(ItemIn(slot), BodyAction.Reach, t.position + t.forward * 0.55f + Vector3.up * 0.7f);
            StartCoroutine(VesselAt(slot, contact, () => into < 0 ? Session.ItemUse.Empty(slot) : Session.ItemUse.Pour(slot, into)));
            return OpResult.Success("");
        }

        /// <summary>Does something with the vessel in a slot at the contact; not if the survivor has walked out of <paramref name="during"/> by then.</summary>
        private IEnumerator VesselAt(int slot, float delay, Func<OpResult> effect, BodyAction during = BodyAction.None)
        {
            string itemId = Session.Player.Inventory.GetSlot(slot).ItemId;
            _vesselPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _vesselPending = false;
            if (during != BodyAction.None && Player.Rig.Action != during) yield break;
            OpResult r = Session.Player.Inventory.GetSlot(slot).ItemId != itemId ? OpResult.Fail("moved", "It is no longer in that slot.") : effect();
            if (!string.IsNullOrEmpty(r.Message)) Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }
    }
}
