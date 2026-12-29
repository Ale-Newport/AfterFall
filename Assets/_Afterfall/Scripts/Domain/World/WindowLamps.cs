using System;

namespace Afterfall.Domain.World
{
    /// <summary>What a room's lamps go by (<see cref="WindowLamps"/>).</summary>
    public enum LampRule : byte
    {
        /// <summary>None is seen to burn: no lamp hangs in the room, or its windows are the plain glass that no facade paints.</summary>
        Dark,

        /// <summary>The dice of the two bays that hold most of its windows.</summary>
        Windows,

        /// <summary>The hours of the shop on the ground floor.</summary>
        Shop,

        /// <summary>It burns all night: a hall without a window in a big building.</summary>
        Always,

        /// <summary>Dice of its own: a bathroom or a landing without a window.</summary>
        Chance
    }

    /// <summary>The rule for one room, and the bay whose dice it goes by: the side of the house and the bay along it, or for <see cref="LampRule.Chance"/> an even number up to 254.</summary>
    public readonly struct LampOf
    {
        public readonly LampRule Rule;
        public readonly int Side, Bay;

        public LampOf(LampRule rule, int side = 0, int bay = 0)
        {
            Rule = rule;
            Side = side;
            Bay = bay;
        }
    }

    /// <summary>
    /// Which lamps of the city burn: one rule for the rooms the walls paint and for those that are really there, so that no lamp goes on
    /// or out while somebody walks up to a house. The walls' shader throws dice for every two bays of a storey of a home and for a
    /// whole storey of an office (AfterfallRoomLamp in AfterfallMains.hlsl has the same numbers: a test compares them). A room whose
    /// windows are in more than two such bays, or round the corner, goes by the two that hold most of them, and its other windows are
    /// painted as if they were there (<see cref="Of(WallWindows,StreetFront,int,bool,float,float,int,int,int)"/>).
    /// </summary>
    public static class WindowLamps
    {
        /// <summary>Where the offices begin along the street's grid of bays, and after them the bays whose lamps no dice decide.</summary>
        public const int Offices = 288, Set = 576;

        /// <summary>As many bays share a throw in an office, or belong to one kind of <see cref="Set"/>.</summary>
        public const int Group = 16;

        /// <summary>By how much an office's throw is longer: fewer of their storeys are lit than homes.</summary>
        public const float OfficeThrow = 1.4f;

        /// <summary>The hours at which a shop that keeps open late and any other one shut.</summary>
        public const float LateShut = 22.6f, Shut = 20.2f;

        /// <summary>What is left of a shop's light after it has shut, and what of that is seen from the street.</summary>
        public const float AfterHours = 0.3f, AfterHoursSeen = 0.08f;

        // Which throw says whether the lamp of a home burns and how warm it is, and which one a storey of an office goes by.
        private const int RoomThrow = 5, StoreyThrow = 9;

        // The colours of the lamps no dice decide: a shop's, a café's, a lobby's and that of a hall.
        private const int ShopTone = 0, CafeTone = 1, LobbyTone = 2, HallTone = 3;

        // The hours of a shop: long shut, late in the evening, never dark, closing time (Shopfront).
        private const int Closed = 0, Late = 1, Never = 2;

        // A room at home in which no lamp burns.
        private const int Unlit = Closed + 4 * HallTone;

        /// <summary>Offices and public buildings light whole storeys; homes light rooms.</summary>
        public static bool Office(string kind, Programme use) =>
            kind == "city_tower" || use != Programme.Standard && use != Programme.Flats && use != Programme.Hotel && use != Programme.Hostel && use != Programme.Pub && use != Programme.Store;

        /// <summary>The same for a finished building.</summary>
        public static bool Office(BuildingPlan p) => Office(p.Id.StartsWith("cb|city_tower|", StringComparison.Ordinal) ? "city_tower" : "", p.Use);

        /// <summary>
        /// The bay of the street's grid at which a wall begins. Neighbours begin at others. The four walls of an office are in one group of
        /// bays: a storey is lit on all sides or on none.
        /// </summary>
        public static int Start(int style, int side, bool office) =>
            office ? Offices + Group * ((style >> 10) & 15) + 2 * side : 2 * (((style >> 10) & 31) * 4 + side);

        // The grid runs up along the front and the left hand wall and down along the others.
        private static int Along(float length, int side, int bay) => side == 0 || side == 3 ? bay : WallWindows.Bays(length) - 1 - bay;

        private static float Length(float width, float depth, int side) => (side & 1) == 0 ? width : depth;

        /// <summary>The bay of the street's grid in which a bay of a wall lies.</summary>
        public static int Natural(int style, bool office, float width, float depth, int side, int bay) =>
            Start(style, side, office) + Along(Length(width, depth, side), side, bay);

        /// <summary>
        /// The bay of the street's grid a window is painted in, which says whether its room is lit and in which colour its cloth is dyed.
        /// It keeps its place in the pair, so that the room behind goes on on the same hand. <paramref name="windows"/>: those of the
        /// plan, or null; <paramref name="front"/>: the street front, asked for windows of the ground floor.
        /// </summary>
        public static int Of(WallWindows windows, StreetFront front, int style, bool office, float width, float depth, int side, int floor, int bay)
        {
            int natural = Natural(style, office, width, depth, side, bay), moved = windows == null ? 0 : windows.Moved(side, floor, bay);
            if (moved != WallWindows.ByShop && moved != WallWindows.Unlit) return natural + moved;
            int along = Along(Length(width, depth, side), side, bay);
            return SetBay(moved == WallWindows.ByShop ? ShopKind(front, style) : Unlit) + ((2 * (2 * side + (along >> 1)) & (Group - 2)) | (along & 1));
        }

