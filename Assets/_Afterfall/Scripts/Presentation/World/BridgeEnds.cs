using System;
using System.Collections.Generic;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The slabs that join a bridge to its road (<see cref="BridgeApproach"/>). They are laid as soon as the land at both ends is
    /// there: in a world that streams, a long bridge stands before the ground it leads to.
    /// </summary>
    internal sealed class BridgeEnds : MonoBehaviour
    {
        /// <summary>How deep the slab's sides go at the least, and where the bridge's own abutments and piers end.</summary>
        private const float Foot = -3f, Abutment = -6f, Pier = -12f;

        private WorldLayout _layout;
        private PropPlacement _bridge;
        private readonly List<Mesh> _meshes = new List<Mesh>();
        private float _next;

        /// <summary>Which of its ends are joined: 1 the near one, 2 the far one, 3 both.</summary>
        public int Laid { get; private set; }

        /// <summary>Gives a bridge its slabs; a railway's goes on over its ballast and other props have none.</summary>
        public static void Join(GameObject prop, PropPlacement p, WorldLayout layout)
        {
            if (p.Kind != "bridge" || p.Variant == 1) return;
            var ends = prop.AddComponent<BridgeEnds>();
            ends._layout = layout;
            ends._bridge = p;
            ends.TryLay();
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 0.7f;
            TryLay();
        }

        private void TryLay()
        {
            for (int end = -1; end <= 1; end += 2)
                if ((Laid & (end < 0 ? 1 : 2)) == 0 && LandThere(end))
                {
                    Lay(end);
                    Laid |= end < 0 ? 1 : 2;
                }
            if (Laid == 3) enabled = false;
        }

        /// <summary>Where a place on the bridge is on the map: across it, and outward from one of its ends.</summary>
        private void Place(int end, float x, float outward, out float wx, out float wz, out float along)
        {
            float yaw = _bridge.Yaw * Mathf.Deg2Rad, sin = Mathf.Sin(yaw), cos = Mathf.Cos(yaw);
            along = end * (_bridge.Size.Z * 0.5f + outward) * Mathf.Cos(_bridge.Pitch * Mathf.Deg2Rad);
            wx = _bridge.Position.X + sin * along + cos * x;
            wz = _bridge.Position.Z + cos * along - sin * x;
        }

        private bool LandThere(int end)
        {
            if (!_layout.IsChunked) return true;
            for (int corner = 0; corner < 4; corner++)
            {
                Place(end, (corner & 1) == 0 ? -_bridge.Size.X : _bridge.Size.X, (corner & 2) == 0 ? -PropBuilder.PierInset - 1f : BridgeApproach.Farthest + 1f, out float x, out float z, out _);
                if (_layout.GetChunk(WorldLayout.ChunkOf(x), WorldLayout.ChunkOf(z)) == null) return false;
            }
            return true;
        }

        /// <summary>The height of the ground over the plane of the deck.</summary>
        private float Ground(int end, float x, float outward)
        {
            Place(end, x, outward, out float wx, out float wz, out float along);
            float pitch = _bridge.Pitch * Mathf.Deg2Rad;
            return (_layout.HeightAt(wx, wz) - _bridge.Position.Y) * Mathf.Cos(pitch) - along * Mathf.Sin(pitch);
        }

        /// <summary>The lowest ground at the edges and in the middle of a stretch of the road, a little into it.</summary>
        private float Lowest(int end, float from, float to, float most)
        {
            for (float z = from; z <= to + 0.01f; z += 0.25f)
                for (int i = -2; i <= 2; i++) most = Mathf.Min(most, Ground(end, i * 0.25f * _bridge.Size.X, z) - 0.4f);
            return most;
        }

        private void Lay(int end)
        {
            float w = _bridge.Size.X, half = w * 0.5f, road = half - BridgeApproach.Kerb, from = _bridge.Size.Z * 0.5f;
            List<BridgeApproach.Point> top = BridgeApproach.Profile(w, (x, z) => Ground(end, x, z));
            var solid = new MeshBuilder();
            List<PropKit.Piece> pieces = PropKit.Fresh("Bridge approach", kit =>
            {
                MeshBuilder asphalt = kit[PropBuilder.BridgeAsphalt], concrete = kit[PropBuilder.BridgeConcrete], steel = kit[PropBuilder.BridgeSteel];
                asphalt.Color = concrete.Color = new Color(0.97f, 0.97f, 0.97f, 1f);
                steel.Color = new Color(0.45f, 0.45f, 0.45f, 1f);
                for (int i = 0; i + 1 < top.Count; i++)
                {
                    BridgeApproach.Point a = top[i], b = top[i + 1];
                    // On the deck it lies between the kerbs; beyond, it is as wide as the bridge, with sides that go down into the bank.
                    bool deck = b.Z <= 0f;
                    if (a.Z < 0f && !deck)
                    {
                        BridgeApproach.Point edge = BridgeApproach.PointAt(top, 0f);
                        Slab(asphalt, a, edge, road, -0.02f);
                        a = edge;
                    }
                    if (deck)
                    {
                        Slab(asphalt, a, b, road, -0.02f);
                        continue;
                    }
                    float foot = Lowest(end, a.Z, b.Z, Foot);
                    Top(asphalt, a, b, -road, road);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Top(concrete, a, b, side < 0 ? -half : road, side < 0 ? -road : half);
                        Side(concrete, a, b, side * half, foot);
                    }
                    Slab(solid, a, b, half, foot);
                }
                BridgeApproach.Point last = top[top.Count - 1];
                concrete.Face(At(0f, -1f, last.Z - 1f), At(-half, last.At(-half), last.Z), At(half, last.At(half), last.Z), At(half, Foot, last.Z), At(-half, Foot, last.Z));
                // The joint in the road between the deck and the slab.
                if (top[0].Z >= 0f)
                {
                    steel.Box(At(0f, 0.006f, 0f), new Vector3(w - 2f * BridgeApproach.Kerb, 0.02f, 0.09f));
                }
                // Where the bank is cut away deeper than the bridge's abutment and its piers reach, they go on down to the ground.
                concrete.Color = new Color(0.78f, 0.78f, 0.78f, 1f);
                float bed = Lowest(end, -1.2f, 0f, Abutment);
                if (bed < Abutment) concrete.Box(At(0f, (Abutment + 0.1f + bed) * 0.5f, -0.6f), new Vector3(w + 0.6f, Abutment + 0.1f - bed, 1.2f), null, 0.03f);
                for (int c = -1; c <= 1; c += 2)
                {
                    float x = c * w * 0.22f, ground = Ground(end, x, -PropBuilder.PierInset) - 0.6f;
                    if (ground < Pier) concrete.Cylinder(At(x, ground, -PropBuilder.PierInset), At(x, Pier + 0.02f, -PropBuilder.PierInset), 0.55f, 0.55f, 14);
                }
            });
            foreach (PropKit.Piece p in pieces) _meshes.Add(p.Mesh);
            var root = new GameObject("Approach");
            root.transform.SetParent(transform, false);
            PropKit.Spawn(root.transform, pieces);
            Mesh hard = solid.Build("Bridge approach");
            _meshes.Add(hard);
            root.AddComponent<MeshCollider>().sharedMesh = hard;
            Shapes.SetLayerRecursive(root, gameObject.layer);

            Vector3 At(float x, float y, float z) => new Vector3(x, y, end * (from + z));

            void Top(MeshBuilder m, BridgeApproach.Point a, BridgeApproach.Point b, float left, float right) =>
                m.Face(At((left + right) * 0.5f, -9f, (a.Z + b.Z) * 0.5f), At(left, a.At(left), a.Z), At(left, b.At(left), b.Z), At(right, b.At(right), b.Z), At(right, a.At(right), a.Z));

            void Side(MeshBuilder m, BridgeApproach.Point a, BridgeApproach.Point b, float x, float foot) =>
                m.Face(At(0f, foot, (a.Z + b.Z) * 0.5f), At(x, a.At(x), a.Z), At(x, b.At(x), b.Z), At(x, foot, b.Z), At(x, foot, a.Z));

            void Slab(MeshBuilder m, BridgeApproach.Point a, BridgeApproach.Point b, float reach, float foot)
            {
                Top(m, a, b, -reach, reach);
                Side(m, a, b, -reach, foot);
                Side(m, a, b, reach, foot);
                if (m != solid && a.Z < 0f) Slab(solid, a, b, reach, foot);
            }
        }

        private void OnDestroy()
        {
            foreach (Mesh m in _meshes)
                if (m != null) Destroy(m);
        }
    }
}
