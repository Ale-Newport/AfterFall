using System.Collections.Generic;
using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Detail shared by the streamed block and its walk-in replacement.</summary>
    internal static partial class HillsideArchitecture
    {
        private static readonly Color Bronze = new Color(.19f, .105f, .057f);
        private static readonly Color Limestone = new Color(.72f, .65f, .49f);
        // Painted stone and lime wash, weathered. Any paler it is white in the sun, and a rib or a course of it breaks up into dashes from the next street.
        private static readonly Color PaleStone = new Color(.67f, .635f, .55f);
        private static readonly Color Rail = new Color(.055f, .072f, .079f);
        private static readonly Color Copper = new Color(.046f, .21f, .195f);

        // The fire escape: a landing at every upper floor, flights to and fro between them, and a ladder that ends out of reach of
        // the pavement. Like the balconies this is architectural detail, outside the walkable shell.
        private static void RearIronwork(MeshBuilder mesh, float z, int floors)
        {
            const float rise = BuildingPlans.CityFloorHeight, reach = 1.42f, lowest = 2.5f;
            mesh.Color = Rail;
            for (int level = 1; level < floors; level++)
            {
                float y = level * rise + .11f, way = level % 2 == 1 ? 1f : -1f, x = way * -2.31f;
                mesh.Box(new Vector3(x, y, -z - .72f), new Vector3(1.42f, .12f, 1.49f));
                mesh.Box(new Vector3(x, y + 1.06f, -z - reach), new Vector3(1.46f, .074f, .078f));
                for (int n = -1; n <= 1; n++)
                    mesh.Box(new Vector3(x + n * .68f, y + .54f, -z - reach), new Vector3(.052f, 1.07f, .052f));
                mesh.Cylinder(new Vector3(x, y - .94f, -z), new Vector3(x, y, -z - 1.39f), .071f, .071f, 5);
                if (level == floors - 1) break;
                // The flight to the next one: treads, two strings and a handrail.
                for (int step = 0; step < 16; step++)
                {
                    float u = way * (-1.5f + step * .2f), top = y + rise * (step + .5f) / 16 + .033f;
                    Vector3 a = new Vector3(u - .115f, top, -z - 1.415f), b = new Vector3(u - .115f, top, -z - .305f), c = new Vector3(u + .115f, top, -z - .305f), d = new Vector3(u + .115f, top, -z - 1.415f), thick = Vector3.down * .066f;
                    mesh.Quad(a, b, c, d);
                    mesh.Quad(d + thick, c + thick, b + thick, a + thick);
                    mesh.Quad(d + thick, a + thick, a, d);
                    if (step % 5 == 0) mesh.Box(new Vector3(u, top + .5f, -z - 1.39f), new Vector3(.05f, 1.07f, .05f));
                }
                for (int i = 0; i < 3; i++)
                {
                    float depth = -z - (i == 0 ? .34f : 1.39f), offset = i == 2 ? 1.06f : 0f;
                    mesh.Cylinder(new Vector3(way * -1.6f, y + offset, depth), new Vector3(way * 1.6f, y + rise + offset, depth), .055f, .055f, 5);
                }
            }
            float foot = rise + .05f;
            for (int side = -1; side <= 1; side += 2)
                mesh.Box(new Vector3(-2.31f + side * .22f, (lowest + foot + 1.1f) * .5f, -z - 1.5f), new Vector3(.05f, foot + 1.1f - lowest, .05f));
            for (float y = lowest + .12f; y < foot; y += .29f)
                mesh.Box(new Vector3(-2.31f, y, -z - 1.5f), new Vector3(.44f, .035f, .035f));
        }

        internal static bool HasAwning(Programme use) =>
            use == Programme.Store || use == Programme.Pub || use == Programme.MarketHall;

        /// <summary>Whether the corners of a building with a flat roof go on round it as broad boards on the side walls.</summary>
        internal static bool HasCornerBoards(int style) => ((style >> 12) & 3) % 3 == 0;

        // Whether a painted board with its name or its trade goes along the whole front, over the band between the floors (Shopfront).
        private static bool Boarded(Programme use) => use != Programme.Standard && use != Programme.Flats;

        // How far from the middle of its window a shutter of plain boards hangs.
        private const float ShutterAt = 1.06f;

        // Whether the upper windows of a pitched house's front have shutters of plain boards: not where louvred ones hang already.
        private static bool PlainShutters(int style, Programme use) => ((style >> 12) & 3) >= 2 && (Boarded(use) || !Frontage.Louvred(style));

        // Where the balconies hang: the middle of each and the floor it is on. Nothing is hung where there is no window to hang it on.
        private static IEnumerable<(float Bay, float Y)> Balconies(int style, float width, int floors, Programme use, WallWindows windows)
        {
            int form = (style >> 12) & 3;
            if (use != Programme.Flats && use != Programme.Hotel && !(floors >= 9 && form == 3)) yield break;
            const float pitch = BuildingPlans.CityFloorHeight;
            float x = width * .5f, first = -x + BuildingPlans.BayOffset(width) + 1.8f;
            for (int floor = 1; floor < floors; floor++)
                for (float bay = first + (form == 2 && (floor & 1) == 0 ? pitch : 0); bay < x - 1.25f; bay += 7.2f)
                    if (windows == null || windows.Has(0, floor, WallWindows.BayAt(width, bay))) yield return (bay, floor * pitch + .2f);
        }

        // The painted board that hangs out over the pavement before a pub or a shop: what there is, for those who come along the street.
        private static void HangingSign(MeshBuilder mesh, Programme use, int style, Color paint, float x, float z, bool far)
        {
            var middle = new Vector3(x - 1.05f, 3.98f, z + .92f);
            mesh.Color = far ? Color.Lerp(paint, Limestone, .12f) : paint;
            mesh.Box(middle, new Vector3(.18f, 1.14f, 1.08f));
            if (far) return;
            mesh.Color = Rail;
            mesh.Box(new Vector3(middle.x, 4.6f, z + .73f), new Vector3(.1f, .1f, 1.53f));
            (string first, string second) = Shopfront.Hanging(use, style);
            for (int side = -1; side <= 1; side += 2)
                foreach (string line in new[] { first, second })
                {
                    if (line.Length == 0) continue;
                    float up = second.Length == 0 ? 0f : line == first ? .21f : -.21f;
                    PlanBuilder.Lettering(mesh, line, middle + new Vector3(side * .097f, up, 0f), Vector3.right * side,
                        SignLetters.Fit(line, .94f, .27f, true), LettersOn(paint), true);
                }
        }

        // The letters of a hanging sign.
        private static readonly Color Pale = new Color(.86f, .8f, .64f);

        // On a board of a light paint, as cream or ochre, pale letters cannot be read: they are dark there.
        private static Color LettersOn(Color paint) => .21f * paint.r + .72f * paint.g + .07f * paint.b > .4f ? Rail : Pale;

        private static Color Stripe(Programme use, Color accent) => use == Programme.Pub ? Copper : accent;

        // All pieces are part of the same vertex-coloured facade mesh. No objects per window. Without "windows" every bay counts as having one.
        // far: only what makes the outline. With the colour of the wall as well the ribs, corner strips and bands of a tower, a few dozen
        // boxes, so that it does not turn into a plain slab a block away (FromAfar).
        internal static void Build(MeshBuilder mesh, int style, float width, float depth, float top, int floors,
            bool pitched, Programme use, WallWindows windows, bool far = false, Color? wall = null)
        {
            float x = width * .5f, z = depth * .5f;
            // Nothing is hung where there is no window to hang it on.
            bool Window(int side, int floor, float at) => windows == null || windows.Has(side, floor, WallWindows.BayAt((side & 1) == 0 ? width : depth, at));
            int form = (style >> 12) & 3;
            Color accent = Frontage.Trim(style);
            Color Strip(Color c, float across) => wall.HasValue ? Frontage.Faint(c, wall.Value, across) : c;
            const float pitch = BuildingPlans.CityFloorHeight;
            void Panel(Color c, float px, float py, float pz, float w, float h, float d)
            {
                mesh.Color = c;
                mesh.Box(new Vector3(px, py, pz), new Vector3(w, h, d));
            }
            int finish = (style >> 8) & 7;
            bool slab = far && !(wall.HasValue && floors >= 9);
            if (!slab && floors >= 2)
            {
                // Separate the return elevations by address. The horizontal trim stays
                // between the upper window head and the slab, even on the narrowest lot.
                int profile = (style >> 16) & 3;
                Color pale = PaleStone;
                Color oxide = Color.Lerp(new Color(.41f, .088f, .036f), accent, .27f);
                float firstBay = -z + BuildingPlans.BayOffset(depth) + .5f * pitch;
                for (int side = -1; side <= 1; side += 2)
                {
                    float edge = side * (x + .19f);
                    int flank = side > 0 ? 1 : 3;
                    if (floors >= 9)
                    {
                        for (float u = firstBay + pitch / 2; u < z - .55f; u += pitch)
                        {
                            Panel(profile < 2 ? pale : oxide, edge, (top + 4) * .5f, u, .64f, top - 4, .44f);
                            if (profile == 1 || profile == 3)
                                Panel(Strip(Rail, .09f), edge + side * .34f, (top + 4) * .5f, u, .09f, top - 4, .16f);
                        }
                        // It ends within the wall: as deep as that, it showed through the plaster inside.
                        Panel(Strip(profile < 2 ? Copper : Bronze, .3f), side * (x + .29f), 4.03f, 0, .78f, .3f, depth + .8f);
                        continue;
                    }
                    if (profile == 0 || profile == 1)
                    {
                        // Alternating terracotta arches and stone keys on the piano nobile.
                        for (float u = firstBay; u < z - 1; u += pitch)
                        {
                            if (!Window(flank, 1, u)) continue;
                            float y = pitch + 2.56f;
                            for (int n = -3; n <= 3; n++)
                            {
                                float a = n * .22f;
                                mesh.Color = n == 0 ? pale : profile == 0 ? oxide : Bronze;
                                mesh.Box(new Vector3(edge, y - .02f + 1.44f * (Mathf.Cos(a) - .76f),
                                    u + 1.44f * Mathf.Sin(a)), new Vector3(.31f, n == 0 ? .35f : .19f, .304f),
                                    Quaternion.Euler(a * Mathf.Rad2Deg, 0, 0));
                            }
                            Panel(pale, edge, pitch + .92f, u, .36f, .14f, 1.98f);
                        }
                    }
                    else
                    {
                        // Deep window hoods with matching brackets or fluted vertical piers.
                        for (float u = firstBay; u < z - 1; u += pitch)
                        {
                            if (profile == 2)
                            {
                                if (!Window(flank, 1, u)) continue;
                                Panel(accent, edge, pitch + 2.73f, u, .92f, .13f, 2.23f);
                                for (int j = -1; j <= 1; j += 2)
                                    Panel(Rail, edge, pitch + 2.54f, u + j * .91f, .48f, .34f, .086f);
                            }
                            else if (u + 2.1f < z)
                            {
                                Panel(oxide, edge, top * .5f, u + 1.8f, .36f, top - 1.73f, .61f);
                                Panel(pale, edge + side * .21f, top * .5f, u + 1.8f, .08f, top - 2, .19f);
                            }
                        }
                    }
                    if (floors > 2)
                    {
                        // The base, from the ground up under a pale cap. It goes on round the corners as a block under their trim; beside a
                        // shopfront or the pillar of a public building it ends behind the trim, as the band does (below), but in front of the
                        // board and the post of the corner, which stand on it.
                        float lower = Boarded(use) ? .135f : .22f, cap = Boarded(use) ? .15f : .25f;
                        Panel(profile % 2 == 0 ? Bronze : Copper, side * (x + .0225f), .22f, (lower - .22f) * .5f, .605f, 1.04f, depth + .22f + lower);
                        Panel(pale, side * (x + .04f), .756f, (cap - .25f) * .5f, .64f, .082f, depth + .25f + cap);
                    }
                }
            }
            if (!far && pitched)
            {
                // Joinery runs between bays, leaving the full width of the ground-floor doors clear.
                Color lime = PaleStone;
                Color clay = new Color(.48f, .17f, .09f);
                float line = -x + BuildingPlans.BayOffset(width) + BuildingPlans.CityBay;
                if (finish < 3)
                {
                    Panel(lime, 0, pitch + .31f, z + .12f, width, .41f, .23f);
                    for (float u = line; u < x - .68f; u += BuildingPlans.CityBay)
                    {
                        Panel(Bronze, u, pitch + 1.94f, z + .16f, .18f, 3.49f, .17f);
                        for (int sign = -1; sign <= 1; sign += 2)
                            mesh.Box(new Vector3(u + sign * .46f, pitch + 3.13f, z + .165f),
                                new Vector3(1.29f, .14f, .15f), Quaternion.Euler(0, 0, sign * 44));
                    }
                }
                else if (finish < 6)
                {
                    // Painted lap siding in the spandrels, with a deep drip edge. The boards overlap, every second one in front.
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        for (int j = 0; j < 6; j++)
                            Panel(Color.Lerp(accent, lime, j % 2 == 0 ? .35f : .21f), 0,
                                pitch - .69f + j * .246f, sign * (z + .133f), width, .262f, .16f + j % 2 * .024f);
                        Panel(lime, 0, pitch + .7f, sign * (z + .19f), width + .16f, .13f, .31f);
                    }
                }
                else
                {
                    // Long and short stones by turns up to the eaves, a hair's joint between them, round the corner as deep as the front wall. Set apart,
                    // before the front alone and with the post of the corner showing between them, they looked like loose blocks.
                    // The lowest stands on the base course, which is as wide there as a long stone; one as narrow as its end looked like a block put under it.
                    // A long one ends beside the shutter of the outermost window, which begins 0.575 m from the corner of the narrowest bay.
                    const float plinth = .495f, wide = .57f, narrow = .34f;
                    int courses = Mathf.FloorToInt((top - 1f - plinth) / .63f);
                    float course = (top - 1f - plinth) / courses;
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        Panel(Color.Lerp(Limestone, accent, .36f), sign * (x + .03f - wide * .5f), (plinth - .3f) * .5f, z - .06f, wide + .06f, plinth + .3f, .46f);
                        for (int j = 0; j < courses; j++)
                        {
                            float span = j % 2 == 0 ? wide : narrow, foot = plinth + j * course, head = foot + course - .008f;
                            Panel(j % 3 == 0 ? clay : Limestone, sign * (x + .03f - span * .5f), (foot + head) * .5f,
                                z - .06f, span + .06f, head - foot, .42f);
                        }
                    }
                }
            }
            if (!slab && floors >= 2)
            {
                // Give party walls and the ends of blocks a street-facing elevation
                // too. These mouldings stop above the pavement and below the eaves.
                Color stone = Color.Lerp(Limestone, accent, .36f);
                float parapet = top - (pitched ? .89f : .21f);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float edge = sign * (x + .088f);
                    // The base course (of a low house and a tower, the others have theirs already) and the band go on round the corners, the
                    // course as a block under the corner's trim. Cut off at the front they stood there like a bench. All that is inside of
                    // the wall is no deeper than the wall.
                    if (floors < 3 || floors >= 9) Panel(stone, sign * (x - .055f), .0975f, 0, .47f, .795f, depth + .34f);
                    Panel(Strip(accent, .23f), edge, parapet, 0, .26f, .23f, depth + .26f);
                    // Under a painted board it stays behind the trim of the corner: its end stood beside the board as a loose block.
                    float end = Boarded(use) ? .1f : .18f;
                    Panel(Strip(stone, .27f), edge, pitch, (end - .18f) * .5f, .23f, .27f, depth + .18f + end);
                    Panel(Strip(stone, .27f), 0, pitch, sign * (z + .09f), sign > 0 && Boarded(use) ? width - .1f : width, .27f, .19f);
                    if (pitched)
                    {
                        for (float bay = -z + BuildingPlans.BayOffset(depth) + 1.8f; bay < z - 1; bay += pitch)
                        {
                            if (!Window(sign > 0 ? 1 : 3, 1, bay)) continue;
                            if (((style >> 16) & 3) >= 2) Panel(stone, edge, pitch + .88f, bay, .31f, .14f, 1.91f);
                            if (((style >> 16) & 3) == 3) Panel(stone, edge, pitch + 2.69f, bay, .27f, .22f, 1.91f);
                            if (form > 1)
                            {
                                Panel(accent, edge, pitch + 1.75f, bay - 1.06f, .18f, 1.6f, .39f);
                                Panel(accent, edge, pitch + 1.75f, bay + 1.06f, .18f, 1.6f, .39f);
                            }
                        }
                    }
                    else if (HasCornerBoards(style))
                    {
                        for (int corner = -1; corner <= 1; corner += 2)
                            Panel(form == 0 ? stone : accent, edge, parapet * .5f, corner * (z - .3f),
                                .29f, parapet, .82f);
                    }
                    else if (floors < 9)
                    {
                        // Beside the post of the corner, or no farther than the front where that has none.
                        float along = depth + (Frontage.HasPosts(style, floors) ? .26f : .02f);
                        for (int i = 2; i < floors; i++)
                            Panel(form == 1 ? stone : accent, edge, i * pitch, 0, .23f, .36f, along);
                    }
                }
            }
            if (pitched)
            {
                if (far) return;
                // Painted fascia, gutters, downpipes and upper window boxes.
                Panel(accent, 0, top - .84f, z + .15f, width + .26f, .16f, .29f);
                // The pipe stands on the wall and passes in front of boards and bands; with its face between those of two boards it came and
                // went. A corner of stones has no room beside it for one, so there it is at the back.
                Panel(Rail, x - .26f, (top - .9f) * .5f, finish < 6 ? z + .145f : -z - .145f, .11f, top - .9f, .21f);
                if (form == 0) return;
                float bay = -x + BuildingPlans.BayOffset(width) + 1.8f;
                bool shutters = PlainShutters(style, use);
                for (; bay < x - 1; bay += 3.6f)
                {
                    if (!Window(0, 1, bay)) continue;
                    float y = pitch + .86f;
                    // Under the whole of the sill, whose ends looked out beside it.
                    Panel(accent, bay, y, z + .16f, 1.76f, .21f, .33f);
                    if (form == 1)
                    {
                        Panel(new Color(.092f, .18f, .055f), bay, y + .14f, z + .18f, 1.55f, .15f, .23f);
                        Panel(Limestone, bay + .31f, y + .26f, z + .18f, .44f, .12f, .22f);
                    }
                    else if (shutters)
                    {
                        // As high as the window, clear of the sill and of the guard, and under the painted head.
                        for (int side = -1; side <= 1; side += 2)
                            Panel(accent, bay + side * ShutterAt, pitch + 1.75f, z + .056f, .33f, 1.4f, .12f);
                    }
                }
                return;
            }
            if (floors >= 9)
            {
                // Distinct rooflines are legible beyond the window detail radius.
                if (form == 0)
                {
                    for (int i = 0; i < 3; i++)
                        Panel(i % 2 == 0 ? Limestone : Bronze, 0, top + i * 2.4f, 0,
                            width * (.74f - .17f * i), 2.68f, depth * (.74f - .17f * i));
                    Panel(Bronze, 0, top + 8, 0, .24f, 8, .24f);
                }
                else if (form == 1)
                {
                    float u = x * .58f;
                    Panel(Rail, u, top + .8f, 0, 3, 3.4f, 3);
                    mesh.Color = Bronze;
                    mesh.Cylinder(new Vector3(u, top + 2, 0), new Vector3(u, top + 6, 0), 2.46f, 2.46f, 10);
                    mesh.Color = Rail;
                    mesh.Cylinder(new Vector3(u, top + 6, 0), new Vector3(u, top + 7.2f, 0), 2.65f, .14f, 10);
                }
                else if (form == 2)
                {
                    Panel(Copper, 0, top + 1.25f, 0, width * .6f, 3.6f, depth * .78f);
                    Panel(Rail, 0, top + 3.18f, 0, width * .68f, .41f, depth * .87f);
                }
                else
                {
                    Panel(accent, -x * .58f, top + 2, 0, 4, 5.7f, depth * .75f);
                    Panel(Rail, -x * .58f, top + 4.9f, 0, 5.2f, .5f, depth * .82f);
                }
                if (slab) return;
                // Fins and spandrels sit at the slab and bay lines, clear of glazing.
                for (int side = -1; side <= 1; side += 2)
                {
                    if (form == 0 || form == 3)
                        for (float u = -x + BuildingPlans.BayOffset(width) + pitch; u < x - .6f; u += pitch)
                            Panel(form == 0 ? Bronze : accent, u, top * .5f + 1.9f, side * (z + .25f), .62f, top - 3.8f, .46f);
                    if (form == 2 || form == 1)
                        for (int i = 1; i < floors; i++)
                        {
                            // Over the entrance it leaves the name of the house free (Shopfront), which reaches up to 3.71 m.
                            float over = pitch * i + .545f, under = i == 1 && side > 0 ? 3.75f : over - .89f;
                            Panel(form == 2 ? Copper : Bronze, 0, (over + under) * .5f, side * (z + .14f), width, over - under, .32f);
                            Panel(form == 2 ? Copper : Limestone, side * (x + .14f), pitch * i + .1f, 0, .32f, .89f, depth);
                        }
                }
            }
            if (floors >= 3 && use == Programme.TownHall)
            {
                // The clock tower stands over the roofs of the whole town: part of the outline, but for the hands of its clocks.
                Panel(Limestone, 0, top + 2, 0, 6, 6, 6);
                Panel(Copper, 0, top + 5.1f, 0, 7, .55f, 7);
                mesh.Color = Copper;
                // Its four sides over those of the tower.
                Matrix4x4 saved = mesh.Matrix;
                mesh.Matrix = saved * Matrix4x4.Rotate(Quaternion.Euler(0f, 45f, 0f));
                mesh.Cylinder(Vector3.up * (top + 5.3f), Vector3.up * (top + 9), 4.9f, .24f, 4, false);
                mesh.Matrix = saved;
                for (int side = -1; side <= 1; side += 2)
                {
                    Panel(Rail, 0, top + 2.35f, side * 3.05f, 3.4f, 3.4f, .15f);
                    Panel(Limestone, 0, top + 2.35f, side * 3.15f, 3.12f, 3.12f, .1f);
                    if (far) continue;
                    Panel(Rail, .42f, top + 2.35f, side * 3.24f, 1, .15f, .12f);
                    Panel(Rail, 0, top + 2.94f, side * 3.24f, .12f, 1.22f, .12f);
                }
            }
            if (far) return;
            if (floors >= 3 && floors <= 8 && (use == Programme.Flats || use == Programme.Hotel))
            {
                if (finish < 3) RearIronwork(mesh, z, floors);
                else if (finish < 6)
                {
                    // A continuous brick cornice and projecting dentils.
                    Panel(Bronze, 0, top - .47f, z + .21f, width + .52f, .24f, .48f);
                    for (float u = -x + .36f; u < x; u += .9f)
                        Panel(Limestone, u, top - .78f, z + .17f, .36f, .39f, .39f);
                }
                else
                    for (int f = 1; f < floors; f++)
                        Panel(Copper, 0, f * pitch + .22f, -z - .22f, width, .36f, .47f);
            }
            foreach ((float bay, float y) in Balconies(style, width, floors, use, windows))
            {
                Panel(Limestone, bay, y, z + .59f, 3.18f, .18f, 1.24f);
                if (finish % 2 == 0)
                    Panel(accent, bay, y + .58f, z + 1.14f, 3.08f, .96f, .12f);
                else
                {
                    Panel(Rail, bay, y + .24f, z + 1.14f, 3.08f, .19f, .097f);
                    for (int j = -4; j <= 4; j++)
                        Panel(Rail, bay + j * .326f, y + .68f, z + 1.14f, .053f, .84f, .053f);
                }
                if ((style + Mathf.RoundToInt((y - .2f) / pitch) + Mathf.RoundToInt(bay)) % 4 == 0)
                {
                    Panel(Bronze, bay + .61f, y + 1.08f, z + 1.22f, 1.21f, .28f, .35f);
                    Panel(new Color(.088f, .21f, .063f), bay + .61f, y + 1.29f, z + 1.22f, 1.14f, .19f, .3f);
                }
                Panel(Rail, bay, y + 1.1f, z + 1.14f, 3.14f, .08f, .17f);
                for (int side = -1; side <= 1; side += 2)
                    Panel(accent, bay + side * 1.5f, y + .58f, z + .59f, .12f, .96f, 1.1f);
            }
            if (HasAwning(use))
            {
                Color striped = Stripe(use, accent);
                int n = Mathf.CeilToInt(width / .76f);
                float span = width / n;
                for (int i = 0; i < n; i++)
                {
                    mesh.Color = i % 2 == 0 ? striped : Limestone;
                    float u = -x + span * (i + .5f);
                    mesh.Box(new Vector3(u, 3.13f, z + .78f), new Vector3(span, .085f, 1.68f), Quaternion.Euler(17, 0, 0));
                    mesh.Box(new Vector3(u, 2.76f, z + 1.54f), new Vector3(span, .26f, .085f));
                }
                HangingSign(mesh, use, style, striped, x, z, false);
            }
        }
    }
}
