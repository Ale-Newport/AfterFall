using UnityEngine;

namespace Afterfall.Presentation
{
    // Work over something that lies on the ground.
    public sealed partial class PlayerCharacter
    {
        /// <summary>How far from what lies there the survivor crouches to work at it.</summary>
        private const float WorkStandOff = 0.42f;

        /// <summary>As <see cref="Act(BodyAction, Vector3)"/>, stepping up to <paramref name="target"/> on the ground first.</summary>
        public float WorkOver(BodyAction action, Vector3 target)
        {
            if (Rig == null) return 0f;
            float walk = Vehicle != null ? 0f : PlanApproach(target, WorkStandOff);
            if (walk > 0f)
            {
                _pendingAct = action;
                _pendingTarget = target;
                _pendingTrack = null;
                _pendingAt = Time.time + walk;
            }
            else StartAct(action, target, null);
            _actFace = target;
            _actFaceUntil = Time.time + walk + BodyActions.Duration(action) * 0.8f;
            return walk + BodyActions.Duration(action) * BodyActions.Contact(action);
        }

        /// <summary>The body has a motion in hand, or is on its way to begin one.</summary>
        public bool Occupied => Rig != null && Rig.Action != BodyAction.None || _pendingAct != BodyAction.None;
    }
}
