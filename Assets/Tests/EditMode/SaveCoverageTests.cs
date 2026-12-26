using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Afterfall.Core;
using Afterfall.Domain.AI;
using Afterfall.Domain.Animals;
using Afterfall.Domain.Colony;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Corpses;
using Afterfall.Domain.Crafting;
using Afterfall.Domain.Items;
using Afterfall.Domain.Power;
using Afterfall.Domain.Survival;
using Afterfall.Domain.Vehicles;
using Afterfall.Domain.Weather;
using Afterfall.Domain.World;
using Afterfall.Persistence;
using Afterfall.Services;
using NUnit.Framework;

namespace Afterfall.Tests
{
    /// <summary>
    /// Guards against state that silently is not saved. Every public property of the state classes gets a value it never
    /// has by default, the world is saved and loaded, and every property must come back. A new property fails here until
    /// WorldStateMapper maps it, or it is listed under <see cref="Transient"/> with the reason it need not be.
    /// </summary>
    public class SaveCoverageTests
    {
        /// <summary>Not saved on purpose: worked out again by the simulation.</summary>
        private static readonly Dictionary<string, string> Transient = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["PlayerState.FeltTemperatureC"] = "worked out ten times a second",
            ["PlayerState.Sheltered"] = "worked out ten times a second",
            ["ColonistState.FeltTemperatureC"] = "worked out by the colony tick",
            ["ColonistState.MoraleTarget"] = "worked out by the colony tick",
            ["ColonistState.MoraleReasons"] = "worked out by the colony tick",
            ["VehicleState.Towing"] = "rebuilt from the towed vehicle's TowedBy",
            ["WorkZone.Status"] = "written by the next planning pass",
            ["PowerState.NetworkId"] = "numbered when the networks are built",
            ["BatteryState.FlowWatts"] = "measured every power tick",
            ["ReservationToken.InventoryId"] = "the job's source and destination",
        };

        /// <summary>Compared, but not given a made-up value: these must name something that exists, or choose the generator.</summary>
        private static readonly HashSet<string> Kept = new HashSet<string>(StringComparer.Ordinal)
        {
            "GameSettings.WorldVersion", "GameSettings.BasinParcelRevision", "GameSettings.BasinContent",
            "PlayerState.Id", "PlayerState.VehicleId", "Structure.Id", "Structure.DefId", "Structure.State", "Structure.SeedKey", "Structure.SourceItem",
            "VehicleState.Id", "VehicleState.DefId", "VehicleState.SeedKey", "VehicleState.TowedBy", "ColonistState.Id", "ZombieState.Id",
            "AnimalState.Id", "AnimalState.Kind", "AnimalState.SeedKey", "Job.Id", "ResourceNodeState.Id", "ResourceNodeState.DefId", "WorkZone.Id",
            "WorldDrop.Id", "CorpseState.Id", "MapMarker.Id", "ReadingState.ItemId", "CraftJob.RecipeId", "MachineState.RecipeId", "AnimalState.Leash", "AnimalState.BowTie"
        };

        // ------------------------------------------------------------------ the tests

        [Test]
        public void EveryPropertyOfTheWorldsState_ComesBack()
        {
            GameSession s = TestSupport.NewSession(31);
            WorldState w = s.World;
            var fill = new Filler();
            fill.Object(w.Settings);
            fill.Object(w.Threat);
            fill.Object(w.Weather);
            fill.Object(w.Metrics);
            WorldState l = RoundTrip(w);
            var lost = new List<string>();
            Compare(w.Settings, l.Settings, "GameSettings", lost);
            Compare(w.Threat, l.Threat, "ThreatState", lost);
            Compare(w.Weather, l.Weather, "WeatherState", lost);
            Compare(w.Metrics, l.Metrics, "PlaythroughMetrics", lost);
            Report(lost, fill);
        }

        [Test]
        public void EveryPropertyOfTheSurvivor_ComesBack()
        {
            GameSession s = TestSupport.NewSession(32);
            PlayerState p = s.Player;
            p.EnsureCondition();
            p.Reading = new ReadingState { ItemId = "wood" };
            p.Crafting.Jobs.Add(new CraftJob { RecipeId = TestSupport.Content.Recipes.Keys.First() });
            var fill = new Filler();
            fill.Object(p);
            PlayerState q = RoundTrip(s.World).Player;
            var lost = new List<string>();
            Compare(p, q, "PlayerState", lost);
            Report(lost, fill);
        }

