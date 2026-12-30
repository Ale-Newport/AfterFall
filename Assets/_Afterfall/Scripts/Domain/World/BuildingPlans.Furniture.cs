using System;
using System.Collections.Generic;
using Afterfall.Core;

namespace Afterfall.Domain.World
{
    /// <summary>Floor reservation in plan coordinates, including the space needed to use a furnishing.</summary>
    public readonly struct FurnitureBox
    {
        public readonly float X, Z, HalfX, HalfZ;

        public FurnitureBox(float x, float z, float width, float depth)
        {
            X = x;
            Z = z;
            HalfX = width * .5f;
            HalfZ = depth * .5f;
        }

        public bool Hits(FurnitureBox other, float gap = 0) =>
            Math.Abs(X - other.X) < HalfX + other.HalfX + gap && Math.Abs(Z - other.Z) < HalfZ + other.HalfZ + gap;

        public bool Inside(PlanRoom room, float margin) =>
            X - HalfX >= room.X0 + margin && X + HalfX <= room.X1 - margin &&
            Z - HalfZ >= room.Z0 + margin && Z + HalfZ <= room.Z1 - margin;

        public static FurnitureBox Door(PlanWall wall, PlanOpening opening)
        {
            BuildingPlanValidator.OpeningCentre(wall, opening, out float x, out float z);
            float wide = opening.Width + .2f, deep = 2 * BuildingPlanValidator.DoorClearance;
            return new FurnitureBox(x, z, wall.AlongX ? wide : deep, wall.AlongX ? deep : wide);
        }

        // The interactive dimensions are contract-tested against the content catalogue.
        public static (float Width, float Depth) Dimensions(string id)
        {
            switch (id)
            {
                case "stove": return (.6f, .6f);
                case "bed": return (2f, 1f);
                case "bed_double": return (1.6f, 2.1f);
                case "loot_counter": return (1.8f, .6f);
                case "loot_shelf": return (1.8f, .5f);
                case "loot_drawers":
                case "loot_cabinet": return (1f, .5f);
                case "loot_wardrobe": return (1.2f, .6f);
                case "loot_fridge": return (.8f, .7f);
                case "loot_locker": return (.8f, .5f);
                case "loot_medcab": return (.8f, .3f);
                case "loot_sink": return (.7f, .45f);
                case "loot_bookshelf": return (1f, .35f);
                case "loot_desk": return (1.4f, .7f);
                case "loot_crate": return (1f, .8f);
                case "loot_toolbox": return (.7f, .4f);
                default:
                    if (new PlanDecor { Kind = id }.TryBody(out Vec3 s)) return (s.X, s.Z);
                    throw new ArgumentException("No furniture dimensions for " + id);
            }
        }

        /// <summary>How high an interactive piece reaches. Those of up to a meter count as one: nothing hangs that low.</summary>
        public static float Height(string id)
        {
            switch (id)
            {
                case "loot_wardrobe":
                case "loot_bookshelf": return 2f;
                case "loot_locker": return 1.9f;
                case "loot_fridge": return 1.8f;
                case "loot_shelf": return 1.6f;
                case "loot_medcab": return 1.2f;
                default: return 1f;
            }
        }

        public static FurnitureBox Body(float x, float z, float width, float depth, int side) =>
            (side & 1) == 0 ? new FurnitureBox(x, z, width, depth) : new FurnitureBox(x, z, depth, width);

        public FurnitureBox Approach(int side)
        {
            float dx = side == 1 ? 1 : side == 3 ? -1 : 0;
            float dz = side == 0 ? 1 : side == 2 ? -1 : 0;
            return new FurnitureBox(X + dx * (HalfX + .46f), Z + dz * (HalfZ + .46f), .76f, .76f);
        }
    }

    public static partial class BuildingPlans
    {
        private static readonly string[] Households =
        {
            "Teacher · reader", "Nurse · gardener", "Mechanic · cyclist", "Cook · family",
            "Designer · studio", "Retired couple · music", "Student · shared", "Shopkeeper · family"
        };

        private sealed partial class RoomFit
        {
            private readonly BuildingPlan _plan;
            private readonly PlanRoom _room;
            private readonly string _key;
            private readonly List<FurnitureBox> _solids = new List<FurnitureBox>(10);
            private readonly List<FurnitureBox> _standing = new List<FurnitureBox>(8);
            private readonly DeterministicRandom _random;

