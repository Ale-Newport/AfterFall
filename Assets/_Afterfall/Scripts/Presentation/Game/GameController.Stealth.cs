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
            float contact = Player.Act(BodyAction.Takedown, neck);
            if (!Session.Seize(id, contact + 0.2f).Ok)
            {
                Player.EndAction();
                return false;
            }
            if (victim != null) victim.Rig.Grab(contact + 0.05f);
            Audio.PlayAt("shove0", neck, 0.3f);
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
