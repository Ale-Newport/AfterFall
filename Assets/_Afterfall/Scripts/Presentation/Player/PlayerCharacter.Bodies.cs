using UnityEngine;

namespace Afterfall.Presentation
{
    // Work over something that lies on the ground, and from a spot that the thing itself gives.
    public sealed partial class PlayerCharacter
    {
        /// <summary>How far from what lies there the survivor crouches to work at it.</summary>
        private const float WorkStandOff = 0.56f;

        /// <summary>As <see cref="WorkOver(BodyAction, Vector3, float)"/>, with <paramref name="itemId"/> in the hand meanwhile.</summary>
        public float WorkOverWith(string itemId, BodyAction action, Vector3 target, float standOff = WorkStandOff)
        {
            HoldInUse(itemId, 1f);
            float contact = WorkOver(action, target, standOff);
            if (itemId != null) _inUseUntil = _actFaceUntil + BodyActions.Duration(action) * 0.35f;
            if (Rig != null && _gc.Audio != null) _gc.Audio.Acted(action, target, contact);
            return contact;
        }

        /// <summary>As <see cref="Act(BodyAction, Vector3)"/>, stepping up to <paramref name="target"/> on the ground first.</summary>
        public float WorkOver(BodyAction action, Vector3 target, float standOff = WorkStandOff)
        {
            return Rig == null ? 0f : Work(action, target, Vehicle != null ? 0f : PlanApproach(target, standOff));
        }

        /// <summary>As <see cref="WorkOver"/>, from <paramref name="spot"/>: stepping back to it too when the survivor stands nearer.</summary>
        public float WorkFrom(BodyAction action, Vector3 target, Vector3 spot) => Rig == null ? 0f : Work(action, target, Vehicle != null ? 0f : StepTo(spot));

        private float _kneelUntil;

        /// <summary>Low work at somebody who lies there, on one knee and from just that <paramref name="spot"/>: a hand's breadth beside it an arm may lie.</summary>
        public void KneelFrom(Vector3 spot, Vector3 target)
        {
            if (Rig == null) return;
            float walk = Vehicle != null ? 0f : StepTo(spot, AtTheSpot);
            _kneelUntil = Time.time + walk + BodyActions.Duration(BodyAction.Harvest);
            Work(BodyAction.Harvest, target, walk);
        }

