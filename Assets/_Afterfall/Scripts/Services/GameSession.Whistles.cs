using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Survival;

namespace Afterfall.Services
{
    // Whistles: a blast the infected come to.
    public sealed partial class GameSession
    {
        /// <summary>Why the survivor cannot blow the whistle in <paramref name="slot"/> now ("" if they can).</summary>
        public string WhistleProblem(int slot)
        {
            if (Player.Vitals.IsDead) return DeadReason;
            ItemStack st = slot >= 0 && slot < Player.Inventory.SlotCount ? Player.Inventory.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !Content.Items.TryGet(st.ItemId, out ItemDefinition def) || def.Whistle == null) return "That is not a whistle.";
            if (Player.Vitals.Stamina < WhistleRules.BlowStamina) return "Too out of breath to blow it.";
            return "";
        }

        /// <summary>
        /// Blows the whistle in <paramref name="slot"/>: a noise at the survivor that the infected within its radius come to
        /// look at (<see cref="WhistleRules"/>).
        /// </summary>
        public OpResult BlowWhistle(int slot)
        {
            string problem = WhistleProblem(slot);
            if (problem.Length > 0) return OpResult.Fail("whistle", problem);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            ItemDefinition def = Content.Items.Get(Player.Inventory.GetSlot(slot).ItemId);
            SurvivalRules.TrySpendStamina(Player.Vitals, WhistleRules.BlowStamina);
            Player.NextActionTime = Now + WhistleRules.BlowSeconds;
            EmitNoise(Player.Position, def.Whistle.Radius, WhistleRules.NoiseSource);
            string what = def.Whistle.Voice ? $"You shout through the {Names.Common(def.Name)}" : $"A shrill blast on the {Names.Common(def.Name)}";
            string message = $"{what}: the infected within about {def.Whistle.Radius:0} m will come to look. Get away before they arrive.";
            Events.Publish(new Notification(message, Severity.Warning));
            return OpResult.Success(message);
        }
    }
}
