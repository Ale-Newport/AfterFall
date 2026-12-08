using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    // Fire extinguishers: a burst puts out the fires in front of the survivor.
    public sealed partial class GameSession
    {
        /// <summary>Why the survivor cannot spray the extinguisher in <paramref name="slot"/> now ("" if they can).</summary>
        public string ExtinguisherProblem(int slot)
        {
            if (Player.Vitals.IsDead) return DeadReason;
            ItemStack st = slot >= 0 && slot < Player.Inventory.SlotCount ? Player.Inventory.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !Content.Items.TryGet(st.ItemId, out ItemDefinition def) || def.Extinguisher == null) return "That is not a fire extinguisher.";
            if (ExtinguisherRules.BurstsLeft(st, def) <= 0) return "It is empty.";
            if (CountFiresInSpray(def.Extinguisher.Range) == 0) return $"Nothing is burning within {def.Extinguisher.Range:0} m in front of you.";
            return "";
        }

        /// <summary>
        /// Sprays the extinguisher in <paramref name="slot"/>: every campfire, stove and fire device burning in the strip in
        /// front of the survivor goes out (<see cref="ExtinguisherRules"/>), and a burst is spent.
        /// </summary>
        public OpResult Extinguish(int slot)
        {
            string problem = ExtinguisherProblem(slot);
            if (problem.Length > 0) return OpResult.Fail("extinguish", problem);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            ItemDefinition def = Content.Items.Get(Player.Inventory.GetSlot(slot).ItemId);
            float range = def.Extinguisher.Range;
            int heaters = 0;
            foreach (Structure s in World.StructuresNear(Player.Position, range + 6f))
            {
                if (!Burning(s) || !ExtinguisherRules.InSpray(Player.Position, Player.Yaw, range, s.Position, FootprintRadius(s))) continue;
                s.Enabled = false;
                s.Heater.Lit = false;
                s.Heater.Status = "Put out — light it again to burn";
                heaters++;
            }
            int devices = Devices.PutOutFires(Player.Position, Player.Yaw, range);
            Player.NextActionTime = Now + ExtinguisherRules.SpraySeconds;
            EmitNoise(Player.Position, ExtinguisherRules.NoiseRadius, ExtinguisherRules.NoiseSource);
            bool empty = Player.Inventory.Wear(slot, ExtinguisherRules.WearPerBurst(def));
            int n = heaters + devices;
            string what = n == 1 ? (heaters == 1 ? "the fire" : "the burning fuel") : $"{n} fires";
            string message = $"A burst of powder puts out {what}." + (empty ? $" That was the last of the {Names.Common(def.Name)}." : "");
            Events.Publish(new Notification(message, Severity.Success));
            return OpResult.Success(message);
        }

        private int CountFiresInSpray(float range)
        {
            int n = 0;
            foreach (Structure s in World.StructuresNear(Player.Position, range + 6f))
                if (Burning(s) && ExtinguisherRules.InSpray(Player.Position, Player.Yaw, range, s.Position, FootprintRadius(s))) n++;
            return n + Devices.FiresInSpray(Player.Position, Player.Yaw, range);
        }

        /// <summary>A campfire or stove that is lit or catching.</summary>
        private static bool Burning(Structure s) => s.Heater != null && s.IsComplete && s.Enabled;
    }
}