        [Test]
        public void EveryPropertyOfWhatLivesInTheWorld_ComesBack()
        {
            GameSession s = TestSupport.NewSession(33);
            WorldState w = s.World;
            Vec3 at = s.Player.Position;
            var fill = new Filler();
            var pairs = new List<(object Saved, Func<WorldState, object> Loaded, string Name)>();
            void Add<T>(T saved, Func<WorldState, T> loaded) where T : class
            {
                Assert.IsNotNull(saved, typeof(T).Name);
                fill.Object(saved);
                pairs.Add((saved, loaded, typeof(T).Name));
            }

            foreach (string def in new[] { "furnace", "generator", "battery_bank", "tilled_plot", "campfire", "storage_crate", "door_entrance" })
            {
                Assert.IsNotNull(TestSupport.Content.Building(def), def);
                Structure built = TestSupport.Build(w, def, new Vec3(at.X + 5f, at.Y, at.Z + 4f + w.Structures.Count % 30));
                // A machine without a recipe is never half way through one.
                if (built.Machine != null) built.Machine.RecipeId = TestSupport.Content.Recipes.Values.First(r => r.Station == def).Id;
                Add(built, l => l.Structures[built.Id]);
            }
            var car = new VehicleState { Id = w.Ids.Allocate(), DefId = TestSupport.Content.Vehicles.Keys.First(), Position = at };
            VehicleDefinition carDef = TestSupport.Content.Vehicle(car.DefId);
            car.Storage = new Inventory(w.Ids.Allocate(), TestSupport.Content.Items, carDef.StorageSlots, carDef.StorageMaxWeight, null, "trunk");
            car.Glovebox = new Inventory(w.Ids.Allocate(), TestSupport.Content.Items, carDef.GloveboxSlots, carDef.GloveboxMaxWeight, null, "glovebox");
            w.AddVehicle(car);
            Add(car, l => l.Vehicles[car.Id]);
            // A lightbar that is not fitted is never on.
            car.Fitted.Clear();
            car.LightbarOn = false;

            ZombieState z = new ZombieState { Id = w.Ids.Allocate(), Position = at };
            w.Zombies[z.Id] = z;
            Add(z, l => l.Zombies[z.Id]);

            ColonistState c = w.Colonists.Values.First();
            Add(c, l => l.Colonists[c.Id]);

            var a = new AnimalState { Id = w.Ids.Allocate(), Position = at };
            w.AddAnimal(a);
            Add(a, l => l.Animals[a.Id]);

            var j = new Job { Id = w.Ids.Allocate() };
            w.Jobs[j.Id] = j;
            Add(j, l => l.Jobs[j.Id]);

            ResourceNodeState n = w.ResourceNodes.Values.First();
            Add(n, l => l.ResourceNodes[n.Id]);

            var zone = new WorkZone { Id = w.Ids.Allocate() };
            w.WorkZones[zone.Id] = zone;
            Add(zone, l => l.WorkZones[zone.Id]);
            zone.Radius = WorkZone.MaxRadius;

            var drop = new WorldDrop { Id = w.Ids.Allocate(), Contents = TestSupport.NewInventory(w) };
            w.AddDrop(drop);
            Add(drop, l => l.Drops[drop.Id]);

            var body = new CorpseState { Id = w.Ids.Allocate(), Contents = TestSupport.NewInventory(w) };
            w.AddCorpse(body);
            Add(body, l => l.Corpses[body.Id]);

            var grave = new GraveState();
            w.Graves.Add(grave);
            Add(grave, l => l.Graves[0]);

            Assert.IsTrue(w.Navigation.AddMarker(w.Ids.Allocate(), "x", at, MarkerKind.Custom, out MapMarker marker).Ok);
            Add(marker, l => l.Navigation.Markers.Single(m => m.Id == marker.Id));

            WorldState loaded = RoundTrip(w);
            var lost = new List<string>();
            foreach (var pair in pairs) Compare(pair.Saved, pair.Loaded(loaded), pair.Name, lost);
            Report(lost, fill);
        }

