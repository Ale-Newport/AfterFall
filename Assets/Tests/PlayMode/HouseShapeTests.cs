using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.World;
using Afterfall.Presentation;
using Afterfall.Presentation.Art;
using NUnit.Framework;
using UnityEngine;

namespace Afterfall.Tests.PlayMode
{
    /// <summary>What hangs on the outsides of city houses, by its shape alone: nearby, and in the far mesh that stands for it a block away.</summary>
    public class HouseShapeTests
    {
        private const float Width = 14.4f, Depth = 12.6f;

        private static readonly Color Wall = new Color(.5f, .5f, .5f);

        // The style of a house that has these features (Frontage, HillsideArchitecture).
        private static int Style(int trim, int post, int finish, int form, int sides) => trim << 3 | post << 6 | finish << 8 | form << 12 | sides << 16;

        private static float Top(int floors) => floors * BuildingPlans.CityFloorHeight + 1.05f;

        private static Mesh Near(int style, float width, float depth, int floors, bool pitched, Programme use)
        {
            var m = new MeshBuilder();
            Frontage.Accents(m, style, width, depth, Top(floors), floors, pitched, metro: true);
            HillsideArchitecture.Build(m, style, width, depth, Top(floors), floors, pitched, use, null);
            return m.Build("Near");
        }

        private static Mesh Far(int style, float width, float depth, int floors, bool pitched, Programme use)
        {
            var m = new MeshBuilder();
            Frontage.Accents(m, style, width, depth, Top(floors), floors, pitched, skyline: floors < 9, metro: true, wall: Wall);
            HillsideArchitecture.FromAfar(m, style, width, depth, Top(floors), floors, pitched, use, null, Wall);
            return m.Build("Far");
        }

        /// <summary>How far before the front something stands at a place of it, as the eye across the street sees it; 0 for the bare wall.</summary>
        private static float Out(Mesh mesh, float front, float x, float y)
        {
            Vector3[] v = mesh.vertices;
            int[] t = mesh.triangles;
            float best = front;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                if (Mathf.Max(a.z, Mathf.Max(b.z, c.z)) <= best) continue;
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (area < 1e-7f) continue; // on edge, or turned away
                float s = ((x - a.x) * (c.y - a.y) - (c.x - a.x) * (y - a.y)) / area, r = ((b.x - a.x) * (y - a.y) - (x - a.x) * (b.y - a.y)) / area;
                if (s >= 0f && r >= 0f && s + r <= 1f) best = Mathf.Max(best, a.z + (b.z - a.z) * s + (c.z - a.z) * r);
            }
            return best - front;
        }

        [Test]
        public void ACornerOfStonesIsClosedAndThePipeIsNeverCut()
        {
            const float x = Width * .5f, z = Depth * .5f;
            for (int finish = 0; finish < 8; finish++)
            {
                Mesh house = Near(Style(1, 1, finish, 1, 0), Width, Depth, 2, true, Programme.Standard);
                float eaves = Top(2) - 1.05f;
                for (float y = 1f; y < eaves; y += .0437f)
                {
                    if (finish < 6) Assert.Greater(Out(house, z, x - .26f, y), .24f, $"finish {finish}: the pipe goes on at {y:0.00} m");
                    // The stones stand on the base, 49.5 cm high, and are 67.55 cm high each.
                    else Assert.Greater(Out(house, z, x - .2f, y), Mathf.Abs((y - .495f) / .6755f - Mathf.Round((y - .495f) / .6755f)) < .03f ? -.01f : .14f, $"finish {finish}: a stone at {y:0.00} m");
                }
                // Under the lowest, a long one, the base is as wide.
                if (finish >= 6)
                    for (float u = 0f; u < .7f; u += .06f) Assert.Greater(Out(house, z, x + .03f - u, .3f), .16f, $"finish {finish}: the base {u:0.00} m from the corner");
            }
        }

        [Test]
        public void TheBaseAndTheBandGoRoundTheCorner([Values(2, 4)] int floors, [Values(0, 1, 2, 3)] int form)
        {
            const float x = Width * .5f, z = Depth * .5f;
            Mesh house = Near(Style(0, 0, 0, form, 2), Width, Depth, floors, floors < 4, Programme.Standard);
            foreach (float side in new[] { -1f, 1f })
            {
                Assert.Greater(Out(house, z, side * (x - .1f), .3f), .16f, "the base on the front");
                Assert.Greater(Out(house, z, side * (x + .1f), .3f), .16f, "the end of the base");
                Assert.Greater(Out(house, z, side * (x + .1f), BuildingPlans.CityFloorHeight), .17f, "the end of the band");
            }
            // Not beside the board of a pub, which goes along the whole front before it.
            foreach (Mesh pub in new[] { Near(Style(0, 1, 0, form, 2), Width, Depth, 4, false, Programme.Pub), Far(Style(0, 1, 0, form, 2), Width, Depth, 4, false, Programme.Pub) })
                Assert.IsFalse(pub.vertices.Any(v => Mathf.Abs(v.y - BuildingPlans.CityFloorHeight) < .16f && Mathf.Abs(v.x) > x + .15f && v.z > z + .115f), "the end of a pub's band");
            // What lies inside of the wall is no deeper than the wall: its plaster would show it.
            foreach (Vector3 v in house.vertices)
                if (v.y < BuildingPlans.CityFloorHeight) Assert.IsTrue(Mathf.Abs(v.x) > x - .3f || Mathf.Abs(v.z) > z - .3f, $"{v} is in a room");
        }

