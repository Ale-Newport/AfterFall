using Afterfall.Domain.AI;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Which of the things within reach is offered (ReachRules).
    public sealed partial class GameController
    {
        private float _fightScan;
        private bool _fight, _blocked;
        private string _blockedAt;

        /// <summary>What is under the crosshair is not named now, though it is what is meant (<see cref="Reached"/>).</summary>
        private bool _quiet;

        /// <summary>One of the infected is after the survivor and near (looked for ten times a second).</summary>
        private void LookForFight()
        {
            _fightScan -= Time.deltaTime;
            if (_fightScan > 0f) return;
            _fightScan = 0.1f;
            _blockedAt = null;
            _fight = StealthRules.Pressed(Session.World, Session.Player.Position, ReachRules.FightRange);
        }

        private static KeyTarget KindOf(IInteractable it) => it is WindowPane ? KeyTarget.Window : it is CorpseView ? KeyTarget.Body : KeyTarget.Other;

        /// <summary>How it is taken while there is a fight.</summary>
        private Reached Taken(IInteractable it)
        {
            KeyTarget kind = KindOf(it);
            if (kind == KeyTarget.Other) return Reached.Offered;
            bool inHand = (_job != HeldJob.None && Same(it, _jobTarget)) || (it is CorpseView body && Session.SearchedBody01(body.Id) > 0f);
            // Work at something is no blow, though the arms are busy.
            return ReachRules.InFight(kind, _fight, !ArmsFree && _job == HeldJob.None, Player.IsAiming, inHand, it is WindowPane pane && Blocked(pane.Key));
        }

        /// <summary>A device that went off is flames or smoke, and no thing to put a name to; its name warns of it only while the fuse burns.</summary>
        private bool Spent(IInteractable it) =>
            it is StructureView v && Session.World.Structures.TryGetValue(v.Id, out Structure s) && s.EndsAt >= 0.0 && DeviceRules.TooLate(Session.Content, s);

        private bool Blocked(string window)
        {
            if (_blockedAt == window) return _blocked;
            _blockedAt = window;
            return _blocked = Session.WindowBlocked(window, _foe);
        }

        /// <summary>Whether two are the same thing: a window that was made anew with its floor is still that window.</summary>
        private static bool Same(IInteractable a, IInteractable b) => a == b || (a is WindowPane one && b is WindowPane other && one.Key == other.Key);

        /// <summary>
        /// Whether something near is meant though the crosshair is not on it; <paramref name="point"/> is the part of it nearest to
        /// the survivor, <paramref name="top"/> how high it reaches.
        /// </summary>
        private bool Meant(IInteractable it, Vector3 point, float top)
        {
            Vector3 view = CameraRig.ViewTransform.forward, me = Player.transform.position, at = point - me, middle = it.FocusPoint - me;
            float yaw = Mathf.Atan2(view.x, view.z) * Mathf.Rad2Deg, pitch = Mathf.Asin(Mathf.Clamp(view.y, -1f, 1f)) * Mathf.Rad2Deg;
            KeyTarget kind = KindOf(it);
            return ReachRules.Meant(kind, yaw, pitch, at.x, at.z, top - me.y) || ReachRules.Meant(kind, yaw, pitch, middle.x, middle.z, top - me.y);
        }
    }
}
