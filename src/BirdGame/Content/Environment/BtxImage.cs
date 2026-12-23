using System;
using System.IO;
using System.IO.Compression;
using BirdEngine.Graphics;
using Silk.NET.OpenGL;

namespace BirdGame.Content.Environment
{
    /// <summary>Block-compressed texture with a finished mip chain (.btx, written by tools/models/nature/pack.py). Load on any thread,
    /// Upload on the GL thread. Without S3TC support the blocks are unpacked to RGBA.</summary>
    public sealed class BtxImage
    {
        int _w, _h;
        bool _bc3, _etc, _rgba; // _bc3: 16-byte blocks with alpha; _etc: ETC2 blocks (phone assets, tools/mobile/pack.py)
        byte[][] _mips;
        public long Bytes { get; private set; }

        /// <summary>maxSize skips the larger mips (they are not even read).</summary>
        public static BtxImage Load(string path, int maxSize, bool unpack)
        {
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536))
            using (var r = new BinaryReader(fs))
            {
                if (r.ReadUInt32() != 0x31585442) throw new InvalidDataException("Not a BTX1 file");
                var t = new BtxImage { _w = r.ReadUInt16(), _h = r.ReadUInt16(), _rgba = unpack };
                int format = r.ReadByte();
                t._etc = format >= 4; t._bc3 = format == 3 || format == 5;
                if (t._etc) t._rgba = unpack = false;
                int n = r.ReadByte();
                var len = new int[n];
                for (int i = 0; i < n; i++) len[i] = r.ReadInt32();
                long pos = fs.Position;
                int first = 0;
                while (first < n - 1 && (t._w > maxSize || t._h > maxSize)) { pos += len[first++]; t._w = Math.Max(1, t._w / 2); t._h = Math.Max(1, t._h / 2); }
                t._mips = new byte[n - first][];
                int w = t._w, h = t._h;
                for (int i = first; i < n; i++)
                {
                    fs.Position = pos; pos += len[i];
                    var d = new byte[Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * (t._bc3 ? 16 : 8)];
                    using (var z = new DeflateStream(fs, CompressionMode.Decompress, true))
                    {
                        int o = 0, k;
                        while (o < d.Length && (k = z.Read(d, o, d.Length - o)) > 0) o += k;
                        if (o != d.Length) throw new InvalidDataException("Truncated mip");
                    }
                    t._mips[i - first] = unpack ? Unpack(d, w, h, t._bc3) : d;
                    t.Bytes += t._mips[i - first].Length;
                    w = Math.Max(1, w / 2); h = Math.Max(1, h / 2);
                }
                return t;
            }
        }

        public unsafe Texture2D Upload(GL gl)
        {
            var tex = Texture2D.Solid(gl, 128, 128, 128); // owns the handle; the storage is replaced below
            gl.BindTexture(TextureTarget.Texture2D, tex.Handle);
            gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
            int w = _w, h = _h;
            for (int i = 0; i < _mips.Length; i++)
            {
                fixed (byte* p = _mips[i])
                    if (_rgba) gl.TexImage2D(TextureTarget.Texture2D, i, InternalFormat.Rgba8, (uint)w, (uint)h, 0, PixelFormat.Rgba, PixelType.UnsignedByte, p);
                    else gl.CompressedTexImage2D(TextureTarget.Texture2D, i, _etc ? (_bc3 ? InternalFormat.CompressedRgba8Etc2Eac : InternalFormat.CompressedRgb8Etc2) : _bc3 ? InternalFormat.CompressedRgbaS3TCDxt5Ext : InternalFormat.CompressedRgbS3TCDxt1Ext, (uint)w, (uint)h, 0, (uint)_mips[i].Length, p);
                w = Math.Max(1, w / 2); h = Math.Max(1, h / 2);
            }
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMaxLevel, _mips.Length - 1);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)GLEnum.LinearMipmapLinear);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, (int)GLEnum.Linear);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)GLEnum.Repeat);
            gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)GLEnum.Repeat);
            if (GLDevice.HasAnisotropic) gl.TexParameter(TextureTarget.Texture2D, (TextureParameterName)0x84FE, Math.Min(Texture2D.AnisotropyLevel, GLDevice.MaxAnisotropy));
            return tex;
        }

        static byte[] Unpack(byte[] s, int w, int h, bool bc3)
        {
            var d = new byte[w * h * 4];
            int bw = Math.Max(1, (w + 3) / 4), bh = Math.Max(1, (h + 3) / 4);
            var c = new int[12]; var a = new int[8];
            for (int by = 0; by < bh; by++)
                for (int bx = 0; bx < bw; bx++)
                {
                    int o = (by * bw + bx) * (bc3 ? 16 : 8);
                    ulong ab = 0;
                    if (bc3)
                    {
                        a[0] = s[o]; a[1] = s[o + 1];
                        for (int k = 0; k < 6; k++) ab |= (ulong)s[o + 2 + k] << (8 * k);
                        if (a[0] > a[1]) for (int k = 1; k < 7; k++) a[k + 1] = ((7 - k) * a[0] + k * a[1]) / 7;
                        else { for (int k = 1; k < 5; k++) a[k + 1] = ((5 - k) * a[0] + k * a[1]) / 5; a[6] = 0; a[7] = 255; }
                        o += 8;
                    }
                    for (int e = 0; e < 2; e++)
                    {
                        int v = s[o + e * 2] | s[o + e * 2 + 1] << 8;
                        c[e * 3] = (v >> 11 & 31) * 255 / 31; c[e * 3 + 1] = (v >> 5 & 63) * 255 / 63; c[e * 3 + 2] = (v & 31) * 255 / 31;
                    }
                    for (int k = 0; k < 3; k++) { c[6 + k] = (2 * c[k] + c[3 + k]) / 3; c[9 + k] = (c[k] + 2 * c[3 + k]) / 3; }
                    uint bits = BitConverter.ToUInt32(s, o + 4);
                    for (int i = 0; i < 16; i++)
                    {
                        int x = bx * 4 + i % 4, y = by * 4 + i / 4;
                        if (x >= w || y >= h) continue;
                        int q = (int)(bits >> (2 * i) & 3) * 3, p = (y * w + x) * 4;
                        d[p] = (byte)c[q]; d[p + 1] = (byte)c[q + 1]; d[p + 2] = (byte)c[q + 2];
                        d[p + 3] = bc3 ? (byte)a[(int)(ab >> (3 * i) & 7)] : (byte)255;
                    }
                }
            return d;
        }
    }
}
