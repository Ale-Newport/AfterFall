using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Afterfall.Domain.Content;
using Afterfall.Domain.World;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Afterfall.Persistence
{
    public sealed class SaveCorruptException : Exception
    {
        public SaveCorruptException(string message, Exception inner = null, bool newerVersion = false) : base(message, inner)
        {
            NewerVersion = newerVersion;
        }

        /// <summary>The file is sound but was written by a later version of the game: an older backup is no replacement for it.</summary>
        public bool NewerVersion { get; }
    }

    /// <summary>
    /// Ordered schema migrations applied to the raw JSON payload before it is bound to DTOs.
    /// Register a step for every schema bump: Register(1, payload => { ...; return payload; }).
    /// </summary>
    public static class SaveMigrations
    {
        private static readonly SortedDictionary<int, Func<JObject, JObject>> Steps = new SortedDictionary<int, Func<JObject, JObject>>();

        public static void Register(int fromVersion, Func<JObject, JObject> step) => Steps[fromVersion] = step;
        public static void Unregister(int fromVersion) => Steps.Remove(fromVersion);

        public static JObject Migrate(JObject payload, int fromVersion, int toVersion, List<string> log)
        {
            int v = fromVersion;
            while (v < toVersion)
            {
                if (!Steps.TryGetValue(v, out Func<JObject, JObject> step))
                    throw new SaveCorruptException($"No migration from save schema {v} to {v + 1}.");
                payload = step(payload);
                log?.Add($"Migrated save schema {v} → {v + 1}.");
                v++;
            }
            return payload;
        }
    }

    /// <summary>
    /// Save file envelope: { format, schema, checksum, payload }. The checksum (SHA-256 of
    /// the canonical payload JSON) detects truncated or edited files.
    /// </summary>
    public static class SaveSerializer
    {
        public const string Format = "afterfall-save";
        public const int CurrentSchemaVersion = 1;
        public const string GameVersion = "0.1.0-prototype";
        public const string NewerVersionText = "This save was made by a newer version of the game. Update the game to load it.";

        private static readonly JsonSerializerSettings Settings = JsonDefaults.Create(false);

        public static string Serialize(WorldState world, string slot, double playtimeSeconds) => Write(Capture(world, slot, playtimeSeconds));

        /// <summary>The save's content as data objects, which still share some of the world's own objects.</summary>
        public static SaveFile Capture(WorldState world, string slot, double playtimeSeconds) => new SaveFile
        {
            SchemaVersion = CurrentSchemaVersion,
            Header = new SaveHeader
            {
                Slot = slot,
                SavedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                Day = world.Clock.Day,
                TimeOfDay = world.Clock.FormatTime(),
                PlaytimeSeconds = playtimeSeconds,
                Difficulty = world.Settings.Preset.ToString(),
                Seed = world.Seed,
                GameVersion = GameVersion,
                Mode = world.Settings.ModeLabel(),
                RunId = string.IsNullOrEmpty(world.RunId) ? null : world.RunId,
                RunName = string.IsNullOrEmpty(world.RunName) ? null : world.RunName,
                Place = world.PlaceName(),
                World = world.Settings.WorldLabel(),
                Survivor = world.Player?.Character.Name ?? "",
                Occupation = world.Player?.Character.Occupation ?? ""
            },
            World = WorldStateMapper.ToDto(world)
        };

        /// <summary>The text of a save file, with its checksum.</summary>
        public static string Write(SaveFile file)
        {
            // Hash the same numeric tokens that a reader parses. Retain only the payload text on save.
            string payload = JsonConvert.SerializeObject(file, Formatting.None, Settings);
            using var reader = new JsonTextReader(new StringReader(payload))
            {
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double
            };
            string checksum = Digest(writer => writer.WriteToken(reader));
            var envelope = new StringWriter(new StringBuilder(payload.Length + 140), CultureInfo.InvariantCulture);
            using (var writer = new JsonTextWriter(envelope))
            {
                writer.WriteStartObject();
                writer.WritePropertyName("format");
                writer.WriteValue(Format);
                writer.WritePropertyName("schema");
                writer.WriteValue(CurrentSchemaVersion);
                writer.WritePropertyName("checksum");
                writer.WriteValue(checksum);
                writer.WritePropertyName("payload");
                writer.WriteRawValue(payload);
                writer.WriteEndObject();
            }
            return envelope.ToString();
        }

        /// <summary>Reads only the header (for save slot lists). Returns null if unreadable.</summary>
        public static SaveHeader ReadHeader(string text) => ReadHeader(new StringReader(text), out _);

        /// <summary>Reads as far as the header, which stands before the world, and the file's schema version (0 if unknown).</summary>
        public static SaveHeader ReadHeader(TextReader text, out int schema)
        {
            schema = 0;
            try
            {
                using (var reader = new JsonTextReader(text) { DateParseHandling = DateParseHandling.None, CloseInput = false })
                {
                    if (!reader.Read() || reader.TokenType != JsonToken.StartObject) return null;
                    while (reader.Read() && reader.TokenType == JsonToken.PropertyName)
                    {
                        string name = (string)reader.Value;
                        reader.Read();
                        if (name == "schema") schema = Convert.ToInt32(reader.Value, CultureInfo.InvariantCulture);
                        else if (name == "Header") return JsonSerializer.Create(Settings).Deserialize<SaveHeader>(reader);
                        else if (name != "payload") reader.Skip();
                        else if (reader.TokenType != JsonToken.StartObject) return null;
                    }
                }
            }
            catch (Exception ex) when (ex is JsonException || ex is FormatException || ex is InvalidCastException || ex is OverflowException)
            {
                // Truncated or not a save at all.
            }
            return null;
        }

        public static WorldState Deserialize(string text, ContentDatabase content, List<string> warnings) => Deserialize(text, content, warnings, out _);

        public static WorldState Deserialize(string text, ContentDatabase content, List<string> warnings, out SaveHeader header)
        {
            SaveFile file = Parse(text, warnings);
            header = file.Header;
            if (file.World == null) throw new SaveCorruptException("Save has no world data.");
            WorldState world = WorldStateMapper.FromDto(file.World, content, warnings);
            var harmless = new List<string>();
            List<string> problems = SaveValidator.Validate(world, harmless);
            if (problems.Count > 0) throw new SaveCorruptException("Save failed validation: " + string.Join("; ", problems));
            foreach (string fault in harmless) warnings?.Add("A fault in the save was passed over: " + fault);
            return world;
        }

        public static SaveFile Parse(string text, List<string> warnings)
        {
            JObject env;
            try
            {
                env = ParseObject(text);
            }
            catch (JsonException ex)
            {
                throw new SaveCorruptException("Save file is not valid JSON (truncated or damaged).", ex);
            }
            if ((string)env["format"] != Format) throw new SaveCorruptException("Not an AFTERFALL save file.");
            if (!(env["payload"] is JObject payload)) throw new SaveCorruptException("Save file has no payload.");
            int schema = (int?)env["schema"] ?? 0;
            if (schema > CurrentSchemaVersion) throw new SaveCorruptException(NewerVersionText, null, true);
            string expected = (string)env["checksum"];
            if (string.IsNullOrEmpty(expected) || !string.Equals(expected, Checksum(payload), StringComparison.Ordinal))
                throw new SaveCorruptException("Save checksum mismatch — the file is damaged or was edited.");
            if (schema < CurrentSchemaVersion) payload = SaveMigrations.Migrate(payload, schema, CurrentSchemaVersion, warnings);
            try
            {
                return payload.ToObject<SaveFile>(JsonSerializer.Create(Settings));
            }
            catch (JsonException ex)
            {
                throw new SaveCorruptException("Save data could not be read: " + ex.Message, ex);
            }
        }

        /// <summary>
        /// Parses without Newtonsoft's implicit date conversion so that every value keeps its
        /// exact textual form and the checksum is computed over the same canonical JSON.
        /// </summary>
        public static JObject ParseObject(string text)
        {
            using (var reader = new JsonTextReader(new System.IO.StringReader(text)))
            {
                reader.DateParseHandling = DateParseHandling.None;
                reader.FloatParseHandling = FloatParseHandling.Double;
                JObject obj = JObject.Load(reader);
                while (reader.Read())
                {
                    if (reader.TokenType != JsonToken.Comment) throw new JsonReaderException("Unexpected content after the save object.");
                }
                return obj;
            }
        }

        /// <summary>
        /// SHA-256 of the payload in canonical form. Pass a payload parsed from JSON text (as
        /// <see cref="ParseObject"/> returns it), so every number is a double read from the file.
        /// </summary>
        public static string Checksum(JObject payload) => Digest(writer => payload.WriteTo(writer));

        private static string Digest(Action<CanonicalWriter> write)
        {
            using var sha = SHA256.Create();
            using var stream = new CryptoStream(Stream.Null, sha, CryptoStreamMode.Write);
            using (var utf8 = new StreamWriter(stream, new UTF8Encoding(false), 16384, true))
            using (var writer = new CanonicalWriter(utf8))
                write(writer);
            stream.FlushFinalBlock();
            var result = new StringBuilder(64);
            foreach (byte b in sha.Hash) result.Append(b.ToString("x2", CultureInfo.InvariantCulture));
            return result.ToString();
        }

        /// <summary>
        /// Writes doubles with "G17", which depends only on the value. Newtonsoft's default "R" is
        /// not stable on Unity's Mono: a scale saved as 0.874098659 is read back and printed as
        /// 0.87409865899999994, so re-serialising a loaded payload would change the checksum.
        /// </summary>
        private sealed class CanonicalWriter : JsonTextWriter
        {
            public CanonicalWriter(System.IO.TextWriter writer) : base(writer)
            {
                Formatting = Formatting.None;
            }

            public override void WriteValue(double value)
            {
                if (double.IsNaN(value) || double.IsInfinity(value)) base.WriteValue(value);
                else WriteRawValue(value.ToString("G17", CultureInfo.InvariantCulture));
            }
        }
    }
}
