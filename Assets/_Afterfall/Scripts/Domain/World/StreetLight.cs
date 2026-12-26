using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>When a lamp of the street burns: street lamps all night, the others with the hours of their shop.</summary>
    public enum LampHours { Night, Evening, ShopHours, AllNight }

    /// <summary>A lamp as its street sees it: where it stands, how strong it is and which way it throws its light.</summary>
    public struct StreetSource
    {
        public float X, Z;

        /// <summary>The height of the pavement below it.</summary>
        public float Ground;

        /// <summary>Light on the pavement right below or before it, and how far any of it gets, in metres.</summary>
        public float Strength, Reach;

        /// <summary>The way a shop's front looks (length 1); zero for a lamp that shines to all sides.</summary>
        public float TowardsX, TowardsZ;

        /// <summary>The colour of a shop's window or sign (linear, any strength). Street lamps all have the one of their glass.</summary>
        public float Red, Green, Blue;

        public LampHours Hours;
    }

    /// <summary>The ground a building stands on: light does not pass.</summary>
    public struct Footprint
    {
        public float X, Z, Cos, Sin, HalfWidth, HalfDepth;

        public static Footprint Of(PropPlacement block)
        {
            BuildingPlans.CityShape shape = BuildingPlans.ShapeOf(block);
            Afterfall.Core.Vec3 at = BuildingPlans.CityOrigin(block, shape);
            double turn = block.Yaw * Math.PI / 180;
            return new Footprint { X = at.X, Z = at.Z, Cos = (float)Math.Cos(turn), Sin = (float)Math.Sin(turn), HalfWidth = shape.Width * 0.5f, HalfDepth = shape.Depth * 0.5f };
        }
    }

    /// <summary>
    /// The soft light the lamps of a city leave in its streets, seen from above in cells of two metres: what falls on walls,
    /// pavement and people around a lamp, thrown back between the fronts, and stopped by the buildings. The four bytes of a cell
    /// are the square roots of the light by <see cref="LampHours"/>, so that lamps go out with their hour without a new map.
    /// Reused from one place to the next: <see cref="StreetLight.Build"/> overwrites it.
    /// </summary>
    public sealed class StreetLightMap
    {
        public const int Size = 512, Coarse = Size / 2;
        public const float Cell = 2f, Metres = Size * Cell;

        /// <summary>The light a full byte stands for.</summary>
        public const float Full = 1.6f;

        /// <summary>The world point of the map's corner.</summary>
        public float CornerX { get; internal set; }
        public float CornerZ { get; internal set; }

        /// <summary>How many lamps shine in it.</summary>
        public int Lamps { get; internal set; }

        public readonly byte[] Light = new byte[Size * Size * 4];

        /// <summary>For every four cells: the side the light comes from (x, z, length 0 to 1) and the height of the street.</summary>
        public readonly float[] From = new float[Coarse * Coarse * 3];

        /// <summary>For every four cells how much of the night sky lights it: 1 in a street of common width and in the open, less in an alley.</summary>
        public readonly float[] Sky = new float[Coarse * Coarse];

        /// <summary>For every four cells the colour of what shops and signs throw there (linear, its strongest part a full byte); the fourth byte is not used.</summary>
        public readonly byte[] Hue = new byte[Coarse * Coarse * 4];

        /// <summary>The colour of a shop's light where none has told its own.</summary>
        public const float PlainRed = 1f, PlainGreen = 0.74f, PlainBlue = 0.46f;

        /// <summary>1 where a building stands.</summary>
        internal readonly byte[] Solid = new byte[Size * Size];

        internal static float Value(byte stored)
        {
            float root = stored * (1f / 255f);
            return root * root * Full;
        }

        /// <summary>The light at a place, with how brightly each kind of lamp burns now, in the order of <see cref="LampHours"/>. Zero outside the map.</summary>
        public float At(float x, float z, float night, float evening, float shops, float allNight)
        {
            int i = (int)Math.Floor((x - CornerX) / Cell), j = (int)Math.Floor((z - CornerZ) / Cell);
            if (i < 0 || j < 0 || i >= Size || j >= Size) return 0f;
            int at = (j * Size + i) * 4;
            return Value(Light[at]) * night + Value(Light[at + 1]) * evening + Value(Light[at + 2]) * shops + Value(Light[at + 3]) * allNight;
        }

        /// <summary>How much of the night sky lights a place (<see cref="Sky"/>). 1 outside the map.</summary>
        public float SkyAt(float x, float z)
        {
            int i = (int)Math.Floor((x - CornerX) / (Cell * 2f)), j = (int)Math.Floor((z - CornerZ) / (Cell * 2f));
            return i < 0 || j < 0 || i >= Coarse || j >= Coarse ? 1f : Sky[j * Coarse + i];
        }

        public bool Inside(float x, float z)
        {
            int i = (int)Math.Floor((x - CornerX) / Cell), j = (int)Math.Floor((z - CornerZ) / Cell);
            return i >= 0 && j >= 0 && i < Size && j < Size && Solid[j * Size + i] != 0;
        }

        /// <summary>Whether no building stands between two places (true outside the map). The last <paramref name="spare"/> metres do not count.</summary>
        public bool Open(float x0, float z0, float x1, float z1, float spare = 3f)
        {
            float dx = x1 - x0, dz = z1 - z0, length = (float)Math.Sqrt(dx * dx + dz * dz);
            int steps = (int)((length - spare) / (Cell * 0.75f));
            for (int s = 1; s <= steps; s++)
            {
                float t = s * Cell * 0.75f / length;
                if (Inside(x0 + dx * t, z0 + dz * t)) return false;
            }
            return true;
        }
    }

    /// <summary>
    /// Works out a <see cref="StreetLightMap"/>. Deterministic, some tens of milliseconds for a city's middle: made for worker
    /// threads. It keeps its working arrays, so one of it makes one map at a time.
    /// </summary>
    public sealed class StreetLight
    {
        /// <summary>How soft the light of a lamp is close to it (m): the sharp pool below the nearest lamps is drawn by real ones.</summary>
        private const float Soft = 9f;

        /// <summary>The share of the light that fronts and pavement throw back into the street, over some metres.</summary>
        private const float Bounce = 0.55f;

        private const int Size = StreetLightMap.Size, Coarse = StreetLightMap.Coarse;
        private const float Cell = StreetLightMap.Cell;

        private readonly float[] _sum = new float[Size * Size * 4], _across = new float[Size * Size * 4], _bounced = new float[Size * Size * 4], _way = new float[Coarse * Coarse * 4], _hue = new float[Coarse * Coarse * 3], _sky = new float[Coarse * Coarse];

        public void Build(StreetLightMap map, float cornerX, float cornerZ, List<StreetSource> lamps, List<Footprint> buildings)
        {
            map.CornerX = cornerX;
            map.CornerZ = cornerZ;
            map.Lamps = 0;
            Array.Clear(map.Solid, 0, map.Solid.Length);
            Array.Clear(_sum, 0, _sum.Length);
            Array.Clear(_way, 0, _way.Length);
            Array.Clear(_hue, 0, _hue.Length);
            foreach (Footprint b in buildings) Stand(map, b);
            foreach (StreetSource lamp in lamps) Shine(map, lamp);
            Spread(map);
            Store(map);
        }

        private static void Stand(StreetLightMap map, in Footprint b)
        {
            float around = Math.Abs(b.Cos) * b.HalfWidth + Math.Abs(b.Sin) * b.HalfDepth, along = Math.Abs(b.Sin) * b.HalfWidth + Math.Abs(b.Cos) * b.HalfDepth;
            Range(b.X - around - map.CornerX, b.X + around - map.CornerX, out int x0, out int x1);
            Range(b.Z - along - map.CornerZ, b.Z + along - map.CornerZ, out int z0, out int z1);
            for (int j = z0; j <= z1; j++)
                for (int i = x0; i <= x1; i++)
                {
                    float dx = map.CornerX + (i + 0.5f) * Cell - b.X, dz = map.CornerZ + (j + 0.5f) * Cell - b.Z;
                    if (Math.Abs(dx * b.Cos - dz * b.Sin) <= b.HalfWidth && Math.Abs(dx * b.Sin + dz * b.Cos) <= b.HalfDepth) map.Solid[j * Size + i] = 1;
                }
        }

        private static void Range(float from, float to, out int first, out int last)
        {
            first = Math.Max(0, (int)Math.Floor(from / Cell));
            last = Math.Min(Size - 1, (int)Math.Floor(to / Cell));
        }

        /// <summary>What is left of a lamp's light so many metres from it on open ground.</summary>
        public static float Falloff(float metres, float reach)
        {
            float edge = 1f - metres * metres / (reach * reach);
            return edge <= 0f ? 0f : edge * edge / (1f + metres * metres / (Soft * Soft));
        }

        private void Shine(StreetLightMap map, in StreetSource lamp)
        {
            float lx = lamp.X - map.CornerX, lz = lamp.Z - map.CornerZ;
            Range(lx - lamp.Reach, lx + lamp.Reach, out int x0, out int x1);
            Range(lz - lamp.Reach, lz + lamp.Reach, out int z0, out int z1);
            if (x0 > x1 || z0 > z1) return;
            map.Lamps++;
            bool front = lamp.TowardsX != 0f || lamp.TowardsZ != 0f, coloured = lamp.Red + lamp.Green + lamp.Blue > 0f;
            int band = (int)lamp.Hours;
            for (int j = z0; j <= z1; j++)
                for (int i = x0; i <= x1; i++)
                {
                    int at = j * Size + i;
                    if (map.Solid[at] != 0) continue;
                    float dx = (i + 0.5f) * Cell - lx, dz = (j + 0.5f) * Cell - lz, d = (float)Math.Sqrt(dx * dx + dz * dz);
                    float light = Falloff(d, lamp.Reach) * lamp.Strength;
                    if (light < 0.001f) continue;
                    if (front)
                    {
                        // A window throws its light straight out, less and less to the sides and none back.
                        float ahead = d < 1f ? 1f : (dx * lamp.TowardsX + dz * lamp.TowardsZ) / d;
                        light *= Math.Min(1f, Math.Max(0f, ahead * 0.85f + 0.2f));
                        if (light < 0.001f) continue;
                    }
                    if (!Reaches(map, lx, lz, dx, dz, d)) continue;
                    _sum[at * 4 + band] += light;
                    int coarse = ((j >> 1) * Coarse + (i >> 1)) * 4;
                    // Close to the lamp it falls from above, not from a side.
                    float side = light / Math.Max(d, 7f);
                    _way[coarse] -= dx * side;
                    _way[coarse + 1] -= dz * side;
                    _way[coarse + 2] += lamp.Ground * light;
                    _way[coarse + 3] += light;
                    if (band == 0 || !coloured) continue;
                    int hue = coarse / 4 * 3;
                    _hue[hue] += lamp.Red * light;
                    _hue[hue + 1] += lamp.Green * light;
                    _hue[hue + 2] += lamp.Blue * light;
                }
        }

        // From the cell towards the lamp. A lamp may stand in the cell of its own wall: the last two metres are free.
        private static bool Reaches(StreetLightMap map, float lx, float lz, float dx, float dz, float d)
        {
            int steps = (int)((d - 2f) / Cell);
            if (steps <= 0) return true;
            float sx = dx / d * Cell, sz = dz / d * Cell, x = lx + dx, z = lz + dz;
            for (int s = 0; s < steps; s++)
            {
                x -= sx;
                z -= sz;
                int i = (int)(x / Cell), j = (int)(z / Cell);
                if ((uint)i < Size && (uint)j < Size && map.Solid[j * Size + i] != 0) return false;
            }
            return true;
        }

        // Fronts and pavement throw light back: a wide soft share of it reaches round the corners, never through a building.
        private void Spread(StreetLightMap map)
        {
            Smear(map, _sum, _across, 1);
            Smear(map, _across, _bounced, Size);
            for (int k = 0; k < _sum.Length; k++) _sum[k] = _sum[k] * (1f - Bounce * 0.4f) + _bounced[k] * Bounce;
        }

        // The mean of the open cells within some metres along a row (a step of 1) or a column, each way until a wall stands in it.
        private static void Smear(StreetLightMap map, float[] from, float[] to, int step)
        {
            const int reach = 3;
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                {
                    int at = j * Size + i, here = step == 1 ? i : j, cells = 0;
                    float a = 0f, b = 0f, c = 0f, d = 0f;
                    if (map.Solid[at] == 0)
                        for (int way = -1; way <= 1; way += 2)
                            for (int n = way < 0 ? 0 : 1; n <= reach; n++)
                            {
                                int cell = here + n * way;
                                if (cell < 0 || cell >= Size || map.Solid[at + n * way * step] != 0) break;
                                int k = (at + n * way * step) * 4;
                                a += from[k];
                                b += from[k + 1];
                                c += from[k + 2];
                                d += from[k + 3];
                                cells++;
                            }
                    float share = 1f / Math.Max(1, cells);
                    to[at * 4] = a * share;
                    to[at * 4 + 1] = b * share;
                    to[at * 4 + 2] = c * share;
                    to[at * 4 + 3] = d * share;
                }
        }

        private void Store(StreetLightMap map)
        {
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                {
                    int at = j * Size + i;
                    if (map.Solid[at] == 0)
                    {
                        for (int k = 0; k < 4; k++) map.Light[at * 4 + k] = Byte(_sum[at * 4 + k]);
                        continue;
                    }
                    // Just inside a wall the light of the street before it: the wall's own surface lies between two cells.
                    for (int k = 0; k < 4; k++)
                    {
                        float light = 0f;
                        int open = 0;
                        for (int n = 0; n < 9; n++)
                        {
                            int x = i + n % 3 - 1, z = j + n / 3 - 1;
                            if (x < 0 || z < 0 || x >= Size || z >= Size || map.Solid[z * Size + x] != 0) continue;
                            light += _sum[(z * Size + x) * 4 + k];
                            open++;
                        }
                        map.Light[at * 4 + k] = open == 0 ? (byte)0 : Byte(light / open);
                    }
                }
            for (int c = 0; c < Coarse * Coarse; c++)
            {
                float w = _way[c * 4 + 3];
                map.From[c * 3] = w > 0f ? _way[c * 4] / w : 0f;
                map.From[c * 3 + 1] = w > 0f ? _way[c * 4 + 1] / w : 0f;
                map.From[c * 3 + 2] = w > 0f ? _way[c * 4 + 2] / w : float.NaN;
            }
            Level(map.From);
            Tint(map.Hue);
            Look(map);
        }

        // What the houses around leave of the sky, over fronts some storeys high.
        private void Look(StreetLightMap map)
        {
            const float High = 14f, Street = 0.55f, Least = 0.3f;
            for (int j = 0; j < Coarse; j++)
                for (int i = 0; i < Coarse; i++)
                {
                    // From an open cell of the four; none in the middle of a building.
                    int x = i * 2, z = j * 2, open = 0;
                    while (open < 4 && map.Solid[(z + (open >> 1)) * Size + x + (open & 1)] != 0) open++;
                    if (open == 4)
                    {
                        _sky[j * Coarse + i] = -1f;
                        continue;
                    }
                    x += open & 1;
                    z += open >> 1;
                    float sky = 0f;
                    for (int way = 0; way < 8; way++)
                    {
                        int dx = way == 0 || way == 1 || way == 7 ? 1 : way >= 3 && way <= 5 ? -1 : 0, dz = way >= 1 && way <= 3 ? 1 : way >= 5 ? -1 : 0, n = 1, most = (way & 1) == 0 ? 16 : 11;
                        while (n < most && (uint)(x + dx * n) < Size && (uint)(z + dz * n) < Size && map.Solid[(z + dz * n) * Size + x + dx * n] == 0) n++;
                        float d = (n - 0.5f) * Cell * ((way & 1) == 0 ? 1f : 1.414f);
                        sky += n >= most ? 1f : d * d / (d * d + High * High);
                    }
                    sky = Math.Min(1f, sky / (8f * Street));
                    _sky[j * Coarse + i] = Math.Max(Least, sky * (float)Math.Sqrt(sky));
                }
            for (int j = 0; j < Coarse; j++)
                for (int i = 0; i < Coarse; i++)
                {
                    float sum = 0f, cells = 0f;
                    for (int z = Math.Max(0, j - 1); z <= Math.Min(Coarse - 1, j + 1); z++)
                        for (int x = Math.Max(0, i - 1); x <= Math.Min(Coarse - 1, i + 1); x++)
                        {
                            float sky = _sky[z * Coarse + x];
                            if (sky < 0f) continue;
                            // The gaps between houses are hardly wider than a cell.
                            float w = x == i && z == j ? 6f : 1f;
                            sum += sky * w;
                            cells += w;
                        }
                    map.Sky[j * Coarse + i] = cells > 0f ? sum / cells : 1f;
                }
        }

        // The mean colour over some metres, as wide as the light is thrown back, so that no cell of it shows.
        private void Tint(byte[] hue)
        {
            for (int j = 0; j < Coarse; j++)
                for (int i = 0; i < Coarse; i++)
                {
                    float r = 0f, g = 0f, b = 0f;
                    for (int z = Math.Max(0, j - 1); z <= Math.Min(Coarse - 1, j + 1); z++)
                        for (int x = Math.Max(0, i - 1); x <= Math.Min(Coarse - 1, i + 1); x++)
                        {
                            int k = (z * Coarse + x) * 3;
                            float w = x == i && z == j ? 2f : 1f;
                            r += _hue[k] * w;
                            g += _hue[k + 1] * w;
                            b += _hue[k + 2] * w;
                        }
                    // A trace of the plain colour, which is all of it where no shop is near.
                    r += StreetLightMap.PlainRed * 0.01f;
                    g += StreetLightMap.PlainGreen * 0.01f;
                    b += StreetLightMap.PlainBlue * 0.01f;
                    float full = 255f / Math.Max(r, Math.Max(g, b));
                    int at = (j * Coarse + i) * 4;
                    hue[at] = (byte)(r * full + 0.5f);
                    hue[at + 1] = (byte)(g * full + 0.5f);
                    hue[at + 2] = (byte)(b * full + 0.5f);
                    hue[at + 3] = 255;
                }
        }

        // Where no light falls no lamp has told the height of the street: it takes its neighbour's, so that the shaders can read between two cells.
        private static void Level(float[] from)
        {
            for (int turn = 0; turn < 2; turn++)
                for (int j = 0; j < Coarse; j++)
                {
                    float last = float.NaN;
                    for (int n = 0; n < Coarse; n++)
                    {
                        int at = (j * Coarse + (turn == 0 ? n : Coarse - 1 - n)) * 3 + 2;
                        if (float.IsNaN(from[at])) from[at] = last;
                        else last = from[at];
                    }
                }
            for (int i = 0; i < Coarse; i++)
            {
                float last = 0f;
                for (int j = 0; j < Coarse; j++)
                {
                    int at = (j * Coarse + i) * 3 + 2;
                    if (float.IsNaN(from[at])) from[at] = last;
                    else last = from[at];
                }
            }
        }

        private static byte Byte(float light) => (byte)Math.Min(255, (int)(Math.Sqrt(light * (1f / StreetLightMap.Full)) * 255 + 0.5));
    }
}
