using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // Where the tracks stop: at each end of a rail that no other one goes on from stands a buffer stop, and the railcars of the
    // coast that turn round there halt before it.
    public sealed partial class BasinWorld
    {
        /// <summary>The prop at the end of a track: a buffer stop, its origin on the last sleeper and +Z away from the track.</summary>
        public const string RailEndKind = "rail_end";

        /// <summary>How far from the end of the track a railcar halts, with its middle (m): half its length and a step.</summary>
        private const float RailHalt = 8.2f;

        private readonly List<(Vec3 At, float Yaw, float Pitch)> _railEnds = new List<(Vec3, float, float)>();

        // The rails with their ends on the ground.
        private void FindRailEnds(IEnumerable<(Vec3 A, Vec3 B)> all)
        {
            const float same = 0.6f;
            var rails = new List<(Vec3 A, Vec3 B)>();
            foreach (var r in all)
                if (Vec3.DistanceXZ(r.A, r.B) > 0.1f) rails.Add(r);
            var joints = new Dictionary<(float, float), int>();
            void Count(Vec3 p) => joints[(p.X, p.Z)] = joints.TryGetValue((p.X, p.Z), out int n) ? n + 1 : 1;
            foreach (var r in rails)
            {
                Count(r.A);
                Count(r.B);
            }
            void Look(Vec3 end, Vec3 before)
            {
                if (joints[(end.X, end.Z)] > 1) return;
                int touching = 0;
                // Its own rail is one of them; a second is one it joins between that one's ends.
                foreach (var r in rails)
                    if (WorldLayout.DistanceToSegmentXZ(end.X, end.Z, r.A, r.B, out _) < same && ++touching > 1) return;
                _railEnds.Add((end, (float)(Math.Atan2(end.X - before.X, end.Z - before.Z) * 180 / Math.PI), WorldGenerator.Climb(before, end)));
            }
            foreach (var r in rails)
            {
                Look(r.A, r.B);
                Look(r.B, r.A);
            }
        }

        /// <summary>The way of a railcar, cut short where it runs up to the end of a track: it halts before the buffers, not across them.</summary>
        internal Vec3[] ShortOfTheBuffers(Vec3[] path)
        {
            Vec3[] cut = path;
            for (int end = 0; end < path.Length; end += path.Length - 1)
            {
                Vec3 at = path[end];
                if (!_railEnds.Exists(e => Vec3.DistanceXZ(e.At, at) < 0.1f)) continue;
                if (cut == path) cut = (Vec3[])path.Clone();
                Vec3 back = path[end == 0 ? 1 : end - 1] - at;
                back.Y = 0f;
                cut[end] = at + back.Normalized * Math.Min(RailHalt, back.Magnitude * 0.85f);
            }
            return cut;
        }

        // After everything else in the chunk, so that nothing moves for them.
        private void PlaceRailEnds(ChunkContent c)
        {
            foreach ((Vec3 at, float yaw, float pitch) in _railEnds)
                if (WorldLayout.ChunkOf(at.X) == c.X && WorldLayout.ChunkOf(at.Z) == c.Z)
                    c.Props.Add(new PropPlacement { Kind = RailEndKind, Position = at, Yaw = yaw, Pitch = pitch, Size = new Vec3(3.2f, 0.4f, 2.6f) });
        }
    }
}
