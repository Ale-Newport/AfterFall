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