            public RoomFit(BuildingPlan plan, PlanRoom room, string key)
            {
                _plan = plan;
                _room = room;
                _key = key;
                _random = DeterministicRandom.Derive(3486, LayoutKey(plan.Id) + key);
                // The layout and its internal doors exist before any fitting is selected.
                foreach (PlanWall wall in plan.Walls)
                {
                    if (wall.Floor != room.Floor) continue;
                    foreach (PlanOpening o in wall.Openings)
                    {
                        if (o.Kind != PlanOpeningKind.Door) continue;
                        var box = FurnitureBox.Door(wall, o);
                        if (box.X + box.HalfX >= room.X0 && box.X - box.HalfX <= room.X1 &&
                            box.Z + box.HalfZ >= room.Z0 && box.Z - box.HalfZ <= room.Z1) _solids.Add(box);
                    }
                }
                // In deep south-facing flats the dining table can trap a person
                // behind the open leaf. Leave a turning space past the end of
                // its swing, keeping the same fittings and persistence keys.
                if (plan.Coastal && room.Function == "living kitchen" && room.Z1 < 0 &&
                    room.X1 - room.X0 < 4.1f && room.Z1 - room.Z0 > 7f)
                    _standing.Add(new FurnitureBox(room.X0 + 1.55f, room.Z1 - 1.4f, 1.1f, 2.8f));
                _firstBody = _solids.Count;
            }

            // Try a requested wall first, then the other three. Two activities can share standing
            // space, but neither can put a cabinet in the other's way. Never shrink the collider.
            public bool Add(string id, int preferred, string loot = "", bool use = true, string slot = null)
            {
                var (width, depth) = FurnitureBox.Dimensions(id);
                int flip = _random.Range(0, 2);
                // Fill from one end of the service wall so the appliances form a continuous run.
                if (_room.Function == "kitchen-diner" && preferred == 3) flip = 0;
                for (int k = 0; k < 4; k++)
                {
                    int side = (preferred + k) & 3;
                    bool alongX = (side & 1) == 0;
                    float left = (alongX ? _room.X0 : _room.Z0) + .13f + width * .5f;
                    float right = (alongX ? _room.X1 : _room.Z1) - .13f - width * .5f;
                    if (right < left) continue;
                    float inset = .13f + depth * .5f;
                    float fixedAxis = side == 0 ? _room.Z0 + inset : side == 1 ? _room.X0 + inset :
                        side == 2 ? _room.Z1 - inset : _room.X1 - inset;
                    int count = Math.Max(1, Math.Min(56, (int)Math.Ceiling((right - left) / .24f)));
                    for (int i = 0; i <= count; i++)
                    {
                        int step = (i % 2 == flip) ? i / 2 : count - i / 2;
                        float along = left + (right - left) * step / count;
                        float x = alongX ? along : fixedAxis, z = alongX ? fixedAxis : along;
                        if (At(id, side, x, z, loot, slot, use)) return true;
                    }
                }
                return false;
            }

            private readonly int _firstBody;

            private bool At(string id, int side, float x, float z, string loot = "", string slot = null, bool use = true)
            {
                var (width, depth) = FurnitureBox.Dimensions(id);
                var body = FurnitureBox.Body(x, z, width, depth, side);
                var access = body.Approach(side);
                if (!body.Inside(_room, .1f) || (use && !access.Inside(_room, .085f))) return false;
                foreach (var solid in _solids)
                    if (body.Hits(solid, .045f)) return false;
                foreach (var point in _standing)
                    if (body.Hits(point)) return false;
                if (use)
                {
                    for (int j = _firstBody; j < _solids.Count; j++)
                        if (access.Hits(_solids[j])) return false;
                    _standing.Add(access);
                }
                _solids.Add(body);
                if (loot.Length > 0) Container(_plan, _key + (slot ?? id), _room.Floor, id, loot, x, z, 90 * side);
                else if (id == "bed_double" || id == "bed" || id == "stove")
                    Fixture(_plan, _key + (slot ?? id), _room.Floor, id, x, z, 90 * side);
                else Decor(_plan, _room.Floor, id, x, z, 90 * side, _random.Range(0, 6));
                return true;
            }

