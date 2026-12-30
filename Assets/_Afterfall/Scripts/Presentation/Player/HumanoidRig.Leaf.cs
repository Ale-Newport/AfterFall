using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// An infected that pounds on a door: the palms reach the wood together, slide down it and withdraw.
    /// The grip lies inside the hand, a palm's depth away from the contact surface.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>How far before the face of a leaf the grip of a hand lies that is flat on it, and from how far off the hand begins to turn to it (m).</summary>
        private const float PalmDepth = 0.035f, TurnsFrom = 0.16f;

        /// <summary>Deeper behind a leaf than this a hand is not at that leaf: the world was moved under it, or the door stands elsewhere by now (m).</summary>
        private const float NotAtIt = 1f;

        private bool _leafOn;
        private Vector3 _leafAt, _leafOut;
        private float _leafHalfWidth, _frameProud;

        /// <summary>
        /// The blow that has just begun goes at something flat: its hands stop at the face through <paramref name="point"/> that
        /// looks <paramref name="outward"/>, toward the infected (world space). It holds until that blow is over.
        /// </summary>
        public void StrikesOn(Vector3 point, Vector3 outward, float width, float frameDepth)
        {
            _leafOn = true;
            _leafAt = point;
            _leafOut = outward;
            _leafHalfWidth = width * .5f;
            _frameProud = Mathf.Max(0f, frameDepth - StructureModels.DoorLeafThickness) * .5f;
        }

        private void LeanIntoDoor(ref Pose pose)
        {
            // Shift the weight over the planted feet before solving the arms. The movement
            // trails the hand on release so the chest doesn't pull the palms off the wood.
            float distance = Vector3.Dot(transform.position - _leafAt, _leafOut);
            if (distance <= 0f || distance > 1.2f) return;
            float lean = Ease((_swing - .24f) / .23f) * Ease((1f - _swing) / .30f);
            float reach = Mathf.Clamp(distance - .70f, 0f, .14f) * lean;
            pose.Pelvis -= transform.InverseTransformDirection(_leafOut) * reach;
            pose.Pelvis.y -= reach * .25f;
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
            StopAtLeaf(-1f, _foreL.TransformPoint(new Vector3(-CharacterLayout.Grip.x, CharacterLayout.Grip.y, CharacterLayout.Grip.z)), up, ref _ikTargetL, ref _ikWeightL, ref _holdL);
            StopAtLeaf(1f, _foreR.TransformPoint(CharacterLayout.Grip), up, ref _ikTargetR, ref _ikWeightR, ref _holdR);
        }

        private void StopAtLeaf(float side, Vector3 grip, Vector3 up, ref Vector3 target, ref float weight, ref HandHold hold)
        {
            float off = Vector3.Dot(grip - _leafAt, _leafOut);
            if (off < -NotAtIt) return;
            // Keep contact across the change of direction even when a frame skips the swing peak.
            float hit = Ease((_swing - .32f) / .16f) * Ease((.92f - _swing) / .24f);
            if (off >= TurnsFrom && hit <= 0f) return;
            Vector3 across = Vector3.Cross(_leafOut, up);
            Vector3 root = transform.position - _leafAt;
            float distance = Vector3.Dot(root, _leafOut);
            if (distance <= 0f || distance > 1.2f) return;
            float x = Vector3.Dot(root, across) + side * .19f;
            // Draw the outer palm in if it would clip the trim. An infected pushed
            // further aside in a crowd can still land one hand on the jamb.
            float clear = Mathf.Max(0f, _leafHalfWidth - .14f);
            float jamb = Ease((Mathf.Abs(x) - clear - .08f) / .16f);
            x = Mathf.Lerp(Mathf.Clamp(x, -clear, clear), x, jamb);
            float depth = PalmDepth + _frameProud * Ease((Mathf.Abs(x) - _leafHalfWidth + .14f) / .09f);
            float slide = Ease((_swing - SwingContact) / .26f);
            float y = Vector3.Dot(root, up) + 1.44f - .17f * slide - side * .04f;
            Vector3 touch = _leafAt + across * x + up * y + _leafOut * depth;
            float stop = Ease((TurnsFrom - off) / (TurnsFrom - PalmDepth));
            weight = Mathf.Max(hit, stop);
            if (weight <= 0f) return;
            target = Vector3.Lerp(grip + _leafOut * Mathf.Max(0f, depth - off), touch, hit / weight);
            hold = new HandHold(target, -_leafOut, up);
        }
    }
}
