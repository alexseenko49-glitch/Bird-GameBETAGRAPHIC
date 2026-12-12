using System;
using System.IO;

namespace BirdGame.Common
{
    /// <summary>Simple thread-safe file + console logger (GamePaths.LogFile).</summary>
    public static class Log
    {
        static readonly object Gate = new object();
        static string _file;
        public static string FilePath { get { return _file; } }

        public static void Init(string fileName = null)
        {
            try
            {
                _file = fileName ?? GamePaths.LogFile;
                File.WriteAllText(_file, "=== " + GameInfo.ReleaseTitle + " " + GameInfo.VersionLabel + " — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===" + Environment.NewLine);
            }
            catch (Exception) { _file = null; }
        }

        public static void Info(string msg) { Write("INFO", msg); }
        public static void Warn(string msg) { Write("WARN", msg); }
        public static void Error(string msg) { Write("ERROR", msg); }
        public static void Error(string msg, Exception ex) { Write("ERROR", msg + ": " + ex); }

        static void Write(string level, string msg)
        {
            string line = DateTime.Now.ToString("HH:mm:ss.fff") + " [" + level + "] " + msg;
            lock (Gate)
            {
                Console.WriteLine(line);
                if (_file != null)
                {
                    try { File.AppendAllText(_file, line + Environment.NewLine); } catch (Exception) { }
                }
            }
        }
    }
}
