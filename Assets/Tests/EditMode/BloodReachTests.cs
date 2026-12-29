using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Presentation.Art;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What a pool of blood colors and what lies in it clean, by the height over the ground: the rule of StainReach and the numbers of the shader.</summary>
    public sealed class BloodReachTests
    {
        private static string Read(params string[] path) => File.ReadAllText(Path.Combine(TestSupport.ScriptsDirectory(), "..", Path.Combine(path)));

        private static readonly string Shader = Read("Shaders", "AfterfallBlood.shader");

        private static float Number(string name)
        {
            Match m = Regex.Match(Shader, $@"static const float [^;]*\b{name} = ([\d.]+)");
            Assert.IsTrue(m.Success, name);
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        // As the shader reckons it, seen from nearby.
        private static float Shown(float height, float over)
        {
            float within = Math.Min(over - height, height + Number("Below"));
            return Math.Max(0f, Math.Min(1f, within / Number("Ends")));
        }

        [Test]
        public void AStreetTakesBloodWithItsPaintAndItsLitter()
        {
            // StreetMesher lays them up to 2.2 cm over the ground, and the dirt along a curb to 2.4.
            foreach (float height in new[] { 0f, 0.012f, 0.015f, 0.02f, 0.022f }) Assert.AreEqual(1f, Shown(height, StainReach.Least), 0.01f, $"{height * 100f:0.0} cm");
            Assert.Greater(Shown(0.024f, StainReach.Least), 0.8f);
        }

        [Test]
        public void WhatLiesInItIsNotPaintedOver()
        {
            foreach (float height in new[] { 0.035f, 0.05f, 0.08f, 0.12f }) Assert.AreEqual(0f, Shown(height, StainReach.Least), $"{height * 100f:0.0} cm");
        }

        [Test]
        public void GroundThatFallsAwayStillTakesIt()
        {
            Assert.AreEqual(1f, Shown(-0.09f, StainReach.Least), 0.01f);
            Assert.AreEqual(0f, Shown(-0.12f, StainReach.Least));
        }

        [Test]
        public void APoolLiesOnUnevenGroundAndEndsAtAStep()
        {
            float over = StainReach.Least;
            foreach (float rise in new[] { -0.05f, 0f, 0.03f, 0.01f }) over = StainReach.With(over, rise);
            Assert.AreEqual(1f, Shown(0.03f + 0.02f, over), 0.01f, "where the ground is highest, with what a street lays on it");
            // The top of a curb stone lies 10 cm up.
            Assert.AreEqual(over, StainReach.With(over, 0.1f));
            Assert.AreEqual(0f, Shown(0.098f, StainReach.With(over, StainReach.Step)));
        }

        [Test]
        public void WhatIsSpiltBehindAKerbLiesOnItsStoneToo()
        {
            // The section of a stone: metres behind the edge of the road, height over the ground.
            var stone = Enumerable.Range(0, KerbShape.Section.GetLength(0)).Select(k => (Behind: KerbShape.Section[k, 0], High: KerbShape.Section[k, 1])).ToList();
            Assert.AreEqual(7, stone.Count);
            Assert.AreEqual(StainReach.Kerb, stone.Max(s => s.High), 0.0005f);
            Assert.AreEqual(StainReach.KerbBack, stone.Max(s => s.Behind), 0.0005f);
            foreach (float middle in new[] { 0.02f, 0.1f, 0.3f, 0.6f, 1f })
                foreach ((float behind, float high) in stone)
                    if (Math.Abs(behind - middle) < 0.5f) Assert.AreEqual(1f, Shown(high, StainReach.Beside(middle, 0.5f)), 0.01f, $"middle {middle} m behind the edge, stone {high * 100f:0.0} cm high");
            Assert.AreEqual(StainReach.Least, StainReach.Beside(-0.1f, 0.5f), "from the road the face is a step");
            Assert.AreEqual(StainReach.Least, StainReach.Beside(1.3f, 0.5f), "nothing rises where the paving is level");
            Assert.AreEqual(StainReach.Least, StainReach.Beside(float.MaxValue, 0.5f));
        }

        /// <summary>No ray meets the stones: a hand that lies on one asks the rule how high it is.</summary>
        [Test]
        public void AHandFindsTheStoneAsHighAsItIsDrawn()
        {
            for (int k = 3; k < KerbShape.Section.GetLength(0); k++)
            {
                Assert.AreEqual(KerbShape.Section[k, 1], KerbShape.HeightAt(KerbShape.Section[k, 0], 1f), 0.0005f);
                Assert.AreEqual(KerbShape.Section[k, 2], KerbShape.HeightAt(KerbShape.Section[k, 0], 0f), 0.0005f, "dropped for a crossing");
            }
            Assert.AreEqual(0.055f, KerbShape.HeightAt(0.4f, 1f), 0.001f, "half way down to the paving");
            Assert.AreEqual(0.06f, KerbShape.HeightAt(0.18f, 0.5f), 0.001f, "half way down to a crossing");
            foreach (float beside in new[] { -0.3f, 0f, 0.63f, 3f, float.MaxValue }) Assert.AreEqual(0f, KerbShape.HeightAt(beside, 1f), $"{beside} m behind the edge");
            Assert.AreEqual(0f, KerbShape.HeightAt(0.1f, -1f), "no stone is laid there");
        }

        [Test]
        public void PeopleLeaveTheMarkThatBloodOnTheGroundRespects()
        {
            string people = Read("Shaders", "AfterfallCharacter.shader"), blood = Read("Scripts", "Presentation", "World", "BloodEffects.cs");
            StringAssert.IsMatch(@"Stencil\s*\{\s*Ref 1\s*WriteMask 1\s*Pass Replace\s*\}", people);
            StringAssert.IsMatch(@"Stencil\s*\{\s*Ref 1\s*ReadMask 1\s*Comp \[_People\]\s*\}", Shader);
            StringAssert.Contains("_material.SetFloat(\"_People\", (float)CompareFunction.NotEqual)", blood);
            // Left before a wall is drawn that hides them, the mark would stay on the wall.
            foreach (string material in new[] { "AfterfallCharacter", "AfterfallCharacterNormal", "AfterfallCharacterCutout" })
            {
                Match queue = Regex.Match(Read("Resources", "Materials", material + ".mat"), @"m_CustomRenderQueue: (\d+)");
                Assert.Greater(int.Parse(queue.Groups[1].Value, CultureInfo.InvariantCulture), 2005, material);
            }
        }
    }
}
