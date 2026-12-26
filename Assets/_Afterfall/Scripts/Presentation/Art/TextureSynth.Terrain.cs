using System;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Ground recipes for the Unity terrain layers (<see cref="TerrainSurfaces"/>) and the lake's
    /// ripple normals. Recipes paint absolute linear colours into a <see cref="Canvas"/>, and
    /// <see cref="FinishTerrain"/> derives the normal map and bakes crevice shading into the colour.
    /// Every feature is periodic in the tile (wrapped noise, wrapped scatter cells), so the maps tile.
    /// </summary>
    public static partial class TextureSynth
    {
        // ---------------------------------------------------------------- helpers

        /// <summary>A linear RGB colour (recipes keep palettes in sRGB 0..255 for readability).</summary>
        private readonly struct Col
        {
            public readonly float R, G, B;

            public Col(float r, float g, float b)
            {
                R = r;
                G = g;
                B = b;
            }

            public static Col S(float r, float g, float b) => new Col(SrgbToLinear(r / 255f), SrgbToLinear(g / 255f), SrgbToLinear(b / 255f));
            public static Col operator *(Col c, float k) => new Col(c.R * k, c.G * k, c.B * k);
            public static Col Mix(Col a, Col b, float t) => new Col(a.R + (b.R - a.R) * t, a.G + (b.G - a.G) * t, a.B + (b.B - a.B) * t);
        }

        private static float SrgbToLinear(float c) => c <= 0.04045f ? c / 12.92f : MathF.Pow((c + 0.055f) / 1.055f, 2.4f);

        private static void Put(Canvas c, int i, Col col)
        {
            c.R[i] = col.R;
            c.G[i] = col.G;
            c.B[i] = col.B;
        }

        /// <summary>Periodic Worley noise that also returns the offset from the nearest feature point (cell units).</summary>
        private static void VoronoiLocal(float u, float v, int cells, int seed, float jitter, out float f1, out float f2, out int id, out float ox, out float oy)
        {
            float x = u * cells, y = v * cells;
            int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
            f1 = 9f;
            f2 = 9f;
            id = 0;
            ox = 0f;
            oy = 0f;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = xi + dx, cy = yi + dy;
                    int wx = Wrap(cx, cells), wy = Wrap(cy, cells);
                    float px = cx + 0.5f + (Hash01(wx, wy, seed) - 0.5f) * jitter;
                    float py = cy + 0.5f + (Hash01(wx, wy, seed + 17) - 0.5f) * jitter;
                    float rx = x - px, ry = y - py;
                    float d = MathF.Sqrt(rx * rx + ry * ry);
                    if (d < f1)
                    {
                        f2 = f1;
                        f1 = d;
                        id = wy * cells + wx;
                        ox = rx;
                        oy = ry;
                    }
                    else if (d < f2) f2 = d;
                }
            }
        }

        /// <summary>
        /// Scattered strokes (blades, needles, twigs): at most one per cell of a periodic grid, with a
        /// random angle around <paramref name="angle"/>, length and draw order. Lengths and widths are in
        /// cell units; <paramref name="reach"/> is how many neighbour cells a stroke may cross. Returns the
        /// anti-aliased coverage of the topmost stroke, its hash (tone) and the position along it (−1..1).
        /// </summary>
        private static float Strokes(float u, float v, int cells, int seed, float density, float minHalf, float maxHalf, float halfWidth,
            float texel, int reach, float angle, float spread, out float tone, out float along01)
        {
            float x = u * cells, y = v * cells;
            int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
            float best = 0f, bestScore = -1f;
            tone = 0f;
            along01 = 0f;
            for (int dy = -reach; dy <= reach; dy++)
            {
                for (int dx = -reach; dx <= reach; dx++)
                {
                    int cx = xi + dx, cy = yi + dy;
                    int wx = Wrap(cx, cells), wy = Wrap(cy, cells);
                    if (Hash01(wx, wy, seed) > density) continue;
                    float px = cx + Hash01(wx, wy, seed + 1), py = cy + Hash01(wx, wy, seed + 2);
                    float rx = x - px, ry = y - py;
                    float half = Lerp(minHalf, maxHalf, Hash01(wx, wy, seed + 4));
                    if (rx * rx + ry * ry > (half + halfWidth + texel) * (half + halfWidth + texel)) continue;
                    float a = angle + (Hash01(wx, wy, seed + 3) - 0.5f) * spread;
                    float ca = MathF.Cos(a), sa = MathF.Sin(a);
                    float al = rx * ca + ry * sa;
                    float ac = MathF.Abs(-rx * sa + ry * ca);
                    float s = al / half;
                    float w = halfWidth * MathF.Max(0.35f, 1f - s * s * 0.6f);
                    float cov = (1f - SmoothStep(w - texel * 0.5f, w + texel * 0.5f, ac)) * (1f - SmoothStep(half - texel, half + texel, MathF.Abs(al)));
                    if (cov <= 0.01f) continue;
                    float key = Hash01(wx, wy, seed + 5);
                    float score = cov >= 0.5f ? 1f + key : cov;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = cov;
                    tone = key;
                    along01 = Clamp01(s * 0.5f + 0.5f);
                }
            }
            return best;
        }

        /// <summary>
        /// Scattered ellipses (leaves, pebbles, lichen): at most one per cell, random size, aspect and
        /// angle. Returns the anti-aliased coverage of the topmost one, its hash and the local position
        /// inside it (lx along the long axis, ly across, both −1..1).
        /// </summary>
        private static float Blobs(float u, float v, int cells, int seed, float density, float minR, float maxR, float minAspect,
            float texel, out float tone, out float lx, out float ly)
        {
            float x = u * cells, y = v * cells;
            int xi = (int)MathF.Floor(x), yi = (int)MathF.Floor(y);
            float best = 0f, bestScore = -1f;
            tone = 0f;
            lx = 0f;
            ly = 0f;
            for (int dy = -1; dy <= 1; dy++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    int cx = xi + dx, cy = yi + dy;
                    int wx = Wrap(cx, cells), wy = Wrap(cy, cells);
                    if (Hash01(wx, wy, seed) > density) continue;
                    float px = cx + Hash01(wx, wy, seed + 1), py = cy + Hash01(wx, wy, seed + 2);
                    float rx = x - px, ry = y - py;
                    float r = Lerp(minR, maxR, Hash01(wx, wy, seed + 4));
                    if (rx * rx + ry * ry > (r + texel) * (r + texel)) continue;
                    float aspect = Lerp(minAspect, 1f, Hash01(wx, wy, seed + 6));
                    float a = Hash01(wx, wy, seed + 3) * 3.14159f;
                    float ca = MathF.Cos(a), sa = MathF.Sin(a);
                    float al = (rx * ca + ry * sa) / r;
                    float ac = (-rx * sa + ry * ca) / (r * aspect);
                    float d = MathF.Sqrt(al * al + ac * ac);
                    float edge = texel / (r * aspect);
                    float cov = 1f - SmoothStep(1f - edge, 1f + edge, d);
                    if (cov <= 0.01f) continue;
                    float key = Hash01(wx, wy, seed + 5);
                    float score = cov >= 0.5f ? 1f + key : cov;
                    if (score <= bestScore) continue;
                    bestScore = score;
                    best = cov;
                    tone = key;
                    lx = al;
                    ly = ac;
                }
            }
            return best;
        }

        /// <summary>
        /// A continuous, jagged crack network: the zero contour of periodic noise (with a finer noise
        /// roughening it). Returns anti-aliased coverage; <paramref name="width"/> is in noise units.
        /// </summary>
        private static float CrackLine(float u, float v, int period, int seed, float width, float texel)
        {
            float n = Perlin(u * period, v * period, period, period, seed) + Perlin(u * period * 6f, v * period * 6f, period * 6, period * 6, seed + 1) * 0.14f
                + Perlin(u * period * 24f, v * period * 24f, period * 24, period * 24, seed + 2) * 0.03f;
            float aa = texel * period * 1.2f;
            return 1f - SmoothStep(width, width + aa, MathF.Abs(n));
        }

        /// <summary>
        /// Builds full-colour terrain maps from a canvas whose R/G/B hold absolute linear colours and
        /// whose Smooth holds absolute smoothness. Crevices darken the colour (URP terrain has no cavity input).
        /// </summary>
        private static TerrainMaps FinishTerrain(Canvas c, float bump, float cavityDepth = 2.5f, int cavityRadius = 3, float cavityStrength = 0.8f)
        {
            int n = c.N;
            var maps = new TerrainMaps(n);
            float[] blur = BoxBlur(c.H, n, cavityRadius);
            float k = n * 0.02f * bump;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x;
                    float dx = (c.H[y * n + (x + 1) % n] - c.H[y * n + (x + n - 1) % n]) * 0.5f * k;
                    float dy = (c.H[((y + 1) % n) * n + x] - c.H[((y + n - 1) % n) * n + x]) * 0.5f * k;
                    float inv = 1f / MathF.Sqrt(dx * dx + dy * dy + 1f);
                    float cav = Clamp01(1f - MathF.Max(0f, blur[i] - c.H[i]) * cavityDepth);
                    cav = MathF.Max(0.3f, cav * c.Crevice[i]);
                    float shade = 1f + (cav - 1f) * cavityStrength;
                    int o = i * 4;
                    maps.Color[o] = Clamp01(c.R[i] * shade);
                    maps.Color[o + 1] = Clamp01(c.G[i] * shade);
                    maps.Color[o + 2] = Clamp01(c.B[i] * shade);
                    maps.Color[o + 3] = Clamp01(c.Smooth[i]);
                    maps.Normal[o] = -dx * inv;
                    maps.Normal[o + 1] = -dy * inv;
                    maps.Normal[o + 2] = inv;
                    maps.Normal[o + 3] = Clamp01(c.H[i]);
                }
            }
            return maps;
        }

        // ---------------------------------------------------------------- grass

        /// <summary>
        /// A grass sward seen from above: five layers of fine blades that lean along a slowly turning
        /// flow field (lower layers darker, tips lighter) and stand in tufts, soil showing where the sward thins, lush and
        /// tired patches and optional clover. Shared by the meadow and the dry grass layers.
        /// </summary>
        private static TerrainMaps GrassSward(int n, int seed, Col deep, Col mid, Col tip, Col straw, Col soil,
            float strawShare, float soilShare, float clover, int cells, float bladeHalf)
        {
            var c = new Canvas(n);
            Col cloverCol = Col.S(66, 86, 42), cloverLight = Col.S(94, 112, 58);
            float texel = 1f / n;
            int reach = bladeHalf > 0.95f ? 2 : 1;
            c.Each((i, u, v) =>
            {
                float patch = Fbm(u, v, 3, 3, seed);
                float patch2 = Fbm(u, v, 9, 2, seed + 1);
                float flow = Fbm(u, v, 2, 2, seed + 2) * 4f;
                float bare = soilShare * SmoothStep(-0.05f, 0.5f, Fbm(u, v, 7, 3, seed + 3) + patch * 0.3f);
                // What shows between the blades is more grass, not a black gap.
                Col col = Col.Mix(deep, mid, 0.3f + patch2 * 0.3f);
                col = Col.Mix(col, soil, Clamp01(bare * 1.3f));
                float h = 0.1f;
                float tired = SmoothStep(-0.1f, 0.5f, -patch);
                for (int layer = 0; layer < 5; layer++)
                {
                    float depth = layer * 0.25f;
                    float density = Lerp(0.95f, 0.6f, depth) * (1f - bare * 0.8f);
                    float cov = Strokes(u, v, cells, seed + 20 + layer * 13, density, bladeHalf * 0.55f, bladeHalf, 0.055f, texel * cells, reach,
                        flow + layer * 0.4f, 1.9f, out float tone, out float al);
                    if (cov <= 0f) continue;
                    // Lower layers sit in the shade of the upper ones; tips catch the light and yellow.
                    Col bc = Col.Mix(deep, mid, Clamp01(0.5f + depth * 0.3f + tone * 0.3f));
                    bc = Col.Mix(bc, tip, Clamp01((al - 0.5f) * 1.8f) * (0.25f + tone * 0.5f));
                    if (Hash01((int)(tone * 65536f), seed + 4) < strawShare * (1f + tired * 1.5f))
                        bc = Col.Mix(bc, straw, 0.55f + tone * 0.4f) * (0.8f + depth * 0.3f);
                    col = Col.Mix(col, bc, cov);
                    h = Lerp(h, 0.3f + depth * 0.5f + al * 0.1f, cov);
                }
                // Lush (darker, bluer) and tired (yellower) patches across the tile.
                float lush = patch * 0.6f + patch2 * 0.4f;
                col = lush > 0f ? Col.Mix(col, col * 0.88f, lush) : Col.Mix(col, Col.Mix(col, tip, 0.35f), -lush * 0.8f);
                // It grows in tufts: full and light in the middle, thin and dim between them.
                Voronoi(u, v, 17, seed + 6, out float tuft, out _, out int which);
                float full = 1f - SmoothStep(0.15f, 0.8f, tuft + Fbm(u, v, 34, 2, seed + 7) * 0.35f);
                col = col * (0.8f + 0.26f * full + 0.1f * (Hash01(which, seed + 8) - 0.5f));
                h += full * 0.12f;

                float cl = 0f;
                if (clover > 0f)
                {
                    VoronoiLocal(u, v, 9, seed + 10, 0.9f, out float p1, out _, out int pid, out _, out _);
                    float inPatch = Hash01(pid, seed + 11) < clover ? 1f - SmoothStep(0.3f, 0.55f, p1 + Fbm(u, v, 16, 2, seed + 12) * 0.15f) : 0f;
                    if (inPatch > 0f)
                    {
                        float leaf = Blobs(u, v, 110, seed + 13, 0.8f * inPatch, 0.3f, 0.48f, 0.75f, texel * 110f, out float lt, out float lx, out float ly);
                        cl = leaf;
                        Col lc = Col.Mix(cloverCol, cloverLight, Clamp01(0.3f + lt * 0.5f - (lx * lx + ly * ly) * 0.3f));
                        col = Col.Mix(col, lc, cl);
                        h = Lerp(h, 0.75f + (1f - lx * lx - ly * ly) * 0.1f, cl);
                    }
                }

                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = Lerp(0.85f, 1f, SmoothStep(0.1f, 0.4f, h));
                c.Smooth[i] = 0.08f + SmoothStep(0.3f, 0.8f, h) * 0.1f + cl * 0.08f;
            });
            return FinishTerrain(c, 0.38f, 1.2f, 2, 0.5f);
        }

        /// <summary>Meadow: green sward with clover, yellowed tips and a little soil.</summary>
        public static TerrainMaps TerrainMeadow(int n) =>
            GrassSward(n, 4100, Col.S(56, 72, 34), Col.S(104, 124, 58), Col.S(150, 150, 82), Col.S(156, 142, 96), Col.S(76, 64, 46),
                0.06f, 0.25f, 0.22f, 88, 0.95f);

        /// <summary>Dry grass: straw-coloured, longer lodged blades with green regrowth and more bare soil.</summary>
        public static TerrainMaps TerrainDryGrass(int n) =>
            GrassSward(n, 4200, Col.S(70, 70, 44), Col.S(112, 108, 66), Col.S(158, 144, 96), Col.S(170, 152, 108), Col.S(92, 78, 58),
                0.45f, 0.4f, 0f, 84, 1.05f);

        // ---------------------------------------------------------------- forest floor

        /// <summary>
        /// A layer of fallen leaves: at most one in a cell, pointed or lobed, one half turned to the light. Returns the
        /// coverage of the topmost, its hash, how light it lies and how near its middle a point is (1 to 0 at the rim).
        /// </summary>
        private static float Leaves(float u, float v, int cells, int seed, float density, float minR, float maxR, float texel, out float tone, out float light, out float middle)
        {
            float cov = Blobs(u, v, cells, seed, density, minR, maxR, 0.8f, texel, out tone, out float lx, out float ly);
            light = 1f;
            middle = 0f;
            if (cov <= 0f) return 0f;
            float lobes = tone < 0.45f ? 0.3f * MathF.Cos(lx * 12f + tone * 5f) : 0f, body = (tone < 0.45f ? 0.62f : 0.55f) * MathF.Pow(MathF.Max(0f, 1f - lx * lx), 0.7f) * (1f + lobes), across = MathF.Abs(ly);
            cov *= 1f - SmoothStep(body - 0.1f, body + 0.06f, across);
            middle = Clamp01(1f - across / MathF.Max(0.05f, body));
            // Folded along its rib, and curled up at the rim.
            light = 1f + (ly > 0f ? 0.16f : -0.16f) * SmoothStep(0f, 0.12f, across) - 0.3f * (1f - SmoothStep(0.015f, 0.06f, across)) + 0.1f * (1f - middle);
            return cov;
        }

        /// <summary>Forest floor: leaves of many years rotting into black soil, drifts of needles, a few leaves of the last autumn, twigs, cones, and moss that has grown over it in cushions.</summary>
        public static TerrainMaps TerrainForestFloor(int n)
        {
            var c = new Canvas(n);
            Col humus = Col.S(40, 32, 25), humusLight = Col.S(66, 53, 39), moss = Col.S(46, 58, 30), mossLight = Col.S(78, 88, 46);
            Col needleA = Col.S(104, 76, 50), needleB = Col.S(82, 64, 47), needleC = Col.S(128, 101, 70);
            Col[] old = { Col.S(74, 58, 43), Col.S(62, 48, 36), Col.S(86, 68, 49), Col.S(70, 60, 49) };
            Col[] fresh = { Col.S(124, 94, 58), Col.S(106, 72, 44), Col.S(92, 70, 48), Col.S(136, 114, 74), Col.S(114, 84, 60) };
            Col twig = Col.S(58, 45, 34), twigLight = Col.S(100, 85, 66), cone = Col.S(86, 60, 39);
            float texel = 1f / n;
            c.Each((i, u, v) =>
            {
                float blot = Fbm(u, v, 5, 4, 4301), fine = Fbm(u, v, 46, 3, 4302), grain = Hash01((int)(u * n), (int)(v * n), 4305) - 0.5f;
                Col col = Col.Mix(humus, humusLight, Clamp01(0.4f + blot * 0.5f + fine * 0.55f)) * (1f + grain * 0.12f);
                float h = 0.14f + blot * 0.1f + fine * 0.12f, smooth = 0.05f;

                // What fell in other years: many leaves over each other, all but earth again.
                for (int layer = 0; layer < 3; layer++)
                {
                    int cells = 34 + layer * 7;
                    float cov = Leaves(u, v, cells, 4350 + layer * 13, 0.6f, 0.3f, 0.62f, texel * cells, out float t, out float light, out float middle);
                    if (cov <= 0f) continue;
                    Col leaf = Col.Mix(old[(int)(t * 397f) & 3], humus, 0.45f - layer * 0.12f + fine * 0.5f) * (light * (0.86f + 0.3f * Hash01((int)(t * 65536f), 4351)));
                    col = Col.Mix(col, leaf, cov * 0.85f);
                    h = Lerp(h, 0.22f + layer * 0.07f + (1f - middle) * 0.05f + fine * 0.06f, cov);
                }

                // Needles blow together into drifts; between them hardly any lie.
                float drift = SmoothStep(-0.2f, 0.3f, Fbm(u, v, 6, 3, 4306) + fine * 0.15f);
                for (int layer = 0; layer < 3; layer++)
                {
                    float cov = Strokes(u, v, 84, 4310 + layer * 11, 0.18f + 0.62f * drift, 0.5f, 1f, 0.036f, texel * 84f, 1, layer * 1.1f + blot * 3f, 5.2f, out float t, out float al);
                    if (cov <= 0f) continue;
                    Col nc = (t < 0.5f ? Col.Mix(needleB, needleA, t * 2f) : Col.Mix(needleA, needleC, (t - 0.5f) * 1.7f)) * (0.72f + 0.12f * layer + 0.2f * al);
                    col = Col.Mix(col, nc, cov * (0.5f + 0.12f * layer));
                    h = Lerp(h, MathF.Max(h, 0.3f + layer * 0.05f), cov);
                }

                // Moss creeps over all of it from the damp spots, in cushions, dark at their feet.
                float creep = Fbm(u, v, 4, 5, 4303, 0.55f) + fine * 0.16f + h * 0.1f, mossMask = SmoothStep(0.17f, 0.31f, creep);
                if (mossMask > 0f)
                {
                    VoronoiLocal(u, v, 30, 4307, 0.95f, out float cushion, out _, out int which, out _, out _);
                    float dome = 1f - SmoothStep(0.1f, 0.75f, cushion), fuzz = Fbm(u, v, 84, 2, 4304), rim = 1f - SmoothStep(0.2f, 0.45f, creep);
                    Col green = Col.Mix(moss, mossLight, Clamp01(0.22f + 0.5f * dome + fuzz * 1.1f + 0.24f * (Hash01(which, 4308) - 0.5f))) * (0.72f + 0.34f * dome);
                    col = Col.Mix(col, Col.Mix(green, green * 0.72f, rim), mossMask * 0.94f);
                    h = Lerp(h, 0.36f + 0.2f * dome + fuzz * 0.14f, mossMask);
                }

                // The last autumn's leaves lie on top, here a few together, there none.
                float heap = SmoothStep(-0.1f, 0.4f, Fbm(u, v, 7, 2, 4321));
                for (int layer = 0; layer < 2; layer++)
                {
                    float cov = Leaves(u, v, 31 - layer * 6, 4320 + layer * 17, 0.07f + 0.3f * heap, 0.3f, 0.52f, texel * 31f, out float t, out float light, out float middle);
                    if (cov <= 0f) continue;
                    Col leaf = Col.Mix(fresh[(int)(t * 911f) % 5], humusLight, 0.28f + 0.3f * Hash01((int)(t * 65536f), 4323)) * (light * (0.8f + fine * 0.4f));
                    col = Col.Mix(col, leaf, cov);
                    h = Lerp(h, 0.5f + (1f - middle) * 0.1f, cov);
                    smooth = Lerp(smooth, 0.13f, cov);
                }

                float bent = v + 0.006f * MathF.Sin(u * 6.2831853f * 9f), twigs = Strokes(u, bent, 6, 4330, 0.62f, 0.16f, 0.62f, 0.0105f, texel * 6f, 2, 0f, 6.28f, out float tt, out _);
                twigs = MathF.Max(twigs, Strokes(u, bent, 15, 4336, 0.4f, 0.2f, 0.7f, 0.014f, texel * 15f, 1, 0.6f, 6.28f, out float ts, out _) * 0.9f);
                if (twigs > 0f)
                {
                    col = Col.Mix(col, Col.Mix(twig, twigLight, Clamp01(MathF.Max(tt, ts) * 0.5f + fine)), twigs);
                    h = Lerp(h, 0.68f, twigs);
                }

                float coneCov = Blobs(u, v, 6, 4340, 0.16f, 0.035f, 0.05f, 0.6f, texel * 6f, out _, out float cx, out float cy);
                if (coneCov > 0f)
                {
                    float scales = 0.75f + 0.25f * MathF.Sin(cx * 14f) * MathF.Sin(cy * 9f);
                    col = Col.Mix(col, cone * scales, coneCov);
                    h = Lerp(h, 0.75f, coneCov);
                }

                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = Lerp(0.78f, 1f, SmoothStep(0.1f, 0.34f, h));
                c.Smooth[i] = smooth;
            });
            return FinishTerrain(c, 0.8f, 2.2f, 3, 0.75f);
        }

        // ---------------------------------------------------------------- dirt, gravel, shore

        /// <summary>Trodden earth: crumbs and flattened clods, dents, damp hollows, a few pebbles half sunk in, bits of straw.</summary>
        public static TerrainMaps TerrainDirt(int n)
        {
            var c = new Canvas(n);
            Col light = Col.S(116, 97, 74), dark = Col.S(76, 61, 46), wet = Col.S(60, 49, 37), crumbA = Col.S(126, 106, 82), crumbB = Col.S(88, 72, 55);
            Col stoneA = Col.S(118, 112, 102), stoneB = Col.S(122, 108, 90), stoneC = Col.S(90, 84, 76), straw = Col.S(142, 124, 88);
            float texel = 1f / n;
            c.Each((i, u, v) =>
            {
                float wu = u + Fbm(u, v, 8, 3, 4409) * 0.012f, wv = v + Fbm(u, v, 8, 3, 4411) * 0.012f;
                float b1 = Fbm(u, v, 3, 4, 4401), b2 = Fbm(u, v, 11, 4, 4402), lumps = Fbm(wu, wv, 30, 4, 4406, 0.62f), fine = Fbm(u, v, 90, 2, 4408);
                float grain = Hash01((int)(u * n), (int)(v * n), 4403) - 0.5f;
                // Feet and wheels have pressed the ground flat; between, it is loose.
                float loose = SmoothStep(-0.25f, 0.3f, Fbm(u, v, 5, 3, 4404) + b2 * 0.4f);
                Col col = Col.Mix(dark, light, Clamp01(0.52f + b1 * 0.3f + b2 * 0.22f + lumps * Lerp(0.2f, 0.5f, loose) + fine * 0.14f));
                col = col * (1f + grain * 0.07f);
                float h = 0.42f + b1 * 0.07f + b2 * 0.1f + lumps * Lerp(0.08f, 0.26f, loose) + fine * 0.05f + grain * 0.02f;
                float smooth = 0.08f, crev = Lerp(1f, 0.72f, SmoothStep(-0.05f, -0.4f, lumps) * loose);

                // Crumbs of earth in three sizes, the smallest everywhere.
                for (int size = 0; size < 3; size++)
                {
                    int cells = size == 0 ? 34 : size == 1 ? 62 : 104;
                    float cov = Blobs(wu, wv, cells, 4440 + size * 7, Lerp(0.12f, 0.62f, loose), 0.16f, 0.42f, 0.6f, texel * cells * 1.6f, out float ct, out float cx, out float cy);
                    if (cov <= 0f) continue;
                    float dome = MathF.Sqrt(Clamp01(1f - cx * cx - cy * cy));
                    col = Col.Mix(col, Col.Mix(crumbB, crumbA, ct) * (0.86f + 0.2f * dome + lumps * 0.2f), cov * 0.62f);
                    h = Lerp(h, h + (0.13f - size * 0.03f) * dome, cov);
                }

                float damp = SmoothStep(0.12f, 0.5f, -b1 + b2 * 0.3f) * (1f - loose * 0.4f);
                col = Col.Mix(col, wet, damp * 0.6f);
                smooth += damp * 0.2f;

                float pc = Blobs(u, v, 40, 4410, 0.14f, 0.12f, 0.34f, 0.55f, texel * 40f, out float pt, out float px, out float py);
                if (pc > 0f)
                {
                    float d2 = px * px + py * py;
                    Col sc = Col.Mix(pt < 0.4f ? stoneA : pt < 0.7f ? stoneB : stoneC, col, 0.3f + 0.4f * SmoothStep(0.3f, 0.9f, d2)) * (1f - d2 * 0.2f);
                    col = Col.Mix(col, sc, pc);
                    h = Lerp(h, h * 0.5f + 0.24f + (1f - d2) * 0.1f, pc);
                    smooth = Lerp(smooth, 0.18f, pc);
                }
                float bits = Strokes(u, v, 26, 4430, 0.22f, 0.16f, 0.45f, 0.028f, texel * 26f, 1, 0f, 6.28f, out float st, out _);
                if (bits > 0f) col = Col.Mix(col, straw * (0.55f + st * 0.5f), bits * 0.75f);

                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = Clamp01(crev);
                c.Smooth[i] = smooth;
            });
            return FinishTerrain(c, 1f, 2.5f, 2, 0.75f);
        }

        /// <summary>Loose gravel: angular stones of mixed rock types with dust settling between them.</summary>
        public static TerrainMaps TerrainGravel(int n)
        {
            var c = new Canvas(n);
            var palette = new[]
            {
                Col.S(138, 134, 126), Col.S(118, 112, 104), Col.S(152, 143, 127), Col.S(100, 98, 96), Col.S(128, 116, 100), Col.S(142, 137, 131)
            };
            Col earth = Col.S(104, 92, 74), gap = Col.S(66, 58, 47);
            c.Each((i, u, v) =>
            {
                float bare = SmoothStep(-0.15f, 0.4f, Fbm(u, v, 3, 3, 4501)), fine = Fbm(u, v, 96, 2, 4505);
                // Grit trodden into earth.
                VoronoiLocal(u, v, 150, 4506, 0.95f, out float g1, out float g2, out int gid, out _, out _);
                float grit = SmoothStep(0.06f, 0.2f, g2 - g1) * SmoothStep(0.25f + 0.4f * bare, 0.35f + 0.4f * bare, Hash01(gid, 4508));
                Col col = Col.Mix(Col.Mix(gap, earth, 0.45f + 0.55f * bare) * (1f + fine * 0.2f), palette[(int)(Hash01(gid, 4507) * palette.Length) % palette.Length] * 0.86f, grit);
                float h = 0.16f + grit * 0.14f + bare * 0.06f + fine * 0.02f, smooth = 0.08f, crevice = Lerp(0.72f, 1f, MathF.Max(grit, bare));
                // Broken stones of three sizes, no two alike, that lie over each other.
                for (int size = 0; size < 3; size++)
                {
                    int cells = size == 0 ? 64 : size == 1 ? 34 : 15;
                    float many = (size == 0 ? 0.86f : size == 1 ? 0.6f : 0.26f) * (1f - 0.55f * bare);
                    float at = Blobs(u, v, cells, 4510 + size * 20, many, 0.22f, 0.56f, 0.62f, cells / (float)n, out float tone, out float px, out float py);
                    if (at <= 0f) continue;
                    float round = MathF.Sqrt(Clamp01(1f - (px * px + py * py) * 0.9f)), broken = MathF.Abs(px * (tone - 0.3f) + py * (0.8f - tone));
                    Col stone = palette[(int)(tone * 97f) % palette.Length] * (0.76f + 0.24f * round + 0.3f * (tone - 0.5f) + fine * 0.12f);
                    col = Col.Mix(col, stone, at);
                    h = Lerp(h, 0.3f + size * 0.1f + round * (0.2f + size * 0.07f) - broken * 0.12f, at);
                    smooth = Lerp(smooth, 0.18f, at);
                    crevice = Lerp(crevice * (1f - 0.3f * at), 1f, at);
                }
                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = crevice;
                c.Smooth[i] = smooth;
            });
            return FinishTerrain(c, 1.3f, 2.5f, 2, 0.8f);
        }

        /// <summary>Lake shore: damp silt with ripple marks, pebbles, algae stains and bits of debris.</summary>
        public static TerrainMaps TerrainShore(int n)
        {
            var c = new Canvas(n);
            Col silt = Col.S(124, 112, 90), wet = Col.S(80, 72, 58), algae = Col.S(80, 86, 52), pebbleA = Col.S(118, 112, 104), pebbleB = Col.S(94, 88, 80), debris = Col.S(56, 46, 36);
            float texel = 1f / n;
            c.Each((i, u, v) =>
            {
                float warp = Fbm(u, v, 3, 3, 4601);
                float ripple = 0.5f + 0.5f * MathF.Sin((v * 18f + warp * 1.6f + Fbm(u, v, 9, 2, 4602) * 0.3f) * 6.2831853f);
                float wetMask = SmoothStep(-0.25f, 0.35f, Fbm(u, v, 2, 3, 4603));
                float grain = Hash01((int)(u * n), (int)(v * n), 4604) - 0.5f;
                Col col = Col.Mix(silt, wet, wetMask * 0.85f) * (0.92f + ripple * 0.12f + grain * 0.06f);
                float alg = SmoothStep(0.2f, 0.5f, Fbm(u, v, 5, 3, 4605)) * wetMask;
                col = Col.Mix(col, algae, alg * 0.6f);
                float h = 0.4f + ripple * 0.18f + grain * 0.02f;
                float smooth = 0.12f + wetMask * 0.33f;

                float pc = Blobs(u, v, 26, 4610, 0.3f, 0.16f, 0.36f, 0.6f, texel * 26f, out float pt, out float px, out float py);
                if (pc > 0f)
                {
                    float d2 = px * px + py * py;
                    col = Col.Mix(col, Col.Mix(pebbleB, pebbleA, pt) * (1f - d2 * 0.3f) * (1f - wetMask * 0.3f), pc);
                    h = Lerp(h, 0.7f + (1f - d2) * 0.2f, pc);
                    smooth = Lerp(smooth, 0.25f + wetMask * 0.3f, pc);
                }
                float bits = Strokes(u, v, 12, 4620, 0.12f, 0.1f, 0.25f, 0.035f, texel * 12f, 1, 0f, 6.28f, out _, out _);
                if (bits > 0f)
                {
                    col = Col.Mix(col, debris, bits);
                    h = Lerp(h, 0.65f, bits);
                }
                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = 1f;
                c.Smooth[i] = smooth;
            });
            return FinishTerrain(c, 0.9f, 2f, 2, 0.7f);
        }

        /// <summary>Wind-packed snow: soft drifts, sastrugi ridges and sparkle grain (no rocks: a tiled rock would repeat every few metres).</summary>
        public static TerrainMaps TerrainSnow(int n)
        {
            var c = new Canvas(n);
            Col white = Col.S(226, 230, 236), blue = Col.S(188, 198, 214);
            c.Each((i, u, v) =>
            {
                float drift = Fbm(u, v, 3, 4, 4701);
                float ridge = 0.5f + 0.5f * MathF.Sin((u * 7f + v * 3f + drift * 2.4f) * 6.2831853f);
                float grain = Hash01((int)(u * n), (int)(v * n), 4702) - 0.5f;
                Col col = Col.Mix(white, blue, SmoothStep(0.15f, -0.35f, drift) * 0.6f + (1f - ridge) * 0.12f) * (0.97f + grain * 0.05f);
                float h = 0.45f + drift * 0.2f + ridge * 0.08f;
                float smooth = 0.35f + ridge * 0.15f;
                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = 1f;
                c.Smooth[i] = smooth;
            });
            return FinishTerrain(c, 0.6f, 1.6f, 2, 0.5f);
        }

        /// <summary>Sand: fine grain in wind ripples, darker damp streaks and scattered shell and pebble bits (beaches and the badlands' red sand by tint).</summary>
        public static TerrainMaps TerrainSand(int n)
        {
            var c = new Canvas(n);
            Col sand = Col.S(196, 176, 138), pale = Col.S(214, 200, 168), damp = Col.S(150, 128, 96), shell = Col.S(226, 220, 206);
            float texel = 1f / n;
            c.Each((i, u, v) =>
            {
                float warp = Fbm(u, v, 3, 3, 4801);
                float ripple = 0.5f + 0.5f * MathF.Sin((v * 26f + u * 4f + warp * 2f) * 6.2831853f);
                float grain = Hash01((int)(u * n), (int)(v * n), 4802) - 0.5f;
                float dampMask = SmoothStep(0.2f, 0.55f, Fbm(u, v, 2, 3, 4803));
                Col col = Col.Mix(Col.Mix(sand, pale, ripple * 0.35f), damp, dampMask * 0.55f) * (0.95f + grain * 0.1f);
                float h = 0.42f + ripple * 0.12f + grain * 0.03f;
                float bits = Blobs(u, v, 30, 4810, 0.06f, 0.08f, 0.2f, 0.6f, texel * 30f, out float bt, out _, out _);
                if (bits > 0f) col = Col.Mix(col, Col.Mix(shell, damp, bt), bits * 0.7f);
                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = 1f;
                c.Smooth[i] = 0.08f + dampMask * 0.2f;
            });
            return FinishTerrain(c, 0.7f, 1.4f, 2, 0.6f);
        }

        // ---------------------------------------------------------------- rock and asphalt

        /// <summary>Weathered bedrock: fractal relief, strata, a few deep fractures, mineral grain, lichen rosettes and moss in the hollows.</summary>
        public static TerrainMaps TerrainRock(int n)
        {
            var c = new Canvas(n);
            Col grey = Col.S(112, 111, 107), warm = Col.S(128, 116, 99), dark = Col.S(50, 48, 45);
            Col lichenY = Col.S(140, 136, 84), lichenP = Col.S(150, 154, 142), moss = Col.S(62, 76, 40), soil = Col.S(72, 60, 46);
            // Broken stone: faces of three sizes, each tilted its own way, so that light catches some and leaves others dark.
            float Faces(float u, float v, int cells, int seed, float tilt, out float edge, out int id)
            {
                VoronoiLocal(Frac(u), Frac(v), cells, seed, 1f, out float f1, out float f2, out id, out float ox, out float oy);
                edge = f2 - f1;
                float way = Hash01(id, seed + 1) * 6.2831853f, lean = tilt * (0.25f + 0.75f * Hash01(id, seed + 2));
                return (Hash01(id, seed + 3) - 0.5f) + (ox * MathF.Cos(way) + oy * MathF.Sin(way)) * lean;
            }
            c.Each((i, u, v) =>
            {
                float wu = u + Fbm(u, v, 4, 4, 4720) * 0.05f, wv = v + Fbm(u, v, 4, 4, 4721) * 0.05f;
                // The great faces lie in beds: longer along them than across.
                float big = Faces(wu, wv, 4, 4701, 1.5f, out float bigEdge, out int bigId);
                float mid = Faces(wu + 0.013f, wv, 13, 4731, 1.3f, out float midEdge, out int midId);
                float small = Faces(wu, wv + 0.021f, 37, 4741, 1.2f, out _, out int smallId);
                float relief = Fbm(u, v, 5, 5, 4704), fine = Fbm(u, v, 40, 3, 4705), where = Fbm(u, v, 3, 3, 4722);
                float speck = Hash01((int)(u * n), (int)(v * n), 4708);
                // Where the stone has split open; not every edge has.
                float split = (1f - SmoothStep(0.01f, 0.05f, bigEdge + fine * 0.03f)) * SmoothStep(0.05f, 0.3f, where) * 0.8f;
                float crack = MathF.Max(split, (1f - SmoothStep(0.015f, 0.07f, midEdge + fine * 0.04f)) * SmoothStep(0.1f, 0.45f, Fbm(u, v, 5, 2, 4723)) * 0.55f);
                float h = 0.5f + big * 0.24f + mid * 0.13f + small * 0.05f + relief * 0.16f + fine * 0.05f - crack * 0.22f;

                Col col = Col.Mix(grey, warm, Clamp01(0.25f + Hash01(bigId, 4703) * 0.35f + Hash01(midId, 4735) * 0.25f + relief * 0.4f));
                col = col * (0.36f + h * 0.76f + (Hash01(midId, 4736) - 0.5f) * 0.16f + (Hash01(smallId, 4746) - 0.5f) * 0.12f + fine * 0.14f + (speck - 0.5f) * 0.1f);
                col = Col.Mix(col, dark, SmoothStep(0.05f, 0.5f, Fbm(u, v, 3, 3, 4724)) * 0.25f + crack * 0.36f);

                // Moss and soil collect in fractures and hollows.
                float hollow = Clamp01(crack * 0.8f + SmoothStep(0.44f, 0.28f, h) * 0.8f);
                float green = SmoothStep(-0.1f, 0.35f, Fbm(u, v, 4, 3, 4709));
                col = Col.Mix(col, Col.Mix(soil, moss, green), hollow * 0.55f);

                // Crusty lichen patches on the exposed tops.
                float lichen = SmoothStep(0.2f, 0.32f, Fbm(u, v, 9, 4, 4710) + Fbm(u, v, 48, 2, 4711) * 0.16f) * SmoothStep(0.45f, 0.6f, h);
                if (lichen > 0f)
                {
                    float crust = 0.85f + Fbm(u, v, 96, 2, 4713) * 0.3f;
                    col = Col.Mix(col, Col.Mix(lichenY, lichenP, SmoothStep(-0.2f, 0.2f, Fbm(u, v, 3, 2, 4712))) * crust, lichen * (1f - crack) * 0.55f);
                    h += lichen * 0.015f;
                }
                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = 1f - crack * 0.5f;
                c.Smooth[i] = 0.1f + speck * 0.1f + (1f - hollow) * 0.04f;
            });
            return FinishTerrain(c, 1.7f, 2.5f, 3, 0.85f);
        }

        /// <summary>
        /// Old road asphalt: aggregate, worn and fresh patches, long cracks and crocodile cracking,
        /// tar-sealed cracks, oil stains and moss creeping out of the cracks.
        /// </summary>
        public static TerrainMaps TerrainAsphalt(int n)
        {
            var c = new Canvas(n);
            Col fresh = Col.S(66, 66, 66), worn = Col.S(93, 93, 92), stone = Col.S(128, 127, 125), tar = Col.S(26, 26, 27);
            Col weed = Col.S(66, 80, 42), dirt = Col.S(76, 66, 52);
            c.Each((i, u, v) =>
            {
                float wear = Fbm(u, v, 2, 4, 4801);
                float wear2 = Fbm(u, v, 7, 3, 4802);
                float agg = Hash01((int)(u * n), (int)(v * n), 4803) - 0.5f;
                float agg2 = Hash01((int)(u * n * 0.5f), (int)(v * n * 0.5f), 4804);
                float wornness = Clamp01(0.45f + wear * 0.7f + wear2 * 0.25f);
                Col col = Col.Mix(fresh, worn, wornness);
                col = col * (1f + agg * (0.12f + wornness * 0.12f));
                // Exposed aggregate shows where the binder has worn away.
                if (agg2 > 0.96f - wornness * 0.05f) col = Col.Mix(col, stone * (0.7f + (agg2 - 0.9f) * 2f), 0.18f + wornness * 0.2f);
                float h = 0.55f + agg * 0.08f;
                float smooth = 0.12f + (1f - wornness) * 0.12f;

                // A sound road has long stretches without a crack; the worst of them are laid on top as marks (StreetPlan).
                float longCrack = CrackLine(u, v, 3, 4805, 0.005f, 1f / n) * SmoothStep(0f, 0.3f, Fbm(u, v, 3, 2, 4806)) * 0.85f;
                float branch = CrackLine(u, v, 7, 4814, 0.004f, 1f / n) * SmoothStep(0.15f, 0.4f, Fbm(u, v, 4, 2, 4815)) * 0.8f;
                VoronoiLocal(u, v, 34, 4807, 0.9f, out float f1, out float f2, out int id, out _, out _);
                float gator = SmoothStep(0.26f, 0.45f, Fbm(u, v, 5, 3, 4808));
                float plate = (1f - SmoothStep(0.015f, 0.05f, f2 - f1)) * gator;
                float crack = Clamp01(MathF.Max(longCrack, MathF.Max(plate, branch * 0.8f)));
                col = Col.Mix(col, col * (0.85f + Hash01(id, 4809) * 0.3f), gator * 0.8f);
                col = Col.Mix(col, Col.Mix(tar, dirt, 0.3f), crack * 0.9f);
                h -= crack * 0.5f;

                float sealedCrack = SmoothStep(0.93f, 0.975f, Ridged(u, v, 3, 3, 3, 4810)) * SmoothStep(0.15f, 0.45f, Fbm(u, v, 2, 2, 4811));
                col = Col.Mix(col, tar, sealedCrack * 0.85f);
                h += sealedCrack * 0.04f;
                smooth = Lerp(smooth, 0.4f, sealedCrack);

                float weeds = crack * SmoothStep(0f, 0.35f, Fbm(u, v, 4, 3, 4812));
                col = Col.Mix(col, weed, weeds * 0.85f);

                float oil = SmoothStep(0.35f, 0.6f, Fbm(u, v, 3, 3, 4813)) * (1f - crack);
                col = Col.Mix(col, tar, oil * 0.2f);
                smooth = Lerp(smooth, 0.36f, oil * 0.8f);

                Put(c, i, col);
                c.H[i] = h;
                c.Crevice[i] = 1f - crack * 0.45f;
                c.Smooth[i] = smooth;
            });
            return FinishTerrain(c, 0.9f, 2f, 1, 0.7f);
        }

        // ---------------------------------------------------------------- water

        /// <summary>Tileable small wind ripples for the lake surface (normals only; the colour is unused).</summary>
        public static TerrainMaps TerrainWaterRipples(int n)
        {
            var c = new Canvas(n);
            c.Each((i, u, v) =>
            {
                float big = Fbm(u, v, 3, 4, 4901);
                float chop = Ridged(u, v, 7, 5, 3, 4902);
                float fine = Fbm(u, v, 16, 2, 4903);
                c.H[i] = 0.5f + big * 0.35f + chop * 0.18f + fine * 0.05f;
                c.R[i] = c.G[i] = c.B[i] = 0.5f;
                c.Smooth[i] = 1f;
            });
            return FinishTerrain(c, 0.55f, 0f, 1, 0f);
        }
    }
}
