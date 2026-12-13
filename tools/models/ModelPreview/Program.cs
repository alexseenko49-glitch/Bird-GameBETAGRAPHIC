using System;
using BirdEngine.Core;
using BirdGame.Common;
using BirdGame.Core;

namespace ModelPreview
{
    /// <summary>Headless preview of the 3D Model agent's scenes (models | valley). Same CLI as the game (--shots, --set ...).</summary>
    public static class Program
    {
        static ulong _h = 1469598103934665603UL;
        static void H(float f) { unchecked { _h = (_h ^ (ulong)BitConverter.ToInt32(BitConverter.GetBytes(f), 0)) * 1099511628211UL; } }
        static void H(System.Numerics.Vector3 v) { H(v.X); H(v.Y); H(v.Z); }

        /// <summary>Prints a determinism hash of a world (heights, regions, water, collision, spawns, perches, nests, lakes).</summary>
        static void WorldHash(string map)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var w = new BirdGame.World.ForestValley(1337);
            Console.WriteLine("ctor ms " + sw.ElapsedMilliseconds);
            for (float z = -400; z <= 400; z += 7.3f)
                for (float x = -600; x <= 600; x += 7.3f)
                {
                    H(w.GetHeight(x, z)); H((float)w.GetRegion(x, z)); H(w.GetSnowAmount(x, z)); H(w.GetNormal(x, z));
                    float wh; bool fr; H(w.GetWater(x, z, out wh, out fr) ? wh + (fr ? 1000 : 0) : -1);
                    var p = new System.Numerics.Vector3(x, w.GetHeight(x, z) + 0.5f, z); w.ResolveCollision(ref p, 0.3f); H(p);
                }
            foreach (var r in w.ResourceSpawns) { H(r.Position); H((float)r.Kind); H((float)r.Region); }
            foreach (var r in w.Perches) { H(r.Position); H(r.Yaw); H(r.High ? 1 : 0); }
            foreach (var r in w.Nests) { H(r.Position); H((float)r.Region); H(r.Species == null ? 0 : r.Species.Length); }
            foreach (var r in w.Lakes) { H(r.Center); H(r.Radius); H(r.WaterHeight); H(r.Frozen ? 1 : 0); }
            H(w.PlayerSpawn);
            Console.WriteLine(string.Format("{0} hash {1:X16} spawns {2} perches {3} nests {4} lakes {5}", map, _h, w.ResourceSpawns.Count, w.Perches.Count, w.Nests.Count, w.Lakes.Count));
        }

        public static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--worldhash") { WorldHash(args.Length > 1 ? args[1] : "forest_valley"); return 0; }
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
