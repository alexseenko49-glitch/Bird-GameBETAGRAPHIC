using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BirdGame.Common
{
    /// <summary>Small helper around System.Text.Json with safe atomic file writes.</summary>
    public static class Json
    {
        public static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            IncludeFields = false,
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            Converters = { new JsonStringEnumConverter() },
        };

        public static string Serialize<T>(T value) { return JsonSerializer.Serialize(value, Options); }

        public static T Deserialize<T>(string text) { return JsonSerializer.Deserialize<T>(text, Options); }

        /// <summary>Writes to a temp file first, then replaces the target, so a crash never leaves a half-written file.</summary>
        public static void WriteFileAtomic<T>(string path, T value)
        {
            string dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, Serialize(value));
            if (File.Exists(path))
            {
                string bak = path + ".bak";
                try { File.Copy(path, bak, true); } catch (IOException) { }
                File.Delete(path);
            }
            File.Move(tmp, path);
        }

        /// <summary>Reads a JSON file. Falls back to the .bak copy, then to a new default value, if the file is missing or corrupt.</summary>
        public static T ReadFileOrDefault<T>(string path, Func<T> createDefault)
        {
            foreach (string candidate in new[] { path, path + ".bak" })
            {
                try
                {
                    if (File.Exists(candidate))
                    {
                        T v = Deserialize<T>(File.ReadAllText(candidate));
                        if (v != null) return v;
                    }
                }
                catch (Exception) { /* corrupt: try next */ }
            }
            return createDefault();
        }
    }
}
