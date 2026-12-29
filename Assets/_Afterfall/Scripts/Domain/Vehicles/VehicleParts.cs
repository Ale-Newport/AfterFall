using System;
using System.Collections.Generic;
using System.Globalization;
using Afterfall.Core;
using Afterfall.Domain.Items;

namespace Afterfall.Domain.Vehicles
{
    /// <summary>
    /// What a vehicle part does once fitted (content: an item's <c>vehicleFit</c>): the slot it goes in, the factor it
    /// brings to that slot's figure, the body and tyre condition it restores, the tools it takes and the vehicles it suits.
    /// </summary>
    public sealed class VehicleFitStats
    {
        /// <summary>tyre, brakes, suspension, muffler, tank, trunk, seat, door, lid, hood, window, windshield, glovebox, lightbar or ornament.</summary>
        public string Slot { get; set; } = "";

        /// <summary>
        /// The slot's multiplier (0: none): braking for brakes, crash damage for suspension, how far the engine is heard
        /// for a muffler, fuel for a tank, cargo weight for a trunk tub or rear seats, and the glovebox's weight.
        /// </summary>
        public float Factor { get; set; }

        /// <summary>Body and tyre condition (percentage points) the part puts back.</summary>
        public float Body { get; set; }

        public float Tyres { get; set; }

        /// <summary>Tool requirements, every one needed (each may name alternatives, "screw|pry").</summary>
        public string[] Tools { get; set; } = Array.Empty<string>();

        /// <summary>What the vehicle must have: "doors", "rear_doors", "load_doors", "rear_seats", "roof", "hood", "cargo", "lid", "glovebox", or "" for any.</summary>
        public string Fits { get; set; } = "";

        /// <summary>Glass for a door: fitting it replaces a smashed side window.</summary>
        public bool Mends { get; set; }
    }

    /// <summary>
    /// Fitting parts to a vehicle from outside it, with the tools each part names, and what they change: worn wheels
    /// swapped, battered panels and smashed glass replaced, and the brakes, suspension, muffler, fuel tank, cargo floor,
    /// rear seats and glovebox a vehicle carries. Parts in a factor slot are remembered by the vehicle (saved) and
    /// change its figures; a light bar lures the infected while it flashes, and a hood ornament claims the vehicle.
    /// A foot pump puts air back into soft tyres; a battery charger clipped on and plugged into a powered network
    /// charges a flat battery. Every refusal says why.
    /// </summary>
    public static class VehicleFitRules
    {
        public const string Brakes = "brakes", Suspension = "suspension", Muffler = "muffler", Tank = "tank", Trunk = "trunk", Seat = "seat",
                            GloveboxSlot = "glovebox", Lightbar = "lightbar", Ornament = "ornament";

        /// <summary>The flashing light bar draws the infected from this far (m), and takes this much battery a game hour (percentage points).</summary>
        public const float LureRadius = 55f;
        public const float LightbarDrainPerHour = 10f;

        /// <summary>A foot pump brings soft tyres up by this much, never past the cap: a worn tread needs a new wheel.</summary>
        public const float PumpGain = 20f, PumpCap = 60f;

        /// <summary>The charger's lead reaches a powered structure this far from the vehicle; it draws these watts and charges this much a game hour.</summary>
        public const float ChargerReach = 8f, ChargerWatts = 300f, ChargePerHour = 100f;

        public const string InflateAction = "inflate";
        public const string ChargerItem = "car_battery_charger";

        /// <summary>Slots whose part the vehicle remembers (its figures or its look depend on it).</summary>
        public static bool Remembered(string slot) =>
            slot == Brakes || slot == Suspension || slot == Muffler || slot == Tank || slot == Trunk || slot == Seat || slot == GloveboxSlot
            || slot == Lightbar || slot == Ornament;

        public static bool IsPart(ItemDefinition item) => item?.VehicleFit != null && !string.IsNullOrEmpty(item.VehicleFit.Slot);

        /// <summary>The fitted part's stats in a remembered slot, or null (the vehicle's own).</summary>
        public static VehicleFitStats FittedIn(VehicleState v, ItemCatalog items, string slot)
        {
            if (v?.Fitted == null || items == null || !v.Fitted.TryGetValue(slot, out string id)) return null;
            return items.TryGet(id, out ItemDefinition d) ? d.VehicleFit : null;
        }

