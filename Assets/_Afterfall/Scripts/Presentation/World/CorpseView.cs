using System.Collections.Generic;
using Afterfall.Domain.Corpses;
using Afterfall.Services;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A body that lies there: motionless copies of the meshes it had (<see cref="HumanoidRig.CopyStill"/>), without bones, agent
    /// or anything done in a frame. Whoever moves it lays it out anew.
    /// </summary>
    public sealed class CorpseView : EntityView, IInteractable
    {
        /// <summary>How far to the sides a body can be reached (m), and up.</summary>
        private const float ReachWidth = 0.95f, ReachHeight = 0.5f;

        private readonly List<Mesh> _baked = new List<Mesh>();
        private Vector3 _middle;
        private Afterfall.Core.Vec3 _at;
        private bool _held;
        private PyreView _pyre;

        /// <summary>Copies <paramref name="rig"/>, which lies where <paramref name="c"/> does.</summary>
        internal static CorpseView Create(Transform parent, CorpseState c, HumanoidRig rig)
        {
            var go = new GameObject("Body") { layer = Layers.Character };
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(rig.transform.parent.position, rig.transform.parent.rotation);
            var view = go.AddComponent<CorpseView>();
            view.Id = c.Id;
            view._at = c.Position;
            view._held = c.Held;
            view._middle = go.transform.InverseTransformPoint(rig.ChestPosition);
            rig.CopyStill(go.transform, view._baked);
            view._reachLeft = Mathf.Max(0f, -Mathf.Min(view.Aside(rig.GripPoint(false)), view.Aside(rig.GripPoint(true))));
            view._reachRight = Mathf.Max(0f, Mathf.Max(view.Aside(rig.GripPoint(false)), view.Aside(rig.GripPoint(true))));
            view._limbs = rig.LimbsIn(go.transform);
            view._head = c.OnFace ? 1f : -1f;
            if (!c.Held) LyingBodies.Add(go.transform, c.OnFace);
            var reach = new GameObject("Reach") { layer = Layers.Interactable };
            reach.transform.SetParent(go.transform, false);
            var box = reach.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = new Vector3(0f, ReachHeight * 0.5f, (c.OnFace ? 0.5f : -0.5f) * CorpseRules.Length);
            box.size = new Vector3(ReachWidth, ReachHeight, CorpseRules.Length + 0.1f);
            return view;
        }

        // How far to either side of its middle the hands lie.
        private float _reachLeft, _reachRight;

        private float Aside(Vector3 world) => transform.InverseTransformPoint(world).x;

        /// <summary>A place on the ground beside the body, on the side of <paramref name="from"/> and clear of the arm that lies out there: where a grave is begun.</summary>
        internal Vector3 GroundBeside(Vector3 from)
        {
            Vector3 middle = Middle, across = transform.right;
            across.y = 0f;
            across.Normalize();
            float side = Vector3.Dot(from - middle, across) < 0f ? -1f : 1f, arm = side < 0f ? _reachLeft : _reachRight;
            return middle + across * (side * (Mathf.Max(0.35f, arm + 0.1f) + 0.2f));
        }

        private List<KneelRules.Limb> _limbs;
        private float _head;
        private KneelRules.Place? _kneelLeft, _kneelRight;

        /// <summary>
        /// Where somebody who comes from <paramref name="from"/> kneels beside it, on that side and on none of its limbs, and
        /// <paramref name="pockets"/>, what their hands go for there (<see cref="KneelRules"/>).
        /// </summary>
        internal Vector3 KneelBeside(Vector3 from, out Vector3 pockets)
        {
            bool right = Aside(from) >= _middle.x;
            var chest = new Afterfall.Core.Vec3(_middle.x, _middle.y, _middle.z);
            KneelRules.Place at = right ? _kneelRight ??= KneelRules.Choose(chest, _limbs, 1f, _head) : _kneelLeft ??= KneelRules.Choose(chest, _limbs, -1f, _head);
            pockets = transform.TransformPoint(at.Hands.ToOffset());
            return transform.TransformPoint(at.Spot.ToOffset());
        }

        /// <summary>The body has been taken up, put down or moved since it was laid out here.</summary>
        internal bool Outdated(CorpseState c) => _held != c.Held || (!c.Held && Afterfall.Core.Vec3.Distance(_at, c.Position) > 0.01f);

        /// <summary>Whether it is being dragged along.</summary>
        internal bool InTow => _held;

        /// <summary>Its ankles stay in the hands of whoever drags it; the state behind it moves in steps, so the view glides after.</summary>
        internal void Follow(CorpseState c, Transform by, float dt)
        {
            float k = 1f - Mathf.Exp(-25f * dt);
            transform.SetPositionAndRotation(Vector3.Lerp(transform.position, by.position + by.forward * HumanoidRig.HaulAhead, k), Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, c.Yaw, 0f), k));
        }

        internal void Burn(GameController gc, CorpseState c)
        {
            if (_pyre == null) _pyre = PyreView.Light(gc, this, c);
        }

        /// <summary>The middle of its chest (world).</summary>
        public Vector3 Middle => transform.TransformPoint(_middle);

        public bool HoldToInteract => true;
        public bool PrimaryHarvests => false;
        public Vector3 FocusPoint => Middle;

        public string Prompt(GameController gc) => gc.Session.World.Corpses.TryGetValue(Id, out CorpseState c) ? gc.BodyPrompt(c) : null;

        public void Interact(GameController gc) => gc.TouchBody(this, 0f);

        public void InteractHeld(GameController gc, float dt) => gc.TouchBody(this, dt);

        private void OnDestroy()
        {
            LyingBodies.Remove(transform);
            foreach (Mesh m in _baked) Destroy(m);
        }
    }
}
