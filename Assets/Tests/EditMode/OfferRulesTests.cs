using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>What has nothing left to offer is not brought up because it is near.</summary>
    public class OfferRulesTests
    {
        [Test]
        public void AFelledTree_OrAnEmptyPile_OffersNothing()
        {
            GameSession s = CorpseTests.Session(5);
            ResourceNodeState tree = s.World.ResourceNodes.Values.First(n => n.DefId.StartsWith("tree_") && !n.Depleted);
            Assert.IsTrue(OfferRules.Node(s, tree.Id));
            tree.RemainingHarvests = 0;
            tree.Depleted = true;
            Assert.IsFalse(OfferRules.Node(s, tree.Id), "a stump");
            Assert.IsFalse(OfferRules.Node(s, EntityId.None), "one that has gone");
        }

        [Test]
        public void APump_IsWorthLookingFor_WhileItsTankHoldsFuel()
        {
            GameSession s = CorpseTests.Session(5);
            ResourceNodeState pump = s.World.ResourceNodes.Values.First(n => n.DefId == FuelRules.PumpNode);
            Assert.IsTrue(OfferRules.Node(s, pump.Id));
            pump.FuelLitres = 0f;
            Assert.IsFalse(OfferRules.Node(s, pump.Id), "dry");
        }

        [Test]
        public void ABodyOnFire_IsLeftToBurn()
        {
            GameSession s = CorpseTests.Session(5);
            CorpseState body = CorpseTests.Body(s, 1.5f);
            Assert.IsTrue(OfferRules.Body(s.World, body.Id));
            body.FireLeft = CorpseRules.BurnSeconds;
            Assert.IsFalse(OfferRules.Body(s.World, body.Id));
        }

        [Test]
        public void AGrave_OffersItsMarkerOnce()
        {
            Assert.IsTrue(OfferRules.Grave(GraveKind.Mound));
            Assert.IsFalse(OfferRules.Grave(GraveKind.Marked));
            Assert.IsFalse(OfferRules.Grave(GraveKind.Ashes));
        }

        [Test]
        public void SandbagsOfTheArmy_AreJustThere_AndOnesOwnAreMendedOnceTheyAreDamaged()
        {
            GameSession s = CorpseTests.Session(5);
            Structure bags = StructureFactory.Create(s.World, s.Content.Building("sandbag_wall"), s.Player.Position, 0f, StructureState.Complete);
            s.World.AddStructure(bags);
            Assert.IsFalse(OfferRules.Structure(s, bags.Id), "one's own could only be taken down, and has to be looked at for that");
            bags.Health *= 0.5f;
            Assert.IsTrue(OfferRules.Structure(s, bags.Id), "one's own, damaged");
            bags.PlayerBuilt = false;
            Assert.IsFalse(OfferRules.Structure(s, bags.Id), "the army's");
            Assert.IsFalse(OfferRules.Structure(s, EntityId.None), "one that has gone");
            // Everything else the world puts down is for something.
            foreach (Structure other in s.World.Structures.Values.Where(o => !o.PlayerBuilt && o.Id != bags.Id))
                Assert.IsTrue(OfferRules.Structure(s, other.Id), other.DefId);
        }

        [Test]
        public void WhatIsUsed_IsOfferedBesideOne_AndWhatIsOnlyTakenDownIsNot()
        {
            GameSession s = CorpseTests.Session(5);
            bool Offered(string def, string item = null)
            {
                Structure it = StructureFactory.Create(s.World, s.Content.Building(def), s.Player.Position, 0f, StructureState.Complete);
                if (item != null) it.SourceItem = item;
                StructureFactory.InitializeComponents(s.World, s.Content, it);
                s.World.AddStructure(it);
                return OfferRules.Structure(s, it.Id);
            }
            foreach (string used in new[] { "furnace", "storage_crate", "workbench", "campfire", "bed", "laid_sleeping_bag", "pitched_tent", "tilled_plot", "lamp", "generator", "battery_bank", s.Content.Buildings.Values.First(b => b.IsDoor).Id, "quern", "fireplace" })
                Assert.IsTrue(Offered(used), used);
            Assert.IsTrue(Offered("placed_bed", "folding_cot"));
            Assert.IsTrue(Offered("placed_furniture", "round_table"), "things are made at a table");
            foreach (string stands in new[] { "wall", "foundation", "roof", "barricade", "power_pole", "lightning_rod", "placed_feeder" }) Assert.IsFalse(Offered(stands), stands);
            Structure plan = StructureFactory.Create(s.World, s.Content.Building("wall"), s.Player.Position, 0f, StructureState.Blueprint);
            s.World.AddStructure(plan);
            Assert.IsTrue(OfferRules.Structure(s, plan.Id), "a plan is built on");
        }

        [Test]
        public void TheDeadOfTheSettlement_AreNotSpokenTo()
        {
            GameSession s = CorpseTests.Session(5);
            ColonistState someone = s.World.Colonists.Values.First();
            Assert.IsTrue(OfferRules.Colonist(s.World, someone.Id));
            s.Colony.Down(someone, "injuries");
            Assert.IsFalse(OfferRules.Colonist(s.World, someone.Id));
        }
    }
}
