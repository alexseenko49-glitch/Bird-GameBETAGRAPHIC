using System;
using BirdEngine.Core;
using BirdGame.Common;
using BirdGame.Core;

namespace BirdGame
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length >= 2 && args[0] == "--probe-gl") return GlProbe.Run(args[1]);
            if (args.Length >= 2 && args[0] == "--world-hash") return World.WorldFingerprint.WriteAll(args[1]);
            if (args.Length >= 4 && args[0] == "--world-compare") return World.WorldFingerprint.CompareFiles(args[1], args[2], args[3]);
            var gameArgs = GameArgs.Parse(args);
            GameArgs.Current = gameArgs;
            if (!string.IsNullOrEmpty(gameArgs.DataDir)) GamePaths.OverrideDataDirectory(gameArgs.DataDir);
            Log.Init();
            Log.Info(GameInfo.ReleaseTitle + " " + GameInfo.VersionLabel + " starting. OS: " + Environment.OSVersion + ", 64-bit process: " + Environment.Is64BitProcess + ", CLR: " + Environment.Version);
            try
            {
                var settings = GameSettings.Load();
                Localization.Current = settings.Language;
                var g = settings.Graphics;
                var options = new EngineOptions
                {
                    Width = gameArgs.Width > 0 ? gameArgs.Width : g.ResolutionWidth,
                    Height = gameArgs.Height > 0 ? gameArgs.Height : g.ResolutionHeight,
                    Fullscreen = gameArgs.Fullscreen ?? g.Fullscreen,
                    VSync = !gameArgs.NoVSync && g.VSync,
                    // With post-processing (Effects >= 1) MSAA runs in the renderer's own framebuffer; only the direct path needs window MSAA.
                    Samples = (g.EffectsQuality == 0 && g.AntiAliasing >= 2) ? g.AntiAliasing : 0,
                    FixedTimestep = gameArgs.FixedDt,
                };
                var engine = new Engine(options, settings);
                var app = new GameApp(engine, gameArgs);
                engine.Loaded += app.OnLoaded;
                engine.PostFrame += app.OnPostFrame;
                engine.Run();
                Log.Info("Exited normally.");
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("Fatal error", ex);
                ShowFatal(ex);
                return 1;
            }
        }

        static void ShowFatal(Exception ex)
        {
            string msg = "BIRD GAME could not start.\n\n" + ex.Message +
                         "\n\nMost common cause: the graphics driver does not support OpenGL 3.3. Please update your GPU driver.\n\nLog file: " + Log.FilePath;
#if NETFRAMEWORK
            try { System.Windows.Forms.MessageBox.Show(msg, GameInfo.ReleaseTitle, System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error); }
            catch (Exception) { Console.Error.WriteLine(msg); }
#else
            Console.Error.WriteLine(msg);
#endif
        }
    }
}
