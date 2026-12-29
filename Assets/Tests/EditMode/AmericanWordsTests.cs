using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Domain.Items;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>The game speaks American English: one word for one thing, on the label, in the journal and at the door.</summary>
    public class AmericanWordsTests
    {
        private static readonly Regex British = new Regex(
            @"\b(tin opener|tins|sealed tin|the lift|letterbox(es)?|jumpers?|trousers|waistcoat|trainers|wellies|dungarees|boiler suit|crisps|omelettes?|minced meat|rashers|cooker|worktop|cupboards? with|pavement|petrol|tyres?" +
            @"|lorry|rubbish|trolley|queue|towards|wheelie|drinks machine|drip stand|quad bike|off-roader|panel van|family estate|cinema|splashback|cistern|drainer|castors|stencilled|panelled|backpedalling|learnt|prised?|prising|chemist|motorway|pub|peckish)\b",
            RegexOptions.IgnoreCase);

        private static readonly string[] ShownKeys = { "name", "description", "title", "text", "teach", "goal", "hint", "cargoName" };

        [Test]
        public void WhatTheContentSays_IsAmerican()
        {
            var wrong = new List<string>();
            foreach (string file in Directory.GetFiles(TestSupport.ContentDirectory(), "*.json", SearchOption.AllDirectories))
                foreach (JProperty p in JToken.Parse(File.ReadAllText(file)).SelectTokens("$..*").Select(t => t.Parent).OfType<JProperty>())
                    if (p.Value.Type == JTokenType.String && ShownKeys.Contains(p.Name) && British.Match((string)p.Value) is Match m && m.Success)
                        wrong.Add($"{Path.GetFileName(file)}: '{m.Value}' in \"{p.Value}\"");
            Assert.IsEmpty(wrong, string.Join("\n", wrong.Distinct().Take(40)));
        }

        // Read in the source, because these are said at places that a test does not come to. What is part of an id, a saved lock or a
        // file's name has no blank beside the word.
        [Test]
        public void WhatTheCodeSays_IsAmerican()
        {
            var literal = new Regex(@"""((?:[^""\\]|\\.)*)""");
            var said = new Regex(@"\b(tin opener|letterboxes|worktop|luggage trolley|kitchen cupboards|[Pp]rised|[Pp]rises|[Pp]rising|[Pp]rise (the|it|a)|backpedalling|is learnt|[Tt]he lift|towards the|long queue|the queue|The chemist|motorway|tyres? |[Pp]eckish)");
            var wrong = new List<string>();
            foreach (string file in Directory.GetFiles(TestSupport.ScriptsDirectory(), "*.cs", SearchOption.AllDirectories))
            {
                string name = Path.GetFileName(file);
                if (name.StartsWith("AutoTour", StringComparison.Ordinal) || name.StartsWith("ModelGallery", StringComparison.Ordinal)) continue;
                foreach (string line in File.ReadLines(file))
                {
                    if (line.TrimStart().StartsWith("//", StringComparison.Ordinal)) continue;
                    foreach (Match m in literal.Matches(line))
                        if (said.Match(m.Groups[1].Value) is Match w && w.Success) wrong.Add($"{name}: \"{m.Groups[1].Value}\"");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [TestCase("Millbrook Apartments · Flat 3", "Millbrook Apartments · Apt. 3")]
        [TestCase("Regent House · Flat 3A", "Regent House · Apt. 4A")]
        [TestCase("Millbrook Apartments · Apt. 3", "Millbrook Apartments · Apt. 3")]
        [TestCase("Regent House · Apt. 3A", "Regent House · Apt. 4A")]
        [TestCase("Ground floor · Apt. 0B · bathroom", "Floor 1 · Apt. 1B · bathroom")]
        [TestCase("Grand Hotel · Room 11C", "Grand Hotel · Room 12C")]
        [TestCase("Dawson quad bike", "Dawson ATV")]
        [TestCase("Panel van · LW-5804", "Cargo van · LW-5804")]
        [TestCase("Millbrook off-roader · BC-8730", "Millbrook SUV · BC-8730")]
        [TestCase("Grey sedan · EG-7730", "Gray sedan · EG-7730")]
        [TestCase("Floor 3 · stair hall", "Floor 4 · stair hall")]
        [TestCase("Ground floor · Flat 0B · bathroom", "Floor 1 · Apt. 1B · bathroom")]
        [TestCase("No. 12, ground floor · cloakroom", "No. 12, first floor · powder room")]
        [TestCase("No. 12, first floor · bedroom", "No. 12, second floor · bedroom")]
        [TestCase("Corner shop", "Corner store")]
        [TestCase("Washrooms", "Restrooms")]
        public void ASavedName_IsShownInTheWordsOfToday(string saved, string shown) => Assert.AreEqual(shown, AddressWords.Shown(saved));

        [TestCase("The Greyspine")]
        [TestCase("Flatiron Hall")]
        [TestCase("180 Elm Avenue")]
        [TestCase("Hartley's pickup · HW-0451")]
        [TestCase("Sales floor")]
        [TestCase("padlock 3")]
        [TestCase("")]
        public void OtherNames_StayTheVeryStringTheyWere(string name) => Assert.AreSame(name, AddressWords.Shown(name));

        /// <summary>The words that are written on keys and what the vehicle is called must not drift apart.</summary>
        [Test]
        public void TheWordOnACarKey_IsTheNameOfTheVehicle()
        {
            foreach (string id in new[] { FleetRules.Hatchback, FleetRules.Sedan, FleetRules.Wagon, FleetRules.Suv, FleetRules.Van, FleetRules.Taxi, FleetRules.Police, FleetRules.Ambulance, FleetRules.Quad })
                Assert.AreEqual(VehicleWords.Noun(TestSupport.Content.Vehicles[id]), AddressWords.Shown(FleetRules.Word(id)), id);
        }

        [Test]
        public void TheFloorInTheNameOfARoom_IsTheOneOnTheButtonOfTheElevator()
        {
            int read = 0;
            WorldLayout l = WorldGenerator.Generate(1024, 3);
            foreach ((int x, int z) in new[] { (78, 59), (80, 60), (90, 58) })
                foreach (PropPlacement b in l.EnsureChunk(x, z).Blocks)
                {
                    PlacedPlan placed = BuildingPlans.PlaceCityBlock(b);
                    if (placed == null) continue;
                    foreach (PlanRoom r in placed.Plan.Rooms)
                    {
                        string shown = AddressWords.Shown(r.Name);
                        Assert.IsFalse(Regex.IsMatch(shown, @"\bFlat \d|[Gg]round floor"), $"{r.Name}: {shown}");
                        foreach (Match m in Regex.Matches(shown, @"\bFloor (\d+)|\b(?:Apt\.|Room|Office) (\d+)[A-Z]"))
                        {
                            read++;
                            Assert.AreEqual(AddressWords.Floor(r.Floor), m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value, $"{r.Name}: {shown}");
                        }
                    }
                }
            Assert.Greater(read, 10);
        }

        [TestCase("SUV", "an SUV")]
        [TestCase("ATV", "an ATV")]
        [TestCase("TV Remote", "a TV remote")]
        [TestCase("SWAT Coveralls", "a SWAT coveralls")]
        [TestCase("Alligator Gar", "an alligator gar")]
        [TestCase("Can Opener", "a can opener")]
        public void AWordInCapitals_KeepsThemInASentence(string name, string said) => Assert.AreEqual(said, Names.Article(name));
    }
}