            private void ReserveRoom()
            {
                // Preserve the authored counters, displays, key holders and their interaction points.
                void Reserve(int floor, string id, float x, float z, float yaw)
                {
                    if (floor != _room.Floor || x < _room.X0 || x > _room.X1 || z < _room.Z0 || z > _room.Z1) return;
                    int side = (int)Math.Round(yaw / 90) & 3;
                    var (width, depth) = FurnitureBox.Dimensions(id);
                    var body = FurnitureBox.Body(x, z, width, depth, side);
                    _solids.Add(body);
                    _standing.Add(body.Approach(side));
                }
                foreach (var fx in _plan.Fixtures)
                    if (!fx.DefId.StartsWith("door", StringComparison.Ordinal)) Reserve(fx.Floor, fx.DefId, fx.X, fx.Z, fx.Yaw);
                foreach (var d in _plan.Decor)
                    if (d.TryVolume(out _)) Reserve(d.Floor, d.Kind, d.X, d.Z, d.Yaw);
            }

            public void Supply(string use)
            {
                ReserveRoom();
                switch (use)
                {
                    case "Kitchen":
                    case "Pantry":
                        Add("stove", 3); Add("loot_sink", 3, "kitchen"); Add("loot_shelf", 1, "kitchen"); break;
                    case "Changing":
                    case "Washrooms":
                        Add("shower", 3); Add("loot_sink", 1, "bathroom"); break;
                    case "Ward":
                    case "Clinic":
                    case "Treatment":
                        Add("loot_medcab", 1, "medical"); Add("loot_sink", 3, "bathroom"); Add("armchair", 0); break;
                    case "Bunks": Add("bed", 3); Add("loot_locker", 1, "wardrobe"); break;
                    case "Café":
                    case "Dining":
                    case "Restaurant":
                    case "Break room":
                        Add("loot_fridge", 3, "fridge"); Add("loot_sink", 1, "kitchen"); break;
                    case "Waiting":
                    case "Reception":
                    case "Tickets":
                        Add("bench", 3); Add("bench", 1); Add("plant", 2, use: false); break;
                    case "Classroom":
                    case "Library":
                    case "Reading":
                    case "Bookshop":
                        Add("loot_bookshelf", 3, "study"); Add("loot_desk", 2, "study"); Add("bench", 1); break;
                    case "Grocer": Add("loot_fridge", 3, "fridge"); break;
                    case "Pharmacy": Add("loot_medcab", 3, "medical"); break;
                    case "Hardware":
                    case "Maintenance":
                    case "Loading":
                    case "Equipment":
                    case "Plant":
                        Add("loot_toolbox", 1, "toolbox"); Add("loot_locker", 3, "workshop"); break;
                    case "Baggage": case "Stock": case "Supply": Add("pallet", 3); break;
                    case "Electronics": Add("tv", 3, use: false); break;
                    case "Outfitters": Add("loot_wardrobe", 3, "wardrobe"); break;
                    case "Furniture": Add("armchair", 3); Add("coffee_table", 2); break;
                    case "Custody": Add("toilet", 3); break;
                    default: Add("loot_cabinet", 1, "office"); Add("armchair", 3); break;
                }
                ArrangeSuite(use);
            }

