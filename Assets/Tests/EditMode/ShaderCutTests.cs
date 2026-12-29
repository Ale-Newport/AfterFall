using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// The shaders of what is cut out of cards. Apple's compiler for Metal took a crown for solid once its fragment had several
    /// clips and a branch behind them: the built game showed what lay in the memory where the leaves have holes, and it blazed.
    /// The editor did not show it, so the rule that came of it is held here: one clip in a program, everything goes into it.
    /// </summary>
    public sealed class ShaderCutTests
    {
        private static string Shaders => Path.Combine(TestSupport.ScriptsDirectory(), "..", "Shaders");

        private static string Code(string file) => Regex.Replace(File.ReadAllText(Path.Combine(Shaders, file)), @"//[^\n]*", "");

        private static int Clips(string code) => Regex.Matches(code, @"\bclip\s*\(|\bdiscard\b").Count;

        [TestCase("AfterfallWoodsCrown.shader")]
        [TestCase("AfterfallWoodsBark.shader")]
        [TestCase("AfterfallWoodsFar.shader")]
        [TestCase("AfterfallFoliage.shader")]
        public void AProgramCutsPixelsOutInOnePlace(string shader)
        {
            string all = Code(shader);
            int programs = 0;
            foreach (Match program in Regex.Matches(all, @"HLSLPROGRAM.*?ENDHLSL", RegexOptions.Singleline))
            {
                programs++;
                string code = program.Value;
                // CrownCut holds the clip of the crown's programs.
                int cuts = Clips(code) + Regex.Matches(code, @"\bCrownCut\s*\(").Count;
                Assert.LessOrEqual(cuts, 1, $"{shader}, program {programs} of the file");
            }
            Assert.Greater(programs, 1);
        }

        [Test]
        public void WhatThoseProgramsShareGivesAValueAndCutsNothingItself()
        {
            var clips = new Dictionary<string, int> { ["AfterfallWoods.hlsl"] = 0, ["AfterfallClearView.hlsl"] = 0, ["AfterfallWoodsBark.hlsl"] = 0, ["AfterfallFoliage.hlsl"] = 0, ["AfterfallWoodsCrown.hlsl"] = 1 };
            foreach (KeyValuePair<string, int> file in clips) Assert.AreEqual(file.Value, Clips(Code(file.Key)), file.Key);
        }
    }
}
