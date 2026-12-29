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
}
