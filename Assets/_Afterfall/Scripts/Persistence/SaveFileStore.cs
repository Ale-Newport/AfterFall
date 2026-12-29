using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Afterfall.Persistence
{
    public sealed class SaveSlotInfo
    {
        public string Slot { get; set; } = "";
        public string Path { get; set; } = "";
        public DateTime LastWriteUtc { get; set; }
        public SaveHeader Header { get; set; }
        public bool Readable => Header != null;

        /// <summary>Written by a later version of the game, which this one cannot load.</summary>
        public bool FromNewerVersion { get; set; }

        /// <summary>Why it cannot be loaded as it is, for the player; "" when it can.</summary>
        public string Problem => FromNewerVersion ? "Made by a newer version of the game: update to load it."
            : !Readable ? "Damaged; its backup may still load." : "";

        /// <summary>The run it belongs to, by its header or else its name; "" for saves made before runs.</summary>
        public string RunId => !string.IsNullOrEmpty(Header?.RunId) ? Header.RunId : RunSlots.RunOf(Slot);
    }

    /// <summary>
    /// Save files on disk. Writes are atomic: content goes to a temporary file which then
    /// replaces the previous save, and the previous save is kept as a .bak backup used for
    /// recovery if the main file is ever found damaged.
    /// </summary>
    public sealed partial class SaveFileStore
    {
        public const string Extension = ".afsave";

        public SaveFileStore(string directory)
        {
            Directory = directory;
            System.IO.Directory.CreateDirectory(directory);
        }

        public string Directory { get; }

        public string PathFor(string slot) => System.IO.Path.Combine(Directory, Sanitize(slot) + Extension);
        public string BackupPathFor(string slot) => PathFor(slot) + ".bak";

        public void Write(string slot, string content)
        {
            string path = PathFor(slot);
            string tmp = path + ".tmp";
            WriteThrough(tmp, new UTF8Encoding(false).GetBytes(content));
            if (File.Exists(path))
            {
                string bak = BackupPathFor(slot);
                if (File.Exists(bak)) File.Delete(bak);
                File.Replace(tmp, path, bak);
            }
            else
            {
                File.Move(tmp, path);
            }
        }

        /// <summary>Writes a file and waits until it is on the disk, not only in its cache.</summary>
        private static void WriteThrough(string path, byte[] bytes)
        {
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
        }

        public bool Exists(string slot) => File.Exists(PathFor(slot));
        public string ReadMain(string slot) => File.ReadAllText(PathFor(slot), Encoding.UTF8);
        public string ReadBackup(string slot) => File.Exists(BackupPathFor(slot)) ? File.ReadAllText(BackupPathFor(slot), Encoding.UTF8) : null;

        public List<SaveSlotInfo> List()
        {
            var list = new List<SaveSlotInfo>();
            foreach (string file in System.IO.Directory.GetFiles(Directory, "*" + Extension))
            {
                string slot = System.IO.Path.GetFileNameWithoutExtension(file);
                SaveHeader header = HeadOf(file, out int schema);
                list.Add(new SaveSlotInfo
                {
                    Slot = slot, Path = file, LastWriteUtc = File.GetLastWriteTimeUtc(file), Header = header,
                    FromNewerVersion = schema > SaveSerializer.CurrentSchemaVersion
                });
            }
            list.Sort((a, b) => b.LastWriteUtc.CompareTo(a.LastWriteUtc));
            return list;
        }

        /// <summary>The header at the start of a save, without reading the world behind it; null when unreadable or locked.</summary>
        private static SaveHeader HeadOf(string file, out int schema)
        {
            schema = 0;
            try
            {
                using (var reader = new StreamReader(file, Encoding.UTF8, false, 4096)) return SaveSerializer.ReadHeader(reader, out schema);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return null;
            }
        }

        /// <summary>One slot's details, or null when it does not exist.</summary>
        public SaveSlotInfo Describe(string slot)
        {
            string file = PathFor(slot);
            if (!File.Exists(file)) return null;
            SaveHeader header = HeadOf(file, out int schema);
            return new SaveSlotInfo
            {
                Slot = Sanitize(slot), Path = file, LastWriteUtc = File.GetLastWriteTimeUtc(file), Header = header,
                FromNewerVersion = schema > SaveSerializer.CurrentSchemaVersion
            };
        }

        public void Delete(string slot)
        {
            foreach (string p in new[] { PathFor(slot), BackupPathFor(slot), PathFor(slot) + ".tmp" })
                if (File.Exists(p)) File.Delete(p);
        }

        public static string Sanitize(string slot)
        {
            if (string.IsNullOrWhiteSpace(slot)) return "save";
            var sb = new StringBuilder();
            foreach (char c in slot.Trim())
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' ? c : '_');
            return sb.Length > 48 ? sb.ToString(0, 48) : sb.ToString();
        }
    }
}
