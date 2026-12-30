using System;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    public static partial class BuildingPlans
    {
        // An L-shaped hall leaves the stair and street door clear. Separate
        // rectangles let the navigator see the open seam beside the powder room.
        private static void EntryWashroom(BuildingPlan p, string prefix, string tag, float west, float east, float north)
        {
            const float length = 3.6f;
            float split = west + 1.8f, end = north - length;
            Wall(p, 0, west, end, split, end, Part, false);
            PlanWall returnWall = Wall(p, 0, split, end, split, north, Part, false);
            Door(returnWall, length * .5f, 1.6f, 2.3f);
            Fixture(p, $"f0:{tag}door:wc", 0, "door_interior", split, end + length * .5f, 90f);
            Room(p, 0, prefix + "hall", west, -north, east, end, "planks");
            Room(p, 0, prefix + "entrance", split, end, east, north, "tiles");
            FittedRoom(p, 0, prefix + "ground floor", "cloakroom", $"f0:{tag}wc:", west, end, split, north, 0, "tiles");
        }

        // West stair hall, kitchen to the rear. Give the principal rooms full daylight.
        // A service bay is only affordable if the living and cooking zones still fit.
        private static void HouseRooms(BuildingPlan p, int floor, string label, string tag, PlanWall core,
            float west, float east, float north)
        {
            int profile = DeterministicRandom.Derive(768, LayoutKey(p.Id) + tag).Range(0, Households.Length);
            float length = north * 2;
            bool service = length > 11.6f && profile != 0 && profile != 5;
            bool upstairsLaundry = east - west >= 6.45f;
            bool family = profile == 3 || profile == 7;
            string wood = profile == 5 || profile == 0 ? "carpet" : "planks";
            int index = 0;
            float start = -north;

            void Bay(string function, float end, string finish, bool link = false)
            {
                if (end < north)
                {
                    var partition = Wall(p, floor, west, end, east, end, Part, false);
                    // A serving arch links a family kitchen to its dining room without
                    // sacrificing the independent hall route to either room.
                    if (link) Door(partition, 1.24f, 1.75f, 2.45f);
                }
                float entry = end - 1.08f;
                Door(core, entry + north, 1.6f, 2.3f);
                Fixture(p, $"f{floor}:{tag}door:{index}", floor, "door_interior", west - Part * .5f, entry, 90);
                float edge = east, left = west;
                if (function == "main bedroom" && east - west >= 7.3f && end - start >= 3.7f)
                {
                    // A walk-through wardrobe buffers the bed from the shared landing.
                    // Align its opening with the door so the hall route stays straight.
                    left = west - Part * .5f + CityBay;
                    var screen = Wall(p, floor, left, start, left, end, Part, false);
                    Door(screen, entry - start, 1.6f, 2.35f);
                    FittedRoom(p, floor, label, "dressing room", $"f{floor}:{tag}dress:", west, start, left, end, profile, wood);
                }
                if (function == "bathroom" && upstairsLaundry)
                {
                    // Keep the shower room at a domestic scale. Linen and laundry
                    // share the wet wall, with their own recessed opening beyond it.
                    edge = west - Part * .5f + CityBay;
                    PlanWall wet = Wall(p, floor, edge, start, edge, end, Part, false);
                    Door(wet, (end - start) * .5f, 1.6f, 2.3f);
                    FittedRoom(p, floor, label, "utility", $"f{floor}:{tag}wash:", edge, start, east, end, profile, finish);
                }
                FittedRoom(p, floor, label, function, $"f{floor}:{tag}unit{index}:", left, start, edge, end, profile, finish);
                if (function == "front room" || function == "main bedroom" || function == "study" || function == "bedroom")
                    Pictures(p, floor, left + Part * .5f, start + Part * .5f, edge, end - Part * .5f, 2,
                        DeterministicRandom.Derive(924, LayoutKey(p.Id) + tag + function));
                start = end;
                index++;
            }

            if (floor == 0)
            {
                float kitchen = service ? (length > 13 ? 5.1f : 4.55f) : length * (profile == 5 ? .46f : .5f);
                bool dining = service && family && east - west > 4.5f;
                Bay(dining ? "kitchen" : "kitchen-diner", -north + kitchen, "tiles", dining);
                if (service)
                {
                    string use = dining ? "dining room" : (!upstairsLaundry && (profile == 2 || profile == 1)) ? "utility" : "study";
                    Bay(use, start + (length > 13 ? 3.8f : 3.25f), use == "utility" ? "tiles" : wood);
                }
                Bay("front room", north, wood);
            }
            else
            {
                // Stack plumbing. Neighbours get separate doors from the landing, never
                // a route through the principal bedroom to the bathroom.
                Bay("bathroom", -north + (length > 11 ? 3.35f : 3f), "tiles");
                if (length >= 13.5f && family)
                    Bay("bedroom", start + 3.3f, "carpet");
                Bay(profile == 4 || profile == 0 ? "study" : "bedroom", start + (north - start) * .46f, "planks");
                Bay("main bedroom", north, "carpet");
            }
        }

        private sealed partial class RoomFit
        {
            // Trial groups are atomic. A failed arrangement cannot leave a stray chair,
            // occupy a standing point, or duplicate a persistent key in the next attempt.
            private bool Group(Func<bool> arrange)
            {
                int fx = _plan.Fixtures.Count, decor = _plan.Decor.Count;
                int solid = _solids.Count, free = _standing.Count;
                if (arrange()) return true;
                _plan.Fixtures.RemoveRange(fx, _plan.Fixtures.Count - fx);
                _plan.Decor.RemoveRange(decor, _plan.Decor.Count - decor);
                _solids.RemoveRange(solid, _solids.Count - solid);
                _standing.RemoveRange(free, _standing.Count - free);
                return false;
            }

            private float Width => _room.X1 - _room.X0;
            private float Depth => _room.Z1 - _room.Z0;

            // Travel along a wall from the same corner. All fronts face into the room.
            private bool Along(int side, float distance, string kind, string loot = "", bool use = true)
            {
                float inset = .135f + FurnitureBox.Dimensions(kind).Depth * .5f;
                float x = side == 1 ? _room.X0 + inset : side == 3 ? _room.X1 - inset : _room.X0 + distance;
                float z = side == 0 ? _room.Z0 + inset : side == 2 ? _room.Z1 - inset : _room.Z0 + distance;
                return At(kind, side, x, z, loot, use: use);
            }

            private bool Galley()
            {
                // Cold storage, preparation, heat and a wet end. The sink is aligned
                // with the washroom stack, away from the hall and the dining chairs.
                for (int k = 0; k < 4; k++)
                {
                    int side = (3 + k) & 3;
                    // Leave a corner for a return without entering the fridge's opening arc.
                    if (_plan.Hillside && side == 3 && Width >= 6.4f && Depth >= 4.5f &&
                        (_room.Function == "kitchen" || _room.Function == "kitchen-diner") &&
                        Group(() => Along(0, Width - 1.84f, "prep") &&
                            Along(3, 1.4f, "loot_fridge", "fridge") && Along(3, 2.36f, "loot_cabinet", "kitchen") &&
                            Along(3, 3.22f, "stove") && Along(3, 3.93f, "loot_sink", "kitchen"))) return true;
                    if (Group(() => Along(side, .54f, "loot_fridge", "fridge") &&
                        Along(side, 1.5f, "loot_cabinet", "kitchen") && Along(side, 2.36f, "stove") &&
                        Along(side, 3.07f, "loot_sink", "kitchen")))
                    {
                        if (_plan.Hillside && _room.Function == "kitchen" && side == 3 && Width >= 6.4f)
                            Along(0, Width - 2.73f, "prep");
                        else if (_room.Function == "kitchen-diner" && Depth >= 5.7f)
                            Along(side, 4.4f, "prep");
                        return true;
                    }
                }
                return false;
            }

            private bool Lounge(int profile)
            {
                // The sight line is anchored to the sofa. Position the rug and low table
                // on that axis, never in the route from the hall to the kitchen.
                for (int k = 0; k < 4; k++)
                {
                    int side = (k + (Width > Depth ? 3 : 0)) & 3;
                    bool across = (side & 1) == 1;
                    float span = across ? Depth : Width, length = across ? Width : Depth;
                    float offset = across ? Math.Min(span * .45f, span - 2.1f) : Math.Max(span * .55f, 2.08f);
                    float gap = Math.Max(0, length - 4.9f);
                    float start = side == 0 || side == 1 ? gap : length - gap;
                    float centre = side == 0 || side == 1 ? (length + gap) * .5f : (length - gap) * .5f;
                    float inset = .135f + FurnitureBox.Dimensions("sofa").Depth * .5f;
                    float couch = start + (side == 0 || side == 1 ? inset : -inset);
                    if (!Group(() => At("sofa", side, _room.X0 + (across ? couch : offset),
                        _room.Z0 + (across ? offset : couch)) && Along((side + 2) & 3, offset, "tv", use: false))) continue;
                    float x = _room.X0 + (across ? centre : offset);
                    float z = _room.Z0 + (across ? offset : centre);
                    Decor(_plan, _room.Floor, "rug", x, z, 90 * side, profile % 6);
                    if (length >= 4.5f && span > 3.9f)
                        At("coffee_table", side, x, z);
                    if (profile == 0 || profile == 6) Add("loot_bookshelf", 0, "study");
                    else if (Width * Depth >= 23) Add("sideboard", 0);
                    if (Width * Depth >= 26)
                    {
                        if (_plan.Hillside)
                        {
                            // Turn an occasional chair towards the low table.
                            if (!At("armchair", across ? 0 : 3, x + (across ? 0 : 1.62f), z - (across ? 1.62f : 0)))
                                Add("plant", 2, use: false);
                        }
                        else Add(profile == 1 ? "plant" : "armchair", 2, use: profile != 1);
                    }
                    return true;
                }
                return false;
            }

            private bool Bedroom(int profile)
            {
                bool single = _room.Function == "bedroom" && (profile == 3 || profile == 6 || profile == 7);
                string bed = single ? "bed" : "bed_double";
                for (int k = 0; k < 4; k++)
                {
                    int side = (k + (Depth >= 4.5f && profile % 2 == 0 ? 2 : 3)) & 3;
                    float mid = ((side & 1) == 0 ? Width : Depth) * .5f;
                    if (!Group(() => Along(side, mid, bed) &&
                        (Add("loot_wardrobe", (side + 1) & 3, "wardrobe") || Add("loot_drawers", 0, "wardrobe")))) continue;
                    float shift = single ? 1.29f : 1.09f;
                    Along(side, mid - shift, "nightstand", use: false);
                    if (!single) Along(side, mid + shift, "nightstand", use: false);
                    if (Width * Depth > 24f || _room.Function == "hotel room")
                        Add(single ? "loot_desk" : "loot_drawers", 1, single ? "study" : "wardrobe", slot: "dresser");
                    return true;
                }
                return false;
            }

            private bool Home(int profile)
            {
                float x = (_room.X0 + _room.X1) * .5f, z = (_room.Z0 + _room.Z1) * .5f;
                switch (_room.Function)
                {
                    case "cloakroom":
                        Along(0, Width * .5f, "toilet");
                        Along(2, Width * .5f, "loot_sink", "bathroom");
                        return true;
                    case "kitchen": return Galley();
                    case "kitchen-diner":
                        if (!Galley()) return false;
                        if (!At("dining", 0, x - .6f, z - .7f)) Add("dining", 0);
                        return true;
                    case "living kitchen":
                        if (!Group(() => Galley() && (Add("sofa", 2) || Add("armchair", 2)))) return false;
                        if (Width * Depth > 21) At("dining", 0, x, z);
                        return true;
                    case "studio":
                        return Group(() => Galley() && (Add("bed", 2) || Add("bed_double", 2)) &&
                            (Add("loot_wardrobe", 1, "wardrobe") || Add("loot_drawers", 0, "wardrobe")));
                    case "front room": return Lounge(profile);
                    case "dining room":
                        if (!At("dining", 1, x + .4f, z)) Add("dining", 3);
                        Add("sideboard", 3);
                        return true;
                    case "main bedroom":
                    case "bedroom":
                    case "hotel room": return Bedroom(profile);
                    case "dressing room":
                        Along(1, 1.2f, "loot_wardrobe", "wardrobe");
                        Along(3, 1.2f, "loot_drawers", "wardrobe");
                        return true;
                    case "study":
                        if (!Along(3, Depth * .5f, "loot_desk", "office")) Add("loot_desk", 3, "office");
                        Add("loot_bookshelf", 0, "study");
                        if (_plan.Hillside && Width >= 5.6f)
                        {
                            if (Along(0, Width * .47f, "armchair"))
                                Along(0, Width * .47f + .9f, "nightstand", use: false);
                        }
                        return true;
                    default: return false;
                }
            }
        }
    }
}
