using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>
    /// Which ceiling lamps of a city building burn: those of the rooms whose windows the street sees lit (<see cref="WindowLamps"/>),
    /// the halls of the big buildings, and shops during their hours, one lamp over the counter after them.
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
                    burns = wired ? WindowLamps.Burning(p, front, style, last, CityLights.Homes, CityLights.Hour, out warm) : 0f;
                    if (burns == WindowLamps.AfterHours) kept = OverCounter(p, floor, lamps, i);
                }
                float now = burns != WindowLamps.AfterHours ? burns : i == kept ? 0.55f : 0f;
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
    }
}