        /// <summary>The multiplier a slot's fitted part brings (1 with the vehicle's own part).</summary>
        public static float Factor(VehicleState v, ItemCatalog items, string slot)
        {
            VehicleFitStats f = FittedIn(v, items, slot);
            return f != null && f.Factor > 0f ? f.Factor : 1f;
        }

        public static float FuelCapacity(VehicleState v, VehicleDefinition def, ItemCatalog items) => def.FuelCapacity * Factor(v, items, Tank);
        public static float EngineNoise(VehicleState v, VehicleDefinition def, ItemCatalog items) => def.EngineNoise * Factor(v, items, Muffler);
        public static float BrakeTorque(VehicleState v, VehicleDefinition def, ItemCatalog items) => def.BrakeTorque * Factor(v, items, Brakes);
        public static float CrashFactor(VehicleState v, ItemCatalog items) => Factor(v, items, Suspension);

        /// <summary>"brakes 20% harder", "brakes as it was built to".</summary>
        private static string BrakeWords(float factor) => Ordinary(factor) ? "brakes as it was built to" : $"brakes {Math.Abs(factor - 1f) * 100f:0}% {(factor > 1f ? "harder" : "less hard")}";

        /// <summary>"takes 30% less in a crash", "takes a crash as it was built to".</summary>
        private static string CrashWords(float factor) => Ordinary(factor) ? "takes a crash as it was built to" : $"takes {Math.Abs(factor - 1f) * 100f:0}% {(factor < 1f ? "less" : "more")} in a crash";

        private static bool Ordinary(float factor) => Math.Abs(factor - 1f) < 0.005f;

        /// <summary>
        /// How the vehicle's brakes and suspension differ from the ones it was built with ("Brakes 20% harder · takes 30% less in
        /// a crash"); "" while they do not.
        /// </summary>
        public static string Handling(VehicleState v, ItemCatalog items)
        {
            float brakes = Factor(v, items, Brakes), crash = CrashFactor(v, items);
            string said = Ordinary(brakes) ? "" : BrakeWords(brakes);
            if (!Ordinary(crash)) said += (said.Length > 0 ? " · " : "") + CrashWords(crash);
            return said.Length == 0 ? "" : char.ToUpperInvariant(said[0]) + said.Substring(1);
        }
        public static float CargoWeight(VehicleState v, VehicleDefinition def, ItemCatalog items) => def.StorageMaxWeight * Factor(v, items, Trunk) * Factor(v, items, Seat);
        public static float GloveboxWeight(VehicleState v, VehicleDefinition def, ItemCatalog items) => def.GloveboxMaxWeight * Factor(v, items, GloveboxSlot);

        /// <summary>Sets the trunk's and the glovebox's weight limits from the fitted parts (after fitting, and on load).</summary>
        public static void ApplyCapacities(VehicleState v, VehicleDefinition def, ItemCatalog items)
        {
            if (v.Storage != null) v.Storage.MaxWeight = CargoWeight(v, def, items);
            if (v.Glovebox != null) v.Glovebox.MaxWeight = GloveboxWeight(v, def, items);
        }

        /// <summary>Why the part cannot go on this kind of vehicle at all ("" if it can).</summary>
        public static string Suits(VehicleDefinition def, VehicleFitStats f)
        {
            string kind = VehicleWords.A(def);
            switch (f.Fits ?? "")
            {
                case "doors": return def.Doors > 0 ? "" : $"{kind} has no doors or glass for that.";
                case "rear_doors": return def.Doors >= 4 ? "" : $"That is for a four-door; {VehicleWords.A(def, false)} has {(def.Doors == 0 ? "none" : def.Doors.ToString(CultureInfo.InvariantCulture))}.";
                case "load_doors": return def.Cargo == VehicleCargo.Trunk && def.TrunkDoor == TrunkDoor.Doors ? "" : $"That is for a van; {VehicleWords.A(def, false)} has no pair of doors at the back.";
                case "rear_seats": return def.Seats >= 4 ? "" : $"{kind} has no rear seats.";
                case "roof": return def.Doors > 0 ? "" : $"{kind} has no roof for that.";
                case "hood": return def.HasHood ? "" : $"{kind} has no hood.";
                case "lid":
                    if (def.Cargo == VehicleCargo.Trunk && def.TrunkDoor == TrunkDoor.Doors) return $"{kind} has a pair of doors at the back, not a lid.";
                    goto case "cargo";
                case "cargo": return def.Cargo != VehicleCargo.Rack ? "" : $"{kind}'s rack has no floor or lid for that.";
                case "glovebox": return def.HasGlovebox ? "" : $"{kind} has no glovebox.";
                default: return "";
            }
        }

