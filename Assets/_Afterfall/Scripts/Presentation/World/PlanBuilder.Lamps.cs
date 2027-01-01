using Afterfall.Domain.World;
using UnityEngine;

namespace Afterfall.Presentation
{
    internal static partial class PlanBuilder
    {
        private static M LampGlass => new M(Art.Surface.Plain, Color.white, look: CityLook.RoomLamp);

        // Three sloping stays carry the brass ring. The lower lip and finial
        // follow the glass profile and stay opaque when the circuit is live.
        internal static void Pendant(PlanKit kit, Vector3 at, bool library)
        {
            MeshBuilder metal = kit[Trim], glass = kit[LampGlass];
            Vector3 Below(float distance) => at - Vector3.up * distance;
            metal.Color = library ? Sun : Sail;
            metal.Cylinder(Below(.036f), at, .101f, .172f, 16);
            metal.Cylinder(Below(.066f), Below(.036f), .049f, .069f, 12);
            for (int i = 0; i < 3; i++)
            {
                float angle = i * Mathf.PI * 2 / 3;
                Vector3 radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                metal.Cylinder(Below(.304f) + radial * .306f, Below(.047f) + radial * .051f, .009f, .007f, 6, true, false, false);
            }
            Color opal = new Color(.94f, .87f, .73f);
            glass.Color = opal;
            glass.Cylinder(Below(.288f), Below(.241f), .307f, .177f, 24, true, false, true);
            Band(metal, Below(.311f), Below(.285f), Vector3.up, .354f, .318f, metal.Color, 24);
            Band(metal, Below(.336f), Below(.311f), Vector3.up, .346f, .354f,
                library ? new Color(.08f, .32f, .23f) : Ink, 24);
            Band(metal, Below(.346f), Below(.336f), Vector3.up, .327f, .346f, metal.Color, 24);
            Band(glass, Below(.409f), Below(.346f), Vector3.up, .245f, .327f, opal, 24);
            Band(glass, Below(.449f), Below(.409f), Vector3.up, .069f, .245f, opal, 24);
            metal.Cylinder(Below(.465f), Below(.446f), .046f, .089f, 16);
            metal.Cylinder(Below(.504f), Below(.465f), .011f, .027f, 10);
            metal.Color = glass.Color = Color.white;
        }

        /// <summary>
        /// The ceiling lamps of a storey (or of all, -1): strip lights in offices and shops, wide drums in a lobby, a glass bowl
        /// at home. One over a dining table is drawn with the table. Their glass burns while the room is lit.
        /// </summary>
        private static void CeilingLamps(PlanKit kit, BuildingPlan p, int only)
        {
            for (int f = Mathf.Max(only, 0); f <= (only < 0 ? p.Floors - 1 : only); f++)
                foreach (RoomLamp lamp in RoomLight.Lamps(p, f))
                {
                    if (lamp.OverTable) continue;
                    PlanRoom r = lamp.Room;
                    var at = new Vector3(lamp.X, p.FloorY(f + 1) - p.SlabThickness - 0.012f, lamp.Z);
                    MeshBuilder glass = kit[LampGlass], metal = kit[Trim];
                    glass.Color = new Color(0.86f, 0.84f, 0.78f, 1f);
                    metal.Color = new Color(0.9f, 0.9f, 0.9f, 1f);
                    float across = Mathf.Min(Mathf.Abs(r.X1 - r.X0), Mathf.Abs(r.Z1 - r.Z0));
                    if (r.Name == "Lobby")
                    {
                        metal.Color = new Color(0.4f, 0.31f, 0.19f, 1f);
                        metal.Cylinder(at + Vector3.down * 0.05f, at, 0.44f, 0.4f, 20);
                        glass.Cylinder(at + Vector3.down * 0.2f, at + Vector3.down * 0.05f, 0.36f, 0.41f, 20);
                    }
                    else if (r.Function == "suite" && (p.Use == Programme.Library || p.Use == Programme.TownHall) &&
                        across > 3f && p.FloorHeight - p.SlabThickness >= 2.8f)
                        Pendant(kit, at, p.Use == Programme.Library);
                    else if ((r.Function == "hotel room" || r.Function == "front room" || r.Function == "main bedroom") &&
                        across > 2.8f && p.FloorHeight - p.SlabThickness >= 2.74f)
                    {
                        // Opal glass on an antique brass drop. The rim and the
                        // finial share the trim batch. Only the diffuser lights.
                        Color brass = new Color(.72f, .51f, .24f);
                        float radius = r.Function == "hotel room" ? .277f : .223f;
                        Vector3 Below(float d) => at + Vector3.down * d;
                        metal.Color = brass * .65f;
                        metal.Cylinder(Below(.041f), at, .071f, .114f, 16);
                        metal.Cylinder(Below(.195f), Below(.041f), .012f, .012f, 8);
                        metal.Color = brass;
                        metal.Cylinder(Below(.211f), Below(.172f), radius, radius * .86f, 20);
                        glass.Cylinder(Below(.286f), Below(.211f), radius * .846f, radius * .975f, 20, true, false, false);
                        glass.Cylinder(Below(.323f), Below(.286f), .045f, radius * .846f, 20, true, false, false);
                        metal.Cylinder(Below(.333f), Below(.315f), .035f, .087f, 12);
                        metal.Cylinder(Below(.353f), Below(.33f), .013f, .019f, 8);
                    }
                    else if (Offices(p) || r.Name == "Shop" || p.Use == Programme.MarketHall)
                    {
                        // A strip light along the room.
                        bool alongX = Mathf.Abs(r.X1 - r.X0) >= Mathf.Abs(r.Z1 - r.Z0);
                        Vector3 size = alongX ? new Vector3(1.26f, 0.06f, 0.3f) : new Vector3(0.3f, 0.06f, 1.26f);
                        metal.Box(at + Vector3.down * 0.03f, size);
                        glass.Box(at + Vector3.down * 0.068f, alongX ? new Vector3(1.18f, 0.03f, 0.22f) : new Vector3(0.22f, 0.03f, 1.18f));
                        metal.Color = new Color(.53f, .56f, .57f);
                        Vector3 along = alongX ? Vector3.right : Vector3.forward;
                        Vector3 brace = alongX ? new Vector3(.012f, .028f, .24f) : new Vector3(.24f, .028f, .012f);
                        for (int i = -4; i <= 4; i++)
                            metal.Box(at + along * (i * .127f) + Vector3.down * .078f, brace);
                    }
                    else
                    {
                        float size = across < 2f ? 0.13f : 0.19f;
                        metal.Cylinder(at + Vector3.down * 0.025f, at, size * 1.12f, size * 1.06f, 16);
                        glass.Cylinder(at + Vector3.down * 0.075f, at + Vector3.down * 0.025f, size * 0.86f, size, 16);
                        glass.Cylinder(at + Vector3.down * 0.105f, at + Vector3.down * 0.075f, size * 0.5f, size * 0.86f, 16);
                    }
                }
        }
    }
}
