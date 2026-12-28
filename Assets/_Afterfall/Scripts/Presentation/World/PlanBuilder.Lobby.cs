using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What stands and hangs in the public halls of hotels and office towers, and the potted plants of every building.</summary>
    internal static partial class PlanBuilder
    {
        private static M Leaves => Mat(Art.Surface.Foliage, new Color(0.3f, 0.45f, 0.22f));
        private static M DarkWood => Mat(Art.Surface.Wood, new Color(0.3f, 0.19f, 0.12f), 0.45f);
        private static M Brass => Mat(Art.Surface.Metal, new Color(0.68f, 0.52f, 0.27f), 0.55f, 0.8f);
        private static M Stoneware => Mat(Art.Surface.Concrete, new Color(0.72f, 0.7f, 0.65f), 0.4f);

        /// <summary>Arching leaves from a point, both sides of each drawn.</summary>
        private static void Greenery(PlanKit kit, Vector3 root, float height, float spread, int count, int seed)
        {
            var random = DeterministicRandom.Derive(seed, "leaves");
            MeshBuilder leaves = kit[Leaves];
            for (int i = 0; i < count; i++)
            {
                float turn = (i + random.NextFloat() * 0.7f) * 137.5f * Mathf.Deg2Rad, tall = height * (0.55f + 0.45f * random.NextFloat()), reach = spread * (0.45f + 0.55f * random.NextFloat());
                var away = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                Vector3 across = new Vector3(-away.z, 0f, away.x) * (0.05f + 0.035f * random.NextFloat());
                float shade = 0.62f + 0.38f * random.NextFloat();
                Vector3 last = root;
                float lastWide = 0.35f;
                for (int n = 1; n <= 4; n++)
                {
                    float t = n / 4f;
                    // Up first, then out and over.
                    Vector3 next = root + Vector3.up * (tall * Mathf.Sin(t * 2.1f)) + away * (reach * t * t * 1.05f);
                    float wide = n == 4 ? 0.06f : n == 1 ? 0.8f : n == 2 ? 1f : 0.75f;
                    leaves.Color = new Color(shade * (0.75f + 0.25f * t), shade * (0.8f + 0.2f * t), shade * 0.72f, 0.55f + 0.45f * t);
                    Vector3 a = last - across * lastWide, b = last + across * lastWide, c = next + across * wide, d = next - across * wide;
                    leaves.Quad(a, b, c, d);
                    leaves.Quad(b, a, d, c);
                    last = next;
                    lastWide = wide;
                }
            }
        }

        private static void PottedPlant(PlanKit kit, Vector3 at, Quaternion turn, int variant)
        {
            MeshBuilder pot = kit[(variant & 1) == 0 ? Porcelain : Stoneware];
            float tone = 0.62f + 0.07f * (variant % 4);
            pot.Color = new Color(tone, tone * (variant % 3 == 0 ? 0.8f : 0.98f), tone * (variant % 3 == 0 ? 0.62f : 0.94f), 0.95f);
            pot.Cylinder(at, at + Vector3.up * 0.36f, 0.15f, 0.2f, 14);
            pot.Cylinder(at + Vector3.up * 0.36f, at + Vector3.up * 0.4f, 0.215f, 0.215f, 14);
            MeshBuilder soil = kit[Mat(Art.Surface.Soil, new Color(0.3f, 0.22f, 0.16f))];
            soil.Color = new Color(0.8f, 0.8f, 0.8f, 0.8f);
            soil.Cylinder(at + Vector3.up * 0.385f, at + Vector3.up * 0.405f, 0.19f, 0.19f, 14);
            Greenery(kit, at + Vector3.up * 0.4f, 0.62f + 0.05f * (variant % 5), 0.36f, 17, variant * 31 + Mathf.RoundToInt(at.x * 10f) * 7 + Mathf.RoundToInt(at.z * 10f));
        }

        private static void PublicPiece(PlanKit kit, BuildingPlan p, PlanDecor d)
        {
            Quaternion r = Quaternion.Euler(0f, d.Yaw, 0f);
            var o = new Vector3(d.X, p.FloorY(d.Floor), d.Z);
            void Box(M m, Color tone, float x0, float x1, float y0, float y1, float z0, float z1, float bevel = 0.006f)
            {
                MeshBuilder b = kit[m];
                tone.a = 0.95f;
                b.Color = tone;
                b.Box(o + r * new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f), new Vector3(x1 - x0, y1 - y0, z1 - z0), r, bevel);
            }
            void Rod(M m, Color tone, Vector3 a, Vector3 b, float radius)
            {
                tone.a = 1f;
                kit[m].Color = tone;
                kit[m].Cylinder(o + r * a, o + r * b, radius, radius, 8);
            }
            Color plain = Color.white;
            switch (d.Kind)
            {
                case "reception": Reception(Box, Rod, plain); break;
                case "pillar":
                {
                    float top = p.FloorHeight - p.SlabThickness;
                    Box(Plaster, plain, -0.25f, 0.25f, 0f, top, -0.25f, 0.25f, 0.02f);
                    Box(Stoneware, new Color(0.8f, 0.78f, 0.74f), -0.285f, 0.285f, 0f, 0.22f, -0.285f, 0.285f, 0.012f);
                    Box(Brass, plain, -0.262f, 0.262f, 1.16f, 1.2f, -0.262f, 0.262f, 0f);
                    Box(DarkWood, new Color(1.15f, 1.1f, 1.05f), -0.259f, 0.259f, 0.22f, 1.16f, -0.259f, 0.259f);
                    Box(Plaster, new Color(0.9f, 0.9f, 0.9f), -0.32f, 0.32f, top - 0.14f, top, -0.32f, 0.32f, 0.02f);
                    break;
                }
                case "planter":
                    Box(DarkWood, new Color(1.2f, 1.12f, 1.05f), -0.8f, 0.8f, 0.05f, 0.5f, -0.23f, 0.23f, 0.012f);
                    Box(Brass, plain, -0.81f, 0.81f, 0.47f, 0.51f, -0.24f, 0.24f, 0f);
                    Box(Mat(Art.Surface.Soil, new Color(0.3f, 0.22f, 0.16f)), new Color(0.8f, 0.8f, 0.8f), -0.77f, 0.77f, 0.44f, 0.515f, -0.2f, 0.2f, 0f);
                    for (int i = -2; i <= 2; i++) Greenery(kit, o + r * new Vector3(i * 0.33f, 0.5f, (i & 1) * 0.06f - 0.03f), 0.45f, 0.24f, 9, d.Variant * 17 + i + Mathf.RoundToInt(d.X * 10f));
                    break;
                case "luggage":
                {
                    Color cloth = new Color(0.5f, 0.12f, 0.1f);
                    Box(Brass, plain, -0.52f, 0.52f, 0.17f, 0.2f, -0.28f, 0.28f);
                    Box(Fabric, cloth, -0.49f, 0.49f, 0.2f, 0.225f, -0.25f, 0.25f, 0f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int end = -1; end <= 1; end += 2)
                        {
                            Rod(Mat(Art.Surface.Rubber, new Color(0.1f, 0.1f, 0.1f)), plain, new Vector3(end * 0.43f, 0.08f, side * 0.2f - 0.02f), new Vector3(end * 0.43f, 0.08f, side * 0.2f + 0.02f), 0.08f);
                            Rod(Brass, plain, new Vector3(end * 0.48f, 0.18f, side * 0.24f), new Vector3(end * 0.48f, 1.5f, side * 0.24f), 0.017f);
                            Rod(Brass, plain, new Vector3(end * 0.48f, 1.5f, side * 0.24f), new Vector3(end * 0.32f, 1.69f, side * 0.24f), 0.017f);
                        }
                        Rod(Brass, plain, new Vector3(-0.32f, 1.69f, side * 0.24f), new Vector3(0.32f, 1.69f, side * 0.24f), 0.017f);
                    }
                    Rod(Brass, plain, new Vector3(0f, 1.69f, -0.24f), new Vector3(0f, 1.69f, 0.24f), 0.014f);
                    // What nobody came back for.
                    Suitcase(Box, -0.44f, 0.12f, 0.225f, 0.5f, new Color(0.34f, 0.17f, 0.08f));
                    Suitcase(Box, 0.15f, 0.46f, 0.225f, 0.72f, new Color(0.1f, 0.16f, 0.2f));
                    Suitcase(Box, -0.38f, 0.06f, 0.5f, 0.69f, new Color(0.24f, 0.22f, 0.12f));
                    break;
                }
                case "pigeonholes":
                {
                    // Eight by four, with the keys and the post of the last guests or tenants.
                    const float half = 0.95f, low = 1.32f, high = 2.12f;
                    Box(DarkWood, new Color(0.6f, 0.58f, 0.55f), -half, half, low, high, 0f, 0.02f, 0f);
                    for (int i = 0; i <= 8; i++) Box(DarkWood, new Color(1.3f, 1.2f, 1.1f), -half + i * half * 0.25f - 0.009f, -half + i * half * 0.25f + 0.009f, low, high, 0f, 0.17f, 0f);
                    for (int i = 0; i <= 4; i++) Box(DarkWood, new Color(1.3f, 1.2f, 1.1f), -half - 0.012f, half + 0.012f, low + i * 0.2f - 0.009f, low + i * 0.2f + 0.009f, 0f, 0.18f, 0f);
                    var random = DeterministicRandom.Derive(d.Variant, p.Id + "post");
                    for (int i = 0; i < 32; i++)
                    {
                        float x = -half + (i % 8 + 0.5f) * half * 0.25f, y = low + i / 8 * 0.2f + 0.009f;
                        float roll = random.NextFloat();
                        if (roll < 0.4f) Box(Porcelain, new Color(0.85f, 0.8f, 0.66f), x - 0.08f, x + 0.05f, y, y + 0.012f + 0.05f * random.NextFloat(), 0.03f, 0.165f, 0f);
                        else if (roll < 0.68f)
                        {
                            Box(Brass, plain, x - 0.02f, x + 0.02f, y + 0.11f, y + 0.15f, 0.165f, 0.18f, 0f);
                            Box(Brass, plain, x - 0.007f, x + 0.007f, y + 0.05f, y + 0.11f, 0.17f, 0.178f, 0f);
                        }
                    }
                    break;
                }
                case "directory": Directory(kit, p, d, o, r, Box); break;
                case "notice":
                {
                    Box(DarkWood, new Color(1.3f, 1.2f, 1.1f), -0.72f, 0.72f, 1.2f, 2.1f, 0f, 0.03f);
                    Box(Mat(Art.Surface.Fabric, new Color(0.62f, 0.45f, 0.28f)), plain, -0.67f, 0.67f, 1.25f, 2.05f, 0.02f, 0.036f, 0f);
                    var random = DeterministicRandom.Derive(d.Variant, p.Id + "notice");
                    for (int i = 0; i < 9; i++)
                    {
                        float x = -0.52f + (i % 5) * 0.26f + random.NextFloat() * 0.06f, y = (i < 5 ? 1.84f : 1.47f) + random.NextFloat() * 0.06f;
                        if (i == 8) x = 0.42f;
                        float wide = 0.08f + 0.03f * random.NextFloat(), high = 0.1f + 0.05f * random.NextFloat();
                        Color paper = random.NextFloat() < 0.6f ? new Color(0.86f, 0.84f, 0.76f) : random.NextFloat() < 0.5f ? new Color(0.84f, 0.7f, 0.3f) : new Color(0.55f, 0.66f, 0.68f);
                        Box(Porcelain, paper, x - wide, x + wide, y - high, y + high, 0.036f, 0.04f + 0.001f * i, 0f);
                        for (int line = 0; line < 3; line++) Box(Porcelain, paper * 0.35f, x - wide * 0.7f, x + wide * (0.7f - 0.4f * random.NextFloat()), y + high * 0.45f - line * 0.045f, y + high * 0.45f - line * 0.045f + 0.012f, 0.04f, 0.0415f + 0.001f * i, 0f);
                        Box(Porcelain, new Color(0.7f, 0.08f, 0.05f), x - 0.008f, x + 0.008f, y + high * 0.82f, y + high * 0.82f + 0.016f, 0.04f, 0.056f, 0f);
                    }
                    break;
                }
            }
        }

        private delegate void Slab(M m, Color tone, float x0, float x1, float y0, float y1, float z0, float z1, float bevel = 0.006f);

        private delegate void Pole(M m, Color tone, Vector3 a, Vector3 b, float radius);

        private static void Suitcase(Slab box, float x0, float x1, float y0, float y1, Color tone)
        {
            box(Mat(Art.Surface.Fabric, Color.white), tone, x0, x1, y0, y1, -0.2f, 0.2f, 0.025f);
            box(Mat(Art.Surface.Fabric, Color.white), tone * 0.5f, x0 + 0.08f, x0 + 0.115f, y0 - 0.002f, y1 + 0.004f, -0.205f, 0.205f, 0f);
            box(Mat(Art.Surface.Fabric, Color.white), tone * 0.5f, x1 - 0.115f, x1 - 0.08f, y0 - 0.002f, y1 + 0.004f, -0.205f, 0.205f, 0f);
        }

        // Guests stand at +Z; behind it a lower working top with what the night clerk left.
        private static void Reception(Slab box, Pole rod, Color plain)
        {
            Color wood = new Color(1.25f, 1.16f, 1.08f);
            box(DarkWood, wood * 0.6f, -1.44f, 1.44f, 0f, 0.1f, 0.05f, 0.34f);
            box(DarkWood, wood, -1.5f, 1.5f, 0.1f, 1.04f, 0.18f, 0.38f);
            for (int i = 0; i < 5; i++) box(DarkWood, wood * 1.18f, -1.42f + i * 0.58f, -0.9f + i * 0.58f, 0.2f, 0.94f, 0.37f, 0.395f);
            box(Brass, plain, -1.5f, 1.5f, 0.98f, 1.01f, 0.376f, 0.4f, 0f);
            box(Stoneware, new Color(0.62f, 0.6f, 0.56f), -1.5f, 1.5f, 1.04f, 1.09f, 0.08f, 0.4f);
            for (int side = -1; side <= 1; side += 2) box(DarkWood, wood, side * 1.5f - (side > 0 ? 0.06f : 0f), side * 1.5f + (side > 0 ? 0f : 0.06f), 0f, 1.04f, -0.4f, 0.2f);
            box(DarkWood, wood * 1.1f, -1.45f, 1.45f, 0.72f, 0.76f, -0.4f, 0.2f);
            // Drawers under the working top.
            for (int i = 0; i < 3; i++)
            {
                box(DarkWood, wood * 0.95f, 0.6f, 1.3f, 0.12f + i * 0.2f, 0.3f + i * 0.2f, -0.38f, 0.16f);
                box(Brass, plain, 0.88f, 1.02f, 0.2f + i * 0.2f, 0.22f + i * 0.2f, -0.4f, -0.37f, 0f);
            }
            // A banker's lamp, a bell, the register, a screen that shows nothing any more.
            box(Brass, plain, -1.16f, -0.96f, 1.09f, 1.11f, 0.16f, 0.3f);
            rod(Brass, plain, new Vector3(-1.06f, 1.1f, 0.23f), new Vector3(-1.06f, 1.42f, 0.23f), 0.012f);
            box(Mat(Art.Surface.PaintedMetal, Color.white, 0.7f), new Color(0.03f, 0.2f, 0.11f), -1.22f, -0.9f, 1.4f, 1.47f, 0.15f, 0.31f, 0.025f);
            rod(Brass, plain, new Vector3(0.1f, 1.09f, 0.24f), new Vector3(0.1f, 1.125f, 0.24f), 0.045f);
            rod(Steel, plain, new Vector3(0.1f, 1.125f, 0.24f), new Vector3(0.1f, 1.145f, 0.24f), 0.01f);
            box(Fabric, new Color(0.3f, 0.07f, 0.05f), -0.5f, -0.12f, 1.09f, 1.115f, 0.12f, 0.37f, 0f);
            box(Porcelain, new Color(0.88f, 0.85f, 0.74f), -0.48f, -0.14f, 1.113f, 1.124f, 0.135f, 0.355f, 0f);
            box(Mat(Art.Surface.Plain, Color.white, 0.75f), new Color(0.03f, 0.03f, 0.035f), 0.42f, 0.92f, 0.86f, 1.17f, -0.08f, -0.04f);
            box(Steel, new Color(0.4f, 0.4f, 0.4f), 0.62f, 0.72f, 0.76f, 0.9f, -0.06f, 0.0f);
        }

        // Who is on which floor, neighbours of one kind on one line.
        private static void Directory(PlanKit kit, BuildingPlan p, PlanDecor d, Vector3 o, Quaternion r, Slab box)
        {
            var lines = new List<string> { p.Name, "" };
            string Use(int f)
            {
                foreach (PlanRoom room in p.Rooms)
                {
                    if (room.Floor != f) continue;
                    if (room.Name == "Lobby") return "RECEPTION";
                    if (room.Name == "Café") return "CAFE";
                    if (room.Function == "hotel room") return "ROOMS";
                    if (room.Function == "office") return "OFFICES";
                    if (room.Function == "living kitchen" || room.Function == "studio" || room.Function == "bedroom") return "APARTMENTS";
                }
                return "";
            }
            for (int f = 0; f < p.Floors && lines.Count < 10;)
            {
                string use = Use(f);
                int last = f;
                while (last + 1 < p.Floors && Use(last + 1) == use) last++;
                if (use.Length > 0) lines.Add((f == last ? AddressWords.Floor(f) : AddressWords.Floor(f) + " TO " + AddressWords.Floor(last)) + "  " + use);
                f = last + 1;
            }
            // The one beside the lift is smaller.
            float half = d.Variant == 2 ? 0.34f : 0.62f, pitch = half / 62f, step = pitch * 11f, high = lines.Count * step + pitch * 8f, middle = 1.65f;
            box(Brass, Color.white, -half - 0.015f, half + 0.015f, middle - high * 0.5f - 0.015f, middle + high * 0.5f + 0.015f, 0f, 0.025f);
            box(Mat(Art.Surface.Plain, Color.white, 0.5f), new Color(0.018f, 0.03f, 0.034f), -half, half, middle - high * 0.5f, middle + high * 0.5f, 0.01f, 0.034f, 0f);
            Vector3 facing = r * Vector3.forward;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Length == 0) continue;
                float size = Art.SignLetters.Fit(lines[i], half * 1.85f, pitch * 7f);
                Lettering(kit[Porcelain], lines[i], o + r * new Vector3(0f, middle + high * 0.5f - pitch * 4f - step * (i + 0.5f), 0.036f), facing, size, i == 0 ? new Color(0.9f, 0.68f, 0.32f) : new Color(0.9f, 0.87f, 0.78f));
            }
        }
    }
}
