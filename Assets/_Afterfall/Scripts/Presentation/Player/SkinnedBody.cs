using System.Collections.Generic;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Drives a skinned MPFB model (game-engine rig: pelvis, spine_01–03, neck_01, head, clavicles,
    /// arms, hands, thighs, calves, feet) from <see cref="HumanoidRig"/>'s procedural joints, which
    /// stay invisible. At bind time the model is turned to face +Z, scaled so its legs are as long as
    /// the procedural legs (so the foot IK still plants its feet) and set on the ground; arm and leg
    /// bones are re-aimed along the procedural limbs (the model stands in an A-pose). Every frame each
    /// bone takes its driver joint's change of rotation since rest; the spine and neck blend between
    /// neighbouring joints, and the pelvis follows the procedural pelvis.
    /// </summary>
    public sealed partial class SkinnedBody
    {
        private struct Link
        {
            public Transform Bone, A, B;
            public float T;
            public Quaternion RestA, RestB, RestBone;
        }

        /// <summary>The procedural joints that drive the model.</summary>
        public struct Joints
        {
            public Transform Body, Chest, Head, ArmL, ArmR, ForeL, ForeR, WristL, WristR, LegL, LegR, ShinL, ShinR, FootL, FootR, Hand;
        }

        private readonly List<Link> _links = new List<Link>();
        private Transform _pelvis, _body;
        private Vector3 _pelvisOffset;
        private Transform _upperL, _upperR, _lowerL, _lowerR;

        // A folded elbow leaves little room for a difference between the rig and the model.
        // Measure the animated bones after Sync, including the hand's oriented offset.
        internal Vector3 WristTarget(bool right, Vector3 grip, out Vector3 shoulder, out float upper, out float lower)
        {
            Transform marker = right ? Grip : GripL;
            Vector3 elbow = (right ? _lowerR : _lowerL).position;
            Vector3 hand = marker.parent.position;
            shoulder = (right ? _upperR : _upperL).position;
            upper = Vector3.Distance(shoulder, elbow);
            lower = Vector3.Distance(elbow, hand);
            return grip - (marker.position - hand);
        }

        /// <summary>The middle of a handle closed into a hand: before the palm, where the fingers begin (metres off the bones).</summary>
        public const float GraspDepth = 0.027f;

        private static Vector3 InGrasp(Transform hand, Transform knuckle, Vector3 palm) =>
            Vector3.Lerp(hand.position, knuckle.position, 0.88f) + hand.TransformDirection(palm) * GraspDepth;

        /// <summary>The grip in the model's right hand (held items hang here).</summary>
        public Transform Grip { get; private set; }

        /// <summary>The middle of the model's left palm (where the left hand takes hold).</summary>
        public Transform GripL { get; private set; }

        /// <summary>The model's chest bone (gear such as a backpack hangs here).</summary>
        public Transform Chest { get; private set; }

        /// <summary>The model's head with all that grows on it.</summary>
        public Transform Head { get; private set; }

        /// <summary>The model's neck, which carries the head; skin and long hair hang on both.</summary>
        public Transform Neck { get; private set; }

        /// <summary>Binds <paramref name="model"/> (a child of <paramref name="rig"/>) to the joints at rest; null if bones are missing.</summary>
        public static SkinnedBody Bind(Transform rig, Transform model, Joints j, bool articulate = false)
        {
            var bones = new Dictionary<string, Transform>();
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) bones[t.name] = t;
            string[] needed =
            {
                "pelvis", "spine_01", "spine_02", "spine_03", "neck_01", "head", "clavicle_l", "clavicle_r", "upperarm_l", "upperarm_r",
                "lowerarm_l", "lowerarm_r", "hand_l", "hand_r", "middle_01_r", "thigh_l", "thigh_r", "calf_l", "calf_r", "foot_l", "foot_r", "ball_l"
            };
            foreach (string n in needed)
                if (!bones.ContainsKey(n))
                {
                    Debug.LogWarning($"[Afterfall] Character model {model.name} has no bone '{n}'; using the procedural body.");
                    return null;
                }
            Transform B(string n) => bones[n];

            // Stand it up, face it along +Z, size its legs to the procedural legs and put it on the ground.
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            model.localScale = Vector3.one;
            Vector3 up = B("head").position - B("pelvis").position;
            model.rotation = Quaternion.FromToRotation(up, rig.up) * model.rotation;
            Vector3 toe = Vector3.ProjectOnPlane(B("ball_l").position - B("foot_l").position, rig.up);
            if (toe.sqrMagnitude > 1e-6f) model.rotation = Quaternion.FromToRotation(toe, rig.forward) * model.rotation;
            float leg = Vector3.Distance(B("thigh_l").position, B("calf_l").position) + Vector3.Distance(B("calf_l").position, B("foot_l").position);
            model.localScale = Vector3.one * ((CharacterLayout.Thigh + CharacterLayout.Shin) / Mathf.Max(0.1f, leg));
            Vector3 pelvis = rig.InverseTransformPoint(B("pelvis").position);
            float ankle = rig.InverseTransformPoint(B("foot_l").position).y;
            model.localPosition = new Vector3(-pelvis.x, CharacterLayout.AnkleY - ankle, -pelvis.z);

            var body = new SkinnedBody { _pelvis = B("pelvis"), _body = j.Body, Chest = B("spine_03"), Head = B("head"), Neck = B("neck_01") };
            body._pelvisOffset = j.Body.InverseTransformPoint(B("pelvis").position);
            body._upperL = B("upperarm_l");
            body._upperR = B("upperarm_r");
            body._lowerL = B("lowerarm_l");
            body._lowerR = B("lowerarm_r");
            body.Add(B("pelvis"), j.Body);
            body.Add(B("spine_01"), j.Body);
            body.Add(B("spine_02"), j.Body, j.Chest, 0.5f);
            body.Add(B("spine_03"), j.Chest);
            body.Add(B("neck_01"), j.Chest, j.Head, 0.5f);
            body.Add(B("head"), j.Head);
            foreach (string s in new[] { "l", "r" })
            {
                bool left = s == "l";
                Transform arm = left ? j.ArmL : j.ArmR, fore = left ? j.ForeL : j.ForeR;
                Transform wrist = (left ? j.WristL : j.WristR) ?? fore;
                Transform thigh = left ? j.LegL : j.LegR, shin = left ? j.ShinL : j.ShinR, foot = left ? j.FootL : j.FootR;
                body.Add(B("clavicle_" + s), j.Chest);
                body.AddAimed(B("upperarm_" + s), B("lowerarm_" + s), arm);
                Quaternion foreAim = body.AddAimed(B("lowerarm_" + s), B("hand_" + s), fore);
                body.Add(B("hand_" + s), wrist, null, 0f, foreAim);
                body.BindHand(bones, B("hand_" + s), s, wrist, foreAim, articulate);
                body.AddAimed(B("thigh_" + s), B("calf_" + s), thigh);
                body.AddAimed(B("calf_" + s), B("foot_" + s), shin);
                body.Add(B("foot_" + s), foot);
                if (articulate) body.BindLeg(left, rig, B("thigh_" + s), B("calf_" + s), B("foot_" + s));
            }

            // The grip: in the right palm, turned so held items sit as they did in the procedural fist.
            Link hand = body._links.Find(l => l.Bone == B("hand_r"));
            var grip = new GameObject("Grip").transform;
            grip.SetParent(B("hand_r"), false);
            grip.position = InGrasp(B("hand_r"), B("middle_01_r"), body._palmR);
            // The model's hand is rolled about its own length against the procedural one: a handle lies across the palm, not aslant.
            Quaternion roll = Quaternion.LookRotation(body.FingersR, body.PalmR) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.down, Vector3.left));
            Quaternion wristR = (j.WristR ?? j.ForeR).rotation;
            grip.localRotation = Quaternion.Inverse(hand.RestBone) * wristR * roll * Quaternion.Inverse(wristR) * j.Hand.rotation;
            body.Grip = grip;
            var gripL = new GameObject("GripL").transform;
            gripL.SetParent(B("hand_l"), false);
            gripL.position = bones.TryGetValue("middle_01_l", out Transform midL) ? InGrasp(B("hand_l"), midL, body._palmL) : B("hand_l").position;
            body.GripL = gripL;
            return body;
        }

        private struct Finger
        {
            public Transform[] Bones;
            public Quaternion[] Rest;
            public bool Thumb;
        }

        private readonly List<Finger> _fingersL = new List<Finger>(), _fingersR = new List<Finger>();
        private Transform _wristL, _wristR;

        // The way out of the palms in the hand bones' own space.
        private Vector3 _palmL, _palmR;

        /// <summary>Which way the left and right palms face, in their wrist joints' space.</summary>
        public Vector3 PalmL { get; private set; } = Vector3.right;
        public Vector3 PalmR { get; private set; } = Vector3.left;

        /// <summary>Which way the left and right fingers point, in their wrist joints' space.</summary>
        public Vector3 FingersL { get; private set; } = Vector3.down;
        public Vector3 FingersR { get; private set; } = Vector3.down;

        /// <summary>
        /// Works out where the palm faces and the fingers point (from the middle finger and the thumb, so it
        /// holds whatever the model's rest pose), in the wrist joint's space, and keeps the finger chains for curling.
        /// </summary>
        private void BindHand(Dictionary<string, Transform> bones, Transform hand, string s, Transform wrist, Quaternion aim, bool articulate)
        {
            bool right = s == "r";
            if (!bones.TryGetValue("middle_01_" + s, out Transform mid)) return;
            Transform thumb = bones.TryGetValue("thumb_02_" + s, out Transform t2) ? t2 : bones.TryGetValue("thumb_01_" + s, out Transform t1) ? t1 : null;
            Vector3 f = mid.position - hand.position;
            if (thumb != null && f.sqrMagnitude > 1e-8f)
            {
                // The thumb stands out of the palm. Measure the roll across the knuckles instead.
                Vector3 across = articulate && bones.TryGetValue("index_01_" + s, out Transform index) && bones.TryGetValue("pinky_01_" + s, out Transform little)
                    ? index.position - little.position : thumb.position - hand.position;
                Vector3 t = Vector3.ProjectOnPlane(across, f);
                // Palms facing the thighs, thumbs point forward: the palm is f × t on the right, t × f on the left.
                Vector3 n = right ? Vector3.Cross(f, t) : Vector3.Cross(t, f);
                if (n.sqrMagnitude > 1e-8f)
                {
                    Vector3 outward = hand.InverseTransformDirection(n.normalized);
                    if (right) _palmR = outward;
                    else _palmL = outward;
                    Vector3 fl = wrist.InverseTransformDirection(aim * f).normalized;
                    Vector3 nl = Vector3.ProjectOnPlane(wrist.InverseTransformDirection(aim * n), fl).normalized;
                    if (right)
                    {
                        FingersR = fl;
                        PalmR = nl;
                        _wristR = wrist;
                    }
                    else
                    {
                        FingersL = fl;
                        PalmL = nl;
                        _wristL = wrist;
                    }
                }
            }
            List<Finger> list = right ? _fingersR : _fingersL;
            foreach (string name in new[] { "thumb", "index", "middle", "ring", "pinky" })
            {
                var chain = new List<Transform>();
                for (int i = 1; i <= 3; i++)
                    if (bones.TryGetValue($"{name}_0{i}_{s}", out Transform b)) chain.Add(b);
                if (chain.Count == 0) continue;
                list.Add(new Finger
                {
                    Bones = chain.ToArray(),
                    Rest = chain.ConvertAll(x => x.localRotation).ToArray(),
                    Thumb = name == "thumb"
                });
            }
        }

        /// <summary>
        /// Curls the fingers toward the palm: 0 open as modelled, about 0.3 relaxed, 0.6 a loose fist,
        /// 0.85 closed round a handle, 0.95 a fist to strike with. Call after <see cref="Sync"/>.
        /// </summary>
        public void Curl(float left, float right)
        {
            CurlHand(_fingersL, _wristL, FingersL, PalmL, left);
            CurlHand(_fingersR, _wristR, FingersR, PalmR, right);
        }

        private static readonly float[] KnuckleBend = { 60f, 92f, 62f };
        private static readonly float[] ThumbBend = { 12f, 28f, 30f };

        /// <summary>
        /// Which way the thumb's three joints point round a handle (along the fingers, out of the palm, to the thumb's side): it
        /// comes from below the handle and closes over the fingers; and across the closed fingers with nothing in the fist.
        /// </summary>
        private static readonly Vector3[] ThumbRound = { new Vector3(0.45f, 0.75f, 0.45f), new Vector3(0.75f, 0.62f, -0.05f), new Vector3(0.8f, 0.1f, -0.45f) };
        private static readonly Vector3[] ThumbAcross = { new Vector3(0.5f, 0.72f, 0.4f), new Vector3(0.62f, 0.55f, -0.35f), new Vector3(0.35f, 0.1f, -0.85f) };

        private static void CurlHand(List<Finger> fingers, Transform wrist, Vector3 fingersLocal, Vector3 palmLocal, float amount)
        {
            if (wrist == null || fingers.Count == 0) return;
            Vector3 f = wrist.TransformDirection(fingersLocal), n = wrist.TransformDirection(palmLocal);
            // Rotating about f × n turns the fingers toward the palm.
            Vector3 axis = Vector3.Cross(f, n);
            if (axis.sqrMagnitude < 1e-8f) return;
            axis.Normalize();
            foreach (Finger finger in fingers)
            {
                for (int i = 0; i < finger.Bones.Length; i++) finger.Bones[i].localRotation = finger.Rest[i];
                if (amount <= 0.001f) continue;
                float[] bend = finger.Thumb ? ThumbBend : KnuckleBend;
                for (int i = 0; i < finger.Bones.Length; i++)
                    finger.Bones[i].rotation = Quaternion.AngleAxis(bend[Mathf.Min(i, bend.Length - 1)] * amount, axis) * finger.Bones[i].rotation;
                if (!finger.Thumb || amount < 0.55f || finger.Bones.Length < 3) continue;
                // In a fist, or round a handle, the thumb closes over the fingers instead of standing up from them.
                Vector3 side = Vector3.Dot(axis, finger.Bones[0].position - wrist.position) > 0f ? axis : -axis;
                float round = Mathf.Min(1f, (amount - 0.55f) / 0.3f), empty = Mathf.Clamp01((amount - 0.85f) * 10f);
                for (int i = 0; i < 3; i++)
                {
                    Transform joint = finger.Bones[i];
                    Vector3 to = Vector3.Lerp(ThumbRound[i], ThumbAcross[i], empty), points = i < 2 ? finger.Bones[i + 1].position - joint.position : joint.up;
                    joint.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(points, f * to.x + n * to.y + side * to.z), round) * joint.rotation;
                }
            }
        }

        private void Add(Transform bone, Transform a, Transform b = null, float t = 0f, Quaternion? aim = null)
        {
            _links.Add(new Link
            {
                Bone = bone, A = a, B = b, T = t,
                RestA = a.rotation, RestB = b != null ? b.rotation : Quaternion.identity,
                RestBone = (aim ?? Quaternion.identity) * bone.rotation
            });
        }

        /// <summary>A limb bone re-aimed at rest from its own direction (to its child) onto the joint's (down its −Y); returns that turn.</summary>
        private Quaternion AddAimed(Transform bone, Transform child, Transform joint)
        {
            Quaternion aim = Quaternion.FromToRotation(child.position - bone.position, -joint.up);
            Add(bone, joint, null, 0f, aim);
            return aim;
        }

        /// <summary>Poses the model from the joints (call after the joints are posed).</summary>
        public void Sync()
        {
            if (_pelvis == null) return;
            _pelvis.position = _body.TransformPoint(_pelvisOffset);
            for (int i = 0; i < _links.Count; i++)
            {
                Link l = _links[i];
                Quaternion delta = l.A.rotation * Quaternion.Inverse(l.RestA);
                if (l.B != null) delta = Quaternion.Slerp(delta, l.B.rotation * Quaternion.Inverse(l.RestB), l.T);
                l.Bone.rotation = delta * l.RestBone;
            }
        }
    }
}
