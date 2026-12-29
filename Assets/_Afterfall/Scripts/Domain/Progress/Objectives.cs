using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.Items;
using Afterfall.Domain.Outbreak;
using Afterfall.Domain.Technology;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Progress
{
    /// <summary>What meets an objective.</summary>
    public enum ObjectiveTrigger
    {
        /// <summary>Something the survivor did (<see cref="Deeds"/>), Count times.</summary>
        Deed,

        /// <summary>Reaching the starting house.</summary>
        Home,

        /// <summary>Having something to fight with in hand.</summary>
        Weapon,

        /// <summary>Wearing a bag.</summary>
        Bag,

        /// <summary>Living through Count nights.</summary>
        Night,

        /// <summary>Having had Count of an item (Target).</summary>
        Acquire,

        /// <summary>Having found or made a tool that takes furniture apart (<see cref="DismantleRules.Tools"/>).</summary>
        Tool,

        /// <summary>Having built Count of a building (Target; "a|b" takes either).</summary>
        Build,

        /// <summary>Knowing a technology (Target).</summary>
        Technology,

        /// <summary>Count survivors in the settlement.</summary>
        Recruit,

        /// <summary>Driving with the engine running.</summary>
        Drive,

        /// <summary>A building of the survivor's with power.</summary>
        Power
    }

    /// <summary>Things a survivor does that leave no other trace, counted for the journal.</summary>
    public static class Deeds
    {
        public const string Drink = "drink", Eat = "eat", Search = "search", Rest = "rest", Fire = "fire", TakeApart = "take_apart", Board = "board",
            BreakIn = "break_in", Register = "register";
    }

    /// <summary>One line of the journal (Content/objectives.json, in the order they are offered).</summary>
    public sealed class ObjectiveDefinition
    {
        public string Id { get; set; } = "";

        /// <summary>The heading it stands under ("The first day").</summary>
        public string Group { get; set; } = "";

        /// <summary>What to do, in a few words.</summary>
        public string Text { get; set; } = "";

        /// <summary>How to do it and why it matters.</summary>
        public string Teach { get; set; } = "";

        public ObjectiveTrigger Trigger { get; set; }
        public string Target { get; set; } = "";
        public int Count { get; set; } = 1;

        /// <summary>Objectives that come first; until they are met this one is not put forward (it can still be met).</summary>
        public string[] After { get; set; } = Array.Empty<string>();

        /// <summary>"coast" or "inland" for one that only makes sense there, "" for every world.</summary>
        public string World { get; set; } = "";
    }

    /// <summary>Reads the journal's objectives against the state of the world.</summary>
    public static class ObjectiveRules
    {
        /// <summary>The objectives of this world, in the order they are offered.</summary>
        public static List<ObjectiveDefinition> For(ContentDatabase content, WorldState w)
        {
            var list = new List<ObjectiveDefinition>();
            foreach (ObjectiveDefinition o in content.Objectives.Values)
            {
                if (o.World.Length > 0 && o.World == "coast" != w.Settings.IsCoast()) continue;
                if (o.Trigger == ObjectiveTrigger.Home && w.Home == null) continue;
                // The buses leave in the first days only.
                if (o.Target == Deeds.Register && w.Settings.Outbreak != OutbreakMode.FirstDays) continue;
                list.Add(o);
            }
            return list;
        }

        /// <summary>How far an objective is, 0 to its count.</summary>
        public static int Progress(ObjectiveDefinition o, WorldState w, ContentDatabase content)
        {
            int n = 0;
            switch (o.Trigger)
            {
                case ObjectiveTrigger.Deed:
                    w.Deeds.TryGetValue(o.Target, out n);
                    break;
                case ObjectiveTrigger.Home:
                    n = w.Home != null && w.Home.Reached ? 1 : 0;
                    break;
                case ObjectiveTrigger.Weapon:
                    n = content.Items.TryGet(w.Player.EquippedStack.ItemId ?? "", out ItemDefinition held) && IsWeapon(held) ? 1 : 0;
                    break;
                case ObjectiveTrigger.Bag:
                    n = WearRules.WornIndex(w.Player.Worn, content.Items, EquipSlot.Back) >= 0 ? 1 : 0;
                    break;
                case ObjectiveTrigger.Night:
                    // The night of a day ends at six the next morning.
                    n = w.Clock.Day - 1 - (w.Clock.Hours24 < 6.0 ? 1 : 0);
                    break;
                case ObjectiveTrigger.Acquire:
                    n = Math.Max(w.Tech.GetProgress(UnlockTrigger.AcquireItem, o.Target), o.Count > 1 ? w.Player.Inventory.Available(o.Target) : 0);
                    break;
                case ObjectiveTrigger.Tool:
                    n = HasTool(w, content) ? 1 : 0;
                    break;
                case ObjectiveTrigger.Build:
                    foreach (string id in o.Target.Split('|')) n += w.Tech.GetProgress(UnlockTrigger.BuildStructure, id);
                    break;
                case ObjectiveTrigger.Technology:
                    n = w.Tech.IsUnlocked(o.Target) ? 1 : 0;
                    break;
                case ObjectiveTrigger.Recruit:
                    foreach (ColonistState c in w.Colonists.Values)
                        if (c.Recruited) n++;
                    break;
                case ObjectiveTrigger.Drive:
                    n = w.Player.InVehicle && w.Vehicles.TryGetValue(w.Player.VehicleId, out VehicleState v) && v.EngineOn ? 1 : 0;
                    break;
                case ObjectiveTrigger.Power:
                    n = AnythingPowered(w, content) ? 1 : 0;
                    break;
            }
            return Math.Max(0, Math.Min(o.Count, n));
        }

        private static bool IsWeapon(ItemDefinition def) => (def.Firearm != null ||
            (def.Tool != null && (def.Tool.Type == ToolType.Weapon || def.Tool.Type == ToolType.Knife || def.Tool.Type == ToolType.Axe || def.Tool.Damage >= 12f)));

        private static bool HasTool(WorldState w, ContentDatabase content)
        {
            Inventory bag = w.Player.Inventory;
            for (int i = 0; i < bag.SlotsAtHand; i++)
            {
                ItemStack st = bag.GetSlot(i);
                if (!st.IsEmpty && content.Items.TryGet(st.ItemId, out ItemDefinition held) && ToolActions.Satisfies(held, DismantleRules.Tools) && (!held.HasDurability || st.Durability > 0)) return true;
            }
            // One that was made and has since worn out or been put away counts as well.
            string craft = TechnologyState.Key(UnlockTrigger.CraftItem, "");
            foreach (string key in w.Tech.Progress.Keys)
                if (key.StartsWith(craft, StringComparison.Ordinal) && content.Items.TryGet(key.Substring(craft.Length), out ItemDefinition made) && ToolActions.Satisfies(made, DismantleRules.Tools)) return true;
            return false;
        }

        private static bool AnythingPowered(WorldState w, ContentDatabase content)
        {
            foreach (Structure s in w.Structures.Values)
                if (s.PlayerBuilt && s.Power != null && s.Power.Powered && content.Building(s.DefId)?.Generator == null) return true;
            return false;
        }

        /// <summary>Why an objective's data is wrong, or null (content validation).</summary>
        public static string Problem(ObjectiveDefinition o, ContentDatabase db)
        {
            if (string.IsNullOrWhiteSpace(o.Text) || string.IsNullOrWhiteSpace(o.Teach) || string.IsNullOrWhiteSpace(o.Group)) return "needs a group, a text and what it teaches";
            if (o.Count < 1) return "Count must be at least 1";
            if (o.World != "" && o.World != "coast" && o.World != "inland") return $"unknown world '{o.World}'";
            foreach (string id in o.After)
                if (!db.Objectives.ContainsKey(id) || id == o.Id) return $"comes after unknown objective '{id}'";
            switch (o.Trigger)
            {
                case ObjectiveTrigger.Acquire: return db.Items.Contains(o.Target) ? null : $"unknown item '{o.Target}'";
                case ObjectiveTrigger.Technology: return db.Techs.ContainsKey(o.Target) ? null : $"unknown technology '{o.Target}'";
                case ObjectiveTrigger.Deed: return string.IsNullOrEmpty(o.Target) ? "names no deed" : null;
                case ObjectiveTrigger.Build:
                    foreach (string id in o.Target.Split('|'))
                        if (db.Building(id) == null) return $"unknown building '{id}'";
                    return null;
                default: return null;
            }
        }
    }

    /// <summary>
    /// The journal: what a survivor might do next, ticked off as it happens (once a second). It gives nothing but direction. A
    /// save from before it starts with what was already done ticked, quietly.
    /// </summary>
    public sealed class Journal : ISimulationSystem
    {
        /// <summary>When something was met in a game older than the journal, or before the game began.</summary>
        public const double BeforeTheJournal = -1.0;

        private readonly WorldState _world;
        private readonly ContentDatabase _content;
        private readonly EventBus _events;
        private readonly List<ObjectiveDefinition> _all;

        public Journal(WorldState world, ContentDatabase content, EventBus events)
        {
            _world = world;
            _content = content;
            _events = events;
            _all = ObjectiveRules.For(content, world);
            if (_world.JournalStarted) return;
            _world.JournalStarted = true;
            if (_world.Clock.ElapsedSeconds > 0.0) CatchUp();
        }

        public string Name => "Journal";

        /// <summary>Every objective of this world, in the order they are offered.</summary>
        public IReadOnlyList<ObjectiveDefinition> All => _all;

        /// <summary>Whether the time for an objective is over in this game (set by the session; null: that never happens).</summary>
        public Func<ObjectiveDefinition, bool> Closed { get; set; }

        /// <summary>Reads the list again: the world has changed what there is to do (a house to go home to, an outbreak begun by hand).</summary>
        public void Refill()
        {
            _all.Clear();
            _all.AddRange(ObjectiveRules.For(_content, _world));
        }

        public bool Met(ObjectiveDefinition o) => _world.ObjectivesMet.ContainsKey(o.Id);

        /// <summary>It was not met in time and never will be: it is not put forward, shown or counted any more.</summary>
        public bool Missed(ObjectiveDefinition o) => Closed != null && !Met(o) && Closed(o);

        /// <summary>Whether what comes before it is done.</summary>
        public bool Offered(ObjectiveDefinition o)
        {
            foreach (string id in o.After)
            {
                // One that this world does not have, or whose time is over, holds nothing up.
                if (_world.ObjectivesMet.ContainsKey(id)) continue;
                foreach (ObjectiveDefinition other in _all)
                    if (other.Id == id && !Missed(other)) return false;
            }
            return true;
        }

        /// <summary>The first objective that is offered, can still be met and is not, or null when everything is done.</summary>
        public ObjectiveDefinition Next
        {
            get
            {
                foreach (ObjectiveDefinition o in _all)
                    if (!Met(o) && Offered(o) && !Missed(o)) return o;
                return null;
            }
        }

        public int Progress(ObjectiveDefinition o) => Met(o) ? o.Count : ObjectiveRules.Progress(o, _world, _content);

        public void Tick(double dt)
        {
            foreach (ObjectiveDefinition o in _all)
            {
                if (Met(o) || ObjectiveRules.Progress(o, _world, _content) < o.Count) continue;
                _world.ObjectivesMet[o.Id] = _world.Clock.ElapsedSeconds;
                _events?.Publish(new ObjectiveMet(o.Id, o.Text));
            }
        }

        /// <summary>
        /// A game that was played before the journal was kept: whoever has lived through a night has eaten, drunk and rested, the
        /// searched containers are counted, and everything the world shows as done is ticked.
        /// </summary>
        private void CatchUp()
        {
            int searched = _world.FittedStores.Count;
            foreach (Structure s in _world.Structures.Values)
                if (!s.PlayerBuilt && s.Searched) searched++;
            Remember(Deeds.Search, searched);
            if (_world.Clock.Day > 1)
                foreach (string deed in new[] { Deeds.Drink, Deeds.Eat, Deeds.Rest }) Remember(deed, 1);
            foreach (Structure s in _world.Structures.Values)
                if (s.PlayerBuilt && s.Heater != null && s.Heater.Lit) Remember(Deeds.Fire, 1);
            TakeStock();
        }

        /// <summary>Ticks off, without a word, what is done already: what a survivor knows and carries when the game begins is no news.</summary>
        public void TakeStock()
        {
            foreach (ObjectiveDefinition o in _all)
                if (!Met(o) && ObjectiveRules.Progress(o, _world, _content) >= o.Count) _world.ObjectivesMet[o.Id] = BeforeTheJournal;
        }

        private void Remember(string deed, int times)
        {
            _world.Deeds.TryGetValue(deed, out int n);
            if (times > n) _world.Deeds[deed] = times;
        }
    }
}
