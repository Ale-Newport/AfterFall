using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.Progress;
using Afterfall.Domain.Survival;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    public enum FittingAction { None, Store, Rest, Toilet, Wash, Laundry, Workbench, Craft, Examine, Exercise, Play, Dry, Appliance, Dishes }

    public sealed partial class GameSession
    {
        // A bench is usable while working beside it. No reference to a streamed Unity object survives here.
        // The workbench of a house the survivor last worked at: at hand for as long as they stay beside it.
        private Vec3? _bench;
        private string _benchKey;

        public static FittingAction ActionFor(string kind)
        {
            switch (kind)
            {
                case "examine": return FittingAction.Examine;
                case "exercise": return FittingAction.Exercise;
                case "instrument":
                case "stage":
                case "screen":
                case "arcade": return FittingAction.Play;
                case "dryer": return FittingAction.Dry;
                case "dishwasher": return FittingAction.Dishes;
                case "coffee_maker":
                case "espresso_machine":
                case "water_cooler":
                case "hot_dog_roller":
                case "popcorn_machine":
                case "toaster": return FittingAction.Appliance;
                case "toilet": return FittingAction.Toilet;
                case "washer": return FittingAction.Laundry;
                case "shower":
                case "bathtub":
                case "sink": return FittingAction.Wash;
                case "workbench": return FittingAction.Workbench;
                case "armchair":
                case "reading":
                case "pew":
                case "altar":
                case "plant":
                case "sofa":
                case "bench":
                case "bed":
                case "log_seat": return FittingAction.Rest;
                case "prep":
                case "kitchen":
                case "desk":
                case "display":
                case "trolley":
                case "reception":
                case "luggage":
                case "pallet":
                case "table":
                case "dining":
                case "shop_rack":
                case "mailboxes":
                case "nightstand":
                case "tv":
                case "coffee_table":
                case "sideboard": return FittingAction.Store;
                case "craft": return FittingAction.Craft;
                default: return FittingAction.None;
            }
        }

        public string PlacedUse(Structure s)
        {
            if (!s.IsComplete || Content.Building(s.DefId).IsBroken(s.Health)) return null;
            if (s.DefId == "loot_sink") return "sink";
            switch (FurnitureRules.StatsOf(Content, s)?.Kind)
            {
                case FurnitureRules.Latrine: return "toilet";
                case FurnitureRules.Washroom:
                    if (s.SourceItem == "low_level_toilet" || s.SourceItem == "porcelain_toilet" || s.SourceItem == "wall_urinal") return "toilet";
                    return s.SourceItem == "shower_set" ? "shower" : "sink";
                case FurnitureRules.Laundry: return s.SourceItem == "washer_dryer" ? "washer" : "dishwasher";
                case FurnitureRules.Fitness: return "exercise";
                case FurnitureRules.Infirmary: return "examine";
                case FurnitureRules.Appliance: return s.SourceItem;
                case FurnitureRules.Stage: return "stage";
                case FurnitureRules.Screen: return "screen";
                case FurnitureRules.Ventilation: return "dryer";
                case FurnitureRules.Instrument: return "instrument";
                case FurnitureRules.Amusement: return "arcade";
                case FurnitureRules.Seat: return s.SourceItem == "futon" ? "sofa" : "bench";
                case FurnitureRules.Table:
                case FurnitureRules.Counter: return "craft";
                case FurnitureRules.Memorial:
                case FurnitureRules.Picture:
                case FurnitureRules.Decor:
                case FurnitureRules.Plant: return "reading";
                default: return null;
            }
        }

        private bool InFittingRange(Vec3 position) => Math.Abs(Player.Position.Y - position.Y) <= 1.9f &&
            Vec3.Distance(Player.Position, position) <= InteractRange;

        public OpResult UseFitting(string kind, string key, Vec3 position, out Inventory storage)
        {
            storage = null;
            if (Player.Vitals.IsDead) return OpResult.Fail("dead", DeadReason);
            if (!InFittingRange(position)) return OpResult.Fail("range", "Move closer on this floor.");
            var v = Player.Vitals;
            switch (ActionFor(kind))
            {
                case FittingAction.Examine:
                    if (v.Wounds.Count == 0) return OpResult.Success($"Health {v.Health:0}/{v.MaxHealth:0} · Sickness {v.Sickness:0}%.");
                    return OpResult.Success(WoundRules.Apply(v, v.Wounds[0], WoundRules.Examine, null));
                case FittingAction.Exercise:
                    if (v.Stamina < 15f) return OpResult.Fail("tired", "Rest before another set.");
                    v.Stamina -= 15f;
                    v.SinceExertion = 0f;
                    v.Warmth = Math.Min(100f, v.Warmth + 8f);
                    Practise(SkillIds.Fitness, 0.4f);
                    return OpResult.Success($"Warmed up. Body warmth {v.Warmth:0}%.");
                case FittingAction.Play:
                    if (kind != "instrument" && !HasPower(position)) return NoMains(position);
                    OpResult played = SitDown(15f, 10f, 30f, "You take a break. The noise may attract infected.", true);
                    if (played.Ok) EmitNoise(position, kind == "stage" ? 42 : kind == "instrument" ? 24 : 9, kind);
                    return played;
                case FittingAction.Appliance:
                    if (!HasPower(position)) return NoMains(position);
                    return PrepareRefreshment(kind, position);
                case FittingAction.Dry:
                    if (!HasPower(position)) return NoMains(position);
                    int dried = 0;
                    if (Player.Worn != null)
                        for (int i = 0; i < Player.Worn.SlotCount; i++)
                        {
                            var piece = Player.Worn.GetSlot(i);
                            if (!(piece.State?.Wet > 0f)) continue;
                            Player.Worn.SetSlotRaw(i, piece.WithState(piece.State.WithWet(0f)));
                            dried++;
                        }
                    return dried == 0 ? OpResult.Fail("dry", "Your clothes are dry.") : OpResult.Success($"Dried {Counted.Of(dried, "worn piece")}.");
                case FittingAction.Dishes:
                    if (!HasPower(position)) return NoMains(position);
                    for (int i = 0; i < Player.Inventory.SlotCount; i++)
                    {
                        var piece = Player.Inventory.GetSlot(i);
                        if (!(piece.State?.Dirt > 0f) || piece.ItemId == "water_bottle" || piece.ItemId == "empty_bottle" ||
                            Content.Items.Get(piece.ItemId)?.Fluid == null) continue;
                        OpResult wash = UseWashWater(position);
                        if (!wash.Ok) return wash;
                        Player.Inventory.SetSlotRaw(i, piece.WithState(piece.State.WithDirt(0f)));
                        return OpResult.Success("Cleaned a drinking vessel. " + wash.Message);
                    }
                    return OpResult.Fail("clean", "No dirty drinking vessels in the backpack.");
                case FittingAction.Store:
                    if (string.IsNullOrEmpty(key)) return OpResult.Fail("address", "Missing furniture address.");
                    if (World.RemovedFittings.Contains(key)) return OpResult.Fail("missing", "Nothing there.");
                    FittedStore store = World.StoreAt(key);
                    if (store == null) store = MakeFittedStore(kind, key, position);
                    if (!CanAccess(store.Contents.Id, out string reason)) return OpResult.Fail("access", reason);
                    storage = store.Contents;
                    return OpResult.Success();
                case FittingAction.Workbench:
                    _bench = position;
                    _benchKey = key;
                    return OpResult.Success("Workbench available while nearby.");
                case FittingAction.Craft:
                    return OpResult.Success();
                case FittingAction.Rest:
                    OpResult sat = kind == "reading" || kind == "altar" || kind == "plant"
                        ? SitDown(15f, 5f, 12f, "You take a moment to yourself.")
                        : SitDown(kind == "bed" ? 55f : 25f, 3f, 0f, "You sit down and catch your breath.");
                    if (sat.Ok) Rested();
                    return sat;
                case FittingAction.Toilet:
                    if (v.Bladder <= 0f) return OpResult.Fail("empty", "No need right now.");
                    v.Bladder = 0f;
                    v.Hygiene = Math.Max(0f, v.Hygiene - 4f);
                    return OpResult.Success("Relieved. Wash your hands at the sink.");
                case FittingAction.Wash:
                    if (v.Hygiene >= 100f) return OpResult.Fail("clean", "Already clean.");
                    OpResult water = UseWashWater(position);
                    if (!water.Ok) return water;
                    v.Hygiene = kind == "sink" ? Math.Min(100f, v.Hygiene + 35f) : 100f;
                    return OpResult.Success($"Hygiene {v.Hygiene:0}%. {water.Message}");
                case FittingAction.Laundry:
                    Inventory worn = Player.Worn;
                    bool dirty = false;
                    if (worn != null)
                        for (int i = 0; i < worn.SlotCount; i++)
                            if (worn.GetSlot(i).State?.Dirt > 0f) dirty = true;
                    if (!dirty) return OpResult.Fail("clean", "No dirty clothes worn.");
                    OpResult rinse = UseWashWater(position);
                    if (!rinse.Ok) return rinse;
                    for (int i = 0; i < worn.SlotCount; i++)
                    {
                        ItemStack st = worn.GetSlot(i);
                        if (st.State?.Dirt > 0f) worn.SetSlotRaw(i, st.WithState(st.State.WithDirt(0f).WithWet(1f)));
                    }
                    return OpResult.Success("Washed your clothes. " + rinse.Message);
                default: return OpResult.Fail("unknown", "No use available.");
            }
        }

        /// <summary>The cupboard of a piece of furniture nobody has opened yet, with what lies in it (<see cref="FittedLoot"/>).</summary>
        private FittedStore MakeFittedStore(string kind, string key, Vec3 position)
        {
            int slots = kind == "pallet" || kind == "shop_rack" ? 16 : kind == "nightstand" || kind == "mailboxes" ? 3 : 8;
            var store = new FittedStore
            {
                Id = World.Ids.Allocate(), Key = key, Position = position, Unsearched = true,
                Contents = new Inventory(World.Ids.Allocate(), Content.Items, slots, label: kind.Replace('_', ' '))
            };
            using (ItemClock.At(LootDate(position))) FittedLoot.Fill(Content, store.Contents, kind, key, World.Seed, World.Settings.LootAbundance);
            World.AddFittedStore(store);
            return store;
        }

        private OpResult PrepareRefreshment(string kind, Vec3 position)
        {
            Inventory bag = Player.Inventory;
            if (kind == "coffee_maker" || kind == "espresso_machine" || kind == "water_cooler")
            {
                bool coffee = kind != "water_cooler";
                if (coffee && bag.Available("coffee") < 1) return OpResult.Fail("coffee", "Bring coffee and water.");
                OpResult water = UseWashWater(position);
                if (!water.Ok) return water;
                if (coffee)
                {
                    bag.TryRemove("coffee", 1);
                    Player.Vitals.Stamina = Math.Min(Player.Vitals.MaxStamina, Player.Vitals.Stamina + 30f);
                    FeelDrink("coffee", 250);
                }
                Player.Vitals.Thirst = Math.Min(100, Player.Vitals.Thirst + 25f);
                Did(Deeds.Drink);
                return OpResult.Success((coffee ? "Brewed a coffee. " : "Had a glass of water. ") + water.Message);
            }
            string ingredient = kind == "toaster" ? "bread" : kind == "popcorn_machine" ? "corn" : "sausage";
            string meal = kind == "toaster" ? "toast" : kind == "popcorn_machine" ? "popcorn" : "hotdog";
            var taken = new List<ItemStack>();
            if (!bag.TryTake(ingredient, 1, taken)) return OpResult.Fail("food", "Bring " + Content.Items.NameOf(ingredient) + ".");
            var state = taken[0].State;
            bool spoiled = FoodRules.FreshnessOf(Content.Items.Get(ingredient), state, ItemClock.Now) == Freshness.Rotten || state?.Cook == CookState.Burnt;
            if (!spoiled && bag.TryAdd(meal, 1, state: (state ?? new ItemState()).WithCook(CookState.Cooked)))
                return OpResult.Success("Prepared " + Content.Items.NameOf(meal) + ".");
            bag.TryAddStack(taken[0]);
            return OpResult.Fail("food", spoiled ? "Use an unspoiled ingredient." : "Make room in your backpack.");
        }

        private OpResult UseWashWater(Vec3 position)
        {
            foreach (Structure s in World.StructuresNear(position, FurnitureRules.Reach))
            {
                if (s.Machine == null || !s.IsComplete || !s.Enabled || Vec3.DistanceXZ(s.Position, position) > FurnitureRules.Reach) continue;
                var def = Content.Building(s.DefId);
                if (def?.Machine?.Station == FurnitureRules.WaterPumpStation && !def.IsBroken(s.Health) && Farming.PumpHasPower(s))
                    return OpResult.Success("Used running water.");
            }
            if (CityWater(position)) return OpResult.Success("Used running water.");
            Inventory bag = Player.Inventory;
            var taken = new List<ItemStack>();
            if (!bag.TryTake("water_bottle", 1, taken)) return NoWater(position);
            if (bag.TryAdd("empty_bottle", 1)) return OpResult.Success("Returned the empty bottle.");
            foreach (ItemStack stack in taken) bag.TryAddStack(stack);
            return OpResult.Fail("space", "Make space for the empty bottle.");
        }

        // Only new Basin games accrue needs. Keep old survival balances and colonist schedules intact.
        internal void TickHygiene(double dt)
        {
            if (!World.Settings.HasDistrictLinks() || dt <= 0 || (World.Settings.IsCreative() && World.Settings.CreativeInvulnerable)) return;
            float hours = (float)(dt / World.Clock.SecondsPerGameHour);
            var v = Player.Vitals;
            float drain = hours * World.Settings.SurvivalDrain;
            v.Bladder = Math.Min(100f, v.Bladder + 12f * drain * (Asleep ? 0.45f : 1f));
            if (v.Bladder >= 100f && !v.IsDead) HaveAccident();
            v.Hygiene = Math.Max(0f, v.Hygiene - (Player.Activity.Sprinting ? 3f : 1.5f) * drain);
        }
    }
}
