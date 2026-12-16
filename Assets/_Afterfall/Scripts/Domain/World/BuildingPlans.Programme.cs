using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>High variant bits are part of the plan id. The lower four still encode tint and retail.</summary>
    public enum Programme
    {
        Standard, MarketHall, Hospital, School, Library, TownHall, FireStation, PoliceStation, Terminal,
        Hostel, Works, Barracks, Clinic, Hotel, Pub, Flats, Store
    }

    public static partial class BuildingPlans
    {
        private static readonly string[] ProgrammeNames =
        {
            "", "Arcade", "Hospital", "School", "Library", "Town Hall", "Fire Station", "Police Station",
            "Air Terminal", "Lodge", "Workshops", "Barracks", "Clinic", "Hotel", "Public House", "Court", "Stores"
        };

        // Entries run from the stair lobby outwards, first along the front, then along the back.
        private static string[] Schedule(Programme programme, int floor)
        {
            string rooms;
            switch (programme)
            {
                case Programme.MarketHall:
                    rooms = floor == 0 ? "Grocer|Pharmacy|Hardware|Loading|Stock|Washrooms" :
                        floor == 1 ? "Outfitters|Bookshop|Electronics|Furniture|Stock|Office" :
                        floor == 2 ? "Café|Restaurant|Kitchen|Pantry|Washrooms|Break room" : "Office|Records|Plant|Break room";
                    break;
                case Programme.Hospital:
                    rooms = floor == 0 ? "Reception|Waiting|Pharmacy|Consulting|Treatment|Washrooms" :
                        floor == 1 ? "Consulting|Treatment|Treatment|Supply|Break room|Washrooms" :
                        "Ward|Ward|Ward|Nurses|Supply|Washrooms";
                    break;
                case Programme.Clinic:
                    rooms = floor == 0 ? "Reception|Waiting|Consulting|Treatment|Pharmacy|Washrooms" :
                        "Consulting|Treatment|Break room|Records";
                    break;
                case Programme.School:
                    rooms = floor == 0 ? "Reception|Dining|Kitchen|Washrooms" : "Classroom|Classroom|Classroom|Library|Staff|Washrooms";
                    break;
                case Programme.Library:
                    rooms = floor == 0 ? "Reception|Reading|Library|Washrooms" : "Library|Library|Records|Office";
                    break;
                case Programme.TownHall:
                    rooms = floor == 0 ? "Reception|Waiting|Council|Washrooms" : "Office|Office|Records|Staff";
                    break;
                case Programme.FireStation:
                    rooms = floor == 0 ? "Dispatch|Equipment|Maintenance|Changing" :
                        floor == 1 ? "Kitchen|Dining|Break room|Washrooms" : "Bunks|Bunks|Office|Changing";
                    break;
                case Programme.PoliceStation:
                    rooms = floor == 0 ? "Reception|Waiting|Interview|Interview|Office|Washrooms" :
                        floor == 1 ? "Office|Office|Records|Staff" : "Custody|Interview|Equipment|Changing";
                    break;
                case Programme.Terminal:
                    rooms = floor == 0 ? "Tickets|Check-in|Baggage|Baggage|Staff|Washrooms" :
                        floor == 1 ? "Waiting|Café|Kitchen|Washrooms" : "Office|Dispatch|Break room|Plant";
                    break;
                case Programme.Works:
                    rooms = floor == 0 ? "Loading|Equipment|Maintenance|Stock" : "Office|Changing|Break room|Washrooms";
                    break;
                case Programme.Barracks:
                    rooms = floor == 0 ? "Reception|Dining|Kitchen|Supply" :
                        floor == 1 ? "Bunks|Bunks|Changing|Washrooms" : "Classroom|Clinic|Staff|Office";
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(programme));
            }
            return rooms.Split('|');
        }

        private static void PublicFloor(BuildingPlan p, int f, PlanWall core, float x0, float x1, float inZ)
        {
            string[] rooms = Schedule(p.Use, f);
            int count = rooms.Length / 2;
            float hall = p.Use == Programme.MarketHall || p.Use == Programme.Terminal ? 2.1f : 1.3f;
            Door(core, inZ, 2f, 2.4f);
            Room(p, f, hall > 2f ? "Concourse" : "Corridor", x0, -hall, x1, hall, "tiles");
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? 1 : -1;
                float z0 = side == 0 ? hall : -inZ, z1 = side == 0 ? inZ : -hall;
                PlanWall wall = Wall(p, f, x0, sign * hall, x1, sign * hall, Part, false);
                float left = x0;
                for (int i = 0; i < count; i++)
                {
                    // Snap dividers to facade bay boundaries so a partition cannot end in glazing.
                    float target = x0 + (x1 - x0) * (i + 1) / count;
                    float right = i + 1 == count ? x1 :
                        -p.Width / 2 + CityBay * (float)Math.Round((target + p.Width / 2) / CityBay);
                    if (i + 1 < count) Wall(p, f, right, z0, right, z1, Part, false);
                    int index = i + side * count;
                    string key = $"f{f}:suite{index}:";
                    string use = rooms[index];
                    float mid = (left + right) * 0.5f;
                    Door(wall, mid - x0, 1.8f, 2.3f);
                    Fixture(p, key + "door", f, "door_interior", mid, sign * hall, side == 0 ? 0 : 180);
                    Room(p, f, use, left, z0, right, z1, use == "Library" || use == "Office" ? "planks" : "tiles");
                    if (p.InteriorRevision == 3) p.Rooms[p.Rooms.Count - 1].Function = "suite";
                    float back = sign * (inZ - 0.6f);
                    float face = side == 0 ? 180f : 0f;
                    float flank = sign * (hall + 2.4f);
                    void Store(string id, string def, string table, float x, float z, float yaw) =>
                        Container(p, key + id, f, "loot_" + def, table, x, z, yaw);
                    void Desk()
                    {
                        Store("desk", "desk", "office", left + 1.65f, back, face);
                        Decor(p, f, "chair", left + 1.65f, back - sign * 1.3f, 180 - face);
                        Store("files", "locker", "office", right - .6f, flank, 270);
                    }
                    switch (use)
                    {
                        case "Kitchen":
                        case "Pantry":
                            Store("cold", "fridge", "fridge", left + .6f, flank, 90);
                            Store("food", "cabinet", "kitchen", right - .6f, flank, 270);
                            Decor(p, f, "kitchen", mid, back, face);
                            break;
                        case "Washrooms":
                        case "Changing":
                            Store("basin", "sink", "bathroom", left + .6f, flank, 90);
                            Decor(p, f, "toilet", left + 1.2f, back, face);
                            if (use == "Changing") Store("lockers", "locker", "wardrobe", right - .6f, flank, 270);
                            else Decor(p, f, "toilet", right - 1.2f, back, face);
                            break;
                        case "Café":
                        case "Dining":
                        case "Restaurant":
                        case "Break room":
                            Decor(p, f, "dining", left + 2, flank, 0);
                            Decor(p, f, "dining", right - 2, back - sign * 1.7f, 90);
                            Store("bar", "counter", "counter", mid, back, face);
                            break;
                        case "Bunks":
                        case "Ward":
                        case "Treatment":
                        case "Clinic":
                        case "Custody":
                            Fixture(p, key + "bed", f, "bed_double", left + 1.5f, back - sign, face);
                            Store("drawer", "drawers", "general", right - .6f, flank, 270);
                            if (use == "Treatment" || use == "Ward" || use == "Clinic")
                                Store("supplies", "medcab", "medical", right - .4f, back - sign, 270);
                            break;
                        case "Waiting":
                        case "Classroom":
                        case "Council":
                        case "Reading":
                            for (int row = 0; row < 2; row++)
                                foreach (float x in new[] { left + 1.6f, right - 1.6f })
                                {
                                    float z = flank + sign * 2.5f * row;
                                    Decor(p, f, "chair", x, z, 180 - face);
                                    if (use != "Waiting") Decor(p, f, "table", x, z + sign * .95f, face);
                                }
                            Store("reading", "bookshelf", "study", mid, back, face);
                            break;
                        case "Loading":
                        case "Equipment":
                        case "Maintenance":
                        case "Supply":
                        case "Plant":
                        case "Baggage":
                        case "Stock":
                            Store("goods", "crate", "workshop", left + 1.4f, flank, 90);
                            Store("rack", "shelf", "store", mid, back, face);
                            Store("tools", "toolbox", "toolbox", right - 1f, flank, 270);
                            break;
                        case "Electronics":
                        case "Furniture":
                        case "Outfitters":
                        case "Bookshop":
                        case "Grocer":
                        case "Pharmacy":
                        case "Hardware":
                        case "Library":
                            Store("till", "counter", "counter", right - 1.6f, flank, 180 - face);
                            string table = use == "Pharmacy" ? "medical" : use == "Hardware" ? "workshop" :
                                use == "Electronics" ? "electrical_minor" : use == "Outfitters" ? "wardrobe" :
                                use == "Grocer" ? "kitchen" : use == "Furniture" ? "general" : "study";
                            for (int bay = 0; bay < 3; bay++)
                                Store("display" + bay, table == "study" ? "bookshelf" : "shelf", table,
                                    left + .55f, sign * (hall + 1.3f + 2.4f * bay), 90);
                            if (use == "Furniture") Decor(p, f, "sofa", mid, back, face);
                            break;
                        default: Desk(); break;
                    }
                    if (p.InteriorRevision == 3)
                        new RoomFit(p, p.Rooms[p.Rooms.Count - 1], key + "extra:").Supply(use);
                    left = right;
                }
            }
        }
    }
}