        /// <summary>
        /// Why fitting <paramref name="part"/> would do nothing or cannot be done now ("" if it can be fitted): the
        /// vehicle must be one it suits, still, and in need of it; a smaller tank or cargo floor must not lose what is in it.
        /// </summary>
        public static string Problem(VehicleState v, VehicleDefinition def, ItemDefinition part, ItemCatalog items)
        {
            if (!IsPart(part)) return "That is not a vehicle part.";
            VehicleFitStats f = part.VehicleFit;
            string suits = Suits(def, f);
            if (suits.Length > 0) return suits;
            if (v.EngineOn) return "Switch the engine off first.";
            string slot = f.Slot;
            if (Remembered(slot))
            {
                if (v.Fitted != null && v.Fitted.TryGetValue(slot, out string now) && now == part.Id
                    && !(f.Body > 0f && v.Body < 99.5f))
                    return $"It already has {Article(part.Name)} fitted.";
                if (slot == Tank)
                {
                    float cap = def.FuelCapacity * (f.Factor > 0f ? f.Factor : 1f);
                    if (v.Fuel > cap + 0.01f) return $"The new tank holds {cap:0} L: drain this one below that first ({v.Fuel:0} L in it).";
                }
                if (slot == Trunk || slot == Seat)
                {
                    float trunk = slot == Trunk ? Nz(f.Factor) : Factor(v, items, Trunk), seat = slot == Seat ? Nz(f.Factor) : Factor(v, items, Seat);
                    float limit = def.StorageMaxWeight * trunk * seat;
                    if (v.Storage != null && v.Storage.TotalWeight > limit + 1e-3f)
                        return $"Then it would carry {limit:0} kg: unload the {CargoWord(def)} below that first ({v.Storage.TotalWeight:0} kg in it).";
                }
                if (slot == GloveboxSlot && v.Glovebox != null && v.Glovebox.TotalWeight > def.GloveboxMaxWeight * Nz(f.Factor) + 1e-3f)
                    return "Empty the glovebox first.";
                return "";
            }
            if (f.Mends)
                return v.WindowBroken ? "" : "None of its door glass is broken.";
            if (f.Tyres > 0f && v.Tyres >= 99.5f) return "The tires are sound: no wheel needs changing.";
            if (f.Body > 0f && f.Tyres <= 0f && v.Body >= 99.5f) return "The body is sound: nothing there needs replacing.";
            return "";
        }

        /// <summary>
        /// Fits the part in <paramref name="slot"/> of <paramref name="inv"/>, with the tools found in <paramref name="toolSources"/>
        /// (worn once each). The part is used up; what it changes is applied at once.
        /// </summary>
        public static OpResult Fit(VehicleState v, VehicleDefinition def, Inventory inv, int slot, IReadOnlyList<Inventory> toolSources)
        {
            if (v == null || def == null) return OpResult.Fail("missing", "There is no vehicle there.");
            if (inv == null || slot < 0 || slot >= inv.SlotsAtHand || inv.GetSlot(slot).IsEmpty) return OpResult.Fail("no_part", "Hold the part in your backpack.");
            ItemStack st = inv.GetSlot(slot);
            if (!inv.Catalog.TryGet(st.ItemId, out ItemDefinition part) || !IsPart(part)) return OpResult.Fail("not_part", "That is not a vehicle part.");
            string problem = Problem(v, def, part, inv.Catalog);
            if (problem.Length > 0) return OpResult.Fail("cannot_fit", problem);
            VehicleFitStats f = part.VehicleFit;
            string[] tools = f.Tools ?? Array.Empty<string>();
            foreach (string req in tools)
                if (!ToolActions.Find(req, toolSources).Found) return OpResult.Fail("no_tool", $"You need {ToolActions.Describe(req)} to fit {Article(part.Name)}.");
            if (inv.TakeFromSlot(slot, 1).IsEmpty) return OpResult.Fail("no_part", "Hold the part in your backpack.");
            // Looked for again one by one: a tool that breaks leaves its place in a worn bag to the next.
            foreach (string req in tools) ToolActions.Wear(ToolActions.Find(req, toolSources));

            var said = new List<string>();
            if (f.Tyres > 0f)
            {
                v.Tyres = Math.Min(100f, v.Tyres + f.Tyres);
                said.Add($"tires {v.Tyres:0}%");
            }
            if (f.Body > 0f)
            {
                v.Body = Math.Min(100f, v.Body + f.Body);
                said.Add($"body {v.Body:0}%");
            }
            if (f.Mends)
            {
                v.WindowBroken = false;
                said.Add("the doors lock again");
            }
            if (Remembered(f.Slot))
            {
                if (v.Fitted == null) v.Fitted = new Dictionary<string, string>();
                v.Fitted[f.Slot] = part.Id;
                ApplyCapacities(v, def, inv.Catalog);
                switch (f.Slot)
                {
                    case Brakes: said.Add("it " + BrakeWords(Factor(v, inv.Catalog, Brakes))); break;
                    case Suspension: said.Add("it " + CrashWords(Factor(v, inv.Catalog, Suspension))); break;
                    case Muffler: said.Add($"the engine is heard {EngineNoise(v, def, inv.Catalog):0} m away"); break;
                    case Tank: said.Add($"the tank holds {FuelCapacity(v, def, inv.Catalog):0} L"); break;
                    case Trunk:
                    case Seat: said.Add($"the {CargoWord(def)} carries {CargoWeight(v, def, inv.Catalog):0} kg"); break;
                    case GloveboxSlot: said.Add($"the glovebox holds {GloveboxWeight(v, def, inv.Catalog):0.#} kg"); break;
                    case Lightbar: said.Add("switch it on to lure the infected away"); break;
                    case Ornament:
                        v.Claimed = true;
                        said.Add("it is marked as your settlement's");
                        break;
                }
            }
            v.Known = true;
            string verb = f.Slot == "tyre" ? "You jack it up and change the worst wheel" : $"You fit {Article(part.Name)}";
            return OpResult.Success(said.Count > 0 ? $"{verb}: {string.Join(", ", said)}." : verb + ".");
        }

