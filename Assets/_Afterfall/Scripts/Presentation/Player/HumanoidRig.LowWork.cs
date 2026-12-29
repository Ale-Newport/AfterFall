using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Work on something at the ground, crouched: a bed that is sown, a plant that is pulled, wood laid round a body. The pose bends
    /// the trunk down, and the hands are solved onto the work, over it and between the knees, never at the survivor's own shins.
    /// And work over an edge, in the trunk of a car or under its hood: there too the pose alone ends before the place.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>The middle of the work in the body's own space: at the target, as far as crouched arms reach.</summary>
        private Vector3 LowTarget()
        {
            if (!_actHasTarget) return new Vector3(0.05f, 0.25f, 0.5f);
            Vector3 l = transform.InverseTransformPoint(_actTarget);
            return new Vector3(Mathf.Clamp(l.x, -0.1f, 0.25f), Mathf.Clamp(l.y + 0.1f, 0.24f, 0.7f), Mathf.Clamp(l.z, 0.46f, 0.6f));
        }

        private void PlaceLowHands()
        {
            if (_act != BodyAction.Harvest || _dead || _down || _seated) return;
            float t = Mathf.Clamp01(_actT / BodyActions.Duration(_act)), weight = Env(t, 0.25f, 0.25f) * _actWeight;
            if (weight <= 0f) return;
            // Down to it, about it, and two pulls up.
            float turn = t * Mathf.PI * 2f, pull = Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 4f)) * 0.08f;
            Vector3 work = LowTarget();
            Vector3 right = work + new Vector3(0.1f, Mathf.Sin(turn * 2f) * 0.02f + pull, Mathf.Cos(turn) * 0.05f);
            Vector3 left = work + new Vector3(-0.08f, Mathf.Cos(turn * 2f) * 0.02f, -Mathf.Cos(turn) * 0.04f);
            Vector3 fingers = transform.TransformDirection(new Vector3(0f, -0.6f, 0.8f));
            _holdR = new HandHold(transform.TransformPoint(right), _heldItem.Length > 0 ? Vector3.zero : Vector3.down, _heldItem.Length > 0 ? Vector3.zero : fingers);
            _holdL = new HandHold(transform.TransformPoint(left), Vector3.down, fingers);
            _ikTargetR = _holdR.Point;
            _ikTargetL = _holdL.Point;
            _ikWeightR = _ikWeightL = weight;
        }

        /// <summary>Whether both hands are at a place that was given for them, to search in it or to work at it.</summary>
        private bool WithinPlace => _actTrack != null && (_act == BodyAction.Search || _act == BodyAction.Repair) && !_dead && !_down && !_seated;

        private void PlaceHandsWithin()
        {
            if (!WithinPlace || _actWeight <= 0f) return;
            // Whoever could not get up to it (a wall right behind the car) does not stretch after it: the pose alone goes on.
            Vector3 off = _actTarget - transform.position;
            float near = Mathf.InverseLerp(1.35f, 1.1f, Mathf.Sqrt(off.x * off.x + off.z * off.z));
            if (near <= 0f) return;
            // One moves about while the other steadies what it found, and by turns.
            float turn = Mathf.Repeat(_actT / BodyActions.Duration(_act), 1f) * Mathf.PI * 2f, wide = _act == BodyAction.Search ? 1f : 0.5f;
            Vector3 ahead = Vector3.ProjectOnPlane(_actFingers, Vector3.up).normalized, aside = Vector3.Cross(Vector3.up, ahead);
            Vector3 right = _actTarget + aside * (0.12f + Mathf.Sin(turn) * 0.05f * wide) + Vector3.up * (Mathf.Cos(turn) * 0.03f) + ahead * (Mathf.Cos(turn) * 0.04f * wide);
            Vector3 left = _actTarget - aside * (0.12f + Mathf.Sin(turn + 1.6f) * 0.05f * wide) - Vector3.up * (Mathf.Cos(turn + 1.6f) * 0.03f) + ahead * (Mathf.Sin(turn) * 0.04f * wide);
            bool tool = _heldItem.Length > 0;
            _holdR = new HandHold(right, tool ? Vector3.zero : _actPalm, tool ? Vector3.zero : _actFingers);
            _holdL = new HandHold(left, _actPalm, _actFingers);
            _ikTargetR = right;
            _ikTargetL = left;
            _ikWeightR = _ikWeightL = _actWeight * near;
        }
    }
}