        [Test]
        public void EveryPropertyOfAnItemsState_ComesBack()
        {
            ConstructorInfo make = typeof(ItemState).GetConstructors().OrderByDescending(x => x.GetParameters().Length).First();
            var given = new List<object>();
            var fill = new Filler();
            foreach (ParameterInfo p in make.GetParameters())
            {
                if (p.Name == "contents") given.Add(new List<ItemStack> { new ItemStack("wood", 2) });
                else if (p.Name == "parts") given.Add(new List<string> { "wood" });
                else if (p.Name == "magazine") given.Add("stone");
                else if (p.Name == "fluid") given.Add("water");
                else if (p.Name == "created") given.Add(12.25);
                else if (p.ParameterType == typeof(float)) given.Add(0.25f + 0.03125f * given.Count);
                else given.Add(fill.Value(p.ParameterType, p.DefaultValue, "ItemState." + p.Name));
            }
            var state = (ItemState)make.Invoke(given.ToArray());
            WorldState w = TestSupport.NewSession(34).World;
            Structure built = TestSupport.Build(w, "storage_crate", w.Player.Position);
            built.SourceItem = "wood";
            built.SourceState = state;
            ItemState back = RoundTrip(w).Structures[built.Id].SourceState;
            Assert.IsNotNull(back);
            var lost = new List<string>();
            foreach (PropertyInfo p in typeof(ItemState).GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (p.GetIndexParameters().Length == 0) CompareValue(p.GetValue(state), p.GetValue(back), "ItemState." + p.Name, lost);
            Assert.IsEmpty(lost, string.Join("\n", lost));
        }

        [Test]
        public void TheTransientList_NamesOnlyRealProperties()
        {
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (Type t in typeof(WorldState).Assembly.GetTypes())
                foreach (MemberInfo m in t.GetMembers(BindingFlags.Public | BindingFlags.Instance)) known.Add(t.Name + "." + m.Name);
            Assert.IsEmpty(Transient.Keys.Concat(Kept).Where(k => !known.Contains(k)).ToList());
        }

        [Test]
        public void ANewCheck_WarnsButNeverRefusesAnOldSave()
        {
            GameSession s = TestSupport.NewSession(35);
            WorldState w = s.World;
            VehicleState car = w.Vehicles.Values.First();
            Assert.IsEmpty(SaveValidator.Validate(w), "A new world is sound.");
            // Two trunks with one id: such a save used to load, so it still must.
            w.Navigation.AddMarker(car.Id, "twice", s.Player.Position, MarkerKind.Custom, out _);
            Assert.IsNotEmpty(SaveValidator.Validate(w));
            var warnings = new List<string>();
            WorldState l = SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "t", 0), TestSupport.Content, warnings);
            Assert.IsNotNull(l);
            Assert.IsTrue(warnings.Any(x => x.Contains("Duplicate id")), string.Join("\n", warnings));
        }

        // ------------------------------------------------------------------ filling and comparing

        private static WorldState RoundTrip(WorldState w) => SaveSerializer.Deserialize(SaveSerializer.Serialize(w, "t", 0), TestSupport.Content, null);

        private static void Report(List<string> lost, Filler fill)
        {
            Assert.IsEmpty(fill.Unknown, "Teach the filler these types: " + string.Join(", ", fill.Unknown));
            Assert.Greater(fill.Count, 5);
            Assert.IsEmpty(lost, "Not saved (map it in WorldStateMapper, or list it as transient with the reason):\n" + string.Join("\n", lost));
        }

        private static IEnumerable<PropertyInfo> StateOf(Type t) => t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && !Transient.ContainsKey(p.DeclaringType.Name + "." + p.Name))
            // Worked out from the others when it can neither be set nor changed.
            .Where(p => p.GetSetMethod() != null || (typeof(IEnumerable).IsAssignableFrom(p.PropertyType) && p.PropertyType != typeof(string)));

        /// <summary>Gives every settable property a value different from the one it has.</summary>
        private sealed class Filler
        {
            private int _next = 1;
            public int Count;
            public readonly List<string> Unknown = new List<string>();

            public void Object(object target)
            {
                foreach (PropertyInfo p in StateOf(target.GetType()))
                {
                    string name = p.DeclaringType.Name + "." + p.Name;
                    if (Kept.Contains(name)) continue;
                    object now = p.GetValue(target);
                    // Contents have tests of their own.
                    if (p.PropertyType == typeof(Inventory)) continue;
                    if (p.PropertyType == typeof(ItemState)) continue;
                    if (now is IDictionary map)
                    {
                        Dictionary(map, name);
                        continue;
                    }
                    if (now is IList list)
                    {
                        List(list, name);
                        continue;
                    }
                    if (p.PropertyType.IsClass && p.PropertyType != typeof(string))
                    {
                        if (now != null) Object(now);
                        else if (!typeof(IDictionary).IsAssignableFrom(p.PropertyType) && !IsComponent(p.PropertyType)) Unknown.Add(name + " is null");
                        continue;
                    }
                    if (p.GetSetMethod() == null) continue;
                    p.SetValue(target, Value(p.PropertyType, now, name));
                    Count++;
                }
            }

            /// <summary>A building has only the parts its kind has; each is filled on a building that has it.</summary>
            private static bool IsComponent(Type t) => t == typeof(Domain.Industry.MachineState) || t == typeof(GeneratorState) || t == typeof(BatteryState) ||
                t == typeof(Domain.Farming.CropState) || t == typeof(HeaterState) || t == typeof(PowerState) ||
                // Of a bomb that smokes; FireTests save one.
                t == typeof(SmokeField);

            private void Dictionary(IDictionary map, string name)
            {
                Type[] kv = map.GetType().GetGenericArguments();
                // A key that content knows, for the ones checked against it.
                object key = kv[0] == typeof(string) ? (map.Contains("stone") ? "wood" : "stone") : Value(kv[0], null, name);
                map[key] = Value(kv[1], null, name);
                Count++;
            }

            private void List(IList list, string name)
            {
                Type e = list.GetType().GetGenericArguments()[0];
                if (e.IsClass && e != typeof(string))
                {
                    if (list.Count == 0) list.Add(Activator.CreateInstance(e));
                    foreach (object o in list) Object(o);
                }
                else list.Add(Value(e, null, name));
                Count++;
            }

            public object Value(Type t, object now, string name)
            {
                Type inner = Nullable.GetUnderlyingType(t) ?? t;
                int n = _next++;
                if (inner == typeof(bool)) return !(now is bool b && b);
                if (inner == typeof(int)) return (now is int i ? i : 0) + n;
                if (inner == typeof(long)) return (now is long k ? k : 0L) + n;
                // Exact in binary, so that they come back to the bit.
                if (inner == typeof(float)) return (now is float f ? f : 0f) + n + 0.375f;
                if (inner == typeof(double)) return (now is double d ? d : 0.0) + n + 0.6875;
                // An id of an item, for the ones checked against the content.
                if (inner == typeof(string)) return (string)now == "wood" ? "stone" : "wood";
                if (inner == typeof(Vec3)) return new Vec3(n + 0.5f, n + 0.25f, n + 0.125f);
                if (inner == typeof(EntityId)) return new EntityId(n);
                if (inner == typeof(ReservationToken)) return new ReservationToken(new EntityId(n), n + 1);
                if (inner.IsEnum)
                {
                    foreach (object v in Enum.GetValues(inner))
                        if (!v.Equals(now) && Convert.ToInt64(v) != 0) return v;
                }
                Unknown.Add($"{name} ({t.Name})");
                return now;
            }
        }

        private static void Compare(object saved, object loaded, string path, List<string> lost)
        {
            if (saved == null && loaded == null) return;
            if (saved == null || loaded == null)
            {
                lost.Add($"{path}: {(loaded == null ? "gone" : "appeared")}");
                return;
            }
            foreach (PropertyInfo p in StateOf(saved.GetType())) CompareValue(p.GetValue(saved), p.GetValue(loaded), path + "." + p.Name, lost);
        }

        private static void CompareValue(object a, object b, string path, List<string> lost)
        {
            if (a == null || b == null || a is string || a.GetType().IsPrimitive || a.GetType().IsEnum || a is Vec3 || a is EntityId)
            {
                bool same = Equals(a, b) || ((a as string ?? "").Length == 0 && (b as string ?? "").Length == 0 && (a is string || b is string));
                if (!same) lost.Add($"{path}: saved {a ?? "null"}, loaded {b ?? "null"}");
            }
            else if (a is ReservationToken t)
            {
                if (t.Id != ((ReservationToken)b).Id) lost.Add(path);
            }
            else if (a is Inventory inv)
            {
                var other = (Inventory)b;
                if (inv.Id != other.Id || inv.SlotCount != other.SlotCount) lost.Add(path);
            }
            else if (a is IDictionary map)
            {
                var other = (IDictionary)b;
                if (map.Count != other.Count) lost.Add($"{path}: saved {map.Count} entries, loaded {other.Count}");
                foreach (DictionaryEntry e in map)
                    if (other.Contains(e.Key)) CompareValue(e.Value, other[e.Key], $"{path}[{e.Key}]", lost);
                    else lost.Add($"{path}[{e.Key}]: gone");
            }
            else if (a is IEnumerable many)
            {
                List<object> x = many.Cast<object>().ToList(), y = ((IEnumerable)b).Cast<object>().ToList();
                if (x.Count != y.Count) lost.Add($"{path}: saved {x.Count} entries, loaded {y.Count}");
                for (int i = 0; i < Math.Min(x.Count, y.Count); i++) CompareValue(x[i], y[i], $"{path}[{i}]", lost);
            }
            else if (a is ItemStack stack)
            {
                if (stack.ItemId != ((ItemStack)b).ItemId || stack.Quantity != ((ItemStack)b).Quantity) lost.Add(path);
            }
            else Compare(a, b, path, lost);
        }
    }
}
