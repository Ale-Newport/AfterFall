using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Which windows a blast takes the glass out of: those within its radius that nothing solid stands before. It goes through
    /// doorways and through windows that are open or broken already, but through no wall, no floor, no closed door and no whole pane.
    /// </summary>
    public static class BlastReach
    {
        /// <summary>The middle of a blast above the ground its device lies on, and how far from the frame the outermost glass is looked for.</summary>
        private const float Lift = 0.5f, Edge = 0.15f;

        /// <summary>Adds the windows a blast at <paramref name="device"/> reaches, as things stand before it.</summary>
        public static void Windows(WorldState world, ContentDatabase content, WindowMap windows, Vec3 device, float radius, List<WindowSite> into)
        {
            if (world.Layout == null) return;
            Vec3 from = device + new Vec3(0f, Lift, 0f);
            foreach (PlacedPlan b in world.Layout.Plans)
            {
                b.ToStorey(from, out float x, out float z, out int floor);
                if (Math.Abs(x) > b.Plan.Width * 0.5f + radius || Math.Abs(z) > b.Plan.Depth * 0.5f + radius) continue;
                int away = (int)Math.Ceiling(radius / b.Plan.FloorHeight);
                for (int f = Math.Max(0, floor - away); f <= Math.Min(b.Plan.Floors - 1, floor + away); f++)
                    foreach (PlanWindow w in PlanWindows.On(b.Plan, f))
                    {
                        var site = new WindowSite(b, w);
                        float half = Math.Max(0f, w.Width * 0.5f - Edge), up = (w.Opening.Bottom + w.Opening.Top) * 0.5f;
                        float along = Math.Max(-half, Math.Min(half, w.OutX != 0f ? z - w.Z : x - w.X));
                        Vec3 nearest = site.At(along, up, 0f);
                        if (Vec3.Distance(from, nearest) >= radius) continue;
                        if (Free(world, content, windows, from, nearest, site) || Free(world, content, windows, from, site.Middle, site)) into.Add(site);
                    }
            }
        }

        /// <summary>Whether nothing solid is on the straight line from a blast to the glass of a window.</summary>
        private static bool Free(WorldState world, ContentDatabase content, WindowMap windows, Vec3 from, Vec3 to, WindowSite target)
        {
            foreach (PlacedPlan b in world.Layout.Plans)
                if (!Free(world, windows, b, from, to, target.Window.Wall)) return false;
            Vec3 middle = (from + to) * 0.5f;
            foreach (Structure s in world.StructuresNear(middle, Vec3.Distance(from, to) * 0.5f + 4f))
            {
                BuildingDefinition def = content.Building(s.DefId);
                // Walls, and doors that are shut; a fence of wire holds nothing back.
                if (def == null || !s.IsComplete || !(def.IsDoor ? !DoorRules.IsPassable(s, def) : def.BlocksMovement && def.IsDefensive && def.Thorns <= 0f)) continue;
                if (Crosses(s, def, from, to)) return false;
            }
            return true;
        }

        private static bool Free(WorldState world, WindowMap windows, PlacedPlan b, Vec3 from, Vec3 to, PlanWall own)
        {
            BuildingPlan plan = b.Plan;
            b.ToStorey(from, out float x0, out float z0, out _);
            b.ToStorey(to, out float x1, out float z1, out _);
            float hx = plan.Width * 0.5f, hz = plan.Depth * 0.5f;
            if ((x0 > hx && x1 > hx) || (x0 < -hx && x1 < -hx) || (z0 > hz && z1 > hz) || (z0 < -hz && z1 < -hz)) return true;
            float ground = b.Origin.Y + plan.GroundFloorY, y0 = from.Y - ground, y1 = to.Y - ground;
            for (int f = 0; f <= plan.Floors; f++)
            {
                float a = y0 - f * plan.FloorHeight, c = y1 - f * plan.FloorHeight;
                if (a * c >= 0f) continue;
                float t = a / (a - c), x = x0 + (x1 - x0) * t, z = z0 + (z1 - z0) * t;
                if (plan.RoomAt(f, x, z) != null || plan.RoomAt(f - 1, x, z) != null) return false;
            }
            foreach (PlanWall w in plan.Walls)
            {
                if (w == own) continue;
                float a = w.AlongX ? z0 - w.Z0 : x0 - w.X0, c = w.AlongX ? z1 - w.Z0 : x1 - w.X0;
                if (a * c > 0f || Math.Abs(a - c) < 1e-5f) continue;
                float t = a / (a - c), u = w.AlongX ? x0 + (x1 - x0) * t - Math.Min(w.X0, w.X1) : z0 + (z1 - z0) * t - Math.Min(w.Z0, w.Z1);
                if (u < 0f || u > w.Length) continue;
                float y = y0 + (y1 - y0) * t - w.Floor * plan.FloorHeight;
                // The ground floor's walls stand on their footing; the others end where the next storey begins.
                if (y > plan.FloorHeight || (y < 0f && w.Floor > 0)) continue;
                if (!Passes(world, windows, plan, w, u, y)) return false;
            }
            return true;
        }

        // Through a doorway (its leaf is a structure of its own), or a window with nothing in it.
        private static bool Passes(WorldState world, WindowMap windows, BuildingPlan plan, PlanWall wall, float along, float up)
        {
            foreach (PlanOpening o in wall.Openings)
            {
                if (Math.Abs(along - o.Center) > o.Width * 0.5f || up < o.Bottom || up > o.Top) continue;
                if (o.Kind == PlanOpeningKind.Door) return true;
                PlanWindow w = PlanWindows.Of(plan, wall, o);
                return w != null && WindowRules.Passable(world.WindowAt(w.Key)) && !windows.ShutterDown(w);
            }
            return false;
        }

        private static bool Crosses(Structure s, BuildingDefinition def, Vec3 from, Vec3 to)
        {
            Vec3 a = WorldGenerator.Rotate(from - s.Position, -s.Yaw), d = WorldGenerator.Rotate(to - s.Position, -s.Yaw) - a;
            float enter = 0f, leave = 1f;
            return Clip(a.X, d.X, -def.SizeX * 0.5f, def.SizeX * 0.5f, ref enter, ref leave) && Clip(a.Z, d.Z, -def.SizeZ * 0.5f, def.SizeZ * 0.5f, ref enter, ref leave) &&
                Clip(a.Y, d.Y, 0f, def.SizeY, ref enter, ref leave);
        }

        private static bool Clip(float start, float along, float low, float high, ref float enter, ref float leave)
        {
            if (Math.Abs(along) < 1e-5f) return start >= low && start <= high;
            float a = (low - start) / along, b = (high - start) / along;
            enter = Math.Max(enter, Math.Min(a, b));
            leave = Math.Min(leave, Math.Max(a, b));
            return enter <= leave;
        }
    }
}
