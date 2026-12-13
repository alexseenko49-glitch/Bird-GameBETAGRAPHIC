using System;
using BirdEngine.Core;
using BirdGame.Common;
using BirdGame.Core;

namespace ModelPreview
{
    /// <summary>Headless preview of the 3D Model agent's scenes (models | valley). Same CLI as the game (--shots, --set ...).</summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            var a = GameArgs.Parse(args);
            GameArgs.Current = a;
            if (!string.IsNullOrEmpty(a.DataDir)) GamePaths.OverrideDataDirectory(a.DataDir);
            Log.Init();
            var settings = GameSettings.Load();
            string preset = a.Get("preset");
            if (preset != null) settings.Graphics.ApplyPreset((GraphicsPreset)Enum.Parse(typeof(GraphicsPreset), preset, true));
            var engine = new Engine(new EngineOptions { Width = a.Width > 0 ? a.Width : 1280, Height = a.Height > 0 ? a.Height : 720, VSync = false, FixedTimestep = a.FixedDt }, settings);
            int shot = 0; double start = 0;
            engine.Loaded += () =>
            {
                start = engine.TotalTime;
                Scene s = a.Scene == "valley" ? (Scene)new BirdGame.Content.ForestValleyPreviewScene() : new BirdGame.Content.ModelViewerScene();
                engine.SetScene(s);
            };
            engine.PostFrame += dt =>
            {
                if (shot < a.Shots.Count && engine.TotalTime - start >= a.Shots[shot].Key)
                {
                    engine.SaveScreenshot(a.Shots[shot].Value);
                    shot++;
                    if (shot >= a.Shots.Count && a.QuitAfterShots) engine.Quit();
                }
            };
            engine.Run();
            return 0;
        }
    }
}
