using System;
using System.Diagnostics;
using System.Globalization;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdGame.Common;

namespace BirdGame.Scenes
{
    /// <summary>
    /// Measurement mode for tools/perf/bird_perf.sh (--set perf=1). After --set perfat=SECONDS it renders every second frame without
    /// birds, so the exact cost of the birds (all passes) is the difference of two neighbouring frames; after perfframes
    /// pairs it logs one "PERF game" line and quits. ms = whole Render including glFinish.
    /// </summary>
    public sealed partial class GameScene
    {
        readonly Stopwatch _perfWatch = new Stopwatch();
        int _perfFrame = -1; // -1 = not measuring
        float[][] _perfMs, _perfEndMs;
        readonly int[] _perfDraws = new int[2], _perfShadow = new int[2], _perfTris = new int[2];

        /// <summary>Index into the arrays: 0 = with birds, 1 = without.</summary>
        bool PerfHideBirds { get { return _perfFrame >= 0 && (_perfFrame & 1) == 1; } }

        /// <summary>Frames before the measurement are simulated but not drawn (software OpenGL needs up to a second per frame).</summary>
        bool PerfSkipRender { get { return _perfFrame < 0 && Args.Get("perf") == "1" && _time < Args.GetFloat("perfat", 1f) - 0.05f; } }

        void PerfBeginRender()
        {
            if (_perfFrame < 0)
            {
                if (Args.Get("perf") != "1" || _time < Args.GetFloat("perfat", 1f)) return;
                int n = Math.Max(1, (int)Args.GetFloat("perfframes", 12));
                _perfMs = new[] { new float[n], new float[n] };
                _perfEndMs = new[] { new float[n], new float[n] };
                _perfFrame = 0;
            }
            Engine.GL.Finish();
            _perfWatch.Restart();
        }

        void PerfEndRender(SceneRenderer r)
        {
            if (_perfFrame < 0) return;
            Engine.GL.Finish();
            int k = _perfFrame & 1, i = _perfFrame / 2;
            _perfMs[k][i] = (float)_perfWatch.Elapsed.TotalMilliseconds;
            _perfEndMs[k][i] = r.LastEndMs;
            _perfDraws[k] = r.DrawCalls; _perfShadow[k] = r.ShadowDrawCalls; _perfTris[k] = r.Triangles;
            if (++_perfFrame < _perfMs[0].Length * 2) return;
            Log.Info(string.Format(CultureInfo.InvariantCulture,
                "PERF game draws={0} shadow={1} tris={2} ms={3:0.0} end={4:0.0} nobirds_draws={5} nobirds_shadow={6} nobirds_tris={7} nobirds_ms={8:0.0} npcs={9} npc_far={10} npc_drawn={11}",
                _perfDraws[0], _perfShadow[0], _perfTris[0], Median(_perfMs[0]), Median(_perfEndMs[0]),
                _perfDraws[1], _perfShadow[1], _perfTris[1], Median(_perfMs[1]), _npcs.Birds.Count, _npcLodDrawn, _npcDraw.Count));
            _perfFrame = -1;
            Args.Values.Remove("perf");
            Engine.Quit();
        }

        static float Median(float[] v) { Array.Sort(v); return v[v.Length / 2]; }
    }
}
