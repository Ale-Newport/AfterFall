using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// An infected that pounds on a door: its palms come down flat on the leaf and slide down it. The swing itself knows of no
    /// door, so a hand that would go through the leaf is held at its face for as long as it would.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>How far before the face of a leaf the grip of a hand lies that is flat on it, and from how far off the hand begins to turn to it (m).</summary>
        private const float PalmDepth = 0.035f, TurnsFrom = 0.16f;

        /// <summary>Deeper behind a leaf than this a hand is not at that leaf: the world was moved under it, or the door stands elsewhere by now (m).</summary>
        private const float NotAtIt = 1f;

        private bool _leafOn;
        private Vector3 _leafAt, _leafOut;

        /// <summary>
        /// The blow that has just begun goes at something flat: its hands stop at the face through <paramref name="point"/> that
        /// looks <paramref name="outward"/>, toward the infected (world space). It holds until that blow is over.
        /// </summary>
        public void StrikesOn(Vector3 point, Vector3 outward)
        {
            _leafOn = true;
            _leafAt = point;
            _leafOut = outward;
        }

        private void PlacePoundingHands()
        {
            if (!_leafOn) return;
            if (_swing < 0f || !_shambling || _dead || _down)
            {
                _leafOn = false;
                return;
            }
            Vector3 up = Vector3.ProjectOnPlane(transform.up, _leafOut).normalized;
            StopAtLeaf(_foreL.TransformPoint(new Vector3(-CharacterLayout.Grip.x, CharacterLayout.Grip.y, CharacterLayout.Grip.z)), up, ref _ikTargetL, ref _ikWeightL, ref _holdL);
            StopAtLeaf(_foreR.TransformPoint(CharacterLayout.Grip), up, ref _ikTargetR, ref _ikWeightR, ref _holdR);
        }

        private void StopAtLeaf(Vector3 grip, Vector3 up, ref Vector3 target, ref float weight, ref HandHold hold)
        {
            float off = Vector3.Dot(grip - _leafAt, _leafOut);
            if (off > TurnsFrom || off < -NotAtIt) return;
            target = grip + _leafOut * Mathf.Max(0f, PalmDepth - off);
            weight = Ease((TurnsFrom - off) / (TurnsFrom - PalmDepth));
            hold = new HandHold(target, -_leafOut, up);
        }
    }
}
