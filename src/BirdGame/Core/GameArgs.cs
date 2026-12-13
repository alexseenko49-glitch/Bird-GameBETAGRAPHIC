using System;
using System.Collections.Generic;
using System.Globalization;

namespace BirdGame.Core
{
    /// <summary>
    /// Command-line options. Normal players never need these (the launcher passes none);
    /// they exist for automated testing, CI and screenshots.
    ///   --scene NAME            start directly in a scene: menu, local, select, game, continue, shop, settings, test, models, valley
    ///   --bird ID               bird for --scene game (parrot, hummingbird, eagle, raven, ostrich, pigeon)
    ///   --shots "T:file.png,…"  take screenshots at the given times (seconds) …
    ///   --quit-after-shots      … and exit afterwards
    ///   --fixed-dt SECONDS      deterministic fixed timestep
    ///   --width W --height H --fullscreen --windowed --novsync
    ///   --data-dir DIR          use DIR for settings/saves (tests)
    ///   --set key=value         scene-specific automation values (e.g. --set camera=orbit --set time=0.3)
    /// </summary>
    public sealed class GameArgs
    {
        public static GameArgs Current = new GameArgs();

        public string Scene;
        public string Bird;
        public readonly List<KeyValuePair<float, string>> Shots = new List<KeyValuePair<float, string>>();
        public bool QuitAfterShots;
        public float FixedDt;
        public int Width, Height;
        public bool? Fullscreen;
        public bool NoVSync;
        public string DataDir;
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public string Get(string key, string def = null) { string v; return Values.TryGetValue(key, out v) ? v : def; }

        public float GetFloat(string key, float def)
        {
            float f; string v = Get(key);
            return v != null && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out f) ? f : def;
        }

        public bool Has(string key) { return Values.ContainsKey(key); }

        public static GameArgs Parse(string[] args)
        {
            var a = new GameArgs();
            for (int i = 0; i < args.Length; i++)
            {
                string k = args[i];
                Func<string> next = () => i + 1 < args.Length ? args[++i] : "";
                switch (k)
                {
                    case "--scene": a.Scene = next(); break;
                    case "--bird": a.Bird = next(); break;
                    case "--shots":
                        foreach (string part in next().Split(','))
                        {
                            int c = part.IndexOf(':');
                            float t;
                            if (c > 0 && float.TryParse(part.Substring(0, c), NumberStyles.Float, CultureInfo.InvariantCulture, out t))
                                a.Shots.Add(new KeyValuePair<float, string>(t, part.Substring(c + 1)));
                        }
                        break;
                    case "--quit-after-shots": a.QuitAfterShots = true; break;
                    case "--fixed-dt": float.TryParse(next(), NumberStyles.Float, CultureInfo.InvariantCulture, out a.FixedDt); break;
                    case "--width": int.TryParse(next(), out a.Width); break;
                    case "--height": int.TryParse(next(), out a.Height); break;
                    case "--fullscreen": a.Fullscreen = true; break;
                    case "--windowed": a.Fullscreen = false; break;
                    case "--novsync": a.NoVSync = true; break;
                    case "--data-dir": a.DataDir = next(); break;
                    case "--set":
                        string kv = next(); int eq = kv.IndexOf('=');
                        if (eq > 0) a.Values[kv.Substring(0, eq)] = kv.Substring(eq + 1);
                        break;
                }
            }
            a.Shots.Sort((x, y) => x.Key.CompareTo(y.Key));
            return a;
        }
    }
}
