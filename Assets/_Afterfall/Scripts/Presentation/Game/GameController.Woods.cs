using System.Collections;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using UnityEngine;

namespace Afterfall.Presentation
{
    public sealed partial class GameController
    {
        /// <summary>
        /// How far round somebody who arrives the woods have to stand before they are shown (m); how long a page waits for the
        /// rest, to where the last tree is drawn, and how long at most a slow computer is given for the near ones (s).
        /// </summary>
        public const float WoodsSight = 640f, WoodsPatience = 6f, WoodsLimit = 25f;

        private Vector3 _woodsFor;
        private float _woodsSince, _woodsAsked = float.NegativeInfinity;

        /// <summary>Whether nobody who is put down at a place (Unity's coordinates) would look at bare ground where a wood is. Grows it; call it every frame.</summary>
        private bool WoodsStandAround(Vector3 position)
        {
            if (Woods == null) return true;
            float now = Time.realtimeSinceStartup;
            Vector3 at = position.ToWorld();
            if (now - _woodsAsked > 1f || (at - _woodsFor).sqrMagnitude > 25f)
            {
                _woodsFor = at;
                _woodsSince = now;
            }
            _woodsAsked = now;
            float waited = now - _woodsSince;
            return Woods.StandAround(position, waited < WoodsPatience ? Woods.Radius : WoodsSight) || waited > WoodsLimit;
        }

        /// <summary>Swings at a tree, trunk or boulder of the woodland; like any node it gives at the moment the tool lands.</summary>
        public void HarvestGrowth(GrowthView growth)
        {
            if (Session.Now < Session.Player.NextActionTime || _strikePending) return;
            ItemDefinition held = Session.EquippedItem;
            Player.FaceAim();
            float contact = Player.Act(StrikeFor(held), growth.FocusPoint);
            Audio.PlayAt("swing", Player.transform.position + Vector3.up, 0.4f);
            StartCoroutine(GrowthAt(growth.X, growth.Z, growth.Slot, contact));
        }

        private IEnumerator GrowthAt(float x, float z, int slot, float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (Session.Player.Vitals.IsDead) yield break;
            OpResult r = Session.HarvestGrowth(x, z, slot, new List<ItemAmount>(), out _);
            if (r.Code == "busy") yield break;
            if (r.Ok)
            {
                CameraRig.Shake(0.15f);
                Toast(r.Message, Severity.Info);
            }
            else ToastThrottled(r.Message, Severity.Warning);
        }
    }
}