            private void ArrangeSuite(string use)
            {
                // A central route to the counter, stock or rear window stays free. Try islands
                // at two depths, taking the earlier fixtures and their access sides into account.
                float axis = (_room.X0 + _room.X1) * .5f;
                int sign = _room.Z0 > 0 ? 1 : -1;
                float threshold = sign > 0 ? _room.Z0 : _room.Z1;
                bool Island(string item, int bank, float distance, float offset)
                {
                    int side = bank < 0 ? 1 : 3;
                    float z = threshold + distance * sign;
                    return At(item, side, axis + bank * offset, z) ||
                        At(item, side, axis + bank * (offset + .45f), z);
                }
                for (int bank = -1; bank <= 1; bank += 2)
                {
                    switch (use)
                    {
                        case "Grocer":
                        case "Pharmacy":
                        case "Electronics":
                        case "Hardware":
                        case "Outfitters":
                        case "Bookshop":
                            // The left wall carries the three selectable display bays.
                            if (bank > 0) Island("display", bank, 4.85f, 1.65f);
                            break;
                        case "Classroom":
                        case "Council":
                        case "Library":
                        case "Reading":
                            Island("reading", bank, 3f, 1.9f);
                            Island("reading", bank, 5.6f, 1.9f);
                            break;
                        case "Treatment":
                        case "Clinic":
                        case "Ward":
                        case "Consulting":
                            Island("trolley", bank, 3.9f, 1.48f);
                            Island("armchair", bank, 1.8f, 1.7f);
                            break;
                        case "Reception":
                        case "Waiting":
                        case "Tickets":
                        case "Break room":
                            Island("bench", bank, 3.75f, 1.65f);
                            Island("plant", bank, 5.5f, 1.7f);
                            break;
                        case "Loading":
                        case "Equipment":
                        case "Plant":
                        case "Stock":
                        case "Maintenance":
                        case "Supply":
                            Island("workbench", bank, 4.8f, 1.6f);
                            break;
                        case "Café":
                        case "Dining":
                        case "Restaurant":
                            Island("dining", bank, 4.15f, 2.1f);
                            break;
                        case "Office":
                        case "Records":
                        case "Staff":
                        case "Interview":
                        case "Nurses":
                            Island("reading", bank, 3.8f, 1.95f);
                            break;
                    }
                }
            }

            public void Workplace(string use)
            {
                _room.Function = use;
                float x0 = _room.X0, x1 = _room.X1, z0 = _room.Z0, z1 = _room.Z1;
                float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2;
                int index = 0;
                switch (use)
                {
                    case "office":
                        int side = _random.Range(0, 4);
                        Add("loot_desk", side, "office");
                        Add("loot_locker", 1, "office");
                        Add("armchair", (side + 2) & 3);
                        Add("loot_bookshelf", 3, "study");
                        if (x1 - x0 > 5) Add("loot_desk", 2, "office", slot: "partner");
                        break;
                    case "lobby":
                        Add("loot_counter", 0, "counter", slot: "reception");
                        Add("loot_locker", 3, "electrical_minor", slot: "security");
                        At("sofa", 1, cx - 2.25f, cz);
                        At("sofa", 3, cx + 2.25f, cz);
                        At("coffee_table", 0, cx, cz);
                        Add("bench", 2); Add("plant", 1, use: false);
                        break;
                    case "warehouse":
                        Add("loot_locker", 3, "electrical_minor");
                        Add("loot_toolbox", 3, "toolbox");
                        Add("loot_desk", 2, "office");
                        for (float z = z0 + 1.4f; z < z1 - 3; z += 3)
                            for (float x = x0 + 1.6f; x < x1 - 1.5f; x += 3.4f)
                            {
                                if (Math.Abs(x + 2) < 2.3f) continue;
                                if (index++ % 3 == 0) At("loot_crate", 0, x, z, "workshop", "crate" + index);
                                else At(_random.Range(0, 2) == 0 ? "pallet" : "shop_rack", 0, x, z);
                            }
                        break;
                    case "nave":
                        Add("loot_wardrobe", 3, "general");
                        Add("loot_drawers", 1, "general");
                        At("altar", 0, 0, z0 + 2.2f);
                        for (float z = z1 - 3; z > z0 + 5; z -= 1.8f)
                        {
                            At("pew", 2, -x1 / 2 - .3f, z);
                            At("pew", 2, x1 / 2 + .3f, z);
                        }
                        break;
                    default:
                        bool cafe = use == "café";
                        Add("loot_counter", 2, "counter", slot: "till");
                        if (cafe)
                        {
                            Add("stove", 0);
                            Add("loot_sink", 0, "kitchen");
                            Add("loot_fridge", 0, "fridge");
                            Add("dining", 3);
                        }
                        else
                        {
                            string[] trades = { "store", "study", "electrical_minor", "wardrobe", "medical", "workshop", "kitchen" };
                            _room.Household = trades[_random.Range(0, trades.Length)];
                            Add("loot_shelf", 0, _room.Household);
                            Add("loot_crate", 3, _room.Household);
                            if (_room.Household == "kitchen") Add("loot_fridge", 3, "fridge");
                        }
                        for (float z = z0 + 2.55f; z < z1 - 3.2f; z += cafe ? 3.25f : 2.8f)
                            for (float x = x0 + 1.45f; x < x1 - 1.3f; x += 3.45f)
                            {
                                if (cafe) At("dining", 0, x, z);
                                else At("loot_shelf", 0, x, z, _room.Household, "stock" + index++);
                            }
                        break;
                }
            }

