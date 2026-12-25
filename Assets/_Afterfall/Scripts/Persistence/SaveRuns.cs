using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace Afterfall.Persistence
{
    /// <summary>
    /// How the saves of one run are named: "run_1a2b3c4d" is the game the player saves, "-auto1" to "-auto3" the
    /// rotating autosaves, "-quick" the quicksave and "-copy…" the copies the player keeps.
    /// </summary>
    public static class RunSlots
    {
        public const int Autosaves = 3;
        private const string Prefix = "run_";
        private const int IdLength = 8;

        public static string NewId() => Guid.NewGuid().ToString("N").Substring(0, IdLength);

        public static bool IsId(string id)
        {
            if (id == null || id.Length != IdLength) return false;
            foreach (char c in id)
                if (!(c >= '0' && c <= '9') && !(c >= 'a' && c <= 'f')) return false;
            return true;
        }

        public static string Main(string id) => Prefix + id;
        public static string Auto(string id, int number) => Prefix + id + "-auto" + number.ToString(CultureInfo.InvariantCulture);
        public static string Quick(string id) => Prefix + id + "-quick";
        public static string Copy(string id, int number) => Prefix + id + "-copy" + number.ToString(CultureInfo.InvariantCulture);

        public static bool IsAuto(string slot) => RunOf(slot).Length > 0 && slot.IndexOf("-auto", StringComparison.Ordinal) > 0;

        /// <summary>The run a slot belongs to by its name, or "" for any other slot.</summary>
        public static string RunOf(string slot)
        {
            if (slot == null || !slot.StartsWith(Prefix, StringComparison.Ordinal) || slot.Length < Prefix.Length + IdLength) return "";
            string id = slot.Substring(Prefix.Length, IdLength), rest = slot.Substring(Prefix.Length + IdLength);
            return IsId(id) && (rest.Length == 0 || rest[0] == '-') ? id : "";
        }

        /// <summary>What the player calls a slot: "Saved game", "Autosave", "Quicksave", "Copy 2", or its own name.</summary>
        public static string Label(string slot)
        {
            string id = RunOf(slot);
            string rest = id.Length == 0 ? "" : slot.Substring(Prefix.Length + IdLength);
            if (id.Length == 0) return slot == "autosave" ? "Autosave" : slot == "quicksave" ? "Quicksave" : slot;
            if (rest.Length == 0) return "Saved game";
            if (rest.StartsWith("-auto", StringComparison.Ordinal)) return "Autosave";
            if (rest == "-quick") return "Quicksave";
            return rest.StartsWith("-copy", StringComparison.Ordinal) ? "Copy " + rest.Substring(5) : rest.Substring(1);
        }
    }

    /// <summary>What is remembered of a run that death has ended.</summary>
    public sealed class Epitaph
    {
        public string RunId { get; set; } = "";
        public string RunName { get; set; } = "";
        public string Cause { get; set; } = "";
        public int Day { get; set; }
        public string TimeOfDay { get; set; } = "";
        public string Place { get; set; } = "";
        public string World { get; set; } = "";
        public string Difficulty { get; set; } = "";
        public string Mode { get; set; } = "";
        public double PlaytimeSeconds { get; set; }
        public int InfectedKilled { get; set; }
        public int StructuresBuilt { get; set; }
        public int ItemsCrafted { get; set; }
        public int Seed { get; set; }
        public string EndedAtUtc { get; set; } = "";

        /// <summary>The survivor got out of the region; <see cref="Cause"/> says how.</summary>
        public bool Escaped { get; set; }
    }

    /// <summary>One run in the Load screen, its saves newest first.</summary>
    public sealed class SavedRun
    {
        /// <summary>"" for the saves made before runs existed, which are listed together.</summary>
        public string Id { get; set; } = "";

        public string Name { get; set; } = "";
        public List<SaveSlotInfo> Saves { get; } = new List<SaveSlotInfo>();

        /// <summary>The newest save this version can load, or null.</summary>
        public SaveSlotInfo Newest
        {
            get
            {
                foreach (SaveSlotInfo s in Saves)
                    if (s.Readable && !s.FromNewerVersion) return s;
                return null;
            }
        }
    }

    public sealed partial class SaveFileStore
    {
        private const string EpitaphExtension = ".epitaph";

        /// <summary>The saves grouped by run, the run played last first; runs that ended in death are left out.</summary>
        public List<SavedRun> Runs()
        {
            var runs = new List<SavedRun>();
            var byId = new Dictionary<string, SavedRun>(StringComparer.Ordinal);
            foreach (SaveSlotInfo s in List())
            {
                string id = s.RunId;
                // Files a finished run could not delete at the time (locked by a backup program, say).
                if (id.Length > 0 && File.Exists(EpitaphPath(id)))
                {
                    if (RunSlots.RunOf(s.Slot) == id) TryDelete(s.Slot);
                    continue;
                }
                if (!byId.TryGetValue(id, out SavedRun run))
                {
                    byId[id] = run = new SavedRun { Id = id };
                    runs.Add(run);
                }
                run.Saves.Add(s);
                if (run.Name.Length == 0 && id.Length > 0) run.Name = s.Header?.RunName ?? "";
            }
            return runs;
        }

        /// <summary>The autosave to write next: one that does not exist yet, else the oldest.</summary>
        public string NextAutosave(string runId)
        {
            string oldest = null;
            DateTime at = DateTime.MaxValue;
            for (int i = 1; i <= RunSlots.Autosaves; i++)
            {
                string slot = RunSlots.Auto(runId, i);
                if (!Exists(slot)) return slot;
                DateTime written = File.GetLastWriteTimeUtc(PathFor(slot));
                if (written >= at) continue;
                at = written;
                oldest = slot;
            }
            return oldest;
        }

        /// <summary>The next free slot for a copy the player wants to keep.</summary>
        public string NextCopy(string runId)
        {
            int n = 1;
            while (Exists(RunSlots.Copy(runId, n))) n++;
            return RunSlots.Copy(runId, n);
        }

        /// <summary>Deletes every save named after this run and nothing else; returns how many slots went.</summary>
        public int DeleteRun(string runId)
        {
            if (!RunSlots.IsId(runId)) return 0;
            var slots = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in System.IO.Directory.GetFiles(Directory, RunSlots.Main(runId) + "*"))
            {
                string name = System.IO.Path.GetFileName(file);
                int cut = name.IndexOf(Extension, StringComparison.Ordinal);
                if (cut > 0 && RunSlots.RunOf(name.Substring(0, cut)) == runId) slots.Add(name.Substring(0, cut));
            }
            Exception failed = null;
            foreach (string slot in slots)
            {
                try
                {
                    Delete(slot);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    failed = ex;
                }
            }
            if (failed != null) throw new IOException(failed.Message, failed);
            return slots.Count;
        }

        // ------------------------------------------------------------------ runs that ended

        private string EpitaphPath(string runId) => System.IO.Path.Combine(Directory, Sanitize(RunSlots.Main(runId)) + EpitaphExtension);

        public bool HasEnded(string runId) => RunSlots.IsId(runId) && File.Exists(EpitaphPath(runId));

        public void WriteEpitaph(Epitaph e)
        {
            if (!RunSlots.IsId(e.RunId)) throw new ArgumentException("An epitaph needs a run.");
            string path = EpitaphPath(e.RunId), tmp = path + ".tmp";
            WriteThrough(tmp, new UTF8Encoding(false).GetBytes(JsonConvert.SerializeObject(e, Formatting.Indented)));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        /// <summary>Every run that ended in death, the latest first; damaged ones are left out.</summary>
        public List<Epitaph> Epitaphs()
        {
            var list = new List<Epitaph>();
            foreach (string file in System.IO.Directory.GetFiles(Directory, "*" + EpitaphExtension))
            {
                try
                {
                    var settings = new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };
                    Epitaph e = JsonConvert.DeserializeObject<Epitaph>(File.ReadAllText(file, Encoding.UTF8), settings);
                    if (e != null && RunSlots.IsId(e.RunId)) list.Add(e);
                }
                catch (Exception ex) when (ex is JsonException || ex is IOException || ex is UnauthorizedAccessException)
                {
                    // Not worth an error on the main menu.
                }
            }
            list.Sort((a, b) => string.CompareOrdinal(b.EndedAtUtc, a.EndedAtUtc));
            return list;
        }

        public void DeleteEpitaph(string runId)
        {
            if (HasEnded(runId)) File.Delete(EpitaphPath(runId));
        }

        private void TryDelete(string slot)
        {
            try
            {
                Delete(slot);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // Tried again the next time the runs are listed.
            }
        }
    }
}
