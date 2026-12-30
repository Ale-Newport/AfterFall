using System;

namespace Afterfall.Domain.World
{
    public static partial class BuildingPlans
    {
        // Revision six appends only. The first pass has already placed the appliances,
        // lock keys, lamps, pictures and every earlier addressable item.
        private static void CompleteRooms(BuildingPlan p)
        {
            for (int i = 0; i < p.Rooms.Count; i++)
            {
                PlanRoom room = p.Rooms[i];
                float w = room.X1 - room.X0, d = room.Z1 - room.Z0;
                if (p.Lift && room.Name.EndsWith(" · stair hall", StringComparison.Ordinal))
                {
                    new RoomFit(p, room, "landing" + i).Landing();
                    continue;
                }
                if (room.Function.Length == 0 || w < 3.65f || d < 3.65f || w * d < 21f) continue;
                new RoomFit(p, room, "group" + i).Complete();
            }
        }

        private sealed partial class RoomFit
        {
            public void Landing()
            {
                // Use only the end wall, beyond the stair and the lift arrival point.
                // Keep the entire length of the central walkway free.
                foreach (PlanDecor d in _plan.Decor)
                {
                    if (d.Floor != _room.Floor || d.Kind != "lift" || _room.Z1 - d.Z < 4.1f) continue;
                    ReserveRoom();
                    string seat = _random.Range(0, 3) == 0 ? "armchair" : "bench";
                    string beside = seat == "bench" ? "sideboard" : "coffee_table";
                    int reverse = _random.Range(0, 2) == 0 ? 1 : -1;
                    float a = FurnitureBox.Dimensions(seat).Width, b = FurnitureBox.Dimensions(beside).Width;
                    float mid = Width * .5f;
                    bool Open(float w) => Clear(new FurnitureBox(_room.X0 + mid, _room.Z1 - .62f, w, .98f), false);
                    if (Width > a + b + .9f && Open(a + b + .22f) &&
                        Group(() => Along(2, mid - reverse * (b + .22f) * .5f, seat) &&
                            Along(2, mid + reverse * (a + .22f) * .5f, beside))) return;
                    if (Open(a)) Along(2, mid, seat);
                    return;
                }
            }

            public void Complete()
            {
                ReserveRoom();
                int first = _random.Range(0, 4);
                float area = Width * Depth;
                bool pair = _random.Range(0, 2) != 0;
                switch (_room.Function)
                {
                    case "living kitchen":
                    case "front room":
                    case "studio":
                        Nook(first, pair ? "sideboard" : "desk", "armchair");
                        if (area > 35f) Nook(first + 2, "armchair", "nightstand");
                        if (area > 48f) IslandPair("armchair", "coffee_table", first, 1.17f);
                        break;
                    case "hotel room":
                    case "main bedroom":
                    case "bedroom":
                        Nook(first, _room.Function == "hotel room" ? "desk" : "sideboard", "bench");
                        if (area > 35f) Nook(first + 2, "armchair", "nightstand");
                        break;
                    case "study":
                    case "office":
                        if (area > 34f) IslandPair("desk", "desk", first, .41f);
                        Nook(first, "sideboard", pair ? "armchair" : "bench");
                        if (area > 60f) Nook(first + 2, "desk", "armchair");
                        break;
                    case "kitchen":
                    case "kitchen-diner":
                    case "dining room":
                        Nook(first, _room.Function == "dining room" ? "sideboard" : "prep", "bench");
                        if (area > 37f) Nook(first + 2, "sideboard", "armchair");
                        break;
                    case "shop":
                        IslandPair("display", "display", first, .39f);
                        Nook(first, "sideboard", "bench");
                        break;
                    case "café":
                        Nook(first, "bench", "sideboard");
                        break;
                    case "suite":
                        string use = _room.Name;
                        if (use == "Waiting" || use == "Reception" || use == "Tickets")
                        {
                            IslandPair("bench", "bench", first, .27f);
                            Nook(first, "bench", "armchair");
                        }
                        else if (use == "Office" || use == "Reading" || use == "Library" || use == "Classroom" ||
                            use == "Records" || use == "Staff" || use == "Interview")
                            Nook(first, "desk", "sideboard");
                        else if (use == "Kitchen" || use == "Pantry" || use == "Maintenance" || use == "Stock")
                            Nook(first, "prep", "sideboard");
                        else Nook(first, "sideboard", "bench");
                        break;
                }
            }

