using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The survivor's gear in the world: reloading, the light key and lighting fires (shooting is in Gunplay). The rules are
    /// in <see cref="GameSession"/> (Gear).
    /// </summary>
    public sealed partial class GameController
    {
        /// <summary>The light the survivor carries (a torch, a lantern, a weapon light), shown while one is on.</summary>
        public CarriedLight CarriedLight { get; private set; }

        private void InitializeGear()
        {
            CarriedLight = gameObject.AddComponent<CarriedLight>();
            CarriedLight.Initialize(this);
        }

        /// <summary>Says why a command did nothing (a busy body says nothing).</summary>
        private void Warn(OpResult r)
        {
            if (!r.Ok) ToastThrottled(r.Message, Severity.Warning);
        }

        /// <summary>Reloads the firearm (or loads the magazine) in <paramref name="slot"/> (-1: the held one): the hands do it and it happens at their contact.</summary>
        public OpResult Reload(int slot = -1)
        {
            if (_strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            OpResult can = Session.CanReload(slot);
            if (!can.Ok) return can;
            float contact = Player.ActWith(slot < 0 ? null : ItemIn(slot), BodyAction.Reload, Player.transform.position + Vector3.up * 1.1f + Player.transform.forward * 0.4f);
            StartCoroutine(ReloadAt(slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator ReloadAt(int slot, float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            OpResult r = Session.Reload(slot);
            if (r.Code == "busy") yield break;
            if (r.Ok) Audio.PlayAt("reload", Player.transform.position + Vector3.up * 1.2f, 0.8f);
            ToastThrottled(r.Message, r.Ok ? Severity.Info : Severity.Warning);
        }

        /// <summary>The light key: the carried light on or off (lighting a flame light takes a match).</summary>
        public void ToggleCarriedLight()
        {
            OpResult r = Session.ToggleCarriedLight();
            Toast(r.Message, r.Ok ? Severity.Info : Severity.Warning);
            if (r.Ok) Audio.PlayAt(Session.LightSlot >= 0 && Session.Content.Items.Get(Session.Player.Inventory.GetSlot(Session.LightSlot).ItemId).Light?.NeedsFlame == true ? "match_strike" : "click",
                Player.transform.position + Vector3.up * 1.3f, 0.6f);
        }

        /// <summary>
        /// Crouches at the fire and strikes a flame (from <paramref name="starterSlot"/>, or the best one carried); it
        /// catches or not at the contact moment.
        /// </summary>
        public OpResult LightFire(EntityId fireId, int starterSlot = -1)
        {
            if (_strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            if (!Session.World.Structures.TryGetValue(fireId, out Structure fire) || fire.Heater == null) return OpResult.Fail("missing", "There is no fire to light.");
            if (Vector3.Distance(Player.transform.position, fire.Position.ToUnity()) > GameSession.LightFireRange + 1.5f) return OpResult.Fail("too_far", "Move closer to light it.");
            int flame = FireStartRules.FindFlame(Session.Player.Inventory, Session.Content.Items, starterSlot);
            if (flame < 0)
                return OpResult.Fail("no_flame", "You need matches, a lighter or another flame to light it.");
            StructureView view = Sync.StructureViewOf(fireId);
            float contact = view != null && view.Kindling(Player.transform.position, out Vector3 at, out Vector3 stand)
                ? Player.ActFromWith(ItemIn(flame), BodyAction.Kindle, at, stand)
                : Player.ActWith(ItemIn(flame), BodyAction.Kindle, at = fire.Position.ToUnity() + Vector3.up * 0.25f);
            // It is struck above the kindling, a moment before it is held to it.
            Audio.PlayLater("match_strike", at + Vector3.up * 0.15f, 0.8f, contact - BodyActions.Duration(BodyAction.Kindle) * (BodyActions.Contact(BodyAction.Kindle) - HumanoidRig.Struck));
            StartCoroutine(LightFireAt(fireId, starterSlot, contact));
            return OpResult.Success("");
        }

        private IEnumerator LightFireAt(EntityId fireId, int starterSlot, float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            // Whoever walked off before that lit nothing.
            if (Player.Rig.Action != BodyAction.Kindle) yield break;
            OpResult r = Session.LightFire(fireId, starterSlot);
            // A fire that caught says so through its notification; a failure says why.
            if (!r.Ok) ToastThrottled(r.Message, Severity.Warning);
        }
    }
}
