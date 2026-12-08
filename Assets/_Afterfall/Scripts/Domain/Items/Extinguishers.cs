using System;
using Afterfall.Core;

namespace Afterfall.Domain.Items
{
    /// <summary>A fire extinguisher (<see cref="ItemDefinition.Extinguisher"/>): how many bursts it holds and how far one reaches.</summary>
    public sealed class ExtinguisherStats
    {
        /// <summary>Bursts in a full one; each spends that share of its condition, and the last empties it.</summary>
        public int Bursts { get; set; } = 6;

        /// <summary>Metres in front of the survivor that a burst reaches.</summary>
        public float Range { get; set; } = 4f;
    }

    /// <summary>
    /// Fire extinguishers: a burst of powder puts out what burns in a strip in front of the survivor, as far as its range
    /// and <see cref="Width"/> either side: a campfire or stove (its fuel stays, but it must be lit again) and burning fuel
    /// from a fire device. It does nothing to smoke or a blast. A burst with nothing burning in reach is not spent.
    /// </summary>
    public static class ExtinguisherRules
    {
        /// <summary>Metres either side of the line in front of the survivor that a burst covers.</summary>
        public const float Width = 1.5f;

        public const double SpraySeconds = 1.2;
        public const float MinRange = 1f, MaxRange = 10f;
        public const string NoiseSource = "extinguisher";

        /// <summary>The hiss of a burst, heard close by.</summary>
        public const float NoiseRadius = 8f;

        /// <summary>The condition one burst spends.</summary>
        public static int WearPerBurst(ItemDefinition def) =>
            def?.Extinguisher == null || !def.HasDurability ? 1 : Math.Max(1, (int)Math.Ceiling(def.MaxDurability / (double)Math.Max(1, def.Extinguisher.Bursts)));

        /// <summary>Bursts left in the extinguisher in <paramref name="stack"/>.</summary>
        public static int BurstsLeft(ItemStack stack, ItemDefinition def)
        {
            if (stack.IsEmpty || def?.Extinguisher == null) return 0;
            if (!def.HasDurability) return def.Extinguisher.Bursts;
            return (int)Math.Ceiling(stack.Durability / (double)WearPerBurst(def));
        }

        /// <summary>Whether <paramref name="p"/> (with a footprint of <paramref name="reach"/>) is in the strip a burst covers.</summary>
        public static bool InSpray(Vec3 from, float yawDeg, float range, Vec3 p, float reach)
        {
            double r = yawDeg * Math.PI / 180.0;
            float fx = (float)Math.Sin(r), fz = (float)Math.Cos(r);
            float dx = p.X - from.X, dz = p.Z - from.Z;
            float along = dx * fx + dz * fz;
            if (along < -reach || along > range + reach) return false;
            float across = Math.Abs(dx * fz - dz * fx);
            return across <= Width + reach;
        }

        public static string Describe(ExtinguisherStats e) =>
            $"{e.Bursts} bursts of powder, each putting out a campfire, a stove or burning fuel up to {e.Range:0} m in front of you";
    }
}
