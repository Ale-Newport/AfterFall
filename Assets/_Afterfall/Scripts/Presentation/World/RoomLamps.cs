using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Which ceiling lamps of a city building burn: those of the rooms whose windows the street sees lit
    /// (AfterfallRoomLamp in AfterfallMains.hlsl decides alike), the halls of the big buildings, and shops during their hours, one
    /// lamp over the counter after them.
    /// </summary>
    internal static class RoomLamps
    {
        /// <summary>
        /// Fills in how strongly each lamp of a storey burns at this hour while the mains are on, and how warm its light
        /// is. Returns whether anything changed.
        /// </summary>
        internal static bool Burning(BuildingPlan p, int floor, List<RoomLamp> lamps, float[] strength, float[] warmth)
        {
            bool changed = false;
            bool wired = p.Id.StartsWith(BuildingPlans.CityBlockKind + "|", System.StringComparison.Ordinal);
            int style = wired ? Frontage.Style(p) : 0;
            StreetFront front = wired && floor == 0 ? BuildingPlans.FrontOf(p) : null;
            PlanRoom last = null;
            float burns = 0f, warm = 0f;
            int kept = 0;
            for (int i = 0; i < lamps.Count; i++)
            {
                if (lamps[i].Room != last)
                {
                    last = lamps[i].Room;
                    burns = wired ? Room(p, front, style, floor, last, out warm) : 0f;
                    if (burns == CityLights.AfterHours) kept = OverCounter(p, floor, lamps, i);
                }
                float now = burns != CityLights.AfterHours ? burns : i == kept ? 0.55f : 0f;
                changed |= strength[i] != now;
                strength[i] = now;
                warmth[i] = warm;
            }
            return changed;
        }

        // The lamp that is left on in a shop that has shut: the nearest to its counter.
        private static int OverCounter(BuildingPlan p, int floor, List<RoomLamp> lamps, int first)
        {
            int nearest = first;
            float least = float.MaxValue;
            foreach (PlanFixture c in p.Fixtures)
            {
                if (c.Floor != floor || c.DefId != "loot_counter") continue;
                for (int i = first; i < lamps.Count && lamps[i].Room == lamps[first].Room; i++)
                {
                    float far = (lamps[i].X - c.X) * (lamps[i].X - c.X) + (lamps[i].Z - c.Z) * (lamps[i].Z - c.Z);
                    if (far >= least) continue;
                    least = far;
                    nearest = i;
                }
            }
            return nearest;
        }

        private static float Room(BuildingPlan p, StreetFront front, int style, int floor, PlanRoom room, out float warmth)
        {
            warmth = 0.45f;
            if (front != null && Shopfront.Displays(front.Trade) && (room.Name == "Shop" || room.Name == "Café" || room.Name == "Lobby" || front.Trade == GroundTrade.Market))
            {
                warmth = front.Trade == GroundTrade.Cafe || front.Trade == GroundTrade.Pub ? 0.75f : front.Trade == GroundTrade.Lobby ? 0.4f : 0.2f;
                return CityLights.LampStrength(Shopfront.InsideLamps(front, style));
            }
            bool office = PlanBuilder.Offices(p);
            if (room.Name.Contains("Corridor") || room.Name.Contains("Concourse") || room.Name.Contains("hall") || room.Name.Contains("Stair") || room.Name.Contains("Landing"))
                if (office || p.Floors >= 4) return 0.6f;

            float x0 = Mathf.Min(room.X0, room.X1) - 0.4f, x1 = Mathf.Max(room.X0, room.X1) + 0.4f, z0 = Mathf.Min(room.Z0, room.Z1) - 0.4f, z1 = Mathf.Max(room.Z0, room.Z1) + 0.4f;
            bool windows = false;
            foreach (PlanWall w in p.Walls)
            {
                if (w.Floor != floor || !w.Exterior) continue;
                float start = w.AlongX ? Mathf.Min(w.X0, w.X1) : Mathf.Min(w.Z0, w.Z1), at = w.AlongX ? w.Z0 : w.X0;
                if (w.AlongX ? at < z0 || at > z1 : at < x0 || at > x1) continue;
                foreach (PlanOpening o in w.Openings)
                {
                    float t = start + o.Center;
                    if (o.Kind != PlanOpeningKind.Window || (w.AlongX ? t < x0 || t > x1 : t < z0 || t > z1)) continue;
                    windows = true;
                    int cell = Facades.BayAt(style, office, w.AlongX ? p.Width : p.Depth, Facades.SideOf(w.AlongX, at), t);
                    if (CityLights.RoomLit(cell, floor, office, out float tone))
                    {
                        warmth = office ? 0f : 1f - 0.6f * tone;
                        return office ? 0.95f : 0.85f;
                    }
                }
            }
            // A bathroom or a landing without a window has its light on as often as the others.
            return !windows && CityLights.RoomLit(style % 97 + (int)(room.X0 * 3f), floor * 7 + (int)(room.Z0 * 3f), false, out _) ? 0.7f : 0f;
        }
    }
}