            public void Dress(int profile)
            {
                if (_plan.DomesticRevision && Home(profile)) return;
                int side = _random.Range(0, 4);
                void Sleep()
                {
                    if (_room.Function == "studio" && _room.X1 - _room.X0 < 4.4f && Add("bed", 0)) return;
                    if (!Add("bed_double", side)) Add("bed", side);
                }
                void Cook()
                {
                    Add("stove", 3);
                    Add("loot_fridge", 3, "fridge");
                    Add("loot_sink", 3, "kitchen");
                    Add("loot_cabinet", 3, "kitchen");
                }
                void Storage()
                {
                    if (!Add("loot_wardrobe", 1, "wardrobe")) Add("loot_drawers", 2, "wardrobe");
                }
                void Sit()
                {
                    if (!Add("sofa", side)) Add("armchair", side);
                    Add("tv", (side + 2) & 3, use: false);
                }
                switch (_room.Function)
                {
                    case "studio":
                        Sleep();
                        Cook();
                        Storage();
                        Sit();
                        Add("table", 2);
                        break;
                    case "living kitchen":
                        Cook();
                        Sit();
                        Add("dining", 2);
                        break;
                    case "kitchen": Cook(); break;
                    case "kitchen-diner":
                        Cook();
                        Add("washer", 3);
                        if (_room.Z1 - _room.Z0 >= 6.6f) Add("prep", 3);
                        float centreX = (_room.X0 + _room.X1) / 2;
                        float centreZ = (_room.Z0 + _room.Z1) / 2;
                        if (_room.X1 - _room.X0 < 5.3f || _room.Z1 - _room.Z0 < 4.5f ||
                            !At("dining", 0, centreX, centreZ)) Add("dining", 0);
                        Add("plant", 1, use: false);
                        break;
                    case "bathroom":
                        // A compact east-side wet room has a door in its west wall. Centre
                        // the basin between the deeper fixtures so all three faces stay clear.
                        if (_room.Z1 - _room.Z0 < 2.6f && _room.X1 - _room.X0 >= 3.29f &&
                            _solids.Count == 1 && _solids[0].X < _room.X0 + .2f)
                        {
                            float east = _room.X1, south = _room.Z0;
                            Decor(_plan, _room.Floor, "shower", east - .58f, south + .59f, 270);
                            Container(_plan, _key + "loot_sink", _room.Floor, "loot_sink", "bathroom", east - .355f, south + 1.465f, 270);
                            Decor(_plan, _room.Floor, "toilet", east - .46f, south + 2.075f, 270);
                            return;
                        }
                        Add("toilet", 3);
                        Add("loot_sink", 3, "bathroom");
                        if (!Add("bathtub", 0)) Add("shower", 0);
                        Add("loot_medcab", 2, "medical");
                        return;
                    case "main bedroom":
                    case "bedroom":
                    case "hotel room":
                        Sleep();
                        Storage();
                        Add("nightstand", side, use: false);
                        if (_room.Function == "hotel room") Add("loot_desk", 3, "office");
                        break;
                    case "front room":
                        Sit();
                        Add("sideboard", 0);
                        break;
                    case "study":
                        Add("loot_desk", 3, "office");
                        Add("loot_bookshelf", 0, "study");
                        Add("armchair", 2);
                        break;
                    case "utility":
                        Add("washer", 3);
                        Add("loot_sink", 3, "kitchen");
                        Add("loot_toolbox", 2, "toolbox");
                        Add("loot_cabinet", 0, "general");
                        break;
                }
                if (_plan.DomesticRevision) return;
                if (_room.Function != "kitchen-diner" && _room.Function != "utility")
                {
                    switch (profile)
                    {
                        case 0: case 6: Add("loot_bookshelf", 0, "study", slot: "reading"); break;
                        case 1: Add("plant", 2, use: false); break;
                        case 2: Add("loot_toolbox", 0, "toolbox", slot: "repair"); break;
                        case 3: Add("loot_drawers", 0, "general", slot: "linen"); break;
                        case 4: Add("desk", 2); break;
                        case 5: Add("armchair", 1); break;
                        case 7: Add("loot_locker", 2, "store"); break;
                    }
                    Decor(_plan, _room.Floor, "rug", (_room.X0 + _room.X1) * .5f, (_room.Z0 + _room.Z1) * .5f, 0, _random.Range(0, 6));
                }
            }
        }

