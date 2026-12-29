using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;
using UnityEngine.Rendering;
using EntityId = Afterfall.Core.EntityId;

namespace Afterfall.Presentation
{
    // Trees that are cut down: the world's nodes say which are gone, the last blow tips them over.
    public sealed partial class Woods
    {
        private static readonly int StoodId = Shader.PropertyToID("_WoodStood");

        private sealed class Falling
        {
            public Vector3 World, Size, Way;
            public TreeFall Fall;
            public float Start;
            public int Model;
            public readonly MaterialPropertyBlock Fade = new MaterialPropertyBlock();
            public readonly Matrix4x4[] Pose = new Matrix4x4[1];
        }

        private readonly HashSet<EntityId> _felled = new HashSet<EntityId>();
        private readonly List<EntityId> _back = new List<EntityId>();
        private readonly List<Falling> _falling = new List<Falling>();
        private int _version = -1, _nodes = -1;

        /// <summary>Trees on their way to the ground or lying there (diagnostics, the tour).</summary>
        public int FallingTrees => _falling.Count;

        /// <summary>Which way the tree felled last goes down, level and of length 1; zero when none falls or lies there (the tour).</summary>
        public Vector3 FallsTo => _falling.Count > 0 ? _falling[_falling.Count - 1].Way : Vector3.zero;

        /// <summary>The cut in the last rendered trunk and its clearance past the full foot of this stump (the tour).</summary>
        internal bool FallenCut(out Vector3 end, out float gap)
        {
            end = Vector3.zero;
            gap = 0f;
            if (_falling.Count == 0) return false;
            Falling f = _falling[_falling.Count - 1];
            WoodsKit.Trunk(f.Model, out TreeCut cut);
            end = f.Pose[0].MultiplyPoint3x4(ToUnity(cut.Middle));
            f.Fall.At(0f, out _, out System.Numerics.Quaternion stood);
            Vector3 center = f.World.FromWorld() + ToUnity(System.Numerics.Vector3.Transform(cut.Middle * f.Size.ToNumerics(), stood));
            gap = Vector3.Dot(end - center, f.Way) - cut.Foot * f.Size.x;
            return true;
        }

        /// <summary>How long ago the tree felled last began to fall, in seconds of the game; below zero when there is none (the tour).</summary>
        public float FellFor => _falling.Count > 0 ? Time.time - _falling[_falling.Count - 1].Start : -1f;

        private static Vector3 ToUnity(System.Numerics.Vector3 v) => new Vector3(v.X, v.Y, v.Z);

        /// <summary>A tile has grown: what was cut there before is not standing.</summary>
        private void Arrived(Tile tile)
        {
            foreach (ResourceNodeState n in _gc.Session.World.ResourceNodes.Values)
                if (n.Depleted && WorldLayout.ChunkOf(n.Position.X) == tile.X && WorldLayout.ChunkOf(n.Position.Z) == tile.Z && Set(n, true)) _felled.Add(n.Id);
            TakeOver();
            _built.Clear();
            ClearUnder(_gc.Session.World);
            _bodiesDone = false;
            // The infected find their way between the trees that have just come up near the survivor.
            if (tile.Grove.Stands.Length > 0) _gc.MarkNavDirty(new Rect(tile.X * WorldLayout.ChunkSize, tile.Z * WorldLayout.ChunkSize, WorldLayout.ChunkSize, WorldLayout.ChunkSize));
        }

        /// <summary>Compares the trees with the world's nodes after anything in the world has changed.</summary>
        private void WatchFelled()
        {
            WorldState w = _gc.Session.World;
            if (w.Version == _version) return;
            bool first = _version < 0;
            _version = w.Version;
            foreach (ResourceNodeState n in w.ResourceNodes.Values)
            {
                if (!n.Depleted || _felled.Contains(n.Id) || !Set(n, true)) continue;
                _felled.Add(n.Id);
                if (!first) Tip(n);
            }
            _back.Clear();
            foreach (EntityId id in _felled)
                if (!w.ResourceNodes.TryGetValue(id, out ResourceNodeState n)) _back.Add(id);
                else if (!n.Depleted)
                {
                    Set(n, false); // it has grown again
                    _back.Add(id);
                }
            foreach (EntityId id in _back) _felled.Remove(id);
            if (w.ResourceNodes.Count != _nodes) TakeOver();
            ClearUnder(w);
        }

        /// <summary>A plant somebody has worked on is a resource node from then on, whose view has the colliders.</summary>
        private void TakeOver()
        {
            WorldState w = _gc.Session.World;
            _nodes = w.ResourceNodes.Count;
            foreach (ResourceNodeState n in w.ResourceNodes.Values)
                if (WoodlandRules.IsGrowth(n) && Find(n.Position, out Tile tile, out int i)) tile.Grove.Stands[i].Plant = -1;
            _bodiesDone = false;
        }

        /// <summary>Marks the tree at a node as gone or standing; false if no tree of a grown tile stands there.</summary>
        private bool Set(ResourceNodeState n, bool gone)
        {
            if (!Find(n.Position, out Tile tile, out int i)) return false;
            ref Stand s = ref tile.Grove.Stands[i];
            if (s.Gone == gone) return gone;
            s.Gone = gone;
            Spoil(tile, s);
            return true;
        }