        private float Work(BodyAction action, Vector3 target, float walk)
        {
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

        private Vector3? _approachBy;

        /// <summary>
        /// As <see cref="Act(BodyAction, Vector3, System.Func{HandHold})"/>, from <paramref name="spot"/>: the survivor walks there first,
        /// by way of <paramref name="by"/> if something stands between.
        /// </summary>
        public float ActFrom(BodyAction action, Vector3 target, System.Func<HandHold> track, Vector3 spot, Vector3? by = null, Vector3? then = null)
        {
            if (Rig == null) return 0f;
            PutToolAway();
            Vector3 here = transform.position, corner = by ?? spot, next = then ?? spot;
            spot.y = corner.y = next.y = here.y;
            float way = Vector3.Distance(here, corner) + Vector3.Distance(corner, next) + Vector3.Distance(next, spot), walk = 0f;
            if (Vehicle == null && way > 0.12f)
            {
                walk = Mathf.Min(way / ApproachSpeed, 2.5f);
                _approachTo = spot;
                _approachBy = by.HasValue ? corner : (Vector3?)null;
                _approachThen = then.HasValue ? next : (Vector3?)null;
                _facesWay = then.HasValue;
                _approachSpeed = way / Mathf.Max(0.05f, walk);
                _approachUntil = Time.time + walk + 0.4f;
            }
            return Begin(action, target, track, walk);
        }

        /// <summary>As <see cref="ActFrom"/>, with <paramref name="itemId"/> in the hand meanwhile (see <see cref="HoldInUse"/>).</summary>
        public float ActFromWith(string itemId, BodyAction action, Vector3 target, Vector3 spot, System.Func<HandHold> track = null, Vector3? by = null)
        {
            HoldInUse(itemId, 1f);
            _keepInUse = itemId != null;
            float contact = ActFrom(action, target, track, spot, by);
            _keepInUse = false;
            if (itemId != null) _inUseUntil = _actFaceUntil + BodyActions.Duration(action) * 0.15f;
            return contact;
        }

        /// <summary>How far from the place beside a body the survivor may already stand to kneel down there and then (m).</summary>
        private const float AtTheSpot = 0.05f;

        private Vector3 _rummageAt;
        private float _rummageUntil, _steppedUp;

        // Longer than the quarter of a second between two calls of a held key.
        private const float RummageHold = 0.4f;

        /// <summary>Goes through the pockets of somebody who lies there, while this is called again within <see cref="RummageHold"/>: steps to <paramref name="spot"/> beside them, kneels, and both hands feel about.</summary>
        public void Rummage(Vector3 at, Vector3 spot)
        {
            if (Rig == null || Vehicle != null) return;
            if (Time.time > _rummageUntil + 0.3f) _steppedUp = Time.time + StepTo(spot, AtTheSpot);
            _rummageAt = at;
            _actFace = at;
            _rummageUntil = _actFaceUntil = Time.time + RummageHold;
        }

        /// <summary>Steps to a spot more than <paramref name="near"/> metres off; returns the seconds it takes.</summary>
        private float StepTo(Vector3 spot, float near = 0.2f)
        {
            spot.y = transform.position.y;
            float way = Vector3.Distance(transform.position, spot);
            if (way < near) return 0f;
            float walk = Mathf.Min(way / ApproachSpeed, 1.5f);
            _approachBy = _approachThen = null;
            _approachTo = spot;
            _approachSpeed = way / Mathf.Max(0.05f, walk);
            _approachUntil = Time.time + walk + 0.25f;
            return walk;
        }

        private bool FeelAbout()
        {
            // Whoever walks on gets up again.
            if (Time.time > _rummageUntil || Time.time < _steppedUp || !AutoStepping && HorizontalSpeed > 0.4f) return false;
            Rig.Stoop();
            Vector3 way = _rummageAt - transform.position;
            way.y = 0f;
            Vector3 ahead = way.sqrMagnitude > 0.01f ? way.normalized : transform.forward, right = Vector3.Cross(Vector3.up, ahead), fingers = (ahead + Vector3.down * 0.7f).normalized;
            float t = Time.time * 2.6f;
            Vector3 at = _rummageAt + Vector3.up * 0.06f - ahead * 0.06f;
            Rig.SetRail(true, new HandHold(at + right * (0.16f + 0.08f * Mathf.Sin(t)) + ahead * (0.05f * Mathf.Sin(t * 1.7f)), Vector3.down, fingers));
            Rig.SetRail(false, new HandHold(at - right * (0.15f + 0.07f * Mathf.Sin(t * 0.8f + 1f)) + ahead * (0.05f * Mathf.Cos(t * 1.3f)), Vector3.down, fingers));
            return true;
        }

        /// <summary>The way to the body in tow, which the survivor keeps before them while they walk backwards; zero without one.</summary>
        private Vector3 WayToTowed() => _gc.Session.DraggedBody.IsValid && _gc.Session.World.Corpses.TryGetValue(_gc.Session.DraggedBody, out Afterfall.Domain.Corpses.CorpseState c)
            ? Afterfall.Domain.Corpses.CorpseRules.Middle(c).ToUnity() - transform.position : Vector3.zero;

        /// <summary>Bent over, with both hands round the ankles of the body in tow.</summary>
        private void HoldAnkles()
        {
            Rig.Haul();
            Vector3 ahead = transform.forward, right = transform.right, at = transform.position + ahead * (HumanoidRig.HaulAhead + 0.27f) + Vector3.up * 0.66f;
            Vector3 fingers = (ahead * 0.6f + Vector3.down).normalized;
            Rig.SetRail(true, new HandHold(at + right * 0.13f, -right, fingers));
            Rig.SetRail(false, new HandHold(at - right * 0.13f, right, fingers));
        }

        /// <summary>The body has a motion in hand, or is on its way to begin one.</summary>
        public bool Occupied => Rig != null && Rig.Action != BodyAction.None || _pendingAct != BodyAction.None;
    }
}
