using System;
using System.IO;

namespace BirdGame.Common
{
    /// <summary>
    /// Locations of user data. Windows: %APPDATA%\BirdGame. Others: ~/.config/BirdGame.
    /// Can be overridden with the BIRDGAME_DATA_DIR environment variable (used by tests and CI).
    /// </summary>
    public static class GamePaths
    {
        static string _overrideDir;

        public static void OverrideDataDirectory(string dir) { _overrideDir = dir; }

        public static string DataDirectory
        {
            get
            {
                string dir = _overrideDir ?? Environment.GetEnvironmentVariable("BIRDGAME_DATA_DIR");
                if (string.IsNullOrEmpty(dir))
                {
                    string root = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                    if (string.IsNullOrEmpty(root))
                        root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".config");
                    dir = Path.Combine(root, "BirdGame");
                }
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        public static string SettingsFile { get { return Path.Combine(DataDirectory, "settings.json"); } }
        public static string ProfileFile { get { return Path.Combine(DataDirectory, "profile.json"); } }
        public static string LogFile { get { return Path.Combine(DataDirectory, "birdgame.log"); } }

        public static string SavesDirectory
        {
            get { string d = Path.Combine(DataDirectory, "saves"); Directory.CreateDirectory(d); return d; }
        }

        public static string SaveSlotFile(int slot) { return Path.Combine(SavesDirectory, "slot" + slot + ".json"); }

        /// <summary>Directory that contains the executables (and the assets folder).</summary>
        public static string InstallDirectory { get { return AppDomain.CurrentDomain.BaseDirectory; } }

        /// <summary>Finds the assets directory: next to the executable, or walking up (developer builds).</summary>
        public static string FindAssetsDirectory()
        {
            string env = Environment.GetEnvironmentVariable("BIRDGAME_ASSETS_DIR");
            if (!string.IsNullOrEmpty(env) && Directory.Exists(env)) return env;
            string dir = InstallDirectory;
            for (int i = 0; i < 8 && dir != null; i++)
            {
                string candidate = Path.Combine(dir, "assets");
                if (Directory.Exists(candidate) && Directory.Exists(Path.Combine(candidate, "fonts"))) return candidate;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
            return Path.Combine(InstallDirectory, "assets");
        }
    }
}