        private static void FittedRoom(BuildingPlan p, int floor, string prefix, string function, string key,
            float x0, float z0, float x1, float z1, int profile, string finish)
        {
            Room(p, floor, prefix + " · " + function, x0, z0, x1, z1, finish);
            PlanRoom room = p.Rooms[p.Rooms.Count - 1];
            room.Household = Households[profile];
            room.Function = function;
            new RoomFit(p, room, key).Dress(profile);
        }

        private static void FurnishHouseRoom(BuildingPlan p, int f, string label, string tag, string key,
            float x0, float z0, float x1, float z1, int index, string finish)
        {
            int profile = DeterministicRandom.Derive(768, LayoutKey(p.Id) + tag).Range(0, Households.Length);
            int end = HouseEnd(p, z0, z1);
            string use = f == 0 ? (end == -1 ? "kitchen-diner" : end == 1 ? "front room" : (profile + index) % 2 == 0 ? "study" : "utility") :
                f == 1 && end == -1 ? "bathroom" : f == 1 && end == 1 ? "main bedroom" :
                (profile + f + index) % 4 == 0 ? "study" : "bedroom";
            FittedRoom(p, f, label, use, key, x0, z0, x1, z1, profile, use == "bathroom" || use == "kitchen-diner" ? "tiles" : finish);
        }

        private static void ApartmentRooms(BuildingPlan p, int f, string label, string unit, string tag, string key,
            float x0, float z0, float x1, float z1, bool corridor, bool hotel, string finish)
        {
            var random = DeterministicRandom.Derive(7903, LayoutKey(p.Id) + key);
            int profile = random.Range(0, Households.Length);
            string title = label + (hotel ? " · Room " : " · Apt. ") + unit;
            float width = x1 - x0, depth = z1 - z0;
            // Keep the entrance on the west side of the living room. Compact end flats
            // off a stair hall get a transverse wet room at the far end instead.
            if (!corridor && (width < 5.8f || depth > width * 1.3f))
            {
                float line = z0 + 2.55f;
                var wall = Wall(p, f, x0, line, x1, line, Part, false);
                Door(wall, width / 2, 1.6f, 2.3f);
                Fixture(p, key + "wcDoor", f, "door_interior", x0 + width / 2, line, 180);
                FittedRoom(p, f, title, "bathroom", key + "wc:", x0, z0, x1, line, profile, "tiles");
                z0 = line;
            }
            else
            {
                bool separate = !hotel && width >= 6.7f && depth >= 5.6f;
                float line = x1 - (separate ? (width > 8.4f && random.Range(0, 2) == 0 ? 4.25f : 3.3f) : 2.55f);
                var wall = Wall(p, f, line, z0, line, z1, Part, false);
                float wet = z0 + 1.25f;
                Door(wall, wet - z0, 1.6f, 2.3f);
                Fixture(p, key + "wcDoor", f, "door_interior", line, wet, 90);
                float bathEnd = separate ? z0 + 2.55f : z1;
                if (separate)
                {
                    float entry = bathEnd + 1.15f;
                    Wall(p, f, line, bathEnd, x1, bathEnd, Part, false);
                    Door(wall, entry - z0, 1.6f, 2.3f);
                    Fixture(p, key + "bedDoor", f, "door_interior", line, entry, 90);
                    FittedRoom(p, f, title, "bedroom", key + "sleep:", line, bathEnd, x1, z1, profile, "carpet");
                }
                FittedRoom(p, f, title, "bathroom", key + "wc:", line, z0, x1, bathEnd, profile, "tiles");
                x1 = line;
                if (separate)
                {
                    FittedRoom(p, f, title, "living kitchen", key, x0, z0, x1, z1, profile, finish);
                    return;
                }
            }
            FittedRoom(p, f, title, hotel ? "hotel room" : "studio", key, x0, z0, x1, z1, profile, finish);
        }
    }
}
