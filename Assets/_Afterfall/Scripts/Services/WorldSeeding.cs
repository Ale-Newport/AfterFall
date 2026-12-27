using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Content;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Services
{
    /// <summary>
    /// Creates the layout's keyed fixtures (doors, furniture and containers of planned buildings)
    /// that the world does not have yet. A new game gets all of them; a save made before a building
    /// existed gets that building's fixtures once, on load, so new content appears in old worlds
    /// without touching anything the player already has.
    /// </summary>
    public static partial class WorldSeeding
    {
        /// <summary>Everything the layout has that a loaded world lacks: fixtures and vehicles, survivors, then livestock.</summary>
        public static void EnsureAll(WorldState world, ContentDatabase content)
        {
            EnsureFixtures(world, content);
            EnsureSurvivors(world, content);
            EnsureAnimals(world);
        }

        /// <summary>
        /// Creates the keyed survivors of <paramref name="seeds"/> that the world does not have yet (a chunk's when it
        /// is first seeded, or the layout's in a save made before they existed); returns how many.
        /// </summary>
        public static int SeedSurvivors(WorldState world, ContentDatabase content, List<SurvivorSeed> seeds)
        {
            if (seeds.Count == 0) return 0;
            var present = new HashSet<string>(StringComparer.Ordinal);
            foreach (Afterfall.Domain.Colony.ColonistState c in world.Colonists.Values)
                if (c.SeedKey.Length > 0) present.Add(c.SeedKey);
            int created = 0;
            foreach (SurvivorSeed seed in seeds)
            {
                if (string.IsNullOrEmpty(seed.Key) || present.Contains(seed.Key) || world.Outbreak.Gone.Contains(seed.Key)) continue;
                Afterfall.Domain.Colony.ColonySystem.NewSurvivor(world, content, seed);
                present.Add(seed.Key);
                created++;
            }
            return created;
        }

        /// <summary>
        /// Creates the keyed animals of <paramref name="seeds"/> that the world does not have yet (a chunk's when it is first
        /// seeded, or the layout's in a save made before livestock existed); returns how many.
        /// </summary>
        public static int SeedAnimals(WorldState world, List<AnimalSeed> seeds) => Afterfall.Domain.Animals.LivestockRules.Seed(world, seeds);

        /// <summary>The layout's keyed animals missing from a loaded world.</summary>
        public static int EnsureAnimals(WorldState world) => SeedAnimals(world, world.Layout.Animals);

        /// <summary>The layout's keyed survivors missing from a loaded world.</summary>
        public static int EnsureSurvivors(WorldState world, ContentDatabase content) => SeedSurvivors(world, content, world.Layout.Survivors);

        /// <summary>Returns how many fixtures were created.</summary>
        public static int EnsureFixtures(WorldState world, ContentDatabase content) =>
            SeedFixtures(world, content, world.Layout.Fixtures, world.Layout.Vehicles);

        /// <summary>
        /// Creates the given keyed fixtures and vehicles that the world does not have yet; returns how many. What is found in
        /// them has aged since <paramref name="lootDate"/> and <paramref name="loadDate"/> (game hours); from now on without.
        /// </summary>
        public static int SeedFixtures(WorldState world, ContentDatabase content, List<FixtureSeed> fixtures, List<VehicleSeed> vehicleSeeds, Func<FixtureSeed, double> lootDate = null, Func<Vec3, double> loadDate = null)
        {
            int created = 0;
            foreach (FixtureSeed f in fixtures)
            {
                if (world.HasStructureKey(f.Key) || world.RemovedFittings.Contains(f.Key)) continue;
                BuildingDefinition def = content.Building(f.DefId);
                if (def == null) continue;
                Structure s = StructureFactory.Create(world, def, f.Position, f.Yaw, StructureState.Complete);
                s.PlayerBuilt = false;
                s.PoiId = f.PoiId;
                s.SeedKey = f.Key;
                s.LockId = f.LockId ?? "";
                s.DoorLocked = def.IsDoor && f.Locked;
                // Some lockers hang a padlock whose key is long gone; its own stream, so no other fixture's loot moves.
                if (def.Id == LockRules.LockerFixture && s.Storage != null && content.Items.Contains(LockRules.LockerPadlock)
                    && DeterministicRandom.Derive(world.Seed, "padlock:" + f.Key).Chance(LockRules.LockerPadlockChance))
                {
                    s.Padlock = LockRules.LockerPadlock;
                    s.LockId = "a locker's padlock";
                    s.StorageLocked = true;
                }
                StructureFactory.InitializeComponents(world, content, s);
                if (s.Storage != null)
                {
                    if (!string.IsNullOrEmpty(f.LootTable) && content.LootTables.TryGetValue(f.LootTable, out LootTable table))
                    {
                        // Each fixture rolls from its own stream, so adding fixtures never changes others' loot.
                        var rng = DeterministicRandom.Derive(world.Seed, "fixture:" + f.Key);
                        using ItemClock.Dated dated = ItemClock.At(lootDate?.Invoke(f) ?? ItemClock.Now);
                        foreach (ItemAmount a in table.Roll(rng, world.Settings.LootAbundance)) s.Storage.AddUpTo(a.ItemId, a.Quantity);
                        CatalogLoot.Fill(content, s.Storage, f.LootTable, world.Seed, "fixture:" + f.Key, world.Settings.LootAbundance);
                    }
                    foreach (string lockId in f.KeysInside)
                        if (content.Items.Contains(DoorRules.KeyItem)) s.Storage.TryAddStack(new ItemStack(DoorRules.KeyItem, 1, 0, lockId));
                    foreach (string item in f.ItemsInside)
                        if (content.Items.Contains(item)) s.Storage.AddUpTo(item, 1);
                }
                s.Touched = false;
                world.AddStructure(s);
                created++;
            }

            var vehicles = new HashSet<string>(StringComparer.Ordinal);
            foreach (Afterfall.Domain.Vehicles.VehicleState v in world.Vehicles.Values)
                if (!string.IsNullOrEmpty(v.SeedKey)) vehicles.Add(v.SeedKey);
            foreach (VehicleSeed seed in vehicleSeeds)
            {
                if (vehicles.Contains(seed.Key) || !VehicleLoot.SpotIsFree(world, seed)) continue;
                Afterfall.Domain.Vehicles.VehicleDefinition def = content.Vehicle(seed.DefId);
                if (def == null) continue;
                Afterfall.Domain.Vehicles.VehicleState v = Make(world, content, def, seed);
                v.SeedKey = seed.Key;
                v.Paint = seed.Paint;
                v.Fuel = Math.Min(def.FuelCapacity, seed.Fuel);
                v.Engine = seed.Engine;
                v.Body = seed.Body;
                v.Tyres = seed.Tyres;
                v.Battery = seed.Battery;
                v.Locked = seed.Locked;
                v.LockId = seed.LockId ?? "";
                v.KeyInIgnition = seed.KeyInIgnition;
                // Whoever parked it left when everybody did: their food is as old as that in the houses.
                using ItemClock.Dated dated = ItemClock.At(loadDate?.Invoke(seed.Position) ?? ItemClock.Now);
                foreach (string item in seed.TrunkItems)
                    if (content.Items.Contains(item)) v.Storage.AddUpTo(item, 1);
                if (v.Glovebox != null)
                {
                    foreach (string item in seed.GloveboxItems)
                        if (content.Items.Contains(item)) v.Glovebox.AddUpTo(item, 1);
                    if (seed.KeyInGlovebox && !string.IsNullOrEmpty(v.LockId) && content.Items.Contains(Afterfall.Domain.Vehicles.VehicleRules.KeyItem))
                        v.Glovebox.TryAddStack(new ItemStack(Afterfall.Domain.Vehicles.VehicleRules.CarKeyFor(content.Items), 1, 0, v.LockId));
                }
                VehicleLoot.Load(world, content, v, seed.LootTable);
                world.AddVehicle(v);
                created++;
            }
            return created;
        }

        /// <summary>
        /// A vehicle that uses up exactly the ids that the old draw of three kinds used up in its place (none for those of a
        /// building, which it did not have), so that the people and animals made after it are who they always were.
        /// </summary>
        private static Afterfall.Domain.Vehicles.VehicleState Make(WorldState world, ContentDatabase content, Afterfall.Domain.Vehicles.VehicleDefinition def, VehicleSeed seed)
        {
            if (seed.Key.StartsWith(BasinWorld.ServicePrefix, StringComparison.Ordinal)) return VehicleService.Create(world, content, def, seed.Position, seed.Yaw, seed.Key);
            bool had = (content.Vehicle(seed.Drawn) ?? def).HasGlovebox;
            if (def.HasGlovebox && !had) return VehicleService.Create(world, content, def, seed.Position, seed.Yaw, seed.Key, 2);
            Afterfall.Domain.Vehicles.VehicleState v = VehicleService.Create(world, content, def, seed.Position, seed.Yaw);
            if (had && !def.HasGlovebox) world.Ids.Allocate();
            return v;
        }
    }
}
