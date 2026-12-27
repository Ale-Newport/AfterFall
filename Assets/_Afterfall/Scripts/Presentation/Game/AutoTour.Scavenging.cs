using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Afterfall.Core;
using Afterfall.Domain.Construction;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;
using Afterfall.Presentation.UI;
using Afterfall.Services;
using UnityEngine;
using UnityEngine.UIElements;

namespace Afterfall.Presentation
{
    // The first hours on the coast: the house of one's own, a kitchen gone through, furniture taken apart, a door boarded up,
    // another forced and its alarm silenced, the journal, the crafting list and everything within reach.
    public sealed partial class AutoTour
    {
        partial void RegisterScavengingScenes() => _scenes["scavenging"] = ScavengingScene;

        /// <summary>
        /// The rules every tour plays by: street doors all open, so scenes can walk into any house, and things taken at once.
        /// The scavenging scene turns the clock on for itself.
        /// </summary>
        private static NewGameSetup TourRules()
        {
            var setup = new NewGameSetup();
            setup.Settings.Add(s =>
            {
                s.LockedHouses = false;
                s.TimedLooting = false;
            });
            return setup;
        }

        private IEnumerator ScavengingScene(GameController gc)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            StartingHome home = w.Home;
            Check(home != null, "The game began with a house of one's own");
            if (home == null) yield break;
            RemoveZombies(gc);
            SkipTo(gc, 11);
            bool timed = w.Settings.TimedLooting;
            w.Settings.TimedLooting = true;
            Inventory bag = s.Player.Inventory;
            foreach (string item in new[] { "hammer", "crowbar", "screwdriver" }) bag.TryAdd(item, 1);
            Line($"{home.Name} is {Vec3.DistanceXZ(s.Player.Position, home.Door):0} m from the stop; the journal says: {s.Journal.Next?.Text}");
            yield return Seconds(1f);
            yield return Capture("sc01_arrival");

            // ---- the house
            Structure front = w.Structures.Values.FirstOrDefault(x => x.DefId == FrontDoors.DefId && x.LockId == home.Name);
            Check(front != null, "Its street door is there");
            if (front == null) yield break;
            Vector3 Out(Structure door, Vec3 outside, float metres) =>
                door.Position.ToUnity() + Flat(outside.ToUnity() - door.Position.ToUnity()).normalized * metres;
            StandAndLook(gc, Out(front, home.Door, 7f), front.Position.ToUnity() + Vector3.up);
            yield return Until(() => gc.Sync.StructureViewOf(front.Id) != null && gc.NavReady, 30f);
            yield return Seconds(1.5f);
            Check(home.Reached, "Coming back to it is noticed");
            yield return Capture("sc02_own_house");
            StandAndLook(gc, Out(front, home.Door, 1.3f), front.Position.ToUnity() + Vector3.up);
            yield return Seconds(0.5f);
            if (!front.DoorOpen) s.ToggleDoor(front.Id);
            Check(front.DoorOpen, "Its door opens");

