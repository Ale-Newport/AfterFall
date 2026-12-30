using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        private static void FloorField(PlanKit kit, MeshBuilder floor, BuildingPlan p, PlanRoom room, Rect area, float y)
        {
            // The original slab remains under this finish. Darken the meeting of wall and floor,
            // in the floor mesh itself, without a second layer over the walkable surface.
            Color field = floor.Color;
            floor.Box(new Vector3(area.center.x, y + .003f, area.center.y), new Vector3(area.width, .006f, area.height));
            float reach = Mathf.Min(.41f, Mathf.Min(area.width, area.height) * .28f);
            int Loop(float inset, Color c)
            {
                float a = area.xMin + inset, b = area.xMax - inset, u = area.yMin + inset, v = area.yMax - inset;
                int start = floor.Vertex(new Vector3(a, y + .012f, u), Vector3.up, c);
                floor.Vertex(new Vector3(a, y + .012f, v), Vector3.up, c);
                floor.Vertex(new Vector3(b, y + .012f, v), Vector3.up, c);
                floor.Vertex(new Vector3(b, y + .012f, u), Vector3.up, c);
                return start;
            }
            Color edge = new Color(field.r * .61f, field.g * .60f, field.b * .58f, field.a);
            int outside = Loop(0, edge);
            int Border(float inset, Color c)
            {
                int nextLoop = Loop(inset, c);
                for (int i = 0; i < 4; i++)
                {
                    int next = (i + 1) % 4;
                    floor.Triangle(outside + i, outside + next, nextLoop + i);
                    floor.Triangle(nextLoop + i, outside + next, nextLoop + next);
                }
                outside = nextLoop;
                return nextLoop;
            }
            Interior style = InteriorFor(p, room);
            if ((style == Interior.Civic || style == Interior.Reading) && reach > .36f)
            {
                // Inset border in the floor mesh, including the returns beside doors.
                Color rim = Palette(style, field);
                Border(.22f, field);
                outside = Loop(.22f, rim);
                Border(.33f, rim);
                outside = Loop(.33f, field);
            }
            int inside = Border(reach, field);
            floor.Triangle(inside, inside + 1, inside + 2);
            floor.Triangle(inside, inside + 2, inside + 3);
            if (area.width < 3.45f || area.height < 3.45f) return;
            Runner(kit, p, room, area, y, false);
        }

        private static void Runner(PlanKit kit, BuildingPlan p, PlanRoom room, Rect area, float y, bool hall)
        {
            if (!hall && room.Function != "living kitchen" && room.Function != "main bedroom" && room.Function != "hotel room" &&
                room.Function != "office" && room.Function != "studio" && room.Function != "study" &&
                !room.Name.EndsWith("study", System.StringComparison.OrdinalIgnoreCase)) return;

            // One textile field unites a group, with low contrast on contract carpet.
            // Keep the edge clear of the doorway and any mat already in the plan.
            foreach (PlanDecor d in p.Decor)
                if (d.Floor == room.Floor && d.Kind == "rug" && area.Contains(new Vector2(d.X, d.Z))) return;
            int scheme = Scheme(p, room);
            Interior style = InteriorFor(p, room);
            bool office = hall || room.Function == "office";
            if (style == Interior.Drafting || style == Interior.Ledger) return;
            float halfX = Mathf.Min(hall ? 1.46f : office ? 4.6f : 2.45f, area.width * .5f - .74f);
            float halfZ = Mathf.Min(office ? 3.2f : 1.94f, area.height * .5f - .74f);
            Vector3 centre = new Vector3(area.center.x, y + .017f, area.center.y);
            MeshBuilder rug = kit[style == Interior.Gallery ? FabricOf(1) : style == Interior.Paneling ? FabricOf(3) : Fabric];
            Color dye = Palette(style, Enamels[scheme % Enamels.Length]);
            void Strip(float x, float z, float w, float depth, Color c, float up)
            {
                Vector3 m = centre + new Vector3(x, up, z);
                Vector3 a = Vector3.right * (w * .5f), b = Vector3.forward * (depth * .5f);
                rug.Color = c;
                rug.Quad(m - a - b, m - a + b, m + a + b, m + a - b);
            }
            float w = halfX * 2f, length = halfZ * 2f;
            Strip(0, 0, w, length, Color.Lerp(dye, Color.white, office ? .28f : .45f), 0);
            for (int i = -1; i < 2; i += 2)
            {
                Strip(i * (halfX - .09f), 0, .085f, length - .09f, dye, .001f);
                Strip(0, i * (halfZ - .09f), w - .27f, .085f, dye, .001f);
                if (office && style != Interior.Gallery) continue;
                Strip(0, i * (halfZ - .174f), w - .36f, .018f, Paper, .001f);
                for (int j = -4; j < 5; j++)
                {
                    float offset = j * (halfX - .25f) * .22f;
                    Vector3 middle = centre + new Vector3(offset, .002f, i * (halfZ - .31f));
                    rug.Color = j % 2 == 0 ? dye : Paper;
                    Vector3 dx = Vector3.right * .125f, dz = Vector3.forward * .08f;
                    rug.Quad(middle - dx, middle + dz, middle + dx, middle - dz);
                }
            }
            rug.Color = Color.white;
        }

        // Wayfinding follows the real banks of searchable shelves. The clear height
        // below a sign exceeds the door head. Nothing is placed on a navigation path.
        private static void AisleSigns(PlanKit kit, BuildingPlan p, int floor)
        {
            int aisle = 0;
            foreach (PlanFixture shelf in p.Fixtures)
            {
                if (shelf.DefId != "loot_shelf" || (floor >= 0 && shelf.Floor != floor)) continue;
                PlanRoom room = p.RoomAt(shelf.Floor, shelf.X, shelf.Z);
                if (room == null || room.Function != "shop" && room.Name != "Shop" && room.Name != "Sales floor") continue;
                if (shelf.X < room.X0 + 1.1f || shelf.X > room.X1 - 1.1f || shelf.Z < room.Z0 + 1.1f || shelf.Z > room.Z1 - 1.1f) continue;
                if (++aisle % 2 == 0) continue;
                Quaternion turn = Quaternion.Euler(0, shelf.Yaw, 0);
                float y = p.FloorY(shelf.Floor);
                Vector3 at = new Vector3(shelf.X, y + 2.54f, shelf.Z);
                MeshBuilder panel = kit[Trim];
                panel.Color = Enamels[Scheme(p, room) % Enamels.Length] * .76f;
                panel.Box(at, new Vector3(1.13f, .36f, .04f), turn);
                float drop = p.FloorHeight - p.SlabThickness - 2.72f;
                for (int i = -1; i <= 1; i += 2)
                {
                    if (drop > .02f) panel.Box(at + turn * new Vector3(.375f * i, .18f + drop * .5f, 0), new Vector3(.014f, drop, .014f));
                    Vector3 n = turn * Vector3.forward * i;
                    Lettering(kit, "AISLE " + ((aisle + 1) / 2), at + n * .023f, n, .178f);
                }
            }
        }
    }
}
