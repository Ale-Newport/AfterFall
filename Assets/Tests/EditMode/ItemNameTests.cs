using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Afterfall.Domain.Items;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What stands on the label of an item (tools/item-catalog/names.py): short, and never the same for two things.</summary>
    public class ItemNameTests
    {
        private const int Longest = 32;

        [Test]
        public void NoTwoItems_ShareAName()
        {
            AssertDistinct(TestSupport.Content.Items.All.Select(i => (i.Id, i.Name)));
        }

        [Test]
        public void NoTwoRecipes_ShareAName()
        {
            AssertDistinct(TestSupport.Content.Recipes.Values.Select(r => (r.Id, r.Name)));
        }

        [Test]
        public void EveryItemName_FitsItsLabel()
        {
            List<string> wrong = TestSupport.Content.Items.All
                .Where(i => i.Name.Length > Longest || !Regex.IsMatch(i.Name, @"^[.\p{Lu}\d]\S*( \S+)*$"))
                .Select(i => $"{i.Id}: '{i.Name}' ({i.Name.Length})").ToList();
            Assert.IsEmpty(wrong, $"names over {Longest} characters, without a capital or with stray spaces:\n" + string.Join("\n", wrong));
        }

        // Words that only file a thing by its kind when they come last: "Hatchet Bone", "Clay Jar Unfired".
        [TestCase("hatchet_bone", "Bone Hatchet")]
        [TestCase("clay_jar_unfired", "Unfired Clay Jar")]
        [TestCase("canned_corn_box", "Box of Canned Corn")]
        [TestCase("chives_bag_seed", "Bag of Chive Seeds")]
        [TestCase("belly_button_stud", "Navel Stud")]
        [TestCase("magnifying_glass", "Magnifying Glass")]
        public void ANameIsWrittenAsOnALabel_AndItsDescriptionOpensWithIt(string id, string name)
        {
            ItemDefinition item = TestSupport.Content.Items.Get(id);
            Assert.AreEqual(name, item.Name);
            StringAssert.StartsWith(name + ". ", item.Description);
        }

        private static void AssertDistinct(IEnumerable<(string Id, string Name)> named)
        {
            List<string> shared = named.GroupBy(n => n.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1)
                .Select(g => $"'{g.Key}': {string.Join(", ", g.Select(n => n.Id))}").ToList();
            Assert.IsEmpty(shared, "one name for several things:\n" + string.Join("\n", shared));
        }
    }
}
