using System;
using Afterfall.Core;
using Afterfall.Domain.Technology;
using Afterfall.Domain.World;

namespace Afterfall.Domain.Items
{
    /// <summary>A read in progress: which item and how many game minutes of it are done.</summary>
    public sealed class ReadingState
    {
        public string ItemId { get; set; } = "";
        public float Minutes { get; set; }
    }

    /// <summary>
    /// Reading books, magazines and documents (<see cref="ReadableStats"/>). Reading takes game time while the
    /// survivor stands still; moving, driving or working with the hands puts the item down. A finished read relaxes (stamina back over the
    /// read), is remembered (<see cref="UnlockTrigger.ReadItem"/>, which technologies may count) and, for a manual
    /// whose technology's prerequisites are known, teaches that technology outright.
    /// </summary>
    public static class ReadingRules
    {
        /// <summary>Starts reading the item in a backpack slot, from where the survivor left off if they had begun it.</summary>
        public static OpResult Start(PlayerState p, int slot, ItemCatalog catalog)
        {
            ItemStack st = p.Inventory.GetSlot(slot);
            if (st.IsEmpty) return OpResult.Fail("empty", "Nothing there.");
            if (!catalog.TryGet(st.ItemId, out ItemDefinition def)) return OpResult.Fail("unknown", "Unknown item.");
            if (def.Readable == null) return OpResult.Fail("not_readable", $"There is nothing to read in the {def.Name}.");
            if (p.InVehicle) return OpResult.Fail("driving", "You cannot read while driving.");
            if (p.Activity.Moving) return OpResult.Fail("moving", "Stand still to read.");
            if (p.Reading != null && p.Reading.ItemId == def.Id) return OpResult.Fail("reading", $"Already reading the {def.Name}.");
            PutDown(p);
            float done = Math.Min(HalfRead(p, def.Id), def.Readable.Minutes);
            p.Character.HalfRead.RemoveAll(r => r.ItemId == def.Id);
            p.Reading = new ReadingState { ItemId = def.Id, Minutes = done };
            return OpResult.Success(done >= 1f
                ? $"Reading {def.Name} from where you left off ({FormatMinutes(def.Readable.Minutes - done)} left)."
                : $"Reading {def.Name} ({FormatMinutes(def.Readable.Minutes)}).");
        }

        /// <summary>Puts the item down; the place in it is kept for the next time (<see cref="Afterfall.Domain.Survival.CharacterState.HalfRead"/>).</summary>
        public static void Stop(PlayerState p) => PutDown(p);

        /// <summary>Game minutes already read of an item that was put down before its end (0: not begun, or finished).</summary>
        public static float HalfRead(PlayerState p, string itemId)
        {
            foreach (ReadingState r in p.Character.HalfRead)
                if (r.ItemId == itemId) return r.Minutes;
            return 0f;
        }

        private static void PutDown(PlayerState p)
        {
            ReadingState r = p.Reading;
            p.Reading = null;
            // The first glance at a page is not worth a bookmark.
            if (r == null || r.Minutes < 1f) return;
            var kept = p.Character.HalfRead;
            kept.RemoveAll(o => o.ItemId == r.ItemId);
            kept.Add(new ReadingState { ItemId = r.ItemId, Minutes = r.Minutes });
            if (kept.Count > Afterfall.Domain.Survival.CharacterState.MaxHalfRead) kept.RemoveAt(0);
        }

        /// <summary>Share of the current read that is done (0..1), or 0 when not reading.</summary>
        public static float Progress(PlayerState p, ItemCatalog catalog)
        {
            if (p.Reading == null || !catalog.TryGet(p.Reading.ItemId, out ItemDefinition def) || def.Readable == null) return 0f;
            return def.Readable.Minutes <= 0f ? 1f : Math.Min(1f, p.Reading.Minutes / def.Readable.Minutes);
        }

        /// <summary>
        /// Advances the read by <paramref name="dt"/> real seconds. Returns the item when it was finished this tick;
        /// <paramref name="stopped"/> explains a read that ended without finishing (moved, drove, item gone).
        /// </summary>
        public static ItemDefinition Tick(PlayerState p, ItemCatalog catalog, double dt, double secondsPerGameHour, out string stopped)
        {
            stopped = null;
            ReadingState r = p.Reading;
            if (r == null) return null;
            if (!catalog.TryGet(r.ItemId, out ItemDefinition def) || def.Readable == null) { p.Reading = null; return null; }
            if (p.InVehicle || p.Activity.Moving)
            {
                PutDown(p);
                stopped = $"You put the {def.Name} down.";
                return null;
            }
            if (p.Inventory.Count(r.ItemId) <= 0)
            {
                PutDown(p);
                stopped = $"The {def.Name} is gone.";
                return null;
            }
            float minutes = (float)(dt / Math.Max(1e-6, secondsPerGameHour) * 60.0);
            float total = Math.Max(0.01f, def.Readable.Minutes);
            float step = Math.Min(minutes, total - r.Minutes);
            r.Minutes += step;
            if (def.Readable.Relax > 0f)
                p.Vitals.Stamina = Math.Min(p.Vitals.MaxStamina, p.Vitals.Stamina + def.Readable.Relax * step / total);
            if (r.Minutes < total - 1e-4f) return null;
            p.Reading = null;
            return def;
        }

        /// <summary>
        /// What a finished read gives: it is remembered, and a manual teaches its technology when the
        /// prerequisites are known. The message says what was learnt or what is missing.
        /// </summary>
        public static OpResult Finish(ItemDefinition def, TechnologyService tech)
        {
            bool first = tech.State.GetProgress(UnlockTrigger.ReadItem, def.Id) == 0;
            tech.Record(UnlockTrigger.ReadItem, def.Id);
            string teaches = def.Readable?.Teaches;
            if (string.IsNullOrEmpty(teaches))
                return OpResult.Success(first ? $"Finished the {def.Name}." : $"Read the {def.Name} again.");
            OpResult learnt = tech.Learn(teaches);
            return learnt.Ok
                ? OpResult.Success($"Finished the {def.Name}. {learnt.Message}")
                : OpResult.Success($"Finished the {def.Name}, but {learnt.Message}");
        }

        public static string FormatMinutes(float minutes)
        {
            if (minutes < 60f) return $"{Math.Max(1, (int)Math.Round(minutes))} min";
            float h = minutes / 60f;
            return Math.Abs(h - Math.Round(h)) < 0.05f ? $"{(int)Math.Round(h)} h" : $"{h:0.#} h";
        }
    }
}