        // ------------------------------------------------------------ light bar

        /// <summary>Switches the fitted light bar's flashing on or off (on needs a battery with charge in it).</summary>
        public static OpResult SetLightbar(VehicleState v, bool on)
        {
            if (v.Fitted == null || !v.Fitted.ContainsKey(Lightbar)) return OpResult.Fail("no_lightbar", "It has no light bar: fit one to the roof.");
            if (v.LightbarOn == on) return OpResult.Success(on ? "The light bar is already flashing." : "The light bar is off.");
            if (on && v.Battery < 5f) return OpResult.Fail("flat", "Nothing: the battery is flat.");
            v.LightbarOn = on;
            return OpResult.Success(on ? "The light bar flashes: every infected that sees it will come." : "The light bar goes dark.");
        }

        /// <summary>The flashing drains the battery; a flat battery puts it out. Returns true when it went out just now.</summary>
        public static bool DrainLightbar(VehicleState v, double gameHours)
        {
            if (!v.LightbarOn) return false;
            v.Battery = Math.Max(0f, v.Battery - (float)(gameHours * LightbarDrainPerHour));
            if (v.Battery >= 5f) return false;
            v.LightbarOn = false;
            return true;
        }

        // ------------------------------------------------------------ foot pump

        /// <summary>What it takes to pump the tyres, short enough for a button; "" when it can be done now.</summary>
        public static string PumpProblem(VehicleState v, IReadOnlyList<Inventory> toolSources) =>
            v.Tyres >= PumpCap ? $"The tires are as hard as pumping gets them ({v.Tyres:0}%)"
            : v.Tyres < 5f ? "The tires are shredded: fit new wheels"
            : !ToolActions.Find(InflateAction, toolSources).Found ? $"To pump the tires, carry {ToolActions.Noun(InflateAction)}" : "";

        /// <summary>Pumps soft tyres back up with a foot pump (a tool that can "inflate"): +20, never past 60.</summary>
        public static OpResult Pump(VehicleState v, IReadOnlyList<Inventory> toolSources)
        {
            if (v.Tyres >= PumpCap) return OpResult.Fail("hard", $"The tires are as hard as pumping gets them ({v.Tyres:0}%): worn treads need new wheels.");
            if (v.Tyres < 5f) return OpResult.Fail("shredded", "The tires are shredded: no pump will help. Fit new wheels.");
            ToolRef pump = ToolActions.Find(InflateAction, toolSources);
            if (!pump.Found) return OpResult.Fail("no_tool", $"You need {ToolActions.Noun(InflateAction)}.");
            ToolActions.Wear(pump);
            v.Tyres = Math.Min(PumpCap, v.Tyres + PumpGain);
            return OpResult.Success($"You pump the tires up: tires {v.Tyres:0}%.");
        }