            // Keep a turning lane around the whole group, including the open end of a door swing.
            // Against a wall, the lane is in front. In an island there is one on each of four sides.
            private bool Clear(FurnitureBox area, bool island)
            {
                if (!area.Inside(_room, island ? 1.28f : .11f)) return false;
                for (int i = 0; i < _solids.Count; i++)
                    if (area.Hits(_solids[i], i < _firstBody ? 1.48f : 1.18f)) return false;
                foreach (var space in _standing)
                    if (area.Hits(space, .2f)) return false;
                return true;
            }

            // A chair beside a writing surface, a folded blanket beside a seat, or a run of cabinets.
            // Mirror each pair as a unit and try a shorter single piece when the pair will not fit.
            private bool Nook(int first, string main, string beside)
            {
                float a = FurnitureBox.Dimensions(main).Width, b = FurnitureBox.Dimensions(beside).Width;
                int reverse = _random.Range(0, 2) == 0 ? 1 : -1;
                for (int pass = 0; pass <= 1; pass++)
                    for (int k = 0; k < 4; k++)
                    {
                        int side = (first + k) & 3;
                        float length = (side & 1) == 0 ? Width : Depth;
                        float span = pass == 0 ? a + .16f + b : a;
                        if (length < span + .52f) continue;
                        for (int j = 0; j < 5; j++)
                        {
                            float mid = length * .5f + reverse * (j % 2 == 0 ? 1 : -1) * ((j + 1) / 2) * (length - span - .52f) * .25f;
                            float x = side == 1 ? _room.X0 + .62f : side == 3 ? _room.X1 - .62f : _room.X0 + mid;
                            float z = side == 0 ? _room.Z0 + .62f : side == 2 ? _room.Z1 - .62f : _room.Z0 + mid;
                            if (!Clear(FurnitureBox.Body(x, z, span, .98f, side), false)) continue;
                            if (pass == 1) return Along(side, mid, main);
                            if (Group(() => Along(side, mid - reverse * (b + .16f) * .5f, main) &&
                                Along(side, mid + reverse * (a + .16f) * .5f, beside))) return true;
                        }
                    }
                return false;
            }

            private bool IslandPair(string first, string second, int facing, float offset)
            {
                float span = Math.Max(FurnitureBox.Dimensions(first).Width, FurnitureBox.Dimensions(second).Width);
                float reach = Math.Max(FurnitureBox.Dimensions(first).Depth, FurnitureBox.Dimensions(second).Depth) + offset * 2;
                for (int i = 0; i < 2; i++)
                {
                    int side = (facing + i) & 3;
                    for (int row = 0; row < 9; row++)
                    {
                        float x = (_room.X0 + _room.X1) * .5f + ((row + 1) % 3 - 1) * Width * .21f;
                        float z = (_room.Z0 + _room.Z1) * .5f + ((row / 3 + 1) % 3 - 1) * Depth * .21f;
                        if (!Clear(FurnitureBox.Body(x, z, span, reach, side), true)) continue;
                        float dx = side == 1 ? offset : side == 3 ? -offset : 0;
                        float dz = side == 0 ? offset : side == 2 ? -offset : 0;
                        if (first == "armchair") { dx = -dx; dz = -dz; }
                        if (Group(() => At(first, side, x + dx, z + dz) && At(second, (side + 2) & 3, x - dx, z - dz)))
                            return true;
                    }
                }
                return false;
            }
        }
    }
}
