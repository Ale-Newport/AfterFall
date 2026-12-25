using System.Collections.Generic;
using Afterfall.Domain.Corpses;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// A body that lies there: motionless copies of the meshes it had (<see cref="HumanoidRig.CopyStill"/>), without bones, agent
    /// or anything done in a frame. Whoever moves it lays it out anew.
    /// </summary>
    public sealed class CorpseView : EntityView
    {
        private readonly List<Renderer> _parts = new List<Renderer>();
        private readonly List<Mesh> _baked = new List<Mesh>();
        private static readonly List<Renderer> Nothing = new List<Renderer>();
        private Vector3 _middle;
        private Afterfall.Core.Vec3 _at;
        private bool _held, _inRoom;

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
            rig.CopyStill(go.transform, view._parts, view._baked);
            view.Light();
            return view;
        }

        /// <summary>The body has been taken up, put down or moved since it was laid out here.</summary>
        internal bool Outdated(CorpseState c) => _held != c.Held || (!c.Held && Afterfall.Core.Vec3.Distance(_at, c.Position) > 0.01f);

        /// <summary>The middle of its chest (world).</summary>
        public Vector3 Middle => transform.TransformPoint(_middle);

        /// <summary>A body in a room is lit as the room is. Asked for one body in a frame.</summary>
        internal void Light() => _inRoom = RoomLighting.Light(_parts, Nothing, Middle, _inRoom);

        private void OnDestroy()
        {
            foreach (Mesh m in _baked) Destroy(m);
        }
    }
}