        // ------------------------------------------------------------ battery charger

        /// <summary>What it takes to clip a charger on, short enough for a button; "" when it can be done now.</summary>
        public static string ChargerProblem(VehicleState v, VehicleDefinition def, Inventory inv, bool plug) =>
            v.EngineOn ? "Switch the engine off to charge the battery"
            : v.Battery >= 99.5f ? "The battery is fully charged"
            : def.HasHood && !v.HoodOpen ? "Open the hood to charge the battery"
            : inv == null || inv.Available(ChargerItem) <= 0 ? "To charge the battery, carry a car battery charger"
            : !plug ? $"To charge the battery, park within {ChargerReach:0} m of a running generator or a charged battery bank" : "";

        /// <summary>
        /// Clips the charger in <paramref name="slot"/> to the battery and plugs it into <paramref name="plug"/>: from then the
        /// vehicle system charges it while the network has power (<see cref="Charge"/>). The charger stays on the vehicle until unclipped.
        /// </summary>
        public static OpResult ClipCharger(VehicleState v, VehicleDefinition def, Inventory inv, EntityId plug, string plugName)
        {
            if (!string.IsNullOrEmpty(v.Charger)) return OpResult.Fail("clipped", "A charger is already clipped to the battery.");
            if (v.EngineOn) return OpResult.Fail("running", "Switch the engine off first.");
            if (v.Battery >= 99.5f) return OpResult.Fail("full", "The battery is fully charged.");
            if (def.HasHood && !v.HoodOpen) return OpResult.Fail("hood", "Open the hood first to get at the battery.");
            if (inv == null || inv.Available(ChargerItem) <= 0) return OpResult.Fail("no_charger", "You need a car battery charger.");
            if (!plug.IsValid) return OpResult.Fail("no_power", $"Nothing with power within {ChargerReach:0} m: park by a running generator or a charged battery bank.");
            if (!inv.TryRemove(ChargerItem, 1)) return OpResult.Fail("no_charger", "You need a car battery charger.");
            v.Charger = ChargerItem;
            v.ChargingFrom = plug;
            float minutes = (100f - v.Battery) / ChargePerHour * 60f;
            return OpResult.Success($"You clip the charger to the battery and plug it into the {plugName}: about {minutes:0} game minutes to full.");
        }

        /// <summary>Unplugs and unclips the charger and puts it back in <paramref name="inv"/>.</summary>
        public static OpResult UnclipCharger(VehicleState v, Inventory inv)
        {
            if (string.IsNullOrEmpty(v.Charger)) return OpResult.Fail("none", "No charger is clipped on.");
            if (inv == null || !inv.CanAccept(v.Charger, 1)) return OpResult.Fail("full", "No room in your backpack for the charger.");
            inv.TryAdd(v.Charger, 1);
            v.Charger = "";
            v.ChargingFrom = EntityId.None;
            return OpResult.Success($"You unclip the charger: the battery is at {v.Battery:0}%.");
        }

        /// <summary>One step of charging: with power it fills the battery; full, it stops (the charger stays clipped on). True when it just finished.</summary>
        public static bool Charge(VehicleState v, double gameHours, bool powered)
        {
            if (!v.ChargingFrom.IsValid || !powered) return false;
            v.Battery = Math.Min(100f, v.Battery + (float)(gameHours * ChargePerHour));
            if (v.Battery < 100f) return false;
            v.ChargingFrom = EntityId.None;
            return true;
        }

        // ------------------------------------------------------------ words

        /// <summary>The fitted parts in remembered slots, by name ("" if only its own).</summary>
        public static string FittedSummary(VehicleState v, ItemCatalog items)
        {
            if (v.Fitted == null || v.Fitted.Count == 0) return "";
            var names = new List<string>();
            foreach (KeyValuePair<string, string> kv in v.Fitted) names.Add(items.NameOf(kv.Value).ToLowerInvariant());
            names.Sort(StringComparer.Ordinal);
            return string.Join(", ", names);
        }

        public static string CargoWord(VehicleDefinition def) => VehicleWords.Cargo(def);

        private static float Nz(float f) => f > 0f ? f : 1f;

        private static string Article(string name)
        {
            string n = (name ?? "part").ToLowerInvariant();
            return n.EndsWith("s") ? n : VehicleWords.WithArticle(n); // brakes, shock absorbers, door glass
        }
    }
}
