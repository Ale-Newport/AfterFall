using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// What is drawn of a skinned body is culled by boxes that fit someone standing and stay where the model's root is. Close to
    /// one that lies, the head, the hair and the hands were left out while their shadows still fell on the ground: from the
    /// beginning of a fall until the body stands again the boxes reach to where it lies as well.
    /// </summary>
    public sealed partial class HumanoidRig
    {
        /// <summary>From the middle of a joint to the farthest thing that hangs on it (fingertips, a hat).</summary>
        private const float JointReach = 0.32f;

        private readonly List<SkinnedMeshRenderer> _boxed = new List<SkinnedMeshRenderer>();
        private readonly List<Bounds> _upright = new List<Bounds>();

        /// <summary>Stretches the boxes over the joints as they are posed now.</summary>
        private void BoxLying()
        {
            if (_skin == null) return;
            if (_boxed.Count == 0)
                foreach (Renderer r in _renderers)
                    if (r is SkinnedMeshRenderer s)
                    {
                        _boxed.Add(s);
                        _upright.Add(s.localBounds);
                    }
            for (int i = 0; i < _boxed.Count; i++)
            {
                SkinnedMeshRenderer s = _boxed[i];
                if (s == null) continue;
                Transform root = s.rootBone != null ? s.rootBone : s.transform;
                Bounds b = _upright[i];
                Reach(ref b, root, _body.position);
                foreach (Transform joint in Joints) Reach(ref b, root, joint.position);
                s.localBounds = b;
            }
        }

        private static void Reach(ref Bounds b, Transform root, Vector3 joint)
        {
            for (int corner = 0; corner < 8; corner++)
                b.Encapsulate(root.InverseTransformPoint(joint + new Vector3((corner & 1) - 0.5f, (corner >> 1 & 1) - 0.5f, (corner >> 2) - 0.5f) * (JointReach * 2f)));
        }

        private void BoxUpright()
        {
            for (int i = 0; i < _boxed.Count; i++)
                if (_boxed[i] != null) _boxed[i].localBounds = _upright[i];
        }

        /// <summary>Whether everything drawn of the body is in the picture of a camera that looks at the joints: head, hands and feet are in every box.</summary>
        internal bool Boxed()
        {
            foreach (Renderer r in _renderers)
                if (r is SkinnedMeshRenderer s)
                    foreach (Transform joint in Joints)
                        if (!s.bounds.Contains(joint.position)) return false;
            return true;
        }
    }
}
