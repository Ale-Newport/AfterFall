using System;
using Afterfall.Core;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Construction
{
    /// <summary>
    /// Getting through a locked door without its key, louder the cruder the way: a crowbar at the frame, an axe or a sledge
    /// through the panels, or a shoulder. A forced lock is broken for good; the door still shuts, and takes a padlock.
    /// </summary>
    public static class BreakInRules
    {
        public const string CrowbarAction = "pry";

        /// <summary>A crowbar at the frame: seconds of work, how far the creaking and the final crack are heard.</summary>
        public const float PrySeconds = 6f, PryWorkNoise = 8f, PryNoise = 18f;

        /// <summary>A shoulder: chance per try, seconds between tries, stamina and noise of each, and the chance a try hurts.</summary>
        public const float ShoulderChance = 0.08f, ShoulderSeconds = 1.6f, ShoulderStamina = 10f, ShoulderNoise = 20f, ShoulderHurtChance = 0.1f;

        /// <summary>Damage a bruising try does.</summary>
        public const float ShoulderHurt = 4f;

        /// <summary>An axe or a sledge: least and most damage of a blow, and how far each is heard.</summary>
        public const float BlowLeast = 15f, BlowMost = 35f, BlowNoise = 25f;

        /// <summary>Each point of the lock bonus shortens prying by as much, down to half.</summary>
        public static float SecondsToPry(float lockBonus) => PrySeconds * (1f - Math.Max(0f, Math.Min(0.5f, lockBonus)));

        /// <summary>Why the door cannot be forced open, or "".</summary>
        public static string Problem(Structure s, BuildingDefinition def)
        {
            if (!DoorRules.IsDoor(s, def)) return "That is not a door.";
            if (DoorRules.IsPassable(s, def)) return "It is not shut.";
            if (PlankRules.Boarded(s)) return $"It is {PlankRules.Describe(s)}. Take those off first.";
            if (!s.DoorLocked) return "It is not locked.";
            return "";
        }

        /// <summary>The lock gives: the door swings open and never locks with its own lock again.</summary>
        public static void Force(Structure s)
        {
            s.LockBroken = true;
            s.DoorLocked = false;
            s.DoorOpen = true;
            s.LockId = "";
            s.Padlock = "";
            s.PadlockCode = "";
            s.Touched = true;
        }

        /// <summary>Whether a tool is heavy enough to go through a door: an axe, or a hammer of three kilograms and more.</summary>
        public static bool BreaksDoors(ItemDefinition tool) =>
            tool?.Tool != null && (tool.Tool.Can("chop") || (tool.Tool.Can("hammer") && tool.Weight >= 3f));

        /// <summary>What one blow does to a door.</summary>
        public static float BlowDamage(ItemDefinition tool) => Math.Max(BlowLeast, Math.Min(BlowMost, (tool?.Tool?.Damage ?? 0f) * 1.6f));
    }
}