            // ---- a kitchen gone through
            PlacedPlan house = NearbyBuildings(w, home).FirstOrDefault(b => b.Plan.Id == home.Plan);
            Structure kitchen = w.Structures.Values.FirstOrDefault(x => x.SeedKey.StartsWith(home.Plan, System.StringComparison.Ordinal) && x.Storage != null && x.Storage.Count("matchbox") > 0);
            StructureView cupboard = kitchen != null ? gc.Sync.StructureViewOf(kitchen.Id) : null;
            Check(cupboard != null, "The supplies are in its kitchen");
            if (cupboard == null) yield break;
            StandAndLook(gc, RoomSpot(gc, house, kitchen.Position.ToUnity(), 1.2f), kitchen.Position.ToUnity() + Vector3.up * 0.8f);
            yield return Seconds(0.6f);
            Line("At the kitchen: " + gc.CurrentPrompt);
            cupboard.Interact(gc);
            yield return null;
            Check(s.Looting.Searching == kitchen.Storage.Id && s.Unsearched(kitchen.Storage.Id), "The first look through it takes a moment");
            yield return Until(() => s.Looting.Progress01 > 0.45f, 5f);
            yield return Capture("sc03_going_through_it");
            yield return Until(() => !s.Looting.Busy, 10f);
            Check(!s.Unsearched(kitchen.Storage.Id), "Then what is in it is known");
            yield return Seconds(0.3f);
            yield return Capture("sc04_supplies");
            var window = gc.Ui.CurrentWindow as ContainerWindow;
            int bottles = kitchen.Storage.Count("water_bottle"), had = bag.Count("water_bottle"), waiting = 0;
            float began = Time.time;
            window?.TakeAll();
            waiting = s.Looting.Moves.Count;
            yield return Until(() => s.Looting.Moves.Count < waiting, 5f);
            yield return Capture("sc05_taking_it");
            yield return Until(() => !s.Looting.Busy, 30f);
            Check(window != null && bag.Count("water_bottle") >= had + bottles, $"Took {waiting} stacks one after the other in {Time.time - began:0.0} s");
            gc.Ui.CloseWindow();
            yield return Seconds(0.4f);
            Check(cupboard.Prompt(gc).Contains(kitchen.Storage.IsEmpty ? "(empty)" : "(searched)"), "Its prompt says so: " + cupboard.Prompt(gc));

            // ---- furniture taken apart, by holding the key
            FittingView wooden = Object.FindObjectsByType<FittingView>(FindObjectsSortMode.None)
                .Where(f => f.ComesApart && AtHome(house, kitchen, f.Key))
                .OrderBy(f => Vector3.Distance(f.FocusPoint, gc.Player.transform.position)).FirstOrDefault();
            Check(wooden != null, "There is furniture to take apart");
            if (wooden != null)
            {
                string key = wooden.Key;
                int planks = bag.Count("planks");
                StandAndLook(gc, RoomSpot(gc, house, wooden.FocusPoint, 1.1f), wooden.FocusPoint);
                yield return Seconds(0.5f);
                yield return Capture("sc06_table");
                gc.ScriptedHold = Held.TakeApart;
                yield return Until(() => s.HeldWork01 > 0.4f || w.RemovedFittings.Contains(key), 10f);
                yield return Capture("sc07_taking_it_apart");
                yield return Until(() => w.RemovedFittings.Contains(key), 20f);
                gc.ScriptedHold = Held.None;
                yield return Seconds(1.5f);
                Check(w.RemovedFittings.Contains(key) && bag.Count("planks") > planks, $"Took the {FittingView.Label(wooden != null ? wooden.Kind : "furniture")} apart for {bag.Count("planks") - planks} planks");
                yield return Capture("sc08_gone");
            }

            // ---- a door boarded up from inside
            bag.TryAdd("planks", 6);
            bag.TryAdd("nails", 20);
            StandAndLook(gc, Out(front, home.Door, -1.3f), front.Position.ToUnity() + Vector3.up);
            yield return Seconds(0.5f);
            if (front.DoorOpen) s.ToggleDoor(front.Id);
            yield return Seconds(1f);
            Line("At the door: " + gc.CurrentPrompt);
            gc.ScriptedHold = Held.BoardUp;
            yield return Until(() => PlankRules.Count(front) >= 2, 25f);
            gc.ScriptedHold = Held.None;
            yield return Seconds(1f);
            Check(PlankRules.Count(front) >= 2 && !s.ToggleDoor(front.Id).Ok, $"Boarded it up: {PlankRules.Describe(front)}");
            yield return Capture("sc09_boarded_up");
            int before = bag.Count("planks");
            gc.ScriptedHold = Held.TakeApart;
            yield return Until(() => !PlankRules.Boarded(front), 25f);
            gc.ScriptedHold = Held.None;
            yield return Seconds(0.8f);
            Check(!PlankRules.Boarded(front) && bag.Count("planks") > before, $"Took the planks off again; {bag.Count("planks") - before} are still good");

