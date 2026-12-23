using System;
using System.Collections.Generic;
using System.Text;
using BirdEngine.Assets;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>
    /// Loads GLSL sources from assets/shaders and resolves <c>#include "file.glsl"</c> lines (each file included once).
    /// GLSL 330 has no include directive, so this is a tiny text preprocessor.
    /// </summary>
    public static class ShaderLibrary
    {
        /// <summary>uDetail as a constant (phones, set by SceneRenderer), -1 = uniform.</summary>
        public static int FixedDetail = -1;

        public static string Load(AssetManager assets, string path)
        {
            var sb = new StringBuilder();
            var included = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Append(assets, path, sb, included, 0);
            return sb.ToString();
        }

        static void Append(AssetManager assets, string path, StringBuilder sb, HashSet<string> included, int depth)
        {
            if (depth > 8) throw new Exception("Shader include depth exceeded at " + path);
            string src = assets.Text(path);
            string dir = path.Contains("/") ? path.Substring(0, path.LastIndexOf('/') + 1) : "";
            foreach (string rawLine in src.Split('\n'))
            {
                string line = rawLine.TrimEnd('\r');
                string t = line.TrimStart();
                if (t.StartsWith("#include"))
                {
                    int a = t.IndexOf('"'), b = t.LastIndexOf('"');
                    if (a >= 0 && b > a)
                    {
                        string inc = dir + t.Substring(a + 1, b - a - 1);
                        if (included.Add(inc)) Append(assets, inc, sb, included, depth + 1);
                        continue;
                    }
                }
                sb.Append(line).Append('\n');
            }
        }

        /// <summary>Compiles a program from asset paths with includes and defines.</summary>
        public static ShaderProgram Create(GL gl, AssetManager assets, string name, string vertPath, string fragPath, params string[] defines)
        {
            Dictionary<string, string> d = null;
            if (defines != null && defines.Length > 0)
            {
                d = new Dictionary<string, string>();
                foreach (var def in defines) d[def] = "1";
            }
            string frag = Load(assets, fragPath);
            // a phone gets a program without the branches of the higher presets
            if (FixedDetail >= 0) frag = frag.Replace("uniform int uDetail;", "const int uDetail = " + FixedDetail + ";");
            return new ShaderProgram(gl, name, Load(assets, vertPath), frag, d);
        }
    }
}
