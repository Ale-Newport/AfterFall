using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>What the survivor is at, as far as it matters to R.</summary>
    public enum KeyTarget { Nothing, Window, Body, Door, Sink, Vehicle, Animal, Other }

    /// <summary>What a press of R does.</summary>
    public enum RotateUse { Nothing, Reload, Curtain, Drag, LetGo, Lock, Tap, Inspect, Shear }

    /// <summary>What holding X (take apart, force, take planks off) or F (board up, burn) does to the thing aimed at.</summary>
    public enum HeldJob { None, Fitting, Furniture, Unboard, Padlock, Pry, Shoulder, Board, Bury, Burn, BoardWindow, UnboardWindow, ClearWindow, ShutWindow, SmashWindow }

    /// <summary>
    /// What a key is for when several things answer to it. The key and the prompt both ask here, so the one never does what the
    /// other does not say (docs/CONTROLS.md, "When several things are near").
    /// </summary>
    public static class KeyRules
    {
        /// <summary>
        /// What R does at <paramref name="at"/>. A firearm that takes rounds now or is jammed (<paramref name="loads"/>) comes before
        /// everything else: in a fight nobody chooses what they stand next to. A body in tow is let go of; a door, a sink, a vehicle
        /// and an animal have their own use for the key; curtains and bodies only with no firearm in hand (<paramref name="armed"/>).
        /// </summary>
        public static RotateUse Rotate(KeyTarget at, bool armed, bool loads, bool towing)
        {
            if (loads) return RotateUse.Reload;
            if (towing) return RotateUse.LetGo;
            switch (at)
            {
                case KeyTarget.Door: return RotateUse.Lock;
                case KeyTarget.Sink: return RotateUse.Tap;
                case KeyTarget.Vehicle: return RotateUse.Inspect;
                case KeyTarget.Animal: return RotateUse.Shear;
                case KeyTarget.Window: return armed ? RotateUse.Reload : RotateUse.Curtain;
                case KeyTarget.Body: return armed ? RotateUse.Reload : RotateUse.Drag;
                // With nothing to load it says why.
                default: return armed ? RotateUse.Reload : RotateUse.Nothing;
            }
        }

        /// <summary>What a thing says of itself, with R as it is meant now: loading takes the place of what the thing would do, and a firearm that takes nothing leaves the key out.</summary>
        public static string Told(string prompt, RotateUse turn, bool loads, bool jammed) =>
            turn != RotateUse.Reload ? prompt : PromptText.Instead(prompt, "R", !loads ? null : jammed ? "Clear the jam" : "Reload");

        /// <summary>The prompt with a body in tow: the door ahead, if there is one (<paramref name="door"/> is what it says), opens; nothing else can be done to it.</summary>
        public static string InTow(string door, bool loads, bool jammed)
        {
            string turn = !loads ? "[R] Let go of the body" : jammed ? "[R] Let go and clear the jam" : "[R] Let go and reload";
            return string.IsNullOrEmpty(door) ? turn : PromptText.First(door) + " · " + turn;
        }

        /// <summary>The attack button strikes with what is in the hands: with an extinguisher it sprays, with a camera it takes a picture, a stone or a bomb it throws.</summary>
        public static bool Strikes(ItemDefinition held) => held == null || (held.Extinguisher == null && held.Camera == null && !GameSession.IsThrowable(held));

        /// <summary>
        /// What is offered against the infected in front, or null. While the survivor aims (<paramref name="aiming"/>) nobody is taken
        /// down; and one on the ground is only finished with the attack button when that does nothing else with what is held.
        /// </summary>
        public static string AtFoe(bool unaware, bool down, ItemDefinition held, bool loaded, bool aiming)
        {
            if (unaware) return aiming ? null : "[LMB] Take down";
            if (!down) return null;
            bool shoots = held?.Firearm != null && (loaded || aiming);
            return shoots || !Strikes(held) ? "[V] Stomp on it" : "[LMB] Finish";
        }

        /// <summary>What X, or F (<paramref name="up"/>), does at a finished door; <paramref name="key"/> is whether the survivor can unlock it.</summary>
        public static HeldJob AtDoor(Structure s, BuildingDefinition def, bool up, bool key, bool crowbar)
        {
            bool passable = DoorRules.IsPassable(s, def);
            if (up) return passable ? HeldJob.None : HeldJob.Board;
            if (PlankRules.Boarded(s)) return HeldJob.Unboard;
            // Nobody breaks a lock they have the key to.
            if (s.PlayerBuilt || !s.DoorLocked || passable || key) return HeldJob.None;
            if (LockRules.Padlocked(s)) return HeldJob.Padlock;
            return crowbar ? HeldJob.Pry : HeldJob.Shoulder;
        }

        /// <summary>What X, or F (<paramref name="up"/>), does at a window whose shutter is up; <paramref name="s"/> is null for one nobody has touched.</summary>
        public static HeldJob AtWindow(WindowState s, bool up)
        {
            if (up) return WindowRules.Open(s) ? HeldJob.None : HeldJob.BoardWindow;
            if (WindowRules.Planks(s) > 0) return HeldJob.UnboardWindow;
            if (WindowRules.Splinters(s)) return HeldJob.ClearWindow;
            if (WindowRules.Broken(s)) return HeldJob.None;
            return WindowRules.Open(s) ? HeldJob.ShutWindow : HeldJob.SmashWindow;
        }
    }
}
