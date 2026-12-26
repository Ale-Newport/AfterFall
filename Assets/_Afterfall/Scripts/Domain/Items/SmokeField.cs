using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>What smoke runs into: the walls, floors and ceilings of the world as it stands (the presentation knows them).</summary>
    public interface ISmokeSpace
    {
        /// <summary>How far smoke gets on the way from <paramref name="a"/> to <paramref name="b"/>: 1 when nothing is between them, else the share of the way up to the wall.</summary>
        float Way(Vec3 a, Vec3 b);

        /// <summary>The floor under a point and the ceiling over it, looked for no further than <paramref name="up"/> metres above it.</summary>
        void Column(Vec3 at, float up, out float floor, out float ceiling);
    }

    /// <summary>
    /// Where a cloud of smoke gets to from the point it pours out of: along the floor, round corners and through doors, but
    /// through no wall. A grid of squares holds how far the smoke has to go to each. The simulation asks it what the smoke
    /// hides and whom it chokes, and the cloud is drawn from the same grid, so what is seen is what counts.
    /// </summary>
    public sealed class SmokeField
    {
        /// <summary>Squares along a side, and metres along a square.</summary>
        public const int Side = 32;

        public const float Cell = 0.5f;

        /// <summary>The farthest a cloud can spread (m).</summary>
        public const float Farthest = (Side / 2 - 1) * Cell - 0.6f;

        /// <summary>A sight line is lost once this much of it lies in the smoke (m): about what an eye still makes out.</summary>
        public const float HidesAfter = 1.5f;

        /// <summary>Height above the floor (m) at which smoke finds its way: over tables and kerbs, not over walls.</summary>
        private const float Breast = 1.1f;

        private const float Never = 1e6f;

        // For each square: metres from the middle; 1 where the smoke gets, less than a half beyond a wall; floor and ceiling.
        private readonly float[] _far = new float[Side * Side], _open = new float[Side * Side], _floor = new float[Side * Side], _ceiling = new float[Side * Side];
        private readonly int[] _from = new int[Side * Side];
        private readonly bool[] _done = new bool[Side * Side];

        public Vec3 Middle { get; }

        /// <summary>Metres it spreads from the middle, and how high it stands where no ceiling is lower.</summary>
        public float Radius { get; }

        public float Height { get; }

        /// <summary>Squares the smoke gets into.</summary>
        public int Reached { get; private set; }

        /// <summary>Whether anything at all holds it in: false for a cloud in the open on level ground.</summary>
        public bool Bounded { get; private set; }

        public SmokeField(Vec3 middle, float radius, float height, ISmokeSpace space)
        {
            Middle = middle;
            Radius = Math.Min(radius, Farthest);
            Height = height;
            Spread(space);
        }

        /// <summary>The four numbers of a square, for drawing it: metres from the middle, whether it is open, floor and ceiling.</summary>
        public void Square(int x, int z, out float far, out float open, out float floor, out float ceiling)
        {
            int i = z * Side + x;
            far = _far[i];
            open = _open[i];
            floor = _floor[i];
            ceiling = _ceiling[i];
        }

        private Vec3 Centre(int i, float y) => new Vec3(Middle.X + (i % Side - Side / 2 + 0.5f) * Cell, y, Middle.Z + (i / Side - Side / 2 + 0.5f) * Cell);

        // ------------------------------------------------------------------ how it spreads

        private void Spread(ISmokeSpace space)
        {
            for (int i = 0; i < _far.Length; i++)
            {
                _far[i] = Never;
                _open[i] = 1f;
                _floor[i] = Middle.Y;
                _ceiling[i] = Middle.Y + Height;
                _from[i] = -1;
            }
            float limit = Radius + 1.2f;
            if (space == null)
            {
                for (int i = 0; i < _far.Length; i++)
                {
                    float d = Vec3.DistanceXZ(Centre(i, 0f), Middle);
                    _far[i] = d;
                    if (d <= Radius) Reached++;
                }
                return;
            }

            // Shortest ways first, bending only at corners: a square is reached straight from the corner its neighbour was
            // reached from, if that is in sight.
            var queue = new List<(float Far, int At)>(256);
            space.Column(Middle + new Vec3(0f, Breast, 0f), Height, out float ground, out float roof);
            ground = Math.Max(ground, Middle.Y - 0.6f);
            for (int k = 0; k < 4; k++)
            {
                int x = Side / 2 - 1 + (k & 1), z = Side / 2 - 1 + (k >> 1), i = z * Side + x;
                Vec3 to = Centre(i, ground + Breast);
                if (space.Way(new Vec3(Middle.X, ground + Breast, Middle.Z), to) < 1f) continue;
                _floor[i] = ground;
                _ceiling[i] = Math.Min(roof, ground + Height);
                _from[i] = -1;
                _far[i] = Vec3.DistanceXZ(to, Middle);
                Push(queue, _far[i], i);
            }
            while (queue.Count > 0)
            {
                (float far, int at) = Pop(queue);
                if (_done[at] || far > _far[at]) continue;
                _done[at] = true;
                if (far <= Radius) Reached++;
                if (far > limit) continue;
                Vec3 here = Centre(at, _floor[at] + Breast);
                int corner = _from[at];
                Vec3 bend = corner < 0 ? new Vec3(Middle.X, ground + Breast, Middle.Z) : Centre(corner, _floor[corner] + Breast);
                float before = corner < 0 ? 0f : _far[corner];
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = at % Side + dx, z = at / Side + dz, next = z * Side + x;
                        if ((dx == 0 && dz == 0) || x < 0 || z < 0 || x >= Side || z >= Side || _done[next]) continue;
                        Vec3 to = Centre(next, here.Y);
                        float straight = before + Vec3.DistanceXZ(bend, to), step = far + (dx != 0 && dz != 0 ? Cell * 1.4142f : Cell);
                        if (Math.Min(straight, step) >= _far[next] - 1e-4f) continue;
                        float way = space.Way(here, to);
                        if (way < 1f)
                        {
                            Bounded = true;
                            // The picture ends at the wall itself: between the two squares the openness falls through a half just there.
                            if (dx == 0 || dz == 0) _open[next] = Math.Min(_open[next], 1f - 0.5f / Math.Max(way, 0.06f));
                            continue;
                        }
                        bool direct = space.Way(bend, to) >= 1f;
                        float d = direct ? straight : step;
                        if (d >= _far[next] - 1e-4f) continue;
                        space.Column(to, Height, out float floor, out float ceiling);
                        // Over an edge it hangs in the air for a while before it sinks.
                        floor = Math.Max(floor, _floor[at] - 0.6f);
                        _floor[next] = floor;
                        _ceiling[next] = Math.Min(ceiling, floor + Height);
                        if (_ceiling[next] < floor + Height - 0.05f) Bounded = true;
                        _far[next] = d;
                        _from[next] = direct ? corner : at;
                        Push(queue, d, next);
                    }
            }
            for (int i = 0; i < _far.Length; i++)
            {
                if (_done[i])
                {
                    _open[i] = 1f;
                    continue;
                }
                // Beyond a wall, or beyond the edge of the cloud: the numbers of the nearest square it does get to, a step farther.
                float least = Never;
                int near = -1;
                for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int x = i % Side + dx, z = i / Side + dz, k = z * Side + x;
                        if (x < 0 || z < 0 || x >= Side || z >= Side || !_done[k] || _far[k] >= least) continue;
                        least = _far[k];
                        near = k;
                    }
                if (near < 0) continue;
                _far[i] = least + Cell * 0.5f;
                _floor[i] = _floor[near];
                _ceiling[i] = _ceiling[near];
                if (_open[i] >= 1f && least < Radius) _open[i] = 0f;
            }
        }

        private static void Push(List<(float Far, int At)> heap, float far, int at)
        {
            heap.Add((far, at));
            int i = heap.Count - 1;
            while (i > 0 && heap[(i - 1) / 2].Far > heap[i].Far)
            {
                (heap[i], heap[(i - 1) / 2]) = (heap[(i - 1) / 2], heap[i]);
                i = (i - 1) / 2;
            }
        }

        private static (float Far, int At) Pop(List<(float Far, int At)> heap)
        {
            (float Far, int At) top = heap[0];
            heap[0] = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            int i = 0;
            while (true)
            {
                int least = i, l = i * 2 + 1;
                if (l < heap.Count && heap[l].Far < heap[least].Far) least = l;
                if (l + 1 < heap.Count && heap[l + 1].Far < heap[least].Far) least = l + 1;
                if (least == i) return top;
                (heap[i], heap[least]) = (heap[least], heap[i]);
                i = least;
            }
        }

        // ------------------------------------------------------------------ what is in it

        /// <summary>Whether a point lies in the smoke once it has spread <paramref name="reach"/> metres.</summary>
        public bool Holds(Vec3 p, float reach)
        {
            float x = (p.X - Middle.X) / Cell + Side / 2 - 0.5f, z = (p.Z - Middle.Z) / Cell + Side / 2 - 0.5f;
            int xi = (int)Math.Floor(x), zi = (int)Math.Floor(z);
            if (xi < 0 || zi < 0 || xi >= Side - 1 || zi >= Side - 1) return false;
            float fx = x - xi, fz = z - zi;
            int i = zi * Side + xi;
            if (Mix(_open, i, fx, fz) < 0.5f || Mix(_far, i, fx, fz) > reach) return false;
            return p.Y > Mix(_floor, i, fx, fz) - 0.3f && p.Y < Mix(_ceiling, i, fx, fz);
        }

        private static float Mix(float[] of, int i, float fx, float fz)
        {
            float a = of[i] + (of[i + 1] - of[i]) * fx, b = of[i + Side] + (of[i + Side + 1] - of[i + Side]) * fx;
            return a + (b - a) * fz;
        }

        /// <summary>Whether so much of the line from <paramref name="a"/> to <paramref name="b"/> lies in the smoke that nothing is seen along it.</summary>
        public bool Hides(Vec3 a, Vec3 b, float reach)
        {
            float length = Vec3.Distance(a, b);
            if (length < HidesAfter) return false;
            // Only the stretch that passes over the cloud.
            Vec3 way = (b - a) * (1f / length);
            float flat = way.X * way.X + way.Z * way.Z, along = flat < 1e-6f ? 0f : ((Middle.X - a.X) * way.X + (Middle.Z - a.Z) * way.Z) / flat;
            float dx = a.X + way.X * along - Middle.X, dz = a.Z + way.Z * along - Middle.Z, aside = dx * dx + dz * dz;
            if (aside > reach * reach) return false;
            float half = flat < 1e-6f ? length : (float)Math.Sqrt((reach * reach - aside) / flat);
            const float step = 0.25f;
            float seen = 0f;
            for (float t = Math.Max(0f, along - half) + step * 0.5f, end = Math.Min(length, along + half); t < end; t += step)
            {
                if (!Holds(a + way * t, reach)) continue;
                seen += step;
                if (seen >= HidesAfter) return true;
            }
            return false;
        }
    }
}