        [Test]
        public void ACrossGableStandsOnTheEaves([Values(1, 2, 3)] int tint, [Values(true, false)] bool detailed)
        {
            MeshBuilder tiles = new MeshBuilder(), masonry = new MeshBuilder(), gables = new MeshBuilder(), joinery = new MeshBuilder();
            gables.Color = Color.white;
            const float eave = 8f;
            HouseRoof.Build(tiles, masonry, gables, joinery, Width, Depth, eave, true, tint, detailed);
            float edge = joinery.Build("Eaves").vertices.Max(v => v.z);
            Vector3[] foot = gables.Build("Gables").vertices.Where(v => v.y < eave + .001f).ToArray();
            Assert.AreEqual(tint == 3 ? 4 : 2, foot.Length, "a triangle for each gable");
            foreach (Vector3 v in foot) Assert.Less(Mathf.Abs(v.z - edge), .01f, "it stands on the edge of the eaves, not before it");
        }

        [Test]
        public void ACopingIsThickEnoughForTheNextStreet()
        {
            var m = new MeshBuilder();
            FlatRoof.Masonry(m, Width, Depth, 10f, 10.9f, Wall);
            Vector3[] coping = m.Build("Roof").vertices.Where(v => v.y > 10.5f).ToArray();
            Assert.GreaterOrEqual(coping.Max(v => v.y) - coping.Min(v => v.y), .18f);
            Assert.Greater(coping.Max(v => v.y), 10.95f, "it lies on the parapet");
            foreach (Vector3 v in coping)
                Assert.IsTrue(Mathf.Abs(v.x) > Width * .5f - .4f || Mathf.Abs(v.z) > Depth * .5f - .4f, "and on nothing else");
        }

        [Test]
        public void WhatStandsOutNearbyStandsOutABlockAway()
        {
            foreach (Programme use in new[] { Programme.Standard, Programme.Flats, Programme.Hotel, Programme.Store, Programme.Pub, Programme.MarketHall })
                foreach (int floors in new[] { 2, 3, 5, 8, 12 })
                    for (int look = 0; look < 8; look++)
                    {
                        bool pitched = floors < 4 && use == Programme.Standard;
                        if (floors > 8 && use != Programme.Standard && use != Programme.Flats) continue;
                        int style = Style(look, look & 3, look, look & 3, look >> 1);
                        const float width = 21.6f, depth = 14.4f, z = depth * .5f, half = width * .5f;
                        Mesh near = Near(style, width, depth, floors, pitched, use), far = Far(style, width, depth, floors, pitched, use);
                        string what = $"{use}, {floors} floors, look {look}";
                        int triangles = far.triangles.Length / 3;
                        // A tower's trim is large enough to be drawn as it is.
                        Assert.Less(triangles, floors < 9 ? Mathf.Min(150 + 45 * floors, near.triangles.Length / 3) : 2000, what);
                        for (float y = 2.76f; y < Top(floors) - 1f; y += .62f)
                            for (float x = -half + .43f; x < half; x += .81f)
                            {
                                // Balconies, awnings and the board of a shop; no canopy or bracket is as deep.
                                float now = Out(near, z, x, y);
                                bool flowers = y > 4.7f && now > 1.3f; // the box before a balcony
                                if (now < .6f || flowers) continue;
                                // To within a hand's breadth along the wall.
                                float then = Mathf.Max(Out(far, z, x - .05f, y), Out(far, z, x + .05f, y));
                                Assert.AreEqual(now, then, .15f, $"{what}: at {x:0.0}, {y:0.0} m");
                            }
                        // The trim of the corners.
                        if (Out(near, z, half - .15f, 1.5f) > .1f) Assert.Greater(Out(far, z, half - .15f, 1.5f), .08f, what + ": the corner");
                    }
        }

        [Test]
        public void AHangingSignSaysWhatIsSoldThere()
        {
            foreach (Programme use in new[] { Programme.Store, Programme.Pub, Programme.MarketHall })
            {
                Assert.IsTrue(HillsideArchitecture.HasAwning(use));
                var seen = new HashSet<string>();
                for (int n = 0; n < 400; n++)
                {
                    (string first, string second) = Shopfront.Hanging(use, n << 9);
                    seen.Add(first + second);
                    foreach (string line in new[] { first, second })
                    {
                        Assert.IsTrue(line.All(c => c == ' ' || SignLetters.Of(c, true) != null), line);
                        if (line.Length > 0) Assert.Greater(SignLetters.Fit(line, .94f, .27f, true), .09f, line + " can be read from across the street");
                    }
                    Assert.Greater(first.Length, 1);
                }
                Assert.GreaterOrEqual(seen.Count, use == Programme.MarketHall ? 1 : 6, use.ToString());
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AShutDoorLeavesNoSlit(bool entrance)
        {
            const float wide = 1.6f, high = 2.3f;
            var kit = new StructureKit(false, 1);
            StructureModels.Door(kit, wide, high, .16f, new Color(.5f, .36f, .24f), entrance);
            StructurePart leaf = kit.Build("Door").First(p => p.Name == "Leaf");
            Vector3[] v = leaf.Layers.Where(l => l != null).SelectMany(l => l.vertices).Select(p => p + leaf.Origin).ToArray();
            // The jambs and the head are 5 cm thick.
            Assert.That(high - .05f - v.Max(p => p.y), Is.InRange(0f, .008f), "under the head");
            Assert.That(v.Min(p => p.x) + wide * .5f - .05f, Is.InRange(0f, .008f), "beside the hinges");
            Assert.That(wide * .5f - .05f - v.Max(p => p.x), Is.InRange(0f, .008f), "beside the lock");
        }
    }
}
