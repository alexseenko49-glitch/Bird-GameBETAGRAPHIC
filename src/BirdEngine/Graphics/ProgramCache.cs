using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>Phones: linked shader programs are kept in the data folder. Compiling them all takes a phone many seconds, loading them well under one.
    /// The file name covers the source and the driver; a driver that refuses a file gets the source again.</summary>
    static unsafe class ProgramCache
    {
        static string _dir, _driver;

        public static bool TryLoad(GL gl, string name, string source, out uint program, out string file)
        {
            program = 0; file = null;
            if (!Platform.Mobile) return false;
            try
            {
                if (_dir == null)
                {
                    _dir = Path.Combine(GamePaths.DataDirectory, "shadercache"); Directory.CreateDirectory(_dir);
                    _driver = gl.GetStringS(StringName.Vendor) + gl.GetStringS(StringName.Renderer) + gl.GetStringS(StringName.Version);
                }
                int formats; gl.GetInteger(GLEnum.NumProgramBinaryFormats, &formats);
                if (formats <= 0) return false;
                using (var sha = SHA256.Create())
                {
                    var h = sha.ComputeHash(Encoding.UTF8.GetBytes(_driver + source));
                    file = Path.Combine(_dir, name + "-" + BitConverter.ToString(h, 0, 8).Replace("-", "") + ".bin");
                }
                if (!File.Exists(file)) return false;
                var data = File.ReadAllBytes(file);
                if (data.Length < 8) return false;
                while (gl.GetError() != GLEnum.NoError) { }
                uint p = gl.CreateProgram();
                fixed (byte* d = data) gl.ProgramBinary(p, (GLEnum)BitConverter.ToInt32(data, 0), d + 4, (uint)(data.Length - 4));
                int ok; gl.GetProgram(p, ProgramPropertyARB.LinkStatus, out ok);
                if (ok != 0 && gl.GetError() == GLEnum.NoError) { program = p; return true; }
                gl.DeleteProgram(p); File.Delete(file);
            }
            catch (Exception ex) { Log.Warn("Shader cache: " + ex.Message); }
            return false;
        }

        public static void Save(GL gl, uint program, string file)
        {
            try
            {
                int len; gl.GetProgram(program, ProgramPropertyARB.ProgramBinaryLength, out len);
                if (len <= 0) return;
                var data = new byte[len + 4]; uint got; GLEnum format;
                fixed (byte* d = data) gl.GetProgramBinary(program, (uint)len, &got, &format, d + 4);
                if (gl.GetError() != GLEnum.NoError || got == 0) return;
                BitConverter.GetBytes((int)format).CopyTo(data, 0);
                Array.Resize(ref data, (int)got + 4);
                File.WriteAllBytes(file + ".tmp", data);
                if (File.Exists(file)) File.Delete(file);
                File.Move(file + ".tmp", file);
            }
            catch (Exception ex) { Log.Warn("Shader cache: " + ex.Message); }
        }
    }
}
