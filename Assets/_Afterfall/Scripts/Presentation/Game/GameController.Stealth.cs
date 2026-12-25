using System.Collections;
using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Services;
using UnityEngine;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    /// <summary>Taking an unaware infected down from behind: both bodies play it together, and the blow lands at its contact.</summary>
    public sealed partial class GameController
    {
        /// <summary>The infected in front can be taken down from where the survivor is (looked for with <see cref="LookForFoe"/>).</summary>
        private bool _foeUnaware;

        /// <summary>Steps up behind an unaware infected, takes hold of it and strikes. False when it cannot be done.</summary>
        public bool TakeDown(EntityId id)
        {
            if (!ArmsFree) return false;
            if (!Session.CanTakeDown(id, out string why))
            {
                ToastThrottled(why, Severity.Warning);
                return false;
            }
            ZombieView victim = Sync.ZombieViewOf(id);
            Vector3 neck = (victim != null ? victim.transform.position : BodyOf(id)) + Vector3.up * 1.35f;
            // The arm stays round the neck as the head is dragged back.
            float contact = victim == null ? Player.Act(BodyAction.Takedown, neck) :
                Player.Act(BodyAction.Takedown, neck, () => new HandHold(neck = victim != null ? victim.Rig.NeckPosition : neck, Vector3.zero, Vector3.zero));
            if (!Session.Seize(id, contact + 0.2f).Ok)
            {
                Player.EndAction();
                return false;
            }
            // It may take a step to come up on it: the arm goes round the neck a moment into the action.
            float hold = BodyActions.Duration(BodyAction.Takedown) * 0.4f;
            if (victim != null) victim.Rig.Grab(contact - hold, hold + 0.05f);
            Audio.PlayLater("shove0", neck, 0.3f, contact - hold);
            StartCoroutine(TakeDownAt(id, contact));
            return true;
        }

        private IEnumerator TakeDownAt(EntityId id, float delay)
        {
            _strikePending = true;
            if (delay > 0f) yield return new WaitForSeconds(delay);
            _strikePending = false;
            if (Session.Player.Vitals.IsDead) yield break;
            OpResult r = Session.TakeDown(id);
            if (!r.Ok && r.Code != "busy") ToastThrottled(r.Message, Severity.Warning);
        }
    }
}
