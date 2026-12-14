using System.Linq;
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
            var w = BirdGame.World.MapCatalog.Create(map);
            Console.WriteLine("ctor ms " + sw.ElapsedMilliseconds);
            float hx = w.HalfSizeX, hz = w.HalfSizeZ;
            for (float z = -hz; z <= hz; z += 7.3f)
                for (float x = -hx; x <= hx; x += 7.3f)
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
            sw.Restart();
            var mm = w.BuildMinimap(512);
            Console.WriteLine("minimap ms " + sw.ElapsedMilliseconds);
            // dump as PPM (row Size-1 = north at the top)
            using (var f = System.IO.File.Create(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "minimap_" + map + ".ppm")))
            {
                var hdr = System.Text.Encoding.ASCII.GetBytes("P6 " + mm.Size + " " + mm.Size + " 255\n");
                f.Write(hdr, 0, hdr.Length);
                for (int r = mm.Size - 1; r >= 0; r--)
                    for (int c = 0; c < mm.Size; c++) { int i = (r * mm.Size + c) * 4; f.WriteByte(mm.Rgba[i]); f.WriteByte(mm.Rgba[i + 1]); f.WriteByte(mm.Rgba[i + 2]); }
            }
            var counts = new System.Collections.Generic.Dictionary<BirdGame.World.Region, int>();
            for (float z = -hz; z <= hz; z += 10f) for (float x = -hx; x <= hx; x += 10f) { var g = w.GetRegion(x, z); int n; counts.TryGetValue(g, out n); counts[g] = n + 1; }
            foreach (var kv in counts) Console.WriteLine("  region " + kv.Key + " " + kv.Value);
            Console.WriteLine("  spawn " + w.PlayerSpawn);
        }

        static void BirdTris()
        {
            foreach (var id in BirdGame.Content.Models.BirdModels.Playable.Concat(BirdGame.Content.Models.BirdModels.Npc))
                Console.WriteLine(string.Format("{0,-13} lod0 {1,6} ultra {2,6} lod1 {3,5}", id,
                    BirdGame.Content.Models.BirdModels.Build(id, null, 0).TriangleCount,
                    BirdGame.Content.Models.BirdModels.Build(id, null, -1).TriangleCount,
                    BirdGame.Content.Models.BirdModels.Build(id, null, 1).TriangleCount));
        }

        public static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--birdtris") { BirdTris(); return 0; }
            if (args.Length > 1 && args[0] == "--birdparts")
            {
                var md = BirdGame.Content.Models.BirdModels.Build(args[1], null, args.Length > 2 ? int.Parse(args[2]) : -1);
                foreach (var pt in md.Parts)
                {
                    var mn = new System.Numerics.Vector3(1e9f); var mx = -mn;
                    var pos = pt.Mesh != null ? pt.Mesh.Positions : null;
                    if (pos != null) foreach (var v in pos) { mn = System.Numerics.Vector3.Min(mn, v); mx = System.Numerics.Vector3.Max(mx, v); }
                    Console.WriteLine(string.Format("{0,-12} parent {1,2} pivot {2} bounds {3} .. {4} tris {5}", pt.Name, pt.Parent, pt.Pivot, mn, mx, pt.Mesh != null ? pt.Mesh.Indices.Count / 3 : 0));
                    if (pos != null && pt.Name == "beak" && args.Length > 3)
                        for (int i = 0; i < 21; i += 3) Console.WriteLine("   b" + i + " " + (pos[i] + pt.Pivot));
                    if (pos != null && pt.Name == "head")
                    {
                        // front slice of the head (where it meets the beak)
                        var fmn = new System.Numerics.Vector3(1e9f); var fmx = -fmn;
                        foreach (var v in pos) if (v.Z > mx.Z - 0.004f * (mx.Z - mn.Z) * 25f) { fmn = System.Numerics.Vector3.Min(fmn, v); fmx = System.Numerics.Vector3.Max(fmx, v); }
                        Console.WriteLine("  head front slice (last 10% of length) " + fmn + " .. " + fmx);
                        if (args.Length > 3)
                        {
                            int r0 = int.Parse(args[3]), cnt = int.Parse(args[4]);
                            for (int i = r0; i < r0 + cnt && i < pos.Count; i += 3) Console.WriteLine("   v" + i + " " + (pos[i] + pt.Pivot * 0));
                        }
                    }
                }
                return 0;
            }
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
