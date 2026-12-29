using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>A radio (<see cref="RadioRules"/>): what it does, how far it talks and what it runs on.</summary>
    public sealed class RadioStats
    {
        /// <summary><see cref="RadioRules.Broadcast"/>, <see cref="RadioRules.Ham"/> or <see cref="RadioRules.Walkie"/>.</summary>
        public string Kind { get; set; } = RadioRules.Broadcast;

        /// <summary>How far it talks, in metres (a ham radio to survivors, a walkie-talkie to the settlement's set).</summary>
        public float Range { get; set; }

        /// <summary>Game hours it plays from full batteries while on (its own batteries).</summary>
        public float Hours { get; set; } = 24f;

        /// <summary><see cref="RadioRules.OwnBatteries"/> or <see cref="RadioRules.CarBattery"/> (it runs off a car battery carried with it).</summary>
        public string Power { get; set; } = RadioRules.OwnBatteries;

        /// <summary>Item used up to put fresh batteries in ("" = it runs off a car battery).</summary>
        public string Refill { get; set; } = "";
    }

    /// <summary>
    /// Radios. A broadcast radio (or a ham radio) switched on picks up the emergency broadcast: the forecast reaches a day
    /// ahead. A ham radio calls out to survivors not yet met: whoever answers within its range is marked on the map. A
    /// walkie-talkie keeps the survivor in touch with the settlement's set: a colonist with infected on them calls it in.
    /// Radios run down their own batteries while on, or a car battery carried with them.
    /// </summary>
    public static class RadioRules
    {
        public const string Broadcast = "broadcast", Ham = "ham", Walkie = "walkie";
        public const string OwnBatteries = "battery", CarBattery = "car_battery";

        /// <summary>The car battery item, and its charge used per game hour by a radio running off it (0..1).</summary>
        public const string CarBatteryItem = "car_battery";
        public const float CarBatteryDrainPerHour = 0.04f;

        /// <summary>A call on a ham radio takes this much of its power source, and reaches this many survivors at most.</summary>
        public const float CallCost = 0.02f;
        public const int CallReaches = 3;
        public const float CallSeconds = 4f;

        /// <summary>A colonist calls in infected this close to them, once a game hour.</summary>
        public const float WalkieAlarmRadius = 20f;
        public const double WalkieAlarmHours = 1.0;

        /// <summary>How far ahead the emergency broadcast forecasts, in game hours.</summary>
        public const double ForecastHours = 24.0;

        public static bool IsRadio(ItemDefinition d) => d?.Radio != null;
        public static bool IsOn(ItemStack st) => st.State != null && st.State.On;

        /// <summary>Whether <paramref name="d"/> picks up the emergency broadcast (a broadcast or ham radio).</summary>
        public static bool Hears(ItemDefinition d) => d?.Radio != null && (d.Radio.Kind == Broadcast || d.Radio.Kind == Ham);

        /// <summary>A car battery's charge, 0..100 (the item's spent fraction is what is gone).</summary>
        public static float Charge(ItemStack st) => 100f * (1f - Math.Min(1f, Math.Max(0f, st.State?.Spent ?? 0f)));

        /// <summary>The slot of the fullest car battery in <paramref name="inv"/> with charge left, or -1.</summary>
        public static int FullestCarBattery(Inventory inv)
        {
            int best = -1;
            float bestCharge = 0.5f;
            for (int i = 0; i < inv.SlotsAtHand; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || st.ItemId != CarBatteryItem) continue;
                float c = Charge(st);
                if (c <= bestCharge) continue;
                best = i;
                bestCharge = c;
            }
            return best;
        }

        /// <summary>Switches the radio in <paramref name="slot"/> on or off; on needs batteries with charge, or a charged car battery carried.</summary>
        public static OpResult Toggle(Inventory inv, int slot, ItemCatalog items)
        {
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def) || def.Radio == null) return OpResult.Fail("not_radio", "That is not a radio.");
            ItemState state = st.State ?? ItemState.Default;
            string name = Names.Common(def.Name);
            if (state.On)
            {
                inv.SetSlotRaw(slot, st.WithState(state.WithOn(false)));
                return OpResult.Success($"You switch off the {name}.");
            }
            string flat = PowerProblem(inv, st, def, items);
            if (flat.Length > 0) return OpResult.Fail("flat", flat);
            inv.SetSlotRaw(slot, st.WithState(state.WithOn(true)));
            return OpResult.Success($"You switch on the {name}. " + Purpose(def));
        }

        /// <summary>What the radio does once it is on, in a sentence.</summary>
        public static string Purpose(ItemDefinition def)
        {
            switch (def.Radio.Kind)
            {
                case Ham: return $"The emergency broadcast comes through, and you can call out to anyone listening within {MapGeometry.Distance(def.Radio.Range)}.";
                case Walkie: return $"The settlement's walkie-talkie reaches it within {MapGeometry.Distance(def.Radio.Range)}.";
                default: return "The emergency broadcast reads the weather a day ahead.";
            }
        }

        /// <summary>Why the radio has no power ("" if it has).</summary>
        public static string PowerProblem(Inventory inv, ItemStack st, ItemDefinition def, ItemCatalog items)
        {
            string name = Names.Common(def.Name);
            if (def.Radio.Power == CarBattery)
                return FullestCarBattery(inv) < 0 ? $"The {name} runs off a car battery: carry one with charge in it." : "";
            if ((st.State?.Spent ?? 0f) >= 1f)
                return $"The {name}'s batteries are flat." + (string.IsNullOrEmpty(def.Radio.Refill) ? "" : $" Put {items.NameOf(def.Radio.Refill)} in it.");
            return "";
        }

        /// <summary>
        /// Runs every switched-on radio in <paramref name="inv"/> for <paramref name="gameHours"/>: its own batteries run down,
        /// or the fullest car battery carried; a radio without power goes off, said in <paramref name="messages"/>.
        /// </summary>
        public static void Tick(Inventory inv, ItemCatalog items, double gameHours, List<string> messages)
        {
            if (inv == null || gameHours <= 0) return;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !IsOn(st) || !items.TryGet(st.ItemId, out ItemDefinition def) || def.Radio == null) continue;
                if (def.Radio.Power == CarBattery)
                {
                    int b = FullestCarBattery(inv);
                    if (b >= 0) Drain(inv, b, (float)(gameHours * CarBatteryDrainPerHour));
                    if (FullestCarBattery(inv) >= 0) continue;
                    inv.SetSlotRaw(i, st.WithState(st.State.WithOn(false)));
                    messages?.Add($"Your {Names.Common(def.Name)} dies: the car battery is flat.");
                    continue;
                }
                float spent = st.State.Spent + (float)(gameHours / Math.Max(0.01f, def.Radio.Hours));
                if (spent < 1f)
                {
                    inv.SetSlotRaw(i, st.WithState(st.State.WithSpent(spent)));
                    continue;
                }
                inv.SetSlotRaw(i, st.WithState(st.State.WithSpent(1f).WithOn(false)));
                messages?.Add($"Your {Names.Common(def.Name)} dies: the batteries are flat.");
            }
        }

        private static void Drain(Inventory inv, int slot, float amount)
        {
            ItemStack st = inv.GetSlot(slot);
            ItemState state = st.State ?? ItemState.Default;
            inv.SetSlotRaw(slot, st.WithState(state.WithSpent(Math.Min(1f, state.Spent + amount))));
        }

        /// <summary>Whether a switched-on radio in <paramref name="inv"/> picks up the emergency broadcast.</summary>
        public static bool Listening(Inventory inv, ItemCatalog items) => On(inv, items, null) >= 0;

        /// <summary>The slot of the switched-on radio of <paramref name="kind"/> (any that hears the broadcast when null) with the longest range, or -1.</summary>
        public static int On(Inventory inv, ItemCatalog items, string kind)
        {
            int best = -1;
            float range = -1f;
            if (inv == null) return -1;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                ItemStack st = inv.GetSlot(i);
                if (st.IsEmpty || !IsOn(st) || !items.TryGet(st.ItemId, out ItemDefinition def) || def.Radio == null) continue;
                if (kind == null ? !Hears(def) : def.Radio.Kind != kind) continue;
                if (def.Radio.Range <= range) continue;
                best = i;
                range = def.Radio.Range;
            }
            return best;
        }

        /// <summary>Whether a walkie-talkie is in the storage <paramref name="storages"/> (the set the settlement shares).</summary>
        public static bool SettlementHasWalkie(IEnumerable<Structure> storages, ItemCatalog items)
        {
            foreach (Structure s in storages)
                foreach (KeyValuePair<string, int> kv in s.Storage.Totals())
                    if (items.TryGet(kv.Key, out ItemDefinition d) && d.Radio != null && d.Radio.Kind == Walkie) return true;
            return false;
        }

        /// <summary>
        /// Calls out on the ham radio in <paramref name="slot"/> from <paramref name="at"/>: up to <see cref="CallReaches"/> survivors not
        /// yet recruited or heard, within its range and nearest first, answer and are marked on the map. The call takes
        /// <see cref="CallCost"/> of its power.
        /// </summary>
        public static OpResult CallOut(WorldState world, Inventory inv, int slot, ItemCatalog items, Vec3 at)
        {
            ItemStack st = slot >= 0 && slot < inv.SlotCount ? inv.GetSlot(slot) : ItemStack.Empty;
            if (st.IsEmpty || !items.TryGet(st.ItemId, out ItemDefinition def) || def.Radio == null) return OpResult.Fail("not_radio", "That is not a radio.");
            string name = Names.Common(def.Name);
            if (def.Radio.Kind != Ham) return OpResult.Fail("not_ham", $"The {name} cannot reach far enough to call anyone: a ham radio can.");
            if (!IsOn(st)) return OpResult.Fail("off", $"Switch the {name} on first.");
            string flat = PowerProblem(inv, st, def, items);
            if (flat.Length > 0) return OpResult.Fail("flat", flat);
            if (def.Radio.Power == CarBattery) Drain(inv, FullestCarBattery(inv), CallCost);
            else Drain(inv, slot, CallCost);
            var heard = new List<ColonistState>();
            foreach (ColonistState c in world.Colonists.Values)
            {
                if (c.Recruited || c.Leaving || c.HeardOnRadio || c.Vitals.IsDead) continue;
                if (Vec3.DistanceXZ(c.Position, at) <= def.Radio.Range) heard.Add(c);
            }
            if (heard.Count == 0) return OpResult.Success($"You call out on the {name}. Only static answers within {MapGeometry.Distance(def.Radio.Range)}.");
            heard.Sort((a, b) =>
            {
                int d = Vec3.DistanceXZ(a.Position, at).CompareTo(Vec3.DistanceXZ(b.Position, at));
                return d != 0 ? d : a.Id.Value.CompareTo(b.Id.Value);
            });
            var lines = new List<string>();
            bool full = false;
            for (int i = 0; i < heard.Count && i < CallReaches; i++)
            {
                ColonistState c = heard[i];
                // Without room on the map they are not counted as heard: they answer the next call again.
                if (world.Navigation.AddMarker(world.Ids.Allocate(), "Survivor: " + c.Name, c.Position, MarkerKind.Custom, out _).Ok) c.HeardOnRadio = true;
                else full = true;
                lines.Add($"{c.Name} answers from {MapGeometry.Distance(Vec3.DistanceXZ(c.Position, at))} to the {Threats.ThreatDirector.Compass(c.Position - at)}");
            }
            string marked = full ? $" Your map has no room for more markers ({MapNavigation.MaxMarkers}): remove some, and call again to mark them." : " Marked on your map.";
            return OpResult.Success($"You call out on the {name}. " + string.Join("; ", lines) + "." + marked);
        }

        /// <summary>The colonist's walkie call about <paramref name="infected"/> infected on them, as the survivor hears it.</summary>
        public static string WalkieCall(ColonistState c, int infected, Vec3 survivor) =>
            $"{c.Name} (walkie): \"Infected on me, {(infected == 1 ? "one of them" : infected + " of them")}!\" " +
            $"{MapGeometry.Distance(Vec3.DistanceXZ(c.Position, survivor))} to the {Threats.ThreatDirector.Compass(c.Position - survivor)}.";

        /// <summary>The radio in a sentence for the item panel.</summary>
        public static string Describe(ItemStack st, ItemDefinition def)
        {
            if (def?.Radio == null) return "";
            string state = IsOn(st) ? "On" : "Off";
            string power = def.Radio.Power == CarBattery ? "runs off a car battery carried with it"
                : $"batteries {100f * (1f - Math.Min(1f, st.State?.Spent ?? 0f)):0}%";
            return $"{state} · {power}" + (def.Radio.Range > 0f ? $" · reaches {MapGeometry.Distance(def.Radio.Range)}" : "");
        }
    }
}
