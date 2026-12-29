using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    public static partial class BuildingPlans
    {
        /// <summary>How wide a framed picture is, and how far its back stands out of the wall's face.</summary>
        public const float PictureWidth = 0.92f, PictureBack = 0.02f;

        // Where the pictures go is drawn before every doorway and most of the furniture is known to them. One that hangs over anything
        // else is taken down once the plan is whole (the one that was hung first stays): its place in the list stays, empty, because
        // saves know the furniture that was taken apart by it. The others are put against the wall behind them and never moved along it.
        private static void HangPictures(BuildingPlan p)
        {
            var floors = new List<WallPatch>[p.Floors];
            // Coats, hung before the doorways of the ground floor were cut.
            foreach (PlanDecor d in p.Decor)
                if (d.Kind == "coat_rack" && WallSpace.InAnOpening(p, d, 0.9f)) d.Kind = PlanDecor.Nothing;
            foreach (PlanDecor d in p.Decor)
            {
                if (d.Kind != "picture" || !WallSpace.Picture(p, d, out WallPatch patch, out float gap)) continue;
                if (floors[d.Floor] == null)
                {
                    floors[d.Floor] = WallSpace.Standing(p, d.Floor);
                    WallSpace.Prints(p, d.Floor, floors[d.Floor]);
                }
                bool taken = false;
                foreach (WallPatch other in floors[d.Floor]) taken |= other.Meets(patch, WallSpace.Gap);
                if (taken)
                {
                    d.Kind = PlanDecor.Nothing;
                    continue;
                }
                floors[d.Floor].Add(patch);
                PlanWall w = patch.Wall;
                if (w.AlongX) d.Z += (PictureBack - gap) * patch.Face;
                else d.X += (PictureBack - gap) * patch.Face;
            }
        }
    }
}
