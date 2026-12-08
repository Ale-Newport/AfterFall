using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    // Found devices: thrown ones land and go off after their fuse; set-down ones wait for the infected or a radio trigger.
    public sealed partial class GameSession
    {
        /// <summary>Lays a device item down at <paramref name="at"/> as a live device (thrown: its fuse is lit).</summary>
        private Structure SetDownDevice(string itemId, Vec3 at, bool lit)
        {
            BuildingDefinition def = Content.Building(DeviceRules.PlacedDevice);
            if (def == null) return null;
            Structure s = StructureFactory.Create(World, def, at, 0f, StructureState.Blueprint);
            s.SourceItem = itemId;
            World.AddStructure(s);
            Construction.Complete(s);
            Devices.Track(s);
            DeviceStats d = Content.Items.Get(itemId).Device;
            if (lit) s.FuseAt = Now + d.Fuse;
            Events.Publish(new BuildingPlaced(s.Id, def.Id));
            return s;
        }

        /// <summary>
        /// Sets off the remote devices within <see cref="DeviceRules.RemoteRange"/> with the radio trigger in
        /// <paramref name="slot"/>.
        /// </summary>
        public OpResult SetOffDevices(int slot)
        {
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            ItemStack st = slot >= 0 && slot < Player.Inventory.SlotCount ? Player.Inventory.GetSlot(slot) : ItemStack.Empty;
            if (st.ItemId != DeviceRules.RadioTrigger) return OpResult.Fail("no_trigger", "You need a radio trigger to set off a device from afar.");
            int n = Devices.SetOffRemote(Player.Position);
            if (n == 0) return OpResult.Fail("none", $"No device of yours within {DeviceRules.RemoteRange:0} m answers the trigger.");
            Player.NextActionTime = Now + 0.5;
            return OpResult.Success(n == 1 ? "Click: the device goes." : $"Click: {n} devices go.");
        }
    }
}
