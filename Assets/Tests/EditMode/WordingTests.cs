using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Threats;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What the game tells the player, read as a sentence.</summary>
    public class WordingTests
    {
        /// <summary>"2 Log", "1 Nails": a number before the name of an item, which has one form only.</summary>
        private static readonly Regex NumberBeforeAName = new Regex(@"(^|, |: |\+|Needs |Missing |Lacks |Dropped )\d+ \p{Lu}");

        [TestCase(1, "Rope", "Rope")]
        [TestCase(2, "Log", "Log ×2")]
        [TestCase(4, "Nails", "Nails ×4")]
        [TestCase(0, "Nails", "Nails ×0")]
        public void SoManyOfAnItem_KeepsItsNameAsItIs(int n, string name, string said) => Assert.AreEqual(said, Names.Counted(n, name));

        [TestCase(1, "Bandage", "a bandage")]
        [TestCase(1, "Alligator Gar", "an alligator gar")]
        [TestCase(2, "Bandage", "bandage ×2")]
        public void WhatSomebodyAsksFor_StandsInASentence(int n, string name, string said) => Assert.AreEqual(said, Names.Asked(n, name));

        [Test]
        public void WhatIsMadeByHand_IsReportedByWhatCameOfIt()
        {
            var items = TestSupport.Content.Items;
            RecipeDefinition Called(string name) => TestSupport.Content.Recipes.Values.First(r => r.Name == name);
            Assert.AreEqual("Crafted Rope.", CraftingRules.Finished(Called("Rope"), items));
            StringAssert.StartsWith("Done: Bowl of Stew ×2", CraftingRules.Finished(Called("Serve Pot of Stew into bowls"), items));
            foreach (RecipeDefinition r in TestSupport.Content.Recipes.Values)
            {
                string said = CraftingRules.Finished(r, items);
                StringAssert.IsMatch(@"^(Crafted|Done:) \S.*\.$", said, r.Id);
                StringAssert.DoesNotMatch(@"^Crafted (Serve|Open|Cut|Sew|Butcher|Take|Untie|Break|Assemble) ", said, r.Id);
            }
        }

        [Test]
        public void WhatACraftOrARepairLacks_NeverPutsANumberBeforeAName()
        {
            GameSession s = TestSupport.NewSession(81);
            var nothing = new Inventory(new EntityId(1), s.Content.Items, 4);
            foreach (RecipeDefinition r in s.Content.Recipes.Values)
            {
                CraftCheck c = CraftingRules.Check(r, nothing, s.World.Tech, new List<string> { r.Station });
                Assert.IsFalse(NumberBeforeAName.IsMatch(c.Reason), $"{r.Id}: {c.Reason}");
            }
            OpResult dropped = OpResult.Fail("none", "");
            s.Player.Inventory.TryAdd("wood", 3);
            for (int i = 0; i < s.Player.Inventory.SlotCount; i++)
                if (s.Player.Inventory.GetSlot(i).ItemId == "wood") dropped = s.DropFromSlot(i, 2);
            Assert.AreEqual($"Dropped {s.Content.Items.NameOf("wood")} ×2.", dropped.Message);
        }

        // Read in the source, because most of these sentences need a world of their own to be said. A magazine's "12/15" may stand.
        [Test]
        public void NoSentenceOfTheGame_PutsANumberBeforeTheNameOfAnItem()
        {
            var numberFirst = new Regex(@"(?<!/)\{[^{}""\n]+\}[×x]? \{[^{}\n]*NameOf\(");
            var wrong = new List<string>();
            foreach (string file in Directory.GetFiles(TestSupport.ScriptsDirectory(), "*.cs", SearchOption.AllDirectories))
                foreach (Match m in numberFirst.Matches(File.ReadAllText(file))) wrong.Add(Path.GetFileName(file) + ": " + m.Value);
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>British spellings (and a few British words) that have no business in what the player reads.</summary>
        private static readonly Regex British = new Regex(@"\b(?:harbour|labour|honour|humour|vapour|odour|flavour|behaviour|colour|neighbour|rumour|armour|favour|parlour|plough|catalogue|jewellery|mould|smoulder|cancelled|travell|labelled|levelled|signalled|panelled|fuelled|shovelled|fertilis|organis|realis|recognis|sterilis|paralys)\w*"
            + @"|\b\w*(?:pedall|stencill|modelled|modelling|tunnell|channelled|dialled|refuell|barrelled|enamell|pencilled|pressuris|specialis|galvanis|vulcanis|utilis|minimis|analys(?:e|ed|ing)\b)\w*"
            + @"|\b(?:grey|tyres?|kerbs?|petrol|centres?|theatres?|fibres?|(?:kilo|centi|milli)?metres?|(?:milli)?litres?|defences?|offences?|licences?|aluminium|sceptical|moustaches?|pyjamas|cheques?|storeys?|programmes?|manoeuvres?|sulphur|cosy|learnt|spelt|pris(?:e|es|ed|ing)|motorways?|pavements?|rubbish)\b"
            + @"|\bSt (?=\p{Lu}|$)|\b(?:phone-in|tin openers?|on the market|as normal)\b|\b(?:not|nobody|nothing|no \w+|do not|don't|before) (?:[\w{}]+ )*any more\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        /// <summary>
        /// Names of things inside the engine, notes for the inspector, the checks of the content and the tables that turn what
        /// was called one thing into another: nobody who plays reads them.
        /// </summary>
        private static readonly Regex NotRead = new Regex(@"^\s*//|new (?:GameObject|Mesh|Material|Texture2D)\b|Shapes\.Mesh\(|\bname = |= (?:Slices|Upload)\(|\bTooltip\(|\[Header\(");

        private static readonly HashSet<string> NobodyReads = new HashSet<string> { "CatalogValidator.cs", "ModelGallery.cs", "SavedNames.cs", "AddressWords.cs" };

        [Test]
        public void WhatThePlayerReads_IsSpelledTheAmericanWay()
        {
            var wrong = new List<string>();
            foreach (string file in Directory.GetFiles(TestSupport.ScriptsDirectory(), "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (NobodyReads.Contains(name) || name.StartsWith("AutoTour") || file.Contains(Path.DirectorySeparatorChar + "Editor" + Path.DirectorySeparatorChar)) continue;
                foreach (string line in File.ReadAllLines(file))
                {
                    // The id of a market that saved games know, and the name of a place in the survey; what is written over the door and on the map is spelled today's way.
                    if (!British.IsMatch(line) || NotRead.IsMatch(line) || line.Contains("\"Harbour Fresh\"") || line.Contains("p.Name == \"St Anne\"")) continue;
                    foreach (Match m in Regex.Matches(line, @"""((?:[^""\\]|\\.)*)"""))
                    {
                        // Only the words between the holes, and no ids: those have neither a space nor a capital.
                        string said = Regex.Replace(m.Groups[1].Value, @"\{[^{}]*(?:\}|$)", " ");
                        if (!m.Groups[1].Value.Contains(" ") && (said.Length == 0 || !char.IsUpper(said[0]))) continue;
                        if (British.Match(said) is Match b && b.Success) wrong.Add($"{name}: \"{b.Value}\" in {said}");
                    }
                }
            }
            string content = Path.Combine(TestSupport.ScriptsDirectory(), "..", "Resources", "Content");
            foreach (string file in Directory.GetFiles(content, "*.json", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(file), @"""(?:name|description|text|title|hint|label|\w*Text)"":\s*""((?:[^""\\]|\\.)*)"""))
                    if (British.Match(m.Groups[1].Value) is Match b && b.Success) wrong.Add($"{Path.GetFileName(file)}: \"{b.Value}\" in {m.Groups[1].Value}");
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void TheQuartersOfTheCompass_AreWrittenInOneWord()
        {
            Assert.AreEqual("northeast", ThreatDirector.Compass(new Vec3(1f, 0f, 1f)));
            Assert.AreEqual("southwest", ThreatDirector.Compass(new Vec3(-1f, 0f, -1f)));
            var halves = new Regex(@"^(?!\s*//).*""[^""\n]*\b(north|south)-(east|west)", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            var wrong = new List<string>();
            foreach (string file in Directory.GetFiles(TestSupport.ScriptsDirectory(), "*.cs", SearchOption.AllDirectories)
                .Concat(Directory.GetFiles(TestSupport.ContentDirectory(), "*.json", SearchOption.AllDirectories)))
                foreach (Match m in halves.Matches(File.ReadAllText(file))) wrong.Add(Path.GetFileName(file) + ": " + m.Value.Trim());
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void WhatAColonistCarriesToAMachineOrABuildingSite_IsCountedLikeEverythingElse()
        {
            GameSession s = TestSupport.NewSession(91);
            s.Threats.SpawningEnabled = false;
            s.World.Clock.Advance(s.World.Clock.DayLengthSeconds * 0.1);
            s.World.Tech.Unlocked.Add("metalworking");
            Vec3 p = s.Player.Position;
            TestSupport.Build(s.World, "bed", new Vec3(p.X - 3, p.Y, p.Z));
            Structure crate = TestSupport.Build(s.World, "storage_crate", new Vec3(p.X + 3, p.Y, p.Z));
            Structure furnace = TestSupport.Build(s.World, "furnace", new Vec3(p.X + 12, p.Y, p.Z + 6));
            Assert.IsTrue(s.Machines.SetRecipe(furnace, "smelt_iron").Ok);
            Structure site = StructureFactory.Create(s.World, s.Content.Building("workbench"), new Vec3(p.X + 6, p.Y, p.Z - 6), 0f, StructureState.Blueprint);
            StructureFactory.InitializeComponents(s.World, s.Content, site);
            s.World.AddStructure(site);
            ColonistState c = s.World.Colonists.Values.First();
            c.Position = new Vec3(p.X + 1, p.Y, p.Z + 1);
            Assert.IsTrue(s.Recruit(c.Id).Ok);
            foreach (ItemAmount a in s.Content.Building("workbench").Cost) crate.Storage.TryAdd(a.ItemId, a.Quantity);
            crate.Storage.TryAdd("iron_ore", 10);

            s.Colony.Tick(0.1);

            List<Job> hauls = s.World.Jobs.Values.Where(j => j.Type == JobType.Haul).ToList();
            Assert.IsTrue(hauls.Any(j => j.DeliverToBlueprint) && hauls.Any(j => j.DestinationInventory == furnace.Machine.Input.Id));
            foreach (Job j in hauls)
                Assert.AreEqual(j.DeliverToBlueprint ? $"Deliver {Names.Counted(j.Quantity, s.Content.Items.NameOf(j.ItemId))} to Workbench blueprint"
                    : $"Supply {Names.Counted(j.Quantity, s.Content.Items.NameOf(j.ItemId))} to {s.Content.Building("furnace").Name}", j.Description);
        }

        [TestCase(0.4, "within the hour", "within the hour")]
        [TestCase(1.4, "in about 1 h", "in one hour")]
        [TestCase(4.6, "in about 5 h", "in 5 hours")]
        [TestCase(12.4, "in about 12 h", "in 12 hours")]
        [TestCase(18.7, "in about 18 h", "in 18 hours")]
        [TestCase(23.9, "in about 24 h", "in 24 hours")]
        public void AForecast_SpeaksInWholeHours_TheSameOnTheScreenAndOnTheAir(double hours, string shown, string spoken)
        {
            var f = new WeatherForecast { NextKind = WeatherKind.Overcast, NextInHours = hours, StormInHours = hours, ColdSnapInHours = -1 };
            Assert.AreEqual(shown, f.NextWhen);
            Assert.AreEqual(shown, f.StormWhen);
            StringAssert.Contains("Clouds " + spoken + ".", RadioStations.WeatherLine(f));

            f.ColdSnapInHours = hours;
            Assert.AreEqual("A thunderstorm breaks " + shown, f.StormComes);
            Assert.AreEqual("A cold snap arrives " + shown, f.ColdSnapComes);
            foreach (string said in new[] { f.StormComes, f.ColdSnapComes, RadioStations.WeatherLine(f) })
                Assert.IsFalse(Regex.IsMatch(said, @"\b(\w+) \1\b"), "a word twice: " + said);
        }

        [Test]
        public void TheNoteOfAnItem_SaysWhatItIs_NotItsNameAgain_NorAnInnerWord()
        {
            foreach (ItemDefinition d in TestSupport.Content.Items.All)
            {
                string about = ItemWords.About(d), kind = ItemWords.Kind(d);
                Assert.IsNotEmpty(about, d.Id);
                Assert.IsFalse(about.StartsWith(d.Name + "."), $"{d.Id}: {about}");
                StringAssert.DoesNotContain("its subject", about, d.Id);
                Assert.IsTrue(Regex.IsMatch(kind, @"^\p{Lu}[\p{Ll} ]+$"), $"{d.Id}: {kind}");
            }
            ItemCatalog items = TestSupport.Content.Items;
            Assert.AreEqual("The first read gives practice in Fishing.", ItemWords.About(items.Get("book_fishing")));
            Assert.AreEqual("The first read teaches agriculture and gives a little practice in Farming.", ItemWords.About(items.Get("farming_mag")));
            Assert.AreEqual("The first read teaches electricity.", ItemWords.About(items.Get("radio_mag")));
        }

        [TestCase("dining", "Dining table")]
        [TestCase("kitchen", "Kitchen cabinets")]
        [TestCase("prep", "Countertop")]
        [TestCase("coffee_table", "Coffee table")]
        [TestCase("tv", "TV cabinet")]
        public void APieceOfFurniture_IsCalledByItsName_NotByItsKind(string kind, string title) => Assert.AreEqual(title, FittingNames.Title(kind));

        [Test]
        public void AColonistsLine_NamesTheJobOnce()
        {
            const string job = "Plant Planter Bed";
            Assert.AreEqual("On the way: " + job, ColonistWords.Line(ColonistActivity.Moving, job, job));
            Assert.AreEqual("Working: " + job, ColonistWords.Line(ColonistActivity.Working, job, job));
            Assert.AreEqual("Done: " + job, ColonistWords.Line(ColonistActivity.Idle, "Done: " + job, null), "not \"Idle: Done: …\"");
            Assert.AreEqual("Sleeping", ColonistWords.Line(ColonistActivity.Resting, "Sleeping", "Sleep until morning"));
        }

        [Test]
        public void TheStationOfARecipe_IsCalledByItsName_NotByItsKind()
        {
            foreach (RecipeDefinition r in TestSupport.Content.Recipes.Values)
                if (!r.IsHandRecipe) Assert.AreNotEqual(r.Station, CraftingRules.StationName(r.Station), r.Id);
        }

        [Test]
        public void HowFastSomethingIsLearnt_IsSaidInPercent()
        {
            Assert.AreEqual("Learns Locks 25% faster", ModText.Learns("Locks", 1.25f));
            Assert.AreEqual("Learns everything 25% slower", ModText.Learns("everything", 0.75f));
            Assert.AreEqual("", ModText.Learns("Locks", 1f));
            foreach (ItemDefinition d in TestSupport.Content.Items.All) StringAssert.DoesNotContain("×", Manuals.Describe(d), d.Id);
        }
    }
}
