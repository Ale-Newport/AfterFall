using System;
using System.Collections.Generic;
using Afterfall.Domain.Content;
using Afterfall.Domain.Events;
using Afterfall.Domain.World;
using Afterfall.Persistence;

namespace Afterfall.Services
{
    public sealed class LoadResult
    {
        public GameSession Session { get; set; }

        /// <summary>What the save says of itself (null when it could not be read).</summary>
        public SaveHeader Header { get; set; }
        public bool RecoveredFromBackup { get; set; }
        public List<string> Warnings { get; } = new List<string>();
        public string Error { get; set; } = "";
        public bool Ok => Session != null;
    }

    /// <summary>Save/load orchestration with backup recovery.</summary>
    public sealed partial class SaveService
    {
        // Ask for these when saving a run: each run has its own (see SlotFor).
        public const string QuickSlot = "quicksave";
        public const string AutoSlot = "autosave";

        private readonly SaveFileStore _store;

        public SaveService(SaveFileStore store)
        {
            _store = store;
        }

        public SaveFileStore Store => _store;

        public bool Save(GameSession session, string slot, double playtimeSeconds, out string message)
        {
            if (session.GameOver)
            {
                message = "This run is over: it cannot be saved.";
                return false;
            }
            try
            {
                slot = SlotFor(session, slot);
                session.World.Metrics.Saves++;
                string text = SaveSerializer.Serialize(session.World, slot, playtimeSeconds);
                _store.Write(slot, text);
                message = Saved(slot);
                session.Events.Publish(new SaveCompleted(slot, true, message));
                return true;
            }
            catch (Exception ex)
            {
                message = "Save failed: " + ex.Message;
                session.Events.Publish(new SaveCompleted(slot, false, message));
                return false;
            }
        }

        private static string Saved(string slot) => RunSlots.RunOf(slot).Length == 0 ? $"Game saved ({slot})."
            : slot == RunSlots.Main(RunSlots.RunOf(slot)) ? "Game saved." : $"Game saved ({RunSlots.Label(slot).ToLowerInvariant()}).";

        public LoadResult Load(string slot, ContentDatabase content)
        {
            var result = new LoadResult();
            if (!_store.Exists(slot))
            {
                result.Error = $"No save named '{slot}'.";
                return result;
            }
            try
            {
                Open(_store.ReadMain(slot), content, result);
                return result;
            }
            catch (SaveCorruptException ex) when (ex.NewerVersion)
            {
                result.Error = ex.Message;
                return result;
            }
            catch (Exception ex) when (!(ex is OutOfMemoryException))
            {
                string backup = _store.ReadBackup(slot);
                if (backup == null)
                {
                    result.Error = ex.Message;
                    return result;
                }
                try
                {
                    Open(backup, content, result);
                    if (!result.Ok) return result;
                    result.RecoveredFromBackup = true;
                    result.Warnings.Add("Main save was damaged (" + ex.Message + "); loaded the previous backup.");
                    return result;
                }
                catch (Exception ex2)
                {
                    result.Error = ex.Message + " Backup also failed: " + ex2.Message;
                    return result;
                }
            }
        }

        private void Open(string text, ContentDatabase content, LoadResult result)
        {
            WorldState world = SaveSerializer.Deserialize(text, content, result.Warnings, out SaveHeader header);
            if (_store.HasEnded(world.RunId))
            {
                result.Error = "That run ended in death.";
                return;
            }
            WorldSeeding.EnsureAll(world, content);
            result.Header = header;
            result.Session = new GameSession(content, world);
        }
    }
}
