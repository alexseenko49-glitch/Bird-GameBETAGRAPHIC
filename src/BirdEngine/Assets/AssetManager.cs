using System;
using System.Collections.Generic;
using System.IO;
using BirdEngine.Graphics;
using BirdGame.Common;
using Silk.NET.OpenGL;

namespace BirdEngine.Assets
{
    /// <summary>
    /// Resolves and caches files under the assets/ folder. Paths are relative with forward slashes,
    /// e.g. "textures/terrain/grass_albedo.png". Missing textures fall back to a visible magenta/grey checker
    /// (and a log warning) instead of crashing.
    /// </summary>
    public sealed class AssetManager
    {
        public string Root { get; private set; }
        readonly Dictionary<string, Texture2D> _textures = new Dictionary<string, Texture2D>();
        readonly Dictionary<string, string> _texts = new Dictionary<string, string>();
        Texture2D _missing, _white, _flatNormal;

        /// <summary>Texture quality from settings: 0 = max 512, 1 = max 1024, 2 = full size.</summary>
        public int TextureQuality = 2;

        public AssetManager(string root) { Root = root; }

        public string FullPath(string relative) { return Path.Combine(Root, relative.Replace('/', Path.DirectorySeparatorChar)); }
        public bool Exists(string relative) { return File.Exists(FullPath(relative)); }

        public string Text(string relative)
        {
            string t;
            if (_texts.TryGetValue(relative, out t)) return t;
            t = File.ReadAllText(FullPath(relative));
            _texts[relative] = t;
            return t;
        }

        public Texture2D Texture(string relative, bool repeat = true, bool srgb = false, bool mipmaps = true)
        {
            Texture2D tex;
            string key = relative + (repeat ? "|r" : "|c") + (srgb ? "|s" : "");
            if (_textures.TryGetValue(key, out tex)) return tex;
            var gl = GLDevice.Gl;
            string full = FullPath(relative);
            if (!File.Exists(full))
            {
                Log.Warn("Missing texture: " + relative);
                tex = MissingTexture;
            }
            else
            {
                int maxSize = TextureQuality <= 0 ? 512 : TextureQuality == 1 ? 1024 : 4096;
                try { tex = Texture2D.FromFile(gl, full, mipmaps, repeat, srgb, maxSize); }
                catch (Exception ex) { Log.Error("Bad texture " + relative, ex); tex = MissingTexture; }
            }
            _textures[key] = tex;
            return tex;
        }

        /// <summary>Returns the texture if the file exists, otherwise null (no warning) — for optional maps.</summary>
        public Texture2D OptionalTexture(string relative, bool repeat = true, bool srgb = false)
        {
            return Exists(relative) ? Texture(relative, repeat, srgb) : null;
        }

        public Texture2D White { get { return _white ?? (_white = Texture2D.Solid(GLDevice.Gl, 255, 255, 255)); } }
        public Texture2D FlatNormal { get { return _flatNormal ?? (_flatNormal = Texture2D.Solid(GLDevice.Gl, 128, 128, 255)); } }

        public Texture2D MissingTexture
        {
            get
            {
                if (_missing == null)
                {
                    var d = new byte[8 * 8 * 4];
                    for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
                        {
                            bool m = ((x / 2) + (y / 2)) % 2 == 0; int i = (y * 8 + x) * 4;
                            d[i] = (byte)(m ? 255 : 90); d[i + 1] = (byte)(m ? 0 : 90); d[i + 2] = (byte)(m ? 255 : 90); d[i + 3] = 255;
                        }
                    _missing = new Texture2D(GLDevice.Gl, 8, 8, d, false, true, false, false);
                }
                return _missing;
            }
        }
    }
}
