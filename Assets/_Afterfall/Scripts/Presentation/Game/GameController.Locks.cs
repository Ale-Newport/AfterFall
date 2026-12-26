using System;
using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // Locks: the survivor reaches to the hasp or the latch, and the padlock goes on, comes off or is cut at the touch.
    public sealed partial class GameController
    {
        private bool _lockPending;

        /// <summary>The door or store in reach the survivor would work a lock on with <paramref name="fits"/>; or null.</summary>
        public Structure LockTarget(Func<Structure, BuildingDefinition, bool> fits) =>
            Session.LockTargetNear(Player.transform.position.ToSim(), fits);

        /// <summary>Puts the padlock in <paramref name="slot"/> on <paramref name="target"/> at the contact moment.</summary>
        public OpResult FitPadlock(EntityId target, int slot) =>
            AtLock(target, BodyAction.Reach, () => Warn(Session.FitPadlock(target, slot)));

        /// <summary>Takes the padlock off <paramref name="target"/> at the contact moment.</summary>
        public OpResult TakeOffPadlock(EntityId target) =>
            AtLock(target, BodyAction.Reach, () => Warn(Session.TakeOffPadlock(target)));

        /// <summary>Locks or unlocks the padlock on <paramref name="target"/> at the contact moment.</summary>
        public OpResult SetPadlock(EntityId target, bool locked) =>
            AtLock(target, BodyAction.Reach, () => Warn(Session.SetPadlock(target, locked)));

        /// <summary>Cuts (bolt cutters) or prises (a crowbar) the padlock off <paramref name="target"/> at the contact moment.</summary>
        public OpResult BreakPadlock(EntityId target, int slot) =>
            AtLock(target, BodyAction.Repair, () => Warn(Session.BreakPadlock(target, slot)), slot);

        /// <summary>Slips the latch of <paramref name="door"/> with the card in <paramref name="slot"/> at the contact moment.</summary>
        public OpResult SlipLatch(EntityId door, int slot) =>
            AtLock(door, BodyAction.Reach, () => Warn(Session.SlipLatch(door, slot)), slot);

        private OpResult AtLock(EntityId target, BodyAction action, Action apply, int tool = -1)
        {
            if (_lockPending || _strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            if (!Session.World.Structures.TryGetValue(target, out Structure s)) return OpResult.Fail("missing", "There is nothing there.");
            float contact = Player.ActWith(tool < 0 ? null : ItemIn(tool), action, LockPoint(s));
            StartCoroutine(LockAt(contact, apply));
            return OpResult.Success("");
        }

        private IEnumerator LockAt(float delay, Action apply)
        {
            _lockPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _lockPending = false;
            apply();
        }

        /// <summary>Where the lock is: a door's edge at handle height, or a store's front at its lid.</summary>
        private Vector3 LockPoint(Structure s)
        {
            BuildingDefinition def = Session.Content.Building(s.DefId);
            Quaternion rot = Quaternion.Euler(0f, s.Yaw, 0f);
            Vector3 origin = s.Position.ToUnity();
            if (def != null && def.IsDoor)
            {
                Vector3 local = Quaternion.Inverse(rot) * (Player.transform.position - origin);
                float side = local.z >= 0f ? 1f : -1f;
                return origin + rot * new Vector3(def.SizeX * 0.5f - 0.15f, 1.0f, side * (def.SizeZ * 0.5f + 0.04f));
            }
            float h = def != null ? Mathf.Min(def.SizeY, 1.2f) : 0.8f;
            Vector3 toward = Player.transform.position - origin;
            toward.y = 0f;
            float r = Session.FootprintRadius(s);
            return origin + (toward.sqrMagnitude > 0.01f ? toward.normalized * Mathf.Min(r, toward.magnitude) : Vector3.zero) + Vector3.up * h * 0.85f;
        }
    }
}
