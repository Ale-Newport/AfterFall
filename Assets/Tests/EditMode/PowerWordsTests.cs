using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Power;
using Afterfall.Domain.Technology;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What the panels say about a grid: the same number in both of them, and nothing twice.</summary>
    public class PowerWordsTests
    {
        private static string Plain(string text) => text.Replace('\u00A0', ' ');

        [Test]
        public void ANumberAndItsUnit_NeverPart()
        {
            Assert.AreEqual("500\u00A0W", PowerWords.Watts(500f));
            Assert.AreEqual("1.6\u00A0kW", PowerWords.Watts(1560f));
            Assert.AreEqual("grid\u00A02", PowerWords.Grid(2));
        }

        [Test]
        public void TwoLoadsThatDiffer_NeverReadTheSame()
        {
            Assert.AreEqual(("1520\u00A0W", "1540\u00A0W"), PowerWords.Both(1520f, 1540f));
            Assert.AreEqual(("1.5\u00A0kW", "1.6\u00A0kW"), PowerWords.Both(1500f, 1560f));
            Assert.AreEqual(("1.5\u00A0kW", "1.5\u00A0kW"), PowerWords.Both(1500f, 1500f));
        }

        [TestCase(1500f, 1500f, 500f, 500f, 0.0, "supply up to 1.5 kW / demand 500 W")]
        [TestCase(0f, 1500f, 1500f, 1560f, 1.0, "supply up to 1.5 kW from the battery / demand 1.6 kW, battery 1%")]
        [TestCase(1000f, 2500f, 1500f, 1500f, 50.0, "supply up to 2.5 kW with the battery / demand 1.5 kW, battery 50%")]
        [TestCase(1000f, 2500f, 600f, 600f, 50.0, "supply up to 2.5 kW / demand 600 W, battery 50%")]
        public void TheGrid_TellsWhatItCanGive_AndWhereItComesFrom(float generators, float available, float supplied, float demand, double charge, string said)
        {
            var n = new PowerNetworkInfo
            {
                Id = 1, CapacityWatts = generators, AvailableWatts = available, SuppliedWatts = supplied, DemandWatts = demand,
                StoredJoules = charge * 100.0, StorageCapacityJoules = charge > 0.0 ? 10000.0 : 0.0
            };
            Assert.AreEqual(said, Plain(PowerWords.Supply(n)));
        }

        [Test]
        public void AMachineOnAGrid_SaysOnceWhyItHasNoPower()
        {
            const string why = "No power: generator out of fuel or off";
            var node = new PowerState { NetworkId = 1, Reason = why };
            Assert.AreEqual("On grid 1", Plain(PowerWords.Standing(node, why)), "the line above has said it");
            Assert.AreEqual(why + " (grid 1)", Plain(PowerWords.Standing(node, "Idle")));
            node.Reason = "Powered";
            node.Powered = true;
            Assert.AreEqual("Power: connected and powered (grid 1)", Plain(PowerWords.Standing(node, "Working")));
            Assert.AreEqual("On grid 3", Plain(PowerWords.Standing(new PowerState { NetworkId = 3 }, "")), "a pole draws nothing");
            Assert.AreEqual("", PowerWords.Standing(new PowerState(), ""));
        }

        /// <summary>A charged battery alone carries three workshops, and a fourth is one too many: the overview and the machine give the same numbers.</summary>
        [Test]
        public void OnTheBatteryAlone_BothPanelsGiveTheSameSupply()
        {
            WorldState w = TestSupport.BareWorld();
            w.Tech.Unlocked.Add("metalworking");
            w.Tech.Unlocked.Add("electricity");
            var machines = new MachineSystem(w, TestSupport.Content, null, new TechnologyService(TestSupport.Content.Techs, w.Tech, null));
            var power = new PowerSystem(w, TestSupport.Content, null);
            Structure battery = TestSupport.Build(w, "battery_bank", new Vec3(0f, 0f, 0f));
            battery.Battery.StoredJoules = TestSupport.Content.Building("battery_bank").Battery.CapacityKJ * 500.0;
            foreach (Vec3 at in new[] { new Vec3(3f, 0f, 0f), new Vec3(-3f, 0f, 0f), new Vec3(0f, 0f, 3f), new Vec3(0f, 0f, -3f) })
            {
                Structure shop = TestSupport.Build(w, "workshop", at);
                shop.Machine.RecipeId = "gears";
                shop.Machine.Input.TryAdd("iron_ingot", 60);
            }
            for (int i = 0; i < 8; i++)
            {
                power.Tick(0.25);
                machines.Tick(0.25);
            }
            PowerNetworkInfo n = power.NetworkOf(battery.Id);
            Assert.Greater(n.UnpoweredConsumers, 0);
            Assert.AreEqual(0f, n.CapacityWatts);
            StringAssert.Contains("from the battery", PowerWords.Supply(n));
            string given = PowerWords.Both(n.AvailableWatts, n.DemandWatts).Given;
            StringAssert.Contains("supply up to " + given, PowerWords.Supply(n));
            bool told = false;
            foreach (Structure s in w.Structures.Values)
                if (s.Power != null && s.Power.Reason.StartsWith("Insufficient power")) told |= s.Power.Reason.Contains(given + " available");
            Assert.IsTrue(told, "the machine that was shed names the same supply");
        }
    }
}
