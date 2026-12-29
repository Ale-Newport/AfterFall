using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public sealed partial class StreetPlan
    {
        // ------------------------------------------------------------------ what years have left

        /// <summary>Repairs, covers, cracks, stains, tyre marks, leaves and litter along one street.</summary>
        private void Wear(int index, float from, float to)
        {
            StreetSegment s = _segments[index];
            if (s.Use == StreetUse.Foot || !s.Road.Paved || s.Road.Airside || s.Half < 2f) return;
            Chance dice = Roll(s.Ax * 1.7f + s.Bz, s.Az * 1.3f + s.Bx);
            bool kerbed = s.Use == StreetUse.Kerbed;
            for (float at = dice.Next(0f, 5f); at < s.Length; at += dice.Next(3.2f, kerbed ? 7.5f : 13f))
            {
                float what = dice.Next(), across = dice.Next(-1f, 1f), size = dice.Next(), turn = dice.Next(), shift = dice.Next();
                // Draw every number before deciding, so one thing left out does not change all that follow.
                float yaw = (turn - 0.5f) * 0.5f;
                bool mirrored = shift > 0.5f;
                if (what < 0.14f)
                {
                    // Nobody digs up and seals again a lane that crumbles at its edges.
                    if (!kerbed && s.Half < 4f) continue;
                    // Trenches dug for a pipe run with the street or straight across it.
                    bool trench = size > 0.55f;
                    float half = 0.45f + size * 0.75f;
                    Lay(index, turn < 0.5f ? StreetArt.PatchA : StreetArt.PatchB, at, across * (s.Half - 1f), trench ? 1.5707964f : 0f, trench ? Math.Min(s.Half * 0.55f, half * 1.6f) : half * 1.3f, half * 0.8f, 0.9f, mirrored);
                }
                else if (what < 0.32f) Lay(index, turn < 0.5f ? StreetArt.CrackA : StreetArt.CrackB, at, across * (s.Half - 1f), turn * 6.2831853f, 0.9f + size * 1.1f, 0.9f + size * 1.1f, 0.85f, mirrored);
                else if (what < 0.43f) Lay(index, StreetArt.Seal, at, across * (s.Half - 0.8f), size > 0.7f ? 1.5707964f + yaw : yaw * 0.5f, 1.2f + size * 1.6f, 0.13f, 0.9f, mirrored, shift);
                else if (what < 0.56f) Lay(index, StreetArt.Oil, at, (across > 0f ? 1f : -1f) * s.Half * (0.42f + size * 0.2f), turn * 6.2831853f, 0.35f + size * 0.6f, 0.35f + size * 0.6f, 0.75f, mirrored);
                else if (what < 0.6f) Lay(index, StreetArt.Pothole, at, across * (s.Half - 0.9f), turn * 6.2831853f, 0.28f + size * 0.4f, 0.28f + size * 0.34f, 1f, mirrored);
                else if (what < 0.68f) Lay(index, StreetArt.Manhole, at, (across > 0f ? 1f : -1f) * s.Half * 0.42f, turn * 6.2831853f, 0.36f, 0.36f, 1f, mirrored);
                else if (what < 0.72f && kerbed) Lay(index, StreetArt.Cover, at, (across > 0f ? 1f : -1f) * (s.Half + 0.9f + size * 0.7f), 0f, 0.3f, 0.3f, 1f, mirrored);
                else if (what < 0.84f) Lay(index, StreetArt.Leaves, at, (across > 0f ? 1f : -1f) * (s.Half - 0.3f + size * 1.6f), turn * 6.2831853f, 0.5f + size * 0.7f, 0.5f + size * 0.7f, 0.95f, mirrored);
                else if (kerbed || what > 0.95f)
                {
                    float side = (across > 0f ? 1f : -1f) * (Math.Abs(across) < 0.25f ? s.Half * size : s.Half - 0.45f + size * 1.8f);
                    StreetArt art = what < 0.92f ? StreetArt.Paper : what < 0.97f ? StreetArt.Can : StreetArt.Bag;
                    float half = art == StreetArt.Can ? 0.07f : art == StreetArt.Bag ? 0.2f : 0.13f + size * 0.05f;
                    Lay(index, art, at, side, turn * 6.2831853f, half, half, 1f, mirrored);
                }
            }
            // Tyres locked on the way to a stop: a pair of black tracks in the incoming lane.
            for (int end = 0; end < 2; end++)
            {
                float line = end == 0 ? from : to, chance = dice.Next(), back = dice.Next(0.3f, 4f), half = dice.Next(2.2f, 4.5f);
                if (chance > 0.4f || line < 4f || s.Length < line + back + half * 2f + 1f || s.Half < 2.9f) continue;
                float at = end == 0 ? line + back + half : s.Length - line - back - half, lane = s.Half * 0.5f * (end == 0 ? -1f : 1f);
                for (int track = -1; track <= 1; track += 2) Lay(index, StreetArt.Skid, at, lane + track * 0.74f, (chance - 0.2f) * 0.08f, half, 0.11f, 0.8f, end == 0);
            }
        }

        // One thing on a street: metres along it, metres right of its middle and a turn from its direction.
        private void Lay(int index, StreetArt art, float along, float across, float turn, float halfLength, float halfWidth, float strength, bool mirrored, float shift = 0f)
        {
            StreetSegment s = _segments[index];
            float x = s.Ax + s.Dx * along + s.Dz * across, z = s.Az + s.Dz * along - s.Dx * across;
            if (!Mine(x, z)) return;
            float dx = s.Dx, dz = s.Dz;
            if (turn != 0f)
            {
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                dx = s.Dx * cos + s.Dz * sin;
                dz = s.Dz * cos - s.Dx * sin;
            }
            // Whatever belongs in the carriageway stays there, and nothing flat may cut through the kerb stones.
            float edge = EdgeAt(x, z), side = Math.Abs(dx * s.Dz - dz * s.Dx), reach = halfLength * side + halfWidth * (float)Math.Sqrt(Math.Max(0f, 1f - side * side));
            bool loose = art == StreetArt.Leaves || art == StreetArt.Cover || art == StreetArt.Paper || art == StreetArt.Can || art == StreetArt.Bag;
            if (s.Use == StreetUse.Kerbed && (loose ? edge > 3f : edge > -reach - 0.1f)) return;
            if (edge > -reach - 0.05f && edge < reach + 0.55f) return;
            if (art == StreetArt.Manhole && OnCrossing(x, z, 0.6f)) return;
            Mark(art, x, z, dx, dz, halfLength, halfWidth, strength, shift, mirrored);
        }

        /// <summary>The square of bare earth a street tree stands in, square to its street.</summary>
        private void Pit(in Vec3 tree)
        {
            if (!Mine(tree.X, tree.Z)) return;
            float best = float.MaxValue, dx = 0f, dz = 1f;
            foreach (int i in Near(tree.X, tree.Z))
            {
                StreetSegment s = _segments[i];
                if (s.Use != StreetUse.Kerbed) continue;
                float e = s.Edge(tree.X, tree.Z);
                if (e >= best) continue;
                best = e;
                dx = s.Dx;
                dz = s.Dz;
            }
            if (best < 1.2f || best > 3.4f) return; // on the grass, or in the way
            Mark(StreetArt.TreePit, tree.X, tree.Z, dx, dz, 0.68f, 0.68f, 1f);
        }

        // ------------------------------------------------------------------ kerbs

        /// <summary>
        /// Follows the outline of the kerbed streets over a one-metre grid (marching squares, each crossing refined on
        /// the outline itself). The grid is the same for every chunk, so runs meet exactly at chunk borders.
        /// </summary>
        private void TraceKerbs()
        {
            const int cells = (int)Size, side = cells + 1, block = (int)Bin;
            var field = new float[side * side];
            for (int i = 0; i < field.Length; i++) field[i] = 99f;
            const int blocks = cells / block;
            var live = new bool[blocks * blocks];
            for (int bz = 0; bz < blocks; bz++)
                for (int bx = 0; bx < blocks; bx++)
                {
                    float mx = _minX + (bx + 0.5f) * Bin, mz = _minZ + (bz + 0.5f) * Bin;
                    int[] near = Near(mx, mz);
                    bool any = false;
                    foreach (int i in near) any |= _segments[i].Use == StreetUse.Kerbed && _segments[i].Edge(mx, mz) < 12.5f;
                    if (!any) continue;
                    live[bz * blocks + bx] = true;
                    for (int z = bz * block; z <= (bz + 1) * block; z++)
                        for (int x = bx * block; x <= (bx + 1) * block; x++)
                            field[z * side + x] = EdgeOf(near, _minX + x, _minZ + z);
                }
            var next = new Dictionary<int, int>();
            var entered = new HashSet<int>();
            void Link(int from, int to)
            {
                next[from] = to;
                entered.Add(to);
            }
            for (int bz = 0; bz < blocks; bz++)
                for (int bx = 0; bx < blocks; bx++)
                {
                    if (!live[bz * blocks + bx]) continue;
                    for (int z = bz * block; z < (bz + 1) * block; z++)
                        for (int x = bx * block; x < (bx + 1) * block; x++)
                        {
                            int i = z * side + x;
                            int kind = (field[i] < 0f ? 1 : 0) | (field[i + 1] < 0f ? 2 : 0) | (field[i + side + 1] < 0f ? 4 : 0) | (field[i + side] < 0f ? 8 : 0);
                            if (kind == 0 || kind == 15) continue;
                            // The carriageway stays on the left of every step.
                            int south = i * 2, east = (i + 1) * 2 + 1, north = (i + side) * 2, west = i * 2 + 1;
                            switch (kind)
                            {
                                case 1: Link(south, west); break;
                                case 2: Link(east, south); break;
                                case 3: Link(east, west); break;
                                case 4: Link(north, east); break;
                                case 6: Link(north, south); break;
                                case 7: Link(north, west); break;
                                case 8: Link(west, north); break;
                                case 9: Link(south, north); break;
                                case 11: Link(east, north); break;
                                case 12: Link(west, east); break;
                                case 13: Link(south, east); break;
                                case 14: Link(west, south); break;
                                default:
                                    // Two opposite corners on the road: joined or apart, as the middle says. The mean of the corners
                                    // does not know it: the tip of an island may run between them, and would be cut off.
                                    float midX = _minX + x + 0.5f, midZ = _minZ + z + 0.5f;
                                    bool joined = EdgeOf(Near(midX, midZ), midX, midZ) < 0f;
                                    if (kind == 5)
                                    {
                                        Link(south, joined ? east : west);
                                        Link(north, joined ? west : east);
                                    }
                                    else
                                    {
                                        Link(east, joined ? north : south);
                                        Link(west, joined ? south : north);
                                    }
                                    break;
                            }
                        }
                }
            var starts = new List<int>();
            foreach (int e in next.Keys)
                if (!entered.Contains(e)) starts.Add(e);
            starts.Sort();
            foreach (int e in starts) Follow(e);
            var loops = new List<int>(next.Keys);
            loops.Sort();
            foreach (int e in loops)
                if (next.ContainsKey(e)) Follow(e);

            void Follow(int edge)
            {
                var points = new List<Vec3>();
                int first = edge;
                while (true)
                {
                    points.Add(On(edge));
                    if (!next.TryGetValue(edge, out int to)) break;
                    next.Remove(edge);
                    edge = to;
                    if (edge == first)
                    {
                        points.Add(points[0]);
                        break;
                    }
                }
                AddRun(points);
            }

            // Where the outline cuts a grid edge.
            Vec3 On(int edge)
            {
                int i = edge >> 1, x = i % side, z = i / side;
                bool vertical = (edge & 1) == 1;
                float ax = _minX + x, az = _minZ + z, fa = field[i], fb = field[vertical ? i + side : i + 1];
                float lo = 0f, hi = 1f;
                int[] near = Near(ax, az);
                float t = fa / (fa - fb);
                for (int step = 0; step < 3; step++)
                {
                    float f = EdgeOf(near, ax + (vertical ? 0f : t), az + (vertical ? t : 0f));
                    if (Math.Abs(f) < 0.002f) break;
                    if (f < 0f == fa < 0f)
                    {
                        lo = t;
                        fa = f;
                    }
                    else
                    {
                        hi = t;
                        fb = f;
                    }
                    t = lo + (hi - lo) * fa / (fa - fb);
                }
                return new Vec3(ax + (vertical ? 0f : t), 0f, az + (vertical ? t : 0f));
            }
        }

        private float EdgeOf(int[] near, float x, float z)
        {
            StreetEdge edge = StreetEdge.Far;
            foreach (int i in near)
                if (_segments[i].Use == StreetUse.Kerbed) edge.Add(_segments[i], x, z);
            return edge.Value;
        }

        /// <summary>Metres of kerb round the smallest island that gets any.</summary>
        public const float SmallestIsland = 8f;

        private void AddRun(List<Vec3> points)
        {
            // Drop crowded points and those a straight kerb does not need; the first and last meet the next chunk's.
            var kept = new List<Vec3> { points[0] };
            int from = 0;
            for (int i = 1; i < points.Count - 1; i++)
            {
                Vec3 a = points[from], p = points[i], b = points[i + 1];
                float gap = Vec3.DistanceXZ(a, p), span = Vec3.DistanceXZ(a, b);
                if (gap < 0.35f) continue;
                bool straight = true;
                for (int k = from + 1; k <= i && straight; k++)
                    straight = WorldLayout.DistanceToSegmentXZ(points[k].X, points[k].Z, a, b, out _) < 0.008f;
                if (straight && span < 2f) continue;
                kept.Add(p);
                from = i;
            }
            kept.Add(points[points.Count - 1]);
            var run = new List<KerbPoint>(kept.Count);
            float along = 0f;
            for (int i = 0; i < kept.Count; i++)
            {
                Vec3 p = kept[i];
                if (i > 0) along += Vec3.DistanceXZ(kept[i - 1], p);
                const float d = 0.15f;
                float nx = EdgeAt(p.X + d, p.Z) - EdgeAt(p.X - d, p.Z), nz = EdgeAt(p.X, p.Z + d) - EdgeAt(p.X, p.Z - d);
                float n = (float)Math.Sqrt(nx * nx + nz * nz);
                if (n < 1e-4f) n = 1f;
                run.Add(new KerbPoint { X = p.X, Z = p.Z, Nx = nx / n, Nz = nz / n, Along = along, Height = KerbHeight(p.X, p.Z) });
            }
            // Between two carriageways that part, the outline can close round less than a square metre: no island, only a stub in the road.
            bool ring = points[0].Equals(points[points.Count - 1]);
            if (along > (ring ? SmallestIsland : 1.5f)) Kerbs.Add(run);
        }

        /// <summary>
        /// Kerbs drop level with the road for crossings and paths, lie flat across the mouth of a drive or yard and
        /// stop (−1) where a road without kerbs carries on.
        /// </summary>
        private float KerbHeight(float x, float z)
        {
            float height = 1f;
            foreach (Zebra c in _zebras)
            {
                float px = x - c.X, pz = z - c.Z;
                if (Math.Abs(px * c.Dx + pz * c.Dz) > c.HalfWalk + 2.5f) continue;
                height = Math.Min(height, 0.18f + 0.82f * Smooth(0f, 0.9f, Math.Abs(px * c.Dz - pz * c.Dx) - c.HalfRoad * 0.85f));
            }
            foreach (int i in Near(x, z))
            {
                StreetSegment s = _segments[i];
                if (s.Use == StreetUse.Kerbed) continue;
                float edge = s.Edge(x, z);
                if (s.Use == StreetUse.Lane && s.Half >= 2.9f && edge < -0.2f) return -1f; // the street goes on without kerbs
                float open = Smooth(0f, 0.9f, edge - 0.1f);
                height = Math.Min(height, s.Use == StreetUse.Foot ? 0.18f + 0.82f * open : open);
            }
            return height;
        }

        private static float Smooth(float a, float b, float x)
        {
            float t = Math.Max(0f, Math.Min(1f, (x - a) / (b - a)));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Drains against the kerb, and dirt and leaves washed along it.</summary>
        private void Gutters()
        {
            for (int r = 0; r < Kerbs.Count; r++)
            {
                List<KerbPoint> run = Kerbs[r];
                Chance dice = Roll(run[0].X + run[run.Count - 1].Z, run[0].Z + run[run.Count - 1].X);
                float drain = dice.Next(6f, 26f), drift = dice.Next(0f, 9f);
                for (int i = 1; i < run.Count - 1; i++)
                {
                    KerbPoint p = run[i];
                    if (p.Along >= drain && p.Height > 0.9f)
                    {
                        drain = p.Along + dice.Next(22f, 38f);
                        const float inset = 0.24f;
                        Mark(StreetArt.Drain, p.X - p.Nx * inset, p.Z - p.Nz * inset, p.Nz, -p.Nx, 0.3f, 0.2f, 1f);
                    }
                    if (p.Along < drift) continue;
                    float length = dice.Next(2.5f, 9f), strength = dice.Next(0.45f, 1f), width = dice.Next(0.35f, 0.75f), shift = dice.Next();
                    int last = i;
                    while (last < run.Count - 1 && run[last].Along < p.Along + length) last++;
                    drift = p.Along + length + dice.Next(1f, 14f);
                    if (last > i) Drifts.Add(new KerbDrift { Run = r, First = i, Count = last - i + 1, Width = width, Strength = strength, Shift = shift });
                }
            }
        }
    }
}
