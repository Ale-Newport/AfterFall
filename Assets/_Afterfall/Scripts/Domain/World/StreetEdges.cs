using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>What a road is to the street surface: a carriageway between kerbs, any other vehicle way, or a path for feet.</summary>
    public enum StreetUse : byte { Kerbed, Lane, Foot }

    /// <summary>One straight stretch of a road, with its direction and length worked out.</summary>
    public readonly struct StreetSegment
    {
        public readonly float Ax, Az, Bx, Bz, Dx, Dz, Length, Half;
        public readonly StreetUse Use;
        public readonly RoadPath Road;

        public StreetSegment(RoadPath road, Vec3 a, Vec3 b)
        {
            Ax = a.X;
            Az = a.Z;
            Bx = b.X;
            Bz = b.Z;
            float dx = b.X - a.X, dz = b.Z - a.Z;
            Length = (float)Math.Sqrt(dx * dx + dz * dz);
            Dx = Length > 1e-4f ? dx / Length : 0f;
            Dz = Length > 1e-4f ? dz / Length : 1f;
            Half = road.Width * 0.5f;
            Use = road.HasPavements ? StreetUse.Kerbed : road.FootOnly ? StreetUse.Foot : StreetUse.Lane;
            Road = road;
        }

        /// <summary>The paving behind the kerbs of the widest streets (m).</summary>
        public const float WidestPavement = 3.6f;

        /// <summary>Metres of paving behind each kerb.</summary>
        public float Pavement => Use != StreetUse.Kerbed ? 0f : Road.StreetClass == "avenue" ? WidestPavement : Half >= 5.5f ? 2.8f : 1.8f;

        /// <summary>Metres from the edge of this stretch, its ends rounded: negative on the carriageway.</summary>
        public float Edge(float x, float z)
        {
            float px = x - Ax, pz = z - Az;
            float along = px * Dx + pz * Dz, side = px * Dz - pz * Dx;
            float over = along < 0f ? -along : along > Length ? along - Length : 0f;
            return (over > 0f ? (float)Math.Sqrt(side * side + over * over) : Math.Abs(side)) - Half;
        }
    }

    /// <summary>
    /// The one outline of the kerbed carriageways, shared by the ground paint and the kerb stones: the union of every
    /// street, with the corners between streets that meet at an angle rounded off as a kerb is. Add the streets near
    /// a point in any order, then read <see cref="Value"/>: metres to the kerb, negative on the carriageway.
    /// </summary>
    public struct StreetEdge
    {
        /// <summary>How far from a corner the rounding begins; streets further away than this never matter.</summary>
        public const float CornerReach = 4.5f;

        private float _edge;
        private int _count;
        private Near _a, _b, _c, _d;

        private struct Near
        {
            public float Distance, Dx, Dz, Half;
        }

        public static StreetEdge Far => new StreetEdge { _edge = float.MaxValue };

        public readonly float Value => _edge;

        /// <summary>
        /// How much of a paved surface lies <paramref name="beyond"/> metres outside its edge (negative inside): from 1 to 0 in a
        /// straight line over most of a texel on either side. The ground's shader reads a straight line between two texels back
        /// as it was, so the edge comes out where it belongs at any angle to the grid; a sharper one comes out as steps.
        /// </summary>
        public static float Rim(float beyond, float sharpest, float texel)
        {
            float half = Math.Max(sharpest, texel * 0.9f);
            return Math.Max(0f, Math.Min(1f, 0.5f - beyond / (2f * half)));
        }

        public void Add(in StreetSegment s, float x, float z)
        {
            float px = x - s.Ax, pz = z - s.Az;
            float along = px * s.Dx + pz * s.Dz, side = Math.Abs(px * s.Dz - pz * s.Dx);
            float over = along < 0f ? -along : along > s.Length ? along - s.Length : 0f;
            float round = (over > 0f ? (float)Math.Sqrt(side * side + over * over) : side) - s.Half;
            if (round < _edge) _edge = round;
            // The rounding uses a square end: a street that stops at the middle of another must not push out the kerb opposite.
            float beside = side - s.Half;
            if (beside >= CornerReach || over >= CornerReach || s.Length < 0.01f) return;
            var n = new Near
            {
                Distance = over > 0f ? beside > 0f ? (float)Math.Sqrt(beside * beside + over * over) : Math.Max(beside, over) : beside,
                Dx = s.Dx, Dz = s.Dz, Half = s.Half
            };
            if (_count > 0) Round(n, _a);
            if (_count > 1) Round(n, _b);
            if (_count > 2) Round(n, _c);
            if (_count > 3) Round(n, _d);
            if (_count == 0) _a = n;
            else if (_count == 1) _b = n;
            else if (_count == 2) _c = n;
            else if (_count == 3) _d = n;
            _count++;
        }

        private void Round(in Near p, in Near q)
        {
            float turn = p.Dx * q.Dz - p.Dz * q.Dx;
            float k = Math.Min(CornerReach, 1.2f * Math.Min(p.Half, q.Half)) * turn * turn;
            float gap = Math.Abs(p.Distance - q.Distance);
            if (k < 0.2f || gap >= k) return;
            float h = (k - gap) / k;
            float smooth = Math.Min(p.Distance, q.Distance) - h * h * k * 0.25f;
            if (smooth < _edge) _edge = smooth;
        }
    }

    /// <summary>The paved ground of a city building: the rectangle it stands on and so many metres around it.</summary>
    public readonly struct PavedLot
    {
        public readonly float X, Z, HalfWidth, HalfDepth, Edge;
        private readonly float _cos, _sin;

        /// <param name="edge">Metres from the walls to the edge of the paving.</param>
        public PavedLot(PropPlacement building, float edge)
        {
            X = building.Position.X;
            Z = building.Position.Z;
            HalfWidth = building.Size.X * 0.5f;
            HalfDepth = building.Size.Z * 0.5f;
            Edge = edge;
            double yaw = building.Yaw * Math.PI / 180.0;
            _cos = (float)Math.Cos(yaw);
            _sin = (float)Math.Sin(yaw);
        }

        /// <summary>How far the paving can be from its middle.</summary>
        public float Reach => (float)Math.Sqrt(HalfWidth * HalfWidth + HalfDepth * HalfDepth) + Edge;

        /// <summary>Metres to the paving (negative on it) and which way its building is. Under the building itself there is no way: 0, 0.</summary>
        public float Beyond(float x, float z, out float towardX, out float towardZ)
        {
            float dx = x - X, dz = z - Z;
            float lx = dx * _cos - dz * _sin, lz = dx * _sin + dz * _cos;
            float ox = lx - Math.Max(-HalfWidth, Math.Min(HalfWidth, lx)), oz = lz - Math.Max(-HalfDepth, Math.Min(HalfDepth, lz));
            float d = (float)Math.Sqrt(ox * ox + oz * oz), k = d > 1e-4f ? -1f / d : 0f;
            towardX = (ox * _cos + oz * _sin) * k;
            towardZ = (oz * _cos - ox * _sin) * k;
            return d - Edge;
        }
    }

    /// <summary>
    /// The ground left over between the paving of the lots and the pavements of the streets. Where a building does not stand
    /// square to its street, or a corner is rounded, a wedge of lawn a step or two wide would lie there like a hole; it is paved
    /// too, and so is a small patch shut in by three of them. What yards alone shut in is more of the yard, not a patch of a
    /// sidewalk's slabs. <see cref="Clear"/> it, add what is near a point in any order, then read <see cref="Paved"/>. It is
    /// one's own to use again and again, so that the painter of a tile allocates nothing.
    /// </summary>
    public sealed class LeftoverGround
    {
        /// <summary>From one paving across to the other, in metres: a strip narrower than this is no lawn. Nor is a patch between three that is nearer than this to all of them.</summary>
        public const float Narrow = 3.6f;

        /// <summary>Further away than this nothing matters (<see cref="Narrow"/> and half of the widest rim).</summary>
        public const float Reach = Narrow + 1.5f;

        /// <summary>So far within a paving nothing is left over.</summary>
        private const float Within = 2f;

        private struct Side
        {
            public float Beyond, X, Z;
            public bool Yard;
        }

        private Side[] _sides = new Side[16];
        private int _count;
        private bool _within;

        public void Clear()
        {
            _count = 0;
            _within = false;
        }

        /// <param name="beyond">Metres to the edge of a paving, negative on it.</param>
        /// <param name="towardX">Which way it lies, a direction of length one.</param>
        /// <param name="towardZ">See <paramref name="towardX"/>.</param>
        /// <param name="yard">Whether it is the paving round a building and not the sidewalk of a street.</param>
        public void Add(float beyond, float towardX, float towardZ, bool yard)
        {
            if (beyond < -Within) _within = true;
            if (_within || beyond >= Reach || towardX == 0f && towardZ == 0f) return;
            if (_count == _sides.Length) Array.Resize(ref _sides, _count * 2);
            _sides[_count++] = new Side { Beyond = Math.Max(0f, beyond), X = towardX, Z = towardZ, Yard = yard };
        }

        // Two that lie the same way (the lots of a row, the two halves of a bend) have nothing between them.
        private static float Across(in Side p, in Side q)
        {
            float facing = -(p.X * q.X + p.Z * q.Z);
            return facing <= 0f ? float.MaxValue : p.Beyond + q.Beyond + Math.Max(0f, 0.3f - facing) * 10f;
        }

        // Three shut a place in when going from one to the next always turns the same way.
        private static float Around(in Side p, in Side q, in Side r)
        {
            float pq = p.X * q.Z - p.Z * q.X, qr = q.X * r.Z - q.Z * r.X, rp = r.X * p.Z - r.Z * p.X;
            float turn = pq > 0f ? Math.Min(pq, Math.Min(qr, rp)) : -Math.Max(pq, Math.Max(qr, rp));
            return turn <= 0f ? float.MaxValue : Math.Max(p.Beyond, Math.Max(q.Beyond, r.Beyond)) + Math.Max(0f, 0.3f - turn) * 8f;
        }

        /// <summary>
        /// How much of what is no paving yet is paved here, 0 to 1. <paramref name="texel"/>: metres from one sample to the next.
        /// All that was added counts, so that it is the same for whoever comes from the tile next door with the streets in another order.
        /// <paramref name="yard"/>: how much of the ground the yards take between them, never more than is paved.
        /// </summary>
        public float Paved(float texel, out float yard)
        {
            yard = 0f;
            if (_within || _count < 2) return 0f;
            float across = float.MaxValue, yards = float.MaxValue;
            for (int i = 1; i < _count; i++)
                for (int j = 0; j < i; j++)
                {
                    bool both = _sides[i].Yard && _sides[j].Yard;
                    float between = Across(_sides[i], _sides[j]);
                    across = Math.Min(across, between);
                    if (both) yards = Math.Min(yards, between);
                    for (int k = 0; k < j; k++)
                    {
                        between = Around(_sides[i], _sides[j], _sides[k]);
                        across = Math.Min(across, between);
                        if (both && _sides[k].Yard) yards = Math.Min(yards, between);
                    }
                }
            yard = Share(yards, texel);
            return Share(across, texel);
        }

        private static float Share(float across, float texel) => across == float.MaxValue ? 0f : StreetEdge.Rim(across - Narrow, 0.4f, texel);
    }
}
