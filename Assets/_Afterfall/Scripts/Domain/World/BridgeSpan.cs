using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// The stretch of a road or a railway that a bridge carries. There the deck is its surface: on the banks and in the river below
    /// nothing of it is painted, neither its asphalt nor its verge. What passes under the bridge is not carried by it and stays.
    /// The bridges of a world are known before any of its chunks, so the ground comes out the same in whatever order those are made.
    /// </summary>
    public readonly struct BridgeSpan
    {
        /// <summary>
        /// Where the paint of the road begins and is whole, measured outward from the end of the deck (m). Both lie under the slab
        /// that joins the deck to the road, which is at least three meters long and wider than the asphalt.
        /// </summary>
        public const float Begins = -0.5f, Whole = 1f;

        /// <summary>How far a road may turn away from the deck that carries it (the cosine of 25 degrees).</summary>
        private const float SameWay = 0.906f;

        private readonly float _x, _z, _dx, _dz, _half, _side;

        public BridgeSpan(PropPlacement bridge)
        {
            double yaw = bridge.Yaw * Math.PI / 180.0;
            _x = bridge.Position.X;
            _z = bridge.Position.Z;
            _dx = (float)Math.Sin(yaw);
            _dz = (float)Math.Cos(yaw);
            _half = bridge.Size.Z * 0.5f * (float)Math.Cos(bridge.Pitch * Math.PI / 180.0);
            _side = bridge.Size.X * 0.5f;
        }

        /// <summary>Meters outward from the nearer end of the deck, measured along it; negative on the deck.</summary>
        public float Outward(float x, float z) => Math.Abs((x - _x) * _dx + (z - _z) * _dz) - _half;

        /// <summary>How much of the road is painted on the ground at a place in its middle: 0 on the deck, 1 on the land.</summary>
        public float Painted(float x, float z)
        {
            float t = (Outward(x, z) - Begins) / (Whole - Begins);
            return t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);
        }

        /// <summary>Whether a rectangle comes within some meters of the deck.</summary>
        public bool Near(float x0, float z0, float x1, float z1, float reach)
        {
            float far = _half + _side + reach;
            return _x > x0 - far && _x < x1 + far && _z > z0 - far && _z < z1 + far;
        }

        /// <summary>
        /// Which stretches of a road lie on this deck, from the first point of the first to the last point of the last (as indices of
        /// points): the one that crosses the deck's middle along it, and what goes on from there to both its ends. Returns whether
        /// the bridge carries the road at all.
        /// </summary>
        public bool Carries(List<Vec3> road, out int first, out int last)
        {
            first = last = -1;
            for (int i = 0; i + 1 < road.Count && first < 0; i++)
            {
                Vec3 a = road[i], b = road[i + 1];
                float dx = b.X - a.X, dz = b.Z - a.Z, length = (float)Math.Sqrt(dx * dx + dz * dz);
                if (length < 1e-3f || Math.Abs(dx * _dx + dz * _dz) < SameWay * length) continue;
                if (WorldLayout.DistanceToSegmentXZ(_x, _z, a, b, out _) < _side) (first, last) = (i, i + 1);
            }
            if (first < 0) return false;
            while (first > 0 && Outward(road[first].X, road[first].Z) < Whole) first--;
            while (last + 1 < road.Count && Outward(road[last].X, road[last].Z) < Whole) last++;
            return true;
        }
    }
}
