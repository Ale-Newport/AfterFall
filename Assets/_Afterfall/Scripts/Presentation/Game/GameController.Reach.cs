using Afterfall.Domain.AI;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Which of the things within reach is offered (ReachRules).
    public sealed partial class GameController
    {
        private float _fightScan;
        private bool _fight;

        /// <summary>One of the infected is after the survivor and near (looked for ten times a second).</summary>
        private void LookForFight()
        {
            _fightScan -= Time.deltaTime;
            if (_fightScan > 0f) return;
            _fightScan = 0.1f;
            _fight = StealthRules.Pressed(Session.World, Session.Player.Position, ReachRules.FightRange);
        }

        private static KeyTarget KindOf(IInteractable it) => it is WindowPane ? KeyTarget.Window : it is CorpseView ? KeyTarget.Body : KeyTarget.Other;

        /// <summary>Whether it is left alone until the fight is over.</summary>
        private bool Waits(IInteractable it)
        {
            KeyTarget kind = KindOf(it);
            if (kind == KeyTarget.Other) return false;
            // Work at it is no blow, though the arms are busy.
            bool busy = Player.IsAiming || (!ArmsFree && _job == HeldJob.None);
            return ReachRules.Waits(kind, _fight, busy, kind == KeyTarget.Window && (_foe.IsValid || StealthRules.Pressed(Session.World, it.FocusPoint.ToSim(), ReachRules.AtWindow)));
        }

        /// <summary>Whether something near is meant though the crosshair is not on it; <paramref name="point"/> is the part of it nearest to the survivor.</summary>
        private bool Meant(IInteractable it, Vector3 point)
        {
            Vector3 view = CameraRig.ViewTransform.forward, me = Player.transform.position, at = point - me, middle = it.FocusPoint - me;
            float yaw = Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg;
            KeyTarget kind = KindOf(it);
            return ReachRules.Meant(kind, yaw, at.x, at.z) || ReachRules.Meant(kind, yaw, middle.x, middle.z);
        }
    }
}
