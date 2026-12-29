using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>A ceiling lamp of a room.</summary>
    public sealed class RoomLamp
    {
        public PlanRoom Room;
        public float X, Z;

        /// <summary>It hangs over a dining table and is drawn with it.</summary>
        public bool OverTable;
    }

    /// <summary>
    /// How bright each part of a floor is, seen from above: for every cell the strength of the light and the side it comes
    /// from, four bytes each (the strength's square root, x and z towards the light about 128, and one more for the caller).
    /// </summary>
    public sealed class RoomLightMap
    {
        /// <summary>The strength a full byte stands for.</summary>
        public const float Full = 1.25f;

        internal RoomLightMap(BuildingPlan plan)
        {
            HalfWidth = plan.Width * 0.5f;
            HalfDepth = plan.Depth * 0.5f;
            Cell = RoomLight.CellFor(plan);
            Data = new byte[RoomLight.Size * RoomLight.Size * 4];
        }

        /// <summary>Metres a side of a cell. Cell (0, 0) begins at the building's corner (-x, -z).</summary>
        public readonly float Cell;

        public readonly float HalfWidth, HalfDepth;

        /// <summary><see cref="RoomLight.Size"/> rows of as many cells.</summary>
        public readonly byte[] Data;

        /// <summary>The light at a place in the plan's frame, with the direction it comes from (length 0 to 1).</summary>
        public float At(float x, float z, out float towardsX, out float towardsZ) => At(x, z, out towardsX, out towardsZ, out _);

        /// <summary>The same with the map's fourth value, 0 to 1.</summary>
        public float At(float x, float z, out float towardsX, out float towardsZ, out float extra)
        {
            float u = Math.Max(0f, Math.Min(RoomLight.Size - 1.001f, (x + HalfWidth) / Cell - 0.5f));
            float v = Math.Max(0f, Math.Min(RoomLight.Size - 1.001f, (z + HalfDepth) / Cell - 0.5f));
            int i = (int)u, j = (int)v;
            float fu = u - i, fv = v - j;
            float Read(int channel)
            {
                int at = (j * RoomLight.Size + i) * 4 + channel, up = at + RoomLight.Size * 4;
                return (Data[at] * (1f - fu) + Data[at + 4] * fu) * (1f - fv) + (Data[up] * (1f - fu) + Data[up + 4] * fu) * fv;
            }
            towardsX = Read(1) / 127.5f - 1f;
            towardsZ = Read(2) / 127.5f - 1f;
            extra = Read(3) / 255f;
            float root = Read(0) / 255f;
            return root * root * Full;
        }
    }

    /// <summary>
    /// The storeys of a building that have light in their rooms, three at most, and those worked out beside them for a survivor
    /// who is on the way there. A range that ends below its start is empty.
    /// </summary>
    public readonly struct LitStoreys
    {
        public readonly int From, To, NextFrom, NextTo;

        public LitStoreys(int from, int to, int nextFrom = 0, int nextTo = -1)
        {
            From = from;
            To = to;
            NextFrom = nextFrom;
            NextTo = nextTo;
        }

        /// <summary>
        /// A lift is getting the storey <paramref name="lift"/> ready. Until the survivor steps out there, the one they are
        /// <paramref name="standing"/> on and its neighbours keep their light.
        /// </summary>
        public static LitStoreys Riding(int floors, int standing, int lift)
        {
            int from = Math.Max(0, lift - 1), to = Math.Min(floors - 1, lift + 1);
            return standing == lift ? new LitStoreys(from, to) : new LitStoreys(Math.Max(0, standing - 1), Math.Min(floors - 1, standing + 1), from, to);
        }
    }

    /// <summary>
    /// The light in a building's rooms, worked out from its plan: daylight comes in at the windows, falls off into the
    /// room, bounces about in it and finds its way through doorways into the hall; ceiling lamps do the same from
    /// where they hang. Pure and deterministic, a few milliseconds a floor: made for worker threads.
    /// </summary>
    public static class RoomLight
    {
        /// <summary>Cells a side of a map.</summary>
        public const int Size = 128;

        /// <summary>How much light a doorway lets through: its door is shut as often as not.</summary>
        private const float Doorway = 0.45f;

        /// <summary>How far bounced light carries, in metres.</summary>
        private const float Carry = 2.2f;

        public static float CellFor(BuildingPlan p) => Math.Max(0.25f, Math.Max(p.Width, p.Depth) / 100f);

        // ------------------------------------------------------------------ lamps

        /// <summary>Where the lamps of a floor hang: one in the middle of a room, several in a long or a large one.</summary>
        public static List<RoomLamp> Lamps(BuildingPlan plan, int floor)
        {
            var lamps = new List<RoomLamp>();
            foreach (PlanRoom r in plan.Rooms)
            {
                if (r.Floor != floor) continue;
                float x0 = Math.Min(r.X0, r.X1), x1 = Math.Max(r.X0, r.X1), z0 = Math.Min(r.Z0, r.Z1), z1 = Math.Max(r.Z0, r.Z1);
                if (Math.Min(x1 - x0, z1 - z0) < 0.9f) continue;
                int nx = Math.Max(1, (int)Math.Round((x1 - x0) / 4.8f)), nz = Math.Max(1, (int)Math.Round((z1 - z0) / 4.8f));
                PlanDecor table = nx * nz > 1 ? null : plan.Decor.Find(d => d.Kind == "dining" && plan.DomesticRevision && d.Floor == floor && d.X > x0 && d.X < x1 && d.Z > z0 && d.Z < z1);
                if (table != null)
                {
                    lamps.Add(new RoomLamp { Room = r, X = table.X, Z = table.Z, OverTable = true });
                    continue;
                }
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        float x = x0 + (x1 - x0) * (i + 0.5f) / nx, z = z0 + (z1 - z0) * (j + 0.5f) / nz;
                        // Nothing hangs in the opening the stairs rise through: beside it, if the room is wide enough.
                        PlanHole hole = plan.Holes.Find(h => h.Floor == floor + 1 && Over(h, x, z));
                        if (hole != null)
                        {
                            float left = Math.Min(hole.X0, hole.X1) - x0, right = x1 - Math.Max(hole.X0, hole.X1);
                            if (Math.Max(left, right) < 0.8f) continue;
                            x = left > right ? x0 + left * 0.5f : x1 - right * 0.5f;
                        }
                        lamps.Add(new RoomLamp { Room = r, X = x, Z = z });
                    }
            }
            return lamps;
        }

        private static bool Over(PlanHole h, float x, float z) =>
            x > Math.Min(h.X0, h.X1) - 0.25f && x < Math.Max(h.X0, h.X1) + 0.25f && z > Math.Min(h.Z0, h.Z1) - 0.25f && z < Math.Max(h.Z0, h.Z1) + 0.25f;

        // ------------------------------------------------------------------ the two maps of a floor

        /// <summary>
        /// Daylight on a floor, 1 where it is as light as in the open. <paramref name="changed"/>: windows of the building that were
        /// drawn or boarded up since (null: none).
        /// </summary>
        public static RoomLightMap Daylight(BuildingPlan plan, int floor, Dictionary<string, WindowState> changed = null)
        {
            using var grid = new Grid(plan, floor);
            foreach (PlanWall w in plan.Walls)
            {
                if (w.Floor != floor || !w.Exterior) continue;
                foreach (PlanOpening o in w.Openings)
                {
                    BuildingPlanValidator.OpeningCentre(w, o, out float x, out float z);
                    float inward = w.AlongX ? -Math.Sign(w.Z0) : -Math.Sign(w.X0), face = w.Thickness * 0.5f + 0.02f;
                    if (o.Kind != PlanOpeningKind.Window)
                    {
                        // The pane of a street door.
                        grid.Window(w.AlongX ? x : x + inward * face, w.AlongX ? z + inward * face : z, w.AlongX ? 0f : inward, w.AlongX ? inward : 0f, 0.4f, 0.6f);
                        continue;
                    }
                    // A wide window shines from two places.
                    int parts = o.Width > 2f ? 2 : 1;
                    float left = 1f;
                    if (changed != null && PlanWindows.Of(plan, w, o) is PlanWindow pane && changed.TryGetValue(pane.Key, out WindowState now)) left = WindowRules.Light(pane, now);
                    float glass = o.Width / parts * (o.Top - o.Bottom) * 0.85f * left, rise = (o.Top + o.Bottom) * 0.5f - 1.1f;
                    for (int i = 0; i < parts; i++)
                    {
                        float along = parts == 1 ? 0f : (i - 0.5f) * o.Width * 0.5f;
                        grid.Window(w.AlongX ? x + along : x + inward * face, w.AlongX ? z + inward * face : z + along,
                            w.AlongX ? 0f : inward, w.AlongX ? inward : 0f, glass, rise);
                    }
                }
            }
            return grid.Finish(0.9f, 0.006f, e => 2.7f * (float)Math.Pow(e, 0.72), null);
        }

        /// <summary>
        /// The light of a floor's lamps. <paramref name="strength"/>: how brightly each burns, 0 to 1;
        /// <paramref name="warmth"/>: its colour, 0 white to 1 amber, kept in the map's last byte.
        /// </summary>
        public static RoomLightMap Lamplight(BuildingPlan plan, int floor, List<RoomLamp> lamps, float[] strength, float[] warmth)
        {
            using var grid = new Grid(plan, floor);
            for (int i = 0; i < lamps.Count; i++)
                if (strength[i] > 0f) grid.Lamp(lamps[i].X, lamps[i].Z, strength[i], warmth[i]);
            return grid.Finish(0.7f, 0f, e => 1.2f * (1f - (float)Math.Exp(-0.85f * e)), grid.Warmth);
        }

        // ------------------------------------------------------------------ a floor in cells

        /// <summary>What a floor is worked out in. Kept for the next one: storeys are lit all the time while the survivor moves about the city.</summary>
        private sealed class Cells
        {
            private static readonly Stack<Cells> Idle = new Stack<Cells>();

            public readonly bool[] Room = new bool[Size * Size];
            public readonly float[] Right = new float[Size * Size], Up = new float[Size * Size];
            public readonly float[] Light = new float[Size * Size], FromX = new float[Size * Size], FromZ = new float[Size * Size], Warm = new float[Size * Size];
            public readonly float[] Spread = new float[Size * Size], SpreadWarm = new float[Size * Size], Strength = new float[Size * Size];

            public static Cells Take(int count)
            {
                Cells c = null;
                lock (Idle)
                    if (Idle.Count > 0) c = Idle.Pop();
                if (c == null) return new Cells();
                Array.Clear(c.Room, 0, count);
                Array.Clear(c.Light, 0, count);
                Array.Clear(c.FromX, 0, count);
                Array.Clear(c.FromZ, 0, count);
                Array.Clear(c.Warm, 0, count);
                return c;
            }

            public static void Give(Cells c)
            {
                lock (Idle) Idle.Push(c);
            }
        }

        private sealed class Grid : IDisposable
        {
            private readonly RoomLightMap _map;
            private readonly Cells _cells;
            private readonly int _across, _deep, _count;
            private readonly float _x0, _z0, _cell;
            private readonly bool[] _room;
            private readonly float[] _right, _up; // how much passes to the next cell in x and in z
            private readonly float[] _light, _fromX, _fromZ, _warm;

            public Grid(BuildingPlan p, int floor)
            {
                _map = new RoomLightMap(p);
                _cell = _map.Cell;
                _x0 = -_map.HalfWidth;
                _z0 = -_map.HalfDepth;
                _across = Math.Min(Size, (int)Math.Ceiling(p.Width / _cell));
                _deep = Math.Min(Size, (int)Math.Ceiling(p.Depth / _cell));
                _count = _across * _deep;
                _cells = Cells.Take(_count);
                _room = _cells.Room;
                _right = _cells.Right;
                _up = _cells.Up;
                _light = _cells.Light;
                _fromX = _cells.FromX;
                _fromZ = _cells.FromZ;
                _warm = _cells.Warm;
                foreach (PlanRoom r in p.Rooms)
                {
                    if (r.Floor != floor) continue;
                    float x0 = Math.Min(r.X0, r.X1), x1 = Math.Max(r.X0, r.X1), z0 = Math.Min(r.Z0, r.Z1), z1 = Math.Max(r.Z0, r.Z1);
                    for (int j = 0; j < _deep; j++)
                        for (int i = 0; i < _across; i++)
                            if (X(i) >= x0 && X(i) <= x1 && Z(j) >= z0 && Z(j) <= z1) _room[j * _across + i] = true;
                }
                for (int j = 0; j < _deep; j++)
                    for (int i = 0; i < _across; i++)
                    {
                        _right[j * _across + i] = i + 1 < _across ? 1f : 0f;
                        _up[j * _across + i] = j + 1 < _deep ? 1f : 0f;
                    }
                foreach (PlanWall w in p.Walls)
                    if (w.Floor == floor && !w.Exterior) Close(w);
            }

            public void Dispose() => Cells.Give(_cells);

            private float X(int i) => _x0 + (i + 0.5f) * _cell;
            private float Z(int j) => _z0 + (j + 0.5f) * _cell;

            // The wall stands between the two rows of cells on either side of its middle.
            private void Close(PlanWall w)
            {
                float at = w.AlongX ? w.Z0 : w.X0, from = w.AlongX ? Math.Min(w.X0, w.X1) : Math.Min(w.Z0, w.Z1);
                int line = (int)Math.Floor((at - (w.AlongX ? _z0 : _x0)) / _cell - 0.5f);
                if (line < 0 || line >= (w.AlongX ? _deep : _across) - 1) return;
                for (int k = 0; k < (w.AlongX ? _across : _deep); k++)
                {
                    float u = (w.AlongX ? X(k) : Z(k)) - from;
                    if (u < -_cell || u > w.Length + _cell) continue;
                    float open = 0f;
                    foreach (PlanOpening o in w.Openings)
                        if (o.Kind == PlanOpeningKind.Door && Math.Abs(u - o.Center) < o.Width * 0.5f) open = Doorway;
                    if (w.AlongX) _up[line * _across + k] = Math.Min(_up[line * _across + k], open);
                    else _right[k * _across + line] = Math.Min(_right[k * _across + line], open);
                }
            }

            public void Window(float x, float z, float inX, float inZ, float glass, float rise)
            {
                Shine(x, z, (float)Math.Sqrt(glass / 0.012f), (dx, dz) =>
                {
                    float square = dx * dx + dz * dz + rise * rise, away = (float)Math.Sqrt(square);
                    float facing = (dx * inX + dz * inZ) / Math.Max(away, 0.05f);
                    return facing <= 0f ? 0f : glass * facing / (3.14f * square + glass);
                }, 0f, 1f); // it is as wide as that: right before it the light does not come from one point in the wall
            }

            public void Lamp(float x, float z, float strength, float warmth) =>
                Shine(x, z, 9f, (dx, dz) => strength * 1.4f / (1.4f + dx * dx + dz * dz), warmth, 0.35f);

            // Nearer than size its light comes from more and more sides at once.
            private void Shine(float x, float z, float reach, Func<float, float, float> strength, float warmth, float size)
            {
                int i0 = Math.Max(0, Math.Min(_across - 1, (int)((x - _x0) / _cell))), j0 = Math.Max(0, Math.Min(_deep - 1, (int)((z - _z0) / _cell)));
                int n = (int)Math.Ceiling(reach / _cell);
                for (int j = Math.Max(0, j0 - n); j <= Math.Min(_deep - 1, j0 + n); j++)
                    for (int i = Math.Max(0, i0 - n); i <= Math.Min(_across - 1, i0 + n); i++)
                    {
                        int at = j * _across + i;
                        if (!_room[at]) continue;
                        float dx = X(i) - x, dz = Z(j) - z, e = strength(dx, dz);
                        if (e < 0.004f) continue;
                        e *= Passes(i0, j0, i, j);
                        if (e <= 0f) continue;
                        float away = Math.Max(size, (float)Math.Sqrt(dx * dx + dz * dz));
                        _light[at] += e;
                        _fromX[at] -= e * dx / away;
                        _fromZ[at] -= e * dz / away;
                        _warm[at] += e * warmth;
                    }
            }

            /// <summary>What walls leave of a ray between two cells.</summary>
            private float Passes(int i, int j, int toI, int toJ)
            {
                int di = Math.Sign(toI - i), dj = Math.Sign(toJ - j), across = Math.Abs(toI - i), deep = Math.Abs(toJ - j);
                int error = across - deep;
                float pass = 1f;
                while ((i != toI || j != toJ) && pass > 0f)
                {
                    int twice = error * 2;
                    if (twice > -deep && i != toI)
                    {
                        error -= deep;
                        pass *= _right[j * _across + (di > 0 ? i : i - 1)];
                        i += di;
                    }
                    if (twice < across && j != toJ)
                    {
                        error += across;
                        pass *= _up[(dj > 0 ? j : j - 1) * _across + i];
                        j += dj;
                    }
                }
                return pass;
            }

            public float Warmth(int at) => _warm[at];

            /// <summary>Lets the light bounce, fills the cells inside walls and writes the map.</summary>
            public RoomLightMap Finish(float bounce, float least, Func<float, float> seen, Func<int, float> extra)
            {
                float[] spread = Spread(_light, _cells.Spread), warm = extra != null ? Spread(_warm, _cells.SpreadWarm) : null;
                float[] strength = _cells.Strength;
                for (int at = 0; at < _count; at++) strength[at] = _room[at] ? _light[at] + bounce * spread[at] + least : -1f;
                byte[] data = _map.Data;
                for (int j = 0; j < Size; j++)
                    for (int i = 0; i < Size; i++)
                    {
                        // Beyond the building its last cells go on.
                        int at = Math.Min(j, _deep - 1) * _across + Math.Min(i, _across - 1), source = at;
                        if (strength[at] < 0f) source = Beside(strength, Math.Min(i, _across - 1), Math.Min(j, _deep - 1));
                        int o = (j * Size + i) * 4;
                        if (source < 0)
                        {
                            data[o + 1] = data[o + 2] = 128;
                            continue;
                        }
                        float e = strength[source], all = Math.Max(e, 1e-5f);
                        data[o] = Byte((float)Math.Sqrt(seen(e) / RoomLightMap.Full));
                        data[o + 1] = Byte(_fromX[source] / all * 0.5f + 0.5f);
                        data[o + 2] = Byte(_fromZ[source] / all * 0.5f + 0.5f);
                        if (extra != null) data[o + 3] = Byte((_warm[source] + bounce * warm[source]) / all);
                    }
                return _map;
            }

            // A cell within a wall goes on as the room on its side of it: no light shows through along the skirting.
            private int Beside(float[] strength, int i, int j)
            {
                int best = -1;
                for (int r = 1; r <= 3 && best < 0; r++)
                    for (int y = Math.Max(0, j - r); y <= Math.Min(_deep - 1, j + r); y++)
                        for (int x = Math.Max(0, i - r); x <= Math.Min(_across - 1, i + r); x++)
                        {
                            int at = y * _across + x;
                            if (strength[at] < 0f || (best >= 0 && strength[at] >= strength[best]) || Passes(i, j, x, y) < 1f) continue;
                            best = at;
                        }
                return best;
            }

            private static byte Byte(float v) => (byte)Math.Max(0, Math.Min(255, (int)(v * 255f + 0.5f)));

            /// <summary>The same light spread evenly over <see cref="Carry"/> metres, through doorways but not through walls.</summary>
            private float[] Spread(float[] source, float[] v)
            {
                float hold = _cell * _cell / (Carry * Carry);
                Array.Copy(source, v, _count);
                for (int sweep = 0; sweep < 36; sweep++)
                    for (int k = 0; k < _count; k++)
                    {
                        // There and back by turns, so light runs both ways alike.
                        int at = (sweep & 1) == 0 ? k : _count - 1 - k, i = at % _across, j = at / _across;
                        float sum = hold * source[at], weight = hold;
                        if (i > 0) Add(_right[at - 1], v[at - 1]);
                        if (i < _across - 1) Add(_right[at], v[at + 1]);
                        if (j > 0) Add(_up[at - _across], v[at - _across]);
                        if (j < _deep - 1) Add(_up[at], v[at + _across]);
                        v[at] += 1.7f * (sum / weight - v[at]);
                        void Add(float pass, float next)
                        {
                            sum += pass * next;
                            weight += pass;
                        }
                    }
                return v;
            }
        }
    }
}
