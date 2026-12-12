using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using BirdGame.Common;

namespace BirdGame.Launcher
{
    /// <summary>
    /// Verify: compares every installed file with files.manifest (SHA-256 + size) produced by the build.
    /// Repair: restores missing/damaged files from the original distribution ZIP chosen by the player (offline;
    /// there is no update server yet). Settings and saves live in %APPDATA%\BirdGame and are never touched.
    /// </summary>
    static class FileVerifier
    {
        public sealed class Result
        {
            public bool ManifestFound;
            public int Total;
            public List<string> Problems = new List<string>();
        }

        public static Result Verify(string installDir, Action<int, int> progress)
        {
            var res = new Result();
            string manifestPath = Path.Combine(installDir, GameInfo.ManifestFile);
            if (!File.Exists(manifestPath)) return res;
            res.ManifestFound = true;
            var m = FileManifest.Parse(File.ReadAllText(manifestPath));
            res.Total = m.Entries.Count;
            res.Problems = m.FindProblems(installDir, progress);
            return res;
        }

        /// <summary>Extracts the given relative paths from a distribution ZIP into installDir. Returns the number restored.</summary>
        public static int RepairFromZip(string zipPath, string installDir, ICollection<string> relativePaths)
        {
            var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string p in relativePaths) wanted.Add(p.Replace('\\', '/'));
            int restored = 0;
            string root = Path.GetFullPath(installDir);
            using (var zip = ZipFile.OpenRead(zipPath))
            {
                // The ZIP may contain a top-level folder (e.g. "BirdGame-0.1-beta-win-x64/"): detect and strip it.
                string prefix = DetectPrefix(zip);
                foreach (var entry in zip.Entries)
                {
                    string name = entry.FullName.Replace('\\', '/');
                    if (prefix.Length > 0 && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) name = name.Substring(prefix.Length);
                    if (!wanted.Contains(name)) continue;
                    string dest = Path.GetFullPath(Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar)));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; // zip-slip protection
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    if (Path.GetFileName(dest).Equals(GameInfo.LauncherExecutable, StringComparison.OrdinalIgnoreCase)) continue; // cannot overwrite a running exe
                    entry.ExtractToFile(dest, true);
                    restored++;
                }
            }
            return restored;
        }

        static string DetectPrefix(ZipArchive zip)
        {
            foreach (var e in zip.Entries)
            {
                string n = e.FullName.Replace('\\', '/');
                if (n.EndsWith("/" + GameInfo.ManifestFile, StringComparison.OrdinalIgnoreCase)) return n.Substring(0, n.Length - GameInfo.ManifestFile.Length);
                if (n.Equals(GameInfo.ManifestFile, StringComparison.OrdinalIgnoreCase)) return "";
            }
            return "";
        }
    }
}
