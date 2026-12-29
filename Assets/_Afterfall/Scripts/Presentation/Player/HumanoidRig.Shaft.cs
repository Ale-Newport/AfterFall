using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What is carried in the hand and is no short tool: a long shaft (a shovel, a sledgehammer, a spear) is held near its middle
    /// and trails beside the leg, its head forward and down; a book or a board is held under its lower edge, against the forearm.
    /// The strokes take a shaft at its end: the hand slides there as the blow begins and back when it is over.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>From this length on a tool is carried by the middle of its shaft (metres), and where along it the fist holds it (0: the butt).</summary>
        private const float LongTool = 0.9f, BalanceAt = 0.4f;

        /// <summary>Which way a carried shaft points from the fist of a hanging arm: forward, and this far down (degrees).</summary>
        private const float ShaftDown = 34f;

        /// <summary>How far the lower edge of something flat lies below the middle of the palm: in the bend of the fingers (metres).</summary>
        private const float FingerBend = 0.045f;

        /// <summary>How far off the hollow of the palm something flat lies: on the ball of the thumb and the pads of the fingers (metres).</summary>
        private const float OffPalm = 0.02f;

        private float _balance;
        private bool _flat;

        /// <summary>Whether the tool in the hand is a long one, carried by the middle of its shaft.</summary>
        public bool Trails => _balance > 0f;

        /// <summary>Finds out how the new thing in the fist is carried, once it has been measured.</summary>
        private void Balance()
        {
            float length = _weaponEnd - _weaponButt;
            _balance = 0f;
            if (_gun || _umbrellaUp || _flat || _carry != Carry.Fist || length < LongTool) return;
            _balance = Mathf.Max(0.05f, _weaponButt + BalanceAt * length);
            _held.localRotation = _atRest = Quaternion.Euler(ShaftDown, 0f, 0f) * Quaternion.Euler(0f, -90f, 0f);
        }

        /// <summary>Slides a long shaft through the fist: held by its middle at rest, by its end in a blow.</summary>
        private void SlideShaft()
        {
            if (_balance <= 0f || _held == null) return;
            float atEnd = _act == BodyAction.Shove ? 0f : _strokeWeight;
            _held.localPosition = _held.localRotation * new Vector3(-_balance * (1f - atEnd), 0f, 0f);
        }

        /// <summary>Lays something flat into the hand: its back in the palm, its head to the thumb, its lower long edge in the bend of the fingers.</summary>
        private void LayFlat(Transform model, Bounds b)
        {
            // The held thing's +Z leads out of the palm, its +Y up the forearm.
            Quaternion lie = Quaternion.LookRotation(Vector3.right, Vector3.forward);
            _flat = b.extents.x > 0.055f && b.extents.y < 0.05f;
            model.localRotation = lie;
            model.localPosition = lie * -b.center + new Vector3(0f, _flat ? b.extents.x - FingerBend : 0f, b.extents.y - SkinnedBody.GraspDepth + (_flat ? OffPalm : 0f));
        }

        /// <summary>The arm that carries a long shaft or something flat hangs down beside the leg, swinging less than an empty one.</summary>
        private Pose TrailArm(Pose p, float swing, float run)
        {
            p.ArmR = new Vector3((_flat ? -4f : -2f) - swing * 0.4f - _crouch * 30f, 0f, _flat ? 11f : 13f);
            p.ForeR = -(_flat ? 20f : 14f) - run * 25f - _crouch * 22f;
            return p;
        }
    }
}
