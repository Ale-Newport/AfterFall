using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.Power;
using Afterfall.Domain.Technology;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Construction
{
    /// <summary>Geometric facts about a candidate placement, measured by the presentation layer (physics).</summary>
    public sealed class PlacementProbe
    {
        public bool InsideMap { get; set; } = true;
        public bool HasGround { get; set; } = true;
        public float SlopeDegrees { get; set; }

        /// <summary>The widest space between its foot and the ground, and the most there may be (<see cref="GroundFit"/>).</summary>
        public float Gap { get; set; }

        public float MaxGap { get; set; } = GroundFit.MostEarth;
        public bool InWater { get; set; }

        /// <summary>Open water within a few metres (required by pumps).</summary>
        public bool WaterNearby { get; set; }

        /// <summary>The piece rests on a foundation/floor (or snapped to a socket of one).</summary>
        public bool OnSupport { get; set; }

        /// <summary>The aim found a wall to hang the piece on (a near-upright face within reach).</summary>
        public bool OnWall { get; set; }

        public bool Blocked { get; set; }
        public string BlockedBy { get; set; } = "";
        public float Distance { get; set; }
        public float MaxDistance { get; set; } = 12f;
    }

    public sealed class PlacementResult
    {
        public bool Valid => Reasons.Count == 0;
        public List<string> Reasons { get; } = new List<string>();
        public List<ItemAmount> MissingMaterials { get; } = new List<ItemAmount>();
    }

    public static class PlacementRules
    {
        /// <summary>
        /// Evaluates every rule and reports all reasons a placement is invalid. Missing
        /// materials do not block placing a blueprint (materials are delivered later) but
        /// are reported so the UI can show them. In creative mode technology requirements and
        /// materials do not apply; every physical rule (ground, slope, water, support,
        /// obstacles, distance) still does.
        /// </summary>
        public static PlacementResult Evaluate(BuildingDefinition def, PlacementProbe probe, TechnologyState tech, TechnologyService techService, Inventory builder, bool creative = false)
        {
            var r = new PlacementResult();
            if (!def.Buildable && !def.FromItem) r.Reasons.Add($"{def.Name} cannot be built.");
            if (!creative && !tech.IsUnlocked(def.RequiredTech))
                r.Reasons.Add(techService != null ? techService.DescribeRequirements(def.RequiredTech) : $"Requires technology {def.RequiredTech}.");
            if (!probe.InsideMap) r.Reasons.Add("Outside the playable area.");
            if (probe.Distance > probe.MaxDistance) r.Reasons.Add($"Too far away ({probe.Distance:0} m > {probe.MaxDistance:0} m).");
            if (probe.InWater) r.Reasons.Add("Cannot build in water.");
            if (def.RequiresWater && !probe.WaterNearby) r.Reasons.Add("Must be placed at the edge of open water.");
            if (def.RequiresSupport && !probe.OnSupport) r.Reasons.Add("Must be placed on a foundation or floor.");
            bool hangs = def.Mount == BuildingDefinition.WallMount;
            if (hangs && !probe.OnWall) r.Reasons.Add("It hangs on a wall: aim at one within reach.");
            if (!probe.OnSupport && !hangs)
            {
                if (!probe.HasGround) r.Reasons.Add("Needs solid ground.");
                else if (probe.SlopeDegrees > def.MaxSlopeDegrees) r.Reasons.Add($"Ground too steep ({probe.SlopeDegrees:0}° > {def.MaxSlopeDegrees:0}°).");
                else if (probe.Gap > probe.MaxGap) r.Reasons.Add($"Ground too uneven (it falls away {probe.Gap:0.0} m under it).");
            }
            if (probe.Blocked) r.Reasons.Add(string.IsNullOrEmpty(probe.BlockedBy) ? "Blocked by an obstacle." : $"Blocked by {probe.BlockedBy}.");
            if (builder != null && !creative) r.MissingMaterials.AddRange(builder.Missing(def.Cost));
            if (builder != null && !creative && def.NeedsTool && ToolSlot(def, builder) < 0) r.Reasons.Add(NeedsToolReason(def));
            return r;
        }

        /// <summary>The slot of a tool in <paramref name="inv"/> that can do one of the building's <see cref="BuildingDefinition.ToolActions"/>, or -1.</summary>
        public static int ToolSlot(BuildingDefinition def, Inventory inv)
        {
            if (def == null || !def.NeedsTool || inv == null) return -1;
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !inv.Catalog.TryGet(st.ItemId, out ItemDefinition d) || d.Tool == null) continue;
                foreach (string a in def.ToolActions)
                    if (d.Tool.Can(a)) return i;
            }
            return -1;
        }

        public static string NeedsToolReason(BuildingDefinition def) =>
            $"Needs a tool that can {string.Join(" or ", def.ToolActions)} (a hoe, garden fork or spade).";
    }

    /// <summary>Creates structures and their functional components.</summary>
    public static class StructureFactory
    {
        public static Structure Create(WorldState world, BuildingDefinition def, Vec3 position, float yaw, StructureState state)
        {
            var s = new Structure
            {
                Id = world.Ids.Allocate(),
                DefId = def.Id,
                Position = position,
                Yaw = yaw,
                State = state,
                Health = state == StructureState.Complete ? def.MaxHealth : def.MaxHealth * 0.25f
            };
            return s;
        }

        /// <summary>Instantiates inventories and power/machine state for a completed structure.</summary>
        public static void InitializeComponents(WorldState world, ContentDatabase content, Structure s)
        {
            InitializeComponents(content, s, role => world.Ids.Allocate());
        }

        /// <summary>
        /// Instantiates components using ids from <paramref name="idForRole"/> (roles: storage,
        /// input, output, fuel, generator_fuel, heater_fuel). Loading passes the saved ids so references survive.
        /// </summary>
        public static void InitializeComponents(ContentDatabase content, Structure s, Func<string, EntityId> idForRole)
        {
            BuildingDefinition def = content.Building(s.DefId);
            if (def == null) return;
            ItemCatalog catalog = content.Items;

            if (def.Storage != null && s.Storage == null)
            {
                // A storage piece of furniture holds what its item says, under the item's own name.
                FurnitureStats piece = FurnitureRules.StatsOf(content, s);
                int slots = piece != null && piece.Slots > 0 ? piece.Slots : def.Storage.Slots;
                string label = piece != null ? catalog.NameOf(s.SourceItem) : def.Name;
                s.Storage = new Inventory(idForRole("storage"), catalog, slots, def.Storage.MaxWeight, null, label);
            }

            if (def.Machine != null && s.Machine == null)
            {
                var inputIds = new HashSet<string>();
                var outputIds = new HashSet<string>();
                List<Crafting.RecipeDefinition> recipes = content.RecipesForStation(def.Machine.Station);
                foreach (var r in recipes)
                {
                    foreach (ItemAmount a in r.Inputs) inputIds.Add(a.ItemId);
                    foreach (ItemAmount a in r.Outputs) outputIds.Add(a.ItemId);
                }
                s.Machine = new MachineState
                {
                    Input = new Inventory(idForRole("input"), catalog, def.Machine.InputSlots, 0f, InventoryFilter.Only(inputIds, $"{def.Name} inputs"), $"{def.Name} input"),
                    Output = new Inventory(idForRole("output"), catalog, def.Machine.OutputSlots, 0f, InventoryFilter.Only(outputIds, $"{def.Name} outputs"), $"{def.Name} output"),
                    Fuel = def.Machine.FuelSlots > 0
                        ? new Inventory(idForRole("fuel"), catalog, def.Machine.FuelSlots, 0f, InventoryFilter.Burnable(), $"{def.Name} fuel")
                        : null
                };
                if (recipes.Count == 1) s.Machine.RecipeId = recipes[0].Id;
            }

            if (def.Generator != null && s.Generator == null)
                s.Generator = new GeneratorState { Fuel = new Inventory(idForRole("generator_fuel"), catalog, def.Generator.FuelSlots, 0f, InventoryFilter.Energy(), $"{def.Name} fuel") };

            if (def.Heater != null && s.Heater == null)
                s.Heater = new Weather.HeaterState { Fuel = new Inventory(idForRole("heater_fuel"), catalog, def.Heater.FuelSlots, 0f, InventoryFilter.Burnable(), $"{def.Name} fuel") };

            if (def.Battery != null && s.Battery == null) s.Battery = new BatteryState();
            if (def.Farm != null && s.Crop == null) s.Crop = new Farming.CropState();
            if (def.IsPowerComponent && s.Power == null) s.Power = new PowerState();
        }
    }

    /// <summary>Blueprint → materials delivered → construction work → completed structure.</summary>
    public sealed class ConstructionService
    {
        public const float DemolishRefundFraction = 0.5f;
        public const float RepairCostFraction = 0.5f;

        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly EventBus _bus;
        private readonly TechnologyService _tech;

        public ConstructionService(WorldState world, ContentDatabase content, EventBus bus, TechnologyService tech)
        {
            _world = world;
            _content = content;
            _bus = bus;
            _tech = tech;
        }

        /// <summary>Creative mode: no costs, no build time, no technology requirements, and anything can be removed.</summary>
        public bool Creative => _world.Settings != null && _world.Settings.IsCreative();

        public OpResult PlaceBlueprint(string defId, Vec3 position, float yaw, PlacementProbe probe, Inventory builder, out Structure structure)
        {
            structure = null;
            BuildingDefinition def = _content.Building(defId);
            if (def == null) return OpResult.Fail("unknown", $"Unknown building '{defId}'.");
            if (def.FromItem) return OpResult.Fail("from_item", $"A {def.Name.ToLowerInvariant()} is set up from the backpack, not built.");
            bool creative = Creative;
            PlacementResult check = PlacementRules.Evaluate(def, probe ?? new PlacementProbe(), _world.Tech, _tech, builder, creative);
            if (!check.Valid) return OpResult.Fail("invalid_placement", string.Join(" ", check.Reasons));

            structure = StructureFactory.Create(_world, def, position, yaw, StructureState.Blueprint);
            _world.AddStructure(structure);
            _bus?.Publish(new BuildingPlaced(structure.Id, def.Id));
            if (creative)
            {
                // Creative construction is free and instant: the blueprint completes on the spot.
                Complete(structure);
                return OpResult.Success($"{def.Name} built.");
            }
            return OpResult.Success($"{def.Name} blueprint placed.");
        }

        public List<ItemAmount> RemainingCost(Structure s)
        {
            var remaining = new List<ItemAmount>();
            BuildingDefinition def = _content.Building(s.DefId);
            if (def == null || s.IsComplete) return remaining;
            foreach (KeyValuePair<string, int> kv in ItemAmount.Aggregate(def.Cost))
            {
                s.Delivered.TryGetValue(kv.Key, out int have);
                if (have < kv.Value) remaining.Add(new ItemAmount(kv.Key, kv.Value - have));
            }
            return remaining;
        }

        public bool AllMaterialsDelivered(Structure s) => RemainingCost(s).Count == 0;

        /// <summary>Moves still-needed materials from an inventory into the blueprint. Returns units delivered.</summary>
        public int DeliverMaterials(Structure s, Inventory from)
        {
            if (s.IsComplete || from == null) return 0;
            int delivered = 0;
            foreach (ItemAmount need in RemainingCost(s))
            {
                int amount = Math.Min(need.Quantity, from.Available(need.ItemId));
                if (amount <= 0 || !from.TryRemove(need.ItemId, amount)) continue;
                s.Delivered.TryGetValue(need.ItemId, out int have);
                s.Delivered[need.ItemId] = have + amount;
                delivered += amount;
            }
            return delivered;
        }

        /// <summary>
        /// Performs construction work: first delivers any missing materials the worker carries,
        /// then advances work if everything has been delivered. Completes the structure when done.
        /// </summary>
        public OpResult Work(Structure s, float seconds, Inventory workerInventory)
        {
            if (s == null) return OpResult.Fail("invalid", "Nothing to build.");
            if (s.IsComplete) return OpResult.Fail("complete", "Already complete.");
            BuildingDefinition def = _content.Building(s.DefId);
            DeliverMaterials(s, workerInventory);
            List<ItemAmount> remaining = RemainingCost(s);
            if (remaining.Count > 0)
            {
                var parts = new List<string>();
                foreach (ItemAmount a in remaining) parts.Add(Names.Counted(a.Quantity, _content.Items.NameOf(a.ItemId)));
                return OpResult.Fail("missing_materials", "Needs " + string.Join(", ", parts) + ".");
            }
            int tool = def.NeedsTool ? PlacementRules.ToolSlot(def, workerInventory) : -1;
            if (def.NeedsTool && tool < 0) return OpResult.Fail("no_tool", PlacementRules.NeedsToolReason(def));
            s.WorkDone += Math.Max(0f, seconds);
            s.Health = Math.Max(s.Health, def.MaxHealth * (0.25f + 0.75f * Math.Min(1f, s.WorkDone / def.BuildSeconds)));
            if (s.WorkDone >= def.BuildSeconds)
            {
                // The tool that tilled or dug it is worn once by the job.
                if (tool >= 0 && workerInventory.Catalog.TryGet(workerInventory.GetSlot(tool).ItemId, out ItemDefinition t)) workerInventory.Wear(tool, t.Tool.WearPerUse);
                Complete(s);
            }
            return OpResult.Success();
        }

        public float WorkProgress01(Structure s)
        {
            BuildingDefinition def = _content.Building(s.DefId);
            if (def == null) return 0f;
            return s.IsComplete ? 1f : Math.Min(1f, s.WorkDone / def.BuildSeconds);
        }

        public void Complete(Structure s)
        {
            BuildingDefinition def = _content.Building(s.DefId);
            s.State = StructureState.Complete;
            s.WorkDone = def.BuildSeconds;
            s.Health = def.MaxHealth;
            s.Delivered.Clear();
            StructureFactory.InitializeComponents(_world, _content, s);
            _world.RegisterStructureInventories(s);
            // A new fire is laid, not lit: it needs fuel and a flame (matches, a lighter).
            if (s.Heater != null) s.Enabled = false;
            if (s.Power != null)
            {
                PowerLinker.AutoConnect(_world, _content, s);
                _world.MarkPowerTopologyChanged();
            }
            GroundPlants.Clear(_world, _content, s);
            _world.MarkChanged();
            // Gear set up from the backpack is not construction: no milestone, no "completed" notice.
            if (def.FromItem) return;
            if (s.PlayerBuilt)
            {
                _world.Metrics.StructuresBuilt++;
                if (_world.Metrics.FirstConstructionAt < 0) _world.Metrics.FirstConstructionAt = _world.Clock.ElapsedSeconds;
            }
            _bus?.Publish(new BuildingCompleted(s.Id, s.DefId));
            _bus?.Publish(new Notification($"{def.Name} completed.", Severity.Success));
            _tech?.Record(UnlockTrigger.BuildStructure, s.DefId);
        }

        /// <summary>
        /// Lays out, pitches or sets the item in <paramref name="slot"/> (a sleeping bag, a tent, a trap) as the structure it
        /// becomes, finished on the spot. The item goes into it and comes back whole when it is packed up.
        /// </summary>
        public OpResult PlaceFromItem(Inventory from, int slot, Vec3 position, float yaw, PlacementProbe probe, out Structure structure)
        {
            structure = null;
            if (from == null || slot < 0 || slot >= from.SlotCount || from.GetSlot(slot).IsEmpty) return OpResult.Fail("missing", "Nothing to set up.");
            ItemStack st = from.GetSlot(slot);
            if (!_content.Items.TryGet(st.ItemId, out ItemDefinition item)) return OpResult.Fail("unknown", "Unknown item.");
            string defId = CampRules.BuildingFor(item);
            BuildingDefinition def = defId.Length > 0 ? _content.Building(defId) : null;
            if (def == null || !def.FromItem) return OpResult.Fail("not_placeable", $"The {Names.Common(item.Name)} cannot be set up.");
            PlacementResult check = PlacementRules.Evaluate(def, probe ?? new PlacementProbe(), _world.Tech, _tech, from, Creative);
            if (!check.Valid) return OpResult.Fail("invalid_placement", string.Join(" ", check.Reasons));
            ItemStack taken = from.TakeFromSlot(slot, 1);
            if (taken.IsEmpty) return OpResult.Fail("reserved", $"The {Names.Common(item.Name)} is in use.");
            structure = StructureFactory.Create(_world, def, position, yaw, StructureState.Blueprint);
            structure.SourceItem = taken.ItemId;
            structure.SourceDurability = item.HasDurability ? taken.Durability : -1;
            // What the item holds or has used comes back with it (a feed bag's servings, the water in a dish).
            structure.SourceState = ItemState.Normalize(taken.State);
            structure.CheckedHour = _world.Clock.GameHours;
            _world.AddStructure(structure);
            _bus?.Publish(new BuildingPlaced(structure.Id, def.Id));
            Complete(structure);
            return OpResult.Success($"{CampRules.Verb(item, true)} the {Names.Common(item.Name)}.");
        }

        /// <summary>
        /// Packs up a structure set up from an item: what it holds (a catch, bait) goes to <paramref name="to"/>, then the
        /// item itself, whole; whatever does not fit is left on the ground.
        /// </summary>
        public OpResult PackUp(Structure s, Inventory to)
        {
            if (s == null || string.IsNullOrEmpty(s.SourceItem)) return OpResult.Fail("invalid", "That was not set up from an item.");
            if (DeviceRules.TooLate(_content, s)) return OpResult.Fail("going_off", "Too late: it is going off!");
            string name = Names.Common(_content.Items.NameOf(s.SourceItem));
            // A chest of drawers or a locker comes up only empty and unlocked: what it keeps is the settlement's.
            if (FurnitureRules.IsStorage(s.DefId))
            {
                if (LockRules.Padlocked(s)) return OpResult.Fail("padlocked", $"Take the padlock off the {name} first.");
                if (s.Storage != null && !s.Storage.IsEmpty) return OpResult.Fail("not_empty", $"Empty the {name} first.");
            }
            // A raised bed comes up only with nothing growing in it: a crop is not packed away with the soil.
            if (s.Crop != null && s.Crop.Planted) return OpResult.Fail("growing", $"Something grows in the {name}: harvest it first.");
            // A brazier or a stove comes up only once it is out; what fuel is left in it goes back in the backpack.
            if (s.Heater != null && s.Enabled) return OpResult.Fail("burning", $"Put the {name} out first.");
            if (s.Heater?.Fuel != null && to != null) InventoryTransfers.TransferAll(s.Heater.Fuel, to);
            if (s.Storage != null && to != null) InventoryTransfers.TransferAll(s.Storage, to);
            SpillContents(s);
            bool durable = _content.Items.TryGet(s.SourceItem, out ItemDefinition item) && item.HasDurability;
            ItemState state = ItemState.Normalize(s.SourceState);
            bool kept = to != null && to.TryAdd(s.SourceItem, 1, durable ? s.SourceDurability : -1, state);
            if (!kept) CreateDrop(new List<ItemStack> { new ItemStack(s.SourceItem, 1, durable ? s.SourceDurability : 0, null, state) }, s.Position, _content.Items.NameOf(s.SourceItem), false);
            _world.RemoveStructure(s.Id);
            _bus?.Publish(new BuildingRemoved(s.Id, s.DefId, "packed up"));
            string done = item != null && FurnitureRules.OnWall(item.Furniture) ? "Took down" : "Packed up";
            return OpResult.Success(kept ? $"{done} the {name}." : $"{done} the {name}; there was no room for it, so it is on the ground.");
        }

        /// <summary>Cancels a blueprint, returning delivered materials (overflow is dropped on the ground, never lost).</summary>
        public OpResult CancelBlueprint(Structure s, Inventory refundTo)
        {
            if (s == null || s.IsComplete) return OpResult.Fail("invalid", "Only blueprints can be canceled.");
            var refund = new List<ItemAmount>();
            foreach (KeyValuePair<string, int> kv in s.Delivered) refund.Add(new ItemAmount(kv.Key, kv.Value));
            GiveOrDrop(refund, refundTo, s.Position, "Returned materials");
            _world.RemoveStructure(s.Id);
            _bus?.Publish(new BuildingRemoved(s.Id, s.DefId, "cancelled"));
            return OpResult.Success("Blueprint canceled.");
        }

        /// <summary>
        /// Removes a completed structure, refunding part of its cost (more by <paramref name="skill"/>, a share of 1) and
        /// spilling its contents.
        /// </summary>
        public OpResult Demolish(Structure s, Inventory refundTo, float skill = 0f)
        {
            if (s == null) return OpResult.Fail("invalid", "Nothing to demolish.");
            if (!s.IsComplete) return CancelBlueprint(s, refundTo);
            if (!string.IsNullOrEmpty(s.SourceItem)) return PackUp(s, refundTo);
            bool creative = Creative;
            if (!s.PlayerBuilt && !creative) return OpResult.Fail("not_owned", "You can only demolish your own structures.");
            BuildingDefinition def = _content.Building(s.DefId);
            var refund = new List<ItemAmount>();
            // Creative removal refunds nothing: it cost nothing.
            foreach (ItemAmount a in creative ? new List<ItemAmount>() : def.Cost)
            {
                int q = (int)Math.Floor(a.Quantity * Math.Min(1f, DemolishRefundFraction + skill));
                if (q > 0) refund.Add(new ItemAmount(a.ItemId, q));
            }
            SpillContents(s);
            GiveOrDrop(refund, refundTo, s.Position, "Salvaged materials");
            _world.RemoveStructure(s.Id);
            _bus?.Publish(new BuildingRemoved(s.Id, s.DefId, "demolished"));
            return OpResult.Success($"{def.Name} demolished.");
        }

        /// <summary>What repairing a structure takes now; <paramref name="factor"/> is the worker's skill at making do.</summary>
        public List<ItemAmount> RepairCost(Structure s, float factor = 1f)
        {
            var cost = new List<ItemAmount>();
            BuildingDefinition def = _content.Building(s.DefId);
            if (def == null || !s.IsComplete || s.Health >= def.MaxHealth) return cost;
            float missing = 1f - s.Health / def.MaxHealth;
            foreach (ItemAmount a in def.Cost)
            {
                int q = (int)Math.Ceiling(a.Quantity * missing * RepairCostFraction * factor);
                if (q > 0) cost.Add(new ItemAmount(a.ItemId, q));
            }
            return cost;
        }

        public OpResult Repair(Structure s, Inventory from, float costFactor = 1f)
        {
            BuildingDefinition def = _content.Building(s.DefId);
            if (def == null || !s.IsComplete) return OpResult.Fail("invalid", "Cannot repair this.");
            if (s.Health >= def.MaxHealth) return OpResult.Fail("full_health", $"{def.Name} is not damaged.");
            List<ItemAmount> cost = RepairCost(s, costFactor);
            if (!from.TryConsume(cost))
            {
                var parts = new List<string>();
                foreach (ItemAmount m in from.Missing(cost)) parts.Add(Names.Counted(m.Quantity, _content.Items.NameOf(m.ItemId)));
                return OpResult.Fail("missing_materials", "Repair needs " + string.Join(", ", parts) + ".");
            }
            bool wasBroken = def.IsBroken(s.Health);
            s.Health = def.MaxHealth;
            if (wasBroken && s.Power != null) _world.MarkPowerTopologyChanged();
            return OpResult.Success($"{def.Name} repaired.");
        }

        /// <summary>
        /// Applies damage; destroyed structures spill their contents and are removed. A closed door that breaks gives way from
        /// whoever strikes it (<paramref name="from"/>).
        /// </summary>
        public bool Damage(Structure s, float amount, string source, Vec3? from = null)
        {
            if (s == null || amount <= 0f) return false;
            BuildingDefinition def = _content.Building(s.DefId);
            bool wasBroken = def != null && def.IsBroken(s.Health);
            amount = PlankRules.Absorb(s, amount);
            if (amount <= 0f) return false;
            s.Health -= amount;
            if (s.Health > 0f)
            {
                if (!wasBroken && def != null && def.IsBroken(s.Health))
                {
                    if (s.Power != null) _world.MarkPowerTopologyChanged();
                    s.HangsBack = def.IsDoor && !s.DoorOpen && from.HasValue && DoorRules.InFront(s, from.Value);
                }
                return false;
            }
            SpillContents(s);
            // Something the world made stays broken: its floor or chunk leaves it out when it is made again.
            if (!s.PlayerBuilt && s.SeedKey.Length > 0) _world.RemovedFittings.Add(s.SeedKey);
            _world.RemoveStructure(s.Id);
            _bus?.Publish(new BuildingRemoved(s.Id, s.DefId, "destroyed by " + source));
            _bus?.Publish(new Notification($"{def?.Name ?? s.DefId} was destroyed by {source}.", Severity.Danger));
            return true;
        }

        /// <summary>Moves every item held by a structure into a ground drop so nothing is lost.</summary>
        public void SpillContents(Structure s)
        {
            var stacks = new List<ItemStack>();
            CollectStacks(s.Storage, stacks);
            if (s.Machine != null)
            {
                CollectStacks(s.Machine.Input, stacks);
                CollectStacks(s.Machine.Output, stacks);
                CollectStacks(s.Machine.Fuel, stacks);
            }
            if (s.Generator != null) CollectStacks(s.Generator.Fuel, stacks);
            if (s.Heater != null) CollectStacks(s.Heater.Fuel, stacks);
            foreach (KeyValuePair<string, int> kv in s.Delivered)
                stacks.Add(new ItemStack(kv.Key, kv.Value));
            if (stacks.Count > 0) CreateDrop(stacks, s.Position, "Contents of " + (_content.Building(s.DefId)?.Name ?? s.DefId), false);
        }

        public WorldDrop CreateDrop(List<ItemStack> stacks, Vec3 position, string label, bool belongings)
        {
            int slots = Math.Max(4, stacks.Count + 2);
            var inv = new Inventory(_world.Ids.Allocate(), _content.Items, slots, 0f, null, label);
            foreach (ItemStack st in stacks)
            {
                if (!inv.TryAddStack(st))
                {
                    // Cannot happen with one slot per stack + spare; guard against silent loss anyway.
                    throw new InvalidOperationException("Drop overflow while spilling contents.");
                }
            }
            var drop = new WorldDrop { Id = _world.Ids.Allocate(), Position = position, Contents = inv, Label = label, IsBelongings = belongings };
            _world.AddDrop(drop);
            return drop;
        }

        private void GiveOrDrop(List<ItemAmount> items, Inventory to, Vec3 position, string label)
        {
            var overflow = new List<ItemStack>();
            foreach (ItemAmount a in items)
            {
                int added = to != null ? to.AddUpTo(a.ItemId, a.Quantity) : 0;
                if (added < a.Quantity) overflow.Add(new ItemStack(a.ItemId, a.Quantity - added));
            }
            if (overflow.Count > 0) CreateDrop(SplitToStacks(overflow), position, label, false);
        }

        private List<ItemStack> SplitToStacks(List<ItemStack> raw)
        {
            var result = new List<ItemStack>();
            foreach (ItemStack s in raw)
            {
                ItemDefinition def = _content.Items.Get(s.ItemId);
                int max = def.HasDurability ? 1 : Math.Max(1, def.MaxStack);
                int remaining = s.Quantity;
                while (remaining > 0)
                {
                    int q = Math.Min(max, remaining);
                    result.Add(new ItemStack(s.ItemId, q, s.Durability, s.Tag));
                    remaining -= q;
                }
            }
            return result;
        }

        private static void CollectStacks(Inventory inv, List<ItemStack> into)
        {
            if (inv == null) return;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (!st.IsEmpty) into.Add(st);
            }
            inv.ClearAll();
        }
    }

    /// <summary>Rules for creating cables between power structures.</summary>
    public static class PowerLinker
    {
        public const int MaxLinksPerStructure = 8;
        public const float DefaultRange = 5f;

        public static float RangeOf(BuildingDefinition def) => def?.PowerNode?.Range ?? DefaultRange;

        public static bool CanLink(WorldState world, ContentDatabase content, Structure a, Structure b, out string reason)
        {
            reason = "";
            if (a == null || b == null || a.Id == b.Id) { reason = "Select two different structures."; return false; }
            if (a.Power == null || b.Power == null) { reason = "Both structures must be electrical."; return false; }
            if (!a.IsComplete || !b.IsComplete) { reason = "Finish construction first."; return false; }
            if (world.HasPowerLink(a.Id, b.Id)) { reason = "Already connected."; return false; }
            float range = Math.Max(RangeOf(content.Building(a.DefId)), RangeOf(content.Building(b.DefId)));
            float d = Vec3.Distance(a.Position, b.Position);
            if (d > range) { reason = $"Too far for a cable ({d:0.0} m > {range:0} m). Place a power pole in between."; return false; }
            if (LinkCount(world, a.Id) >= MaxLinksPerStructure || LinkCount(world, b.Id) >= MaxLinksPerStructure) { reason = "Too many cables on one structure."; return false; }
            return true;
        }

        public static OpResult Link(WorldState world, ContentDatabase content, Structure a, Structure b)
        {
            if (!CanLink(world, content, a, b, out string reason)) return OpResult.Fail("cannot_link", reason);
            world.PowerLinks.Add(new PowerLink(a.Id, b.Id));
            world.MarkPowerTopologyChanged();
            return OpResult.Success("Cable connected.");
        }

        public static OpResult Unlink(WorldState world, EntityId a, EntityId b)
        {
            var key = new PowerLink(a, b);
            int removed = world.PowerLinks.RemoveAll(l => l.A == key.A && l.B == key.B);
            if (removed == 0) return OpResult.Fail("no_link", "Those structures are not connected.");
            world.MarkPowerTopologyChanged();
            return OpResult.Success("Cable removed.");
        }

        /// <summary>
        /// Relays (poles) connect to every electrical structure in range; other structures
        /// connect to the nearest electrical structure in range, those without power of their own rather to one on a grid
        /// with a generator or a battery than to a nearer one without. Returns cables added.
        /// </summary>
        public static int AutoConnect(WorldState world, ContentDatabase content, Structure s)
        {
            if (s.Power == null) return 0;
            BuildingDefinition def = content.Building(s.DefId);
            bool relay = def?.PowerNode != null && def.PowerNode.IsRelay;
            int added = 0;
            Structure nearest = null;
            float nearestDist = float.MaxValue;
            bool nearestFed = false;
            HashSet<EntityId> fed = relay || HasSource(s) ? null : Fed(world, content);
            foreach (EntityId id in world.SortedStructureIds())
            {
                Structure other = world.Structures[id];
                if (other.Id == s.Id || other.Power == null || !other.IsComplete) continue;
                if (!CanLink(world, content, s, other, out _)) continue;
                if (relay)
                {
                    world.PowerLinks.Add(new PowerLink(s.Id, other.Id));
                    added++;
                    continue;
                }
                float d = Vec3.Distance(s.Position, other.Position);
                bool feeds = fed != null && fed.Contains(other.Id);
                if (feeds == nearestFed ? d < nearestDist : feeds)
                {
                    nearestDist = d;
                    nearest = other;
                    nearestFed = feeds;
                }
            }
            if (!relay && nearest != null)
            {
                world.PowerLinks.Add(new PowerLink(s.Id, nearest.Id));
                added++;
            }
            if (added > 0) world.MarkPowerTopologyChanged();
            return added;
        }

        private static bool HasSource(Structure s) => s.Generator != null || s.Battery != null;

        /// <summary>Every structure that cables join to a generator or a battery, these included; a plan or a broken structure passes nothing on.</summary>
        private static HashSet<EntityId> Fed(WorldState world, ContentDatabase content)
        {
            bool Passes(Structure s) => s.Power != null && s.IsComplete && content.Building(s.DefId)?.IsBroken(s.Health) != true;
            var fed = new HashSet<EntityId>();
            foreach (Structure s in world.Structures.Values)
                if (HasSource(s) && Passes(s)) fed.Add(s.Id);
            for (bool more = fed.Count > 0; more;)
            {
                more = false;
                foreach (PowerLink l in world.PowerLinks)
                {
                    if (fed.Contains(l.A) == fed.Contains(l.B)) continue;
                    EntityId next = fed.Contains(l.A) ? l.B : l.A;
                    if (world.Structures.TryGetValue(next, out Structure s) && Passes(s)) more |= fed.Add(next);
                }
            }
            return fed;
        }

        public static int LinkCount(WorldState world, EntityId id)
        {
            int n = 0;
            foreach (PowerLink l in world.PowerLinks)
                if (l.Involves(id)) n++;
            return n;
        }
    }
}
