using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// Which bays of a city building's outer walls have a window, storey by storey. The building and what stands in for it in the
    /// street ask the same, so that no window comes or goes with the rooms, and no arch, hood or balcony is over a blank wall.
    /// Sides: 0 front (+Z), 1 right (+X), 2 back, 3 left; bays count up along X or Z.
    /// </summary>
    public sealed class WallWindows
    {
        /// <summary>Longest wall there is room for, in bays.</summary>
        private const int Most = 64;

        private readonly ulong[] _any, _tall;

        public int Floors { get; }

        /// <summary>Where the windows of the ground floor begin and end above the building's origin (0 without any).</summary>
        public float Bottom { get; }
        public float Top { get; }

        /// <summary>And how wide they are.</summary>
        public float Width { get; }

        public WallWindows(BuildingPlan p)
        {
            Floors = p.Floors;
            _any = new ulong[Floors * 4];
            _tall = new ulong[Floors * 4];
            foreach (PlanWall w in p.Walls)
            {
                if (!w.Exterior || w.Floor < 0 || w.Floor >= Floors) continue;
                int side = w.AlongX ? (w.Z0 > 0f ? 0 : 2) : (w.X0 > 0f ? 1 : 3);
                float length = w.AlongX ? p.Width : p.Depth, start = w.AlongX ? Math.Min(w.X0, w.X1) : Math.Min(w.Z0, w.Z1);
                foreach (PlanOpening o in w.Openings)
                {
                    if (o.Kind != PlanOpeningKind.Window) continue;
                    int bay = BayAt(length, start + o.Center);
                    if (bay < 0 || bay >= Most) continue;
                    _any[w.Floor * 4 + side] |= 1UL << bay;
                    if (o.Bottom < 0.75f) _tall[w.Floor * 4 + side] |= 1UL << bay;
                    if (w.Floor != 0 || Top > 0f) continue;
                    Bottom = p.FloorY(0) + o.Bottom;
                    Top = p.FloorY(0) + o.Top;
                    Width = o.Width;
                }
            }
        }

        /// <summary>The bays of a wall with a window as bits, the first bay lowest; none above the top storey.</summary>
        public ulong Row(int side, int floor) => floor >= 0 && floor < Floors ? _any[floor * 4 + side] : 0UL;

        /// <summary>Of those the ones with a shop's tall window.</summary>
        public ulong TallRow(int side, int floor) => floor >= 0 && floor < Floors ? _tall[floor * 4 + side] : 0UL;

        public bool Has(int side, int floor, int bay) => bay >= 0 && bay < Most && (Row(side, floor) >> bay & 1UL) != 0UL;

        /// <summary>The bay of a wall of this length at a place along it (0 at its middle).</summary>
        public static int BayAt(float length, float along) =>
            (int)Math.Floor((along + length * 0.5f - BuildingPlans.BayOffset(length)) / BuildingPlans.CityBay + 1e-4f);

        /// <summary>The middle of a bay along its wall.</summary>
        public static float Middle(float length, int bay) => -length * 0.5f + BuildingPlans.BayOffset(length) + BuildingPlans.CityBay * (bay + 0.5f);

        /// <summary>How many whole bays a wall has.</summary>
        public static int Bays(float length) => Math.Max(1, (int)Math.Floor((length - 2f * BuildingPlans.BayOffset(length)) / BuildingPlans.CityBay + 0.01f));

        /// <summary>
        /// Whether what is left of a wall beside its whole bays, up to half a bay at either end, is wide enough for part of a window to
        /// be drawn there (its shutters begin 0.61 m from the edge of a bay). No building has one there.
        /// </summary>
        public static bool WideEnds(float length) => BuildingPlans.BayOffset(length) > 0.6f;
    }

    public static partial class BuildingPlans
    {
        // Towers of the older city keep a window in every bay from afar: nothing is hung on their windows, there are thousands of
        // them, and only their whole plan knows better.
        private const int MostMappedFloors = 8;

        private static readonly Dictionary<string, WallWindows> WindowCache = new Dictionary<string, WallWindows>(StringComparer.Ordinal);

        /// <summary>The windows of a city block's building; null for the ones that are not asked (<see cref="MostMappedFloors"/>). Safe on worker threads.</summary>
        public static WallWindows WindowsOf(PropPlacement b)
        {
            if (!IsCityBlock(b.Kind) || (ShapeOf(b).Floors > MostMappedFloors && b.InteriorRevision != 5)) return null;
            string id = CityBlockPlanId(b);
            lock (WindowCache)
                if (WindowCache.TryGetValue(id, out WallWindows known)) return known;
            BuildingPlan plan;
            lock (CityCache) CityCache.TryGetValue(id, out plan);
            // Not kept: a street of plans would push the ones in use out of the cache.
            return Remember(plan ?? MakeCityBlock(id, id.Split('|')));
        }

        /// <summary>The same for a building whose plan is at hand.</summary>
        public static WallWindows WindowsOf(BuildingPlan p)
        {
            if (!p.Id.StartsWith(CityBlockKind + "|", StringComparison.Ordinal) || (p.Floors > MostMappedFloors && !p.Hillside)) return null;
            lock (WindowCache)
                if (WindowCache.TryGetValue(p.Id, out WallWindows known)) return known;
            return Remember(p);
        }

        private static WallWindows Remember(BuildingPlan p)
        {
            if (p == null) return null;
            var windows = new WallWindows(p);
            lock (WindowCache)
            {
                if (WindowCache.Count >= 8192) WindowCache.Clear();
                WindowCache[p.Id] = windows;
            }
            return windows;
        }
    }
}
