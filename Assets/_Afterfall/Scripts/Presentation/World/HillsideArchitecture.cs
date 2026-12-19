using Afterfall.Domain.World;
using Afterfall.Presentation.Art;
using UnityEngine;

namespace Afterfall.Presentation
{
    /// <summary>Detail shared by the streamed block and its walk-in replacement.</summary>
    internal static class HillsideArchitecture
    {
        private static readonly Color Bronze = new Color(.19f, .105f, .057f);
        private static readonly Color Limestone = new Color(.72f, .65f, .49f);
        private static readonly Color Rail = new Color(.055f, .072f, .079f);
        private static readonly Color Copper = new Color(.046f, .21f, .195f);

        internal static bool HasAwning(Programme use) =>
            use == Programme.Store || use == Programme.Pub || use == Programme.MarketHall;

        // All pieces are part of the same vertex-coloured facade mesh. No objects per window.
        internal static void Build(MeshBuilder mesh, int style, float width, float depth, float top, int floors,
            bool pitched, Programme use, bool far = false)
        {
            float x = width * .5f, z = depth * .5f;
            int form = (style >> 12) & 3;
            Color accent = Frontage.Trim(style);
            const float pitch = BuildingPlans.CityFloorHeight;
            void Panel(Color c, float px, float py, float pz, float w, float h, float d)
            {
                mesh.Color = c;
                mesh.Box(new Vector3(px, py, pz), new Vector3(w, h, d));
            }
            if (!far && floors >= 2)
            {
                // Give party walls and the ends of blocks a street-facing elevation
                // too. These mouldings stop above the pavement and below the eaves.
                Color stone = Color.Lerp(Limestone, accent, .36f);
                float parapet = top - (pitched ? .89f : .21f);
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float edge = sign * (x + .088f);
                    Panel(stone, edge, .22f, 0, .185f, .55f, depth);
                    Panel(accent, edge, parapet, 0, .26f, .23f, depth + .26f);
                    Panel(stone, edge, pitch, 0, .23f, .27f, depth + .06f);
                    Panel(stone, 0, pitch, sign * (z + .09f), width, .27f, .19f);
                    if (pitched)
                    {
                        for (float bay = -z + BuildingPlans.BayOffset(depth) + 1.8f; bay < z - 1; bay += pitch)
                        {
                            Panel(stone, edge, pitch + .88f, bay, .31f, .14f, 1.91f);
                            Panel(stone, edge, pitch + 2.69f, bay, .27f, .22f, 1.91f);
                            if (form > 1)
                            {
                                Panel(accent, edge, pitch + 1.75f, bay - 1.06f, .18f, 1.6f, .39f);
                                Panel(accent, edge, pitch + 1.75f, bay + 1.06f, .18f, 1.6f, .39f);
                            }
                        }
                    }
                    else if (form == 0 || form == 3)
                    {
                        for (int corner = -1; corner <= 1; corner += 2)
                            Panel(form == 0 ? stone : accent, edge, parapet * .5f, corner * (z - .36f),
                                .29f, parapet, .7f);
                    }
                    else if (floors < 9)
                    {
                        for (int i = 2; i < floors; i++)
                            Panel(form == 1 ? stone : accent, edge, i * pitch, 0, .23f, .36f, depth);
                    }
                }
            }
            if (pitched)
            {
                if (far) return;
                // Painted fascia, gutters, downpipes and upper window boxes.
                Panel(accent, 0, top - .84f, z + .15f, width + .26f, .16f, .29f);
                Panel(Rail, x - .26f, (top - .9f) * .5f, z + .15f, .11f, top - .9f, .13f);
                if (form == 0) return;
                float bay = -x + BuildingPlans.BayOffset(width) + 1.8f;
                for (; bay < x - 1; bay += 3.6f)
                {
                    float y = pitch + .86f;
                    Panel(accent, bay, y, z + .16f, 1.55f, .21f, .33f);
                    if (form == 1)
                    {
                        Panel(new Color(.092f, .18f, .055f), bay, y + .14f, z + .18f, 1.34f, .15f, .23f);
                        Panel(Limestone, bay + .31f, y + .26f, z + .18f, .44f, .12f, .22f);
                    }
                    else
                    {
                        for (int side = -1; side <= 1; side += 2)
                            Panel(accent, bay + side * .99f, y + .9f, z + .056f, .33f, 1.64f, .12f);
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
                if (far) return;
                // Fins and spandrels sit at the slab and bay lines, clear of glazing.
                for (int side = -1; side <= 1; side += 2)
                {
                    if (form == 0 || form == 3)
                        for (float u = -x + pitch; u < x - .6f; u += pitch)
                            Panel(form == 0 ? Bronze : accent, u, top * .5f + 1.9f, side * (z + .25f), .62f, top - 3.8f, .46f);
                    if (form == 2 || form == 1)
                        for (int i = 1; i < floors; i++)
                        {
                            Panel(form == 2 ? Copper : Bronze, 0, pitch * i + .1f, side * (z + .14f), width, .89f, .32f);
                            Panel(form == 2 ? Copper : Limestone, side * (x + .14f), pitch * i + .1f, 0, .32f, .89f, depth);
                        }
                }
            }
            if (far || floors < 3) return;
            if (use == Programme.TownHall)
            {
                Panel(Limestone, 0, top + 2, 0, 6, 6, 6);
                Panel(Copper, 0, top + 5.1f, 0, 7, .55f, 7);
                mesh.Color = Copper;
                mesh.Cylinder(Vector3.up * (top + 5.3f), Vector3.up * (top + 9), 4.3f, .24f, 4);
                for (int side = -1; side <= 1; side += 2)
                {
                    Panel(Rail, 0, top + 2.35f, side * 3.05f, 3.4f, 3.4f, .15f);
                    Panel(Limestone, 0, top + 2.35f, side * 3.15f, 3.12f, 3.12f, .1f);
                    Panel(Rail, .42f, top + 2.35f, side * 3.24f, 1, .15f, .12f);
                    Panel(Rail, 0, top + 2.94f, side * 3.24f, .12f, 1.22f, .12f);
                }
            }
            if (use == Programme.Flats || use == Programme.Hotel || floors >= 9 && form == 3)
            {
                float first = -x + BuildingPlans.BayOffset(width) + 1.8f;
                for (int floor = 1; floor < floors; floor++)
                {
                    float y = floor * pitch + .2f;
                    for (float bay = first + (form == 2 && (floor & 1) == 0 ? pitch : 0); bay < x - 1.25f; bay += 7.2f)
                    {
                        Panel(Limestone, bay, y, z + .59f, 3.18f, .18f, 1.24f);
                        Panel(accent, bay, y + .58f, z + 1.14f, 3.08f, .96f, .12f);
                        Panel(Rail, bay, y + 1.1f, z + 1.14f, 3.14f, .08f, .17f);
                        for (int side = -1; side <= 1; side += 2)
                            Panel(accent, bay + side * 1.5f, y + .58f, z + .59f, .12f, .96f, 1.1f);
                    }
                }
            }
            if (HasAwning(use))
            {
                Color striped = use == Programme.Pub ? Copper : accent;
                int n = Mathf.CeilToInt(width / .76f);
                float span = width / n;
                for (int i = 0; i < n; i++)
                {
                    mesh.Color = i % 2 == 0 ? striped : Limestone;
                    float u = -x + span * (i + .5f);
                    mesh.Box(new Vector3(u, 3.13f, z + .78f), new Vector3(span, .085f, 1.68f), Quaternion.Euler(17, 0, 0));
                    mesh.Box(new Vector3(u, 2.76f, z + 1.54f), new Vector3(span, .26f, .085f));
                }
                Panel(Rail, x - 1.05f, 4.6f, z + .73f, .1f, .1f, 1.53f);
                Panel(striped, x - 1.05f, 3.98f, z + .92f, .18f, 1.14f, 1.08f);
                Panel(Limestone, x - 1.05f, 4.02f, z + .92f, .2f, .15f, .91f);
            }
        }
    }
}
