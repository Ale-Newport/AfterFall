using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    public sealed partial class GameSession
    {
        /// <summary>
        /// Works on a tree, a fallen trunk or a boulder of the woodland: the first stroke that takes something makes it a
        /// resource node, and it goes on as one. A stroke that fails (no axe, too far, too tired) leaves the world as it was.
        /// </summary>
        public OpResult HarvestGrowth(float x, float z, int slot, List<ItemAmount> gained, out ResourceNodeState node)
        {
            node = null;
            if (!WoodlandRules.TryFind(World, x, z, slot, out Woodland.Tile tile, out Plant plant)) return OpResult.Fail("missing", "Nothing to harvest.");
            node = WoodlandRules.NodeFor(World, Content, tile, plant);
            if (node == null) return OpResult.Fail("missing", "Nothing to harvest.");
            OpResult r = Harvest(node.Id, gained);
            if (r.Ok || node.Touched || node.Depleted) return r;
            World.RemoveNode(node.Id);
            node = null;
            return r;
        }
    }
}
