using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// A window that no facade paints (<see cref="WallWindows.Laid"/>): the side it is on, its middle along the wall, its width,
    /// and where it begins and ends above the building's origin.
    /// </summary>
    public readonly struct LaidWindow
    {
        public readonly int Side;
        public readonly float Along, Width, Bottom, Top;

        public LaidWindow(int side, float along, float width, float bottom, float top)
        {
            Side = side;
            Along = along;
            Width = width;
            Bottom = bottom;
            Top = top;
        }
    }

    /// <summary>
    /// Which bays of a city building's outer walls have a window, storey by storey. The building and what stands in for it in the
    /// street ask the same, so that no window comes or goes with the rooms, and no arch, hood or balcony is over a blank wall.
    /// The shader of the facades paints two kinds of window; any other, and those of a wall without a facade, is laid onto the
    /// wall (<see cref="Laid"/>). Sides: 0 front (+Z), 1 right (+X), 2 back, 3 left; bays count up along X or Z.
    /// </summary>
    public sealed class WallWindows
    {
        /// <summary>Longest wall there is room for, in bays.</summary>
        private const int Most = 64;

        // The windows the facades paint, above the floor of their storey (AfterfallFacade.hlsl): an ordinary one and a shop's.
        private const float Sill = 0.9f, Head = 2.3f, TallSill = 0.6f, TallHead = 2.9f;

        private static readonly LaidWindow[] None = new LaidWindow[0];

        private readonly ulong[] _any, _tall, _painted, _clothLow, _clothHigh;
        private readonly bool _furnished;

        public int Floors { get; }

        /// <summary>The windows that no facade paints: all of a warehouse's, whose sheeting has none, and the tall ones of a church.</summary>
        public IReadOnlyList<LaidWindow> Laid { get; }

        public WallWindows(BuildingPlan p)
        {
            Floors = p.Floors;
            _any = new ulong[Floors * 4];
            _tall = new ulong[Floors * 4];
            _painted = new ulong[Floors * 4];
            _clothLow = new ulong[Floors * 4];
            _clothHigh = new ulong[Floors * 4];
            _furnished = p.DomesticRevision;
            List<LaidWindow> laid = null;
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
                    if (p.Facade == BuildingPlans.Sheeting || !Paints(o))
                    {
                        (laid ??= new List<LaidWindow>()).Add(new LaidWindow(side, start + o.Center, o.Width, p.FloorY(w.Floor) + o.Bottom, p.FloorY(w.Floor) + o.Top));
                        continue;
                    }
                    _painted[w.Floor * 4 + side] |= 1UL << bay;
                    BuildingPlanValidator.OpeningCentre(w, o, out float x, out float z);
                    int dress = (int)PlanWindows.DressOf(p, w, x, z);
                    if ((dress & 1) != 0) _clothLow[w.Floor * 4 + side] |= 1UL << bay;
                    if ((dress & 2) != 0) _clothHigh[w.Floor * 4 + side] |= 1UL << bay;
                }
            }
            Laid = laid ?? (IReadOnlyList<LaidWindow>)None;
        }

        /// <summary>Whether a facade can paint a window where this one is above its floor.</summary>
        public static bool Paints(PlanOpening o) =>
            Math.Abs(o.Bottom - Sill) < 0.05f && Math.Abs(o.Top - Head) < 0.05f || Math.Abs(o.Bottom - TallSill) < 0.05f && Math.Abs(o.Top - TallHead) < 0.05f;

        /// <summary>The bays of a wall with a window as bits, the first bay lowest; none above the top storey.</summary>
        public ulong Row(int side, int floor) => floor >= 0 && floor < Floors ? _any[floor * 4 + side] : 0UL;

        /// <summary>Of those the ones whose window the facade paints.</summary>
        public ulong PaintedRow(int side, int floor) => floor >= 0 && floor < Floors ? _painted[floor * 4 + side] : 0UL;

        /// <summary>The ones with a shop's tall window.</summary>
        public ulong TallRow(int side, int floor) => floor >= 0 && floor < Floors ? _tall[floor * 4 + side] : 0UL;

        /// <summary>What hangs at the painted ones, as two rows of bits (<see cref="ClothOf"/> reads them).</summary>
        public void ClothRows(int side, int floor, out ulong low, out ulong high)
        {
            bool there = floor >= 0 && floor < Floors;
            low = there ? _clothLow[floor * 4 + side] : 0UL;
            high = there ? _clothHigh[floor * 4 + side] : 0UL;
        }

        /// <summary>What hangs in a bay of such rows: the plan's own for a home furnished to the coast's standard, elsewhere what the bay's dice say.</summary>
        public WindowCloth ClothOf(ulong low, ulong high, int bay) =>
            _furnished ? WindowCloths.Of((WindowDress)((low >> bay & 1UL) | (high >> bay & 1UL) << 1)) : WindowCloth.ByTheBay;

        /// <summary>The same for one bay.</summary>
        public WindowCloth ClothAt(int side, int floor, int bay)
        {
            if (bay < 0 || bay >= Most) return WindowCloth.ByTheBay;
            ClothRows(side, floor, out ulong low, out ulong high);
            return ClothOf(low, high, bay);
        }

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
