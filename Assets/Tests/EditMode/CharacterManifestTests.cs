using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Afterfall.Domain.AI;
using Afterfall.Presentation.Art;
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
        public void TheSixthPairOfShoesUsesPlainLeatherAtBothLevels()
        {
            Assert.IsFalse(File.Exists(Path.Combine(Folder, "Textures", "shoes06_diffuse.png")));
            foreach (JObject m in Manifests().Where(m => new[] { "survivor_m", "colonist_f3", "infected_m3" }.Contains((string)m["name"])))
            {
                var shoes = m["parts"].Children<JObject>().Where(p => ((string)p["mesh"]).Contains("_shoes06")).ToList();
                CollectionAssert.AreEquivalent(new[] { 0, 1 }, shoes.Select(p => (int)p["lod"]));
                foreach (JObject p in shoes)
                {
                    Assert.AreEqual("boots", (string)p["kind"]);
                    Assert.IsEmpty((string)p["albedo"]);
                }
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
            // Without Git LFS (the build server) there are no pictures to look into.
            if (own.Length < 1000) return;
            Assert.Greater(LooksLike(own, uniform), 0.6f, "Its own colors are not known again");
            foreach (string dye in new[] { "_worn", "_a", "_b", "_c", "_soaked", "_green" }) Assert.Less(LooksLike(own, Texture(suit + dye)), 0.05f, $"{suit}{dye} shows the survivor's own cloth");
        }

        /// <summary>Whoever can be bitten, which is all the living but the survivor in his own suit, has a version of theirs with the wound.</summary>
        [Test]
        public void EverySuitOfTheLiving_HasABittenVersion_ThatIsTheSameSuit()
        {
            var suits = new HashSet<string>();
            foreach (JObject m in Manifests().Where(m => (string)m["role"] != "infected" && (string)m["name"] != "survivor_m"))
                foreach (JObject p in m["parts"].Children<JObject>().Where(p => (string)p["kind"] == "cloth" && ((string)p["albedo"]).Contains("suit")))
                    suits.Add(string.IsNullOrEmpty((string)p["living"]) ? (string)p["albedo"] : (string)p["living"]);
            Assert.AreEqual(5, suits.Count);
            foreach (JObject p in Manifests().SelectMany(m => m["parts"].Children<JObject>()).Where(p => !string.IsNullOrEmpty((string)p["other"]))) suits.Add((string)p["other"]);
            Assert.AreEqual(7, suits.Count);
            foreach (string clean in suits)
            {
                string bitten = (clean.EndsWith("_diffuse") || clean.EndsWith("_green") ? clean.Substring(0, clean.LastIndexOf('_')) : clean) + "_bitten";
                Assert.IsTrue(File.Exists(Path.Combine(Folder, bitten + ".png")), $"{clean} has no bitten version");
                byte[] before = Texture(clean), after = Texture(bitten);
                CollectionAssert.AreNotEqual(before, after);
                if (after.Length < 1000) continue;
                Assert.That(LooksLike(before, after), Is.InRange(0.75f, 0.995f), $"{bitten}: the same cloth, but for the blood");
            }
        }

        /// <summary>A suit that two bodies share comes in a shirt of another color too, for both, and the numbers of the people say which bodies those are.</summary>
        [Test]
        public void ABodyInTheSuitOfAnotherOne_HasAnotherShirt()
        {
            var dressed = new HashSet<int>(Enumerable.Range(0, 300).Select(PersonLook.Driver).Where(PersonLook.OtherShirt).Select(PersonLook.Body));
            var seen = new HashSet<string>();
            JObject Suit(int body) => Manifests().Single(o => (string)o["name"] == BodyCast.Looks[body])["parts"].Children<JObject>().First(p => (string)p["kind"] == "cloth" && ((string)p["albedo"]).Contains("suit"));
            var shared = new HashSet<string>(Enumerable.Range(0, PersonLook.Bodies).GroupBy(b => (string)Suit(b)["albedo"]).Where(g => g.Count() > 1).Select(g => g.Key));
            Assert.AreEqual(2, shared.Count);
            for (int body = 0; body < PersonLook.Bodies; body++)
            {
                JObject m = Manifests().Single(o => (string)o["name"] == BodyCast.Looks[body]);
                Assert.AreEqual(PersonLook.Female(body), (bool)m["female"], $"{m["name"]}");
                var suits = m["parts"].Children<JObject>().Where(p => (string)p["kind"] == "cloth" && ((string)p["albedo"]).Contains("suit")).ToList();
                Assert.AreEqual(2, suits.Count, "Near and far");
                foreach (JObject p in suits)
                {
                    Assert.AreEqual(shared.Contains((string)p["albedo"]), !string.IsNullOrEmpty((string)p["other"]), $"{p["mesh"]}");
                    Assert.AreEqual(shared.Contains((string)p["albedo"]), PersonLook.OtherShirt(body + PersonLook.Count), $"{p["mesh"]}");
                }
                string own = (string)suits[0]["living"] ?? (string)suits[0]["albedo"], worn = dressed.Contains(body) ? (string)suits[0]["other"] : own;
                Assert.AreEqual((string)suits[0]["other"], (string)suits[1]["other"]);
                Assert.IsTrue(seen.Add(worn), $"{m["name"]} is dressed like somebody else in the street");
                if (worn == own || Texture(own).Length < 1000) continue;
                Assert.Less(LooksLike(Texture(own), Texture(worn)), 0.3f, $"{worn} is hardly another color");
            }
        }

        [Test]
        public void TheButtonsOfADyedWorksuit_AreSteel()
        {
            foreach (string dye in new[] { "worn", "a", "b", "c", "soaked", "green", "uniform", "bitten" })
            {
                byte[] png = Texture("Textures/male_worksuit01_" + dye);
                if (png.Length < 1000) return;
                byte[] pixels = Pixels(png, out int wide, out int high, out int step);
                int blue = 0, all = 0;
                for (int y = (int)(0.83f * high); y < high; y++)
                    for (int x = (int)(0.41f * wide); x < (int)(0.545f * wide); x++)
                    {
                        int i = (y * wide + x) * step;
                        all++;
                        if (pixels[i + 2] > pixels[i] + 30 && pixels[i + 2] > pixels[i + 1] + 12) blue++;
                    }
                Assert.Less(blue, all / 200, $"male_worksuit01_{dye}");
            }
        }

        private static byte[] Texture(string name) => File.ReadAllBytes(Path.Combine(Folder, name + ".png"));

        /// <summary>The share of the cloth in a suit's picture that has about the same color in another picture of it.</summary>
        private static float LooksLike(byte[] suit, byte[] other)
        {
            byte[] a = Pixels(suit, out int wide, out int high, out int step), b = Pixels(other, out int otherWide, out int otherHigh, out int otherStep);
            const int cells = 256;
            int cloth = 0, same = 0;
            for (int y = 0; y < cells; y++)
                for (int x = 0; x < cells; x++)
                {
                    int i = ((2 * y + 1) * high / (2 * cells) * wide + (2 * x + 1) * wide / (2 * cells)) * step;
                    int k = ((2 * y + 1) * otherHigh / (2 * cells) * otherWide + (2 * x + 1) * otherWide / (2 * cells)) * otherStep;
                    if (a[i] + a[i + 1] + a[i + 2] < 240) continue;
                    cloth++;
                    int r = a[i] - b[k], g = a[i + 1] - b[k + 1], l = a[i + 2] - b[k + 2];
                    if (r * r + g * g + l * l < 51 * 51) same++;
                }
            Assert.Greater(cloth, 1000);
            return same / (float)cloth;
        }

        /// <summary>The pixels of a PNG of eight bits a channel, not interlaced, in color with or without alpha.</summary>
        private static byte[] Pixels(byte[] png, out int wide, out int high, out int step)
        {
            int Whole(int i) => png[i] << 24 | png[i + 1] << 16 | png[i + 2] << 8 | png[i + 3];
            wide = Whole(16);
            high = Whole(20);
            step = png[25] == 6 ? 4 : 3;
            Assert.IsTrue(png[24] == 8 && (png[25] == 2 || png[25] == 6) && png[28] == 0, "Another kind of PNG");
            var packed = new MemoryStream();
            for (int i = 8; i < png.Length; i += Whole(i) + 12)
                if (png[i + 4] == 'I' && png[i + 5] == 'D') packed.Write(png, i + 8, Whole(i));
            packed.Position = 2;
            var raw = new MemoryStream();
            using (var deflate = new DeflateStream(packed, CompressionMode.Decompress)) deflate.CopyTo(raw);
            byte[] lines = raw.ToArray(), to = new byte[wide * high * step];
            int row = wide * step;
            for (int y = 0; y < high; y++)
                for (int x = 0; x < row; x++)
                {
                    int left = x >= step ? to[y * row + x - step] : 0, above = y > 0 ? to[(y - 1) * row + x] : 0, corner = x >= step && y > 0 ? to[(y - 1) * row + x - step] : 0, by = 0;
                    switch (lines[y * (row + 1)])
                    {
                        case 1: by = left; break;
                        case 2: by = above; break;
                        case 3: by = (left + above) / 2; break;
                        case 4:
                            int p = left + above - corner, pa = Math.Abs(p - left), pb = Math.Abs(p - above), pc = Math.Abs(p - corner);
                            by = pa <= pb && pa <= pc ? left : pb <= pc ? above : corner;
                            break;
                    }
                    to[y * row + x] = (byte)(lines[y * (row + 1) + 1 + x] + by);
                }
            return to;
        }
    }
}
