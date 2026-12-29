using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>What Afterfall/Surface draws with a city material (its _ObjectSpace; AfterfallFacade.hlsl).</summary>
    public enum CityLook
    {
        /// <summary>Cloth at a window: a surface like any other in the building's own space, which passes some of the light on its other side.</summary>
        Cloth = 1,

        /// <summary>A wall with the building's windows and the rooms behind them.</summary>
        Windows = 3,

        /// <summary>The same wall where the openings are real.</summary>
        Openings = 4,

        /// <summary>A pane as the wall or the shop front has it, before a real window that takes its place nearer the eye (HousePane.shader).</summary>
        Pane = 5,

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

        private static readonly Vector3[] Outward = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };

        /// <summary>The wall of a building facing a direction: 0 front (+Z), 1 right, 2 back, 3 left.</summary>
        internal static int SideOf(bool alongX, float outward) => alongX ? (outward > 0f ? 0 : 2) : (outward > 0f ? 1 : 3);

        /// <summary>
        /// What the shader has to know of a stretch of wall, carried by the vertex alpha: what hangs at its windows, and, where the
        /// front has shutters and hoods, 32 for each of those and one more with the house's joinery (paint and window profile).
        /// </summary>
        internal static float Code(int style, bool dressed, WindowCloth cloth = WindowCloth.ByTheBay) => (dressed ? 32 * (1 + (int)cloth) + Joinery(style) : (int)cloth) / 255f;

        // The same for a window without its pane (Repaint): what hangs at it and, where a guard stands before it, the paint of that.
        // There is no number left for a guard before drawn cloth, which hides more of the room than nine thin bars.
        private static float EmptyCode(int style, bool guarded, WindowCloth cloth) =>
            (guarded && cloth <= WindowCloth.Blind ? 224 + 8 * (int)cloth + (Joinery(style) & 7) : 16 + (int)cloth) / 255f;

        private static int Joinery(int style) => ((style >> 3) & 7) | (((style >> 8) & 3) << 3);

        /// <summary>
        /// The code of a <see cref="CityLook.Pane"/>: of a window the wall paints (<paramref name="gone"/>: its room alone, where no glass
        /// is left or the casements stand open), or of one it does not (<see cref="WallWindows.Laid"/>), dark behind.
        /// </summary>
        internal static float PaneCode(WindowCloth cloth, bool gone = false) => ((int)cloth + (gone ? 16 : 0)) / 255f;

        internal const float LaidPane = 64f / 255f;

        /// <summary>The same glass in the walls' own mesh, for a <see cref="MeshBuilder.FacadeQuad"/> before the wall.</summary>
        internal static readonly Color LaidGlass = new Color(1f, 1f, 1f, 10f / 255f);

        // The panes of a street door, in the walls' own mesh: a room with nothing at its window, and no frame before it.
        private const float DoorCode = 9f / 255f;

        /// <summary>That of a shop's (<see cref="Shopfront"/>).</summary>
        internal static float ShopPane(int trade, int hours, bool gone = false) => (128 | (gone ? 32 : 0) | (trade << 2) | hours) / 255f;

        /// <summary>
        /// By how many bays a window of a finished building is painted beside its own place on the wall, for the lamp of its room
        /// (<see cref="WindowLamps"/>). <paramref name="along"/>: x for the front and back, z for the sides.
        /// </summary>
        internal static int Moved(BuildingPlan p, int style, int side, int floor, float along, StreetFront front = null) =>
            WindowLamps.Of(p, style, side, floor, along, front) - WindowLamps.Natural(style, WindowLamps.Office(p), p.Width, p.Depth, side, WallWindows.BayAt((side & 1) == 0 ? p.Width : p.Depth, along));

        /// <summary>
        /// A piece of an outer wall, from <paramref name="t0"/> to <paramref name="t1"/> along it in the building's
        /// frame (x for the front and back, z for the sides), <paramref name="lift"/> metres in front of it. <paramref name="moved"/>: as a window that is painted so many bays on.
        /// </summary>
        internal static void Piece(MeshBuilder f, int style, bool office, float width, float depth, int side, float t0, float t1, float y0, float y1, float lift = 0f, float below = 0f, int moved = 0)
        {
            bool alongX = (side & 1) == 0, forward = side == 0 || side == 3;
            float half = (alongX ? width : depth) * 0.5f, face = (alongX ? depth : width) * 0.5f + lift;
            Vector3 n = Outward[side];
            // The shader needs the wall's length to run along up x outward.
            float a = forward ? t0 : t1, b = forward ? t1 : t0;
            float u = BuildingPlans.CityBay * (WindowLamps.Start(style, side, office) + moved) - BuildingPlans.BayOffset(half * 2f) + (forward ? a + half : half - a);
            f.FacadeQuad(alongX ? new Vector3(a, 0f, n.z * face) : new Vector3(n.x * face, 0f, a),
                alongX ? new Vector3(b, 0f, n.z * face) : new Vector3(n.x * face, 0f, b), y0, y1, n, u, below);
        }

        /// <summary>
        /// The pane of a window the walls paint, <paramref name="lift"/> metres in front of the wall, in the mesh of
        /// <see cref="CityLook.Pane"/>, or the outer face of the glass that takes its place. <paramref name="moved"/>: <see cref="Moved"/>.
        /// </summary>
        internal static void Pane(MeshBuilder f, int style, bool office, float width, float depth, int side, float t0, float t1, float y0, float y1, float lift, bool tall, WindowCloth cloth, int moved, bool gone = false)
        {
            f.Color = new Color(1f, 1f, 1f, PaneCode(cloth, gone));
            Piece(f, style, office, width, depth, side, t0, t1, y0, y1, lift, tall ? Tall : 0f, moved);
        }

        /// <summary>
        /// The panes of a shut street door on the front, <paramref name="lift"/> metres before the wall, in the walls' mesh: the hall behind
        /// them with the lamp of a bay of the grid (<see cref="WindowLamps.OfDoor"/>). <paramref name="x0"/> and <paramref name="x1"/>: where they begin and end beside the door's middle.
        /// </summary>
        internal static void DoorPane(MeshBuilder f, int lamp, float depth, float x, float x0, float x1, float y0, float y1, float lift)
        {
            f.Color = new Color(1f, 1f, 1f, DoorCode);
            float z = depth * 0.5f + lift;
            f.FacadeQuad(new Vector3(x + x0, 0f, z), new Vector3(x + x1, 0f, z), y0, y1, Vector3.forward, BuildingPlans.CityBay * (lamp + 0.5f) + x0);
        }

        /// <summary>
        /// A window that is no longer as the wall shows it, over that one: from <paramref name="low"/> to <paramref name="high"/>, as wide
        /// as the window, with what hangs there now. <paramref name="gone"/>: its glass is out or its casements stand open, and the
        /// room is seen without a pane before it. <paramref name="moved"/>: by how many bays its lamp is beside it (<see cref="WallWindows.Moved"/>).
        /// </summary>
        internal static void Repaint(MeshBuilder f, Color finish, int style, bool office, bool dressed, float width, float depth, int side, float along, float across, float low, float high, bool tall, WindowCloth cloth, bool gone, int moved)
        {
            dressed &= side == 0;
            finish.a = gone ? EmptyCode(style, dressed && low > BuildingPlans.CityFloorHeight && ((style >> 8) & 3) >= 2, cloth) : Code(style, dressed, cloth);
            f.Color = finish;
            Piece(f, style, office, width, depth, side, along - across * 0.5f, along + across * 0.5f, low, high, 0.008f, tall ? Tall : 0f, moved);
        }

        /// <summary>
        /// A piece of the wall of a storey that is built (<see cref="Piece"/>), whose openings are real: the shader is told in which
        /// bays there is a window it knows, for the dirt that runs from the sills.
        /// </summary>
        internal static void Clad(MeshBuilder f, PlanWall wall, int style, bool office, float width, float depth, int side, float t0, float t1, float y0, float y1, float lift)
        {
            float length = (side & 1) == 0 ? width : depth, start = (side & 1) == 0 ? Mathf.Min(wall.X0, wall.X1) : Mathf.Min(wall.Z0, wall.Z1);
            int last = WallWindows.Bays(length) - 1;
            bool wide = WallWindows.WideEnds(length);
            float KindOf(int bay)
            {
                if (wide && (bay < 0 || bay > last)) return Blank;
                float middle = WallWindows.Middle(length, Mathf.Clamp(bay, 0, last)) - start;
                foreach (PlanOpening o in wall.Openings)
                    if (o.Kind == PlanOpeningKind.Window && Mathf.Abs(o.Center - middle) < 1f) return !WallWindows.Paints(o) ? Blank : o.Bottom < 0.75f ? Tall : 0f;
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

        /// <summary>
        /// All four walls between two heights, with the <paramref name="windows"/> the building has. Without them every bay above
        /// the ground floor has one, and the ground floor has what a passer-by can tell from <paramref name="ground"/> (tall ones
        /// behind a shop or a lobby, none at the doors).
        /// </summary>
        internal static void Walls(MeshBuilder f, Color finish, int style, bool office, bool dressed, float width, float depth, float y0, float y1, StreetFront ground, WallWindows windows)
        {
            // Behind a shopfront the wall needs none (Shopfront).
            ulong shop = 0UL;
            if (ground != null && ground.Displays)
                for (int bay = WallWindows.Bays(width) - 1; bay >= 0; bay--)
                    if (Shopfront.Behind(ground, WallWindows.Middle(width, bay))) shop |= 1UL << bay;
            foreach (WallStretch s in new WallStretches(width, depth, ground, windows, shop).Between(y0, y1))
            {
                finish.a = Code(style, dressed && s.Side == 0, s.Cloth);
                f.Color = finish;
                Piece(f, style, office, width, depth, s.Side, s.From, s.To, s.Bottom, s.Top, 0f, s.Bays == WallBay.Tall ? Tall : s.Bays == WallBay.Window ? 0f : Blank);
            }
            if (windows == null) return;
            // Over the windows whose room goes by the lamp of other bays, the same window from there.
            foreach (MovedWindow w in windows.MovedBetween(width, depth, y0, y1, shop))
            {
                finish.a = Code(style, dressed && w.Side == 0, windows.ClothAt(w.Side, w.Floor, w.Bay));
                f.Color = finish;
                int moved = WindowLamps.Of(windows, ground, style, office, width, depth, w.Side, w.Floor, w.Bay) - WindowLamps.Natural(style, office, width, depth, w.Side, w.Bay);
                Piece(f, style, office, width, depth, w.Side, w.Middle - WallWindows.PaintedWidth * 0.5f, w.Middle + WallWindows.PaintedWidth * 0.5f, w.Bottom, w.Top, 0.004f, w.Tall ? Tall : 0f, moved);
            }
        }

        /// <summary>The same for the skyline: a window in every bay, or in none for what has other windows than these, in as few pieces as it takes.</summary>
        internal static void FarWalls(MeshBuilder f, Color finish, int style, bool office, float width, float depth, float y0, float y1, bool windows)
        {
            finish.a = Code(style, false);
            f.Color = finish;
            for (int side = 0; side < 4; side++)
            {
                float half = ((side & 1) == 0 ? width : depth) * 0.5f;
                Piece(f, style, office, width, depth, side, -half, half, y0, y1, 0f, windows ? 0f : Blank);
            }
        }
    }
}