            // ---- everything within reach
            StandAndLook(gc, RoomSpot(gc, house, kitchen.Position.ToUnity(), 1.2f), kitchen.Position.ToUnity() + Vector3.up * 0.8f);
            yield return Seconds(0.5f); // the session learns where the survivor stands
            s.DropFromSlot(Slot(bag, "nails"), 5);
            yield return Seconds(1f);
            gc.Ui.ToggleNearby();
            yield return Seconds(0.4f);
            var nearby = gc.Ui.CurrentWindow as NearbyWindow;
            Check(nearby != null && nearby.Places.Count > 1 && nearby.Places.Any(p => p.IsGround),
                "Within reach: " + (nearby == null ? "no window" : string.Join(", ", nearby.Places.Select(p => p.Name))));
            yield return Until(() => !s.Looting.Busy, 6f);
            yield return Seconds(0.3f);
            yield return Capture("sc10_within_reach");
            NearbyPlace ground = nearby?.Places.FirstOrDefault(p => p.IsGround);
            if (ground != null)
            {
                nearby.PickLike(ground);
                yield return Seconds(0.3f);
                yield return Capture("sc11_on_the_ground");
                nearby.TakeAll();
                yield return Until(() => !s.Looting.Busy, 15f);
                yield return Seconds(0.8f);
                Check(!nearby.Places.Any(p => p.IsGround), "Picked everything up off the floor");
            }
            gc.Ui.CloseWindow();

            // ---- the journal and the crafting list
            gc.Ui.ToggleJournal();
            yield return Seconds(0.5f);
            Check(gc.Ui.CurrentWindow is JournalWindow && w.ObjectivesMet.Count >= 3, $"The journal has {w.ObjectivesMet.Count} of {s.Journal.All.Count} ticked; next: {s.Journal.Next?.Text}");
            yield return Capture("sc12_journal");
            gc.Ui.OpenInventory();
            yield return Seconds(1.5f);
            var crafting = gc.Ui.CurrentWindow as InventoryWindow;
            int rows = crafting?.Root.Query<Button>(className: "recipe-row").ToList().Count ?? 0;
            Check(rows > 3 && rows < 40, $"The crafting list draws {rows} rows for {s.RecipeBook.All.Count} recipes");
            yield return Capture("sc13_crafting");
            crafting?.ShowUses("planks");
            yield return Seconds(1f);
            yield return Capture("sc14_recipes_with_planks");
            gc.Ui.CloseWindow();

            // ---- an infected at the closed door, seen from beside it
            yield return DoorStruck(gc, house, front, home.Door.ToUnity());

            // ---- another street door, locked, forced with the crowbar; an alarm if one is near enough
            yield return BreakIn(gc, home);
            w.Settings.TimedLooting = timed;
        }

        /// <summary>The survivor inside, an infected outside: it strikes the door from an arm away, and what is left of the leaf hangs away from it.</summary>
        private IEnumerator DoorStruck(GameController gc, PlacedPlan house, Structure door, Vector3 outside)
        {
            GameSession s = gc.Session;
            BuildingDefinition def = s.Content.Building(door.DefId);
            Vector3 at = door.Position.ToUnity(), outward = Flat(outside - at).normalized, along = Vector3.Cross(Vector3.up, outward);
            RemoveZombies(gc);
            if (door.DoorOpen) s.ToggleDoor(door.Id);
            StandAndLook(gc, RoomSpot(gc, house, at - outward * 1.2f, 1f), at + Vector3.up);
            yield return Seconds(1f);
            Camera side = SideCamera(gc);
            var z = s.Zombies.Spawn(Ground(gc, at + outward * 3f).ToSim(), "wanderer", s.Rng);
            try
            {
                float whole = door.Health = def.MaxHealth, shout = 0f;
                float until = Time.realtimeSinceStartup + P(25f);
                while (door.Health >= whole && Time.realtimeSinceStartup < until)
                {
                    // The survivor makes noise behind the door.
                    shout -= Time.deltaTime;
                    if (shout <= 0f)
                    {
                        shout = 1f;
                        s.EmitNoise(s.Player.Position, 14f, "tour");
                    }
                    yield return null;
                }
                float off = Mathf.Abs(Vector3.Dot(z.Position.ToUnity() - at, outward));
                Vector3 eye = at + outward * 0.7f + Vector3.up * 1.5f;
                float left = Free(eye, -along), right = Free(eye, along);
                side.fieldOfView = 50f;
                Look(side, eye + (right >= left ? along : -along) * Mathf.Min(2.8f, Mathf.Max(left, right) - 0.2f), at + outward * 0.4f + Vector3.up);
                side.enabled = true;
                yield return Still("sc19_struck_from_outside");
                Check(door.Health < whole && off > 0.5f && off < 1.2f, $"An infected strikes the closed door from {off:0.00} m away ({door.Health:0} of {whole:0} left)");
                door.Health = Mathf.Min(door.Health, def.MaxHealth * 0.31f);
                yield return Until(() => DoorRules.IsBroken(door, def), 12f);
                bool front = DoorRules.InFront(door, z.Position);
                yield return Seconds(0.5f);
                yield return Still("sc20_broken_from_outside");
                Check(DoorRules.IsBroken(door, def) && door.HangsBack == front, "The broken door hangs away from it");
            }
            finally
            {
                UnityEngine.Object.Destroy(side.gameObject);
                RemoveZombies(gc);
                door.Health = def.MaxHealth;
                s.Player.Vitals.Wounds.Clear();
                s.Player.Vitals.Health = s.Player.Vitals.MaxHealth;
            }
            yield return Seconds(0.5f);
        }

