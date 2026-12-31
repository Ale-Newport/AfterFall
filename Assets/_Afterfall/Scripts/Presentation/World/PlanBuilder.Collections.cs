using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        internal enum Collection { Print, Crockery, Cuttings, Books, Records, Repair, Swatches, Files, Relief, Towels }

        internal static Collection CollectionFor(PlanRoom room, int index)
        {
            if (Washroom(room)) return Collection.Towels;
            if (StairHall(room) || room.Function == "hotel room") return Collection.Print;
            if (room.Function == "suite") return index == 3 ? Collection.Relief : Collection.Print;
            if (room.Function == "office") return index == 2 ? Collection.Files : Collection.Print;
            if (Workroom(room)) return index == 2 ? Collection.Relief : Collection.Print;
            if (Galley(room) && index == 1) return Collection.Crockery;
            if (index != 2 || room.Household.Length == 0) return Collection.Print;
            string home = room.Household;
            if (home.Contains("Cook") && !Galley(room)) return Collection.Crockery;
            if (home.Contains("gardener") || home.Contains("family")) return Collection.Cuttings;
            if (home.Contains("Mechanic")) return Collection.Repair;
            if (home.Contains("music")) return Collection.Records;
            if (home.Contains("Designer")) return Collection.Swatches;
            return Collection.Books;
        }

        // All dimensions are local to the reserved wall face. The rail projects less
        // than a hand span. Nothing on it is a second container or a pickup.
        internal static void CollectionDisplay(PlanKit kit, Collection kind, Vector3 at, Vector3 normal, int seed, Color dye)
        {
            Quaternion turn = Quaternion.LookRotation(normal);
            MeshBuilder china = kit[Porcelain];
            MeshBuilder wood = kit[Wood];
            Color leaf = new Color(.26f, .43f, .168f);
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            void Block(MeshBuilder m, Color c, float x, float y, float z, float w, float h, float d, float roll = 0)
            {
                m.Color = c;
                m.Box(P(x, y, z), new Vector3(w, h, d), roll == 0 ? turn : turn * Quaternion.Euler(0, 0, roll));
            }
            void Disk(Color c, float x, float y, float z, float radius)
            {
                china.Color = c;
                china.Cylinder(P(x, y, z), P(x, y, z + .009f), radius, radius, 20);
            }
            void Pot(Color c, float x, float y, float r, float h, float rim)
            {
                china.Color = c;
                china.Cylinder(P(x, y, .085f), P(x, y + h, .085f), r, rim, 10);
            }
            void Herb(float x, float y, int count)
            {
                Pot(Rust, x, y, .044f, .093f, .065f);
                Pot(Sun, x, y + .075f, .068f, .017f, .068f);
                Pot(Ink, x, y + .093f, .061f, .005f, .061f);
                for (int i = 0; i < count; i++)
                {
                    float t = (i / (float)(count - 1) - .5f) * 2f;
                    Vector3 root = P(x, y + .096f, .086f);
                    Vector3 tip = P(x + t * .14f, y + .254f - t * t * .16f + .016f * (i % 3), .044f + .02f * (i % 6));
                    Vector3 middle = (root + tip) * .5f + Vector3.up * .051f;
                    Vector3 side = Vector3.Cross(normal, tip - root).normalized * .027f;
                    china.Color = Color.Lerp(leaf, Sun, i % 4 * .11f);
                    china.Quad(root, middle - side, tip, middle + side);
                    china.Color = leaf * .67f;
                    china.Quad(root, middle + side, tip, middle - side);
                }
            }
            void Ledge(float y, float width)
            {
                Block(wood, Color.white, 0, y - .021f, .085f, width, .042f, .17f);
                Block(china, dye, 0, y - .014f, .173f, width, .022f, .008f);
                for (int s = -1; s <= 1; s += 2)
                    Block(wood, Color.gray, s * width * .39f, y - .085f, .045f, .034f, .088f, .09f);
            }
            void Volumes(float left, float y, int n, int row)
            {
                float edge = left;
                for (int i = 0; i < n; i++)
                {
                    int k = (seed % 89 + i * 17 + row * 37 + i * i) % 97;
                    bool filing = kind == Collection.Files;
                    float h = filing ? .291f : .18f + k % 7 * .017f;
                    float w = filing ? .081f : .05f + k % 4 * .009f;
                    float x = edge + w * .5f, z = .15f - .006f * (k % 3);
                    edge += w + .004f;
                    if ((seed & 3) == 1 && (i + row) % 5 == 1) continue;
                    Color c = filing ? (i / 4 % 2 == 0 ? dye : Ink) : Enamels[k % Enamels.Length];
                    Block(china, c, x, y + h * .5f, z - .061f, w, h, .122f);
                    Block(china, Paper, x, y + h * .69f, z + .002f, w * .78f, filing ? .096f : .03f, .005f);
                    Block(china, filing ? Ink : Sun, x, y + .042f, z + .002f, w * .64f, .013f, .005f);
                }
            }

            if (kind == Collection.Relief)
            {
                // A drive for bottled water and blankets, left half signed up.
                Block(wood, Color.gray, 0, 1.91f, .022f, 1.8f, .98f, .044f);
                Block(china, Paper, 0, 1.91f, .045f, 1.73f, .915f, .006f);
                Block(china, Rust, -.56f, 1.91f, .052f, .55f, .912f, .008f);
                Lettering(china, "AID", P(-.56f, 2.15f, .059f), normal, .158f, Paper);
                Lettering(china, "WATER DRIVE", P(.292f, 2.216f, .055f), normal, .118f, Ink);
                Lettering(china, "BLANKETS NEEDED", P(.292f, 2.06f, .055f), normal, .077f, Rust);
                for (int i = 0; i < 3; i++)
                {
                    float x = -.7f + .14f * i;
                    Block(china, Paper, x, 1.778f, .06f, .109f, .219f, .006f);
                    Block(china, Paper, x, 1.916f, .06f, .053f, .073f, .006f);
                    Block(china, Rust, x, 1.789f, .065f, .095f, .069f, .006f);
                }
                for (int i = 0; i < 6; i++)
                {
                    float y = 1.954f - i * .078f;
                    Block(china, dye, .297f, y, .055f, 1f, .009f, .006f);
                    if (i < 2 + seed % 4)
                        Block(china, Ink, .107f, y - .043f, .056f, .31f + i % 3 * .077f, .02f, .005f, i - 3);
                }
            }
            else if (kind == Collection.Towels)
            {
                Ledge(1.97f, .72f);
                for (int i = 0; i < 3; i++)
                    Block(kit[Linen], i == 1 ? Paper : dye, -.14f, 2.007f + i * .074f, .09f, .34f, .074f, .155f);
                Pot(dye, .154f, 1.97f, .049f, .177f, .041f);
                Pot(Ink, .154f, 2.147f, .029f, .03f, .029f);
                Block(china, Ink, 0, 1.78f, .062f, .62f, .026f, .095f);
                Block(kit[Linen], Paper, -.052f, 1.614f, .114f, .346f, .375f, .036f);
                Block(kit[Linen], dye, -.052f, 1.483f, .134f, .346f, .044f, .007f);
            }
            else if (kind == Collection.Crockery)
            {
                Ledge(1.73f, 1.18f);
                Ledge(2.136f, 1.18f);
                for (int i = 0; i < 3; i++)
                {
                    float x = -.41f + .271f * i;
                    Disk(Paper, x, 1.863f, .064f, .133f);
                    Disk(dye, x, 1.863f, .074f, .111f);
                    Disk(Paper, x, 1.863f, .084f, .09f);
                    Pot(i == 1 ? Sun : Rust, x, 2.136f, .055f, .16f, .062f);
                    Pot(Ink, x, 2.296f, .063f, .025f, .063f);
                    Block(china, Paper, x, 2.217f, .143f, .072f, .064f, .006f);
                    Block(wood, Paper, x, 1.573f, .111f, .025f, .24f, .026f);
                    Disk(i == 1 ? Ink : Sun, x, 1.466f, .118f, .071f);
                }
                Herb(.402f, 2.136f, 9);
                for (int i = 0; i < 4; i++) Pot(i % 2 == 0 ? Paper : dye, .414f, 1.73f + .034f * i, .044f, .037f, .077f);
            }
            else if (kind == Collection.Files || kind == Collection.Books)
            {
                bool files = kind == Collection.Files;
                for (int i = 0; i < 2; i++)
                {
                    float y = 1.589f + i * .442f;
                    Ledge(y, files ? 1.79f : 1.44f);
                    Volumes(files ? -.84f : -.684f, y, files ? 15 : 12, i);
                    if (i == 0) Herb(files ? .651f : .506f, y, 8);
                    else for (int j = 0; j < 3; j++)
                        Block(china, j == 1 ? Paper : dye, files ? .65f : .51f, y + .028f + j * .056f, .087f, .31f, .056f, .142f);
                }
            }
            else
            {
                Ledge(1.592f, 1.44f);
                if (kind == Collection.Cuttings)
                {
                    for (int i = -1; i <= 1; i++) Herb(.401f * i, 1.592f, 9 + i);
                    Block(wood, Color.white, 0, 2.351f, .046f, 1.32f, .046f, .043f);
                    for (int i = -2; i <= 2; i++)
                    {
                        float x = i * .26f, h = .183f + (i + seed % 3 + 3) % 3 * .044f;
                        Block(china, Sail, x, 2.327f - h * .5f, .055f, .011f, h, .012f);
                        for (int k = -1; k <= 1; k++)
                            Block(china, k == 0 ? leaf : leaf * .7f, x + k * .032f, 2.327f - h, .06f, .042f, .148f, .023f, k * 23);
                    }
                }
                else if (kind == Collection.Repair)
                {
                    Disk(Ink, -.315f, 2.01f, .037f, .339f);
                    Disk(Sail, -.315f, 2.01f, .047f, .304f);
                    for (int i = 0; i < 8; i++) Block(china, Ink, -.315f, 2.01f, .058f, .596f, .009f, .004f, i * 22.5f);
                    Disk(Rust, -.315f, 2.01f, .064f, .054f);
                    Block(wood, Color.white, .37f, 2.217f, .055f, .58f, .059f, .069f);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = .163f + i * .14f;
                        Block(china, Ink, x, 2.036f, .098f, .024f, .396f, .023f);
                        Block(china, i % 2 == 0 ? Rust : Sun, x, 2.192f, .097f, .068f, .175f, .045f);
                    }
                }
                else
                {
                    for (int i = -1; i <= 1; i++)
                    {
                        float x = i * .467f;
                        Block(wood, Color.gray, x, 1.92f, .037f, .439f, .656f, .074f);
                        Block(china, i == 0 ? Rust : dye, x, 1.92f, .076f, .394f, .608f, .008f);
                        if (kind == Collection.Records)
                        {
                            Disk(Ink, x, 1.97f, .083f, .171f);
                            Disk(i == 0 ? Paper : Sun, x, 1.97f, .093f, .052f);
                            Block(china, Paper, x, 1.734f, .084f, .224f, .022f, .005f);
                        }
                        else for (int j = 0; j < 4; j++)
                            Block(china, Enamels[(i + 1 + j + seed % 8) % 8], x, 2.123f - j * .131f, .085f, .316f, .112f, .005f);
                    }
                }
            }
            if (kind == Collection.Towels) kit[Linen].Color = Color.white;
            china.Color = wood.Color = Color.white;
        }
    }
}
