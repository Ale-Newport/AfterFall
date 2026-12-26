using System.Collections.Generic;
using System.Text.RegularExpressions;
using Afterfall.Core;
using Afterfall.Domain.Audio;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Domain.Weather;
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
        }
    }
}
