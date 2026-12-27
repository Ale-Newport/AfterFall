using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    // Where the outer walls of a building meet. Front and back reach its sides, and the side walls stand between them, so that the
    // ends of the front and back walls are part of the sides: they are clad as those are, and no plaster comes out there.
    internal static partial class PlanBuilder
    {
        // How much of an outer wall's thickness is masonry. The rest is the plaster of the rooms.
        private const float Masonry = 0.22f;

        /// <summary>A piece of a side wall that ends at the front or the back, carried on until <paramref name="gap"/> before the building's corner.</summary>
        private static Piece ToTheCorner(BuildingPlan p, PlanWall w, Piece pc, float gap)
        {
            if (w.AlongX) return pc;
            float start = Mathf.Min(w.Z0, w.Z1), corner = p.Depth * 0.5f, behind = corner - w.Thickness - 0.01f;
            if (start + pc.U0 < -behind) pc.U0 = Mathf.Min(pc.U0, -corner + gap - start);
            if (start + pc.U1 > behind) pc.U1 = Mathf.Max(pc.U1, corner - gap - start);
            return pc;
        }

        /// <summary>The part of a piece of the front or back that has plaster and a skirting: between the masonry of the sides.</summary>
        private static Piece BetweenTheSides(BuildingPlan p, PlanWall w, Piece pc)
        {
            if (!w.Exterior || !w.AlongX) return pc;
            float start = Mathf.Min(w.X0, w.X1), side = p.Width * 0.5f - Masonry;
            pc.U0 = Mathf.Max(pc.U0, -side - start);
            pc.U1 = Mathf.Min(pc.U1, side - start);
            return pc;
        }
    }
}
