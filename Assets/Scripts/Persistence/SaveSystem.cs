using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using GoldenCoop.Core;

namespace GoldenCoop.Persistence
{
    public enum LoadSource { None, Primary, Backup }

    /// <summary>
    /// JSON save files in a directory (Application.persistentDataPath in the game).
    ///  - Writes go to a temp file first, then the previous save is kept as a backup, then the temp
    ///    file becomes the primary save: a crash mid-write never destroys the last good save.
    ///  - Loading falls back to the backup if the primary is missing or corrupt.
    ///  - Export/Import produce a compact "GCI1:" + base64(gzip(json)) string players can copy.
    /// </summary>
    public sealed class SaveSystem
    {
        public const string ExportPrefix = "GCI1:";

        private readonly string directory;
        private readonly IJsonSerializer json;
        private readonly IClock clock;
        private readonly string gameVersion;

        public string PrimaryPath => Path.Combine(directory, "goldencoop_save.json");
        public string BackupPath => Path.Combine(directory, "goldencoop_save.bak.json");
        private string TempPath => Path.Combine(directory, "goldencoop_save.tmp");

        public string LastError { get; private set; }

        public SaveSystem(string directory, IJsonSerializer json, IClock clock, string gameVersion)
        {
            this.directory = directory;
            this.json = json;
            this.clock = clock;
            this.gameVersion = gameVersion;
        }

        public bool HasSave => File.Exists(PrimaryPath) || File.Exists(BackupPath);

        // ------------------------------------------------------------------ save

        public bool Save(GameState state)
        {
            try
            {
                Directory.CreateDirectory(directory);
                long now = clock.UnixMilliseconds;
                state.Stats.LastSaveUnixMs = now;
                string text = json.Serialize(SaveMapper.ToSave(state, now, gameVersion), false);

                File.WriteAllText(TempPath, text, Encoding.UTF8);
                if (File.Exists(PrimaryPath)) File.Copy(PrimaryPath, BackupPath, true);
                File.Copy(TempPath, PrimaryPath, true);
                File.Delete(TempPath);
                LastError = null;
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                return false;
            }
        }

        // ------------------------------------------------------------------ load

        public bool TryLoad(out GameState state, out LoadSource source)
        {
            state = null;
            source = LoadSource.None;
            if (TryLoadFile(PrimaryPath, out state)) { source = LoadSource.Primary; return true; }
            if (TryLoadFile(BackupPath, out state)) { source = LoadSource.Backup; return true; }
            return false;
        }

        private bool TryLoadFile(string path, out GameState state)
        {
            state = null;
            try
            {
                if (!File.Exists(path)) return false;
                return TryParseJson(File.ReadAllText(path, Encoding.UTF8), out state, out _);
            }
            catch (Exception e)
            {
                LastError = e.Message;
                return false;
            }
        }

        private bool TryParseJson(string text, out GameState state, out string error)
        {
            state = null;
            error = null;
            if (string.IsNullOrWhiteSpace(text)) { error = "Save data is empty."; return false; }
            SaveData data;
            try { data = json.Deserialize<SaveData>(text); }
            catch (Exception e) { error = "Save data is corrupted: " + e.Message; return false; }

            if (data == null || data.wallet == null || data.run == null) { error = "Save data is incomplete."; return false; }
            if (data.version > SaveData.CurrentVersion) { error = "This save comes from a newer version of the game."; return false; }

            SaveMigrations.Migrate(data);
            state = SaveMapper.FromSave(data);
            return true;
        }

        // ------------------------------------------------------------------ export / import / reset

        public string Export(GameState state)
        {
            long now = clock.UnixMilliseconds;
            string text = json.Serialize(SaveMapper.ToSave(state, now, gameVersion), false);
            byte[] raw = Encoding.UTF8.GetBytes(text);
            using (var output = new MemoryStream())
            {
                using (var gzip = new GZipStream(output, CompressionLevel.Optimal, true))
                    gzip.Write(raw, 0, raw.Length);
                return ExportPrefix + Convert.ToBase64String(output.ToArray());
            }
        }

        public bool TryImport(string exported, out GameState state, out string error)
        {
            state = null;
            error = null;
            if (string.IsNullOrWhiteSpace(exported)) { error = "Paste a save string first."; return false; }
            exported = exported.Trim();
            if (!exported.StartsWith(ExportPrefix, StringComparison.Ordinal)) { error = "That doesn't look like a Golden Coop save."; return false; }
            try
            {
                byte[] compressed = Convert.FromBase64String(exported.Substring(ExportPrefix.Length));
                using (var input = new MemoryStream(compressed))
                using (var gzip = new GZipStream(input, CompressionMode.Decompress))
                using (var reader = new StreamReader(gzip, Encoding.UTF8))
                {
                    return TryParseJson(reader.ReadToEnd(), out state, out error);
                }
            }
            catch (Exception)
            {
                error = "The save string is damaged or incomplete.";
                return false;
            }
        }

        /// <summary>Hard reset: deletes all save files.</summary>
        public void DeleteAll()
        {
            foreach (var p in new[] { PrimaryPath, BackupPath, TempPath })
                try { if (File.Exists(p)) File.Delete(p); } catch (Exception e) { LastError = e.Message; }
        }
    }

    /// <summary>Upgrades older save formats in place. Add a step per version bump.</summary>
    public static class SaveMigrations
    {
        public static void Migrate(SaveData data)
        {
            // Example for the future:
            // if (data.version < 2) { /* convert fields */ data.version = 2; }
            data.version = SaveData.CurrentVersion;
        }
    }
}
