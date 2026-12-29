using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    // Where the lanes of the coast stop at the sea: some of the surveyed service roads run out onto the beach and end a few
    // metres before the water. A row of concrete blocks closes them, so nobody takes them for a way on.
    public sealed partial class BasinWorld
    {
        /// <summary>The prop at the end of a lane by the sea: a row of concrete blocks across it, +Z towards the water, its size the row's.</summary>
        public const string LaneEndKind = "lane_end";

        /// <summary>A lane whose end has the sea this near before it is closed (m), the blocks this far before its last metre.</summary>
        private const float SeaBeyond = 20f, LaneEndBack = 1.1f;

        // Two of them are where cars of the neighbourhood turn round: those stay open.
        private static readonly Vec3[] Turning = { new Vec3(2082f, 0f, 2778f), new Vec3(2103f, 0f, 2166f) };

        private readonly List<(Vec3 At, float Yaw, float Width)> _laneEnds = new List<(Vec3, float, float)>();

        // The paved ends no other road goes on from, with the sea in front of them. Runways, taxiways and aprons are not lanes.
        private void FindLaneEnds()
        {
            const float same = 0.6f;
            for (int i = 0; i < _segs.Count; i++)
            {
                Seg s = _segs[i];
                if (s.Rail || !s.Paved || s.Half > 5.5f || Vec3.DistanceXZ(s.A, s.B) < 6f) continue;
                Look(i, s.A, s.B);
                Look(i, s.B, s.A);
            }

            void Look(int own, Vec3 end, Vec3 before)
            {
                if (!(Lookup(_segIndex, SegCell, end.X, end.Z) is List<int> near)) return;
                foreach (int i in near)
                {
                    Seg other = _segs[i];
                    if (i != own && WorldLayout.DistanceToSegmentXZ(end.X, end.Z, other.A, other.B, out _) < other.Half + same) return;
                }
                Vec3 on = (end - before).Normalized;
                if (!SeaBefore(end, on) || Array.Exists(Turning, t => Vec3.DistanceXZ(t, end) < 6f)) return;
                // The way to a ferry or a station is no dead end.
                if (_stops.Exists(stop => Vec3.DistanceXZ(stop.Position, end) < 30f || Vec3.DistanceXZ(stop.Approach, end) < 30f)) return;
                Vec3 row = G(end.X - on.X * LaneEndBack, end.Z - on.Z * LaneEndBack);
                _laneEnds.Add((row, (float)(Math.Atan2(on.X, on.Z) * 180 / Math.PI), _segs[own].Half * 2f));
            }
        }

        private bool SeaBefore(Vec3 end, Vec3 on)
        {
            for (int turn = -1; turn <= 1; turn++)
            {
                double yaw = turn * 40 * Math.PI / 180;
                float cos = (float)Math.Cos(yaw), sin = (float)Math.Sin(yaw), x = on.X * cos - on.Z * sin, z = on.X * sin + on.Z * cos;
                for (float d = 4f; d <= SeaBeyond; d += 4f)
                    if (CoarseHeight(end.X + x * d, end.Z + z * d) < Sea) return true;
            }
            return false;
        }

        // After everything else in the chunk, so that nothing moves for them. No row where a car is parked across it.
        private void PlaceLaneEnds(ChunkContent c)
        {
            foreach ((Vec3 at, float yaw, float width) in _laneEnds)
                if (WorldLayout.ChunkOf(at.X) == c.X && WorldLayout.ChunkOf(at.Z) == c.Z && !c.Vehicles.Exists(v => Vec3.DistanceXZ(v.Position, at) < 5f))
                    c.Props.Add(new PropPlacement { Kind = LaneEndKind, Position = at, Yaw = yaw, Size = new Vec3(width + 0.5f, 0.75f, 0.7f) });
        }
    }
}