        /// <summary>Metres from a point to the first solid thing in a direction, 3 at the most.</summary>
        private static float Free(Vector3 from, Vector3 way) =>
            Physics.Raycast(from, way, out RaycastHit hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.distance : 3f;

        private IEnumerator BreakIn(GameController gc, StartingHome home)
        {
            GameSession s = gc.Session;
            WorldState w = s.World;
            PlacedPlan target = null;
            PlanFixture entrance = null;
            float nearest = float.MaxValue;
            foreach (PlacedPlan placed in NearbyBuildings(w, home))
            {
                PlanFixture f = placed.Plan.Id == home.Plan ? null : placed.Plan.Fixtures.FirstOrDefault(FrontDoors.IsStreetDoor);
                if (f == null || !AlarmRules.Armed(w.Seed, placed.Plan.Id, AlarmRules.IsShop(placed.Plan, true))) continue;
                float d = Vec3.DistanceXZ(placed.ToWorld(f.X, f.Z, 0), home.Door);
                if (d >= nearest) continue;
                nearest = d;
                target = placed;
                entrance = f;
            }
            Check(target != null, "There is a building with an alarm in the neighbourhood");
            if (target == null) yield break;
            // Outside is the side of the door with no room behind it.
            float side = target.Plan.RoomAt(0, entrance.X, entrance.Z + 1f) == null ? 1f : -1f;
            Vector3 stand = target.ToWorld(entrance.X, entrance.Z + side * 1.5f, 0).ToUnity(), at = target.ToWorld(entrance.X, entrance.Z, 0).ToUnity();
            StandAndLook(gc, stand, at + Vector3.up);
            Structure door = null;
            yield return Until(() => (door = w.StructureAtKey(entrance.Key)) != null && gc.Sync.StructureViewOf(door.Id) != null, 40f);
            Check(door != null, $"At {target.Plan.Name}, {nearest:0} m from home");
            if (door == null) yield break;
            RemoveZombies(gc);
            door.LockId = target.Plan.Name;
            door.DoorLocked = true;
            StandAndLook(gc, stand, door.Position.ToUnity() + Vector3.up);
            yield return Seconds(1f);
            Line("At the locked door: " + gc.CurrentPrompt);
            yield return Capture("sc15_locked_door");
            gc.ScriptedHold = Held.TakeApart;
            yield return Until(() => s.HeldWork01 > 0.5f || door.DoorOpen, 15f);
            yield return Capture("sc16_prying");
            yield return Until(() => door.DoorOpen, 20f);
            gc.ScriptedHold = Held.None;
            yield return Seconds(0.8f);
            Check(door.DoorOpen && door.LockBroken, "Prised it open with the crowbar; its lock is broken");
            BuildingAlarm alarm = w.Alarms.FirstOrDefault();
            Check(alarm != null, "Its alarm goes off");
            yield return Capture("sc17_forced");
            if (alarm == null) yield break;
            Vector3 panel = alarm.Position.ToUnity();
            StandAndLook(gc, panel + Quaternion.Euler(0f, alarm.Yaw, 0f) * Vector3.forward * 1.2f + Vector3.down * 1.4f, panel);
            yield return Seconds(1f);
            Line("At the panel: " + gc.CurrentPrompt);
            yield return Capture("sc18_alarm_panel");
            float t = 0f;
            OpResult quiet = OpResult.Fail("none", "");
            while (w.Alarms.Count > 0 && t < 12f)
            {
                quiet = s.SilenceAlarm(alarm.Key, Time.deltaTime);
                t += Time.deltaTime;
                yield return null;
            }
            Check(w.Alarms.Count == 0, $"Silenced it in {t:0.0} s: {quiet.Message}");
        }

        /// <summary>The buildings of the nine chunks around the starting house.</summary>
        private static IEnumerable<PlacedPlan> NearbyBuildings(WorldState w, StartingHome home)
        {
            int cx = WorldLayout.ChunkOf(home.Door.X), cz = WorldLayout.ChunkOf(home.Door.Z);
            for (int z = cz - 1; z <= cz + 1; z++)
                for (int x = cx - 1; x <= cx + 1; x++)
                    foreach (PropPlacement b in w.Layout.EnsureChunk(x, z).Blocks) yield return BuildingPlans.PlaceCityBlock(b);
        }

        /// <summary>Whether a piece of furniture stands on the ground floor of the household a thing belongs to.</summary>
        private static bool AtHome(PlacedPlan house, Structure thing, string key)
        {
            if (!WorldState.TryFitting(key, out string plan, out int piece) || plan != house.Plan.Id || piece >= house.Plan.Decor.Count) return false;
            PlanDecor d = house.Plan.Decor[piece];
            house.ToPlan(thing.Position, out float x, out float z, out _);
            // "No. 178, kitchen": the rooms of one of a pair of houses share the part before the comma.
            string Half(PlanRoom room) => room == null || room.Name.IndexOf(',') < 0 ? "" : room.Name.Substring(0, room.Name.IndexOf(','));
            return d.Floor == 0 && Half(house.Plan.RoomAt(0, d.X, d.Z)) == Half(house.Plan.RoomAt(0, x, z));
        }

        /// <summary>A spot about <paramref name="distance"/> from a thing in a house where a person fits, in the same room.</summary>
        private static Vector3 RoomSpot(GameController gc, PlacedPlan house, Vector3 thing, float distance)
        {
            if (house == null) return FreeSpotNear(gc, thing, distance);
            house.ToPlan(thing.ToSim(), out float tx, out float tz, out _);
            PlanRoom room = house.Plan.RoomAt(0, tx, tz);
            int solid = Layers.Mask(Layers.Structure, Layers.Prop, Layers.Resource);
            for (float d = distance; d < distance + 1.6f; d += 0.2f)
                for (int i = 0; i < 16; i++)
                {
                    float a = i * Mathf.PI / 8f;
                    Vector3 p = thing + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    house.ToPlan(p.ToSim(), out float x, out float z, out _);
                    if (room == null || house.Plan.RoomAt(0, x, z) != room) continue;
                    p.y = Physics.Raycast(new Vector3(p.x, thing.y + 1.4f, p.z), Vector3.down, out RaycastHit hit, 3f, Layers.SolidMask, QueryTriggerInteraction.Ignore) ? hit.point.y + 0.05f : thing.y;
                    if (!Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.6f, 0.3f, solid, QueryTriggerInteraction.Ignore)) return p;
                }
            return FreeSpotNear(gc, thing, distance);
        }

        private static int Slot(Inventory bag, string item)
        {
            for (int i = 0; i < bag.SlotCount; i++)
                if (bag.GetSlot(i).ItemId == item) return i;
            return 0;
        }
    }
}
