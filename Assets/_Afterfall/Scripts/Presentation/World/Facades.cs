using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What Afterfall/Surface draws with a city material (its _ObjectSpace; AfterfallFacade.hlsl).</summary>
    public enum CityLook
    {
        /// <summary>A wall with the building's windows and the rooms behind them.</summary>
        Windows = 3,

        /// <summary>The same wall where the openings are real.</summary>
        Openings = 4,

        /// <summary>The lit room seen through a real window from outside after dark; nothing otherwise.</summary>
        Room = 5,

        /// <summary>A shop's window with the shop behind it.</summary>
        Display = 6,

        /// <summary>A lamp's lens or a lit sign: vertex alpha is its strength (<see cref="CityLights.LampStrength"/>).</summary>
        Lamp = 7,

        /// <summary>The glass of a room's lamp: it burns while the room is lit (<see cref="RoomLighting"/>).</summary>
        RoomLamp = 8
    }

    /// <summary>
    /// The city's walls as meshes for the facade shader. The merged street, the skyline, the shell of a real
    /// building and its built floors all come through here, so each window keeps its place, its curtains and
    /// its lamp when one replaces another. Static and free of Unity objects: safe on worker threads.
    /// </summary>
    internal static class Facades
    {
        // The shader's codes (AfterfallCell): a hundred storeys further down select a shop's tall windows, two hundred none.
        private const float Tall = 100 * BuildingPlans.CityBay, Blank = 200 * BuildingPlans.CityBay;
        private const float Offices = 288 * BuildingPlans.CityBay;

        private static readonly Vector3[] Outward = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        /// <summary>The wall of a building facing a direction: 0 front (+Z), 1 right, 2 back, 3 left.</summary>
        internal static int SideOf(bool alongX, float outward) => alongX ? (outward > 0f ? 0 : 2) : (outward > 0f ? 1 : 3);

        /// <summary>Offices and public buildings light whole storeys; homes light rooms.</summary>
        internal static bool Office(string kind, Programme use) =>
            kind == "city_tower" || use != Programme.Standard && use != Programme.Flats && use != Programme.Hotel && use != Programme.Hostel && use != Programme.Pub && use != Programme.Store;

        /// <summary>The house's joinery, carried by the vertex alpha: paint, window profile, and whether the front has shutters and hoods.</summary>
        internal static float Code(int style, bool dressed) => (((style >> 3) & 7) | (((style >> 8) & 3) << 3) | (dressed ? 32 : 0)) / 255f;

        // Where the wall starts along the shader's grid. The rooms follow from it, so neighbours differ.
        private static float Origin(int style, int side, bool office) =>
            2 * BuildingPlans.CityBay * (((style >> 10) & 31) * 4 + side) + (office ? Offices : 0f);

        /// <summary>The shader's bay at a place along a wall (x for the front and back, z for the sides): rooms share a lamp by it.</summary>
        internal static int BayAt(int style, bool office, float length, int side, float t)
        {
            float half = length * 0.5f;
            return Mathf.FloorToInt((Origin(style, side, office) - BuildingPlans.BayOffset(length) + (side == 0 || side == 3 ? t + half : half - t)) / BuildingPlans.CityBay);
        }

        /// <summary>
        /// A piece of an outer wall, from <paramref name="t0"/> to <paramref name="t1"/> along it in the building's
        /// frame (x for the front and back, z for the sides), <paramref name="lift"/> metres in front of it.
        /// </summary>
        internal static void Piece(MeshBuilder f, int style, bool office, float width, float depth, int side, float t0, float t1, float y0, float y1, float lift = 0f, float below = 0f)
        {
            bool alongX = (side & 1) == 0, forward = side == 0 || side == 3;
            float half = (alongX ? width : depth) * 0.5f, face = (alongX ? depth : width) * 0.5f + lift;
            Vector3 n = Outward[side];
            // The shader needs the wall's length to run along up x outward.
            float a = forward ? t0 : t1, b = forward ? t1 : t0;
            float u = Origin(style, side, office) - BuildingPlans.BayOffset(half * 2f) + (forward ? a + half : half - a);
            f.FacadeQuad(alongX ? new Vector3(a, 0f, n.z * face) : new Vector3(n.x * face, 0f, a),
                alongX ? new Vector3(b, 0f, n.z * face) : new Vector3(n.x * face, 0f, b), y0, y1, n, u, below);
        }

        /// <summary>
        /// A piece of the wall of a storey that is built (<see cref="Piece"/>), whose openings are real: the shader is told in which
        /// bays there is a window, for the dirt that runs from the sills.
        /// </summary>
        internal static void Clad(MeshBuilder f, PlanWall wall, int style, bool office, float width, float depth, int side, float t0, float t1, float y0, float y1, float lift)
        {
            float length = (side & 1) == 0 ? width : depth, start = (side & 1) == 0 ? Mathf.Min(wall.X0, wall.X1) : Mathf.Min(wall.Z0, wall.Z1);
            int last = WallWindows.Bays(length) - 1;
            float KindOf(int bay)
            {
                float middle = WallWindows.Middle(length, Mathf.Clamp(bay, 0, last)) - start;
                foreach (PlanOpening o in wall.Openings)
                    if (o.Kind == PlanOpeningKind.Window && Mathf.Abs(o.Center - middle) < 1f) return o.Bottom < 0.75f ? Tall : 0f;
                return Blank;
            }
            while (t0 < t1 - 0.001f)
            {
                int bay = WallWindows.BayAt(length, t0 + 0.002f);
                float kind = KindOf(bay), to = t1;
                for (float edge = WallWindows.Middle(length, ++bay) - BuildingPlans.CityBay * 0.5f; edge < t1 - 0.01f; edge = WallWindows.Middle(length, ++bay) - BuildingPlans.CityBay * 0.5f)
                    if (KindOf(bay) != kind)
                    {
                        to = edge;
                        break;
                    }
                Piece(f, style, office, width, depth, side, t0, to, y0, y1, lift, kind);
                t0 = to;
            }
        }

        // The windows of a storey as bits (WallWindows.Row). Behind a shopfront the wall needs none (Shopfront).
        private static void Row(WallWindows windows, ulong shop, int side, int floor, out ulong any, out ulong tall)
        {
            any = windows.Row(side, floor);
            if (side == 0 && floor == 0) any &= ~shop;
            tall = windows.TallRow(side, floor) & any;
        }

        // All four walls with the windows they have. Every seam goes on to the end of its wall and level ones round the building:
        // where one ended against the side of another piece, the sky would show through in dots.
        private static void Grid(MeshBuilder f, Color finish, int style, bool office, bool dressed, float width, float depth, float y0, float y1, StreetFront ground, WallWindows windows)
        {
            ulong shop = 0UL;
            if (ground != null && Shopfront.Displays(ground.Trade))
                for (int bay = WallWindows.Bays(width) - 1; bay >= 0; bay--)
                    if (Shopfront.Behind(ground, WallWindows.Middle(width, bay))) shop |= 1UL << bay;
            int low = Mathf.Max(0, Mathf.FloorToInt(y0 / BuildingPlans.CityBay + 0.001f)), high = Mathf.Max(low, Mathf.CeilToInt(y1 / BuildingPlans.CityBay - 0.001f) - 1);
            for (int side = 0; side < 4; side++)
            {
                finish.a = Code(style, dressed && side == 0);
                f.Color = finish;
                float length = (side & 1) == 0 ? width : depth;
                int bays = WallWindows.Bays(length);
                // Where a bay differs from the next one in any storey.
                ulong cuts = 0UL;
                for (int floor = low; floor <= high; floor++)
                {
                    Row(windows, shop, side, floor, out ulong any, out ulong tall);
                    cuts |= any ^ (any >> 1) | tall ^ (tall >> 1);
                }
                float bottom = y0;
                for (int floor = low; floor <= high; floor++)
                {
                    if (floor < high && !Changes(windows, shop, floor)) continue;
                    float top = floor == high ? y1 : (floor + 1) * BuildingPlans.CityBay;
                    Row(windows, shop, side, floor, out ulong any, out ulong tall);
                    float from = -length * 0.5f;
                    for (int bay = 0; bay < bays; bay++)
                    {
                        if (bay < bays - 1 && (cuts >> bay & 1UL) == 0UL) continue;
                        float to = bay == bays - 1 ? length * 0.5f : WallWindows.Middle(length, bay) + BuildingPlans.CityBay * 0.5f;
                        Piece(f, style, office, width, depth, side, from, to, bottom, top, 0f, (tall >> bay & 1UL) != 0UL ? Tall : (any >> bay & 1UL) != 0UL ? 0f : Blank);
                        from = to;
                    }
                    bottom = top;
                }
            }
        }

        // Whether any wall has other windows on the next storey.
        private static bool Changes(WallWindows windows, ulong shop, int floor)
        {
            for (int side = 0; side < 4; side++)
            {
                Row(windows, shop, side, floor, out ulong any, out ulong tall);
                Row(windows, shop, side, floor + 1, out ulong next, out ulong nextTall);
                if (any != next || tall != nextTall) return true;
            }
            return false;
        }

        /// <summary>
        /// All four walls between two heights, with the <paramref name="windows"/> the building has. Without them every bay above
        /// the ground floor has one, and with <paramref name="ground"/> the ground floor has what a passer-by can tell (tall ones
        /// behind a shop or a lobby, none at the doors).
        /// </summary>
        internal static void Walls(MeshBuilder f, Color finish, int style, bool office, bool dressed, float width, float depth, float y0, float y1, StreetFront ground, WallWindows windows = null)
        {
            if (windows != null)
            {
                Grid(f, finish, style, office, dressed, width, depth, y0, y1, ground, windows);
                return;
            }
            float hx = width * 0.5f, hz = depth * 0.5f;
            for (int side = 0; side < 4; side++)
            {
                finish.a = Code(style, dressed && side == 0);
                f.Color = finish;
                float half = (side & 1) == 0 ? hx : hz, from = y0;
                if (ground != null && y0 < BuildingPlans.CityBay && (side == 0 || ground.Glazed))
                {
                    float top = Mathf.Min(y1, BuildingPlans.CityBay);
                    if (side == 0) Front(f, style, office, width, depth, y0, top, ground);
                    else Piece(f, style, office, width, depth, side, -half, half, y0, top, 0f, Tall);
                    from = top;
                }
                if (from < y1 - 0.001f) Piece(f, style, office, width, depth, side, -half, half, from, y1);
            }
        }

        // The front's ground floor, a run of bays at a time.
        private static void Front(MeshBuilder f, int style, bool office, float width, float depth, float y0, float y1, StreetFront ground)
        {
            float hx = width * 0.5f, start = -hx, first = -hx + BuildingPlans.BayOffset(width);
            float below = float.NaN;
            bool shop = Shopfront.Displays(ground.Trade);
            int n = 0;
            for (float bay = first; bay < hx - 0.05f; bay += BuildingPlans.CityBay)
            {
                float centre = bay + BuildingPlans.CityBay * 0.5f;
                while (n < ground.Bays.Count && ground.Bays[n] < centre - 0.1f) n++;
                bool window = n < ground.Bays.Count && ground.Bays[n] < centre + 0.1f;
                // Behind a shopfront the wall needs none (Shopfront).
                float kind = !window || shop && centre > ground.From && centre < ground.To ? Blank : ground.Glazed ? Tall : 0f;
                if (kind == below) continue;
                if (!float.IsNaN(below) && bay > start) Piece(f, style, office, width, depth, 0, start, bay, y0, y1, 0f, below);
                if (!float.IsNaN(below)) start = bay;
                below = kind;
            }
            Piece(f, style, office, width, depth, 0, start, hx, y0, y1, 0f, float.IsNaN(below) ? Blank : below);
        }
    }
}
