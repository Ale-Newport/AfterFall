using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>What is fitted to the wall over a piece of furniture. It has no entry of its own in the plan: it comes with the piece.</summary>
    public enum WallFitting
    {
        None,

        /// <summary>Cupboards over a kitchen's base units.</summary>
        Cupboard,

        /// <summary>Tiles, hood and flue over a stove.</summary>
        Hood,

        /// <summary>Mirror and light over a wash basin.</summary>
        Mirror,

        /// <summary>A rail with a towel over a toilet.</summary>
        TowelRail,

        /// <summary>Two or three small framed prints over a sofa, two over a double bed.</summary>
        Prints
    }

    /// <summary>A rectangle on one face of a wall and what has it.</summary>
    public readonly struct WallPatch
    {
        public readonly PlanWall Wall;

        /// <summary>1 on the side where the plan's X or Z grows away from the wall, -1 on the other.</summary>
        public readonly int Face;

        /// <summary>Metres along the wall from its start, and above the floor.</summary>
        public readonly float From, To, Bottom, Top;

        public readonly string What;

        /// <summary>It is fixed to the wall. Everything else is an opening, another wall or furniture before it.</summary>
        public readonly bool Hangs;

        public WallPatch(PlanWall wall, int face, float middle, float width, float bottom, float top, string what, bool hangs = false)
        {
            Wall = wall;
            Face = face;
            From = middle - width * 0.5f;
            To = middle + width * 0.5f;
            Bottom = bottom;
            Top = top;
            What = what;
            Hangs = hangs;
        }

        /// <summary>Whether the two overlap, or come closer than <paramref name="beside"/> sideways.</summary>
        public bool Meets(WallPatch o, float beside = 0f) =>
            Wall == o.Wall && Face == o.Face && From < o.To + beside && To > o.From - beside && Bottom < o.Top && Top > o.Bottom;

        /// <summary>Whether both are the same thing, listed twice.</summary>
        public bool Same(WallPatch o) => Wall == o.Wall && Face == o.Face && From == o.From && To == o.To && What == o.What;

        public override string ToString() => $"{What} on floor {Wall.Floor}, {(From + To) * 0.5f:0.00} m along the wall from ({Math.Min(Wall.X0, Wall.X1):0.0}, {Math.Min(Wall.Z0, Wall.Z1):0.0})";
    }

    /// <summary>
    /// Which stretches of a floor's walls are taken: by doors and windows with their casings and curtains, by walls that meet them, by furniture
    /// that stands before them and by what already hangs there. Whoever hangs something asks here, so that nothing hangs over anything else.
    /// </summary>
    public static class WallSpace
    {
        /// <summary>How far a picture keeps from what is beside it, the curtains of a window included. Over and under something it may hang close.</summary>
        public const float Gap = 0.08f;

        // Around every opening, and what may touch it.
        private const float Casing = 0.07f;

        // Furniture farther than this from a wall leaves what hangs there to be seen.
        private const float Before = 0.4f;

        /// <summary>
        /// The wall right behind something and the face it is on, or null. <paramref name="along"/>: its middle from the wall's start;
        /// <paramref name="gap"/>: how far its middle is out of the wall's face.
        /// </summary>
        public static PlanWall Behind(BuildingPlan p, int floor, float x, float z, float yaw, float least, float most, float width, out int face, out float along, out float gap)
        {
            double r = yaw * Math.PI / 180.0;
            float facingX = (float)Math.Round(Math.Sin(r)), facingZ = (float)Math.Round(Math.Cos(r));
            foreach (PlanWall w in p.Walls)
            {
                if (w.Floor != floor || w.AlongX != (facingZ != 0f)) continue;
                gap = (w.AlongX ? (z - w.Z0) * facingZ : (x - w.X0) * facingX) - w.Thickness * 0.5f;
                along = w.AlongX ? x - Math.Min(w.X0, w.X1) : z - Math.Min(w.Z0, w.Z1);
                face = (w.AlongX ? facingZ : facingX) > 0f ? 1 : -1;
                if (gap > least && gap < most && along > width * 0.5f && along < w.Length - width * 0.5f) return w;
            }
            face = 0;
            along = gap = 0f;
            return null;
        }

        /// <summary>
        /// How far the middle of what is fixed to a wall stands out of its face; false for everything else. With room behind it, the back is a
        /// black crevice; a hand's breadth deeper, it is lost in the wall.
        /// </summary>
        public static bool Fixed(string kind, out float off)
        {
            switch (kind)
            {
                case "picture":
                case "whiteboard": off = 0.02f; return true;
                case "directory":
                case "notice":
                case "pigeonholes": off = 0.005f; return true;
                case "lift":
                case "coat_rack": off = 0f; return true;
                default: off = 0f; return false;
            }
        }

        /// <summary>Puts what is fixed to a wall against the one behind it. Nothing else is moved.</summary>
        public static void Against(BuildingPlan p, PlanDecor d)
        {
            if (!Fixed(d.Kind, out float off)) return;
            PlanWall w = Behind(p, d.Floor, d.X, d.Z, d.Yaw, -0.1f, 0.2f, 0f, out int face, out _, out _);
            if (w == null) return;
            float at = (w.Thickness * 0.5f + off) * face;
            if (w.AlongX) d.Z = w.Z0 + at;
            else d.X = w.X0 + at;
        }

        // ------------------------------------------------------------------ what comes with furniture

        /// <summary>
        /// What is fitted to the wall over a piece of furniture and where, <see cref="WallFitting.None"/> where the wall is taken.
        /// <paramref name="taken"/>: what <see cref="Standing"/> lists for the floor, with or without its <see cref="Prints"/> (only prints ask);
        /// <paramref name="gap"/>: from the middle of the piece to the wall's face.
        /// </summary>
        public static WallFitting Over(BuildingPlan p, string kind, string loot, int floor, float x, float z, float yaw, List<WallPatch> taken, out WallPatch patch, out float gap)
        {
            patch = default;
            gap = 0f;
            WallFitting fitting = kind == "kitchen" ? WallFitting.Cupboard : !p.DomesticRevision ? WallFitting.None : kind == "loot_cabinet" ? WallFitting.Cupboard : kind == "loot_sink" && loot == "bathroom" ? WallFitting.Mirror :
                !p.Hillside ? WallFitting.None : kind == "stove" ? WallFitting.Hood : kind == "toilet" ? WallFitting.TowelRail : kind == "bed_double" || kind == "sofa" ? WallFitting.Prints : WallFitting.None;
            if (fitting == WallFitting.None) return fitting;
            float half, depth, width, bottom, top;
            switch (fitting)
            {
                case WallFitting.Cupboard when kind == "kitchen": (half, depth, width, bottom, top) = (0.9f, 0.22f, 1.8f, 1.4f, 2.1f); break;
                case WallFitting.Cupboard:
                    PlanRoom room = p.RoomAt(floor, x, z);
                    if (room == null || !(room.Function.Contains("kitchen") || room.Function == "utility")) return WallFitting.None;
                    (half, depth, width, bottom, top) = (0.5f, 0.265f, 0.99f, 1.515f, 2.245f);
                    break;
                case WallFitting.Hood: (half, depth, width, bottom, top) = (0.3f, 0.3f, 0.6f, 1.02f, p.FloorHeight - p.SlabThickness); break;
                case WallFitting.Mirror: (half, depth, width, bottom, top) = (0.33f, 0.225f, 0.645f, 1.17f, 1.975f); break;
                case WallFitting.TowelRail: (half, depth, width, bottom, top) = (0.27f, 0.3f, 0.49f, 0.97f, 1.56f); break;
                default:
                    // As wide as three of them over a sofa.
                    if (kind == "sofa") (half, depth, width) = (0.91f, 0.4f, 1.68f);
                    else (half, depth, width) = (0.75f, 1.05f, 1.1f);
                    (bottom, top) = (1.4f, 2.23f);
                    break;
            }
            // A public kitchen stands farther out than one at home.
            PlanWall w = Behind(p, floor, x, z, yaw, depth - 0.04f, depth + (kind == "kitchen" ? 0.46f : 0.26f), 2f * half, out int face, out float along, out gap);
            if (w == null) return WallFitting.None;
            foreach (PlanOpening o in w.Openings)
                if (Math.Abs(along - o.Center) < o.Width * 0.5f + half + (fitting == WallFitting.Cupboard ? 0.08f : 0.14f)) return WallFitting.None;
            patch = new WallPatch(w, face, along, width, bottom, top, fitting.ToString().ToLowerInvariant() + " over a " + kind, true);
            if (fitting != WallFitting.Prints) return fitting;
            // The others come with a kitchen or a bath, whose furniture is laid out for them; prints hang where the wall is free.
            foreach (WallPatch t in taken)
                if (t.Meets(patch, Gap) && !t.Same(patch)) return WallFitting.None;
            return fitting;
        }

        // ------------------------------------------------------------------ what is there

        /// <summary>
        /// Everything but the pictures and the prints: door and window openings on both faces, walls that meet a face, flights of stairs,
        /// furniture close before it with what is fitted over it, and what the plan itself hangs there.
        /// </summary>
        public static List<WallPatch> Standing(BuildingPlan p, int floor)
        {
            var taken = new List<WallPatch>();
            List<PlanWall> walls = p.Walls.FindAll(w => w.Floor == floor);
            foreach (PlanWall w in walls)
            {
                foreach (PlanOpening o in w.Openings)
                    for (int face = -1; face <= 1; face += 2)
                    {
                        bool door = o.Kind == PlanOpeningKind.Door;
                        taken.Add(new WallPatch(w, face, o.Center, o.Width + 2f * Casing, door ? 0f : o.Bottom - Casing, o.Top + Casing, door ? "a doorway" : "a window"));
                    }
                float hx = w.AlongX ? w.Length * 0.5f : w.Thickness * 0.5f, hz = w.AlongX ? w.Thickness * 0.5f : w.Length * 0.5f;
                Block(walls, taken, (w.X0 + w.X1) * 0.5f, (w.Z0 + w.Z1) * 0.5f, hx, hz, 0f, p.FloorHeight, "a wall", 0.05f, w);
            }
            foreach (PlanStair s in p.Stairs)
            {
                if (s.FromFloor != floor) continue;
                // The foot of a flight is below everything that hangs, and its head above.
                Block(walls, taken, (s.X0 + s.X1) * 0.5f, (s.ZStart + s.ZEnd) * 0.5f, Math.Abs(s.X1 - s.X0) * 0.5f, Math.Abs(s.ZEnd - s.ZStart) * 0.22f, 0f, p.FloorHeight, "a flight of stairs", 0.1f);
            }
            foreach (PlanFixture f in p.Fixtures)
            {
                if (f.Floor != floor || f.DefId.StartsWith("door", StringComparison.Ordinal)) continue;
                var (width, depth) = FurnitureBox.Dimensions(f.DefId);
                Stands(walls, taken, f.X, f.Z, f.Yaw, width, depth, 0f, FurnitureBox.Height(f.DefId), f.DefId);
                Fitted(p, taken, f.DefId, f.LootTable, floor, f.X, f.Z, f.Yaw);
            }
            foreach (PlanDecor d in p.Decor)
            {
                if (d.Floor != floor) continue;
                Fitted(p, taken, d.Kind, "", floor, d.X, d.Z, d.Yaw);
                switch (d.Kind)
                {
                    case "whiteboard": Hang(p, taken, d, 2f, 0.91f, 2.05f); break;
                    case "notice": Hang(p, taken, d, 1.44f, 1.2f, 2.1f); break;
                    case "directory": Hang(p, taken, d, d.Variant == 2 ? 0.72f : 1.28f, 1.1f, 2.2f); break;
                    case "pigeonholes": Hang(p, taken, d, 1.93f, 1.31f, 2.13f); break;
                    case "coat_rack": Hang(p, taken, d, 0.9f, 0.82f, 1.78f); break;
                    case "lift": Hang(p, taken, d, 1.82f, 0f, 2.37f, false); break;
                    case "lamp": Stands(walls, taken, d.X, d.Z, d.Yaw, 0.42f, 0.42f, 0f, 1.7f, "a lamp"); break;
                    case "tv": Stands(walls, taken, d.X, d.Z, d.Yaw, 1.4f, 0.4f, 0f, 1.18f, "a television"); break;
                    default:
                        if (d.TryBody(out Vec3 size)) Stands(walls, taken, d.X, d.Z, d.Yaw, size.X, size.Z, 0f, size.Y, "a " + d.Kind);
                        break;
                }
            }
            return taken;
        }

        /// <summary>The prints over the sofas and beds of a floor, after <see cref="Standing"/> has been listed.</summary>
        public static void Prints(BuildingPlan p, int floor, List<WallPatch> taken)
        {
            if (!p.Hillside) return;
            foreach (PlanFixture f in p.Fixtures)
                if (f.Floor == floor && f.DefId == "bed_double" && Over(p, f.DefId, "", floor, f.X, f.Z, f.Yaw, taken, out WallPatch over, out _) == WallFitting.Prints) taken.Add(over);
            foreach (PlanDecor d in p.Decor)
                if (d.Floor == floor && d.Kind == "sofa" && Over(p, d.Kind, "", floor, d.X, d.Z, d.Yaw, taken, out WallPatch over, out _) == WallFitting.Prints) taken.Add(over);
        }

        /// <summary>The stretch of wall a picture covers, if it hangs on one.</summary>
        public static bool Picture(BuildingPlan p, PlanDecor d, out WallPatch patch)
        {
            PlanWall w = Behind(p, d.Floor, d.X, d.Z, d.Yaw, -0.1f, 0.2f, BuildingPlans.PictureWidth, out int face, out float along, out _);
            patch = w == null ? default : new WallPatch(w, face, along, BuildingPlans.PictureWidth, 1.2f, 1.9f, "a picture", true);
            return w != null;
        }

        /// <summary>Whether something <paramref name="width"/> wide on a wall reaches into a doorway or a window.</summary>
        public static bool InAnOpening(BuildingPlan p, PlanDecor d, float width)
        {
            PlanWall w = Behind(p, d.Floor, d.X, d.Z, d.Yaw, -0.1f, Before, 0f, out _, out float along, out _);
            if (w == null) return false;
            foreach (PlanOpening o in w.Openings)
                if (Math.Abs(along - o.Center) < (o.Width + width) * 0.5f) return true;
            return false;
        }

        /// <summary>Everything that hangs over something else on the walls of a building, or not on its wall, as sentences.</summary>
        public static List<string> Clashes(BuildingPlan p)
        {
            var found = new List<string>();
            foreach (PlanDecor d in p.Decor)
            {
                if (!Fixed(d.Kind, out float off)) continue;
                float width = d.Kind == "picture" ? BuildingPlans.PictureWidth : 0f;
                if (Behind(p, d.Floor, d.X, d.Z, d.Yaw, off - 0.004f, off + 0.004f, width, out _, out _, out _) == null) found.Add($"a {d.Kind} on floor {d.Floor} at ({d.X:0.0}, {d.Z:0.0}) hangs on no wall");
            }
            for (int floor = 0; floor < p.Floors; floor++)
            {
                List<WallPatch> all = Standing(p, floor);
                Prints(p, floor, all);
                foreach (PlanDecor d in p.Decor)
                    if (d.Floor == floor && d.Kind == "picture" && Picture(p, d, out WallPatch picture)) all.Add(picture);
                for (int i = 0; i < all.Count; i++)
                    for (int j = i + 1; j < all.Count; j++)
                        if ((all[i].Hangs || all[j].Hangs) && all[i].Meets(all[j], -Casing)) found.Add((all[i].Hangs ? all[i] : all[j]) + " hangs over " + (all[i].Hangs ? all[j] : all[i]).What);
            }
            return found;
        }

        private static void Fitted(BuildingPlan p, List<WallPatch> taken, string kind, string loot, int floor, float x, float z, float yaw)
        {
            if (kind != "bed_double" && kind != "sofa" && Over(p, kind, loot, floor, x, z, yaw, taken, out WallPatch over, out _) != WallFitting.None) taken.Add(over);
        }

        private static void Hang(BuildingPlan p, List<WallPatch> taken, PlanDecor d, float width, float bottom, float top, bool hangs = true)
        {
            PlanWall w = Behind(p, d.Floor, d.X, d.Z, d.Yaw, -0.1f, Before, 0f, out int face, out float along, out _);
            if (w != null) taken.Add(new WallPatch(w, face, along, width, bottom, top, "a " + d.Kind, hangs));
        }

        private static void Stands(List<PlanWall> walls, List<WallPatch> taken, float x, float z, float yaw, float width, float depth, float bottom, float top, string what)
        {
            double r = yaw * Math.PI / 180.0;
            float c = (float)Math.Abs(Math.Cos(r)), s = (float)Math.Abs(Math.Sin(r));
            Block(walls, taken, x, z, (width * c + depth * s) * 0.5f, (width * s + depth * c) * 0.5f, bottom, top, what, Before);
        }

        // Every wall face a body stands before, no farther than reach.
        private static void Block(List<PlanWall> walls, List<WallPatch> taken, float x, float z, float halfX, float halfZ, float bottom, float top, string what, float reach, PlanWall self = null)
        {
            foreach (PlanWall w in walls)
            {
                if (w == self || (self != null && w.AlongX == self.AlongX)) continue;
                float off = w.AlongX ? z - w.Z0 : x - w.X0, deep = w.AlongX ? halfZ : halfX, half = w.AlongX ? halfX : halfZ;
                float along = w.AlongX ? x - Math.Min(w.X0, w.X1) : z - Math.Min(w.Z0, w.Z1);
                if (along + half < 0f || along - half > w.Length) continue;
                for (int face = -1; face <= 1; face += 2)
                {
                    float near = off * face - deep - w.Thickness * 0.5f, far = off * face + deep - w.Thickness * 0.5f;
                    if (near < reach && far > 0.02f) taken.Add(new WallPatch(w, face, along, half * 2f, bottom, top, what));
                }
            }
        }
    }
}
