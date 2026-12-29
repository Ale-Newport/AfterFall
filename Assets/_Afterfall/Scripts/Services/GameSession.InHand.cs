using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Farming;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    // What the hands are seen working with, whatever is picked on the hotbar: the id of a thing in the backpack (or, for a
    // vehicle's parts, within reach), "" for bare hands. Ask before the command that uses the thing up. The jobs of a held key
    // have theirs in InHandFor (GameSession.HeldWork.cs).
    public sealed partial class GameSession
    {
        /// <summary>What mends a door or a wall, or drives a marker into a grave.</summary>
        public string InHandToHammer() => ToolFor("hammer");

        /// <summary>What a blueprint is built with: the tool that breaks its ground, else a hammer.</summary>
        public string InHandToBuild(BuildingDefinition def)
        {
            if (def == null || !def.NeedsTool) return InHandToHammer();
            int slot = PlacementRules.ToolSlot(def, Player.Inventory);
            return slot < 0 ? "" : Player.Inventory.GetSlot(slot).ItemId;
        }

        /// <summary>What E does to a plot is done with: the seed that is sown, the scythe a crop is cut with, or the water.</summary>
        public string InHandAtPlot(Structure plot)
        {
            if (plot?.Crop == null) return "";
            if (!plot.Crop.Planted) return Farming.SeedToPlant(plot, Player.Inventory);
            if (!plot.Crop.Ready) return "water_bottle";
            CropPlan plan = Farming.PlanOf(plot);
            int scythe = plan.Valid && plan.Reap ? Farming.ReapingTool(Player.Inventory) : -1;
            return scythe < 0 ? "" : Player.Inventory.GetSlot(scythe).ItemId;
        }

        /// <summary>What a ringing alarm is silenced with: a screwdriver, else what beats it off the wall.</summary>
        public string InHandAtAlarm()
        {
            string screwdriver = ToolFor(AlarmRules.ScrewAction);
            return screwdriver.Length > 0 ? screwdriver : ToolFor(AlarmRules.SmashActions);
        }

        /// <summary>What a running tap is used with: the vessel that is filled, or bare hands to drink and wash.</summary>
        public string InHandAtTap(Vec3 tap)
        {
            if (UseOfTap(tap) != TapUse.Fill) return "";
            return Player.Inventory.Available("empty_bottle") > 0 ? "empty_bottle" : Player.Inventory.GetSlot(VesselForTap()).ItemId;
        }

        /// <summary>
        /// What a vehicle part goes on with: the last of the tools it names (a jack is named before the wrench, and stands under
        /// the car), or the part itself when it needs none.
        /// </summary>
        public string InHandToFit(ItemDefinition part)
        {
            string[] tools = part?.VehicleFit?.Tools;
            string tool = tools == null || tools.Length == 0 ? "" : ToolWithin(tools[tools.Length - 1]);
            return tool.Length > 0 ? tool : part?.Id ?? "";
        }

        /// <summary>What one of a vehicle's own parts is mended with: a hammer, or for its battery the one that is swapped in.</summary>
        public string InHandToMend(VehicleComponent component)
        {
            if (component != VehicleComponent.Battery) return InHandToHammer();
            int fresh = RadioRules.FullestCarBattery(Player.Inventory);
            return fresh < 0 ? "" : Player.Inventory.GetSlot(fresh).ItemId;
        }

        /// <summary>The foot pump for soft tyres, and the chain a vehicle is hitched with.</summary>
        public string InHandToPumpTyres() => ToolWithin(VehicleFitRules.InflateAction);

        public string InHandToTow() => ToolFor(TowRules.Action);

        private string ToolWithin(string actions) => ToolActions.Find(actions, ToolSources()).ItemId;
    }
}
