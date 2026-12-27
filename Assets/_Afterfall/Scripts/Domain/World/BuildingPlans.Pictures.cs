using System;

namespace Afterfall.Domain.World
{
    public static partial class BuildingPlans
    {
        /// <summary>How wide a framed picture is, and how far its back stands out of the wall's face.</summary>
        public const float PictureWidth = 0.92f, PictureBack = 0.02f;

        /// <summary>
        /// The wall a picture hangs on: the one right behind it on its floor, or null. <paramref name="along"/>: the picture's
        /// middle from the wall's start; <paramref name="gap"/>: how far its back is out of the wall's face.
        /// </summary>
        public static PlanWall WallBehind(BuildingPlan p, PlanDecor d, out float along, out float gap)
        {
            double r = d.Yaw * Math.PI / 180.0;
            float facingX = (float)Math.Round(Math.Sin(r)), facingZ = (float)Math.Round(Math.Cos(r));
            foreach (PlanWall w in p.Walls)
            {
                if (w.Floor != d.Floor || w.AlongX != (facingZ != 0f)) continue;
                gap = (w.AlongX ? (d.Z - w.Z0) * facingZ : (d.X - w.X0) * facingX) - w.Thickness * 0.5f;
                along = w.AlongX ? d.X - Math.Min(w.X0, w.X1) : d.Z - Math.Min(w.Z0, w.Z1);
                if (gap > -0.05f && gap < 0.15f && along > PictureWidth * 0.5f && along < w.Length - PictureWidth * 0.5f) return w;
            }
            along = gap = 0f;
            return null;
        }

        /// <summary>Whether something <paramref name="width"/> wide on a wall reaches over one of its openings.</summary>
        public static bool OverOpening(PlanWall w, float along, float width)
        {
            foreach (PlanOpening o in w.Openings)
                if (Math.Abs(along - o.Center) < (o.Width + width) * 0.5f) return true;
            return false;
        }

        // Where the pictures go is drawn before every doorway is known to them. One that hangs across an opening is taken down once
        // the plan is whole: its place in the list stays, empty, because saves know the furniture that was taken apart by it. The
        // others are put against the wall behind them.
        private static void HangPictures(BuildingPlan p)
        {
            foreach (PlanDecor d in p.Decor)
            {
                if (d.Kind != "picture") continue;
                PlanWall w = WallBehind(p, d, out float along, out float gap);
                if (w == null) continue;
                if (OverOpening(w, along, PictureWidth)) d.Kind = PlanDecor.Nothing;
                else if (w.AlongX) d.Z += (PictureBack - gap) * Math.Sign(d.Z - w.Z0);
                else d.X += (PictureBack - gap) * Math.Sign(d.X - w.X0);
            }
        }
    }
}
