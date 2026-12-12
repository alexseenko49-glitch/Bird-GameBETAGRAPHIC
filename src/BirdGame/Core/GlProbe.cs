using System;
using System.IO;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace BirdGame.Core
{
    /// <summary>
    /// "BirdGame.exe --probe-gl FILE": opens a hidden OpenGL 3.3 core window, writes
    /// "OK\n&lt;version&gt;\n&lt;renderer&gt;" (or "FAIL\n&lt;reason&gt;") to FILE and exits. Used by the launcher's system check.
    /// </summary>
    public static class GlProbe
    {
        public static int Run(string outFile)
        {
            string result;
            try
            {
                Silk.NET.Windowing.Glfw.GlfwWindowing.RegisterPlatform();
                var o = WindowOptions.Default;
                o.IsVisible = false;
                o.Size = new Vector2D<int>(64, 64);
                o.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3));
                var w = Window.Create(o);
                w.Initialize();
                var gl = GL.GetApi(w);
                result = "OK\n" + gl.GetStringS(StringName.Version) + "\n" + gl.GetStringS(StringName.Renderer) + " (" + gl.GetStringS(StringName.Vendor) + ")";
                w.Dispose();
            }
            catch (Exception ex) { result = "FAIL\n" + ex.Message.Replace('\n', ' '); }
            try { File.WriteAllText(outFile, result); } catch (Exception) { }
            return result.StartsWith("OK") ? 0 : 2;
        }
    }
}