        /// <summary>The same for a window of a finished building, by its place along the wall.</summary>
        public static int Of(BuildingPlan p, int style, int side, int floor, float along, StreetFront front = null)
        {
            WallWindows windows = BuildingPlans.WindowsOf(p);
            int bay = WallWindows.BayAt(Length(p.Width, p.Depth, side), along);
            if (front == null && windows != null && windows.Moved(side, floor, bay) == WallWindows.ByShop) front = BuildingPlans.FrontOf(p);
            return Of(windows, front, style, Office(p), p.Width, p.Depth, side, floor, bay);
        }

        /// <summary>The bay of the grid whose lamp is that of a room.</summary>
        public static int Of(LampOf lamp, StreetFront front, int style, bool office, float width, float depth)
        {
            switch (lamp.Rule)
            {
                case LampRule.Windows: return Natural(style, office, width, depth, lamp.Side, lamp.Bay);
                case LampRule.Shop: return SetBay(ShopKind(front, style));
                case LampRule.Always: return SetBay(Never + 4 * HallTone);
                case LampRule.Chance: return (lamp.Bay + Start(style, 0, false)) & 254;
                default: return SetBay(Unlit);
            }
        }

        /// <summary>The bay of the grid whose lamp is that of the hall behind a street door, by the door's place along the front.</summary>
        public static int OfDoor(WallWindows windows, StreetFront front, int style, bool office, float width, float depth, float door) =>
            windows == null ? Natural(style, office, width, depth, 0, WallWindows.BayAt(width, door)) : Of(windows.LampBehind(door), front, style, office, width, depth);

        private static int SetBay(int kind) => Set + Group * kind;

        private static int ShopKind(StreetFront front, int style) =>
            ShopHours(front, style) + 4 * (front.Trade == GroundTrade.Cafe || front.Trade == GroundTrade.Pub ? CafeTone : front.Trade == GroundTrade.Lobby ? LobbyTone : ShopTone);

        /// <summary>When the lights of a shop go out: 0 long shut, 1 late in the evening, 2 never, 3 at closing time (AfterfallShopLit in AfterfallMains.hlsl).</summary>
        public static int ShopHours(StreetFront front, int style)
        {
            if (front.Trade == GroundTrade.Pub || front.Trade == GroundTrade.Lobby) return Never;
            int n = ((style >> 5) ^ (style >> 13)) & 31;
            return n < 4 ? Closed : n < 10 ? 3 : n < 27 ? Late : Never;
        }

        /// <summary>Whether a room belongs to the shop whose windows are on the street.</summary>
        public static bool InShop(StreetFront front, PlanRoom room) =>
            room.Floor == 0 && front != null && front.Displays && (room.Name == "Shop" || room.Name == "Café" || room.Name == "Lobby" || front.Trade == GroundTrade.Market);

        /// <summary>
        /// How brightly the lamp behind a window painted in a bay of the grid burns, 0 to 1, while the mains are on and it is dark.
        /// <paramref name="homes"/>: the share of homes with a lamp lit; <paramref name="hour"/>: 0 to 24.
        /// </summary>
        public static float Seen(int bay, int storey, float homes, float hour)
        {
            if (bay >= Set)
            {
                int hours = ((bay - Set) / Group) & 3;
                return hours == Closed ? 0f : hours == Never || hour > 12f && hour < (hours == Late ? LateShut : Shut) ? 1f : AfterHoursSeen;
            }
            float on = bay >= Offices ? FacadeDice.Throw(bay / Group, storey, StoreyThrow, 0) * OfficeThrow : FacadeDice.Throw(bay >> 1, storey, RoomThrow, 0);
            return homes > on ? 1f : 0f;
        }

        /// <summary>
        /// How strongly the lamps of a room burn, 0 to 1, and how warm their light is: what the street sees behind its windows.
        /// <see cref="AfterHours"/> stands for a single lamp over the counter. <paramref name="front"/>: for the ground floor.
        /// </summary>
        public static float Burning(BuildingPlan p, StreetFront front, int style, PlanRoom room, float homes, float hour, out float warmth)
        {
            bool office = Office(p);
            WallWindows windows = BuildingPlans.WindowsOf(p);
            LampOf lamp = windows != null ? windows.LampIn(p.Rooms.IndexOf(room)) : new LampOf(LampRule.Chance, 0, Own(room));
            int bay = Of(lamp, front, style, office, p.Width, p.Depth);
            float seen = Seen(bay, room.Floor, homes, hour);
            warmth = 0.45f;
            if (lamp.Rule == LampRule.Shop)
            {
                warmth = front.Trade == GroundTrade.Cafe || front.Trade == GroundTrade.Pub ? 0.75f : front.Trade == GroundTrade.Lobby ? 0.4f : 0.2f;
                return seen >= 1f ? 0.9f : seen > 0f ? AfterHours : 0f;
            }
            if (seen <= 0f) return 0f;
            if (lamp.Rule == LampRule.Always) return 0.6f;
            if (lamp.Rule != LampRule.Windows) return 0.7f;
            warmth = office ? 0f : 1f - 0.6f * FacadeDice.Throw(bay >> 1, room.Floor, RoomThrow, 1);
            return office ? 0.95f : 0.85f;
        }

        /// <summary>The number a room without a window has among those of its building.</summary>
        internal static int Own(PlanRoom room) =>
            2 * (int)(FacadeDice.Hash((int)Math.Round(room.X0 * 8f), (int)Math.Round(room.Z0 * 8f), 51) & 127u);

        /// <summary>A hall of a big building, where the lamps burn all night if it has no window.</summary>
        internal static bool Hall(PlanRoom room) =>
            room.Name.Contains("Corridor") || room.Name.Contains("Concourse") || room.Name.Contains("hall") || room.Name.Contains("Stair") || room.Name.Contains("Landing");
    }
}
