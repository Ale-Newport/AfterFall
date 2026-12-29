using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What the character models say of themselves (Resources/Characters/*.json, written by tools/characters).</summary>
    public class CharacterManifestTests
    {
        private static string Folder => Path.GetFullPath(Path.Combine(TestSupport.ScriptsDirectory(), "..", "Resources", "Characters"));

        private static IEnumerable<JObject> Manifests() => Directory.GetFiles(Folder, "*.json").OrderBy(f => f).Select(f => JObject.Parse(File.ReadAllText(f)));

        /// <summary>The limits of tools/characters/fit.py: millimetres, and the share of the view of an eye.</summary>
        [Test]
        public void NothingGoesThroughAnythingElseOnACharacter()
        {
            Assert.AreEqual(14, Manifests().Count());
            foreach (JObject m in Manifests())
            {
                JToken fit = m["fit"];
                Assert.IsNotNull(fit, $"{m["name"]} was never measured");
                Assert.LessOrEqual((float)fit["hairUnderClothes"], 1f, $"{m["name"]}: clothes cut through the hair");
                Assert.LessOrEqual((float)fit["eyesBehindHair"], 0.1f, $"{m["name"]}: hair hangs over an eye");
                Assert.LessOrEqual((float)fit["scalpThroughHair"], 0.5f, $"{m["name"]}: the scalp comes out of the hair");
                Assert.LessOrEqual((float)fit["hairThroughHat"], 1f, $"{m["name"]}: hair comes out of the hat");
                Assert.LessOrEqual((float)fit["shoesThroughTrousers"], 1f, $"{m["name"]}: a shoe or sock comes out of the trousers");
            }
        }

        [Test]
        public void EveryPartHasItsTexturesAndItsTriangles()
        {
            foreach (JObject m in Manifests())
            {
                var parts = m["parts"].Children<JObject>().ToList();
                Assert.AreEqual(53, (int)m["bones"], $"{m["name"]}");
                Assert.AreEqual((int)m["triangles"], parts.Where(p => (int)p["lod"] == 0).Sum(p => (int)p["triangles"]), $"{m["name"]}");
                foreach (string kind in new[] { "skin", "eyes", "hair", "cloth" })
                    for (int lod = 0; lod < 2; lod++) Assert.IsTrue(parts.Any(p => (string)p["kind"] == kind && (int)p["lod"] == lod), $"{m["name"]} has no {kind} at level {lod}");
                foreach (JObject p in parts)
                {
                    Assert.Greater((int)p["triangles"], 0, $"{p["mesh"]}");
                    foreach (string map in new[] { "albedo", "normal" })
                        if (!string.IsNullOrEmpty((string)p[map])) Assert.IsTrue(File.Exists(Path.Combine(Folder, (string)p[map] + ".png")), $"{p["mesh"]}: {p[map]}");
                }
            }
        }

        /// <summary>The player knows his own suit: nobody else, living, infected or a volunteer, goes about in its colors.</summary>
        [Test]
        public void TheSurvivorsSuit_IsWornByNobodyElse()
        {
            JObject survivor = Manifests().Single(m => (string)m["name"] == "survivor_m");
            string his = (string)survivor["parts"].Children<JObject>().First(p => (string)p["kind"] == "cloth" && ((string)p["albedo"]).Contains("worksuit"))["albedo"];
            string suit = his.Replace("_diffuse", "");
            byte[] own = Texture(his), uniform = Texture(suit + "_uniform");
            int others = 0;
            foreach (JObject m in Manifests().Where(m => (string)m["name"] != "survivor_m"))
                foreach (JObject p in m["parts"].Children<JObject>().Where(p => (string)p["albedo"] == his))
                {
                    others++;
                    string living = (string)p["living"];
                    Assert.IsFalse(string.IsNullOrEmpty(living), $"{p["mesh"]} is dyed for nobody but the infected");
                    CollectionAssert.AreNotEqual(own, Texture(living), $"{p["mesh"]}");
                    CollectionAssert.AreNotEqual(uniform, Texture(living), $"{p["mesh"]}");
                }
            Assert.Greater(others, 0);
            // What the infected wear of it: only those in uniform keep its own colors.
            foreach (string dye in new[] { "_worn", "_a", "_b", "_c", "_soaked" }) CollectionAssert.AreNotEqual(uniform, Texture(suit + dye), dye);
        }

        private static byte[] Texture(string name) => File.ReadAllBytes(Path.Combine(Folder, name + ".png"));
    }
}
