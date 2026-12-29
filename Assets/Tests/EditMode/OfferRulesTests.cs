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
        public void SandbagsOfTheArmy_AreJustThere_AndOnesOwnCanBeMended()
        {
            GameSession s = CorpseTests.Session(5);
            Structure bags = StructureFactory.Create(s.World, s.Content.Building("sandbag_wall"), s.Player.Position, 0f, StructureState.Complete);
            s.World.AddStructure(bags);
            Assert.IsTrue(OfferRules.Structure(s, bags.Id), "one's own");
            bags.PlayerBuilt = false;
            Assert.IsFalse(OfferRules.Structure(s, bags.Id), "the army's");
            Assert.IsFalse(OfferRules.Structure(s, EntityId.None), "one that has gone");
            // Everything else the world puts down is for something.
            foreach (Structure other in s.World.Structures.Values.Where(o => !o.PlayerBuilt && o.Id != bags.Id))
                Assert.IsTrue(OfferRules.Structure(s, other.Id), other.DefId);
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
