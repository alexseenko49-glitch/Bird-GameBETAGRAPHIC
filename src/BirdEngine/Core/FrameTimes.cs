using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace BirdEngine.Core
{
    /// <summary>Where the time of a frame goes, in milliseconds (smoothed). Phones log it now and then, and the settings show it.</summary>
    public static class FrameTimes
    {
        public enum Part { Logic, World, Shadows, Opaque, Sky, Water, Effects, Final, Interface, Wait, Count }
        static readonly float[] _ms = new float[(int)Part.Count], _now = new float[(int)Part.Count];
        static long _last;
        static int _frames;
        /// <summary>Interface draw calls and rectangles of the last frame.</summary>
        public static int UiDraws, UiQuads;
        static int _uiDraws, _uiQuads;
        /// <summary>Set while measuring: waits for the graphics chip after every part, so its work is counted where it belongs.</summary>
        public static System.Action Finish;

        public static void CountUi(int quads) { _uiDraws++; _uiQuads += quads; }

        /// <summary>The time since the last mark belongs to this part.</summary>
        public static void Mark(Part p)
        {
            if (Finish != null) Finish();
            long t = Stopwatch.GetTimestamp();
            if (_last != 0) _now[(int)p] += (t - _last) * 1000f / Stopwatch.Frequency;
            _last = t;
        }

        public static void EndFrame()
        {
            float k = _frames < 5 ? 1f / (_frames + 1) : 0.1f;
            for (int i = 0; i < _ms.Length; i++) { _ms[i] += (_now[i] - _ms[i]) * k; _now[i] = 0; }
            UiDraws = _uiDraws; UiQuads = _uiQuads; _uiDraws = _uiQuads = 0;
            _frames++;
        }

        static readonly System.Collections.Generic.Queue<string> _lines = new System.Collections.Generic.Queue<string>();
        /// <summary>Phone, graphics chip and version, first lines of the report.</summary>
        public static string Device = "", Gpu = "";
        /// <summary>Logs a line and keeps the latest ones for the report the player can copy in the settings.</summary>
        public static void Report(string line)
        {
            BirdGame.Common.Log.Info(line);
            _lines.Enqueue(line);
            while (_lines.Count > 14) _lines.Dequeue();
        }
        public static string FullReport() { return Device + "\n" + Gpu + "\n" + string.Join("\n", _lines); }

        public static void Restart() { _frames = 0; _last = 0; }
        public static float Ms(Part p) { return _ms[(int)p]; }

        public static string Text()
        {
            var sb = new StringBuilder();
            for (int i = 0; i < _ms.Length; i++) sb.Append(i == 0 ? "" : "  ").Append(((Part)i).ToString().ToLowerInvariant()).Append(' ').Append(_ms[i].ToString("0.0", CultureInfo.InvariantCulture));
            return sb.Append("  ui ").Append(UiDraws).Append('/').Append(UiQuads).ToString();
        }
    }
}
