using System;
using System.Collections.Generic;
using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        // Vertex tints, in the floor's existing material groups. The address, not the
        // order in which the floors stream, chooses the household's paint and textiles.
        private static readonly Color[] Enamels =
        {
            new Color(.36f, .61f, .60f), new Color(.46f, .55f, .68f), new Color(.73f, .43f, .31f),
            new Color(.55f, .65f, .44f), new Color(.71f, .56f, .35f), new Color(.47f, .54f, .50f),
            new Color(.62f, .43f, .44f), new Color(.38f, .52f, .58f)
        };

        private static int Scheme(BuildingPlan p, PlanRoom room)
        {
            int n = Frontage.Style(p) ^ (room.Floor * 37 + Mathf.RoundToInt(room.X0 * 13f - room.Z0 * 19f));
            foreach (char c in room.Household) n = unchecked(n * 31 + c);
            return n & 0x7fffffff;
        }

        private static bool Washroom(PlanRoom r) => r.Function == "bathroom" || r.Function == "cloakroom" ||
            r.Function == "utility" || r.Name.EndsWith("bathroom", StringComparison.OrdinalIgnoreCase) || r.Name == "Washrooms";

        private static bool Galley(PlanRoom r) => r.Function == "kitchen" || r.Function == "kitchen-diner" ||
            r.Function == "living kitchen" || r.Name == "Kitchen" || r.Name == "Pantry";

        private static bool StairHall(PlanRoom r) => r.Name.EndsWith(" · stair hall", StringComparison.Ordinal);

        private static bool Workroom(PlanRoom r) => r.Function == "office" || r.Function == "suite" ||
            r.Function == "shop" || r.Name == "Shop" || r.Name == "Office";

        internal enum Interior { Ordinary, Paneling, Drafting, Gallery, Ledger, Civic, Reading, Clinical, School, Service }

        // Each office address includes a floor number and unit letter. Civic rooms take their character from the
        // actual building program, including where two plans use the same room name.
        internal static Interior InteriorFor(BuildingPlan p, PlanRoom room)
        {
            if (Washroom(room) || Galley(room)) return Interior.Ordinary;
            if (room.Function == "office")
            {
                // A mixed-use tower may have only two office floors.
                int unit = room.Name.Length == 0 ? 0 : room.Name[room.Name.Length - 1] - 'A';
                return Interior.Paneling + ((Frontage.Style(p) + (room.Floor - 1) * 2 + unit) & 3);
            }
            if (room.Function != "suite") return Interior.Ordinary;
            switch (p.Use)
            {
                case Programme.Library: return Interior.Reading;
                case Programme.TownHall: return Interior.Civic;
                case Programme.School: return Interior.School;
                case Programme.Clinic:
                case Programme.Hospital: return Interior.Clinical;
                default: return Interior.Service;
            }
        }

        private static Color Palette(Interior style, Color dye)
        {
            switch (style)
            {
                case Interior.Civic: return new Color(.15f, .29f, .47f);
                case Interior.Reading: return new Color(.26f, .45f, .34f);
                case Interior.Paneling: return new Color(.61f, .38f, .23f);
                case Interior.Gallery: return new Color(.68f, .32f, .21f);
                case Interior.Drafting: return new Color(.21f, .42f, .49f);
                case Interior.Ledger: return new Color(.4f, .45f, .22f);
                case Interior.Clinical: return new Color(.41f, .73f, .68f);
                case Interior.School: return new Color(.84f, .61f, .22f);
                default: return dye;
            }
        }

        // A shared partition can have two completely different faces. Split a long wall
        // at room boundaries, and each finish at the head, sill and jambs of every opening.
        private static void WallFinish(PlanKit kit, BuildingPlan p, PlanWall w, Piece pc, int side)
        {
            float deck = p.FloorY(w.Floor), top = p.FloorHeight - p.SlabThickness - .014f;
            float lo = Mathf.Max(.014f, pc.V0 - deck), hi = Mathf.Min(top, pc.V1 - deck);
            if (hi < lo + .01f) return;
            bool along = w.AlongX;
            float start = along ? Mathf.Min(w.X0, w.X1) : Mathf.Min(w.Z0, w.Z1);
            float across = (along ? w.Z0 : w.X0) + side * (w.Thickness * .5f + .06f);
            Vector3 face = along ? new Vector3(0, 0, side) : new Vector3(side, 0, 0);
            Vector3 right = Vector3.Cross(Vector3.up, face);
            foreach (PlanRoom r in p.Rooms)
            {
                if (r.Floor != w.Floor || across < (along ? r.Z0 : r.X0) || across > (along ? r.Z1 : r.X1)) continue;
                float a = Mathf.Max(pc.U0 + start, along ? r.X0 : r.Z0);
                float b = Mathf.Min(pc.U1 + start, along ? r.X1 : r.Z1);
                if (b < a + .04f) continue;
                float length = b - a;
                Vector3 centre = (along ? new Vector3((a + b) * .5f, deck, w.Z0) : new Vector3(w.X0, deck, (a + b) * .5f)) +
                    face * (w.Thickness * .5f);
                int tone = Scheme(p, r);
                Interior style = InteriorFor(p, r);
                Color enamel = Palette(style, Enamels[tone % Enamels.Length]);
                bool bath = Washroom(r), kitchen = Galley(r) && r.Function != "living kitchen", trade = Workroom(r);
                bool tile = bath || kitchen;
                bool full = !tile && !trade && ((tone >> 4) & 3) == (along ? 0 : 2) + (side < 0 ? 1 : 0);
                float rail = bath ? 1.65f : kitchen ? 1.41f : trade ? 1.09f : (tone & 1) == 1 ? .94f : 1.15f;
                Color wash = Color.Lerp(Color.white, enamel, full ? .73f : trade ? .14f : .07f);
                Color basecoat = Color.Lerp(enamel, Color.white, bath ? .23f : kitchen ? .38f : trade ? .1f : .2f);

                bool paneled = style == Interior.Reading || style == Interior.Paneling;
                bool stripe = style == Interior.Drafting || style == Interior.Clinical || style == Interior.Service;
                if (paneled)
                {
                    rail = style == Interior.Reading ? 1.33f : .89f;
                    wash = Color.Lerp(Color.white, enamel, style == Interior.Reading ? .82f : .29f);
                    basecoat = new Color(.81f, .64f, .47f);
                }
                else if (style == Interior.Civic)
                {
                    rail = 1.23f;
                    wash = new Color(1f, .94f, .78f);
                    basecoat = enamel;
                }
                else if (style == Interior.Gallery || style == Interior.Ledger)
                {
                    rail = .36f;
                    wash = Color.Lerp(Color.white, enamel, along == (style == Interior.Gallery) ? .89f : .15f);
                }
                else if (stripe) rail = style == Interior.Clinical ? 1.22f : .77f;

                void Band(M paint, float bottom, float high, float depth, Color lower, Color upper,
                    float offset = 0f, float width = 0f)
                {
                    float y0 = Mathf.Max(lo, bottom), y1 = Mathf.Min(hi, high);
                    if (y1 < y0 + .001f) return;
                    MeshBuilder mesh = kit[paint];
                    Vector3 pos = centre + face * depth + right * offset;
                    Vector3 u = right * ((width > 0f ? width : length) * .5f);
                    Vector3 foot = pos + Vector3.up * y0, head = pos + Vector3.up * y1;
                    int i = mesh.Vertex(foot - u, face, lower);
                    mesh.Vertex(foot + u, face, lower);
                    mesh.Vertex(head + u, face, upper);
                    mesh.Vertex(head - u, face, upper);
                    mesh.Triangle(i, i + 1, i + 2);
                    mesh.Triangle(i, i + 2, i + 3);
                }

                Band(Plaster, rail, top, .003f, wash, wash * .90f);
                Band(paneled ? Wood : tile || style == Interior.Clinical ? Tiles : Plaster, .12f, rail, .006f, basecoat * .76f, basecoat);
                Band(Trim, rail - .033f, rail + .014f, .009f, enamel * .55f, Color.Lerp(enamel, Color.white, .45f));
                if (!p.DomesticRevision) Band(Wood, .012f, .13f, .012f, Color.gray, Color.white);
                if (paneled || style == Interior.Civic)
                {
                    // Narrow stiles between the skirting and cap. Each is wholly inside
                    // the current wall fragment, including over a sill and below a lintel.
                    Color gold = new Color(.95f, .71f, .34f);
                    Color edge = paneled ? basecoat * .55f : enamel * .55f;
                    int bays = Mathf.Max(1, Mathf.RoundToInt(length / (paneled ? .64f : 1.14f)));
                    for (int j = 1; j < bays; j++)
                        Band(paneled ? Wood : Trim, .13f, rail - .03f, .011f, edge, edge, length * (j / (float)bays - .5f), .04f);
                    Band(Trim, rail - .095f, rail - .077f, .012f, gold, gold);
                    Band(Trim, top - .14f, top, .007f, edge, edge * .8f);
                    Band(Trim, top - .17f, top - .15f, .007f, gold, gold);
                }
                else if (stripe)
                {
                    Band(Trim, rail + .038f, rail + .108f, .009f, enamel, enamel);
                    Band(Trim, top - .066f, top, .008f, enamel, enamel * .65f);
                }
                else if (bath || trade) Band(Trim, rail - .102f, rail - .078f, .009f, enamel * .66f, enamel);
                else if (hi > top - .02f) Band(Trim, top - .082f, top, .006f, wash * .75f, Color.white);
                if (lo < .16f && !tile && length > .72f && ((tone + (int)(a * 4)) & 3) == 0)
                    Scuffs(kit[Plaster], centre + face * .009f, right, length, basecoat, tone);
            }
        }

        private static void Scuffs(MeshBuilder m, Vector3 at, Vector3 right, float width, Color color, int tone)
        {
            // Paint rubbed off by furniture and boots. Broken edges stay just above the baseboard.
            for (int i = 0; i < 6; i++)
            {
                float u = (((tone >> (i * 3)) & 15) / 15f - .5f) * .64f;
                float h = .17f + ((tone >> (i + 2)) & 15) * .009f;
                Vector3 p = at + right * (u * width) + Vector3.up * h;
                Vector3 end = p + right * (.04f + .014f * i) + Vector3.up * .016f;
                m.Color = color * (i % 3 == 0 ? .97f : .54f);
                m.Tri(p, end, p + right * .018f + Vector3.up * (.01f + .003f * i));
            }
        }

        private static void RoomDisplays(PlanKit kit, BuildingPlan plan, int floor)
        {
            var taken = new List<WallPatch>(kit.Walls(plan, floor));
            bool Available(WallPatch candidate)
            {
                foreach (WallPatch patch in taken)
                    if (patch.Meets(candidate, WallSpace.Gap)) return false;
                return true;
            }

            foreach (PlanDecor d in plan.Decor)
                if (d.Floor == floor && d.Kind == "picture" && WallSpace.Picture(plan, d, out var picture)) taken.Add(picture);
            foreach (PlanRoom room in plan.Rooms)
            {
                if (room.Floor != floor || Washroom(room) || room.Name == "Lobby" || room.Function == "warehouse") continue;
                float area = (room.X1 - room.X0) * (room.Z1 - room.Z0);
                if (area < 10f) continue;
                int seed = Scheme(plan, room);
                bool hall = StairHall(room);
                int count = hall ? 2 : Workroom(room) ? (area > 24f ? 2 : 1) : area > 42f ? 3 : area > 24f ? 2 : 1;
                // Prefer the long wall of a room. A wall display needs the same reservations as a picture.
                for (int attempt = 0; attempt < 4 && count > 0; attempt++)
                {
                    int edge = hall ? (attempt + 1) & 3 : (attempt + (seed >> 5)) & 3;
                    bool horizontal = (edge & 1) == 0;
                    int side = edge < 2 ? 1 : -1;
                    float left = horizontal ? room.X0 : room.Z0, length = (horizontal ? room.X1 : room.Z1) - left;
                    float axis = edge == 0 ? room.Z0 : edge == 1 ? room.X0 : edge == 2 ? room.Z1 : room.X1;
                    float width = Workroom(room) || hall ? 1.92f : Galley(room) ? 1.23f : 1.54f;
                    if (length < width + .32f) continue;
                    bool done = false;
                    foreach (PlanWall wall in plan.Walls)
                    {
                        if (wall.Floor != floor || wall.AlongX != horizontal) continue;
                        float plane = horizontal ? wall.Z0 : wall.X0;
                        if (Mathf.Abs(plane + side * wall.Thickness * .5f - axis) > .18f) continue;
                        float start = horizontal ? Mathf.Min(wall.X0, wall.X1) : Mathf.Min(wall.Z0, wall.Z1);
                        for (int j = 0; j < 5; j++)
                        {
                            float mid = left + length * .5f + ((j + 1) / 2) * (j % 2 == 0 ? 1 : -1) * (length - width - .32f) * .25f;
                            if (hall && !horizontal && j == 0 && length >= 8) mid = room.Z1 - 2.45f;
                            var proposed = new WallPatch(wall, side, mid - start, width, 1.36f, 2.45f, "room display", true);
                            if (proposed.From < .14f || proposed.To > wall.Length - .14f) continue;
                            if (!Available(proposed)) continue;
                            Interior style = InteriorFor(plan, room);
                            // A reading room with enough uninterrupted wall has two shallow book displays.
                            // Reserve the entire span. On a shorter wall the central plaque still fits.
                            if (style == Interior.Reading && (count == 2 || area <= 24f) &&
                                mid - left >= 2.42f && left + length - mid >= 2.42f)
                            {
                                var shelves = new WallPatch(wall, side, mid - start, 4.52f, 1.36f, 2.45f, "library display", true);
                                if (shelves.From >= .14f && shelves.To <= wall.Length - .14f && Available(shelves))
                                    proposed = shelves;
                            }
                            Vector3 n = horizontal ? Vector3.forward * side : Vector3.right * side;
                            Vector3 at = horizontal ? new Vector3(mid, plan.FloorY(floor), plane) : new Vector3(plane, plan.FloorY(floor), mid);
                            Display(kit, room, style, at + n * (wall.Thickness * .5f), n, proposed.To - proposed.From, seed, count);
                            taken.Add(proposed);
                            count--;
                            done = true;
                            break;
                        }
                        if (done) break;
                    }
                }
            }
        }
    }
}
