using System;

namespace Afterfall.Domain.World
{
    public static partial class BuildingPlans
    {
        /// <summary>
        /// The opening of the window behind a bay of a front (<see cref="StreetFront.Bays"/>) as the finished building has it, in
        /// metres above the ground floor. Only what the street knows counts: an inner wall that meets the front may keep a shop's
        /// window narrower than this.
        /// </summary>
        public static PlanOpening OpeningAt(StreetFront front, float bay, int interiorRevision)
        {
            // The newest coast opens the windows behind a shopfront (OpenDisplays).
            bool display = interiorRevision >= 5 && front.TallFront && bay >= front.From && bay <= front.To, tall = front.Glazed || display;
            float width = display ? DisplayAt(front, bay) : 0f;
            foreach (float door in front.Doors)
                if (Math.Abs(door - bay) <= width * 0.5f + 0.8f + 0.1f) width = 0f;
            return new PlanOpening { Kind = PlanOpeningKind.Window, Center = bay, Width = width > 0f ? width : 1.6f, Bottom = tall ? 0.6f : 0.9f, Top = tall ? 2.9f : 2.3f };
        }
    }
}