        /// <summary>The cards of the part a tree stands in have to be made again.</summary>
        private void Spoil(Tile tile, in Stand s)
        {
            _bodiesDone = false;
            if (s.Model >= WoodsKit.Trees && s.Picture == 0) return;
            int px = Mathf.Clamp((int)((s.X - tile.X * WorldLayout.ChunkSize) / PartSize), 0, Parts - 1), pz = Mathf.Clamp((int)((s.Z - tile.Z * WorldLayout.ChunkSize) / PartSize), 0, Parts - 1);
            if (tile.Stale[pz * Parts + px]) return;
            tile.Stale[pz * Parts + px] = true;
            tile.StaleParts++;
        }

        private bool Find(Vec3 p, out Tile tile, out int index)
        {
            index = -1;
            if (!_tiles.TryGetValue(ChunkContent.ChunkKey(WorldLayout.ChunkOf(p.X), WorldLayout.ChunkOf(p.Z)), out tile) || tile.Grove == null) return false;
            int cx = Mathf.Clamp((int)((p.X - tile.X * WorldLayout.ChunkSize) / CellSize), 0, Cells - 1), cz = Mathf.Clamp((int)((p.Z - tile.Z * WorldLayout.ChunkSize) / CellSize), 0, Cells - 1), c = cz * Cells + cx;
            float best = 0.2f;
            for (int i = tile.Grove.First[c]; i < tile.Grove.First[c + 1]; i++)
            {
                float d = Mathf.Abs(tile.Grove.Stands[i].X - p.X) + Mathf.Abs(tile.Grove.Stands[i].Z - p.Z);
                if (d >= best) continue;
                best = d;
                index = i;
            }
            return index >= 0;
        }

        private void Tip(ResourceNodeState n)
        {
            Find(n.Position, out Tile tile, out int i);
            Stand s = tile.Grove.Stands[i];
            Vector3 at = new Vector3(s.X, s.Y, s.Z), eye = _gc.CameraRig.Camera.transform.position.ToWorld();
            if (s.Model >= WoodsKit.Trees || (at - eye).sqrMagnitude > 160f * 160f) return;
            // Away from whoever cut it.
            Vector3 way = at - (_gc.Player != null ? _gc.Player.transform.position.ToWorld() : eye);
            float a = Noise.Hash01(8317, Mathf.RoundToInt(s.X * 16f), Mathf.RoundToInt(s.Z * 16f)) * 1.2f - 0.6f;
            way.y = 0f;
            way = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f) * (way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward);
            WoodsKit.Trunk(s.Model, out TreeCut cut);
            float wide = Mathf.Sqrt(s.Cos * s.Cos + s.Sin * s.Sin), near = TreeFall.Reach(cut, wide), far = near + s.Height * 0.6f;
            float Rises(float away) => _layout.HeightAt(s.X + way.x * away, s.Z + way.z * away) - s.Y;
            // It comes to lie along the ground, held up a little at its thin end by its boughs.
            float angle = 88f * Mathf.Deg2Rad - Mathf.Atan2(Rises(far) - Rises(near), far - near);
            _falling.Add(new Falling
            {
                World = at, Size = new Vector3(wide, s.Tall, wide), Way = way, Start = Time.time, Model = s.Model,
                Fall = new TreeFall(cut, Mathf.Atan2(s.Sin, s.Cos), wide, s.Tall, new System.Numerics.Vector3(way.x, 0f, way.z), angle, Rises(near))
            });
        }

        private void DrawFalling(Vector3 eye, float zoom)
        {
            for (int i = _falling.Count - 1; i >= 0; i--)
            {
                Falling f = _falling[i];
                float t = Time.time - f.Start;
                if (t > TreeFall.Falls + TreeFall.Lies + TreeFall.Fades)
                {
                    _falling.RemoveAt(i);
                    continue;
                }
                f.Fall.At(t, out System.Numerics.Vector3 foot, out System.Numerics.Quaternion turn);
                Vector3 at = f.World.FromWorld(), moved = ToUnity(foot);
                float share = Mathf.Clamp01((t - TreeFall.Falls - TreeFall.Lies) / TreeFall.Fades), away = Vector3.Distance(at, eye) * zoom;
                f.Fade.SetVector(FadeId, share <= 0f ? Vector4.zero : new Vector4(1f, share, 0f, -1f));
                // Its green goes by the place where it stood.
                f.Fade.SetVector(StoodId, -moved);
                f.Pose[0] = Matrix4x4.TRS(at + moved, new Quaternion(turn.X, turn.Y, turn.Z, turn.W), f.Size);
                WoodsKit.Look look = WoodsKit.Get(f.Model, away < 60f ? 0 : 1);
                var rp = new RenderParams(WoodsKit.Bark)
                {
                    layer = Layers.Prop, receiveShadows = true, lightProbeUsage = LightProbeUsage.Off, worldBounds = new Bounds(at, Vector3.one * 44f), shadowCastingMode = ShadowCastingMode.On, matProps = f.Fade
                };
                Graphics.RenderMeshInstanced(rp, WoodsKit.Trunk(f.Model, out _), 0, f.Pose);
                rp.material = WoodsKit.Crown;
                if (look.Leaves) Graphics.RenderMeshInstanced(rp, look.Mesh, 1, f.Pose);
            }
        }
    }
}
