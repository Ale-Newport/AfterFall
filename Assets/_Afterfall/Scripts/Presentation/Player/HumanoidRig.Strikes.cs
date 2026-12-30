using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The way a weapon takes through a blow. The trunk, the hips and the feet are posed (HumanoidRig.Combat.cs); the weapon
    /// itself travels on a path of its own: where the fist is, which way the shaft points and which way the edge looks,
    /// drawn back, on the target at the moment of contact, and carried through. Both arms are solved onto it, so what the
    /// eye follows is the head of the weapon, and that is where the body is hit.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>The weapon at one moment: the fist from the middle between the shoulders, the shaft's yaw (right) and pitch (up; past 90 it points back over the head), and which way the edge looks (0: down, 90: left, -90: right).</summary>
        private struct Grasp
        {
            public Vector3 Fist;
            public float Yaw, Pitch, Edge;

            public Grasp(float x, float y, float z, float yaw, float pitch, float edge)
            {
                Fist = new Vector3(x, y, z);
                Yaw = yaw;
                Pitch = pitch;
                Edge = edge;
            }
        }

        /// <summary>
        /// One kind of blow: drawn back and carried through (yaw and the fist's place as seen when striking straight ahead), the edge
        /// at contact, how far along the weapon it strikes, how straight it runs on from the forearm (0 across the fist, 90 in line),
        /// and where the other hand holds it (0: it does not; below 0 nearer the butt; 1: out along the shaft, sliding).
        /// </summary>
        private struct Stroke
        {
            public Grasp Load, Through;
            public float Edge, Strikes, Cock, Other, Drawn;
            public bool Straight;
        }

        private static readonly Stroke
            StabHigh = new Stroke { Load = new Grasp(0.24f, -0.3f, 0.1f, -6f, 8f, 0f), Through = new Grasp(0.04f, -0.08f, 0.56f, -4f, 0f, 0f), Edge = 0f, Strikes = 0.8f, Cock = 72f, Drawn = 0.24f, Straight = true },
            StabLow = new Stroke { Load = new Grasp(0.26f, -0.5f, 0.02f, -8f, 14f, 0f), Through = new Grasp(0.02f, -0.24f, 0.54f, -4f, 14f, 0f), Edge = 0f, Strikes = 0.8f, Cock = 66f, Drawn = 0.24f, Straight = true },
            Lunge = new Stroke { Load = new Grasp(0.33f, -0.4f, -0.14f, -5f, 3f, 0f), Through = new Grasp(0.14f, -0.2f, 0.36f, -3f, 0f, 0f), Edge = 0f, Strikes = 0.96f, Cock = 46f, Other = 1f, Drawn = 0.28f, Straight = true },
            Cut = new Stroke { Load = new Grasp(0.46f, 0.2f, -0.06f, 118f, 48f, 58f), Through = new Grasp(-0.24f, -0.3f, 0.32f, -92f, -28f, 74f), Edge = 64f, Strikes = 0.74f, Cock = 48f, Drawn = 0.26f },
            CutBack = new Stroke { Load = new Grasp(-0.2f, 0.02f, 0.32f, -126f, 26f, -84f), Through = new Grasp(0.46f, -0.14f, 0.24f, 88f, -8f, -84f), Edge = -84f, Strikes = 0.74f, Cock = 48f, Drawn = 0.26f },
            Blow = new Stroke { Load = new Grasp(0.32f, 0.27f, -0.04f, 34f, 142f, 20f), Through = new Grasp(-0.02f, -0.34f, 0.38f, -30f, -58f, 20f), Edge = 20f, Strikes = 0.84f, Cock = 44f, Drawn = 0.3f },
            BlowBack = new Stroke { Load = new Grasp(0f, 0.27f, 0.2f, -46f, 132f, -30f), Through = new Grasp(0.3f, -0.34f, 0.34f, 34f, -52f, -30f), Edge = -30f, Strikes = 0.84f, Cock = 44f, Drawn = 0.3f },
            Hew = new Stroke { Load = new Grasp(0.26f, 0.32f, -0.04f, 30f, 146f, 16f), Through = new Grasp(0.04f, -0.24f, 0.4f, -8f, -34f, 10f), Edge = 12f, Strikes = 0.92f, Cock = 42f, Other = -0.17f, Drawn = 0.3f },
            Smash = new Stroke { Load = new Grasp(0.08f, 0.35f, 0.04f, 6f, 150f, 2f), Through = new Grasp(0.02f, -0.36f, 0.42f, -2f, -42f, 0f), Edge = 0f, Strikes = 0.95f, Cock = 38f, Other = -0.2f, Drawn = 0.38f },
            Wide = new Stroke { Load = new Grasp(0.3f, 0.1f, -0.02f, 104f, 58f, 80f), Through = new Grasp(-0.26f, -0.02f, 0.3f, -126f, 16f, 86f), Edge = 84f, Strikes = 0.82f, Cock = 44f, Other = -0.12f, Drawn = 0.32f },
            WideBack = new Stroke { Load = new Grasp(-0.26f, 0.06f, 0.2f, -112f, 46f, -80f), Through = new Grasp(0.34f, -0.04f, 0.26f, 118f, 12f, -86f), Edge = -84f, Strikes = 0.82f, Cock = 44f, Other = -0.12f, Drawn = 0.3f };

        private float _strokeWeight, _strokeAt, _weaponEnd, _weaponButt;
        private BodyAction _strokeFor;
        private Quaternion _strokeLine = Quaternion.identity;
        private float _strokeOther, _elbowBack;
        private bool _strokeTwo, _strokeUnder;

        /// <summary>How far before the chest a fist can be with the other hand still on the same handle (metres).</summary>
        private const float TwoHandsOut = 0.48f;
        private bool RaisingTool => _survivor && _skin != null && _strokeAt < .288f &&
            (_act == BodyAction.Chop || _act == BodyAction.Mine);

        /// <summary>How far from square to the shaft the other hand may take it (radians).</summary>
        private const float MostSlant = 0.75f;

        /// <summary>How far the iron of a hammer or a pick reaches down from the shaft: this much higher the shaft is led, so that the iron lies on what it strikes (metres).</summary>
        internal const float IronUnderShaft = 0.11f;

        /// <summary>
        /// Where a blow meets this body: the head for what comes down on it, the chest for a thrust, a cut or a wide swing, on the
        /// side facing <paramref name="from"/>.
        /// </summary>
        public Vector3 StruckAt(BodyAction blow, Vector3 from)
        {
            bool head = blow == BodyAction.Club || blow == BodyAction.Chop || blow == BodyAction.Overhead || blow == BodyAction.Punch;
            Vector3 at = head ? HeadPosition + Vector3.up * 0.04f : ChestPosition + Vector3.up * 0.06f, towards = from - at;
            towards.y = 0f;
            // A long shaft held at the hip runs level into the middle of the trunk.
            if (blow == BodyAction.Thrust) at.y -= 0.13f;
            if (blow == BodyAction.Overhead) at.y += IronUnderShaft;
            // A fist stops at the skin of the face; what is swung goes a little into the hair.
            return at + towards.normalized * (blow == BodyAction.Punch ? 0.07f : head ? 0.05f : 0.08f);
        }

        /// <summary>Notes where along the thing in the fist its far end and its butt are.</summary>
        private void MeasureWeapon()
        {
            _weaponEnd = 0.1f;
            _weaponButt = 0f;
            foreach (MeshFilter part in _held.GetComponentsInChildren<MeshFilter>())
            {
                Bounds b = part.sharedMesh.bounds;
                _weaponEnd = Mathf.Max(_weaponEnd, part.transform.localPosition.x + b.max.x);
                _weaponButt = Mathf.Min(_weaponButt, part.transform.localPosition.x + b.min.x);
            }
        }

        private bool StrokeOf(BodyAction act, out Stroke s, out float contact)
        {
            contact = BodyActions.Contact(act);
            switch (act)
            {
                case BodyAction.Stab: s = Backhand ? StabLow : StabHigh; return true;
                case BodyAction.Thrust: s = Lunge; return true;
                case BodyAction.Slash: s = Backhand ? CutBack : Cut; return true;
                case BodyAction.Club: s = Backhand ? BlowBack : Blow; return true;
                case BodyAction.Chop: s = Hew; return true;
                case BodyAction.Mine:
                case BodyAction.Overhead: s = Smash; return true;
                case BodyAction.Bat: s = Backhand ? WideBack : Wide; return true;
                default: s = default; return false;
            }
        }

        /// <summary>Notes the blow being played, for the arms to be solved onto the weapon once the body is posed.</summary>
        private void NoteStroke(BodyAction act, float t)
        {
            _strokeFor = act;
            _strokeAt = t;
        }

        /// <summary>
        /// Steps in when the weapon would fall short: the front foot goes out and the hips follow, as far as a lunge goes; one
        /// that is walking only leans.
        /// </summary>
        private Pose StepIn(Pose p, BodyAction act, float t)
        {
            if (!_actHasTarget) return p;
            if (act == BodyAction.Takedown || act == BodyAction.Stomp) return CloseIn(p, act, t);
            bool fist = act == BodyAction.Punch, shove = act == BodyAction.Shove;
            Stroke s = default;
            float contact = BodyActions.Contact(act);
            if (fist) s.Drawn = 0.25f;
            else if (shove) s.Drawn = 0.16f;
            else if (_held == null || !StrokeOf(act, out s, out contact)) return p;
            Vector3 at = transform.InverseTransformPoint(_actTarget);
            float shoulders = CharacterLayout.PelvisY + CharacterLayout.WaistY + CharacterLayout.ShoulderY;
            float away = new Vector2(at.x, at.z).magnitude, reach = Mathf.Sqrt(Mathf.Max(0.04f, 0.42f - (at.y - shoulders) * (at.y - shoulders) * 0.4f)) + (fist || shove ? 0f : _weaponEnd * s.Strikes) + (s.Other != 0f ? TwoHandsOut - 0.5f : 0.1f);
            float still = 1f - Mathf.Clamp01(_lastSpeed / 1.5f);
            // Too near for a long weapon, the body draws back from it instead.
            float step = away > reach ? Mathf.Min(away - reach, Mathf.Lerp(0.12f, shove ? 0.35f : 0.44f, still)) : shove ? 0f : Mathf.Clamp(away - reach + 0.3f, -0.2f * still, 0f);
            if (Mathf.Abs(step) <= 0.01f) return p;
            float k = Ease((t - s.Drawn * 0.6f) / Mathf.Max(0.05f, contact - s.Drawn * 0.6f)) * (1f - Ease((t - contact - 0.14f) / 0.4f));
            p.Pelvis.z += step * k;
            p.Pelvis.y -= Mathf.Abs(step) * 0.26f * k;
            if (step < 0f)
            {
                p.FootR.z += step * 1.3f * k;
                return p;
            }
            p.FootL.z += step * 1.15f * k * still;
            p.FootL.y += 0.09f * still * Mathf.Sin(Mathf.Clamp01(k) * Mathf.PI) * (t < contact ? 1f : 0.6f);
            p.FootR.z += step * 0.1f * k * still;
            p.FootPitchR += 26f * step / 0.44f * k * still;
            return p;
        }

        /// <summary>
        /// Gives the hands their places on the weapon for this moment of the blow (they replace whatever the hands were to
        /// hold). Between two moments the fist swings round the shoulders and the shaft round the fist.
        /// </summary>
        private void PlaceStrikingHands()
        {
            _strokeWeight = _elbowBack = 0f;
            if (_strokeFor == BodyAction.None || _held == null || _gun || _umbrellaUp || _dead || _seated || _climbing || !StrokeOf(_strokeFor, out Stroke s, out float contact))
            {
                if (!_gun && _held != null) _held.localRotation = _atRest;
                return;
            }
            float t = _strokeAt;
            bool chop = _survivor && _skin != null && _strokeFor == BodyAction.Chop;
            if (chop) s.Load = new Grasp(.205f, .185f, .205f, 14f, 111f, 12f);
            const float follow = 0.16f, end = 0.94f;
            _strokeWeight = Ease(t / (s.Drawn * 0.75f)) * (1f - Ease((t - contact - follow * 0.8f) / (end - contact - follow * 0.8f)));
            if (_act != BodyAction.None) _strokeWeight *= _actWeight;
            if (_strokeWeight <= 0f)
            {
                _held.localRotation = _atRest;
                return;
            }

            // The target, from the middle between the shoulders.
            Vector3 pivot = transform.InverseTransformPoint((_armL.position + _armR.position) * 0.5f);
            Vector3 at = (_act != BodyAction.None && _actHasTarget ? transform.InverseTransformPoint(_actTarget) : new Vector3(0f, 1.25f, 1.1f)) - pivot;
            if (at.z < 0.25f) at.z = 0.25f;
            float yaw = Mathf.Clamp(Mathf.Atan2(at.x, at.z) * Mathf.Rad2Deg, -40f, 40f);
            float length = _weaponEnd * s.Strikes, far = at.magnitude;
            // At contact the fist is out towards it as far as the weapon leaves room, a little to its own side.
            float near = s.Other > 0f ? 0.08f : s.Other < 0f ? 0.2f : 0.3f, arm = Mathf.Clamp(far - length, near, s.Other != 0f ? TwoHandsOut : 0.6f);
            // Held close, a long shaft passes beside the hip, with the forearm behind it, and nothing passes through the ribs.
            float beside = Mathf.Clamp01((0.42f - arm) / 0.3f);
            _elbowBack = s.Other > 0f ? _strokeWeight : 0f;
            Vector3 fist = at / far * arm + new Vector3(0.06f + (s.Other > 0f ? 0.25f : 0.12f) * beside, (s.Straight ? -0.05f : 0f) - (s.Other > 0f ? 0.32f : 0.16f) * beside, 0f);
            Vector3 shaft = at - fist;
            var hit = new Grasp(fist.x, fist.y, fist.z, Mathf.Atan2(shaft.x, shaft.z) * Mathf.Rad2Deg, Mathf.Atan2(shaft.y, new Vector2(shaft.x, shaft.z).magnitude) * Mathf.Rad2Deg, s.Edge);
            Quaternion toward = Quaternion.Euler(0f, yaw, 0f);
            Grasp load = s.Load, through = s.Through;
            load.Fist = toward * load.Fist;
            load.Yaw += yaw;
            through.Fist = toward * through.Fist;
            through.Yaw += yaw;
            if (s.Straight)
            {
                // Pointed at the target from the start; it goes in and comes straight back.
                load.Yaw = Mathf.Atan2(at.x - load.Fist.x, at.z - load.Fist.z) * Mathf.Rad2Deg;
                load.Pitch = Mathf.Atan2(at.y - load.Fist.y, new Vector2(at.x - load.Fist.x, at.z - load.Fist.z).magnitude) * Mathf.Rad2Deg * 0.8f + s.Load.Pitch * 0.2f;
                through = hit;
                through.Fist += shaft.normalized * 0.05f;
            }
            else if (_strokeFor == BodyAction.Chop || _strokeFor == BodyAction.Mine || _strokeFor == BodyAction.Overhead)
            {
                // It stops in what it struck.
                through = hit;
                through.Fist += new Vector3(0f, -0.07f, -0.01f);
                through.Pitch -= 9f;
            }

            Grasp now;
            if (t < s.Drawn) now = load;
            else if (t < contact) now = Between(load, hit, Mathf.Pow((t - s.Drawn) / (contact - s.Drawn), chop ? 1.12f : 1.55f), !s.Straight);
            else
            {
                float after = Mathf.Clamp01((t - contact) / (follow * (s.Straight ? 0.5f : 1.3f)));
                now = Between(hit, through, 1f - (1f - after) * (1f - after), !s.Straight);
            }

            _strokeLine = transform.rotation * Quaternion.Euler(0f, now.Yaw, 0f) * Quaternion.Euler(-now.Pitch, 0f, 0f) * Quaternion.Euler(0f, 0f, -now.Edge);
            _held.localRotation = Quaternion.Slerp(_atRest, Quaternion.Euler(s.Cock, 0f, 0f) * Quaternion.Euler(0f, -90f, 0f), _strokeWeight);
            _ikTargetR = transform.TransformPoint(pivot + now.Fist);
            float solved = _strokeWeight;
            if (RaisingTool)
            {
                // Both hands start at their last visible positions. Interpolating the arm rotations
                // again after solving would stall the first frames and rush the top of the lift.
                float u = Mathf.Clamp01(_strokeAt / .288f);
                _ikTargetR = Vector3.Lerp(transform.TransformPoint(_leaving), _ikTargetR, Mathf.Lerp(u, Ease(u), .28f)) +
                    transform.forward * (.105f * Mathf.Sin(u * Mathf.PI));
                solved = 1f;
            }
            else if (s.Other != 0f && _strokeWeight < 1f)
            {
                // Taken up and let down for both hands, the fist goes its way exactly, so that the other hand finds the shaft;
                // with a long one it passes round the hip.
                _ikTargetR = Vector3.Lerp(_hand.position, _ikTargetR, _strokeWeight) + transform.right * ((s.Other > 0f ? 0.14f : 0.05f) * Mathf.Sin(_strokeWeight * Mathf.PI));
                solved = Ease(_strokeWeight * 4f);
            }
            _ikWeightR = Mathf.Max(_ikWeightR, solved);
            _holdR = new HandHold(_ikTargetR, Vector3.zero, Vector3.zero);
            _strokeTwo = s.Other != 0f;
            if (!_strokeTwo) return;
            _strokeOther = s.Other;
            // It is on the shaft before the swing begins and lets go when the weapon is nearly down.
            _ikWeightL = Ease(_strokeWeight * 1.8f);
            _strokeUnder = s.Straight;
            PlaceOtherHand();
        }

        private static Grasp Between(Grasp a, Grasp b, float k, bool swung) => new Grasp
        {
            Fist = swung ? Vector3.Slerp(a.Fist, b.Fist, k) : Vector3.Lerp(a.Fist, b.Fist, k),
            Yaw = Mathf.Lerp(a.Yaw, b.Yaw, k), Pitch = Mathf.Lerp(a.Pitch, b.Pitch, k), Edge = Mathf.Lerp(a.Edge, b.Edge, k)
        };

        /// <summary>
        /// The other hand's place, read off the weapon as the fist holds it now: a fixed place on the handle, or wherever a
        /// long shaft passes in front of that shoulder.
        /// </summary>
        private void PlaceOtherHand()
        {
            float x;
            if (_strokeOther < 0f)
            {
                x = _strokeOther;
                // No handle left below the fist: above it, then.
                if (x < _weaponButt + 0.03f) x = _weaponButt < -0.09f ? _weaponButt + 0.03f : Mathf.Min(0.12f, _weaponEnd * 0.4f);
            }
            else
            {
                Vector3 before = _armL.position + transform.TransformDirection(new Vector3(0.08f, -0.2f, 0.3f));
                x = Mathf.Clamp(_held.InverseTransformPoint(before).x, 0.16f, _weaponEnd * 0.62f);
            }
            _ikTargetL = _held.TransformPoint(new Vector3(x, 0f, 0f));
            if (RaisingTool)
            {
                float u = Mathf.Clamp01(_strokeAt / .288f);
                float lift = Mathf.Lerp(u, Ease(u), .20f);
                Vector3 via = transform.TransformPoint(new Vector3(-.045f, 1.25f, .33f));
                Vector3 up = transform.TransformPoint(new Vector3(.185f, 1.67f, .115f));
                Vector3 end = Vector3.Lerp(up, _ikTargetL, Ease((u - .76f) / .24f));
                _ikTargetL = Vector3.Lerp(Vector3.Lerp(transform.TransformPoint(_leavingL), via, lift),
                    Vector3.Lerp(via, end, lift), lift);
                _ikWeightL = 1f;
            }
            // It takes the shaft as the forearm comes to it, the thumb towards the head of the weapon: a wrist bent square to
            // the shaft would shorten the arm. A thrust is steered from below.
            Vector3 along = _held.right, reach = -_foreL.up;
            Vector3 palm = Vector3.ProjectOnPlane(_strokeUnder ? transform.TransformDirection(new Vector3(0.45f, 1f, 0f)) :
                Vector3.Cross(along, reach) + transform.TransformDirection(new Vector3(0.24f, 0.18f, 0f)), along).normalized;
            Vector3 square = Vector3.Cross(palm, along);
            float slant = Mathf.Clamp(Mathf.Atan2(Vector3.Dot(reach, along), Vector3.Dot(reach, square)), -MostSlant, MostSlant);
            _holdL = new HandHold(_ikTargetL, palm, square * Mathf.Cos(slant) + along * Mathf.Sin(slant));
        }

        /// <summary>Turns the wrist so the shaft lies on its path. False when no blow is under way.</summary>
        private bool TurnWeapon(Transform fore, Transform wrist)
        {
            if (_strokeWeight <= 0f || _held == null) return false;
            // In a shove no edge has to lead: the fist turns round the shaft until the fingers run on from the forearm, as near as
            // the way the shaft points allows. With its top held up the wrist would be bent back on the arm.
            Quaternion line = _strokeFor == BodyAction.Shove ? Quaternion.LookRotation(_strokeLine * Vector3.forward, fore.up) : _strokeLine;
            Quaternion shaft = line * Quaternion.Euler(0f, -90f, 0f);
            Quaternion hold = _handInWrist * _held.localRotation;
            Quaternion desired = Quaternion.Slerp(wrist.rotation, shaft * Quaternion.Inverse(hold), _strokeWeight);
            TurnHand(fore, wrist, Quaternion.RotateTowards(wrist.rotation, desired, 160f));
            return true;
        }
    }
}
