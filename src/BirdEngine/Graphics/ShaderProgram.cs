using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Graphics
{
    /// <summary>GLSL 330 core program with cached uniform locations. Matrices from System.Numerics are uploaded untransposed
    /// (row-vector convention in C# == column-vector convention in GLSL: use proj * view * model * v in shaders).</summary>
    public sealed unsafe class ShaderProgram : IDisposable
    {
        readonly GL _gl;
        public uint Handle { get; private set; }
        public string Name { get; private set; }
        readonly Dictionary<string, int> _locs = new Dictionary<string, int>();

        public ShaderProgram(GL gl, string name, string vertexSrc, string fragmentSrc, IDictionary<string, string> defines = null)
        {
            _gl = gl; Name = name;
            string header = "";
            if (defines != null) foreach (var d in defines) header += "#define " + d.Key + " " + d.Value + "\n";
            string cacheFile = null;
            if (Platform.Gles && ProgramCache.TryLoad(gl, name, header + vertexSrc + fragmentSrc, out uint cached, out cacheFile)) { Handle = cached; return; }
            uint vs = Compile(ShaderType.VertexShader, Inject(vertexSrc, header));
            uint fs = Compile(ShaderType.FragmentShader, Inject(fragmentSrc, header));
            Handle = gl.CreateProgram();
            gl.AttachShader(Handle, vs); gl.AttachShader(Handle, fs);
            // Fixed attribute locations shared by every mesh (see Mesh).
            gl.BindAttribLocation(Handle, 0, "aPosition");
            gl.BindAttribLocation(Handle, 1, "aNormal");
            gl.BindAttribLocation(Handle, 2, "aUV");
            gl.BindAttribLocation(Handle, 3, "aColor");
            gl.BindAttribLocation(Handle, 4, "aInstance0");
            gl.BindAttribLocation(Handle, 5, "aInstance1");
            gl.BindAttribLocation(Handle, 6, "aInstance2");
            gl.BindAttribLocation(Handle, 7, "aInstance3");
            if (cacheFile != null) gl.ProgramParameter(Handle, ProgramParameterPName.BinaryRetrievableHint, 1);
            gl.LinkProgram(Handle);
            int ok; gl.GetProgram(Handle, ProgramPropertyARB.LinkStatus, out ok);
            if (ok == 0) throw new Exception("Shader link failed (" + name + "): " + gl.GetProgramInfoLog(Handle));
            gl.DetachShader(Handle, vs); gl.DetachShader(Handle, fs);
            gl.DeleteShader(vs); gl.DeleteShader(fs);
            if (cacheFile != null) ProgramCache.Save(gl, Handle, cacheFile);
        }

        /// <summary>GLSL ES 3.00 has everything the game uses of 3.30; only the precision must be written down.</summary>
        const string EsHeader = "#version 300 es\nprecision highp float;\nprecision highp int;\nprecision highp sampler2D;\nprecision highp sampler3D;\nprecision highp samplerCube;\n" +
            "precision highp sampler2DShadow;\nprecision highp sampler2DArray;\nprecision highp sampler2DArrayShadow;";

        static string Inject(string src, string header)
        {
            if (header.Length == 0) return src;
            int nl = src.IndexOf('\n');
            if (src.TrimStart().StartsWith("#version") && nl >= 0) return src.Substring(0, nl + 1) + header + src.Substring(nl + 1);
            return header + src;
        }

        uint Compile(ShaderType type, string src)
        {
            uint s = _gl.CreateShader(type);
            if (Platform.Gles) src = src.Replace("#version 330 core", EsHeader);
            // GL drivers expect ASCII; Silk passes the length in chars, so strip non-ASCII (e.g. comment dashes).
            var sb = new System.Text.StringBuilder(src.Length);
            foreach (char ch in src) sb.Append(ch < 128 ? ch : ' ');
            _gl.ShaderSource(s, sb.ToString());
            _gl.CompileShader(s);
            int ok; _gl.GetShader(s, ShaderParameterName.CompileStatus, out ok);
            if (ok == 0) throw new Exception(type + " compile failed (" + Name + "): " + _gl.GetShaderInfoLog(s));
            return s;
        }

        public void Use() { _gl.UseProgram(Handle); }

        public int Loc(string name)
        {
            int l;
            if (!_locs.TryGetValue(name, out l)) { l = _gl.GetUniformLocation(Handle, name); _locs[name] = l; }
            return l;
        }

        public void Set(string n, int v) { int l = Loc(n); if (l >= 0) _gl.Uniform1(l, v); }
        public void Set(string n, float v) { int l = Loc(n); if (l >= 0) _gl.Uniform1(l, v); }
        public void Set(string n, Vector2 v) { int l = Loc(n); if (l >= 0) _gl.Uniform2(l, v.X, v.Y); }
        public void Set(string n, Vector3 v) { int l = Loc(n); if (l >= 0) _gl.Uniform3(l, v.X, v.Y, v.Z); }
        public void Set(string n, Vector4 v) { int l = Loc(n); if (l >= 0) _gl.Uniform4(l, v.X, v.Y, v.Z, v.W); }
        public void Set(string n, Matrix4x4 m) { int l = Loc(n); if (l >= 0) _gl.UniformMatrix4(l, 1, false, (float*)&m); }
        public void Set(string n, Matrix4x4[] ms, int count)
        {
            int l = Loc(n); if (l < 0 || count == 0) return;
            fixed (Matrix4x4* p = ms) _gl.UniformMatrix4(l, (uint)count, false, (float*)p);
        }

        public void Set(string n, float[] v, int count) { int l = Loc(n); if (l >= 0) fixed (float* p = v) _gl.Uniform1(l, (uint)count, p); }
        public void Set(string n, Vector3[] v, int count) { int l = Loc(n); if (l >= 0) fixed (Vector3* p = v) _gl.Uniform3(l, (uint)count, (float*)p); }
        public void Set(string n, Vector4[] v, int count) { int l = Loc(n); if (l >= 0) fixed (Vector4* p = v) _gl.Uniform4(l, (uint)count, (float*)p); }

        public void Dispose() { if (Handle != 0) { _gl.DeleteProgram(Handle); Handle = 0; } }
    }
}
