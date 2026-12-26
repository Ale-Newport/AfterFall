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
            bool display = interiorRevision == 5 && front.TallFront && bay >= front.From && bay <= front.To, tall = front.Glazed || display;
            const float half = DisplayWidth * 0.5f;
            bool wide = display && bay - half > front.From + Ext && bay + half < front.To - Ext;
            foreach (float door in front.Doors) wide &= Math.Abs(door - bay) > half + 0.8f + 0.1f;
            return new PlanOpening { Kind = PlanOpeningKind.Window, Center = bay, Width = wide ? DisplayWidth : 1.6f, Bottom = tall ? 0.6f : 0.9f, Top = tall ? 2.9f : 2.3f };
        }
    }
}
