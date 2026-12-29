using System;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Domain.Items;
using Afterfall.Presentation.Art;
using Afterfall.Presentation.Art.Items;
using NUnit.Framework;

namespace Afterfall.Tests.EditMode
{
    /// <summary>What is carried in the hand looks like the picture of it in the backpack.</summary>
    public sealed class ItemLookTests
    {
        /// <summary>Raw materials whose model for the hand is modelled on their picture and needs no shape of the catalog.</summary>
        private static readonly string[] Sculpted = { "wood", "stone", "planks", "fiber" };

        private static IEnumerable<ItemDefinition> Drawn => TestSupport.Content.Items.All.Where(i => ItemIconArt.HasDrawing(i.Id)).OrderBy(i => i.Id, StringComparer.Ordinal);

        [Test]
        public void WhateverHasAPictureOfItsOwnHasAShapeInTheHand()
        {
            foreach (ItemDefinition item in Drawn)
            {
                if (item.Tool != null || Sculpted.Contains(item.Id)) continue;
                Assert.IsTrue(item.Art != null && ItemShapes.Has(item.Art.Shape), item.Id + " is carried as a plain lump in the color of its category");
                Assert.IsFalse(ItemShapes.Build(item).Fallback, item.Id);
            }
        }

        [Test]
        public void ItsColorsInTheHandAreThoseOfItsPicture()
        {
            var off = new List<string>();
            foreach (ItemDefinition item in Drawn.Where(i => i.Art != null))
            {
                P3 picture = Mean(ItemIconArt.Render(item.Id, item.Category.ToString(), item.Color, 64)), model = Mean(ItemShapes.Build(item).Mesh);
                float strong = picture.Length, alike = P3.Dot(picture, model) / Math.Max(1e-6f, strong * model.Length);
                // Light and shade are painted into a picture, which pales its colors: the hue has to be the same, and there has to be one. What is grey there stays grey.
                if (strong >= .06f ? alike < .85f || model.Length < strong * .5f : model.Length > .14f) off.Add($"{item.Id}: {picture} in the picture, {model} in the hand");
            }
            Assert.IsEmpty(off, string.Join("\n", off));
        }

        /// <summary>The can of beans a survivor eats from: a yellow label between two rims of tin.</summary>
        [Test]
        public void ACanOfFoodInTheHandHasItsYellowLabel()
        {
            ItemMesh can = ItemShapes.Build(TestSupport.Content.Items.Get("canned_food")).Mesh;
            Assert.IsTrue(can.Colors.Any(c => c.R > .5f && c.R > c.B * 2f && c.G > c.B * 1.5f), "The label");
            Assert.IsTrue(can.Colors.Any(c => Math.Abs(c.R - c.B) < .12f), "The tin");
        }

        private static P3 Mean(IconCanvas icon)
        {
            float r = 0f, g = 0f, b = 0f;
            for (int i = 0; i < icon.Px.Length; i += 4)
            {
                r += icon.Px[i] * icon.Px[i + 3];
                g += icon.Px[i + 1] * icon.Px[i + 3];
                b += icon.Px[i + 2] * icon.Px[i + 3];
            }
            return Lean(r, g, b);
        }

        private static P3 Mean(ItemMesh mesh)
        {
            float r = 0f, g = 0f, b = 0f;
            foreach (List<int> list in mesh.Triangles.Values)
                for (int i = 0; i < list.Count; i += 3)
                {
                    P3 p = mesh.Positions[list[i]];
                    float area = P3.Cross(mesh.Positions[list[i + 1]] - p, mesh.Positions[list[i + 2]] - p).Length;
                    for (int k = 0; k < 3; k++)
                    {
                        Rgba c = mesh.Colors[list[i + k]];
                        r += c.R * area;
                        g += c.G * area;
                        b += c.B * area;
                    }
                }
            return Lean(r, g, b);
        }

        /// <summary>Which way a color leans from grey, however light or dark it is.</summary>
        private static P3 Lean(float r, float g, float b)
        {
            float all = Math.Max(1e-6f, r + g + b);
            return new P3(r / all - 1f / 3f, g / all - 1f / 3f, b / all - 1f / 3f);
        }
    }
}
