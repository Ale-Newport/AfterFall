using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// The light a burning house throws on the street, the fronts and the people around it, seen from above in cells of a metre: it dies
    /// away with the distance and no building lets it through. Worked out once for each fire, on a worker thread.
    /// </summary>
    public sealed class BlazeMap
    {
        public const int Size = 128;
        public const float Cell = 1f, Metres = Size * Cell;

        /// <summary>How far any of it gets, in metres.</summary>
        public const float Reach = 62f;

        /// <summary>How soft it is close to the fire (m): the flames stand along a whole front, high over the street.</summary>
        private const float Soft = 14f;

        /// <summary>What the lit smoke over the roofs gives to places that do not see the fire.</summary>
        private const float Smoke = 0.05f;

        /// <summary>The world point of the map's corner.</summary>
        public float CornerX { get; private set; }
        public float CornerZ { get; private set; }

        /// <summary>The square roots of the light, 255 for that right before the burning front.</summary>
        public readonly byte[] Light = new byte[Size * Size];

        private readonly bool[] _solid = new bool[Size * Size];

        /// <summary>The light at a place, 0 to 1. Zero outside the map.</summary>
        public float At(float x, float z)
        {
            int i = (int)Math.Floor((x - CornerX) / Cell), j = (int)Math.Floor((z - CornerZ) / Cell);
            if (i < 0 || j < 0 || i >= Size || j >= Size) return 0f;
            float root = Light[j * Size + i] / 255f;
            return root * root;
        }

        /// <summary>
        /// The light of flames along a front, whose middle on the ground right before it is at (x, z); (alongX, alongZ) runs along it to
        /// the last of them.
        /// </summary>
        public static BlazeMap Of(float x, float z, float alongX, float alongZ, List<Footprint> houses)
        {
            var map = new BlazeMap { CornerX = (float)Math.Floor(x) - Metres * 0.5f, CornerZ = (float)Math.Floor(z) - Metres * 0.5f };
            foreach (Footprint h in houses) map.Stand(h);
            var light = new float[Size * Size];
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                {
                    if (map._solid[j * Size + i]) continue;
                    float cx = map.CornerX + (i + 0.5f) * Cell, cz = map.CornerZ + (j + 0.5f) * Cell, dx = cx - x, dz = cz - z, d2 = dx * dx + dz * dz;
                    float edge = 1f - d2 / (Reach * Reach);
                    if (edge <= 0f) continue;
                    // Three places along the front, so that a corner's shadow has a soft edge.
                    int seen = 0;
                    for (int k = -1; k <= 1; k++)
                        if (map.Open(cx, cz, x + alongX * k, z + alongZ * k)) seen++;
                    light[j * Size + i] = edge * edge / (1f + d2 / (Soft * Soft)) * (Smoke + (1f - Smoke) * seen / 3f);
                }
            map.Store(light);
            return map;
        }

        private void Stand(in Footprint b)
        {
            float around = Math.Abs(b.Cos) * b.HalfWidth + Math.Abs(b.Sin) * b.HalfDepth, along = Math.Abs(b.Sin) * b.HalfWidth + Math.Abs(b.Cos) * b.HalfDepth;
            int x0 = Math.Max(0, (int)Math.Floor((b.X - around - CornerX) / Cell)), x1 = Math.Min(Size - 1, (int)Math.Floor((b.X + around - CornerX) / Cell));
            int z0 = Math.Max(0, (int)Math.Floor((b.Z - along - CornerZ) / Cell)), z1 = Math.Min(Size - 1, (int)Math.Floor((b.Z + along - CornerZ) / Cell));
            for (int j = z0; j <= z1; j++)
                for (int i = x0; i <= x1; i++)
                {
                    float dx = CornerX + (i + 0.5f) * Cell - b.X, dz = CornerZ + (j + 0.5f) * Cell - b.Z;
                    if (Math.Abs(dx * b.Cos - dz * b.Sin) <= b.HalfWidth && Math.Abs(dx * b.Sin + dz * b.Cos) <= b.HalfDepth) _solid[j * Size + i] = true;
                }
        }

        // The last metre and a half before the flames may lie in the cells of their own wall.
        private bool Open(float x, float z, float toX, float toZ)
        {
            float dx = toX - x, dz = toZ - z, d = (float)Math.Sqrt(dx * dx + dz * dz);
            int steps = (int)(d - 1.5f);
            for (int s = 1; s <= steps; s++)
            {
                int i = (int)Math.Floor((x + dx / d * s - CornerX) / Cell), j = (int)Math.Floor((z + dz / d * s - CornerZ) / Cell);
                if ((uint)i < Size && (uint)j < Size && _solid[j * Size + i]) return false;
            }
            return true;
        }

        private void Store(float[] light)
        {
            for (int j = 0; j < Size; j++)
                for (int i = 0; i < Size; i++)
                {
                    int at = j * Size + i;
                    float sum = 0f;
                    int open = 0;
                    // Softened over its open neighbours. Just inside a wall it is the light before it, since the wall's surface lies between two cells.
                    for (int n = 0; n < 9; n++)
                    {
                        int x = i + n % 3 - 1, z = j + n / 3 - 1;
                        if (x < 0 || z < 0 || x >= Size || z >= Size || _solid[z * Size + x]) continue;
                        sum += light[z * Size + x];
                        open++;
                    }
                    // Dark to its very edge, or a clamped texture would draw it out over the city.
                    bool rim = i == 0 || j == 0 || i == Size - 1 || j == Size - 1;
                    Light[at] = open == 0 || rim ? (byte)0 : (byte)Math.Min(255, (int)(Math.Sqrt(sum / open) * 255 + 0.5));
                }
        }
    }
}
