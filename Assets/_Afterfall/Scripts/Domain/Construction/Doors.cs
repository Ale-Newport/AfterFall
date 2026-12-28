using Afterfall.Core;
using Afterfall.Domain.Items;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Construction
{
    /// <summary>
    /// Rules for doors: structures whose definition has <see cref="BuildingDefinition.IsDoor"/>.
    /// A door is open or closed, may be locked with a named lock (opened by a key item tagged
    /// with the same lock id), and breaks below 30 % health, after which it stays passable
    /// until repaired. Closed doors block the infected, who batter them; colonists open unlocked ones.
    /// </summary>
    public static class DoorRules
    {
        /// <summary>The key item; each key's <see cref="ItemStack.Tag"/> names the lock it opens.</summary>
        public const string KeyItem = "key";

        /// <summary>Doors further above or below than this are on another floor.</summary>
        public const float FloorReach = 2.4f;

        public static bool IsDoor(Structure s, BuildingDefinition def) => s != null && def != null && def.IsDoor && s.IsComplete;

        public static bool IsBroken(Structure s, BuildingDefinition def) => def.IsBroken(s.Health);

        /// <summary>Open, or broken off its hinges: people and the infected can pass.</summary>
        public static bool IsPassable(Structure s, BuildingDefinition def) => s.DoorOpen || IsBroken(s, def);

        /// <summary>Whether a point lies on the side a door opens towards.</summary>
        public static bool InFront(Structure door, Vec3 p)
        {
            double r = door.Yaw * System.Math.PI / 180.0;
            return (p.X - door.Position.X) * System.Math.Sin(r) + (p.Z - door.Position.Z) * System.Math.Cos(r) > 0.0;
        }

        /// <summary>Whether someone with <paramref name="inv"/> can open the door's lock: any key labelled for it, or a padlock code they know.</summary>
        public static bool HasKey(Inventory inv, Structure s) => LockRules.CanOpen(s, inv, inv?.Catalog);

        /// <summary>
        /// Opens or closes a door. A locked door opens only for someone holding its key (which
        /// unlocks it); a broken door cannot be closed.
        /// </summary>
        public static OpResult Toggle(Structure s, BuildingDefinition def, Inventory keys)
        {
            if (!IsDoor(s, def)) return OpResult.Fail("not_door", "That is not a door.");
            if (IsBroken(s, def)) return OpResult.Fail("broken", $"The {def.Name.ToLowerInvariant()} is broken off its hinges. Repair it with a hammer to close it again.");
            if (s.DoorOpen)
            {
                s.DoorOpen = false;
                return OpResult.Success($"{def.Name} closed.");
            }
            if (PlankRules.Boarded(s)) return OpResult.Fail("boarded", $"It is {PlankRules.Describe(s)}. Take them off with a crowbar or a hammer first.");
            if (s.DoorLocked)
            {
                if (!HasKey(keys, s)) return OpResult.Fail("locked", $"Locked. It needs the key to {LockName(s)}.");
                s.DoorLocked = false;
                s.DoorOpen = true;
                s.Touched = true; // a seeded door no longer as it was made
                return OpResult.Success($"Unlocked {LockName(s)} with its {(LockRules.KnowsCode(s) ? "code" : "key")} and opened the door.");
            }
            s.DoorOpen = true;
            return OpResult.Success($"{def.Name} opened.");
        }

        /// <summary>Locks a closed door (or unlocks it) with its key.</summary>
        public static OpResult SetLocked(Structure s, BuildingDefinition def, Inventory keys, bool locked)
        {
            if (!IsDoor(s, def)) return OpResult.Fail("not_door", "That is not a door.");
            if (s.LockBroken && string.IsNullOrEmpty(s.LockId)) return OpResult.Fail("no_lock", "Its lock was broken open. A padlock would still go on it.");
            if (string.IsNullOrEmpty(s.LockId)) return OpResult.Fail("no_lock", $"The {def.Name.ToLowerInvariant()} has no lock.");
            if (s.DoorLocked == locked) return OpResult.Success(locked ? "Already locked." : "Already unlocked.");
            if (IsBroken(s, def)) return OpResult.Fail("broken", "The lock is useless while the door is broken.");
            if (locked && s.DoorOpen) return OpResult.Fail("open", "Close the door before locking it.");
            if (!HasKey(keys, s)) return OpResult.Fail("no_key", $"You need the key to {LockName(s)}.");
            s.DoorLocked = locked;
            s.Touched = true;
            return OpResult.Success(locked ? $"Locked {LockName(s)}." : $"Unlocked {LockName(s)}.");
        }

        /// <summary>
        /// A colonist opening a door on their way: only unlocked, closed, intact doors. Returns a
        /// reason when they cannot (for the colonist's recent problems).
        /// </summary>
        public static OpResult OpenForColonist(Structure s, BuildingDefinition def, Inventory carry = null)
        {
            if (!IsDoor(s, def)) return OpResult.Fail("not_door", "That is not a door.");
            if (IsPassable(s, def)) return OpResult.Success();
            if (PlankRules.Boarded(s)) return OpResult.Fail("boarded", $"the {def.Name.ToLowerInvariant()} is boarded up");
            // A combination they know, or the key in their hands: they pass and it locks again when the door shuts.
            if (s.DoorLocked && !HasKey(carry, s)) return OpResult.Fail("locked", $"the door to {LockName(s)} is locked");
            s.DoorOpen = true;
            return OpResult.Success();
        }

        public static string LockName(Structure s) => string.IsNullOrEmpty(s.LockId) ? "this door" : AddressWords.Shown(s.LockId);
    }
}
