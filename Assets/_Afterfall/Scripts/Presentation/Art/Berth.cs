using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;

namespace Afterfall.Presentation.Art
{
    /// <summary>
    /// Where somebody lies in a bed, on their back: ahead is where the feet lie, the head is the other way, and to the right is
    /// their right hand (m, degrees).
    /// </summary>
    public readonly struct Berth
    {
        /// <summary>Somebody who lies stretched out: from the soles to the hips and to the middle of the head.</summary>
        public const float ToHips = 0.915f, ToHead = 1.62f;

        /// <summary>How far from the edge of a bed somebody stands who is about to sit down on it.</summary>
        public const float StepOff = 0.25f;

        /// <summary>The way from the head to the feet, turned from the front of the bed.</summary>
        public readonly float Yaw;

        /// <summary>From the middle of the bed: how far ahead the soles come to lie, and how far to the side the sleeper does.</summary>
        public readonly float Feet, Across;

        /// <summary>How high what is lain on is above the foot of the bed, and how much higher the head is held.</summary>
        public readonly float Height, Pillow;

        /// <summary>How far a back rest is raised.</summary>
        public readonly float Recline;

        /// <summary>From the middle of the bed to the side and to the foot end.</summary>
        public readonly float HalfWidth, End;

        /// <summary>The side it is got into from: 1 right, -1 left, 0 either.</summary>
        public readonly int Side;

        /// <summary>It is got into over the foot end (a tent).</summary>
        public readonly bool ByTheFoot;

        /// <summary>It lies on the ground and slopes with it.</summary>
        public readonly bool OnGround;

        /// <summary>How far the feet are drawn up where it is too short to lie stretched out.</summary>
        public readonly float Drawn;

        /// <summary>How far ahead of the hips the edge is sat on, where the side is closed off beside them (a rail).</summary>
        public readonly float SeatAhead;

        public Berth(float yaw, float feet, float height, float halfWidth, float end, float pillow = 0f, float across = 0f, float recline = 0f, int side = 0,
            bool byTheFoot = false, bool onGround = false, float drawn = 0f, float seatAhead = 0f)
        {
            Yaw = yaw;
            Feet = feet;
            Across = across;
            Height = height;
            Pillow = pillow;
            Recline = recline;
            HalfWidth = halfWidth;
            End = end;
            Side = side;
            ByTheFoot = byTheFoot;
            OnGround = onGround;
            Drawn = drawn;
            SeatAhead = seatAhead;
        }
    }

    /// <summary>
    /// The berth of everything that is slept on. The numbers are those of the models: MeshFactory.Bed, DoubleBed, SleepingBagLaid
    /// and Tent, the item shapes of the sickbay, and the furniture of the generated buildings (PlanBuilder, PropBuilder).
    /// </summary>
    public static class Berths
    {
        /// <summary>The berth of a bed that was built, pitched, laid out or set down (<paramref name="item"/>: what was set down).</summary>
        public static Berth Of(BuildingDefinition bed, ItemDefinition item)
        {
            float x = bed.SizeX * 0.5f, z = bed.SizeZ * 0.5f;
            if (bed.Id == FurnitureRules.PlacedBed && item?.Furniture != null) return SetDown(item);
            switch (bed.Id)
            {
                // The headboard is at +X; the wool lies over the mattress up to the shoulders.
                case "bed": return new Berth(270f, 0.9f, 0.325f, z, x, 0.07f);
                // Two pillows at -Z: whoever gets in lies on their own side.
                case "bed_double": return new Berth(0f, 0.87f, 0.56f, x, z, 0.06f, 0.37f);
                case "laid_sleeping_bag": return new Berth(270f, 0.86f, 0.12f, z * 0.8f, x, 0.045f, onGround: true);
                // The door is at +X, the feet towards it.
                case "pitched_tent":
                case "pitched_hide_tent": return new Berth(90f, 0.75f, 0.02f, z * 0.6f, x, byTheFoot: true, onGround: true);
                // Open towards +Z, the tarp comes down to the ground behind.
                case "pitched_improvised_tent": return new Berth(270f, 0.87f, 0.02f, z * 0.5f, x, across: -0.08f, side: 1, onGround: true);
                default: return bed.SizeX > bed.SizeZ ? new Berth(270f, x - 0.1f, bed.SizeY, z, x) : new Berth(0f, z - 0.1f, bed.SizeY, x, z);
            }
        }

        private static Berth SetDown(ItemDefinition item)
        {
            FurnitureStats f = item.Furniture;
            float side = f.Width * 0.5f, end = f.Depth * 0.5f;
            switch (item.Art?.Shape ?? "")
            {
                // The canvas hangs a little under the top of the rails.
                case "folding_cot": return new Berth(0f, end - 0.08f, f.Height - 0.02f, side, end);
                case "gurney":
                {
                    // The body bends where the back rest does: the waist, a hand above the pad, comes to lie over the hinge.
                    float hinge = end - f.Depth * 0.3f - 0.04f;
                    return new Berth(0f, Berth.ToHips + 0.1f - (hinge - 0.08f), f.Height * 0.72f + 0.08f, side, end, recline: 35f, seatAhead: -0.2f);
                }
                case "mattress": return new Berth(0f, end - 0.08f, f.Height, side, end, onGround: true);
                default: return new Berth(0f, end - 0.08f, f.Height, side, end);
            }
        }

        /// <summary>The bare floor, for somebody who sits down where they stand and lies back.</summary>
        public static Berth Floor() => new Berth(0f, Berth.ToHips - 0.25f, 0f, 0.4f, -Berth.StepOff, byTheFoot: true, onGround: true);

        /// <summary>
        /// The bed or sofa a generated building is furnished with, by the size of its box; the middle of the floor under that is its foot.
        /// A futon that was set down is lain on like the sofas.
        /// </summary>
        public static Berth Fitted(string kind, float width, float depth)
        {
            if (kind != "sofa") return new Berth(0f, 0.86f, 0.61f, width * 0.5f, depth * 0.5f, 0.065f);
            // The settee of a cottage has its back at +Z, all others at -Z. The head comes to lie by one arm, the feet stay short of the other.
            if (width < 1.9f) return new Berth(90f, 0.98f, 0.545f, depth * 0.5f, width * 0.5f, 0.05f, 0.1f, side: 1, drawn: 0.34f);
            return new Berth(270f, 0.93f, 0.465f, depth * 0.5f, width * 0.5f, 0.05f, 0.08f, side: 1, drawn: 0.17f);
        }
    }
}
