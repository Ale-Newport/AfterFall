using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>Nothing is put down into a sack, a bed or a tent, which people walk over or through and physics does not stop.</summary>
    public sealed class PlacementSpaceTests
    {
        private WorldState _w;

        private static readonly Vec3 Here = new Vec3(100f, 20f, 100f);

        [SetUp]
        public void SetUp() => _w = TestSupport.BareWorld();

        private string InTheWay(string def, Vec3 at, float yaw = 0f, string item = null) =>
            PlacementSpace.InTheWay(_w, TestSupport.Content, TestSupport.Content.Building(def), item != null ? TestSupport.Content.Items.Get(item).Furniture : null, at, yaw);

        private Structure Furniture(string def, string item, Vec3 at)
        {
            Structure s = TestSupport.Build(_w, def, at);
            s.SourceItem = item;
            return s;
        }

        private WorldDrop Sack(Vec3 at, bool belongings = false)
        {
            var contents = new Inventory(_w.Ids.Allocate(), TestSupport.Content.Items, 4, 0f, null, "Log");
            contents.TryAdd("wood", 1);
            var d = new WorldDrop { Id = _w.Ids.Allocate(), Position = at, Contents = contents, Label = "Log", IsBelongings = belongings };
            _w.AddDrop(d);
            return d;
        }

        [Test]
        public void ASack_IsNotBuiltOver()
        {
            Sack(Here + new Vec3(0.6f, 0f, 0f));
            Assert.AreEqual("a dropped sack", InTheWay("laid_sleeping_bag", Here));
            Assert.AreEqual("a dropped sack", InTheWay("storage_crate", Here));
            Assert.AreEqual("a dropped sack", InTheWay("foundation", Here + new Vec3(0f, 0.5f, 0f)), "a platform would close over it");
            Assert.IsNull(InTheWay("storage_crate", Here - new Vec3(0.4f, 0f, 0f)), "beside it there is room");
            Assert.IsNull(InTheWay("storage_crate", Here + new Vec3(0f, 3f, 0f)), "and a floor above it");
            Sack(Here + new Vec3(10f, 0f, 0f), true);
            Assert.AreEqual("your belongings", InTheWay("campfire", Here + new Vec3(10f, 0f, 0f)));
        }

        [Test]
        public void ABed_IsNotSharedWithACrate_ButStandsCloseToOne()
        {
            Structure bed = TestSupport.Build(_w, "bed", Here);
            Assert.AreEqual(PlacementSpace.NameOf(TestSupport.Content, bed), InTheWay("storage_crate", Here + new Vec3(0.7f, 0f, 0f)));
            StringAssert.StartsWith("a", InTheWay("storage_crate", Here));
            Assert.IsNull(InTheWay("storage_crate", Here + new Vec3(1.55f, 0f, 0f)), "pushed up to its end");
            Assert.IsNotNull(InTheWay("storage_crate", Here + new Vec3(1.2f, 0f, 0.6f), 45f), "turned, a corner of the crate comes into it");
            Assert.IsNotNull(InTheWay("laid_sleeping_bag", Here + new Vec3(0f, 0f, 0.5f)));
            Assert.IsNotNull(InTheWay("campfire", Here));
        }

        [Test]
        public void WhatStandsOnTop_IsNotInTheWay()
        {
            // A bed on a platform reaches over its edge: the next platform goes under it all the same, however the heights were rounded.
            BuildingDefinition platform = TestSupport.Content.Building("foundation");
            float top = Here.Y + platform.SizeY;
            foreach (float off in new[] { -0.004f, 0f, 0.004f })
            {
                Structure bed = TestSupport.Build(_w, "bed", new Vec3(Here.X, top + off, Here.Z));
                Assert.IsNull(InTheWay("foundation", Here), "under a bed that is " + off);
                Assert.IsNull(InTheWay("storage_crate", new Vec3(Here.X, top + TestSupport.Content.Building("bed").SizeY + off, Here.Z)), "nor what goes on top of it");
                _w.RemoveStructure(bed.Id);
            }
            Sack(new Vec3(Here.X, top - 0.004f, Here.Z));
            Assert.IsNull(InTheWay("foundation", Here), "a sack that lies on it");
        }

        [Test]
        public void WhatIsPlanned_KeepsItsPlace()
        {
            var plan = StructureFactory.Create(_w, TestSupport.Content.Building("workbench"), Here, 0f, StructureState.Blueprint);
            _w.AddStructure(plan);
            Assert.AreEqual("a workbench", InTheWay("storage_crate", Here + new Vec3(0.5f, 0f, 0.3f)));
        }

        [Test]
        public void WhatWasSetDown_GoesByItsOwnName()
        {
            Furniture("placed_bed", "single_mattress", Here);
            StringAssert.Contains(Names.Common(TestSupport.Content.Items.NameOf("single_mattress")), InTheWay("placed_furniture", Here, 0f, "round_table"));
        }

        [Test]
        public void AMat_LiesUnderFurniture_AndATentHasRoomForABag()
        {
            Furniture("placed_furniture", "gym_mat", Here);
            Assert.LessOrEqual(TestSupport.Content.Items.Get("gym_mat").Furniture.Height, PlacementSpace.Flat);
            Assert.IsNull(InTheWay("placed_furniture", Here, 0f, "round_table"));
            Vec3 camp = Here + new Vec3(20f, 0f, 0f);
            TestSupport.Build(_w, "pitched_tent", camp);
            Assert.IsNull(InTheWay("laid_sleeping_bag", camp));
            Assert.IsNotNull(InTheWay("workbench", camp));
            // The other way round it is the same: the tent goes over what would find room in it, solid as a bed is or not.
            Vec3 bedside = Here + new Vec3(40f, 0f, 0f);
            TestSupport.Build(_w, "bed", bedside);
            Assert.IsNull(InTheWay("pitched_tent", bedside));
            BuildingDefinition Of(string id) => TestSupport.Content.Building(id);
            Assert.IsTrue(PlacementSpace.GoesOver(Of("pitched_tent"), Of("bed"), null));
            Assert.IsFalse(PlacementSpace.GoesOver(Of("pitched_tent"), Of("workbench"), null), "too high");
            Assert.IsFalse(PlacementSpace.GoesOver(Of("pitched_tent"), Of("foundation"), null), "a platform is stood on");
            Assert.IsFalse(PlacementSpace.GoesOver(Of("storage_crate"), Of("bed"), null), "no tent");
            Assert.IsNotNull(InTheWay("pitched_tent", camp + new Vec3(1f, 0f, 0f)));
        }

        [Test]
        public void WallsAndWhatHangsOnThem_AreNotAsked()
        {
            TestSupport.Build(_w, "bed", Here);
            Sack(Here);
            Assert.IsNull(InTheWay("wall", Here));
            Assert.IsNull(InTheWay("roof", Here + new Vec3(0f, 0.2f, 0f)));
        }

        [Test]
        public void ASack_IsCalledOne_AndNotAfterTheThingInIt()
        {
            WorldDrop sack = Sack(Here), lost = Sack(Here, true);
            Assert.AreEqual("Open sack: Log", sack.Offer);
            Assert.AreEqual("Sack: Log", sack.Title);
            Assert.AreEqual("Look through your belongings", lost.Offer);
            Assert.AreEqual("Your belongings", lost.Title);
            sack.Label = "";
            Assert.AreEqual("Open sack", sack.Offer);
            Assert.AreEqual("Sack", sack.Title);
        }

        [Test]
        public void WhereNothingMoreFits_ItIsTheSackThatIsFull()
        {
            // Its contents were made under the name of the log in them, as they are in saves from before.
            WorldDrop sack = Sack(Here), lost = Sack(Here, true);
            Inventory bag = TestSupport.NewInventory(_w);
            bag.AddUpTo("stone", 500);
            Assert.IsTrue(InventoryTransfers.TryTransfer(bag, sack.Contents, "stone", 1).Ok);
            StringAssert.StartsWith("Sack has no room for", InventoryTransfers.TryTransfer(bag, sack.Contents, "stone", bag.Count("stone")).Message);
            StringAssert.StartsWith("Lost Backpack has no room for", InventoryTransfers.TryTransfer(bag, lost.Contents, "stone", bag.Count("stone")).Message);
        }
    }
}
