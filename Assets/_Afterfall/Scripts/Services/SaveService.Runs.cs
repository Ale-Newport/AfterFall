using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Afterfall.Domain.World;
using Afterfall.Persistence;

namespace Afterfall.Services
{
    /// <summary>
    /// Each run keeps its own saves: the one the player makes, three rotating autosaves, a quicksave and any copies.
    /// A run that allows only one life ends with it: its saves are deleted and an <see cref="Epitaph"/> remains.
    /// </summary>
    public sealed partial class SaveService
    {
        /// <summary>
        /// Makes a world a run of its own: a new game, or a save from before runs existed, whose own file is then never
        /// written again. Called by the application, not by <see cref="NewGameFactory"/>: the id is random and must not
        /// touch anything drawn from the seed.
        /// </summary>
        public void BeginRun(WorldState world)
        {
            if (!RunSlots.IsId(world.RunId)) world.RunId = RunSlots.NewId();
            if (!string.IsNullOrWhiteSpace(world.RunName)) return;
            // A run is one survivor's life: it goes by their name when they have one.
            string survivor = world.Player?.Character.Name;
            world.RunName = FreshName(string.IsNullOrWhiteSpace(survivor) ? world.Settings.WorldLabel() : survivor);
        }

        /// <summary>"Mara Bell", or "Mara Bell 2" when a run already has that name.</summary>
        private string FreshName(string name)
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SavedRun r in _store.Runs()) taken.Add(r.Name);
            foreach (Epitaph e in _store.Epitaphs()) taken.Add(e.RunName);
            string free = name;
            for (int n = 2; taken.Contains(free); n++) free = name + " " + n.ToString(CultureInfo.InvariantCulture);
            return free;
        }

        /// <summary>Where a request to save goes: the shared "autosave" and "quicksave" names mean the run's own.</summary>
        private string SlotFor(GameSession session, string slot)
        {
            string run = session.World.RunId;
            if (!RunSlots.IsId(run)) return slot;
            if (slot == AutoSlot) return _store.NextAutosave(run);
            return slot == QuickSlot ? RunSlots.Quick(run) : slot;
        }

        /// <summary>
        /// The survivor of a run with one life has died: remembers the run, then deletes its saves. The epitaph is
        /// written first, and a run that has one can no longer be loaded, so nothing is lost or left halfway.
        /// </summary>
        public Epitaph EndRun(GameSession session, string cause, double playtimeSeconds)
        {
            WorldState w = session.World;
            if (!w.Settings.Permadeath || !RunSlots.IsId(w.RunId)) return null;
            Finish();
            var epitaph = new Epitaph
            {
                RunId = w.RunId, RunName = w.RunName, Cause = cause ?? "", Day = w.Clock.Day, TimeOfDay = w.Clock.FormatTime(),
                Place = w.PlaceName(), World = w.Settings.WorldLabel(), Difficulty = w.Settings.Preset.ToString(), Mode = w.Settings.ModeLabel(),
                PlaytimeSeconds = playtimeSeconds, InfectedKilled = w.Metrics.ZombiesKilled, StructuresBuilt = w.Metrics.StructuresBuilt,
                ItemsCrafted = w.Metrics.ItemsCrafted, Seed = w.Seed, Escaped = session.LeftFrom != null, EndedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            };
            _store.WriteEpitaph(epitaph);
            try
            {
                _store.DeleteRun(w.RunId);
            }
            catch (IOException)
            {
                // A file in use: it can no longer be loaded, and goes the next time the saves are listed.
            }
            return epitaph;
        }
    }
}
