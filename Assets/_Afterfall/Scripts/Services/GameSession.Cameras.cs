using Afterfall.Core;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;

namespace Afterfall.Services
{
    // Cameras: a shot gives a photograph.
    public sealed partial class GameSession
    {
        /// <summary>Why the survivor cannot take a photograph with the camera in <paramref name="slot"/> now ("" if they can).</summary>
        public string CameraProblem(int slot)
        {
            if (Player.Vitals.IsDead) return DeadReason;
            ItemStack st = slot >= 0 && slot < Player.Inventory.SlotCount ? Player.Inventory.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !Content.Items.TryGet(st.ItemId, out ItemDefinition def) || def.Camera == null) return "That is not a camera.";
            if (CameraRules.ShotsLeft(def, st) > 0) return "";
            return string.IsNullOrEmpty(def.Camera.Film)
                ? $"The {Names.Common(def.Name)} is used up."
                : $"The roll is finished: load {Names.Common(Content.Items.NameOf(def.Camera.Film))}.";
        }

        /// <summary>Takes a photograph with the camera in <paramref name="slot"/>: a shot is spent and the photograph is carried.</summary>
        public OpResult TakePhoto(int slot)
        {
            string problem = CameraProblem(slot);
            if (problem.Length > 0) return OpResult.Fail("camera", problem);
            if (Now < Player.NextActionTime) return OpResult.Fail("busy", "");
            ItemDefinition def = Content.Items.Get(Player.Inventory.GetSlot(slot).ItemId);
            if (!CameraRules.Shoot(Player.Inventory, slot, def)) return OpResult.Fail("camera", "It will not take a picture.");
            GiveToPlayerOrDrop(new ItemAmount(CameraRules.Photo, 1), "photograph");
            Player.NextActionTime = Now + CameraRules.ShotSeconds;
            int left = CameraRules.ShotsLeft(def, Player.Inventory.GetSlot(slot));
            string message = $"Click: a photograph to keep. {left} shot{(left == 1 ? "" : "s")} left on the roll.";
            Events.Publish(new Notification(message, Severity.Success));
            return OpResult.Success(message);
        }
    }
}
