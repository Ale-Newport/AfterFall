using System;
using System.Collections.Generic;

namespace Afterfall.Domain.World
{
    /// <summary>What the bays of a stretch of wall have (<see cref="WallStretches"/>).</summary>
    public enum WallBay
    {
        Blank,
        Window,

        /// <summary>A shop's tall window.</summary>
        Tall
    }

    /// <summary>A rectangle of an outer wall whose bays are all alike: a side, along it from its middle, and up from the building's origin.</summary>
    public readonly struct WallStretch
    {
        public readonly int Side;
        public readonly float From, To, Bottom, Top;
        public readonly WallBay Bays;

        public WallStretch(int side, float from, float to, float bottom, float top, WallBay bays)
        {
            Side = side;
            From = from;
            To = to;
            Bottom = bottom;
            Top = top;
            Bays = bays;
        }
    }

    /// <summary>
    /// The outer walls of a building as they are painted from afar, in stretches with a window in every bay or in none. Every seam goes
    /// on to the end of its wall and level ones round the building: where one ended against the side of another stretch, the sky
    /// would show through in dots.
    /// </summary>
    public sealed class WallStretches
    {
        private readonly WallWindows _windows;
        private readonly StreetFront _ground;
        private readonly float _width, _depth;
        private readonly ulong _shop;

        /// <summary>
        /// <paramref name="windows"/>: those of the plan; without them every bay above the ground floor has one, and the ground floor
        /// what a passer-by can tell from <paramref name="ground"/>. <paramref name="shop"/>: the bays of the front behind a
        /// shopfront, as bits; the wall there needs none.
        /// </summary>
        public WallStretches(float width, float depth, StreetFront ground, WallWindows windows, ulong shop)
        {
            _width = width;
            _depth = depth;
            _ground = ground;
            _windows = windows;
            _shop = shop;
        }

        /// <summary>All of them between two heights.</summary>
        public IEnumerable<WallStretch> Between(float y0, float y1)
        {
            const float storey = BuildingPlans.CityBay;
            int low = Math.Max(0, (int)Math.Floor(y0 / storey + 0.001f)), high = Math.Max(low, (int)Math.Ceiling(y1 / storey - 0.001f) - 1);
            for (int side = 0; side < 4; side++)
            {
                float length = Length(side), end = length * 0.5f, edge = BuildingPlans.CityBay * 0.5f;
                int last = WallWindows.Bays(length) - 1;
                // Where a bay differs from the next one in any storey, and whether the first and the last one have a window in any.
                ulong cuts = 0UL, some = 0UL;
                for (int floor = low; floor <= high; floor++)
                {
                    Row(side, floor, out ulong any, out ulong tall);
                    cuts |= any ^ (any >> 1) | tall ^ (tall >> 1);
                    some |= any;
                }
                bool wide = WallWindows.WideEnds(length), left = wide && (some & 1UL) != 0UL, right = wide && (some >> last & 1UL) != 0UL;
                float bottom = y0;
                for (int floor = low; floor <= high; floor++)
                {
                    if (floor < high && !Changes(floor)) continue;
                    float top = floor == high ? y1 : (floor + 1) * storey;
                    Row(side, floor, out ulong any, out ulong tall);
                    float from = left ? WallWindows.Middle(length, 0) - edge : -end;
                    if (left) yield return new WallStretch(side, -end, from, bottom, top, WallBay.Blank);
                    for (int bay = 0; bay <= last; bay++)
                    {
                        if (bay < last && (cuts >> bay & 1UL) == 0UL) continue;
                        float to = bay < last || right ? WallWindows.Middle(length, bay) + edge : end;
                        yield return new WallStretch(side, from, to, bottom, top, (tall >> bay & 1UL) != 0UL ? WallBay.Tall : (any >> bay & 1UL) != 0UL ? WallBay.Window : WallBay.Blank);
                        from = to;
                    }
                    if (right) yield return new WallStretch(side, from, end, bottom, top, WallBay.Blank);
                    bottom = top;
                }
            }
        }

        private float Length(int side) => (side & 1) == 0 ? _width : _depth;

        // The painted windows of a storey as bits (WallWindows.PaintedRow).
        private void Row(int side, int floor, out ulong any, out ulong tall)
        {
            bool street = side == 0 && floor == 0;
            if (_windows != null)
            {
                any = _windows.PaintedRow(side, floor);
                tall = _windows.TallRow(side, floor);
            }
            else
            {
                int bays = WallWindows.Bays(Length(side));
                any = 0UL;
                for (int bay = 0; bay < bays; bay++)
                    if (!street || _ground == null || OnFront(WallWindows.Middle(_width, bay))) any |= 1UL << bay;
                tall = floor == 0 && _ground != null && _ground.Glazed ? any : 0UL;
            }
            if (street) any &= ~_shop;
            tall &= any;
        }

        private bool OnFront(float middle)
        {
            foreach (float bay in _ground.Bays)
                if (Math.Abs(bay - middle) < 0.1f) return true;
            return false;
        }

        // Whether any wall has other windows on the next storey.
        private bool Changes(int floor)
        {
            for (int side = 0; side < 4; side++)
            {
                Row(side, floor, out ulong any, out ulong tall);
                Row(side, floor + 1, out ulong next, out ulong nextTall);
                if (any != next || tall != nextTall) return true;
            }
            return false;
        }
    }
}
