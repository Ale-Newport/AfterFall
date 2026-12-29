using System;
using System.Collections.Generic;
using Afterfall.Core;
using Afterfall.Domain.Outbreak;

namespace Afterfall.Domain.World
{
    /// <summary>
    /// The street doors of the coast's buildings: whose they are, and which were locked when their people left. A locked house
    /// opens with a key a neighbour sometimes kept, by slipping its latch, or by force.
    /// </summary>
    public static class FrontDoors
    {
        public const string DefId = "door_entrance";

        public const float LockedHomes = 0.3f, LockedShops = 0.4f, SpareKeyChance = 0.6f;

        public static bool IsStreetDoor(PlanFixture f) => f.DefId == DefId && f.Floor == 0;

        /// <summary>Whether a street door was left locked (fixed by its key).</summary>
        public static bool Locked(int seed, PlanFixture f, bool shop) => Locked(seed, f.Key, shop);

        public static bool Locked(int seed, string key, bool shop) =>
            DeterministicRandom.Derive(seed, "frontlock:" + key).Chance(shop ? LockedShops : LockedHomes);

        /// <summary>
        /// Whether a building's street doors are the ones their people left, some of them locked. A shop keeps its door open until
        /// its district is evacuated.
        /// </summary>
        public static bool AsLeft(GameSettings settings, OutbreakTimeline fall, bool shop, Vec3 house, double now) =>
            settings.LockedHouses && settings.IsCoast() && !(shop && fall != null && fall.StageAt(house, now) < DistrictStage.Evacuation);

        /// <summary>
        /// The key of the <paramref name="index"/>-th street door of a city block's building, counted along its front, out of the id
        /// of its plan: a row of houses has one for each of them.
        /// </summary>
        public static string KeyOf(string plan, int index, int doors) => doors > 1 ? $"{plan}:f0:h{index}:door:entrance" : plan + ":f0:door:entrance";

        /// <summary>Whether a city block's street doors are those of a shop or a public building, told without its plan (<see cref="AlarmRules.IsShop"/>).</summary>
        public static bool OfAShop(PropPlacement b) => b.Kind != "city_semi" && b.Kind != "city_terrace" && b.Kind != "city_church";

        /// <summary>
        /// The household a street door belongs to, as the part its things' keys have after the floor: "h1:" for one of a pair of
        /// houses, "" for a building with one.
        /// </summary>
        public static string Household(BuildingPlan plan, PlanFixture door)
        {
            string rest = door.Key.Substring(plan.Id.Length); // ":f0:h1:door:entrance"
            const string floor = ":f0:";
            int start = rest.IndexOf(floor, StringComparison.Ordinal), end = rest.IndexOf("door:", StringComparison.Ordinal);
            return start < 0 || end < start + floor.Length ? "" : rest.Substring(start + floor.Length, end - start - floor.Length);
        }

        /// <summary>The address behind a street door: "178 Elm Avenue" for its half of "178–180 Elm Avenue", else the building's name.</summary>
        public static string Address(BuildingPlan plan, PlanFixture door)
        {
            const string number = "No. ";
            PlanRoom hall = plan.RoomAt(0, door.X, door.Z - 1f) ?? plan.RoomAt(0, door.X, door.Z + 1f);
            int comma = hall != null ? hall.Name.IndexOf(',') : -1, space = plan.Name.IndexOf(' ');
            if (comma < 0 || space < 0 || !hall.Name.StartsWith(number, StringComparison.Ordinal)) return plan.Name;
            return hall.Name.Substring(number.Length, comma - number.Length) + plan.Name.Substring(space);
        }

        /// <summary>
        /// The street doors of a building that are locked, by key, with the name of each lock; and the kitchen cupboards next door
        /// where a spare key lies, by key.
        /// </summary>
        public static Dictionary<string, string> LocksOf(BuildingPlan plan, int seed, out Dictionary<string, string> spareKeys)
        {
            var locks = new Dictionary<string, string>(StringComparer.Ordinal);
            spareKeys = new Dictionary<string, string>(StringComparer.Ordinal);
            bool shop = AlarmRules.IsShop(plan, true);
            var doors = plan.Fixtures.FindAll(IsStreetDoor);
            foreach (PlanFixture d in doors)
                if (Locked(seed, d, shop)) locks[d.Key] = Address(plan, d);
            if (shop || doors.Count < 2) return locks;
            foreach (PlanFixture d in doors)
            {
                if (!locks.TryGetValue(d.Key, out string name) || !DeterministicRandom.Derive(seed, "sparekey:" + d.Key).Chance(SpareKeyChance)) continue;
                // A neighbour whose own door is open kept it.
                PlanFixture next = doors.Find(o => !locks.ContainsKey(o.Key) && Household(plan, o) != Household(plan, d));
                if (next == null) continue;
                string prefix = plan.Id + ":f0:" + Household(plan, next);
                PlanFixture kitchen = plan.Fixtures.Find(f => f.Floor == 0 && f.LootTable == "kitchen" && f.Key.StartsWith(prefix, StringComparison.Ordinal));
                if (kitchen != null) spareKeys[kitchen.Key] = name;
            }
            return locks;
        }
    }
}
