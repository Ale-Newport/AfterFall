using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public sealed partial class BasinWorld
    {
        private const float LampEvery = 34f;

        /// <summary>
        /// Lamp posts on the streets that have no kerb furniture of their own: the smaller towns of the coast, and
        /// the long and the narrow streets of Northbridge. To look at only; draws nothing from the random streams.
        /// </summary>
        private void PlaceTownLamps(ChunkContent c)
        {
            foreach (Seg seg in SegsInChunk(c))
            {
                float length = Vec3.DistanceXZ(seg.A, seg.B);
                if (seg.Rail || seg.Half < 2.5f || length < 14f) continue;
                float yaw = (float)(Math.Atan2(seg.B.X - seg.A.X, seg.B.Z - seg.A.Z) * 180 / Math.PI);
                // From the ends of the segment, in double, so every runtime picks the same side.
                int cell = (int)(((double)seg.A.X + seg.B.X) * 2.5 + ((double)seg.A.Z + seg.B.Z) * 3.5);
                int posts = Math.Max(1, (int)(length / LampEvery));
                for (int i = 0; i < posts; i++)
                {
                    Vec3 p = Vec3.Lerp(seg.A, seg.B, (i + 0.5f) / posts);
                    if (_coast.Urban(p.X, p.Z) <= 0f) continue;
                    float side = ((cell + i) & 1) == 0 ? 1f : -1f;
                    Vec3 kerb = p + WorldGenerator.Rotate(new Vec3(side * (seg.Half + 0.7f), 0, 0), yaw);
                    if (ClearForLamp(c, kerb)) c.TownLamps.Add((G(kerb.X, kerb.Z), yaw - side * 90));
                }
            }
        }

        private bool ClearForLamp(ChunkContent c, Vec3 at)
        {
            if (NearRoad(at.X, at.Z, 0.35f) || _coast.OnApproach(at, 2.8f)) return false;
            foreach (TransitStop s in _stops)
                if (Vec3.DistanceXZ(s.Position, at) < 9f) return false;
            foreach (var lamp in c.TownLamps)
                if (Vec3.DistanceXZ(lamp.Point, at) < 19f) return false;
            foreach (var other in c.StreetSides)
                if (Vec3.DistanceXZ(other.Point, at) < (other.Detail == ChunkContent.Kerb.Lamp ? 19f : 2.5f)) return false;
            foreach (RoadPath path in c.Streets)
                if (WorldLayout.DistanceToSegmentXZ(at.X, at.Z, path.Points[0], path.Points[1], out _) < 2.8f) return false;
            foreach (PropPlacement b in c.Blocks)
            {
                Vec3 local = WorldGenerator.Rotate(at - b.Position, -b.Yaw);
                if (Math.Abs(local.X) < b.Size.X * 0.5f + 0.8f && Math.Abs(local.Z) < b.Size.Z * 0.5f + 0.8f) return false;
            }
            return true;
        }
    }
}
