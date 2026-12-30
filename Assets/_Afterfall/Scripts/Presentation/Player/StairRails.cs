using Afterfall.Core;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// The handrails of planned buildings' stairs, worked out from the plan as <see cref="PlanBuilder"/> draws
    /// them: along each side of a flight that is not against an outer wall, 0.95 m above the line from the
    /// foot of the flight to its head.
    /// </summary>
    public static class StairRails
    {
        /// <summary>Height of a rail's centre above the stair line (as drawn); a palm on it sits a little higher.</summary>
        public const float RailHeight = 0.95f;

        // Match the top face of PlanBuilder.SlopedRail at this horizontal position.
        // On an incline a flat hand would drive the thumb through the steel.
        internal static HandHold Top(Vector3 center, Vector3 slope, Vector3 across)
        {
            Vector3 palm = Vector3.ProjectOnPlane(Vector3.down, slope).normalized;
            return new HandHold(center + Vector3.up * (.025f / -palm.y), palm, across);
        }

        /// <summary>A rail further to the side than this (metres, from the body's centre) is out of a hand's reach.</summary>
        public const float MaxLateral = 0.8f;

        /// <summary>How far ahead along the rail the hand goes, in the direction of travel.</summary>
        private const float Lead = 0.18f;

        /// <summary>
        /// The handrail beside a survivor at <paramref name="position"/> (feet, world) facing
        /// <paramref name="forward"/> on one of <paramref name="building"/>'s flights: the hold for a hand on
        /// it a little ahead (palm on top, fingers over it, away from the body) and whether it is on the
        /// right. False off the stairs or with no rail within reach.
        /// </summary>
        public static bool Find(PlacedPlan building, Vector3 position, Vector3 forward, out HandHold hold, out bool right)
        {
            hold = default;
            right = false;
            if (building == null) return false;
            building.ToPlan(position.ToSim(), out float x, out float z, out _);
            building.ToPlan((position + Flat(forward) * 0.5f).ToSim(), out _, out float zAhead, out _);
            BuildingPlan p = building.Plan;
            float y = position.y - building.Origin.Y;
            float inner = p.Width * 0.5f - 0.35f;
            float best = MaxLateral;
            bool found = false;
            foreach (PlanStair s in p.Stairs)
            {
                float y0 = p.FloorY(s.FromFloor);
                float z0 = Mathf.Min(s.ZStart, s.ZEnd), z1 = Mathf.Max(s.ZStart, s.ZEnd);
                float xa = Mathf.Min(s.X0, s.X1), xb = Mathf.Max(s.X0, s.X1);
                if (z < z0 - 0.2f || z > z1 + 0.2f || x < xa - 0.1f || x > xb + 0.1f) continue;
                // On this flight: the feet near its line at this point (not on the floor above or below it).
                float along = Mathf.Clamp01((z - s.ZStart) / (s.ZEnd - s.ZStart));
                if (Mathf.Abs(y - (y0 + along * p.FloorHeight)) > 0.45f) continue;
                float dz = zAhead - z;
                float zr = Mathf.Clamp(z + (Mathf.Abs(dz) > 0.05f ? Mathf.Sign(dz) * Lead : 0f), z0, z1);
                float yr = y0 + (zr - s.ZStart) / (s.ZEnd - s.ZStart) * p.FloorHeight + RailHeight;
                foreach (float xr in new[] { xa, xb })
                {
                    // Against an outer wall there is no rail (as drawn).
                    if (Mathf.Abs(xr) > inner) continue;
                    float lateral = Mathf.Abs(xr - x);
                    if (lateral >= best) continue;
                    best = lateral;
                    found = true;
                    Vector3 point = World(building, xr, yr, zr);
                    Vector3 away = Flat(World(building, xr + Mathf.Sign(xr - x), yr, zr) - point);
                    Vector3 slope = World(building, xr, y0 + p.FloorHeight, s.ZEnd) - World(building, xr, y0, s.ZStart);
                    hold = Top(point, slope, away.sqrMagnitude > 1e-6f ? away.normalized : Flat(forward));
                    right = Vector3.Dot(point - position, Vector3.Cross(Vector3.up, forward)) > 0f;
                }
            }
            return found;
        }

        // Follow the slope through the floor opening. At the bottom the back wall
        // leaves too little room to trail the player, so look down over the landing.
        internal static float Framing(PlacedPlan building, Vector3 feet, float yaw, out float pitch)
        {
            pitch = 0f;
            if (building == null) return 0f;
            building.ToPlan(feet.ToSim(), out float x, out float z, out _);
            BuildingPlan p = building.Plan;
            float y = feet.y - building.Origin.Y;
            float facing = Mathf.Cos((yaw - building.Yaw) * Mathf.Deg2Rad);
            float best = 0f;
            foreach (PlanStair s in p.Stairs)
            {
                float length = Mathf.Abs(s.ZEnd - s.ZStart);
                float sign = Mathf.Sign(s.ZEnd - s.ZStart);
                float along = (z - s.ZStart) * sign;
                float across = Mathf.Max(Mathf.Min(s.X0, s.X1) - x, x - Mathf.Max(s.X0, s.X1));
                float above = y - p.FloorY(s.FromFloor) - Mathf.Clamp01(along / length) * p.FloorHeight;
                float near = Mathf.InverseLerp(.25f, -.25f, across) * Mathf.InverseLerp(.8f, .4f, Mathf.Abs(above)) *
                    Mathf.InverseLerp(2.9f, 1.15f, Mathf.Max(-along, along - length));
                if (near <= best) continue;
                best = near;
                float slope = Mathf.Atan2(p.FloorHeight, length) * Mathf.Rad2Deg;
                float wall = p.Depth * .5f + z * sign - .3f;
                float overhead = Mathf.SmoothStep(62f, -slope * .43f, Mathf.InverseLerp(.9f, 3.25f, wall));
                pitch = Mathf.Lerp(slope + 7f, overhead, Mathf.Clamp01(facing * sign));
            }
            return best * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.6f, .96f, Mathf.Abs(facing)));
        }

        /// <summary>A plan-frame point at height <paramref name="y"/> above the building's origin, in world space.</summary>
        private static Vector3 World(PlacedPlan b, float x, float y, float z)
        {
            Vector3 w = b.ToWorld(x, z, 0).ToUnity();
            w.y = b.Origin.Y + y;
            return w;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    }
}
