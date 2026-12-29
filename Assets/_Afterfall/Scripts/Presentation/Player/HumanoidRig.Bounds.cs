using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What is drawn of a skinned body is culled by boxes that fit someone standing and stay where the model's root is, each part
    /// by a box of its own. In front of one that crawls, lies, sits or bends down, the hair, the hands and the shadow went out of
    /// the picture while the rest was in it. Here every part gets the same box, and it follows the body into every pose: as soon
    /// as the head, a hand, a knee or a foot leaves it, it is stretched to where that is.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>From the middle of an outermost joint to the farthest thing that hangs on it (fingertips, toes, long hair, a hat).</summary>
        private const float JointReach = 0.34f;

        /// <summary>How much farther a box goes when it must grow, so that it does not grow again in the next frame.</summary>
        private const float BoxSpare = 0.2f;

        /// <summary>The parts whose boxes hang on the same bone.</summary>
        private sealed class PartBox
        {
            public Transform Root;
            public readonly List<SkinnedMeshRenderer> Parts = new List<SkinnedMeshRenderer>();
            public Bounds Upright, Now;
        }

        private List<PartBox> _boxes;
        private Transform[] _outermost;

        /// <summary>The joints nothing of the body lies far outside of.</summary>
        private Transform[] Outermost => _outermost ??= new[] { _body, _head, _wristL, _wristR, _footL, _footR, _shinL, _shinR, _foreL, _foreR };

        /// <summary>Stretches the boxes over the body as it is posed now, where it has left them. Called after every pose.</summary>
        private void FitBoxes()
        {
            if (_skin == null) return;
            if (_boxes == null) MeasureBoxes();
            foreach (PartBox box in _boxes)
            {
                if (box.Root == null) continue;
                Matrix4x4 into = box.Root.worldToLocalMatrix;
                // The model is scaled to the rig's legs, and what hangs on its bones with it.
                float unit = new Vector3(into.m00, into.m10, into.m20).magnitude;
                Vector3 min = box.Now.min, max = box.Now.max;
                bool left = false;
                foreach (Transform joint in Outermost)
                {
                    Vector3 at = into.MultiplyPoint3x4(joint.position);
                    left |= Stretch(ref min.x, ref max.x, at.x, unit) | Stretch(ref min.y, ref max.y, at.y, unit) | Stretch(ref min.z, ref max.z, at.z, unit);
                }
                if (!left) continue;
                box.Now.SetMinMax(min, max);
                Put(box);
            }
        }

        private static bool Stretch(ref float min, ref float max, float at, float unit)
        {
            float reach = JointReach * unit;
            bool below = at - reach < min, above = at + reach > max;
            if (below) min = at - reach - BoxSpare * unit;
            if (above) max = at + reach + BoxSpare * unit;
            return below || above;
        }

        /// <summary>The boxes the model came with, put together: one for everything that hangs on the same bone.</summary>
        private void MeasureBoxes()
        {
            _boxes = new List<PartBox>();
            foreach (Renderer r in _renderers)
            {
                if (!(r is SkinnedMeshRenderer part)) continue;
                Transform root = part.rootBone != null ? part.rootBone : part.transform;
                PartBox box = _boxes.Find(b => b.Root == root);
                if (box == null) _boxes.Add(box = new PartBox { Root = root, Upright = part.localBounds });
                else box.Upright.Encapsulate(part.localBounds);
                box.Parts.Add(part);
            }
            BoxUpright();
        }

        private static void Put(PartBox box)
        {
            foreach (SkinnedMeshRenderer part in box.Parts)
                if (part != null) part.localBounds = box.Now;
        }

        /// <summary>At the beginning of a fall: the boxes go at once to where the body will lie.</summary>
        private void BoxLying() => FitBoxes();

        /// <summary>Back to the size of someone standing.</summary>
        private void BoxUpright()
        {
            if (_boxes == null) return;
            foreach (PartBox box in _boxes)
            {
                box.Now = box.Upright;
                Put(box);
            }
        }

        /// <summary>Whether everything drawn of the body is in the picture of a camera that looks at any of it: head, hands and feet are in every box.</summary>
        internal bool Boxed()
        {
            foreach (Renderer r in _renderers)
                if (r is SkinnedMeshRenderer s)
                    foreach (Transform joint in Outermost)
                        if (!s.bounds.Contains(joint.position)) return false;
            return true;
        }
    }
}
