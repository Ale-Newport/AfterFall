using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // Wall finishes: the survivor reaches to the wall with the brush, roll or trowel, and the finish goes on at the touch.
    public sealed partial class GameController
    {
        private bool _finishPending;

        /// <summary>
        /// Paints, papers or plasters the inside of <paramref name="wallId"/> with the item in <paramref name="slot"/>: a hand
        /// out to the wall at chest height, and the finish (<see cref="Services.GameSession.FinishWall"/>) at the contact moment.
        /// </summary>
        public OpResult FinishWall(EntityId wallId, int slot)
        {
            if (_finishPending || _strikePending || Session.Now < Session.Player.NextActionTime) return OpResult.Fail("busy", "");
            if (!Session.World.Structures.TryGetValue(wallId, out Structure wall)) return OpResult.Fail("missing", "There is no wall there.");
            if (!WallFinishRules.IsFinish(Session.Content.Items.Get(Session.Player.Inventory.GetSlot(slot).ItemId)))
                return OpResult.Fail("not_finish", "That cannot be put on a wall.");
            // The point on the wall's inside face straight in front of the survivor.
            Quaternion rot = Quaternion.Euler(0f, wall.Yaw, 0f);
            Vector3 origin = wall.Position.ToUnity();
            Vector3 local = Quaternion.Inverse(rot) * (Player.transform.position - origin);
            BuildingDefinition def = Session.Content.Building(wall.DefId);
            float hx = def != null ? def.SizeX * 0.5f - 0.3f : 1.2f, hz = def != null ? def.SizeZ * 0.5f : 0.12f;
            Vector3 touch = origin + rot * new Vector3(Mathf.Clamp(local.x, -hx, hx), 1.35f, -hz - 0.02f);
            float contact = Player.ActWith(ItemIn(slot), BodyAction.Reach, touch);
            StartCoroutine(FinishWallAt(wallId, slot, contact));
            return OpResult.Success("");
        }

        private IEnumerator FinishWallAt(EntityId wallId, int slot, float delay)
        {
            _finishPending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _finishPending = false;
            // A finish that went on says so through its notification; a refusal says why.
            Warn(Session.FinishWall(wallId, slot));
        }
    }
}
