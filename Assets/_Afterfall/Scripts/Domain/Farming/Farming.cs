using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.Industry;
using Afterfall.Domain.Items;
using Afterfall.Domain.Technology;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Farming
{
    public sealed class CropState
    {
        /// <summary>Seed item planted ("" = empty plot).</summary>
        public string SeedId { get; set; } = "";

        /// <summary>Growth 0–1; harvestable at 1.</summary>
        public float Growth { get; set; }

        /// <summary>Soil water 0–100. Crops only grow while above 0.</summary>
        public float Water { get; set; }

        public bool Irrigated { get; set; }

        /// <summary>Fertilised until the next harvest: the crop grows <see cref="FarmingSystem.FertileGrowth"/> times as fast.</summary>
        public bool Fertilized { get; set; }

        /// <summary>Sprayed against pests until the next harvest: one more crop at harvest.</summary>
        public bool Protected { get; set; }

        /// <summary>Mulched until the next harvest: the soil dries at <see cref="FarmingSystem.MulchedDrying"/> of its pace.</summary>
        public bool Mulched { get; set; }

        /// <summary>What was last planted here; [E] and colonists plant it again when they have it.</summary>
        public string LastSeedId { get; set; } = "";

        public bool Planted => !string.IsNullOrEmpty(SeedId);
        public bool Ready => Planted && Growth >= 1f;
    }

    /// <summary>What a seed grows into in one plot: the crop, how long it takes and what the harvest gives.</summary>
    public struct CropPlan
    {
        public string Crop;

        /// <summary>The name of the plant, as it stands in the field.</summary>
        public string Plant;
        public float GrowSeconds;
        public int YieldMin;
        public int YieldMax;
        public int SeedMin;
        public int SeedMax;
        public bool Reap;
        public string Form;

        public bool Valid => !string.IsNullOrEmpty(Crop) && GrowSeconds > 0f;
    }

    /// <summary>
    /// Crop growth (1 Hz) plus player/colonist farming actions. Crops grow only while watered; an enabled
    /// electric water pump on a grid with available power irrigates every plot in range. A plot takes the
    /// building's own seed (seed potatoes in a planter bed) with the building's yields, or any item with a
    /// <see cref="SeedStats"/>, which says what it grows into. Fertiliser speeds a crop up, a spray keeps pests
    /// off it, mulch keeps its soil moist for longer, and a grain crop needs a reaping tool for its full harvest.
    /// </summary>
    public sealed class FarmingSystem : ISimulationSystem
    {
        /// <summary>How much faster a fertilised crop grows.</summary>
        public const float FertileGrowth = 1.5f;

        /// <summary>How fast a mulched plot's soil dries, against a bare one's.</summary>
        public const float MulchedDrying = 0.5f;

        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly EventBus _bus;
        private readonly TechnologyService _tech;
        private readonly DeterministicRandom _rng;

        public FarmingSystem(WorldState world, ContentDatabase content, EventBus bus, TechnologyService tech)
        {
            _world = world;
            _content = content;
            _bus = bus;
            _tech = tech;
            _rng = world.FarmRng;
        }

        public string Name => "Farming";

        /// <summary>Whether a pump's grid can power it (set by the session from the power system).</summary>
        public Func<Structure, bool> PumpHasPower { get; set; } = s => s.Power != null && s.Power.Powered;

        public void Tick(double dt)
        {
            List<Structure> pumps = null;
            foreach (EntityId id in _world.SortedStructureIds())
            {
                Structure s = _world.Structures[id];
                if (s.Crop == null || !s.IsComplete) continue;
                FarmSpec spec = _content.Building(s.DefId)?.Farm;
                if (spec == null) continue;
                if (pumps == null) pumps = RunningPumps();
                s.Crop.Irrigated = IsIrrigated(s, spec, pumps);
                if (s.Crop.Irrigated) s.Crop.Water = 100f;
                if (!s.Crop.Planted || s.Crop.Ready) continue;
                if (s.Crop.Water <= 0f) continue;
                CropPlan plan = Plan(s.Crop.SeedId, spec);
                if (!plan.Valid) continue;
                s.Crop.Water = Math.Max(0f, s.Crop.Water - spec.WaterPerSecond * (s.Crop.Mulched ? MulchedDrying : 1f) * (float)dt);
                bool wasReady = s.Crop.Ready;
                float rate = s.Crop.Fertilized ? FertileGrowth : 1f;
                s.Crop.Growth = Math.Min(1f, s.Crop.Growth + (float)(dt * rate / plan.GrowSeconds));
                if (!wasReady && s.Crop.Ready) _bus?.Publish(new Notification($"{plan.Plant} ready to harvest.", Severity.Success));
            }
        }

        /// <summary>What <paramref name="seedId"/> grows into in a plot of <paramref name="spec"/>; invalid when it is no seed.</summary>
        public CropPlan Plan(string seedId, FarmSpec spec)
        {
            if (spec != null && !string.IsNullOrEmpty(seedId) && seedId == spec.SeedItem && !string.IsNullOrEmpty(spec.CropItem))
                return new CropPlan
                {
                    Crop = spec.CropItem, Plant = _content.Items.NameOf(spec.CropItem), GrowSeconds = spec.GrowSeconds, YieldMin = spec.YieldMin, YieldMax = spec.YieldMax,
                    SeedMin = spec.SeedReturnMin, SeedMax = spec.SeedReturnMax, Form = "leafy"
                };
            if (string.IsNullOrEmpty(seedId) || !_content.Items.TryGet(seedId, out ItemDefinition def) || def.Seed == null) return default;
            SeedStats seed = def.Seed;
            return new CropPlan
            {
                Crop = seed.Crop, Plant = string.IsNullOrEmpty(seed.Plant) ? _content.Items.NameOf(seed.Crop) : seed.Plant, GrowSeconds = seed.GrowSeconds, YieldMin = seed.YieldMin, YieldMax = seed.YieldMax,
                SeedMin = seed.SeedReturnMin, SeedMax = seed.SeedReturnMax, Reap = seed.Reap, Form = string.IsNullOrEmpty(seed.Form) ? "leafy" : seed.Form
            };
        }

        /// <summary>The crop growing in (or last grown in) a plot, for prompts and views.</summary>
        public CropPlan PlanOf(Structure plot) => Plan(plot?.Crop == null ? "" : plot.Crop.Planted ? plot.Crop.SeedId : plot.Crop.LastSeedId, _content.Building(plot?.DefId ?? "")?.Farm);

        /// <summary>Whether <paramref name="itemId"/> can be planted in a plot of <paramref name="spec"/>.</summary>
        public bool CanPlant(string itemId, FarmSpec spec) => Plan(itemId, spec).Valid;

        /// <summary>
        /// The seed [E] plants from <paramref name="from"/>: what grew here last, then the plot's own seed, then the
        /// first seed at hand (the worn bags last); "" when there is none.
        /// </summary>
        public string SeedToPlant(Structure plot, Inventory from)
        {
            FarmSpec spec = _content.Building(plot?.DefId ?? "")?.Farm;
            if (spec == null || from == null) return "";
            string last = plot.Crop?.LastSeedId;
            if (!string.IsNullOrEmpty(last) && from.Available(last) > 0 && CanPlant(last, spec)) return last;
            if (!string.IsNullOrEmpty(spec.SeedItem) && from.Available(spec.SeedItem) > 0) return spec.SeedItem;
            for (int i = 0; i < from.SlotsAtHand; i++)
            {
                ItemStack st = from.GetSlot(i);
                if (!st.IsEmpty && from.Available(st.ItemId) > 0 && CanPlant(st.ItemId, spec)) return st.ItemId;
            }
            return "";
        }

        private List<Structure> RunningPumps()
        {
            var list = new List<Structure>();
            foreach (Structure s in _world.Structures.Values)
                if (s.Machine != null && s.IsComplete && s.Enabled && _content.Building(s.DefId)?.Machine?.Station == "water_pump" && !_content.Building(s.DefId).IsBroken(s.Health) && PumpHasPower(s))
                    list.Add(s);
            return list;
        }

        private static bool IsIrrigated(Structure plot, FarmSpec spec, List<Structure> pumps)
        {
            foreach (Structure p in pumps)
                if (Vec3.DistanceXZ(p.Position, plot.Position) <= spec.IrrigationRange) return true;
            return false;
        }

        /// <summary>Plants <paramref name="seedId"/> (or <see cref="SeedToPlant"/> when null) from <paramref name="from"/>.</summary>
        public OpResult Plant(Structure plot, Inventory from, string seedId = null)
        {
            FarmSpec spec = Spec(plot, out OpResult error);
            if (spec == null) return error;
            if (plot.Crop.Planted) return OpResult.Fail("occupied", "Something is already growing here.");
            string seed = string.IsNullOrEmpty(seedId) ? SeedToPlant(plot, from) : seedId;
            if (string.IsNullOrEmpty(seed)) return OpResult.Fail("no_seed", $"You need seeds to plant ({_content.Items.NameOf(spec.SeedItem)} or any other seed).");
            if (!CanPlant(seed, spec)) return OpResult.Fail("not_seed", $"{_content.Items.NameOf(seed)} cannot be planted.");
            if (!from.TryRemove(seed, 1)) return OpResult.Fail("no_seed", $"You need {_content.Items.NameOf(seed)} to plant.");
            plot.Crop.SeedId = seed;
            plot.Crop.LastSeedId = seed;
            plot.Crop.Growth = 0f;
            return OpResult.Success($"Planted {_content.Items.NameOf(seed)}." + (plot.Crop.Water <= 0f && !plot.Crop.Irrigated ? " It needs water to grow." : ""));
        }

        /// <summary>Waters a plot with a bottle of water (the empty bottle is returned).</summary>
        public OpResult Water(Structure plot, Inventory from)
        {
            FarmSpec spec = Spec(plot, out OpResult error);
            if (spec == null) return error;
            if (plot.Crop.Water >= 90f) return OpResult.Fail("wet", "The soil is already wet.");
            if (from.Available("water_bottle") <= 0) return OpResult.Fail("no_water", "You need a water bottle (fill bottles at a water pump).");
            if (!from.TryRemove("water_bottle", 1)) return OpResult.Fail("no_water", "Water bottle unavailable.");
            if (!from.TryAdd("empty_bottle", 1))
            {
                // Put the water back (its space was just freed) rather than destroy the bottle.
                from.PutBack(new ItemStack("water_bottle", 1));
                return OpResult.Fail("inventory_full", "Make room for the empty bottle first.");
            }
            plot.Crop.Water = 100f;
            return OpResult.Success($"Watered the {(_content.Building(plot.DefId)?.Name ?? "planter bed").ToLowerInvariant()}.");
        }

        /// <summary>
        /// Puts fertiliser, mulch or a crop spray from <paramref name="from"/> on a plot. Fertiliser and mulch go on the
        /// soil, planted or not; a spray needs a growing crop. Each lasts until the next harvest.
        /// </summary>
        public OpResult Treat(Structure plot, Inventory from, string itemId)
        {
            FarmSpec spec = Spec(plot, out OpResult error);
            if (spec == null) return error;
            if (!_content.Items.TryGet(itemId ?? "", out ItemDefinition def) || def.Garden == null)
                return OpResult.Fail("not_garden", $"{_content.Items.NameOf(itemId ?? "")} is not for crops.");
            string effect = def.Garden.Effect;
            if (plot.Crop.Ready) return OpResult.Fail("ready", "The crop is ready: harvest it first.");
            if (effect == GardenStats.Fertilize && plot.Crop.Fertilized) return OpResult.Fail("fertilized", "The soil here is already fertilized.");
            if (effect == GardenStats.Mulch && plot.Crop.Mulched) return OpResult.Fail("mulched", "The soil here is already mulched.");
            if (effect == GardenStats.Protect && !plot.Crop.Planted) return OpResult.Fail("empty", "Nothing is growing here to protect from pests.");
            if (effect == GardenStats.Protect && plot.Crop.Protected) return OpResult.Fail("protected", "This crop is already protected from pests.");
            int slot = SlotOf(from, itemId);
            if (slot < 0) return OpResult.Fail("missing", $"You have no {def.Name}.");
            if (!UseUp(from, slot, def)) return OpResult.Fail("inventory_full", $"Make room for the {_content.Items.NameOf(def.Garden.Empty)} first.");
            if (effect == GardenStats.Protect)
            {
                plot.Crop.Protected = true;
                return OpResult.Success($"Treated the crop with {def.Name}: pests will leave it alone.");
            }
            if (effect == GardenStats.Mulch)
            {
                plot.Crop.Mulched = true;
                return OpResult.Success($"Spread the {Names.Common(def.Name)} over the soil: it will hold its water twice as long.");
            }
            plot.Crop.Fertilized = true;
            return OpResult.Success($"Fertilized the soil with {def.Name}: the crop will grow faster.");
        }

        /// <summary>Uses one plot's worth of a garden item: a single-use item is taken (leaving its empty), a sprayer empties a little.</summary>
        private bool UseUp(Inventory inv, int slot, ItemDefinition def)
        {
            ItemStack st = inv.GetSlot(slot);
            int uses = Math.Max(1, def.Garden.Uses);
            if (uses > 1)
            {
                ItemState state = st.State ?? ItemState.Default;
                float spent = state.Spent + 1f / uses;
                if (spent < 0.999f)
                {
                    inv.SetSlotRaw(slot, st.WithState(state.WithSpent(spent)));
                    return true;
                }
                if (st.Quantity == 1 && !string.IsNullOrEmpty(def.Garden.Empty))
                {
                    // The last of it: the sprayer stays where it was, empty.
                    inv.SetSlotRaw(slot, new ItemStack(def.Garden.Empty, 1, MaxDurability(def.Garden.Empty), null, null));
                    return true;
                }
            }
            if (!inv.TryRemove(def.Id, 1)) return false;
            if (string.IsNullOrEmpty(def.Garden.Empty) || inv.TryAdd(def.Garden.Empty, 1)) return true;
            inv.PutBack(new ItemStack(def.Id, 1));
            return false;
        }

        private int MaxDurability(string itemId) => _content.Items.TryGet(itemId, out ItemDefinition d) ? d.MaxDurability : 0;

        private static int SlotOf(Inventory inv, string itemId)
        {
            for (int i = 0; i < inv.SlotsAtHand; i++)
                if (!inv.GetSlot(i).IsEmpty && inv.GetSlot(i).ItemId == itemId && inv.Available(itemId) > 0) return i;
            return -1;
        }

        /// <summary>
        /// Harvests a ripe plot atomically: crop plus some seed back, or nothing if it does not fit. A grain crop is cut
        /// with a reaping tool from <paramref name="into"/> (worn by the work); pulled by hand, half of it is lost.
        /// </summary>
        public OpResult Harvest(Structure plot, Inventory into)
        {
            FarmSpec spec = Spec(plot, out OpResult error);
            if (spec == null) return error;
            if (!plot.Crop.Planted) return OpResult.Fail("empty", "Nothing is planted.");
            if (!plot.Crop.Ready) return OpResult.Fail("not_ready", $"Still growing ({plot.Crop.Growth * 100:0}%).");
            CropPlan plan = Plan(plot.Crop.SeedId, spec);
            if (!plan.Valid) return OpResult.Fail("unknown_crop", "This crop is unknown and cannot be harvested.");
            int crop = _rng.Range(plan.YieldMin, plan.YieldMax + 1);
            int seeds = _rng.Range(plan.SeedMin, plan.SeedMax + 1);
            if (plot.Crop.Protected) crop++;
            int reaper = plan.Reap ? ReapingTool(into) : -1;
            if (plan.Reap && reaper < 0) crop = Math.Max(1, (crop + 1) / 2);
            var yield = new List<ItemAmount> { new ItemAmount(plan.Crop, crop) };
            if (seeds > 0) yield.Add(new ItemAmount(plot.Crop.SeedId, seeds));
            if (!into.TryAddAll(yield)) return OpResult.Fail("inventory_full", "Not enough room for the harvest.");
            string tool = reaper >= 0 ? _content.Items.NameOf(into.GetSlot(reaper).ItemId) : "";
            if (reaper >= 0 && _content.Items.TryGet(into.GetSlot(reaper).ItemId, out ItemDefinition t)) into.Wear(reaper, t.Tool.WearPerUse);
            plot.Crop.SeedId = "";
            plot.Crop.Growth = 0f;
            plot.Crop.Fertilized = false;
            plot.Crop.Protected = false;
            plot.Crop.Mulched = false;
            foreach (ItemAmount a in yield) _tech?.Record(UnlockTrigger.CraftItem, a.ItemId, a.Quantity);
            string how = plan.Reap ? (reaper >= 0 ? $" with the {tool}" : " by hand (a scythe or sickle would save half of it)") : "";
            return OpResult.Success($"Harvested {Names.Counted(crop, _content.Items.NameOf(plan.Crop))}{how}" + (seeds > 0 ? $" and {Counted.Of(seeds, "seed")}." : "."));
        }

        /// <summary>The slot of a tool in <paramref name="inv"/> that reaps (a scythe, a sickle), or -1.</summary>
        public int ReapingTool(Inventory inv)
        {
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (!st.IsEmpty && _content.Items.TryGet(st.ItemId, out ItemDefinition d) && d.Tool != null && d.Tool.Can("reap")) return i;
            }
            return -1;
        }

        private FarmSpec Spec(Structure plot, out OpResult error)
        {
            error = default;
            FarmSpec spec = plot != null && plot.IsComplete ? _content.Building(plot.DefId)?.Farm : null;
            if (spec == null || plot.Crop == null)
            {
                error = OpResult.Fail("not_farm", "This is not a finished planter bed.");
                return null;
            }
            return spec;
        }
    }
}
